using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Data.Entities;

namespace Vitals.Data.Attachments;

/// <summary>
/// Files in the database (the multi-server spec, 3.2), so every server reads the same ones: each file in
/// <c>AttachmentChunks</c>, 4 MB a chunk, under a name the store generates (a new version 7 Guid, 32 hex digits), never
/// the uploaded name. Only names of that shape are ever read or deleted.
/// <list type="bullet">
/// <item>Writing reads the upload a chunk at a time, counting its size and SHA-256, and stops at the size limit; the
/// chunks are written in one transaction (the caller's, when it has one open), so a file that fails or is too large
/// leaves nothing behind. An empty file is one empty chunk.</item>
/// <item>Reading returns a <see cref="ChunkedReadStream"/>: a chunk at a time, through the caller's context, so the
/// stream is read before that context is used for anything else (as every caller does: an upload's checks, a download's
/// response, an export's copy).</item>
/// <item>Deleting removes the chunks through the caller's context, so in the caller's transaction when it has one.</item>
/// <item>Until the one-off move of the files kept on disk before has finished (<see cref="AttachmentMove"/>), a file
/// not in the database yet is read from that folder (<paramref name="legacy"/>), as it was before.</item>
/// </list>
/// </summary>
public sealed partial class DatabaseAttachmentStore(VitalsDbContext db, DiskAttachmentStore? legacy = null, ILogger<DatabaseAttachmentStore>? logger = null) : IAttachmentStore
{
    /// <summary>The size of every chunk but a file's last.</summary>
    public const int ChunkBytes = 4 * 1024 * 1024;

    private readonly ILogger log = logger ?? NullLogger<DatabaseAttachmentStore>.Instance;

    /// <summary>Stores <paramref name="content"/> under a new name. Returns null, keeping nothing, when it is longer than <paramref name="maxBytes"/>.</summary>
    public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) =>
        WriteAsync(Guid.CreateVersion7().ToString("N"), content, maxBytes, keep: null, cancellationToken);

    /// <summary>
    /// The stored file, open for reading, or null when it is missing (or damaged, which is logged). While the move of the
    /// files kept on disk before hasn't finished, a file not in the database yet is read from disk.
    /// </summary>
    public async Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fileId = IdOf(storagePath);
        var chunks = await db.AttachmentChunks
            .AsNoTracking()
            .Where(c => c.FileId == fileId)
            .OrderBy(c => c.ChunkIndex)
            .Select(c => new { c.ChunkIndex, Length = (long)c.Data.Length })
            .ToListAsync(cancellationToken);
        if (chunks.Count == 0)
        {
            return legacy is not null && !await AttachmentMove.IsFinishedAsync(db, cancellationToken) ? legacy.OpenRead(storagePath) : null;
        }

        var whole = chunks.Select((c, i) => c.ChunkIndex == i && (c.Length == ChunkBytes || i == chunks.Count - 1)).All(ok => ok);
        if (!whole)
        {
            log.LogError("The stored file {StoragePath} is damaged: its chunks are not whole and in order.", storagePath);
            return null;
        }

        return new ChunkedReadStream(
            chunks.Sum(c => c.Length),
            ChunkBytes,
            index => Chunk(fileId, index).SingleOrDefault(),
            (index, cancel) => Chunk(fileId, index).SingleOrDefaultAsync(cancel));
    }

    /// <summary>Deletes a stored file's chunks, in the caller's transaction when it has one. A file already gone is not an error.</summary>
    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fileId = IdOf(storagePath);
        return db.AttachmentChunks.Where(c => c.FileId == fileId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Which of these files can be read: those in the database and, until the move has finished, those still only on
    /// disk. One query for the database's.
    /// </summary>
    public async Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storagePaths);
        var names = storagePaths.Where(p => GeneratedName().IsMatch(p)).Distinct(StringComparer.Ordinal).ToList();
        var ids = names.Select(p => Guid.ParseExact(p, "N")).ToList();
        var stored = await db.AttachmentChunks.AsNoTracking().Where(c => c.ChunkIndex == 0 && ids.Contains(c.FileId)).Select(c => c.FileId).ToListAsync(cancellationToken);
        var found = stored.Select(id => id.ToString("N")).ToHashSet(StringComparer.Ordinal);
        if (legacy is not null && found.Count < names.Count && !await AttachmentMove.IsFinishedAsync(db, cancellationToken))
        {
            found.UnionWith(names.Where(p => !found.Contains(p) && legacy.Exists(p)));
        }

        return found;
    }

    /// <summary>
    /// Writes <paramref name="content"/> under <paramref name="storagePath"/> a chunk at a time, in one transaction, and
    /// keeps it only when it is no longer than <paramref name="maxBytes"/> and <paramref name="keep"/> (if given) accepts
    /// what was written. Returns what was kept, or null.
    /// </summary>
    internal async Task<StoredFile?> WriteAsync(string storagePath, Stream content, long maxBytes, Func<StoredFile, bool>? keep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var fileId = IdOf(storagePath);
        IDbContextTransaction? owned = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[ChunkBytes];
            long total = 0;
            var index = 0;
            int read;
            do
            {
                read = await content.ReadAtLeastAsync(buffer, ChunkBytes, throwOnEndOfStream: false, cancellationToken);
                total += read;
                if (total > maxBytes)
                {
                    await DiscardAsync(owned, fileId);
                    return null;
                }

                if (read > 0 || index == 0)
                {
                    hash.AppendData(buffer, 0, read);
                    var data = read == ChunkBytes ? buffer : buffer[..read];
                    await db.Database.ExecuteSqlAsync($"INSERT INTO AttachmentChunks (FileId, ChunkIndex, Data) VALUES ({fileId}, {index}, {data})", cancellationToken);
                    index++;
                }
            }
            while (read == ChunkBytes);

            var stored = new StoredFile(storagePath, total, Convert.ToHexStringLower(hash.GetHashAndReset()));
            if (keep is not null && !keep(stored))
            {
                await DiscardAsync(owned, fileId);
                return null;
            }

            if (owned is not null)
            {
                await owned.CommitAsync(cancellationToken);
            }

            return stored;
        }
        catch
        {
            // Whatever stopped the write is the error to report, not a failure to clean up after it.
            try
            {
                await DiscardAsync(owned, fileId);
            }
            catch (Exception cleanUp)
            {
                log.LogWarning(cleanUp, "The chunks of the unwanted file {StoragePath} could not be removed.", storagePath);
            }

            throw;
        }
        finally
        {
            if (owned is not null)
            {
                await owned.DisposeAsync();
            }
        }
    }

    /// <summary>The id of a name this store generates; anything else is refused, so a changed name can't reach another file.</summary>
    internal static Guid IdOf(string storagePath) => GeneratedName().IsMatch(storagePath)
        ? Guid.ParseExact(storagePath, "N")
        : throw new ArgumentException($"'{storagePath}' is not a storage name this store generated.", nameof(storagePath));

    private IQueryable<byte[]> Chunk(Guid fileId, int index) =>
        db.AttachmentChunks.AsNoTracking().Where(c => c.FileId == fileId && c.ChunkIndex == index).Select(c => c.Data);

    /// <summary>Undoes a write: the store's own transaction is rolled back; in the caller's, its chunks are deleted.</summary>
    private async Task DiscardAsync(IDbContextTransaction? owned, Guid fileId)
    {
        if (owned is not null)
        {
            await owned.RollbackAsync(CancellationToken.None);
        }
        else
        {
            await db.AttachmentChunks.Where(c => c.FileId == fileId).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    [GeneratedRegex(@"^[0-9a-f]{32}\z")]
    private static partial Regex GeneratedName();
}
