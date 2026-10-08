using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Vitals.Data.Attachments;

/// <summary>A file a store wrote: its generated name, its size and the SHA-256 of its content (lower-case hex).</summary>
public sealed record StoredFile(string StoragePath, long SizeBytes, string Sha256);

/// <summary>
/// Where attachment files live (spec 4.5; the multi-server spec, 3.2): in the database (<see cref="DatabaseAttachmentStore"/>),
/// so every server reads the same files. Files are stored under names the store generates, never the uploaded name, so
/// an upload can never choose or overwrite a file.
/// </summary>
public interface IAttachmentStore
{
    /// <summary>Stores <paramref name="content"/> under a new name. Returns null, keeping nothing, when it is longer than <paramref name="maxBytes"/>.</summary>
    Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default);

    /// <summary>The stored file, open for reading (it can seek and knows its length), or null when it is missing.</summary>
    Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default);

    /// <summary>Deletes a stored file, in the caller's transaction when it has one. A file that is already gone is not an error.</summary>
    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);

    /// <summary>Which of these files can be read (names that aren't the store's never can).</summary>
    Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default);
}

/// <summary>
/// The folder attachments were kept in before VITALS kept them in the database (<see cref="StorageOptions.AttachmentsPath"/>),
/// one file per attachment, named with a version 7 Guid (32 hex digits, no extension). It is only read now, by the
/// one-off move of those files into the database; only names of that shape are ever opened, so a changed
/// <c>StoragePath</c> in the database cannot reach another file. (Saving and deleting stay for tests that set up an old
/// folder.)
/// </summary>
public sealed partial class DiskAttachmentStore(IOptions<StorageOptions> options, ILogger<DiskAttachmentStore>? logger = null)
{
    private const int BufferBytes = 81920;

    private readonly ILogger log = logger ?? NullLogger<DiskAttachmentStore>.Instance;

    /// <summary>The folder, as an absolute path.</summary>
    public string Root => Path.GetFullPath(options.Value.AttachmentsPath);

    /// <summary>Whether the folder is on this server and holds anything.</summary>
    public bool HasFiles => Directory.Exists(Root) && Directory.EnumerateFileSystemEntries(Root).Any();

    public async Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        Directory.CreateDirectory(Root);
        var name = Guid.CreateVersion7().ToString("N");
        var path = PathOf(name);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferBytes];
        long total = 0;
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferBytes, FileOptions.Asynchronous);
        try
        {
            await using (file)
            {
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        break;
                    }

                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            if (total > maxBytes)
            {
                // The refusal for the size is the answer, whether or not the file can be removed.
                DeleteQuietly(path, name);
                return null;
            }

            return new StoredFile(name, total, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        catch
        {
            // Whatever stops the upload is the error to report, not a failure to clean up after it.
            DeleteQuietly(path, name);
            throw;
        }
    }

    private void DeleteQuietly(string path, string name)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "The unwanted attachment file {StoragePath} could not be deleted.", name);
        }
    }

    /// <summary>Whether a file of this name is in the folder.</summary>
    public bool Exists(string storagePath) => File.Exists(PathOf(storagePath));

    public Stream? OpenRead(string storagePath)
    {
        // FileShare.Delete: on Windows a delete (or a replaced attachment's clean-up) must not fail because a download has the file open.
        try
        {
            return new FileStream(PathOf(storagePath), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, BufferBytes, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Delete(string storagePath)
    {
        try
        {
            File.Delete(PathOf(storagePath));
        }
        catch (DirectoryNotFoundException)
        {
            // The folder is gone, and the file with it.
        }
    }

    private string PathOf(string storagePath) => GeneratedName().IsMatch(storagePath)
        ? Path.Combine(Root, storagePath)
        : throw new ArgumentException($"'{storagePath}' is not a storage name this store generated.", nameof(storagePath));

    [GeneratedRegex(@"^[0-9a-f]{32}\z")]
    private static partial Regex GeneratedName();
}
