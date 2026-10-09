using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users").WithTags("Users").RequireAuthorization(Policies.CanAdminister);

        users.MapGet("", async (UserAdministration admin, CancellationToken cancellationToken, int page = 1, int pageSize = 25) =>
                ApiResults.Ok(await admin.ListAsync(page, pageSize, cancellationToken)))
            .Produces<PagedResult<UserSummary>>()
            .ProducesValidationProblem()
            .WithName("ListUsers")
            .WithSummary("Lists users by display name, one page at a time.");

        users.MapGet("/{id:guid}", async (Guid id, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.GetAsync(id, cancellationToken)))
            .Produces<UserSummary>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetUser")
            .WithSummary("One user.");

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
