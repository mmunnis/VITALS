using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Knowledge entries (spec 4.5, 5). They are saved on their own, so they never touch the record's stamp.</summary>
public static class KnowledgeEndpoints
{
    public static RouteGroupBuilder MapKnowledgeEndpoints(this RouteGroupBuilder api)
    {
        var ofRecord = api.MapGroup("/records/{recordId:guid}/knowledge-entries").WithTags("Knowledge");

        ofRecord.MapGet("", async (Guid recordId, KnowledgeEntryService entries, CancellationToken cancellationToken, bool includeComponents = false) =>
                ApiResults.Ok(
                    await entries.ListForRecordAsync(recordId, includeComponents, cancellationToken),
                    list => list.Select(KnowledgeEntryResponse.From).ToList()))
            .Produces<List<KnowledgeEntryResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListKnowledgeEntries")
            .WithSummary("A record's knowledge entries, newest first. includeComponents adds the entries of the components below the record, each naming its record.");

        ofRecord.MapPost("", async (Guid recordId, CreateKnowledgeEntryRequest request, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Created(
                    await entries.CreateAsync(recordId, request.ToInput(), cancellationToken),
                    KnowledgeEntryResponse.From,
                    k => $"/api/v1/knowledge-entries/{k.Id}"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<KnowledgeEntryResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateKnowledgeEntry")
            .WithSummary("Files a knowledge entry on a system or component and gives it the next KB number.");

        var knowledge = api.MapGroup("/knowledge-entries").WithTags("Knowledge");

        knowledge.MapGet("", async (KnowledgeEntryService entries, CancellationToken cancellationToken, int page = 1, int pageSize = 25, string? q = null) =>
                ApiResults.Ok(await entries.ListAsync(new KnowledgeListQuery(page, pageSize, q), cancellationToken), KnowledgeListItemResponse.Page))
            .Produces<PagedResult<KnowledgeListItemResponse>>()
            .ProducesValidationProblem()
            .WithName("ListAllKnowledgeEntries")
            .WithSummary("Every knowledge entry on an active system or component, newest first, one page at a time. q matches a number exactly (KB-0031, kb-31 or 31) or part of a title, at most 100 characters.");

        knowledge.MapGet("/{id:guid}", async (Guid id, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Ok(await entries.GetAsync(id, cancellationToken), KnowledgeEntryResponse.From))
            .Produces<KnowledgeEntryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetKnowledgeEntry")
            .WithSummary("One knowledge entry.");

        knowledge.MapPut("/{id:guid}", async (Guid id, UpdateKnowledgeEntryRequest request, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Ok(await entries.UpdateAsync(id, request.ToInput(), cancellationToken), KnowledgeEntryResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<KnowledgeEntryResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateKnowledgeEntry")
            .WithSummary("Saves the whole entry. A stale concurrencyStamp is a 409 carrying currentConcurrencyStamp.");

        knowledge.MapDelete("/{id:guid}", async (Guid id, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await entries.DeleteAsync(id, cancellationToken)))
            .RequireAuthorization(Policies.CanEdit)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteKnowledgeEntry")
            .WithSummary("Deletes a knowledge entry for good. Its KB number is never used again.");

        return api;
    }
}
