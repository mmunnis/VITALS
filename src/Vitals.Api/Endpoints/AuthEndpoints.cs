using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Users;

namespace Vitals.Api.Endpoints;

public static class AuthEndpoints
{
    public const string IncorrectTitle = "The user name or password is incorrect.";
    public const string LockedOutTitle = "This account is locked after too many failed sign-ins. Try again in 15 minutes, or ask an administrator to reset the password.";
    public const string InactiveTitle = "This account is deactivated. Ask an administrator to activate it.";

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
            .WithName("Login")
            .WithSummary("Signs in with a user name and password. The response carries a new XSRF-TOKEN cookie.");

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

    private static async Task<Results<Ok<MeResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        HttpContext context,
        UserManager<VitalsUser> users,
        SignInManager<VitalsUser> signIn,
        DummyPasswordCheck dummy,
        VitalsDbContext db,
        TimeProvider time)
    {
        var user = string.IsNullOrWhiteSpace(request.UserName) ? null : await users.FindByNameAsync(request.UserName.Trim());
        if (user is null || string.IsNullOrEmpty(request.Password))
        {
            // An unknown name takes as long as a wrong password, so the time does not tell which names exist.
            if (user is null && !string.IsNullOrEmpty(request.Password))
            {
                dummy.Verify(users.PasswordHasher, request.Password);
            }

            return Refused(IncorrectTitle);
        }

        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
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
            return Refused(InactiveTitle);
        }

        await signIn.SignInAsync(user, isPersistent: false);

        // Written straight to the row: it neither changes the account's concurrency stamp (an Administrator's edit at
        // the same moment still succeeds) nor writes an audit event.
        var now = time.GetUtcNow().UtcDateTime;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(setters => setters.SetProperty(u => u.LastSignInAt, now));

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

    private static async Task<NoContent> LogoutAsync(HttpContext context, UserManager<VitalsUser> users, SignInManager<VitalsUser> signIn)
    {
        // A new security stamp ends every session of this user. The cookie is renewed on every response, so without it
        // a request still in flight could hand the browser a valid cookie again after it signed out.
        if (await users.GetUserAsync(context.User) is { } user)
        {
            await users.UpdateSecurityStampAsync(user);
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
}
