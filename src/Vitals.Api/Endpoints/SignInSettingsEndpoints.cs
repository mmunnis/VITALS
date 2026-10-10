using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Settings;

namespace Vitals.Api.Endpoints;

/// <summary>
/// The Sign-in page's API (the SSO spec, 3.2), for Administrators: the settings (the client secret only as set or not),
/// saving them, and testing the connection to Microsoft Entra ID.
/// </summary>
public static class SignInSettingsEndpoints
{
    public static RouteGroupBuilder MapSignInSettingsEndpoints(this RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings/sign-in").WithTags("Sign-in").RequireAuthorization(Policies.CanAdminister);

        settings.MapGet("", async (SignInSettingsService service, SignInStatus status, VitalsDbContext db, IConfiguration configuration, CancellationToken cancellationToken) =>
                TypedResults.Ok(SignInSettingsResponse.From(await service.StateAsync(cancellationToken), (await SettingsService.PublicAddressAsync(db, configuration, cancellationToken)).Address, await status.GetAsync(cancellationToken))))
            .Produces<SignInSettingsResponse>()
            .WithName("GetSignInSettings")
            .WithSummary("The Sign-in settings with their version: the mode, the Entra tenant and app (the client secret only as set, with when it was saved), the allowed groups, the redirect URI to register, which of them the server's configuration sets, and how sign-in stands (the active accounts and their links, the last Microsoft sign-in, the refusals of the last 7 days, the last password sign-in in SSO only).");

        settings.MapPut("", async (SignInSettingsRequest request, SignInSettingsService service, SignInStatus status, VitalsDbContext db, IConfiguration configuration, CancellationToken cancellationToken) =>
            {
                if (request.ExpectedVersion is not { } version)
                {
                    return ApiResults.ValidationProblem([new FieldError("expectedVersion", "Send the version you read.")]);
                }

                var result = await service.UpdateAsync(request.ToInput(), version, cancellationToken);
                if (!result.IsOk)
                {
                    return ApiResults.Problem(result);
                }

                // Every server notices the new version at its next Microsoft sign-in, and uses the new settings from then on.
                return TypedResults.Ok(SignInSettingsResponse.From(await service.StateAsync(cancellationToken), (await SettingsService.PublicAddressAsync(db, configuration, cancellationToken)).Address, await status.GetAsync(cancellationToken)));
            })
            .Produces<SignInSettingsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateSignInSettings")
            .WithSummary("Saves the Sign-in settings the configuration doesn't set, taking effect on every server without a restart. Hybrid and SSO only need the tenant ID, the client ID and a client secret; SSO only needs an active Administrator who has signed in with Microsoft (400 at mode). clientSecret null keeps it, and a changed tenant or client ID needs it again. expectedVersion must be the version read, or the save is a 409 carrying currentVersion.");

        settings.MapPost("/test", async (SignInTestRequest request, SignInSettingsService service, EntraConnectionTest test, TimeProvider clock, CancellationToken cancellationToken) =>
            {
                var target = await service.TestTargetAsync(request.TenantId, request.ClientId, cancellationToken);
                if (!target.IsOk)
                {
                    return ApiResults.Problem(target);
                }

                var (tenantId, clientId, instance, tenantName) = target.Value;
                var result = await test.RunAsync(instance, tenantId, clientId, cancellationToken);
                return Results.Ok(new SignInTestResponse(result.Outcome, Environment.MachineName, clock.GetUtcNow().UtcDateTime, new Uri(instance).Authority, tenantId, tenantName, result.Address, result.Said));
            })
            .Produces<SignInTestResponse>()
            .ProducesValidationProblem()
            .WithName("TestSignInConnection")
            .WithSummary("Asks Microsoft Entra ID, from this server, for the tenant's sign-in details and whether it knows the client ID (the page's values, saved or not; configured ones win). Signs nobody in and sends no real secret. 400 when the tenant ID or client ID is missing or isn't an ID.");

        return api;
    }
}
