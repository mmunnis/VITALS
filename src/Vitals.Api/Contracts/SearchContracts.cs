using Vitals.Api.Search;
using Vitals.Core.Search;
using Vitals.Data.Records;
using Vitals.Search.Query;

namespace Vitals.Api.Contracts;

/// <summary>
/// The record a hit belongs to (sub-project 4 spec 4a: "the record (id, name, kind, system, class)"), with its parent
/// component for a sub-component, what the Search page shows of where it sits (its system's type, its owner, its
/// template), and whether it is archived.
/// </summary>
/// <param name="ClassCode">A system's class, or a component's system's, in the lookup's spelling.</param>
/// <param name="Type">A system's type, or a component's system's, as the lookup labels it ("Vended").</param>
/// <param name="Owner">The record's own owner.</param>
/// <param name="TemplateId">The record's template, for its code on the key plate ("IFC").</param>
/// <param name="Template">The name of the record's template ("Interface").</param>
public sealed record SearchRecordResponse(
    Guid Id,
    string Name,
    RecordKind Kind,
    Guid SystemId,
    string SystemName,
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? ClassCode,
    string? Type,
    string? Owner,
    Guid TemplateId,
    string? Template,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type (an item's own type for a list), and the item.</summary>
public sealed record SearchFieldResponse(string Key, string Label, string? Section, string Type, Guid? ItemId);

public sealed record SearchKnowledgeResponse(Guid Id, long Number, string DisplayNumber);

/// <summary>Where an attachment hit is: the file, the page, sheet or slide (none for a match on its name), and the file's size.</summary>
/// <param name="PageName">A sheet's name.</param>
public sealed record SearchAttachmentResponse(Guid Id, string FileName, int? Page, string? PageName, long SizeBytes);

/// <summary>
/// The host a hit on a server or a host name is about (sub-project 4 spec section 9), as the record's page shows it to
/// every reader.
/// </summary>
/// <param name="Name">The name that matched: the server's own, or the DNS alias that matched.</param>
/// <param name="Environment">The server's environment, as the lookup labels it.</param>
/// <param name="Address">The server's IP addresses, comma-separated.</param>
/// <param name="AliasOf">For a DNS alias, the server it points at.</param>
public sealed record SearchHostResponse(string Name, string? Environment, string? Address, string? AliasOf);

/// <summary>
/// One hit (sub-project 4 spec 4a): what it is, its title, its record, where the match was, a snippet, why it ranked,
/// whether an exact term matched, and its strength next to the best hit (1 to 4); with what the screens show of it
/// (spec section 9): how many of the query's terms it matched, its date, and the host a hit on a host is about.
/// </summary>
/// <param name="Snippet">HTML: the text is escaped, and only <c>&lt;mark&gt;</c> elements are added, around the matches.</param>
/// <param name="Reason">"Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3" and the like.</param>
/// <param name="Context">
/// Plain text that says what a system, component or knowledge entry is when the match is its name or title: a record's
/// short description, an entry's first text (symptoms, cause or solution), at most about 180 characters. Null for
/// fields and attachments.
/// </param>
/// <param name="TermsMatched">How many of the query's words and phrases the hit matched, of <paramref name="TermsTotal"/>.</param>
/// <param name="Date">
/// The hit's date (UTC), which <c>sort=newest</c> orders by: a knowledge entry's (when it was added), an attachment's
/// upload, a record's last change for the record and its fields.
/// </param>
/// <param name="Host">The host a hit on a server or a host name is about; null for every other hit.</param>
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
    string? Context,
    bool Exact,
    int Strength,
    int TermsMatched,
    int TermsTotal,
    DateTime Date,
    SearchHostResponse? Host)
{
    /// <summary>The longest context, in characters, before it is cut at a word and ends in "…".</summary>
    public const int ContextLength = 180;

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
                labels.TypeLabel(record.TypeCode),
                record.OwnerName,
                record.TemplateId,
                labels.TemplateName(record.TemplateId),
                record.IsArchived),
            document.Field is { } field ? new SearchFieldResponse(field.Key, field.Label, field.Section, field.Type, field.ItemId) : null,
            document.Knowledge is { } entry ? new SearchKnowledgeResponse(entry.Id, entry.Number, entry.DisplayNumber) : null,
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName, file.SizeBytes) : null,
            hit.Snippet,
            hit.Reason,
            Shorten(document.Kind switch
            {
                SearchHitKind.System or SearchHitKind.Component => document.Parts.FirstOrDefault(p => p is { Kind: SearchPartKind.Short, Reason: "Short description" })?.Text,
                SearchHitKind.KnowledgeEntry => document.Parts.FirstOrDefault(p => p.Kind == SearchPartKind.Long)?.Text,
                _ => null,
            }),
            hit.Exact,
            hit.Strength,
            hit.TermsMatched,
            hit.TermsTotal,
            document.Date,
            document.Field?.Host is { } host ? HostOf(hit.Host ?? host.Name, host, labels) : null);
    }

    private static SearchHostResponse HostOf(string name, SearchHostInfo host, SearchLabels labels) => new(
        name,
        labels.EnvironmentLabel(host.Environment),
        host.Addresses.Count > 0 ? string.Join(", ", host.Addresses) : null,
        name == host.Name ? null : host.Name);

    /// <summary>Text with its white space collapsed, cut at a word before <see cref="ContextLength"/> characters with "…".</summary>
    internal static string? Shorten(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (collapsed.Length <= ContextLength)
        {
            return collapsed.Length == 0 ? null : collapsed;
        }

        // At the last space before the limit, or else at the limit, never between the two halves of a character (an emoji).
        var cut = collapsed.LastIndexOf(' ', ContextLength - 1);
        var end = cut > 0 ? cut : char.IsHighSurrogate(collapsed[ContextLength - 2]) ? ContextLength - 2 : ContextLength - 1;
        return string.Concat(collapsed.AsSpan(0, end).TrimEnd(), "…");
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
/// <c>GET search</c>: a page of hits in the order asked for, the total, the counts, whether this server's index is being
/// rebuilt (the results may then be incomplete), and how long the search took.
/// </summary>
/// <param name="IgnoredWords">Words and phrases past the sixteenth, which the search left out.</param>
/// <param name="TookMs">How long this server's index took to answer, in milliseconds.</param>
public sealed record SearchResponse(
    IReadOnlyList<SearchHitResponse> Hits,
    int Total,
    int Page,
    int PageSize,
    SearchCountsResponse Counts,
    bool Rebuilding,
    int IgnoredWords,
    int TookMs);

/// <summary>A host name or address that starts with the query, and the hit it is in.</summary>
public sealed record QuickHostResponse(string Host, SearchHitResponse Hit);

/// <summary>
/// <c>GET search/quick</c>: up to three of each group for the top bar's box, how many hits the query has in all (as
/// <c>GET search</c> would count them), and how many each group has.
/// </summary>
public sealed record QuickSearchResponse(
    IReadOnlyList<SearchHitResponse> Records,
    IReadOnlyList<SearchHitResponse> Knowledge,
    IReadOnlyList<QuickHostResponse> Hosts,
    IReadOnlyList<SearchHitResponse> Attachments,
    bool Rebuilding,
    int Total,
    int RecordsTotal,
    int KnowledgeTotal,
    int AttachmentsTotal,
    int TookMs);

/// <summary><c>POST search/rebuild</c>: the rebuild generation every server's index will be rebuilt to.</summary>
public sealed record SearchRebuildResponse(long Generation);
