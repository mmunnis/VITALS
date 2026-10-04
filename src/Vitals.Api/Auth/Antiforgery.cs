using Microsoft.AspNetCore.Antiforgery;

namespace Vitals.Api.Auth;

/// <summary>
/// Antiforgery for a cookie-authenticated JSON API (spec 5), in the shape Angular's built-in XSRF support expects:
/// GET auth/antiforgery puts the request token in the XSRF-TOKEN cookie (readable by scripts), and every unsafe
/// request sends it back in the X-XSRF-TOKEN header. The matching cookie token is HttpOnly. Tokens are bound to the
/// signed-in user, so login and logout responses carry a fresh XSRF-TOKEN cookie (and the client may fetch one again).
/// </summary>
public static class AntiforgeryTokens
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-XSRF-TOKEN";

    /// <summary>Issues a request token for <see cref="HttpContext.User"/> as it is now, in the XSRF-TOKEN cookie.</summary>
    public static void Issue(HttpContext context)
    {
        var tokens = context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context);
        context.Response.Cookies.Append(CookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }
}

/// <summary>Refuses unsafe requests (anything but GET, HEAD, OPTIONS and TRACE) without a valid antiforgery token.</summary>
public sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public const string Title = "The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        var safe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);
        if (!safe && !await antiforgery.IsRequestValidAsync(context.HttpContext))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: Title);
        }

        return await next(context);
    }
}
