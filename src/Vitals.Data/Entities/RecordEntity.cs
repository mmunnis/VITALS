namespace Vitals.Data.Entities;

/// <summary>
/// A system or a component (spec 4.1). Both live in the Records table (table-per-hierarchy, discriminator column Kind).
/// Editor-owned columns: Name, ShortDescription, Aliases, TypeCode, ClassCode, Owner*, Document, ParentComponentId, SortOrder.
/// Only writes of those regenerate <see cref="ConcurrencyStamp"/>.
/// </summary>
public abstract class RecordEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public string? ShortDescription { get; set; }

    /// <summary>Stored as a JSON array of strings.</summary>
    public List<string> Aliases { get; set; } = [];

    /// <summary>Lookup SystemType. Required for systems, optional for components (enforced by the domain service).</summary>
    public string? TypeCode { get; set; }

    public string? OwnerName { get; set; }

    public string? OwnerEmail { get; set; }

    public Guid TemplateId { get; set; }

    public int TemplateVersion { get; set; }

    /// <summary>The record document (spec 4.3) as JSON text. Never queried inside the database.</summary>
    public string Document { get; set; } = "{}";

    public DateTime? LastReviewedAt { get; set; }

    public string? LastReviewedBy { get; set; }

    public DateOnly NextReviewDue { get; set; }

    public bool IsArchived { get; set; }

    /// <summary>
    /// Set by an archive on the record and on every component it archives with it, so a restore brings back exactly
    /// those. Null while the record is active.
    /// </summary>
    public Guid? ArchiveBatchId { get; set; }

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }

    /// <summary>EF concurrency token. Regenerated only by writes of editor-owned content.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

public sealed class SystemRecord : RecordEntity
{
    /// <summary>Lookup SystemClass; sets the review cycle of the system and its components.</summary>
    public string? ClassCode { get; set; }
}

public sealed class ComponentRecord : RecordEntity
{
    /// <summary>The root system.</summary>
    public Guid SystemId { get; set; }

    /// <summary>Set for a sub-component. Depth is at most two (enforced by the domain service).</summary>
    public Guid? ParentComponentId { get; set; }

    /// <summary>Order among siblings.</summary>
    public int SortOrder { get; set; }
}
