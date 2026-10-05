namespace Vitals.Api.Http;

/// <summary>
/// Headers that tell the browser what VITALS's responses may do. Every response gets <c>X-Content-Type-Options:
/// nosniff</c>, <c>X-Frame-Options: DENY</c>, <c>Referrer-Policy: same-origin</c>, <c>Cross-Origin-Opener-Policy:
/// same-origin</c>, a <c>Permissions-Policy</c> that switches off the browser features VITALS never uses, and a
/// Content-Security-Policy (which of the three below is decided by <see cref="RequestPaths"/>, as for the client's
/// fallback):
/// <list type="bullet">
/// <item>the app's pages and files may load scripts, fonts, images and data only from VITALS itself (Angular adds
/// component styles inline, so styles may be inline);</item>
/// <item>API responses, the OpenAPI document included, may load nothing;</item>
/// <item>the API reference (Scalar) may also run its inline scripts and load its fonts from fonts.scalar.com, but still
/// talks only to VITALS and can't be framed.</item>
/// </list>
/// A header an endpoint sets itself (an attachment download's sandbox) is kept.
/// </summary>
public static class SecurityHeaders
{
    public const string AppPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; "
        + "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public const string PermissionsPolicy = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";

    public const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'";

    public const string ReferencePolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; "
        + "font-src 'self' data: https://fonts.scalar.com; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Call first, so every response, errors included, carries the headers.</summary>
    public static IApplicationBuilder UseVitalsSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.TryAdd("X-Content-Type-Options", "nosniff");
                headers.TryAdd("X-Frame-Options", "DENY");
                headers.TryAdd("Referrer-Policy", "same-origin");
                headers.TryAdd("Cross-Origin-Opener-Policy", "same-origin");
                headers.TryAdd("Permissions-Policy", PermissionsPolicy);
                headers.TryAdd("Content-Security-Policy", PolicyFor(context.Request.Path));

                return Task.CompletedTask;
            });
            return next(context);
        });

    /// <summary>The Content-Security-Policy for a path: the reference's for /scalar, the API's for /api and /openapi, the app's for the rest.</summary>
    public static string PolicyFor(PathString path) => RequestPaths.Classify(path.Value) switch
    {
        PathArea.Reference => ReferencePolicy,
        PathArea.Api => ApiPolicy,
        _ => AppPolicy,
    };
}
