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

        users.MapPost("", async (CreateUserRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Created(await admin.CreateAsync(request, cancellationToken), user => $"/api/v1/users/{user.Id}"))
            .Produces<UserSummary>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateUser")
            .WithSummary("Creates a local account.");

        users.MapPut("/{id:guid}", async (Guid id, UpdateUserRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.UpdateAsync(id, request, cancellationToken)))
            .Produces<UserSummary>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateUser")
            .WithSummary("Changes a user's display name, email address, roles and whether they can sign in. The last active administrator cannot be removed.");

        users.MapPost("/{id:guid}/reset-password", async (Guid id, ResetPasswordRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await admin.ResetPasswordAsync(id, request.NewPassword, cancellationToken)))
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ResetPassword")
            .WithSummary("Sets a new password, signs the user out everywhere and clears a lockout.");

        return api;
    }
}
