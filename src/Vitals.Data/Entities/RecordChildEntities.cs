namespace Vitals.Data.Entities;

/// <summary>Saved independently of its record, so adding one never conflicts with an open edit.</summary>
public sealed class KnowledgeEntryEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Displayed as KB-0031. Unique; taken from the KnowledgeEntry counter.</summary>
    public long Number { get; set; }

    public Guid RecordId { get; set; }

    public required string Title { get; set; }

    public string? Symptoms { get; set; }

    public string? Cause { get; set; }

    public required string Solution { get; set; }

    /// <summary>Stored as a JSON array of strings.</summary>
    public List<string> Tags { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }

    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

public sealed class ReviewEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public DateTime ReviewedAt { get; set; }

    public required string ReviewedBy { get; set; }

    public string? Note { get; set; }
}

/// <summary>A relationship shown on both records (spec 4.5).</summary>
public sealed class RecordLinkEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid FromRecordId { get; set; }

    public Guid ToRecordId { get; set; }

    /// <summary>Lookup LinkType.</summary>
    public required string LinkTypeCode { get; set; }

    public string? Note { get; set; }
}

/// <summary>Attachment metadata. Upload and storage arrive in Phase 4.</summary>
public sealed class AttachmentEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public required string FileName { get; set; }

    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }

    /// <summary>Lower-case hex.</summary>
    public required string Sha256 { get; set; }

    /// <summary>Generated name under Storage:AttachmentsPath, never the uploaded name.</summary>
    public required string StoragePath { get; set; }

    public DateTime UploadedAt { get; set; }

    public required string UploadedBy { get; set; }
}
