using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Users;

namespace Vitals.Api.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users").WithTags("Users").RequireAuthorization(Policies.CanAdminister);

        users.MapGet("", async (
                    UserAdministration admin,
                    CancellationToken cancellationToken,
                    int page = 1,
                    int pageSize = 25,
                    string? q = null,
                    string[]? role = null,
                    string? status = null,
                    string? email = null,
                    string? microsoft = null) =>
                ApiResults.Ok(await admin.ListAsync(new UserQuery(page, pageSize, q, role, status, email, microsoft), cancellationToken)))
            .Produces<UserListResponse>()
            .ProducesValidationProblem()
            .WithName("ListUsers")
            .WithSummary("Lists users by display name, one page at a time, with how many there are in all and how people sign in now. Filters: q (in the name, user name or email, ignoring case; at most 100 characters), role (the highest role: Reader, Editor or Administrator; repeat it for several), status (active, deactivated or lockedOut), email (with or without) and microsoft (linked or notLinked).");

        users.MapGet("/by-name/{userName}", async (string userName, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.GetDetailAsync(userName, cancellationToken)))
            .Produces<UserDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetUserByName")
            .WithSummary("An account's page, by user name (ignoring case): the account, its password's last change, the active records whose owner or internal support contact has its email address (what Only mine matches; at most 50), and its Microsoft sign-in: the mode, its last Microsoft sign-in and its link history (linking, unlinking and refused Microsoft sign-ins that named it; at most 20, newest first).");

        users.MapGet("/{id:guid}", async (Guid id, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.GetAsync(id, cancellationToken)))
            .Produces<UserSummary>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetUser")
            .WithSummary("One user.");

        users.MapGet("/{id:guid}/activity", async (Guid id, UserActivity activity, CancellationToken cancellationToken, int take = 20) =>
                ApiResults.Ok(await activity.RecentAsync(id, take, cancellationToken)))
            .Produces<IReadOnlyList<UserActivityResponse>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetUserActivity")
            .WithSummary("The account's last changes (take: 1 to 100, 20 unless set), newest first, from the audit log: each with what it was about. The events one save wrote are one change.");

        users.MapGet("/{id:guid}/suggested-email", async (Guid id, UserActivity activity, CancellationToken cancellationToken) =>
                ApiResults.Ok(await activity.SuggestedEmailAsync(id, cancellationToken)))
            .Produces<SuggestedEmailResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetSuggestedEmail")
            .WithSummary("For an account without an email address: the address its active records give for its name (as owner or internal support contact), and those records. Nothing when no record gives one, another account has it, or the account has an address.");

        users.MapPost("", async (CreateUserRequest request, UserAdministration admin, HttpResponse response, CancellationToken cancellationToken) =>
            {
                NeverKept(response);
                return ApiResults.Created(
                    await admin.CreateAsync(request, cancellationToken),
                    created => CreatedUserResponse.From(created.User, created.Password),
                    user => $"/api/v1/users/{user.Id}");
            })
            .Produces<CreatedUserResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateUser")
            .WithSummary("Creates a local account. Without a password, VITALS makes one and returns it in password, once. No other account may have the same email address, whatever its capitals.");

        users.MapPut("/{id:guid}", async (Guid id, UpdateUserRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.UpdateAsync(id, request, cancellationToken)))
            .Produces<UserSummary>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateUser")
            .WithSummary("Changes a user's display name, email address, roles and whether they can sign in. The last active administrator cannot be removed, and an administrator can't deactivate their own account or remove their own Administrator role (409). No other account may have the same email address, whatever its capitals.");

        users.MapPost("/{id:guid}/reset-password", async (Guid id, ResetPasswordRequest request, UserAdministration admin, HttpResponse response, CancellationToken cancellationToken) =>
            {
                NeverKept(response);
                return ApiResults.Ok(await admin.ResetPasswordAsync(id, request.NewPassword, cancellationToken));
            })
            .Produces<PasswordResetResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ResetPassword")
            .WithSummary("Sets a new password, signs the user out everywhere and clears a lockout. Without newPassword, VITALS makes one and returns it in password, once. Not for your own account (409): Change your password asks for the current one.");

        users.MapDelete("/{id:guid}/microsoft-link", async (Guid id, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.UnlinkMicrosoftAsync(id, cancellationToken)))
            .Produces<UserSummary>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UnlinkMicrosoft")
            .WithSummary("Unlinks an account from its Microsoft identity: it links again at its next Microsoft sign-in, matched by email. The person stays signed in. Audited. 409 when the account isn't linked.");

        api.MapGet("/administrators", async (UserAdministration admin, CancellationToken cancellationToken) =>
                TypedResults.Ok(await admin.AdministratorsAsync(cancellationToken)))
            .WithTags("Users")
            .Produces<IReadOnlyList<AdministratorResponse>>()
            .WithName("ListAdministrators")
            .WithSummary("The active Administrators, by name, for everyone who can read: who to ask when something needs an Administrator.");

        return api;
    }

    /// <summary>A response that may carry a password VITALS made: never kept by a browser or a proxy.</summary>
    private static void NeverKept(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers[HeaderNames.Pragma] = "no-cache";
    }
}
