using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Vitals.Core.Export;
using Vitals.Data.Attachments;

namespace Vitals.Api.Exports;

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
/// <see cref="StorageOptions.MaxBulkExportBytes"/>.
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

/// <summary>A system chosen for a bulk export, with the name it had when it was chosen.</summary>
public sealed record ChosenSystem(Guid Id, string Name);

/// <summary>
/// A bulk export (sub-project 3 spec 3c, 9): whose it is, when it was asked for, of which systems (the chosen ones, or
/// every system), and how far it has got. A snapshot: each change makes a new one (<see cref="BulkExports.Update"/>), so
/// a reader never sees half a change.
/// </summary>
public sealed record BulkExportJob
{
    public required Guid Id { get; init; }

    public required ExportFormat Format { get; init; }

    /// <summary>Every system, archived ones too (only when <see cref="Chosen"/> is null).</summary>
    public required bool IncludeArchived { get; init; }

    /// <summary>The systems the person chose, by name; null for every system (Administrators only).</summary>
    public required IReadOnlyList<ChosenSystem>? Chosen { get; init; }

    /// <summary>When it was asked for.</summary>
    public required DateTime StartedAt { get; init; }

    /// <summary>Whose it is: only they see it and download its file.</summary>
    public required Guid StartedById { get; init; }

    public required string StartedBy { get; init; }

    public BulkExportState State { get; init; } = BulkExportState.Waiting;

    /// <summary>Its place in the line of bulk exports, in the order they were handed to the worker (0 until then).</summary>
    public long Ticket { get; init; }

    /// <summary>How many systems it exports (known once it runs).</summary>
    public int Total { get; init; }

    /// <summary>How many systems' files are in the .zip.</summary>
    public int Done { get; init; }

    /// <summary>The system being exported now, or the one whose file couldn't be made.</summary>
    public string? Current { get; init; }

    /// <summary>Why it stopped, when it failed.</summary>
    public BulkExportFailure? Failure { get; init; }

    public DateTime? FinishedAt { get; init; }

    /// <summary>When a ready file is removed if nobody has downloaded it: a day after it was finished.</summary>
    public DateTime? ExpiresAt { get; init; }

    /// <summary>"vitals-export-2026-10-03.zip".</summary>
    public string? FileName { get; init; }

    public long? SizeBytes { get; init; }

    /// <summary>How many system files the .zip holds, and the sizes of vitals-export.json and README.txt.</summary>
    public int SystemFiles { get; init; }

    public long JsonBytes { get; init; }

    public long ReadmeBytes { get; init; }

    /// <summary>Chosen systems deleted before they could be exported, by the names they had when chosen.</summary>
    public IReadOnlyList<string> NotExported { get; init; } = [];

    public DateTime? RemovedAt { get; init; }

    public BulkExportRemoval? RemovedBecause { get; init; }

    /// <summary>Waiting or running: the one bulk export a person may have at a time.</summary>
    public bool IsActive => State is BulkExportState.Waiting or BulkExportState.Running;
}

/// <summary>How a request for a bulk export went: the new job, the person's own job already under way, or a full line.</summary>
public sealed record BulkExportStart(BulkExportJob? Started, BulkExportJob? Active, bool LineFull);

/// <summary>
/// The bulk exports of this instance (sub-project 3 spec 3c, 8, 9): kept in memory, which fits VITALS' single instance
/// (spec 1 section 9); a restart forgets them, and the sweeper removes their files once they are a day old. Each person
/// has one waiting or running at a time (<see cref="Start"/> refuses a second), and at most <see cref="MaxWaiting"/> wait
/// in all. The worker runs them one at a time, in the order they were handed to it (<see cref="Run"/>, once a request is
/// in the audit log); a waiting one knows its place in line (<see cref="PlaceInLine"/>). A person sees only their own
/// (<see cref="Get"/>, <see cref="Latest"/>). A finished file waits in <see cref="StorageOptions.BulkExportsPath"/> until
/// it is downloaded or a day has passed, whichever comes first; the person's next bulk export, once handed to the
/// worker, replaces it. Only files
/// with the names this class gives (<see cref="IsBulkFile"/>) are ever deleted, whatever else the folder holds.
/// </summary>
public sealed partial class BulkExports(IOptions<StorageOptions> storage, TimeProvider clock, ILogger<BulkExports> logger)
{
    /// <summary>How long a finished file waits to be downloaded.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(1);

    /// <summary>How many finished bulk exports (stopped, or their files removed) the instance remembers.</summary>
    public const int Remembered = 50;

    /// <summary>How many bulk exports may wait in line at once; more are refused until the line moves.</summary>
    public const int MaxWaiting = 20;

    private readonly Lock _gate = new();
    private readonly List<BulkExportJob> _jobs = [];
    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });
    private long _tickets;

    public string Folder => storage.Value.BulkExportsPath;

    /// <summary>The largest a bulk export's .zip may grow (Storage:MaxBulkExportBytes).</summary>
    public long MaxBytes => storage.Value.MaxBulkExportBytes;

    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>The ids of jobs handed to the worker, in order.</summary>
    public ChannelReader<Guid> Queue => _queue.Reader;

    /// <summary>The .zip of a job, finished or being written (<c>.part</c>).</summary>
    public string PathOf(Guid id) => Path.Combine(Folder, $"{id:N}.zip");

    /// <summary>Where a running job keeps its systems' envelopes until vitals-export.json is written.</summary>
    public string ScratchPathOf(Guid id) => Path.Combine(Folder, $"{id:N}.envelopes.part");

    /// <summary>Whether a file name is one this class gives: a job's .zip, its .zip.part or its envelopes.part.</summary>
    public static bool IsBulkFile(string fileName) => BulkFileName().IsMatch(fileName);

    /// <summary>
    /// Makes a person's bulk export, waiting, unless they already have one waiting or running (it comes back as
    /// <c>Active</c>) or the line is full. The job waits for <see cref="Run"/> (or <see cref="Abandon"/>).
    /// </summary>
    public BulkExportStart Start(ExportFormat format, bool includeArchived, IReadOnlyList<ChosenSystem>? chosen, Guid userId, string userName)
    {
        lock (_gate)
        {
            if (_jobs.FirstOrDefault(j => j.StartedById == userId && j.IsActive) is { } active)
            {
                return new BulkExportStart(null, active, false);
            }

            if (_jobs.Count(j => j.State == BulkExportState.Waiting) >= MaxWaiting)
            {
                return new BulkExportStart(null, null, true);
            }

            // Its id is wholly random: a job is its owner's, and nobody can guess another's.
            var job = new BulkExportJob
            {
                Id = Guid.NewGuid(),
                Format = format,
                IncludeArchived = chosen is null && includeArchived,
                Chosen = chosen,
                StartedAt = clock.GetUtcNow().UtcDateTime,
                StartedById = userId,
                StartedBy = userName,
            };
            _jobs.Add(job);
            Forget();
            return new BulkExportStart(job, null, false);
        }
    }

    /// <summary>
    /// Hands a waiting job to the worker: it takes its place at the end of the line, and the person's file still waiting
    /// to be downloaded is replaced (only now that the request is recorded, so one that couldn't be keeps the old file).
    /// </summary>
    public void Run(Guid id)
    {
        List<BulkExportJob> replaced;
        lock (_gate)
        {
            var index = _jobs.FindIndex(j => j.Id == id && j.State == BulkExportState.Waiting && j.Ticket == 0);
            if (index < 0)
            {
                return;
            }

            var job = _jobs[index] = _jobs[index] with { Ticket = ++_tickets };
            var now = clock.GetUtcNow().UtcDateTime;
            replaced = [.. _jobs.Where(j => j.StartedById == job.StartedById && j.State == BulkExportState.Ready)];
            foreach (var old in replaced)
            {
                Replace(old with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Replaced });
            }

            _queue.Writer.TryWrite(id);
        }

        foreach (var old in replaced)
        {
            Delete(old.Id);
        }
    }

    /// <summary>Forgets a job that was never handed to the worker (its request couldn't be recorded).</summary>
    public void Abandon(Guid id)
    {
        lock (_gate)
        {
            _jobs.RemoveAll(j => j.Id == id && j.State == BulkExportState.Waiting && j.Ticket == 0);
        }
    }

    /// <summary>The worker takes a job from the line: it runs now, unless it is no longer waiting.</summary>
    public BulkExportJob? Begin(Guid id)
    {
        lock (_gate)
        {
            var index = _jobs.FindIndex(j => j.Id == id && j.State == BulkExportState.Waiting);
            if (index < 0)
            {
                return null;
            }

            _jobs[index] = _jobs[index] with { State = BulkExportState.Running };
            return _jobs[index];
        }
    }

    /// <summary>A person's job by its id (null when it isn't theirs), after removing any file whose day has passed.</summary>
    public BulkExportJob? Get(Guid id, Guid userId)
    {
        Expire();
        lock (_gate)
        {
            return _jobs.FirstOrDefault(j => j.Id == id && j.StartedById == userId);
        }
    }

    /// <summary>A job by its id, whoever's it is: for the worker and the tests.</summary>
    public BulkExportJob? Find(Guid id)
    {
        lock (_gate)
        {
            return _jobs.FirstOrDefault(j => j.Id == id);
        }
    }

    /// <summary>A person's newest job, after removing any file whose day has passed: what their Systems list shows.</summary>
    public BulkExportJob? Latest(Guid userId)
    {
        Expire();
        lock (_gate)
        {
            return _jobs.LastOrDefault(j => j.StartedById == userId);
        }
    }

    /// <summary>
    /// A waiting job's place in line: 1 when it is next, plus one for each job ahead of it (the running one, and those
    /// handed to the worker before it). Null when it isn't waiting.
    /// </summary>
    public int? PlaceInLine(BulkExportJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.State != BulkExportState.Waiting)
        {
            return null;
        }

        lock (_gate)
        {
            var ahead = _jobs.Count(j => j.Id != job.Id && (j.State == BulkExportState.Running || (j.State == BulkExportState.Waiting && j.Ticket > 0 && (job.Ticket == 0 || j.Ticket < job.Ticket))));
            return ahead + 1;
        }
    }

    /// <summary>Changes a job (the worker's progress); a job that is no longer known is left alone.</summary>
    public BulkExportJob? Update(Guid id, Func<BulkExportJob, BulkExportJob> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_gate)
        {
            var index = _jobs.FindIndex(j => j.Id == id);
            if (index < 0)
            {
                return null;
            }

            _jobs[index] = change(_jobs[index]);
            Forget();
            return _jobs.FirstOrDefault(j => j.Id == id);
        }
    }

    /// <summary>The file has been downloaded: it is removed.</summary>
    public void Downloaded(Guid id)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (Update(id, j => j.State == BulkExportState.Ready ? j with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Downloaded } : j) is { RemovedBecause: BulkExportRemoval.Downloaded })
        {
            Delete(id);
        }
    }

    /// <summary>Removes the files whose day has passed (the jobs this instance knows). Returns how many files went.</summary>
    public int Expire()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        List<BulkExportJob> expired;
        lock (_gate)
        {
            expired = [.. _jobs.Where(j => j.State == BulkExportState.Ready && j.ExpiresAt <= now)];
            foreach (var job in expired)
            {
                Replace(job with { State = BulkExportState.Removed, RemovedAt = now, RemovedBecause = BulkExportRemoval.Expired });
            }
        }

        return expired.Count(job => Delete(job.Id));
    }

    /// <summary>
    /// <see cref="Expire"/>, then any bulk export file in the folder that no running or ready job owns and that is older
    /// than a day: left by an earlier run of VITALS, or one a delete couldn't remove at the time. Files with other names
    /// are never touched. Returns how many files went.
    /// </summary>
    public int Sweep()
    {
        var removed = Expire();
        var now = clock.GetUtcNow().UtcDateTime;
        HashSet<string> kept;
        lock (_gate)
        {
            kept = [.. _jobs.Where(j => j.State is BulkExportState.Ready or BulkExportState.Running).Select(j => $"{j.Id:N}")];
        }

        try
        {
            if (Directory.Exists(Folder))
            {
                foreach (var file in Directory.EnumerateFiles(Folder))
                {
                    var name = Path.GetFileName(file);
                    if (IsBulkFile(name) && !kept.Contains(name[..32]) && File.GetLastWriteTimeUtc(file) <= now - KeptFor && TryDelete(file))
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

    /// <summary>Deletes a job's files (finished or partly written); false when there was none or it couldn't be deleted.</summary>
    public bool Delete(Guid id) => TryDelete(PathOf(id)) | TryDelete(PathOf(id) + ".part") | TryDelete(ScratchPathOf(id));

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
            // Left for the sweeper, which tries again once the file is a day old.
            logger.LogWarning(ex, "The bulk export file {Path} could not be deleted; the sweeper will try again.", path);
            return false;
        }
    }

    private void Replace(BulkExportJob job) => _jobs[_jobs.FindIndex(j => j.Id == job.Id)] = job;

    /// <summary>Forgets the oldest finished jobs (stopped, or their files gone) beyond <see cref="Remembered"/>.</summary>
    private void Forget()
    {
        var finished = _jobs.Where(j => j.State is BulkExportState.Failed or BulkExportState.Removed).ToList();
        foreach (var old in finished.Take(Math.Max(0, finished.Count - Remembered)))
        {
            _jobs.Remove(old);
        }
    }

    [GeneratedRegex("^[0-9a-f]{32}\\.(zip|zip\\.part|envelopes\\.part)$")]
    private static partial Regex BulkFileName();
}
