using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Vitals.Api.Http;

namespace Vitals.Api.Hosting;

/// <summary>
/// Serves the Angular client that <c>dotnet publish</c> puts in wwwroot (spec 3): its files, and index.html for every
/// other path without a file extension, so a deep link such as /systems/42 opens the app there. Paths under /api,
/// /openapi and /scalar never fall back to the app: they keep their own 404s. Without a built client in wwwroot (dotnet
/// run in Development, where SpaProxy starts the Angular dev server, and the tests) nothing is served. index.html is
/// never cached, so a new release is picked up at once; the build's own files, whose names carry a content hash
/// (<c>main-NMDA75MU.js</c>), are cached for a year. Only GET and HEAD get index.html.
/// </summary>
public static partial class SpaHosting
{
    public const string RouteConstraint = "spaRoute";

    public const string IndexFile = "index.html";

    /// <summary>The export stylesheet, built unhashed for the Export theme page's preview (angular.json, bundle "export-preview").</summary>
    public const string ExportPreviewFile = "export-preview.css";

    public static IServiceCollection AddVitalsSpa(this IServiceCollection services) =>
        services.Configure<RouteOptions>(options => options.SetParameterPolicy<SpaRouteConstraint>(RouteConstraint));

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

    /// <summary>
    /// The Cache-Control a file of the client gets, by its path under wwwroot: none for index.html and for
    /// export-preview.css (the export stylesheet the Export theme page links, unhashed, so a new version must be fetched
    /// again), a year for the build's own hashed outputs (<c>main-</c>, <c>chunk-</c>, <c>styles-</c> and
    /// <c>polyfills-</c> files in the root, and the hashed files under <c>media/</c>), the browser's own rules for
    /// anything else, such as a hand-named <c>logo-DARKMODE.svg</c> that could change under the same name.
    /// </summary>
    public static string? CacheControlFor(string relativePath)
    {
        var path = relativePath.TrimStart('/');
        return string.Equals(path, IndexFile, StringComparison.OrdinalIgnoreCase) || string.Equals(path, ExportPreviewFile, StringComparison.OrdinalIgnoreCase) ? "no-cache"
            : BuildOutput().IsMatch(path) ? "public, max-age=31536000, immutable"
            : null;
    }

    private static void SetCaching(StaticFileResponseContext context)
    {
        // The fallback answers any app route with index.html, so that file is known by its name, and the others by the request path.
        var path = string.Equals(context.File.Name, IndexFile, StringComparison.OrdinalIgnoreCase) ? IndexFile : context.Context.Request.Path.Value ?? string.Empty;
        if (CacheControlFor(path) is { } cacheControl)
        {
            context.Context.Response.Headers.CacheControl = cacheControl;
        }
    }

    /// <summary>The Angular build's hashed outputs: a dash and 8 upper-case letters or digits before the extension, with the build's prefixes in the root or anywhere under media/.</summary>
    [GeneratedRegex("^((main|chunk|styles|polyfills)-[A-Z0-9]{8}\\.[a-z0-9]+|media/[^/]+-[A-Z0-9]{8}\\.[a-z0-9]+)$")]
    private static partial Regex BuildOutput();
}

/// <summary>
/// Matches a catch-all route value that is the app's: not under /api, /openapi or /scalar (as <see cref="RequestPaths"/>
/// reads the path), and not written with an escaped slash or backslash.
/// </summary>
public sealed class SpaRouteConstraint : IRouteConstraint
{
    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        !RequestPaths.IsReserved(values.TryGetValue(routeKey, out var value) ? value as string : null)
        && !RequestPaths.HasEncodedSeparator(httpContext?.Features.Get<IHttpRequestFeature>()?.RawTarget)
        && !RequestPaths.HasEncodedSeparator(httpContext?.Request.Path.Value);
}
