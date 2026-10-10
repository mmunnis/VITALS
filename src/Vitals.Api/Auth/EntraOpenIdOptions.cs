using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Vitals.Api.Auth;

/// <summary>
/// The OpenID Connect handler's options, built from the sign-in settings in force (<see cref="EntraSettingsCache"/>):
/// Entra ID's tenant-specific v2.0 authority, the authorization code flow with PKCE, <c>openid profile email</c>, the
/// response in the query (so the correlation and nonce cookies can be SameSite=Lax, and work over plain HTTP in
/// development), and the fixed <see cref="EntraSignIn.CallbackPath"/>. The handler checks the token's issuer (the
/// configured tenant only), audience, signature and lifetime; <see cref="EntraEvents"/> does the rest. Until the settings
/// are complete, the options point at a tenant that doesn't exist, and no sign-in starts.
/// </summary>
public sealed class EntraOpenIdOptions(EntraSettingsCache cache, EntraBackchannel backchannel, IWebHostEnvironment environment) : IConfigureNamedOptions<OpenIdConnectOptions>
{
    /// <summary>The tenant and client the options name until the settings are complete: never asked for anything.</summary>
    public const string NotSetUp = "00000000-0000-0000-0000-000000000000";

    public void Configure(OpenIdConnectOptions options) => Configure(Options.DefaultName, options);

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (name != EntraSignIn.Scheme)
        {
            return;
        }

        var state = cache.Current;
        var values = state?.Settings.Values;
        var instance = values?.Instance ?? Data.Settings.SignInSettingsValues.MicrosoftInstance;
        var tenant = values?.TenantId ?? NotSetUp;
        options.Authority = $"{instance}{tenant}/v2.0";
        options.ClientId = values?.ClientId ?? NotSetUp;
        options.ClientSecret = state?.ClientSecret;
        options.CallbackPath = EntraSignIn.CallbackPath;
        options.SignInScheme = IdentityConstants.ExternalScheme;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.DisableTelemetry = true;
        options.EventsType = typeof(EntraEvents);

        // Behind the Microsoft round trip, the correlation and nonce cookies must come back on a top-level GET.
        var secure = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = secure;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = secure;

        var https = instance.StartsWith(Uri.UriSchemeHttps + "://", StringComparison.OrdinalIgnoreCase);
        options.RequireHttpsMetadata = https;
        options.Backchannel = backchannel.CreateClient();
        options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            $"{options.Authority}/.well-known/openid-configuration",
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever(options.Backchannel) { RequireHttps = https })
        {
            // After Microsoft didn't answer, ask again at the next sign-in rather than in five minutes.
            RefreshInterval = TimeSpan.FromSeconds(1),
        };
        options.TokenValidationParameters.ValidAudience = options.ClientId;
        options.TokenValidationParameters.NameClaimType = "name";
    }
}
