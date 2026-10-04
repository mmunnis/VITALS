using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Data.Records;

public enum RecordKind
{
    System,
    Component,
}

/// <summary>Where a component sits: under a top-level component of its system, or (null) directly under the system.</summary>
public sealed record ComponentPlacement(Guid? ParentComponentId, int SortOrder);

/// <summary>
/// The record write model (spec 5): the editor-owned columns plus the document. Every save sends the whole record.
/// Fields that do not apply to the record's kind are ignored (<see cref="ClassCode"/> and <see cref="Placement"/> on
/// a system).
/// </summary>
public sealed record RecordInput
{
    public string? Name { get; init; }

    public string? ShortDescription { get; init; }

    public IReadOnlyList<string?>? Aliases { get; init; }

    /// <summary>Lookup SystemType. Required for systems, optional for components.</summary>
    public string? TypeCode { get; init; }

    /// <summary>Lookup SystemClass. Systems only (required); components take their system's class.</summary>
    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    /// <summary>Read on create only. A record changes template version only through upgrade-template.</summary>
    public Guid TemplateId { get; init; }

    /// <summary>
    /// Components only. Null keeps the component where it is (a new component goes directly under its system, first).
    /// A value moves it, with the same placement and name checks as <c>MoveAsync</c>; placement errors are reported under
    /// <c>placement.</c> (for example <c>placement.parentComponentId</c>).
    /// </summary>
    public ComponentPlacement? Placement { get; init; }

    /// <summary>Values, record-only sections and record-only fields. The server sets <c>schemaVersion</c>.</summary>
    public RecordDocument? Document { get; init; }

    /// <summary>Read on update only: the stamp of the version the editor started from.</summary>
    public Guid ConcurrencyStamp { get; init; }
}

/// <summary>A component in a system's tree, with its sub-components.</summary>
public sealed record ComponentNode(
    Guid Id,
    Guid? ParentComponentId,
    string Name,
    string? ShortDescription,
    string? TypeCode,
    Guid TemplateId,
    int SortOrder,
    DateOnly NextReviewDue,
    bool IsArchived,
    IReadOnlyList<ComponentNode> Children);

/// <summary>A watched date (certificate, secret or date field) of a record or of a component under it (spec 4.6 rollup).</summary>
public sealed record ExpiringItem(
    Guid RecordId,
    string RecordName,
    string FieldKey,
    Guid? ItemId,
    WatchKind Kind,
    string Name,
    DateOnly ExpiresOn);

/// <summary>
/// The record read model (spec 5): the record's columns, its document, the effective layout to render it with, the
/// empty required fields, its components, its knowledge-entry count and every watched date under it.
/// </summary>
public sealed record RecordDetails
{
    public required Guid Id { get; init; }

    public required RecordKind Kind { get; init; }

    /// <summary>Components only: the root system.</summary>
    public Guid? SystemId { get; init; }

    public string? SystemName { get; init; }

    public Guid? ParentComponentId { get; init; }

    public int SortOrder { get; init; }

    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public required IReadOnlyList<string> Aliases { get; init; }

    public string? TypeCode { get; init; }

    /// <summary>Systems only.</summary>
    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    public required Guid TemplateId { get; init; }

    public required string TemplateName { get; init; }

    /// <summary>The template version this record follows.</summary>
    public required int TemplateVersion { get; init; }

    /// <summary>The template's newest version. When it is higher than <see cref="TemplateVersion"/>, the editor may upgrade.</summary>
    public required int TemplateCurrentVersion { get; init; }

    /// <summary>The stored document. Save it back as it is: it never holds <c>hasStoredValue</c>.</summary>
    public required RecordDocument Document { get; init; }

    /// <summary>
    /// <see cref="RecordDocument.Values"/> as readers see them: every secret value carries <c>hasStoredValue</c>, true
    /// when a value is stored for it (spec 4.4). For read models only.
    /// </summary>
    public required JsonObject ReadValues { get; init; }

    public required EffectiveLayout Layout { get; init; }

    /// <summary>Keys of required fields that are empty (a completeness rule; never blocks a save).</summary>
    public required IReadOnlyList<string> MissingRequired { get; init; }

    public DateTime? LastReviewedAt { get; init; }

    public string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public required bool IsArchived { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required string UpdatedBy { get; init; }

    /// <summary>Send it back with the next save of this record.</summary>
    public required Guid ConcurrencyStamp { get; init; }

    /// <summary>
    /// A system's component tree, or a component's sub-components: the active ones, or, for an archived record, the
    /// ones archived together with it.
    /// </summary>
    public required IReadOnlyList<ComponentNode> Components { get; init; }

    /// <summary>Knowledge entries filed on this record itself.</summary>
    public required int KnowledgeEntryCount { get; init; }

    /// <summary>Knowledge entries of this record and of the components in <see cref="Components"/>.</summary>
    public required int KnowledgeEntryCountWithComponents { get; init; }

    /// <summary>Watched dates of this record and of the components in <see cref="Components"/>, soonest first.</summary>
    public required IReadOnlyList<ExpiringItem> Expiring { get; init; }
}
