using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Systems (spec 5): the paged list, the read model, create, the whole-record save and archive.</summary>
public static class SystemRecordEndpoints
{
    public static RouteGroupBuilder MapSystemRecordEndpoints(this RouteGroupBuilder api)
    {
        var systems = api.MapGroup("/systems").WithTags("Systems");

        systems.MapGet("", async (
                    RecordService records,
                    CancellationToken cancellationToken,
                    int page = 1,
                    int pageSize = 25,
                    [FromQuery(Name = "type")] string? typeCode = null,
                    [FromQuery(Name = "class")] string? classCode = null,
                    string? owner = null,
                    [FromQuery(Name = "template")] Guid? templateId = null,
                    bool archived = false,
                    string? q = null) =>
                ApiResults.Ok(
                    await records.ListSystemsAsync(new SystemListQuery(page, pageSize, typeCode, classCode, owner, templateId, archived, q), cancellationToken),
                    SystemListItemResponse.Page))
            .Produces<PagedResult<SystemListItemResponse>>()
            .ProducesValidationProblem()
            .WithName("ListSystems")
            .WithSummary("Lists systems by name, one page at a time. Filters: q (part of the name or of any alias, at most 100 characters), type and class codes, part of the owner's name or email, template id, and archived (false lists active systems).");

        systems.MapGet("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.GetAsync(id, RecordKind.System, cancellationToken), RecordResponse.From))
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetSystem")
            .WithSummary("A system's read model, archived or not: columns, layout, values, components, knowledge-entry counts and watched dates.");

        systems.MapPost("", async (CreateSystemRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Created(await records.CreateSystemAsync(request.ToInput(), cancellationToken), RecordResponse.From, r => $"/api/v1/systems/{r.Id}"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateSystem")
            .WithSummary("Creates a system on its template's current version. Empty required fields are allowed and reported in missingRequired.");

        systems.MapPut("/{id:guid}", async (Guid id, UpdateSystemRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await records.UpdateAsync(id, request.ToInput(), RecordKind.System, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateSystem")
            .WithSummary("Saves the whole system. A stale concurrencyStamp is a 409 carrying currentConcurrencyStamp, and nothing is saved.");

        systems.MapDelete("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.ArchiveAsync(id, RecordKind.System, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveSystem")
            .WithSummary("Archives a system with its components and returns it. Archived records are read-only until restored.");

        return api;
    }
}
