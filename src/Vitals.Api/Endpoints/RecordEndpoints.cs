using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Actions on a system or a component alike (spec 5, records/{id}): restore and the template upgrade.</summary>
public static class RecordEndpoints
{
    public static RouteGroupBuilder MapRecordEndpoints(this RouteGroupBuilder api)
    {
        var records = api.MapGroup("/records").WithTags("Records");

        records.MapPost("/{id:guid}/restore", async (Guid id, RecordService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.RestoreAsync(id, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("RestoreRecord")
            .WithSummary("Restores an archived system or component, with the components archived together with it.");

        records.MapPost("/{id:guid}/upgrade-template", async (Guid id, UpgradeTemplateRequest request, RecordService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpgradeTemplateAsync(id, request.ConcurrencyStamp, cancellationToken), UpgradeTemplateResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<UpgradeTemplateResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpgradeRecordTemplate")
            .WithSummary("Moves the record to its template's newest version. Values that fail the new version's rules are saved and returned in errors (200); a broken record-only definition is a 400 and nothing is saved.");

        return api;
    }
}
