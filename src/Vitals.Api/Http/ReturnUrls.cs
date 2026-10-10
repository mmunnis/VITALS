namespace Vitals.Api.Http;

/// <summary>
/// Where to go after signing in, across the Microsoft round trip: the client's rules (safeReturnUrl in
/// client/src/app/auth/auth.guard.ts) on the server. Only a path inside the app counts; anything else, another site, a
/// protocol-relative URL, a control character, a space or a backslash (which a browser reads as a slash), or an escaped
/// slash or backslash at the start, is the start page.
/// </summary>
public static class ReturnUrls
{
    public const string SignInPage = "/sign-in";

    public static string Safe(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//", StringComparison.Ordinal)
            || returnUrl.StartsWith("/%2f", StringComparison.OrdinalIgnoreCase) || returnUrl.StartsWith("/%5c", StringComparison.OrdinalIgnoreCase)
            || returnUrl.Any(c => c <= ' ' || c == '\u007f' || c == '\\'))
        {
            return "/";
        }

        return returnUrl;
    }

    /// <summary>The sign-in page, saying why (<paramref name="microsoft"/>, when there is something to say) and keeping where the person was going.</summary>
    public static string ToSignIn(string returnUrl, string? microsoft)
    {
        var query = new List<string>();
        if (microsoft is not null)
        {
            query.Add($"microsoft={Uri.EscapeDataString(microsoft)}");
        }

        if (Safe(returnUrl) is var target && target != "/")
        {
            query.Add($"returnUrl={Uri.EscapeDataString(target)}");
        }

        return query.Count == 0 ? SignInPage : $"{SignInPage}?{string.Join('&', query)}";
    }
}
