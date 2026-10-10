namespace Vitals.Api.Auth;

/// <summary>Signing in with Microsoft Entra ID (the SSO spec, 3.1): the authentication scheme and its fixed callback path.</summary>
public static class EntraSignIn
{
    /// <summary>The OpenID Connect scheme's name.</summary>
    public const string Scheme = "Microsoft";

    /// <summary>Where Microsoft sends the browser back, on every server (the redirect URI is the public address followed by this).</summary>
    public const string CallbackPath = "/signin-oidc";

    /// <summary>Where the sign-in page sends the browser to start a Microsoft sign-in (GET auth/microsoft).</summary>
    public const string ChallengePath = "/api/v1/auth/microsoft";
}
