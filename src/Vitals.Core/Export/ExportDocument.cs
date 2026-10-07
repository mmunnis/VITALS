namespace Vitals.Core.Export;

/// <summary>
/// The formats a record can be exported in (sub-project 3 spec 3a and 3b). The names are what a client sends:
/// <c>html</c>, <c>pdf</c>, <c>docx</c>, <c>md</c> and <c>json</c>.
/// </summary>
public enum ExportFormat
{
    Html,
    Markdown,
    Json,
    Pdf,
    Word,
}

/// <summary>What the person chose in the export dialog. Components apply to systems only.</summary>
public sealed record ExportOptions(
    ExportFormat Format,
    bool IncludeComponents = true,
    bool IncludeKnowledge = true,
    bool IncludeAttachments = true,
    bool IncludeSensitive = false);

/// <summary>Who exported what, and when: the export record at the end of every format, and the JSON envelope.</summary>
public sealed record ExportFacts(
    DateTime ExportedAt,
    string ExportedBy,
    ExportOptions Options,
    DateTime RecordUpdatedAt,
    string RecordUpdatedBy)
{
    /// <summary>Sensitive fields (secrets and certificates, metadata only) were chosen.</summary>
    public bool ContainsSensitive => Options.IncludeSensitive;

    /// <summary>The export's day, in UTC: file names, "Exported Oct 3, 2026" and the expiry tags count from it.</summary>
    public DateOnly Day => DateOnly.FromDateTime(ExportedAt);
}

/// <summary>
/// The neutral document every format but JSON renders (sub-project 3 spec 4): a title block, then sections in order.
/// Built from the stored record by <c>ExportBuilder</c>; renderers never see field types.
/// </summary>
public sealed record ExportDocument(ExportTitle Title, ExportFacts Facts, IReadOnlyList<ExportSection> Sections)
{
    /// <summary>The numbered sections, in order (a "left out" plate has no number).</summary>
    public IEnumerable<ExportSection> Numbered => Sections.Where(s => !s.IsLeftOut);

    /// <summary>True when something sensitive was left out of the export (the contents say so).</summary>
    public bool SensitiveLeftOut { get; init; }
}

/// <summary>
/// The title block: the plate's facts. <see cref="Pinned"/> holds the template's pinned fields, which show here and not
/// in their sections, as on the record page.
/// </summary>
public sealed record ExportTitle
{
    public required bool IsSystem { get; init; }

    public required string Name { get; init; }

    /// <summary>A component's system.</summary>
    public string? SystemName { get; init; }

    /// <summary>A sub-component's parent component.</summary>
    public string? ParentName { get; init; }

    public IReadOnlyList<string> Aliases { get; init; } = [];

    public string? ShortDescription { get; init; }

    /// <summary>The system's class (a component's system's).</summary>
    public string? ClassCode { get; init; }

    public int? ReviewCycleDays { get; init; }

    public string? TypeLabel { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    public required string TemplateName { get; init; }

    public required int TemplateVersion { get; init; }

    public DateTime? LastReviewedAt { get; init; }

    public string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public bool IsArchived { get; init; }

    public IReadOnlyList<KeyValueRow> Pinned { get; init; } = [];

    /// <summary>"System record" or "Component record".</summary>
    public string KindText => IsSystem ? "System record" : "Component record";
}

/// <summary>
/// The anchors of an export's sections, as on the record page: a template's or record's section is <c>sec-{key}</c>, the
/// export's own are <c>sec-panel-…</c>, which no section key can produce (keys have no hyphen).
/// </summary>
public static class ExportAnchors
{
    public const string Components = "sec-panel-components";
    public const string Knowledge = "sec-panel-knowledge";
    public const string Links = "sec-panel-links";
    public const string Attachments = "sec-panel-attachments";
    public const string LeftOut = "sec-panel-left-out";

    public static string ForSection(string key) => $"sec-{key}";
}

/// <summary>
/// One section: a template section, a record-only section, or one of the export's own (components, knowledge entries,
/// links, attachments). <see cref="Anchor"/> is unique in the document; <see cref="EndNote"/> is the small text beside the
/// heading ("5 servers"). A "left out" section is the plate that says sensitive fields were left out.
/// </summary>
public sealed record ExportSection(string Anchor, string Title, IReadOnlyList<ExportBlock> Blocks)
{
    public string? EndNote { get; init; }

    /// <summary>A section added to this record only (not in its template).</summary>
    public bool RecordOnly { get; init; }

    public bool IsLeftOut { get; init; }
}
