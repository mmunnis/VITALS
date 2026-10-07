using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Vitals.Api.Http;

/// <summary>Api:Limits. The defaults suit people working in the app; scripts that import data may need more.</summary>
public sealed class ApiLimitsOptions
{
    public const string Section = "Api:Limits";

    /// <summary>The largest request body under /api/v1. Rich text alone may hold 200,000 characters per field.</summary>
    public long MaxRequestBodyBytes { get; set; } = 4 * 1024 * 1024;

    /// <summary>Unsafe requests (POST, PUT, PATCH, DELETE) to /api/v1 one user, or one address when signed out, may make per window.</summary>
    public int UnsafeRequestsPerWindow { get; set; } = 120;

    /// <summary>
    /// Searches (<c>GET search</c> and <c>GET search/quick</c>) one user may make per window, counted apart from
    /// changes: quick results ask as a person types, a few times a second at most.
    /// </summary>
    public int SearchRequestsPerWindow { get; set; } = 300;

    public int WindowSeconds { get; set; } = 60;
}

/// <summary>
/// Endpoint metadata for a body limit of its own (attachment uploads), instead of Api:Limits:MaxRequestBodyBytes,
/// with the title of its 413.
/// </summary>
public sealed record BodySizeLimit(long MaxBytes, string TooLargeTitle);

/// <summary>Endpoint metadata: the endpoint is a search, rate limited with the other searches (sub-project 4 spec 5).</summary>
public sealed record SearchRateLimit;

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited, but for searches, which have a limit of their
/// own (<see cref="SearchRateLimit"/>). An endpoint with <see cref="BodySizeLimit"/> metadata has that limit instead of
/// the API's.
/// </summary>
public static class RequestLimits
{
    public const string ApiPath = "/api/v1";
    public const string TooManyTitle = "Too many changes in a short time. Wait a moment and try again.";

    public const string TooManySearchesTitle = "Too many searches in a short time. Wait a moment and try again.";

    /// <summary>The 413 message. The figure is formatted the same way whatever the server's culture.</summary>
    public static string TooLargeTitle(long limitBytes) =>
        string.Create(CultureInfo.InvariantCulture, $"The request is larger than the limit of {limitBytes / 1024:N0} KB.");

    public static IServiceCollection AddVitalsRequestLimits(this IServiceCollection services)
    {
        services.AddOptions<ApiLimitsOptions>()
            .BindConfiguration(ApiLimitsOptions.Section)
            .Validate(o => o.MaxRequestBodyBytes >= 1024, $"{ApiLimitsOptions.Section}:MaxRequestBodyBytes must be at least 1024.")
            .Validate(o => o.UnsafeRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:UnsafeRequestsPerWindow must be at least 1.")
            .Validate(o => o.SearchRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:SearchRequestsPerWindow must be at least 1.")
            .Validate(o => o.WindowSeconds >= 1, $"{ApiLimitsOptions.Section}:WindowSeconds must be at least 1.")
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await WriteProblemAsync(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    IsSearch(context.HttpContext) ? TooManySearchesTitle : TooManyTitle);
            };
        });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<ApiLimitsOptions>>((options, limits) => options.GlobalLimiter = CreateLimiter(limits.Value));
        return services;
    }

    /// <summary>Call after UseAuthentication, so signed-in users are limited one by one rather than by address.</summary>
    public static IApplicationBuilder UseVitalsRequestLimits(this IApplicationBuilder app)
    {
        var apiLimit = app.ApplicationServices.GetRequiredService<IOptions<ApiLimitsOptions>>().Value.MaxRequestBodyBytes;
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(ApiPath))
            {
                var (limit, title) = LimitFor(context.GetEndpoint(), apiLimit);
                if (context.Request.ContentLength > limit)
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    await WriteProblemAsync(context, StatusCodes.Status413PayloadTooLarge, title);
                    return;
                }

                // A body sent without a length (chunked) is cut off by the server once it passes the limit.
                if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
                {
                    feature.MaxRequestBodySize = limit;
                }

                // An endpoint with a limit of its own (the upload) reads its form inside the framework, which would
                // answer a body that grows past the limit with a bare 400. Watch the body so that the answer is the 413
                // with the endpoint's title, as when the length is announced.
                if (context.Request.ContentLength is null && context.GetEndpoint()?.Metadata.GetMetadata<BodySizeLimit>() is not null)
                {
                    var watched = new LimitedBody(context.Request.Body, limit);
                    context.Request.Body = watched;
                    await next(context);
                    if (watched.Exceeded && !context.Response.HasStarted)
                    {
                        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                        await WriteProblemAsync(context, StatusCodes.Status413PayloadTooLarge, title);
                    }

                    return;
                }
            }

            await next(context);
        });
        app.UseRateLimiter();
        return app;
    }

    /// <summary>The body limit of <paramref name="endpoint"/> and the title of its 413: its own, or the API's.</summary>
    public static (long Bytes, string Title) LimitFor(Endpoint? endpoint, long apiLimit) =>
        endpoint?.Metadata.GetMetadata<BodySizeLimit>() is { } own ? (own.MaxBytes, own.TooLargeTitle) : (apiLimit, TooLargeTitle(apiLimit));

    /// <summary>Unsafe requests share one limit a user, searches another; other reads have none.</summary>
    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsUnsafeApiRequest(context.Request) ? Window(PartitionKey(context), limits.UnsafeRequestsPerWindow, limits)
            : IsSearch(context) ? Window($"search:{PartitionKey(context)}", limits.SearchRequestsPerWindow, limits)
            : RateLimitPartition.GetNoLimiter(string.Empty));

    private static RateLimitPartition<string> Window(string key, int permits, ApiLimitsOptions limits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromSeconds(limits.WindowSeconds),
            QueueLimit = 0,
        });

    private static bool IsSearch(HttpContext context) => context.GetEndpoint()?.Metadata.GetMetadata<SearchRateLimit>() is not null;

    private static bool IsUnsafeApiRequest(HttpRequest request) =>
        request.Path.StartsWithSegments(ApiPath)
        && !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method) || HttpMethods.IsTrace(request.Method));

    private static string PartitionKey(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
            ? $"user:{userId}"
            : $"address:{context.Connection.RemoteIpAddress}";

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string title)
    {
        // TryWrite: a client that accepts no JSON still gets the status code, with an empty body, instead of a 500.
        _ = await context.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = statusCode, Title = title },
        });
    }
}

/// <summary>
/// A request body that fails with a 413 once more than <c>limit</c> bytes have been read, and remembers that it did,
/// whatever the code that was reading it (the server's own limit, or a form reader) does with the exception.
/// </summary>
internal sealed class LimitedBody(Stream inner, long limit) : Stream
{
    private long _read;

    public bool Exceeded { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            return Count(await inner.ReadAsync(buffer, cancellationToken));
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            // The server's own limit tripped first.
            Exceeded = true;
            throw;
        }
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        try
        {
            return Count(inner.Read(buffer));
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            Exceeded = true;
            throw;
        }
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private int Count(int read)
    {
        _read += read;
        if (_read > limit)
        {
            Exceeded = true;
            throw new BadHttpRequestException("The request body is too large.", StatusCodes.Status413PayloadTooLarge);
        }

        return read;
    }
}
