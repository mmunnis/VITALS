using Vitals.Core.Export;

namespace Vitals.Data.Entities;

/// <summary>
/// A piece of a stored file (an attachment, or the export theme's logo), so every server reads the same files (the
/// multi-server spec, 3.2): 4 MB each but the last, in order from 0. <see cref="FileId"/> is the file's name in the
/// store (an attachment's <c>StoragePath</c>, or the logo's id), not a key of another table: a file's pieces are written
/// before its row exists, and a logo has no row of its own.
/// </summary>
public sealed class AttachmentChunkEntity
{
    public Guid FileId { get; set; }

    public int ChunkIndex { get; set; }

    public required byte[] Data { get; set; }
}

/// <summary>
/// Where a bulk export is: waiting its turn in line, making its file, its file ready to download, stopped, or its file
/// removed.
/// </summary>
public enum BulkExportState
{
    Waiting,
    Running,
    Ready,
    Failed,
    Removed,
}

/// <summary>
/// Why a bulk export stopped, in words a person can act on (never the error's own text, which is logged): a system's
/// file couldn't be made, the .zip couldn't be written (the disk is full, or the folder can't be written), the systems
/// or the export theme couldn't be read (or the person's account is no longer active), or the .zip grew past
/// Storage:MaxBulkExportBytes.
/// </summary>
public enum BulkExportFailure
{
    System,
    Storage,
    Start,
    Size,
}

/// <summary>Why a bulk export's file is gone: it was downloaded, a day passed, or a newer bulk export replaced it.</summary>
public enum BulkExportRemoval
{
    Downloaded,
    Expired,
    Replaced,
}

/// <summary>
/// A bulk export (sub-project 3 spec 3c, 9; the multi-server spec, 3.3), kept in the database so every server sees the
/// same line: whose it is, of which systems, and how far it has got. A worker on any server runs it while it holds the
/// job's lease (<see cref="LeaseOwner"/> until <see cref="LeaseUntil"/>), renewing it as it goes; each time a worker
/// takes the job <see cref="Attempt"/> goes up by one, and only that attempt may change it or store its file;
/// <see cref="Takeovers"/> counts the takes after a lease ran out.
/// </summary>
public sealed class BulkExportJobEntity
{
    public Guid Id { get; set; }

    /// <summary>Its place in the line: the order jobs were asked for (the bulk export line's counter).</summary>
    public long Sequence { get; set; }

    /// <summary>Whose it is: only they see it and download its file.</summary>
    public Guid OwnerId { get; set; }

    public required string OwnerName { get; set; }

    /// <summary>The owner while the job waits or runs, null otherwise: unique, so a person has one at a time.</summary>
    public Guid? ActiveOwnerId { get; set; }

    public ExportFormat Format { get; set; }

    /// <summary>Every system, archived ones too (only when <see cref="Chosen"/> is null).</summary>
    public bool IncludeArchived { get; set; }

    /// <summary>The chosen systems as JSON (<c>[{"id":…,"name":…}]</c>, by the names they had when chosen); null for every system.</summary>
    public string? Chosen { get; set; }

    public BulkExportState State { get; set; }

    /// <summary>The server whose worker holds the lease (for the logs), while it runs.</summary>
    public string? LeaseOwner { get; set; }

    /// <summary>When the lease ends unless it is renewed; another server may take the job after that.</summary>
    public DateTime? LeaseUntil { get; set; }

    /// <summary>How many times a worker has taken it (0 while it waits for the first).</summary>
    public int Attempt { get; set; }

    /// <summary>How many times it was taken over after its server stopped without giving it back (its lease ran out).</summary>
    public int Takeovers { get; set; }

    public int Total { get; set; }

    public int Done { get; set; }

    /// <summary>The system being exported now, or the one whose file couldn't be made.</summary>
    public string? Current { get; set; }

    public BulkExportFailure? Failure { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public string? FileName { get; set; }

    public long? SizeBytes { get; set; }

    public int SystemFiles { get; set; }

    public long JsonBytes { get; set; }

    public long ReadmeBytes { get; set; }

    /// <summary>Chosen systems deleted before they could be exported, by the names they had when chosen.</summary>
    public List<string> NotExported { get; set; } = [];

    public DateTime? RemovedAt { get; set; }

    public BulkExportRemoval? RemovedBecause { get; set; }
}

/// <summary>
/// A piece of a finished bulk export's .zip (4 MB each but the last, in order from 0), written by one attempt of its
/// job. No key ties it to the job: a worker that lost its lease may still be writing, and the sweep removes every piece
/// no running or ready attempt owns.
/// </summary>
public sealed class BulkExportChunkEntity
{
    public Guid JobId { get; set; }

    public int Attempt { get; set; }

    public int ChunkIndex { get; set; }

    public required byte[] Data { get; set; }
}
