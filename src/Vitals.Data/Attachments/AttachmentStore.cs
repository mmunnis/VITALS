using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Vitals.Data.Attachments;

/// <summary>A file the store wrote: its generated name, its size and the SHA-256 of its content (lower-case hex).</summary>
public sealed record StoredFile(string StoragePath, long SizeBytes, string Sha256);

/// <summary>
/// Where attachment files live (spec 4.5). Files are stored under names the store generates, never the uploaded name,
/// so an upload can never choose or overwrite a path. The disk store is the only one for now.
/// </summary>
public interface IAttachmentStore
{
    /// <summary>Writes <paramref name="content"/> under a new name. Returns null, keeping nothing, when it is longer than <paramref name="maxBytes"/>.</summary>
    Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default);

    /// <summary>The stored file, open for reading, or null when it is missing.</summary>
    Stream? OpenRead(string storagePath);

    /// <summary>Deletes a stored file. A file that is already gone is not an error.</summary>
    void Delete(string storagePath);
}

/// <summary>
/// Attachments on disk under <see cref="StorageOptions.AttachmentsPath"/>, one file per attachment, named with a new
/// version 7 Guid (32 hex digits, no extension). Only names of that shape are ever opened or deleted, so a changed
/// <c>StoragePath</c> in the database cannot reach another file.
/// </summary>
public sealed partial class DiskAttachmentStore(IOptions<StorageOptions> options, ILogger<DiskAttachmentStore>? logger = null) : IAttachmentStore
{
    private const int BufferBytes = 81920;

    private readonly ILogger log = logger ?? NullLogger<DiskAttachmentStore>.Instance;

    /// <summary>The folder, as an absolute path.</summary>
    public string Root => Path.GetFullPath(options.Value.AttachmentsPath);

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
