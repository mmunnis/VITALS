using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Vitals.Api.Http;
using Vitals.Data.Settings;

namespace Vitals.Api.Auth;

/// <summary>
/// What happens when Microsoft sends the browser back to <see cref="EntraSignIn.CallbackPath"/>: a validated token goes to
/// <see cref="MicrosoftSignIn"/>, which signs the person in (the browser goes where it was going) or refuses (the sign-in
/// page says why). Cancelling at Microsoft, a token from another tenant and Microsoft not answering go to the sign-in
/// page too, never to an error page. The handler's own external cookie is never written.
/// </summary>
public sealed class EntraEvents(MicrosoftSignIn signIn, EntraSettingsCache cache, IWebHostEnvironment environment, ILogger<EntraEvents> logger) : OpenIdConnectEvents
{
    /// <summary>The sign-in page's words for a sign-in that didn't finish, and for Microsoft not answering.</summary>
    public const string Cancelled = "cancelled";

    public const string Unavailable = "unavailable";

    public override async Task TicketReceived(TicketReceivedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var returnUrl = ReturnUrls.Safe(context.ReturnUri);
        context.HandleResponse();
        if (cache.Current is not { Ready: true } state || state.Settings.Values.Mode == AuthMode.Local)
        {
            logger.LogWarning("A Microsoft sign-in came back after Microsoft sign-in was turned off; nobody was signed in.");
            context.Response.Redirect(ReturnUrls.ToSignIn(returnUrl, Cancelled));
            return;
        }

        var outcome = await signIn.CompleteAsync(context.Principal!, state, context.HttpContext.RequestAborted);
        if (outcome.Refusal is { } refusal)
        {
            if (outcome.Email is { } email)
            {
                signIn.RememberAccount(context.Response, email, Secure(context.Request));
            }

            context.Response.Redirect(ReturnUrls.ToSignIn(returnUrl, MicrosoftSignIn.Word(refusal)));
            return;
        }

        context.Response.Cookies.Delete(MicrosoftSignIn.AccountCookie);
        context.Response.Redirect(returnUrl);
    }

    /// <summary>The person cancelled at Microsoft (or declined consent): nothing changed.</summary>
    public override Task AccessDenied(AccessDeniedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.Redirect(ReturnUrls.ToSignIn(ReturnUrls.Safe(context.ReturnUrl), Cancelled));
        context.HandleResponse();
        return Task.CompletedTask;
    }

    /// <summary>
    /// The round trip failed: a token from another tenant (its issuer isn't the configured tenant's), Microsoft not
    /// answering while the code was redeemed, or anything else (a stale or replayed callback, an error from Microsoft),
    /// which reads as a sign-in that didn't finish.
    /// </summary>
    public override async Task RemoteFailure(RemoteFailureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var returnUrl = ReturnUrls.Safe(context.Properties?.RedirectUri);
        context.HandleResponse();
        var failures = Chain(context.Failure).ToList();
        if (failures.Any(f => f is SecurityTokenInvalidIssuerException))
        {
            await signIn.OtherTenantAsync(context.HttpContext.RequestAborted);
            context.Response.Redirect(ReturnUrls.ToSignIn(returnUrl, MicrosoftSignIn.Word(MicrosoftRefusal.OtherTenant)));
            return;
        }

        var unreachable = failures.Any(f => f is HttpRequestException or TaskCanceledException or IOException);
        logger.LogWarning("A Microsoft sign-in didn’t finish: {Problem}", context.Failure?.Message);
        context.Response.Redirect(ReturnUrls.ToSignIn(returnUrl, unreachable ? Unavailable : Cancelled));
    }

    private bool Secure(HttpRequest request) => !environment.IsDevelopment() || request.IsHttps;

    private static IEnumerable<Exception> Chain(Exception? failure)
    {
        for (var e = failure; e is not null; e = e.InnerException)
        {
            yield return e;
        }
    }
}
