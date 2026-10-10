using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Vitals.Data.Settings;

namespace Vitals.Api.Auth;

/// <summary>
/// The sign-in settings this server's OpenID Connect handler runs on (the SSO spec, 3.2: "changes take effect without a
/// restart"). Before each Microsoft sign-in starts and when Microsoft sends the browser back, <see cref="RefreshAsync"/>
/// reads the settings' version (one row); when another Administrator, on any server, saved since, it reads them again
/// and drops the handler's options, which <see cref="EntraOpenIdOptions"/> then builds afresh from them.
/// </summary>
public sealed class EntraSettingsCache(IOptionsMonitorCache<OpenIdConnectOptions> options)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SignInState? _state;
    private long _version = -1;

    /// <summary>The settings as last read: null until the first Microsoft sign-in.</summary>
    public SignInState? Current => _state;

    /// <summary>The settings in force, read again when their version moved.</summary>
    public async Task<SignInState> RefreshAsync(SignInSettingsService service, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(service);
        var version = await service.VersionAsync(cancellationToken);
        if (_state is { } known && version == _version)
        {
            return known;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_state is null || version != _version)
            {
                _state = await service.StateAsync(cancellationToken);
                _version = _state.Settings.Version;
                options.TryRemove(EntraSignIn.Scheme);
            }

            return _state;
        }
        finally
        {
            _gate.Release();
        }
    }
}

public static class EntraSettingsMiddleware
{
    /// <summary>
    /// Brings the sign-in settings up to date before the authentication middleware creates the OpenID Connect handler,
    /// for the two requests that use it: starting a Microsoft sign-in, and Microsoft sending the browser back. Call before
    /// UseAuthentication.
    /// </summary>
    public static IApplicationBuilder UseEntraSettings(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (path.Equals(EntraSignIn.CallbackPath, StringComparison.OrdinalIgnoreCase) || path.Equals(EntraSignIn.ChallengePath, StringComparison.OrdinalIgnoreCase))
            {
                var services = context.RequestServices;
                await services.GetRequiredService<EntraSettingsCache>().RefreshAsync(services.GetRequiredService<SignInSettingsService>(), context.RequestAborted);
            }

            await next(context);
        });
}
