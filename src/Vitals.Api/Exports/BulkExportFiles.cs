using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;

namespace Vitals.Api.Exports;

/// <summary>
/// The folder where this server makes bulk exports' .zip files before they go into the database
/// (<see cref="StorageOptions.BulkExportsPath"/>, the server's own): a job's <c>{id}.zip.part</c> and its
/// <c>{id}.envelopes.part</c> (and <c>{id}.zip</c>, left by earlier versions). Only files with those names are ever
/// deleted, whatever else the folder holds.
/// </summary>
public sealed partial class BulkExportFiles(IOptions<StorageOptions> storage, TimeProvider clock, ILogger<BulkExportFiles> logger)
{
    public string Folder => storage.Value.BulkExportsPath;

    /// <summary>The largest a bulk export's .zip may grow (Storage:MaxBulkExportBytes).</summary>
    public long MaxBytes => storage.Value.MaxBulkExportBytes;

    /// <summary>Where a job's .zip is written while it is made.</summary>
    public string PathOf(Guid id) => Path.Combine(Folder, $"{id:N}.zip.part");

    /// <summary>Where a running job keeps its systems' envelopes until vitals-export.json is written.</summary>
    public string ScratchPathOf(Guid id) => Path.Combine(Folder, $"{id:N}.envelopes.part");

    /// <summary>Whether a file name is one these files have: a job's .zip, its .zip.part or its envelopes.part.</summary>
    public static bool IsBulkFile(string fileName) => BulkFileName().IsMatch(fileName);

    /// <summary>Deletes a job's files here; false when there were none or they couldn't be deleted.</summary>
    public bool Delete(Guid id) => TryDelete(PathOf(id)) | TryDelete(ScratchPathOf(id)) | TryDelete(Path.Combine(Folder, $"{id:N}.zip"));

    /// <summary>
    /// Removes the bulk export files here that are a day old and aren't <paramref name="running"/>'s: left by a run of
    /// VITALS that stopped without cleaning up, or that a delete couldn't remove at the time. Returns how many went.
    /// </summary>
    public int Sweep(Guid? running)
    {
        var removed = 0;
        var cutoff = clock.GetUtcNow().UtcDateTime - TimeSpan.FromDays(1);
        try
        {
            if (Directory.Exists(Folder))
            {
                foreach (var file in Directory.EnumerateFiles(Folder))
                {
                    var name = Path.GetFileName(file);
                    if (IsBulkFile(name) && name[..32] != running?.ToString("N") && File.GetLastWriteTimeUtc(file) <= cutoff && TryDelete(file))
                    {
                        removed++;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The bulk exports folder {Folder} could not be read; the next sweep tries again.", Folder);
        }

        return removed;
    }

    private bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the sweep, which tries again once the file is a day old.
            logger.LogWarning(ex, "The bulk export file {Path} could not be deleted; the sweep will try again.", path);
            return false;
        }
    }

    [GeneratedRegex("^[0-9a-f]{32}\\.(zip|zip\\.part|envelopes\\.part)$")]
    private static partial Regex BulkFileName();
}
