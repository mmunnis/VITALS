using Vitals.Api.Search;
using Vitals.Core.Search;
using Vitals.Data.Records;
using Vitals.Search.Query;

namespace Vitals.Api.Contracts;

/// <summary>
/// The record a hit belongs to (sub-project 4 spec 4a: "the record (id, name, kind, system, class)"), with its parent
/// component for a sub-component, and whether it is archived.
/// </summary>
/// <param name="ClassCode">A system's class, or a component's system's, in the lookup's spelling.</param>
public sealed record SearchRecordResponse(
    Guid Id,
    string Name,
    RecordKind Kind,
    Guid SystemId,
    string SystemName,
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? ClassCode,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type (an item's own type for a list), and the item.</summary>
public sealed record SearchFieldResponse(string Key, string Label, string? Section, string Type, Guid? ItemId);

public sealed record SearchKnowledgeResponse(Guid Id, long Number, string DisplayNumber);

/// <summary>Where an attachment hit is: the file, and the page, sheet or slide (none for a match on its name).</summary>
/// <param name="PageName">A sheet's name.</param>
public sealed record SearchAttachmentResponse(Guid Id, string FileName, int? Page, string? PageName);

/// <summary>
/// One hit (sub-project 4 spec 4a): what it is, its title, its record, where the match was, a snippet, why it ranked,
/// whether an exact term matched, and its strength next to the best hit (1 to 4).
/// </summary>
/// <param name="Snippet">HTML: the text is escaped, and only <c>&lt;mark&gt;</c> elements are added, around the matches.</param>
/// <param name="Reason">"Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3" and the like.</param>
public sealed record SearchHitResponse(
    string Id,
    SearchHitKind Kind,
    string Title,
    SearchRecordResponse Record,
    SearchFieldResponse? Field,
    SearchKnowledgeResponse? Knowledge,
    SearchAttachmentResponse? Attachment,
    string Snippet,
    string Reason,
    bool Exact,
    int Strength)
{
    public static SearchHitResponse From(SearchHit hit, SearchLabels labels)
    {
        var document = hit.Document;
        var record = document.Record;
        return new SearchHitResponse(
            document.Id,
            document.Kind,
            document.Title,
            new SearchRecordResponse(
                record.Id,
                record.Name,
                record.IsSystem ? RecordKind.System : RecordKind.Component,
                record.SystemId,
                record.SystemName,
                record.ParentComponentId,
                record.ParentComponentName,
                labels.ClassCode(record.ClassCode),
                record.IsArchived),
            document.Field is { } field ? new SearchFieldResponse(field.Key, field.Label, field.Section, field.Type, field.ItemId) : null,
            document.Knowledge is { } entry ? new SearchKnowledgeResponse(entry.Id, entry.Number, entry.DisplayNumber) : null,
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName) : null,
            hit.Snippet,
            hit.Reason,
            hit.Exact,
            hit.Strength);
    }
}

/// <summary>A filter's value, how people read it, and how many hits have it.</summary>
public sealed record SearchCountResponse(string Value, string Label, int Count);

/// <summary>
/// The hits for each value of each filter: counted with the query and every other filter, but not the filter's own.
/// Kinds, types, classes and environments list every value (with 0 when no hit has it), templates every template in
/// use or with hits, owners the owners with hits; <c>archived</c> is <c>active</c> and <c>archived</c>.
/// </summary>
public sealed record SearchCountsResponse(
    IReadOnlyList<SearchCountResponse> Kind,
    IReadOnlyList<SearchCountResponse> Type,
    IReadOnlyList<SearchCountResponse> Class,
    IReadOnlyList<SearchCountResponse> Template,
    IReadOnlyList<SearchCountResponse> Owner,
    IReadOnlyList<SearchCountResponse> Environment,
    IReadOnlyList<SearchCountResponse> Archived);

/// <summary>
/// <c>GET search</c>: a page of hits, best first, the total, the counts, and whether this server's index is being
/// rebuilt (the results may then be incomplete).
/// </summary>
/// <param name="IgnoredWords">Words and phrases past the sixteenth, which the search left out.</param>
public sealed record SearchResponse(
    IReadOnlyList<SearchHitResponse> Hits,
    int Total,
    int Page,
    int PageSize,
    SearchCountsResponse Counts,
    bool Rebuilding,
    int IgnoredWords);

/// <summary>A host name or address that starts with the query, and the hit it is in.</summary>
public sealed record QuickHostResponse(string Host, SearchHitResponse Hit);

/// <summary><c>GET search/quick</c>: up to three of each group for the top bar's box.</summary>
public sealed record QuickSearchResponse(
    IReadOnlyList<SearchHitResponse> Records,
    IReadOnlyList<SearchHitResponse> Knowledge,
    IReadOnlyList<QuickHostResponse> Hosts,
    IReadOnlyList<SearchHitResponse> Attachments,
    bool Rebuilding);

/// <summary><c>POST search/rebuild</c>: the rebuild generation every server's index will be rebuilt to.</summary>
public sealed record SearchRebuildResponse(long Generation);
