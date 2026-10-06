using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Links;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Links between records (spec 4.5, 5), shown on both records. The record in the URL is the new link's From side. There
/// is no route for a single link, so a new one's Location is the record's list.
/// </summary>
public static class LinkEndpoints
{
    public static RouteGroupBuilder MapLinkEndpoints(this RouteGroupBuilder api)
    {
        var ofRecord = api.MapGroup("/records/{recordId:guid}/links").WithTags("Links");

        ofRecord.MapGet("", async (Guid recordId, LinkService service, CancellationToken cancellationToken, bool includeComponents = false) =>
                ApiResults.Ok(await service.ListForRecordAsync(recordId, includeComponents, cancellationToken), list => list.Select(RecordLinkResponse.From).ToList()))
            .Produces<List<RecordLinkResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListLinks")
            .WithSummary("A record's links in both directions: outgoing first, then by label and the other record's name. includeComponents adds the links of the components below it, each with its recordId.");

        ofRecord.MapPost("", async (Guid recordId, CreateLinkRequest request, LinkService service, CancellationToken cancellationToken) =>
                ApiResults.Created(
                    await service.CreateAsync(recordId, request.ToInput(), cancellationToken),
                    RecordLinkResponse.From,
                    _ => $"/api/v1/records/{recordId}/links"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordLinkResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateLink")
            .WithSummary("Links the record to another one. \"PeopleTrack replaces Harbor HR\" is posted on Harbor HR as replaced-by.");

        var links = api.MapGroup("/links").WithTags("Links");

        links.MapDelete("/{id:guid}", async (Guid id, LinkService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.DeleteAsync(id, cancellationToken)))
            .RequireAuthorization(Policies.CanEdit)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteLink")
            .WithSummary("Deletes a link. Refused only while both of its records are archived.");

        return api;
    }
}
