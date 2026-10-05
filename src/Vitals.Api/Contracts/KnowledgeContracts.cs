using Vitals.Data.Knowledge;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>A knowledge entry, with the record it is filed on (a system's list tags its components' entries this way).</summary>
/// <param name="DisplayNumber">How the number is shown and cited: KB-0031.</param>
/// <param name="Symptoms">Rich text.</param>
/// <param name="Cause">Rich text.</param>
/// <param name="Solution">Rich text.</param>
public sealed record KnowledgeEntryResponse(
    Guid Id,
    long Number,
    string DisplayNumber,
    Guid RecordId,
    string RecordName,
    RecordKind RecordKind,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy,
    Guid ConcurrencyStamp)
{
    public static KnowledgeEntryResponse From(KnowledgeEntryDetails k) => new(
        k.Id,
        k.Number,
        k.DisplayNumber,
        k.RecordId,
        k.RecordName,
        k.RecordKind,
        k.Title,
        k.Symptoms,
        k.Cause,
        k.Solution,
        k.Tags,
        k.CreatedAt,
        k.CreatedBy,
        k.UpdatedAt,
        k.UpdatedBy,
        k.ConcurrencyStamp);
}

/// <summary>An entry in the knowledge list: its number, title and tags, the record it is filed on, and when it was added.</summary>
/// <param name="DisplayNumber">How the number is shown and cited: KB-0031.</param>
/// <param name="SystemName">For an entry on a component, the name of the component's system; null for an entry on a system.</param>
public sealed record KnowledgeListItemResponse(
    Guid Id,
    long Number,
    string DisplayNumber,
    string Title,
    IReadOnlyList<string> Tags,
    Guid RecordId,
    string RecordName,
    RecordKind RecordKind,
    string? SystemName,
    DateTime CreatedAt)
{
    public static KnowledgeListItemResponse From(KnowledgeListItem k) =>
        new(k.Id, k.Number, k.DisplayNumber, k.Title, k.Tags, k.RecordId, k.RecordName, k.RecordKind, k.SystemName, k.CreatedAt);

    public static PagedResult<KnowledgeListItemResponse> Page(PagedResult<KnowledgeListItem> page) =>
        new(page.Items.Select(From).ToList(), page.Total, page.Page, page.PageSize);
}

/// <summary>A new knowledge entry. Errors are keyed <c>title</c>, <c>symptoms</c>, <c>cause</c>, <c>solution</c> and <c>tags[i]</c>.</summary>
public sealed record CreateKnowledgeEntryRequest
{
    public required string Title { get; init; }

    /// <summary>Rich text.</summary>
    public string? Symptoms { get; init; }

    /// <summary>Rich text.</summary>
    public string? Cause { get; init; }

    /// <summary>Rich text.</summary>
    public required string Solution { get; init; }

    public IReadOnlyList<string?>? Tags { get; init; }

    public KnowledgeEntryInput ToInput() => new() { Title = Title, Symptoms = Symptoms, Cause = Cause, Solution = Solution, Tags = Tags };
}

/// <summary>A whole-entry save: every member must be sent (null clears symptoms or cause), with the stamp the editor read.</summary>
public sealed record UpdateKnowledgeEntryRequest
{
    public required string Title { get; init; }

    public required string? Symptoms { get; init; }

    public required string? Cause { get; init; }

    public required string Solution { get; init; }

    public required IReadOnlyList<string?>? Tags { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    public KnowledgeEntryInput ToInput() => new()
    {
        Title = Title,
        Symptoms = Symptoms,
        Cause = Cause,
        Solution = Solution,
        Tags = Tags,
        ConcurrencyStamp = ConcurrencyStamp,
    };
}
