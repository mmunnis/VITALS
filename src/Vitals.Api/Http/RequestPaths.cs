namespace Vitals.Api.Http;

/// <summary>What a request path belongs to.</summary>
public enum PathArea
{
    /// <summary>The Angular client (and anything unknown).</summary>
    App,

    /// <summary>The API and the OpenAPI document: <c>/api</c> and <c>/openapi</c>.</summary>
    Api,

    /// <summary>The API reference: <c>/scalar</c>.</summary>
    Reference,
}

/// <summary>
/// The one place that decides whether a path belongs to the API, its reference or the app, so the security headers and
/// the client's fallback to index.html never disagree. The first segment decides, read the way a browser or a file system
/// might: leading slashes (or backslashes) are skipped, a <c>;…</c> suffix (path parameters) is dropped, trailing dots
/// and spaces are dropped (Windows ignores them), and case does not matter. So <c>//api/v1/x</c>, <c>/api./v1/x</c>
/// and <c>/api;x/v1/x</c> are all the API's.
/// </summary>
public static class RequestPaths
{
    public static PathArea Classify(string? path)
    {
        var rest = (path ?? string.Empty).TrimStart('/', '\\');
        var end = rest.AsSpan().IndexOfAny('/', '\\');
        var segment = end < 0 ? rest.AsSpan() : rest.AsSpan(0, end);
        var parameters = segment.IndexOf(';');
        if (parameters >= 0)
        {
            segment = segment[..parameters];
        }

        segment = segment.TrimEnd(". ");

        return segment.Equals("scalar", StringComparison.OrdinalIgnoreCase) ? PathArea.Reference
            : segment.Equals("api", StringComparison.OrdinalIgnoreCase) || segment.Equals("openapi", StringComparison.OrdinalIgnoreCase) ? PathArea.Api
            : PathArea.App;
    }

    /// <summary>True when the path belongs to the API or its reference, never to the app.</summary>
    public static bool IsReserved(string? path) => Classify(path) != PathArea.App;

    /// <summary>
    /// True when the request target as the client wrote it hides a slash or a backslash in an escape (<c>%2F</c>,
    /// <c>%5C</c>): the server keeps those escaped, so a path such as <c>/api%2Fv1%2Fhealth</c> would look like one odd
    /// segment, and a proxy or browser in front may read it as separators. The app never answers them. (Callers check the
    /// raw target and the parsed path: both keep these escapes, and a test host does not set the raw target.)
    /// </summary>
    public static bool HasEncodedSeparator(string? target)
    {
        if (string.IsNullOrEmpty(target))
        {
            return false;
        }

        var query = target.IndexOf('?', StringComparison.Ordinal);
        var path = query < 0 ? target : target[..query];
        return path.Contains("%2f", StringComparison.OrdinalIgnoreCase) || path.Contains("%5c", StringComparison.OrdinalIgnoreCase);
    }
}
