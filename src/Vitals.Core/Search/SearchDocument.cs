namespace Vitals.Core.Search;

/// <summary>What a search hit is (sub-project 4 spec 4a): the Search page's "Kind" filter.</summary>
public enum SearchHitKind
{
    System,
    Component,
    Field,
    KnowledgeEntry,
    Attachment,
}

/// <summary>
/// How much a match in a part of a document counts (spec 1 §9, spec 4a "Ranking"): a system's name or alias ×10, a
/// knowledge entry's title ×6, a component's name or alias ×5, short values ×2, long text and attachment text ×1.
/// </summary>
public enum SearchPartKind
{
    SystemName,
    ComponentName,
    KnowledgeTitle,
    Short,
    Long,
}

/// <summary>A piece of a document's text: how it ranks, and the reason a hit in it gives ("Alias", "In Servers", "In runbook.pdf, page 3").</summary>
public sealed record SearchPart(SearchPartKind Kind, string Reason, string Text);

/// <summary>An exact term (spec 4a: hosts, DNS aliases, IP addresses, KB numbers, thumbprints) made by <see cref="ExactTerms"/>, with its reason.</summary>
/// <param name="Of">For a host's first label (<c>host:hrsql-p01</c>), the whole host name it is the start of.</param>
public sealed record ExactTerm(string Term, string Reason, string? Of = null);

/// <summary>
/// The record a document belongs to, as the Search page shows and filters it: its name and where it sits; its system's
/// type and class (the guide's "system type" and class filters: a component and everything on it have its system's);
/// its own template, owner and environments (lower-case codes); and whether it is archived.
/// </summary>
public sealed record SearchRecord(
    Guid Id,
    string Name,
    bool IsSystem,
    Guid SystemId,
    string SystemName,
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? TypeCode,
    string? ClassCode,
    Guid TemplateId,
    string? OwnerName,
    IReadOnlyList<string> Environments,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type, and for an item of a list the item.</summary>
public sealed record SearchFieldInfo(string Key, string Label, string? Section, string Type, Guid? ItemId, string? ItemTitle);

public sealed record SearchKnowledgeInfo(Guid Id, long Number, string DisplayNumber, string Title);

/// <summary>Where an attachment hit is: the file, and its page, sheet or slide (0 for the file's name).</summary>
public sealed record SearchAttachmentInfo(Guid Id, string FileName, int Page, string? PageName);

/// <summary>
/// One document of the search index (spec 4a): a system or component, a field value (a list's items one by one), a
/// knowledge entry, an attachment's name or one of its pages. <see cref="Parts"/> come in the order a hit's reason is
/// chosen; secret values are never among them.
/// </summary>
public sealed record SearchDocument
{
    public required string Id { get; init; }

    public required SearchHitKind Kind { get; init; }

    public required SearchRecord Record { get; init; }

    public required string Title { get; init; }

    public IReadOnlyList<SearchPart> Parts { get; init; } = [];

    public IReadOnlyList<ExactTerm> Exact { get; init; } = [];

    public SearchFieldInfo? Field { get; init; }

    public SearchKnowledgeInfo? Knowledge { get; init; }

    public SearchAttachmentInfo? Attachment { get; init; }
}
