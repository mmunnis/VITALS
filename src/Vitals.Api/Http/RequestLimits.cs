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

    public int WindowSeconds { get; set; } = 60;
}

/// <summary>
/// Endpoint metadata for a body limit of its own (attachment uploads), instead of Api:Limits:MaxRequestBodyBytes,
/// with the title of its 413.
/// </summary>
public sealed record BodySizeLimit(long MaxBytes, string TooLargeTitle);

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited. An endpoint with <see cref="BodySizeLimit"/>
/// metadata has that limit instead of the API's.
/// </summary>
public static class RequestLimits
{
    public const string ApiPath = "/api/v1";
    public const string TooManyTitle = "Too many changes in a short time. Wait a moment and try again.";

    /// <summary>The 413 message. The figure is formatted the same way whatever the server's culture.</summary>
    public static string TooLargeTitle(long limitBytes) =>
        string.Create(CultureInfo.InvariantCulture, $"The request is larger than the limit of {limitBytes / 1024:N0} KB.");

    public static IServiceCollection AddVitalsRequestLimits(this IServiceCollection services)
    {
        services.AddOptions<ApiLimitsOptions>()
            .BindConfiguration(ApiLimitsOptions.Section)
            .Validate(o => o.MaxRequestBodyBytes >= 1024, $"{ApiLimitsOptions.Section}:MaxRequestBodyBytes must be at least 1024.")
            .Validate(o => o.UnsafeRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:UnsafeRequestsPerWindow must be at least 1.")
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

                await WriteProblemAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, TooManyTitle);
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
            }

            await next(context);
        });
        app.UseRateLimiter();
        return app;
    }

    /// <summary>The body limit of <paramref name="endpoint"/> and the title of its 413: its own, or the API's.</summary>
    public static (long Bytes, string Title) LimitFor(Endpoint? endpoint, long apiLimit) =>
        endpoint?.Metadata.GetMetadata<BodySizeLimit>() is { } own ? (own.MaxBytes, own.TooLargeTitle) : (apiLimit, TooLargeTitle(apiLimit));

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsUnsafeApiRequest(context.Request)
                ? RateLimitPartition.GetFixedWindowLimiter(PartitionKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.UnsafeRequestsPerWindow,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0,
                })
                : RateLimitPartition.GetNoLimiter(string.Empty));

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
