using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Core.Records;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Search;

namespace Vitals.Data.Attachments;

/// <summary>
/// An attachment's metadata. <see cref="Inline"/>: browsers may show it in place (PNG, JPEG, GIF and WebP images).
/// <see cref="Available"/>: its file can be read; false for a file the move into the database found missing or changed,
/// until an editor uploads it again.
/// </summary>
public sealed record AttachmentDetails(
    Guid Id,
    Guid RecordId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    bool Inline,
    DateTime UploadedAt,
    string UploadedBy,
    bool Available = true);

/// <summary>An attachment with its content, open for reading. The caller disposes <see cref="Content"/>.</summary>
public sealed record AttachmentContent(AttachmentDetails Attachment, Stream Content);

/// <summary>
/// Files attached to a system or component (spec 4.5). An upload is checked before it is kept: an allowed extension, the
/// size limit, and content that matches the extension. The content type comes from the extension, never from the
/// upload. The file is stored under a generated name (in the database, a chunk at a time: the multi-server spec, 3.2),
/// its text is read for search (sub-project 4 spec 4a: a row a page in AttachmentText, or the reason it wasn't read; a
/// file whose text can't be read is still kept), then its row and its text are saved together (and audited); if that
/// save fails the file is removed again. Deleting an attachment deletes its text and its file with it, in one
/// transaction. Archived records are read-only: their attachments can be listed and downloaded, not added or deleted.
/// None of this touches the record itself (its stamp, UpdatedAt and archive batch stay as they are).
/// </summary>
public sealed class AttachmentService(
    VitalsDbContext db,
    IAttachmentStore store,
    IOptions<StorageOptions> options,
    IAttachmentTextExtractor extractor,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<AttachmentService> logger)
{
    public const string RecordMissingMessage = "This system or component does not exist.";
    public const string AttachmentMissingMessage = "This attachment does not exist.";
    public const string ArchivedMessage = "This record is archived. Restore it before changing its attachments.";
    public const string InUseMessage = "This attachment is still used in the record. Remove it from the record first.";
    public const string FileMissingMessage = "This attachment's file is missing from storage.";

    private const string FilePath = "file";

    public async Task<OperationResult<AttachmentDetails>> UploadAsync(Guid recordId, string? fileName, Stream? content, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (content is null)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, "Choose a file to upload.");
        }

        if (FileTypes.CleanFileName(fileName) is not { } name)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, "The file needs a name.");
        }

        var extension = FileTypes.ExtensionOf(name);
        var allowed = settings.Extensions;
        if (!allowed.Contains(extension, StringComparer.Ordinal) || FileTypes.Find(extension) is not { } type)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, extension.Length == 0
                ? $"The file needs an extension. Allowed types: {string.Join(", ", allowed)}."
                : $".{extension} files are not allowed. Allowed types: {string.Join(", ", allowed)}.");
        }

        var record = await db.Records.AsNoTracking().Where(r => r.Id == recordId).Select(r => new { r.IsArchived }).SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<AttachmentDetails>.NotFound(RecordMissingMessage);
        }

        if (record.IsArchived)
        {
            return OperationResult<AttachmentDetails>.Conflict(ArchivedMessage);
        }

        if (await store.SaveAsync(content, settings.MaxAttachmentBytes, cancellationToken) is not { } stored)
        {
            return OperationResult<AttachmentDetails>.Invalid(FilePath, $"The file is larger than the limit of {settings.MaxSizeText}.");
        }

        // From here on the file is stored: whatever goes wrong, it must not stay there without its row.
        AttachmentEntity attachment;
        try
        {
            if (await RefusalAsync(stored, type, cancellationToken) is { } refusal)
            {
                await DeleteQuietlyAsync(stored.StoragePath);
                return OperationResult<AttachmentDetails>.Invalid(FilePath, refusal);
            }

            var text = await ReadTextAsync(stored.StoragePath, extension, cancellationToken);
            var now = clock.GetUtcNow().UtcDateTime;
            attachment = new AttachmentEntity
            {
                RecordId = recordId,
                FileName = name,
                ContentType = type.ContentType,
                SizeBytes = stored.SizeBytes,
                Sha256 = stored.Sha256,
                StoragePath = stored.StoragePath,
                UploadedAt = now,
                UploadedBy = UserStamp.Name(user),
            };
            db.Attachments.Add(attachment);
            db.AttachmentText.AddRange(AttachmentTextRows.For(attachment.Id, text, now));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await DeleteQuietlyAsync(stored.StoragePath);
            throw;
        }

        return OperationResult<AttachmentDetails>.Ok(ToDetails(attachment));
    }

    /// <summary>A record's attachments, newest first, each saying whether its file can be read.</summary>
    public async Task<OperationResult<IReadOnlyList<AttachmentDetails>>> ListAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (!await db.Records.AnyAsync(r => r.Id == recordId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<AttachmentDetails>>.NotFound(RecordMissingMessage);
        }

        var attachments = await db.Attachments.AsNoTracking().Where(a => a.RecordId == recordId).ToListAsync(cancellationToken);
        var available = await store.WhichExistAsync([.. attachments.Select(a => a.StoragePath)], cancellationToken);
        return OperationResult<IReadOnlyList<AttachmentDetails>>.Ok(attachments
            .OrderByDescending(a => a.UploadedAt)
            .ThenBy(a => a.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(a => ToDetails(a) with { Available = available.Contains(a.StoragePath) })
            .ToList());
    }

    /// <summary>The attachment with its content. A row whose file has gone is reported (and logged) as missing.</summary>
    public async Task<OperationResult<AttachmentContent>> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var attachment = await db.Attachments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (attachment is null)
        {
            return OperationResult<AttachmentContent>.NotFound(AttachmentMissingMessage);
        }

        if (await store.OpenReadAsync(attachment.StoragePath, cancellationToken) is not { } content)
        {
            logger.LogError("The file of attachment {AttachmentId} ({StoragePath}) is missing from storage.", attachment.Id, attachment.StoragePath);
            return OperationResult<AttachmentContent>.NotFound(FileMissingMessage);
        }

        return OperationResult<AttachmentContent>.Ok(new AttachmentContent(ToDetails(attachment), content));
    }

    /// <summary>
    /// Deletes an attachment that the record no longer uses (in an attachment field, or as an image in rich text): its
    /// row, its text and its file go in one transaction, so a row never points at a missing file and no file outlives
    /// its row.
    /// </summary>
    public async Task<OperationResult<Guid>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (attachment is null)
        {
            return OperationResult<Guid>.NotFound(AttachmentMissingMessage);
        }

        var record = await db.Records.AsNoTracking().Where(r => r.Id == attachment.RecordId).Select(r => new { r.IsArchived, r.Document }).SingleAsync(cancellationToken);
        if (record.IsArchived)
        {
            return OperationResult<Guid>.Conflict(ArchivedMessage);
        }

        if (Mentions(RecordDocument.FromJson(record.Document).Values, id.ToString()))
        {
            return OperationResult<Guid>.Conflict(InUseMessage);
        }

        db.AttachmentText.RemoveRange(await db.AttachmentText.Where(t => t.AttachmentId == id).ToListAsync(cancellationToken));
        db.Attachments.Remove(attachment);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else deleted it first.
            db.ChangeTracker.Clear();
            return OperationResult<Guid>.Ok(id);
        }

        await store.DeleteAsync(attachment.StoragePath, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return OperationResult<Guid>.Ok(id);
    }

    /// <summary>
    /// The text of a stored file, for search. Reading it never stops an upload: anything but a cancelled request that
    /// goes wrong is logged and kept as the reason the file's text isn't searchable.
    /// </summary>
    private async Task<ExtractedText> ReadTextAsync(string storagePath, string extension, CancellationToken cancellationToken)
    {
        await using var content = await store.OpenReadAsync(storagePath, cancellationToken) ?? throw new IOException("A file that was just stored could not be read back.");
        try
        {
            return await extractor.ExtractAsync(extension, content, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The text of an uploaded .{Extension} file could not be read for search.", extension);
            return ExtractedText.Failed("The file couldn't be read (it may be damaged), so only its name is searchable.");
        }
    }

    /// <summary>
    /// Removes a file that must not be kept. A failure is logged and swallowed: it must not replace the refusal or the
    /// error that made the file unwanted.
    /// </summary>
    private async Task DeleteQuietlyAsync(string storagePath)
    {
        try
        {
            await store.DeleteAsync(storagePath, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The file {StoragePath} of a refused upload could not be deleted.", storagePath);
        }
    }

    /// <summary>Why a stored upload cannot be kept, or null.</summary>
    private async Task<string?> RefusalAsync(StoredFile stored, FileType type, CancellationToken cancellationToken)
    {
        if (stored.SizeBytes == 0)
        {
            return "The file is empty.";
        }

        await using var content = await store.OpenReadAsync(stored.StoragePath, cancellationToken) ?? throw new IOException("A file that was just stored could not be read back.");
        return type.Matches(content) ? null : $"The file's content is not a .{type.Extension} file.";
    }

    /// <summary>True when any text in the values contains <paramref name="id"/> (an attachment field or an image in rich text).</summary>
    private static bool Mentions(JsonNode? node, string id) => node switch
    {
        JsonObject obj => obj.Any(p => Mentions(p.Value, id)),
        JsonArray array => array.Any(item => Mentions(item, id)),
        JsonValue value => value.TryGetValue<string>(out var text) && text.Contains(id, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    private static AttachmentDetails ToDetails(AttachmentEntity a) => new(
        a.Id,
        a.RecordId,
        a.FileName,
        a.ContentType,
        a.SizeBytes,
        a.Sha256,
        FileTypes.Find(FileTypes.ExtensionOf(a.FileName))?.Inline ?? false,
        a.UploadedAt,
        a.UploadedBy);
}
