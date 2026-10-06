using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Reviews;

namespace Vitals.Api.Contracts;

public sealed record ReviewResponse(Guid Id, Guid RecordId, DateTime ReviewedAt, string ReviewedBy, string? Note)
{
    public static ReviewResponse From(ReviewDetails r) => new(r.Id, r.RecordId, r.ReviewedAt, r.ReviewedBy, r.Note);
}

/// <summary>The new review and the record's review dates after it. The record's stamp does not change.</summary>
public sealed record AddedReviewResponse(ReviewResponse Review, DateTime LastReviewedAt, DateOnly NextReviewDue)
{
    public static AddedReviewResponse From(AddedReview added) => new(ReviewResponse.From(added.Review), added.LastReviewedAt, added.NextReviewDue);
}

/// <summary>"Mark as reviewed", with an optional note (error key <c>note</c>).</summary>
public sealed record CreateReviewRequest
{
    public string? Note { get; init; }
}

/// <summary>A link as one of its two records sees it.</summary>
/// <param name="RecordId">The record whose side this is: the one asked for, or one of its components (includeComponents).</param>
/// <param name="Direction"><c>outgoing</c> when this record is the link's From side, <c>incoming</c> when it is the To side.</param>
/// <param name="OtherRecordSystemId">When the other record is a component: its system.</param>
/// <param name="OtherRecordSystemName">When the other record is a component: its system's name.</param>
/// <param name="OtherRecordClassCode">The other record's class: a system's own, a component's system's.</param>
/// <param name="Label">The link type's label for an outgoing link ("Depends on"), its inverse label for an incoming one ("Required by").</param>
public sealed record RecordLinkResponse(
    Guid Id,
    Guid RecordId,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    Guid? OtherRecordSystemId,
    string? OtherRecordSystemName,
    string? OtherRecordClassCode,
    Guid OtherRecordTemplateId,
    string LinkTypeCode,
    string Label,
    string? Note)
{
    public static RecordLinkResponse From(RecordLinkView l) => new(
        l.Id,
        l.RecordId,
        l.Direction,
        l.OtherRecordId,
        l.OtherRecordName,
        l.OtherRecordKind,
        l.OtherRecordIsArchived,
        l.OtherRecordSystemId,
        l.OtherRecordSystemName,
        l.OtherRecordClassCode,
        l.OtherRecordTemplateId,
        l.LinkTypeCode,
        l.Label,
        l.Note);
}

/// <summary>
/// A link from the record in the URL to <see cref="ToRecordId"/>. Errors are keyed <c>toRecordId</c>,
/// <c>linkTypeCode</c> and <c>note</c>.
/// </summary>
public sealed record CreateLinkRequest
{
    public required Guid ToRecordId { get; init; }

    /// <summary>An active LinkType code, for example depends-on.</summary>
    public required string LinkTypeCode { get; init; }

    public string? Note { get; init; }

    public LinkInput ToInput() => new(ToRecordId, LinkTypeCode, Note);
}
