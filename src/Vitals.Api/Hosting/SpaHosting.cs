using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Vitals.Api.Hosting;

/// <summary>
/// Serves the Angular client that <c>dotnet publish</c> puts in wwwroot (spec 3): its files, and index.html for every
/// other path without a file extension, so a deep link such as /systems/42 opens the app there. Paths under /api,
/// /openapi and /scalar never fall back to the app: they keep their own 404s. Without a built client in wwwroot (dotnet
/// run in Development, where SpaProxy starts the Angular dev server, and the tests) nothing is served. index.html is
/// never cached, so a new release is picked up at once; files whose names carry the build's content hash
/// (<c>main-NMDA75MU.js</c>) are cached for a year. Only GET and HEAD get index.html.
/// </summary>
public static partial class SpaHosting
{
    public const string RouteConstraint = "spaRoute";

    public const string IndexFile = "index.html";

    /// <summary>First path segments the app never answers.</summary>
    public static IReadOnlyList<string> ReservedSegments { get; } = ["api", "openapi", "scalar"];

    public static IServiceCollection AddVitalsSpa(this IServiceCollection services) =>
        services.Configure<RouteOptions>(options => options.SetParameterPolicy<SpaRouteConstraint>(RouteConstraint));

    /// <summary>True when the path's first segment belongs to the API or its reference.</summary>
    public static bool IsReserved(string? path)
    {
        var first = (path ?? string.Empty).TrimStart('/').Split('/', 2)[0];
        return ReservedSegments.Contains(first, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The client's files. Call before authentication: they are public, like the sign-in page they make up.</summary>
    public static WebApplication UseVitalsSpaFiles(this WebApplication app)
    {
        if (HasClient(app))
        {
            app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = SetCaching });
        }

        return app;
    }

    /// <summary>index.html for the app's own routes. Call after the API's endpoints.</summary>
    public static WebApplication MapVitalsSpa(this WebApplication app)
    {
        if (HasClient(app))
        {
            app.MapFallbackToFile($"{{*path:nonfile:{RouteConstraint}}}", IndexFile, new StaticFileOptions { OnPrepareResponse = SetCaching })
                .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
        }

        return app;
    }

    private static bool HasClient(WebApplication app) =>
        app.Environment.WebRootFileProvider is not NullFileProvider && app.Environment.WebRootFileProvider.GetFileInfo(IndexFile).Exists;

    /// <summary>The Cache-Control a file of the client gets: none for index.html, a year for hashed names, the browser's own rules otherwise.</summary>
    public static string? CacheControlFor(string fileName) =>
        string.Equals(fileName, IndexFile, StringComparison.OrdinalIgnoreCase) ? "no-cache"
        : HashedName().IsMatch(fileName) ? "public, max-age=31536000, immutable"
        : null;

    private static void SetCaching(StaticFileResponseContext context)
    {
        if (CacheControlFor(context.File.Name) is { } cacheControl)
        {
            context.Context.Response.Headers.CacheControl = cacheControl;
        }
    }

    /// <summary>The Angular build's output hashing: a dash and 8 upper-case letters or digits before the extension.</summary>
    [GeneratedRegex("-[A-Z0-9]{8}\\.[a-z0-9]+$")]
    private static partial Regex HashedName();
}

/// <summary>Matches a catch-all route value that is not under /api, /openapi or /scalar.</summary>
public sealed class SpaRouteConstraint : IRouteConstraint
{
    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        !SpaHosting.IsReserved(values.TryGetValue(routeKey, out var value) ? value as string : null);
}
