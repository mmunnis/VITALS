using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Reviews;

namespace Vitals.Api.Endpoints;

/// <summary>Reviews (spec 4.5, 5). There is no route for a single review, so a new one's Location is the record's list.</summary>
public static class ReviewEndpoints
{
    public static RouteGroupBuilder MapReviewEndpoints(this RouteGroupBuilder api)
    {
        var reviews = api.MapGroup("/records/{recordId:guid}/reviews").WithTags("Reviews");

        reviews.MapGet("", async (Guid recordId, ReviewService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListAsync(recordId, cancellationToken), list => list.Select(ReviewResponse.From).ToList()))
            .Produces<List<ReviewResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListReviews")
            .WithSummary("A record's reviews, newest first.");

        reviews.MapPost("", async (Guid recordId, CreateReviewRequest? request, ReviewService service, CancellationToken cancellationToken) =>
                ApiResults.Created(
                    await service.AddAsync(recordId, request?.Note, cancellationToken),
                    AddedReviewResponse.From,
                    _ => $"/api/v1/records/{recordId}/reviews"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<AddedReviewResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateReview")
            .WithSummary("Marks the record as reviewed now and moves its next review date. The body (a note) is optional. The record's stamp does not change, so an open edit still saves.");

        return api;
    }
}
