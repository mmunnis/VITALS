using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Components (spec 5 and 11): a system's tree, the read model, create, the whole-record save, archive and move.</summary>
public static class ComponentEndpoints
{
    public static RouteGroupBuilder MapComponentEndpoints(this RouteGroupBuilder api)
    {
        var ofSystem = api.MapGroup("/systems/{systemId:guid}/components").WithTags("Components");

        ofSystem.MapGet("", async (Guid systemId, RecordService records, CancellationToken cancellationToken, bool includeArchived = false) =>
                ApiResults.Ok(
                    await records.ListComponentsAsync(systemId, includeArchived, cancellationToken),
                    nodes => nodes.Select(ComponentNodeResponse.From).ToList()))
            .Produces<List<ComponentNodeResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListComponents")
            .WithSummary("A system's component tree, by sort order then name. Archived components are left out unless includeArchived is true.");

        ofSystem.MapPost("", async (Guid systemId, CreateComponentRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Created(
                        await records.CreateComponentAsync(systemId, request.ToInput(), cancellationToken),
                        RecordResponse.From,
                        r => $"/api/v1/components/{r.Id}"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateComponent")
            .WithSummary("Creates a component of the system, directly under it unless a placement says otherwise.");

        var components = api.MapGroup("/components").WithTags("Components");

        components.MapGet("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.GetAsync(id, RecordKind.Component, cancellationToken), RecordResponse.From))
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetComponent")
            .WithSummary("A component's read model, archived or not, with its sub-components.");

        components.MapPut("/{id:guid}", async (Guid id, UpdateComponentRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await records.UpdateAsync(id, request.ToInput(), RecordKind.Component, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateComponent")
            .WithSummary("Saves the whole component. Without a placement it stays where it is. A stale concurrencyStamp is a 409 carrying currentConcurrencyStamp.");

        components.MapDelete("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.ArchiveAsync(id, RecordKind.Component, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveComponent")
            .WithSummary("Archives a component with its sub-components and returns it.");

        components.MapPost("/{id:guid}/move", async (Guid id, MoveComponentRequest request, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(
                    await records.MoveAsync(id, request.ParentComponentId, request.SortOrder, request.ConcurrencyStamp, cancellationToken),
                    RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("MoveComponent")
            .WithSummary("Moves a component within its system (a new parent or sort order) without validating its values again.");

        return api;
    }
}
