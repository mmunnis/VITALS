using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Api.Endpoints;

/// <summary>Lookups and app-wide settings (spec 4.5, 5). Everyone reads them; administrators replace them.</summary>
public static class ReferenceDataEndpoints
{
    public static RouteGroupBuilder MapReferenceDataEndpoints(this RouteGroupBuilder api)
    {
        var lookups = api.MapGroup("/lookups").WithTags("Lookups");

        lookups.MapGet("/{category}", async (string category, LookupService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListAsync(category, includeInactive: true, cancellationToken), LookupListResponse.From))
            .Produces<LookupListResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetLookups")
            .WithSummary("Every value of a lookup category (SystemType, SystemClass, Environment, LinkType), inactive ones included, with the category's version.");

        lookups.MapGet("/{category}/usage", async (string category, LookupService service, TimeProvider clock, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UsageAsync(category, cancellationToken), result => LookupUsageResponse.From(result, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<LookupUsageResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetLookupUsage")
            .WithSummary("How much each value of a category is used (archived records count: they keep a value from being deleted), the category's last change, and for SystemClass the active systems' review facts, with today's UTC date.");

        lookups.MapPut("/{category}", async (string category, ReplaceLookupsRequest request, LookupService service, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(
                        await service.ReplaceCategoryAsync(category, request.ToValues(), request.ExpectedVersion, cancellationToken),
                        LookupListResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<LookupListResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ReplaceLookups")
            .WithSummary("Replaces every value of a category. expectedVersion must be the version read, or the save is a 409 carrying currentVersion. A code left out is deleted, unless it is in use (a 409 without currentVersion: deactivate it instead).");

        var settings = api.MapGroup("/settings").WithTags("Settings");

        settings.MapGet("", async (SettingsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(SettingsResponse.From(await service.GetAsync(cancellationToken))))
            .Produces<SettingsResponse>()
            .WithName("GetSettings")
            .WithSummary("The app-wide settings with their version. Internal keys are never returned.");

        settings.MapPut("", async (UpdateSettingsRequest request, SettingsService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpdateAsync(request.ToValues((await service.GetAsync(cancellationToken)).Values.SignInRetentionDays), request.ExpectedVersion, cancellationToken), SettingsResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<SettingsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateSettings")
            .WithSummary("Saves every setting. expectedVersion must be the version read, or the save is a 409 carrying currentVersion. While reminders are on, the public address can't be emptied.");

        api.MapGet("/organization", async (VitalsDbContext db, HttpResponse response, CancellationToken cancellationToken) =>
            {
                response.Headers.CacheControl = "no-cache";
                return TypedResults.Ok(new OrganizationResponse(await SettingsService.OrganizationNameAsync(db, cancellationToken)));
            })
            .AllowAnonymous()
            .WithTags("Settings")
            .Produces<OrganizationResponse>()
            .WithName("GetOrganization")
            .WithSummary("The organization's name, for anyone, signed in or not: the sign-in page shows it. It isn't sensitive.");

        return api;
    }
}
