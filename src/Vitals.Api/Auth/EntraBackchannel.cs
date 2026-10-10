namespace Vitals.Api.Auth;

/// <summary>
/// How VITALS talks to Microsoft Entra ID from the server: the OpenID Connect handler's metadata, keys and code
/// redemption, and the Sign-in page's connection test. One handler for the process; the tests put a fake provider in its
/// place, so they never contact Microsoft.
/// </summary>
public sealed class EntraBackchannel(HttpMessageHandler handler)
{
    /// <summary>How long VITALS waits for Microsoft before saying it isn't answering.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public HttpMessageHandler Handler { get; } = handler;

    /// <summary>A client over the shared handler (the handler outlives it).</summary>
    public HttpClient CreateClient() => new(Handler, disposeHandler: false) { Timeout = Timeout };
}
