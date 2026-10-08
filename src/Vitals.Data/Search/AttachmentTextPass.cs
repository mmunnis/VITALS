using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>
/// The one-off pass over attachments uploaded before search existed (sub-project 4 spec 4a, "Existing attachments"):
/// it reads the text of every attachment that has no AttachmentText rows (or only a Busy one: VITALS was reading two
/// other files when it was uploaded), oldest first, one at a time. Each file is
/// first claimed with a row that says reading didn't finish (Failed, <see cref="UnfinishedReason"/>), committed on its
/// own: another server running the same pass can't claim it too, and a file whose reading stops VITALS (or never
/// ends) isn't read again at every start; stopping VITALS while a file is read gives the claim back. The text then
/// replaces the claim, in one save with its change feed row, so
/// the index picks it up. A file missing from storage is recorded as Failed with the reason, once the move of files
/// from disk into the database has finished (until then the file may be on another server's disk, so it is left for a
/// later start, and its claim given back). The attachment deleted
/// meanwhile makes that one save fail, and the pass goes on. Once every attachment has text it finds nothing to do,
/// so running it at every start costs one query.
/// </summary>
public sealed class AttachmentTextPass(
    VitalsDbContext db,
    IAttachmentStore store,
    IAttachmentTextExtractor extractor,
    TimeProvider clock,
    ILogger<AttachmentTextPass> logger)
{
    public const string MissingFileReason = "The file is missing from storage, so its text isn't searchable.";

    public const string UnopenedFileReason = "The file couldn't be opened, so its text isn't searchable.";

    public const string UnfinishedReason = "Reading it didn't finish, so only its name is searchable.";

    /// <summary>Reads the text of every attachment that has none. Returns how many it stored.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var ids = await db.Attachments
            .AsNoTracking()
            .Where(a => !db.AttachmentText.Any(t => t.AttachmentId == a.Id && t.Status != ExtractionStatus.Busy))
            .OrderBy(a => a.UploadedAt)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        var stored = 0;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
            var rows = await db.AttachmentText.Where(t => t.AttachmentId == id).ToListAsync(cancellationToken);
            if (attachment is null || rows.Any(t => t.Status != ExtractionStatus.Busy))
            {
                continue;
            }

            // A file left Busy (VITALS was reading two others when it came) is claimed by its own row.
            var busy = rows.SingleOrDefault();
            var busyReason = busy?.Reason;
            var claim = busy ?? new AttachmentTextEntity { AttachmentId = id, Page = 0 };
            (claim.Status, claim.Reason, claim.ExtractedAt) = (ExtractionStatus.Failed, UnfinishedReason, clock.GetUtcNow().UtcDateTime);
            if (busy is null)
            {
                db.AttachmentText.Add(claim);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                logger.LogInformation(ex, "Attachment {AttachmentId} is being read by another server, or was deleted.", id);
                continue;
            }

            ExtractedText? text;
            try
            {
                text = await ReadAsync(attachment, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // VITALS is stopping: give the file back, so the next start reads it.
                db.AttachmentText.Remove(claim);
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            if (text is null)
            {
                // Not in the database yet, and not on this server's disk: give the file back for a later start.
                if (busy is null)
                {
                    db.AttachmentText.Remove(claim);
                }
                else
                {
                    (claim.Status, claim.Reason) = (ExtractionStatus.Busy, busyReason);
                }

                await db.SaveChangesAsync(CancellationToken.None);
                continue;
            }

            var pages = AttachmentTextRows.For(attachment.Id, text, clock.GetUtcNow().UtcDateTime).ToList();
            if (pages.SingleOrDefault(r => r.Page == 0) is { } whole)
            {
                (claim.Status, claim.Reason, claim.ExtractedAt) = (whole.Status, whole.Reason, whole.ExtractedAt);
            }
            else
            {
                db.AttachmentText.Remove(claim);
                db.AttachmentText.AddRange(pages);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                stored++;
            }
            catch (DbUpdateException ex)
            {
                logger.LogInformation(ex, "The text of attachment {AttachmentId} was not stored: the attachment was deleted meanwhile.", id);
            }
        }

        db.ChangeTracker.Clear();
        return stored;
    }

    /// <summary>The file's text, or null when its file isn't readable here yet (the move from disk hasn't finished).</summary>
    private async Task<ExtractedText?> ReadAsync(AttachmentEntity attachment, CancellationToken cancellationToken)
    {
        Stream? opened;
        try
        {
            opened = await store.OpenReadAsync(attachment.StoragePath, cancellationToken);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file of attachment {AttachmentId} could not be opened, so its text can't be read.", attachment.Id);
            return ExtractedText.Failed(UnopenedFileReason);
        }

        await using var content = opened;
        if (content is null && !await AttachmentMove.IsFinishedAsync(db, cancellationToken))
        {
            return null;
        }

        if (content is null)
        {
            logger.LogWarning("The file of attachment {AttachmentId} ({StoragePath}) is missing from storage, so its text can't be read.", attachment.Id, attachment.StoragePath);
            return ExtractedText.Failed(MissingFileReason);
        }

        try
        {
            return await extractor.ExtractAsync(FileTypes.ExtensionOf(attachment.FileName), content, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The text of attachment {AttachmentId} could not be read for search.", attachment.Id);
            return ExtractedText.Failed("The file couldn't be read (it may be damaged), so only its name is searchable.");
        }
    }
}
