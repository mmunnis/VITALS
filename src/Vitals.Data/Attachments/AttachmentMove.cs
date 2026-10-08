using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Data.Attachments;

/// <summary>How a run of the move went.</summary>
public enum AttachmentMoveOutcome
{
    /// <summary>It had finished before (on this server or another): nothing to do.</summary>
    AlreadyDone,

    /// <summary>Another server is moving the files (it holds the lease); try again later.</summary>
    Busy,

    /// <summary>
    /// Files wait to be moved, but this server doesn't have the folder they were kept in (or it is empty): a server that
    /// has it moves them. Try again later.
    /// </summary>
    NotHere,

    /// <summary>Every file was moved, or found missing or changed; the move won't run again.</summary>
    Finished,
}

/// <summary>What a run of the move did: how it went, how many files it moved and how many it couldn't.</summary>
public sealed record AttachmentMoveResult(AttachmentMoveOutcome Outcome, int Moved, int Unavailable);

/// <summary>
/// The one-off move of the files kept on disk before attachments moved into the database (the multi-server spec, 3.2):
/// every attachment, and the export theme's logos (the theme's and those waiting for a save), whose file isn't in the
/// database yet is copied from <see cref="StorageOptions.AttachmentsPath"/> into it, oldest first, each in one
/// transaction, and kept only when its size and SHA-256 are the ones its row recorded (a logo's size). A file that is
/// missing or has changed is logged and left alone: its attachment shows as unavailable until an editor uploads it
/// again. Files on disk are never deleted. Only a server that has the folder (with something in it) moves files, so a
/// server added after the upgrade never decides they are all missing. One server moves at a time: it holds a lease (a
/// counter holding when the lease ends, taken and renewed by a conditional update) and renews it before each file;
/// another server takes over once a lease has run out. Stopping VITALS gives the lease back. When every file has been
/// dealt with (or there was nothing to move) the move is recorded as finished, and from then on it costs one query a
/// start.
/// </summary>
public sealed class AttachmentMove(
    VitalsDbContext db,
    DatabaseAttachmentStore store,
    DiskAttachmentStore disk,
    ExportThemeService theme,
    IOptions<StorageOptions> options,
    TimeProvider clock,
    ILogger<AttachmentMove> logger)
{
    /// <summary>The counter that exists once the move has finished.</summary>
    public const string FinishedCounter = "Attachments:MovedToDatabase";

    /// <summary>The counter holding when the current lease ends (in ticks; 0 when nobody holds it).</summary>
    public const string LeaseCounter = "Attachments:MoveLease";

    /// <summary>How long a lease lasts unless it is renewed (it is renewed before each file).</summary>
    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(5);

    private long _lease;

    /// <summary>Whether the move has finished (on any server).</summary>
    public static Task<bool> IsFinishedAsync(VitalsDbContext db, CancellationToken cancellationToken = default) =>
        db.Counters.AnyAsync(c => c.Name == FinishedCounter, cancellationToken);

    /// <summary>
    /// Moves the files that aren't in the database yet, unless the move has finished, another server is moving them,
    /// or this server doesn't have the folder they were kept in.
    /// </summary>
    public async Task<AttachmentMoveResult> RunAsync(CancellationToken cancellationToken = default)
    {
        if (await IsFinishedAsync(db, cancellationToken))
        {
            return new AttachmentMoveResult(AttachmentMoveOutcome.AlreadyDone, 0, 0);
        }

        var waiting = (await PendingAsync(cancellationToken)).Count;
        if (waiting > 0 && !disk.HasFiles)
        {
            return new AttachmentMoveResult(AttachmentMoveOutcome.NotHere, 0, waiting);
        }

        if (!await TakeLeaseAsync(cancellationToken))
        {
            return new AttachmentMoveResult(AttachmentMoveOutcome.Busy, 0, 0);
        }

        var (moved, unavailable) = (0, 0);
        try
        {
            // Again under the lease: a server that held it before may have moved some meanwhile.
            foreach (var file in await PendingAsync(cancellationToken))
            {
                if (!await RenewLeaseAsync(cancellationToken))
                {
                    logger.LogWarning("Another server took over moving attachments into the database; this one stopped.");
                    return new AttachmentMoveResult(AttachmentMoveOutcome.Busy, moved, unavailable);
                }

                if (await MoveAsync(file.Id, file.StoragePath, file.SizeBytes, file.Sha256, cancellationToken))
                {
                    moved++;
                }
                else
                {
                    unavailable++;
                }
            }

            db.Counters.Add(new CounterEntity { Name = FinishedCounter, Value = moved });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A server whose lease this one took after it ran out finished first.
                db.ChangeTracker.Clear();
            }
        }
        catch
        {
            await ReleaseLeaseAsync();
            throw;
        }

        await ReleaseLeaseAsync();
        if (moved + unavailable > 0)
        {
            logger.LogWarning(
                "Moved {Moved} attachment files from {Folder} into the database; {Unavailable} could not be moved (see the warnings above) and show as unavailable until they are uploaded again. VITALS no longer reads {Folder}: keep a copy until the attachments have been checked, then it can be removed.",
                moved,
                options.Value.AttachmentsPath,
                unavailable,
                options.Value.AttachmentsPath);
        }

        return new AttachmentMoveResult(AttachmentMoveOutcome.Finished, moved, unavailable);
    }

    /// <summary>The files not in the database yet: attachments, oldest first, then the theme's logos.</summary>
    private async Task<List<(Guid? Id, string StoragePath, long SizeBytes, string? Sha256)>> PendingAsync(CancellationToken cancellationToken)
    {
        var inDatabase = (await db.AttachmentChunks.AsNoTracking().Where(c => c.ChunkIndex == 0).Select(c => c.FileId).ToListAsync(cancellationToken)).ToHashSet();
        var attachments = await db.Attachments.AsNoTracking()
            .OrderBy(a => a.UploadedAt)
            .Select(a => new { a.Id, a.StoragePath, a.SizeBytes, a.Sha256 })
            .ToListAsync(cancellationToken);
        return [.. attachments.Select(a => (Id: (Guid?)a.Id, a.StoragePath, a.SizeBytes, Sha256: (string?)a.Sha256))
            .Concat((await theme.StoredLogosAsync(cancellationToken)).Select(l => (Id: (Guid?)null, StoragePath: l.Id.ToString("N"), l.SizeBytes, Sha256: (string?)null)))
            .Where(f => !Guid.TryParseExact(f.StoragePath, "N", out var id) || !inDatabase.Contains(id))];
    }

    /// <summary>Copies one file into the database, keeping it only when it is the file its row recorded. False when it couldn't be.</summary>
    private async Task<bool> MoveAsync(Guid? attachmentId, string storagePath, long sizeBytes, string? sha256, CancellationToken cancellationToken)
    {
        Stream? content;
        try
        {
            content = disk.OpenRead(storagePath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file {StoragePath} could not be read from {Folder}, so it was not moved into the database and shows as unavailable.", storagePath, options.Value.AttachmentsPath);
            return false;
        }

        if (content is null)
        {
            logger.LogWarning("The file {StoragePath} is missing from {Folder}, so it was not moved into the database and shows as unavailable.", storagePath, options.Value.AttachmentsPath);
            return false;
        }

        StoredFile? kept;
        await using (content)
        {
            kept = await store.WriteAsync(
                storagePath,
                content,
                sizeBytes,
                written => written.SizeBytes == sizeBytes && (sha256 is null || string.Equals(written.Sha256, sha256, StringComparison.OrdinalIgnoreCase)),
                cancellationToken);
        }

        if (kept is null)
        {
            logger.LogWarning("The file {StoragePath} in {Folder} is not the file that was uploaded (its size or SHA-256 differs), so it was not moved into the database and shows as unavailable.", storagePath, options.Value.AttachmentsPath);
            return false;
        }

        // An attachment deleted (or a logo replaced) while its file was copied leaves nothing behind.
        var stillUsed = attachmentId is { } id
            ? await db.Attachments.AnyAsync(a => a.Id == id && a.StoragePath == storagePath, cancellationToken)
            : (await theme.StoredLogosAsync(cancellationToken)).Any(l => l.Id.ToString("N") == storagePath);
        if (!stillUsed)
        {
            await store.DeleteAsync(storagePath, cancellationToken);
        }

        return true;
    }

    private async Task<bool> TakeLeaseAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcTicks;
        var held = await db.Counters.AsNoTracking().Where(c => c.Name == LeaseCounter).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken);
        if (held > now)
        {
            return false;
        }

        var lease = NewLease();
        if (held is null)
        {
            db.Counters.Add(new CounterEntity { Name = LeaseCounter, Value = lease });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another server took it first.
                db.ChangeTracker.Clear();
                return false;
            }

            db.ChangeTracker.Clear();
        }
        else if (await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == held).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, lease), cancellationToken) == 0)
        {
            return false;
        }

        _lease = lease;
        return true;
    }

    private async Task<bool> RenewLeaseAsync(CancellationToken cancellationToken)
    {
        var lease = NewLease();
        if (await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == _lease).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, lease), cancellationToken) == 0)
        {
            return false;
        }

        _lease = lease;
        return true;
    }

    /// <summary>Lets another server take the lease at once (when it is still this one's).</summary>
    private async Task ReleaseLeaseAsync()
    {
        try
        {
            await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == _lease).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, 0L), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The lease on moving attachments into the database could not be given back; another server takes over when it runs out.");
        }
    }

    /// <summary>When a lease taken now ends, in ticks, with a random part below a millisecond so two servers never hold the same value.</summary>
    private long NewLease()
    {
        var until = (clock.GetUtcNow() + LeaseLength).UtcTicks;
        return until - (until % TimeSpan.TicksPerMillisecond) + Random.Shared.NextInt64(1, TimeSpan.TicksPerMillisecond);
    }
}
