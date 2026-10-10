using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Users;

namespace Vitals.Api.Endpoints;

public static class AuthEndpoints
{
    public const string IncorrectTitle = "The user name or password is incorrect.";
    public const string LockedOutTitle = "This account is locked after too many failed sign-ins. Try again in 15 minutes, or ask an administrator to reset the password.";
    public const string InactiveTitle = "This account is deactivated. Ask an administrator to activate it.";

    /// <summary>
    /// Every refused password sign-in while sign-in is SSO only (the SSO spec, 3.5 choice 1): one answer, a 403, whether
    /// the account exists, the password is right or the account is an Administrator's.
    /// </summary>
    public const string PasswordRefusedTitle = "VITALS couldn’t sign you in with a password.";

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/antiforgery", (HttpContext context) =>
            {
                AntiforgeryTokens.Issue(context);
                return TypedResults.NoContent();
            })
            .AllowAnonymous()
            .Produces(StatusCodes.Status204NoContent)
            .WithName("GetAntiforgeryToken")
            .WithSummary("Sets the XSRF-TOKEN cookie. Send its value in the X-XSRF-TOKEN header on every POST, PUT and DELETE.");

        auth.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .Produces<MeResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .WithName("Login")
            .WithSummary("Signs in with a user name and password. The response carries a new XSRF-TOKEN cookie. While sign-in is SSO only, only an active Administrator with a password can, and every refusal is the same 403. Every attempt is sign-in activity in the audit log (a user name nobody has only by its first two characters and its length).");

        auth.MapGet("/sign-in-options", async (HttpContext context, SignInSettingsService settings, MicrosoftSignIn microsoft, CancellationToken cancellationToken) =>
            {
                var state = await settings.StateAsync(cancellationToken);
                var mode = state.Settings.Values.Mode;
                return mode == AuthMode.Local
                    ? TypedResults.Ok(new SignInOptionsResponse(mode, false, null, null))
                    : TypedResults.Ok(new SignInOptionsResponse(mode, state.Ready, state.Settings.Values.TenantName, microsoft.RememberedAccount(context.Request)));
            })
            .AllowAnonymous()
            .Produces<SignInOptionsResponse>()
            .WithName("GetSignInOptions")
            .WithSummary("How people sign in, for the sign-in page: the mode (local, hybrid or sso), whether Microsoft sign-in can start, the tenant's name, and the Microsoft account the last refused Microsoft sign-in in this browser named.");

        auth.MapGet("/microsoft", StartMicrosoftAsync)
            .AllowAnonymous()
            .Produces(StatusCodes.Status302Found)
            .WithName("SignInWithMicrosoft")
            .WithSummary("Starts a Microsoft sign-in: a redirect to Microsoft Entra ID, which sends the browser back to /signin-oidc and then to returnUrl (a path inside VITALS), or to the sign-in page saying why not. prompt=select_account asks Microsoft to offer another account. Open it in the browser; it isn't for scripts.");

        auth.MapPost("/logout", LogoutAsync)
            .Produces(StatusCodes.Status204NoContent)
            .WithName("Logout")
            .WithSummary("Signs out of every session. The response carries a new XSRF-TOKEN cookie.");

        var me = api.MapGroup("/me").WithTags("Me");

        me.MapGet("", GetMeAsync)
            .Produces<MeResponse>()
            .WithName("GetMe")
            .WithSummary("The signed-in user, with every role they have.");

        me.MapGet("/preferences", async (ICurrentUser user, UserPreferencesService preferences, CancellationToken cancellationToken) =>
                TypedResults.Ok(await preferences.GetAsync(user.UserId!.Value, cancellationToken)))
            .Produces<JsonObject>()
            .WithName("GetPreferences")
            .WithSummary("The signed-in user's preferences: theme, page sizes and any keys the client stored.");

        me.MapPut("/preferences", async (JsonObject body, ICurrentUser user, UserPreferencesService preferences, CancellationToken cancellationToken) =>
                ApiResults.Ok(await preferences.UpdateAsync(user.UserId!.Value, body, cancellationToken)))
            .Produces<JsonObject>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("UpdatePreferences")
            .WithSummary("Replaces the signed-in user's preferences. Keys the server does not know are kept as sent.");

        me.MapPost("/password", ChangePasswordAsync)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ChangeOwnPassword")
            .WithSummary("Changes the signed-in user's own password, given the current one (a wrong one counts towards the lockout). Every other session of the user ends; this one goes on. The response carries a new XSRF-TOKEN cookie.");

        return api;
    }

    private static async Task<IResult> StartMicrosoftAsync(HttpContext context, EntraSettingsCache cache, ILoggerFactory loggers, string? returnUrl = null, string? prompt = null)
    {
        var target = ReturnUrls.Safe(returnUrl);
        var state = cache.Current;
        if (state is null || state.Settings.Values.Mode == AuthMode.Local)
        {
            return Results.Redirect(ReturnUrls.ToSignIn(target, null));
        }

        if (!state.Ready)
        {
            loggers.CreateLogger(typeof(AuthEndpoints)).LogWarning("A Microsoft sign-in couldn’t start: the sign-in settings aren’t complete. {Problem}", state.SecretProblem);
            return Results.Redirect(ReturnUrls.ToSignIn(target, EntraEvents.Unavailable));
        }

        var properties = new OpenIdConnectChallengeProperties { RedirectUri = target };
        if (string.Equals(prompt, "select_account", StringComparison.Ordinal))
        {
            properties.Prompt = prompt;
        }

        try
        {
            await context.ChallengeAsync(EntraSignIn.Scheme, properties);
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            // The tenant's metadata couldn't be fetched: Microsoft isn't answering (or the settings point nowhere).
            loggers.CreateLogger(typeof(AuthEndpoints)).LogWarning("A Microsoft sign-in couldn’t start: {Problem}", ex.Message);
            return Results.Redirect(ReturnUrls.ToSignIn(target, EntraEvents.Unavailable));
        }

        return Results.Empty;
    }

    private static async Task<Results<Ok<MeResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        HttpContext context,
        UserManager<VitalsUser> users,
        SignInManager<VitalsUser> signIn,
        DummyPasswordCheck dummy,
        SignInSettingsService settings,
        SignInLog log,
        VitalsDbContext db,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        // While sign-in is SSO only, a password is only for an Administrator when Microsoft isn't working (break-glass).
        var ssoOnly = (await settings.GetAsync(context.RequestAborted)).Values.Mode == AuthMode.Sso;
        var user = string.IsNullOrWhiteSpace(request.UserName) ? null : await users.FindByNameAsync(request.UserName.Trim());
        if (user is null || string.IsNullOrEmpty(request.Password))
        {
            // An unknown name takes as long as a wrong password, so the time does not tell which names exist.
            if (user is null && !string.IsNullOrEmpty(request.Password))
            {
                dummy.Verify(users.PasswordHasher, request.Password);
            }

            // Every attempt that named someone is sign-in activity: a name nobody has only by its first characters.
            if (user is not null)
            {
                await log.WrongPasswordAsync(user, null);
            }
            else if (!string.IsNullOrWhiteSpace(request.UserName))
            {
                await log.UnknownNameAsync(request.UserName);
            }

            return ssoOnly ? RefusedPassword() : Refused(IncorrectTitle);
        }

        var lockedBefore = await users.IsLockedOutAsync(user);
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            await log.LockedOutAsync(user, await users.GetLockoutEndDateAsync(user), lockedBefore);
        }
        else if (!result.Succeeded)
        {
            await log.WrongPasswordAsync(user, await users.GetAccessFailedCountAsync(user));
        }

        if (ssoOnly)
        {
            // The role is read whatever the password, so the time taken doesn't tell a right password from a wrong one.
            var administrator = await users.IsInRoleAsync(user, Roles.Administrator);
            if (!result.Succeeded || !user.IsActive || !administrator)
            {
                if (result.Succeeded)
                {
                    await log.RefusedAsync(user, SignInLog.Password, new JsonObject { ["reason"] = user.IsActive ? "passwordsOff" : "deactivated" });
                }

                return RefusedPassword();
            }
        }

        if (result.IsLockedOut)
        {
            return Refused(LockedOutTitle);
        }

        if (!result.Succeeded)
        {
            return Refused(IncorrectTitle);
        }

        // Only someone who knows the password learns that the account is deactivated.
        if (!user.IsActive)
        {
            await log.RefusedAsync(user, SignInLog.Password, new JsonObject { ["reason"] = "deactivated" });
            return Refused(InactiveTitle);
        }

        await signIn.SignInAsync(user, isPersistent: false);

        // Written straight to the row: it neither changes the account's concurrency stamp (an Administrator's edit at
        // the same moment still succeeds) nor writes an audit event; the sign-in log says it.
        var now = time.GetUtcNow().UtcDateTime;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(setters => setters.SetProperty(u => u.LastSignInAt, now).SetProperty(u => u.LastSignInWith, SignInMethod.Password));

        // Break-glass: a password sign-in while sign-in is SSO only says so, and is logged as a warning too.
        await log.SignedInAsync(user, SignInLog.Password, ssoOnly ? new JsonObject { ["mode"] = "sso" } : null);
        if (ssoOnly)
        {
            loggers.CreateLogger(typeof(AuthEndpoints)).LogWarning("{User} signed in with a VITALS password while sign-in is SSO only.", user.UserName);
        }

        // The antiforgery token is bound to the user, so issue one for the user who just signed in.
        context.User = await signIn.CreateUserPrincipalAsync(user);
        AntiforgeryTokens.Issue(context);
        return TypedResults.Ok(await MeAsync(users, user));
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        HttpContext context,
        ICurrentUser user,
        UserAdministration admin,
        UserManager<VitalsUser> users,
        SignInManager<VitalsUser> signIn,
        CancellationToken cancellationToken)
    {
        var result = await admin.ChangeOwnPasswordAsync(user.UserId!.Value, request, cancellationToken);
        if (!result.IsOk)
        {
            return ApiResults.Problem(result);
        }

        // The new security stamp ends every session, this one too: sign it in again, and issue a token for it.
        if (await users.FindByIdAsync(result.Value.ToString()) is { } changed)
        {
            await signIn.SignInAsync(changed, isPersistent: false);
            context.User = await signIn.CreateUserPrincipalAsync(changed);
            AntiforgeryTokens.Issue(context);
        }

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> LogoutAsync(HttpContext context, UserManager<VitalsUser> users, SignInManager<VitalsUser> signIn, SignInLog log)
    {
        // A new security stamp ends every session of this user. The cookie is renewed on every response, so without it
        // a request still in flight could hand the browser a valid cookie again after it signed out.
        if (await users.GetUserAsync(context.User) is { } user)
        {
            await users.UpdateSecurityStampAsync(user);
            await log.SignedOutAsync(user);
        }

        await signIn.SignOutAsync();
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        AntiforgeryTokens.Issue(context);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> GetMeAsync(HttpContext context, UserManager<VitalsUser> users) =>
        await users.GetUserAsync(context.User) is { } user
            ? TypedResults.Ok(await MeAsync(users, user))
            : TypedResults.Unauthorized();

    private static async Task<MeResponse> MeAsync(UserManager<VitalsUser> users, VitalsUser user) =>
        new(user.Id, user.UserName!, user.DisplayName, user.Email, Roles.Effective(await users.GetRolesAsync(user)));

    private static ProblemHttpResult Refused(string title) => TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: title);

    private static ProblemHttpResult RefusedPassword() => TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: PasswordRefusedTitle);
}
