using Vitals.Core.Search;

namespace Vitals.Data.Entities;

/// <summary>
/// The text of one page, sheet or slide of an attachment (sub-project 4 spec 4a), read when the file was uploaded, so
/// any server can index it without the file. A file with no text to keep (it failed, isn't read, or has no text) has
/// one row, page 0, with no text and the reason. Every row of a file has the file's status.
/// </summary>
public sealed class AttachmentTextEntity
{
    public Guid AttachmentId { get; set; }

    /// <summary>From 1 (a PDF or Word page, a sheet, a slide); 0 for a file with no text kept.</summary>
    public int Page { get; set; }

    /// <summary>A sheet's name; null otherwise.</summary>
    public string? Name { get; set; }

    public string? Text { get; set; }

    public ExtractionStatus Status { get; set; }

    /// <summary>Why the file is Partial, Failed or NotRead, or has no text, in words a person reads.</summary>
    public string? Reason { get; set; }

    public DateTime ExtractedAt { get; set; }
}

/// <summary>What a row of the change feed is about (sub-project 4 spec 4).</summary>
public enum SearchEntityKind
{
    Record,
    KnowledgeEntry,
    Attachment,
}

public enum SearchChangeKind
{
    Created,
    Updated,
    Deleted,
}

/// <summary>
/// One change that search must apply, written in the same transaction as the change itself (sub-project 4 spec 4,
/// "The change feed"). <see cref="Sequence"/> is given by the database (an identity on SQL Server, an autoincrement on
/// SQLite), so it only ever grows; readers allow for numbers that commit out of order or never (see
/// <c>ChangeFeedCursor</c>). Rows older than a week are trimmed.
/// </summary>
public sealed class SearchChangeEntity
{
    public long Sequence { get; set; }

    public SearchEntityKind EntityKind { get; set; }

    public Guid EntityId { get; set; }

    /// <summary>The system or component whose search documents change (an entry's or a file's record).</summary>
    public Guid RecordId { get; set; }

    public SearchChangeKind Change { get; set; }

    public DateTime At { get; set; }
}
