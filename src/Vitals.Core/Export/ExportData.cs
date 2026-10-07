using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Export;

/// <summary>
/// A system or component as stored, for the JSON export (sub-project 3 spec 3a): its columns and its document, with each
/// secret's <c>hasStoredValue</c> and never a value. Without sensitive fields, secrets and certificates are taken out.
/// </summary>
public sealed record ExportedRecord
{
    public required Guid Id { get; init; }

    /// <summary>"system" or "component".</summary>
    public required string Kind { get; init; }

    public Guid? SystemId { get; init; }

    public Guid? ParentComponentId { get; init; }

    public int SortOrder { get; init; }

    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public required IReadOnlyList<string> Aliases { get; init; }

    public string? TypeCode { get; init; }

    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    public required Guid TemplateId { get; init; }

    public required string TemplateName { get; init; }

    public required int TemplateVersion { get; init; }

    public required JsonObject Values { get; init; }

    public required IReadOnlyList<SectionDefinition> ExtraSections { get; init; }

    public required IReadOnlyList<FieldDefinition> ExtraFields { get; init; }

    public DateTime? LastReviewedAt { get; init; }

    public string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public required bool IsArchived { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required string UpdatedBy { get; init; }
}

/// <summary>A knowledge entry as stored; symptoms, cause and solution are the sanitized rich text.</summary>
public sealed record ExportedKnowledgeEntry(
    Guid Id,
    long Number,
    string DisplayNumber,
    Guid RecordId,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy);

/// <summary>A link as stored: from one record to another, with its type's code and its note.</summary>
public sealed record ExportedLink(Guid Id, Guid FromRecordId, Guid ToRecordId, string LinkTypeCode, string? Note);

/// <summary>What the JSON export writes, besides its envelope.</summary>
public sealed record ExportData(
    ExportedRecord Record,
    IReadOnlyList<ExportedRecord> Components,
    IReadOnlyList<ExportedKnowledgeEntry> KnowledgeEntries,
    IReadOnlyList<ExportedLink> Links,
    IReadOnlyList<ExportAttachment> Attachments);

/// <summary>One export, ready for a renderer: the document every format but JSON renders, and the stored data JSON writes.</summary>
public sealed record ExportBundle(ExportDocument Document, ExportData Data)
{
    public ExportFacts Facts => Document.Facts;
}
