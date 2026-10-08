using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Api.Exports;

/// <summary>A system chosen for a bulk export, with the name it had when it was chosen.</summary>
public sealed record ChosenSystem(Guid Id, string Name);

/// <summary>
/// A bulk export (sub-project 3 spec 3c, 9): whose it is, when it was asked for, of which systems (the chosen ones, or
/// every system), and how far it has got, as read from the line (<see cref="BulkExportQueue"/>).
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

    /// <summary>Its place in the line of bulk exports: the order they were asked for.</summary>
    public long Ticket { get; init; }

    /// <summary>How many times a worker has taken it; only that attempt may change it or store its file.</summary>
    public int Attempt { get; init; }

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

/// <summary>What a finished bulk export holds, for <see cref="BulkExportQueue.FinishAsync"/>.</summary>
public sealed record BulkExportFinished(string FileName, long SizeBytes, int SystemFiles, IReadOnlyList<string> NotExported, long JsonBytes, long ReadmeBytes);

/// <summary>
/// The line of bulk exports, kept in the database so every server shares it (sub-project 3 spec 3c, 8, 9; the
/// multi-server spec, 3.3):
/// <list type="bullet">
/// <item><b>Asking</b> (<see cref="StartAsync"/>): a person has one waiting or running at a time, at most
/// <see cref="MaxWaiting"/> wait in all, and each takes its place in line from the order they were asked for. The job,
/// its audit event and the replacing of the person's file still waiting to be downloaded are one transaction.</item>
/// <item><b>Taking</b> (<see cref="TakeAsync"/>): a worker on any server takes the oldest job waiting (or running on a
/// server whose lease ran out), only while no other job holds an unexpired lease, so one runs at a time across every
/// server. It holds the job's lease, renewing it (<see cref="RenewAsync"/>, <see cref="ProgressAsync"/>) until it
/// finishes or fails; each take raises the job's <c>Attempt</c>, and only that attempt can change the job or store its
/// file. A server that stops cleanly puts its job back in line (<see cref="ReleaseAsync"/>); a job taken over
/// <see cref="MaxTakeovers"/> times after its server stopped without doing so (a job that stops the server running it)
/// fails.</item>
/// <item><b>The file</b>: <see cref="StoreFileAsync"/> keeps the finished .zip in <c>BulkExportChunks</c>, 4 MB a chunk,
/// and <see cref="FinishAsync"/> makes it ready only when every chunk is there. Any server streams it
/// (<see cref="OpenFileAsync"/>), once (<see cref="DownloadedAsync"/>).</item>
/// <item><b>Clean-up</b> (<see cref="SweepAsync"/>, on any server, safe when two run together): a file not downloaded
/// is removed a day after it was finished (and shown as removed from that moment on), the chunks nothing owns are
/// deleted (those of a removed file an hour after it was removed, so a download under way can finish), and finished
/// jobs are forgotten after a week.</item>
/// </list>
/// Starting and taking are serialised across servers by the line's counter row (<see cref="LineCounter"/>), which each
/// of them raises first in its transaction: the second waits for the first to commit, then sees what it did.
/// </summary>
public sealed class BulkExportQueue(VitalsDbContext db, TimeProvider clock, ILogger<BulkExportQueue> logger)
{
    /// <summary>The counter row every start and take raises first: their lock, and the start's place in line.</summary>
    public const string LineCounter = "BulkExport:Line";

    /// <summary>How many bulk exports may wait in line at once; more are refused until the line moves.</summary>
    public const int MaxWaiting = 20;

    /// <summary>How many times a job may be taken over after its server stopped without giving it back, before it fails.</summary>
    public const int MaxTakeovers = 3;

    /// <summary>The size of every chunk of a stored file but its last.</summary>
    public const int ChunkBytes = 4 * 1024 * 1024;

    /// <summary>How long a finished file waits to be downloaded.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(1);

    /// <summary>How long a lease lasts unless it is renewed.</summary>
    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(2);

    /// <summary>How often a worker renews its lease while it runs a job.</summary>
    public static readonly TimeSpan RenewEvery = TimeSpan.FromSeconds(30);

    /// <summary>How long the chunks of a removed file (downloaded, replaced or expired) outlive it, so a download under way can finish.</summary>
    public static readonly TimeSpan RemovedGrace = TimeSpan.FromHours(1);

    /// <summary>How long a stopped job, or one whose file is gone, is remembered.</summary>
    public static readonly TimeSpan FinishedKeptFor = TimeSpan.FromDays(7);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Makes a person's bulk export, waiting at the end of the line, unless they already have one waiting or running
    /// (it comes back as <c>Active</c>) or the line is full. <paramref name="record"/> writes its audit event in the same
    /// transaction, so a request that can't be recorded doesn't happen; the person's file still waiting to be
    /// downloaded is replaced in it too.
    /// </summary>
    public async Task<BulkExportStart> StartAsync(
        ExportFormat format,
        bool includeArchived,
        IReadOnlyList<ChosenSystem>? chosen,
        Guid userId,
        string userName,
        Func<BulkExportJob, CancellationToken, Task> record,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await EnsureLineAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var sequence = await LockLineAsync(cancellationToken);
        if (await db.BulkExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.OwnerId == userId && (j.State == BulkExportState.Waiting || j.State == BulkExportState.Running), cancellationToken) is { } active)
        {
            return new BulkExportStart(null, Snapshot(active), false);
        }

        if (await db.BulkExportJobs.CountAsync(j => j.State == BulkExportState.Waiting, cancellationToken) >= MaxWaiting)
        {
            return new BulkExportStart(null, null, true);
        }

        var now = Now;
        foreach (var old in await db.BulkExportJobs.Where(j => j.OwnerId == userId && j.State == BulkExportState.Ready && j.ExpiresAt > now).ToListAsync(cancellationToken))
        {
            (old.State, old.RemovedAt, old.RemovedBecause) = (BulkExportState.Removed, now, BulkExportRemoval.Replaced);
        }

        // Its id is wholly random: a job is its owner's, and nobody can guess another's.
        var job = new BulkExportJobEntity
        {
            Id = Guid.NewGuid(),
            Sequence = sequence,
            OwnerId = userId,
            OwnerName = userName,
            ActiveOwnerId = userId,
            Format = format,
            IncludeArchived = chosen is null && includeArchived,
            Chosen = chosen is null ? null : JsonSerializer.Serialize(chosen, Json),
            State = BulkExportState.Waiting,
            StartedAt = now,
        };
        db.BulkExportJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        var started = Snapshot(job);
        await record(started, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return new BulkExportStart(started, null, false);
    }

    /// <summary>A person's job by its id; null when there is none or it isn't theirs.</summary>
    public async Task<BulkExportJob?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken = default) =>
        await db.BulkExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id && j.OwnerId == userId, cancellationToken) is { } job ? Snapshot(job) : null;

    /// <summary>A job by its id, whoever's it is: for the worker and the tests.</summary>
    public async Task<BulkExportJob?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.BulkExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, cancellationToken) is { } job ? Snapshot(job) : null;

    /// <summary>A person's newest job: what their Systems list shows.</summary>
    public async Task<BulkExportJob?> LatestAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.BulkExportJobs.AsNoTracking().Where(j => j.OwnerId == userId).OrderByDescending(j => j.Sequence).FirstOrDefaultAsync(cancellationToken) is { } job ? Snapshot(job) : null;

    /// <summary>A waiting job's place in line: 1 when it is next, plus one for the running job and each asked for before it. Null when it isn't waiting.</summary>
    public async Task<int?> PlaceInLineAsync(BulkExportJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.State != BulkExportState.Waiting)
        {
            return null;
        }

        return 1 + await db.BulkExportJobs.CountAsync(j => j.Id != job.Id && (j.State == BulkExportState.Running || (j.State == BulkExportState.Waiting && j.Sequence < job.Ticket)), cancellationToken);
    }

    /// <summary>
    /// Takes the next job for <paramref name="owner"/>'s worker, with a lease: the oldest waiting, or running on a server
    /// whose lease ran out (it starts again from the beginning), unless a job holds an unexpired lease. Null when there
    /// is nothing to take. A job already taken over <see cref="MaxTakeovers"/> times fails instead, and the next is taken.
    /// </summary>
    public async Task<BulkExportJob?> TakeAsync(string owner, CancellationToken cancellationToken = default)
    {
        // Most polls find nothing to do: they don't take the line's lock (a write) to find that out.
        var now = Now;
        if (!await db.BulkExportJobs.AnyAsync(j => j.State == BulkExportState.Waiting || (j.State == BulkExportState.Running && j.LeaseUntil <= now), cancellationToken))
        {
            return null;
        }

        await EnsureLineAsync(cancellationToken);
        BulkExportJobEntity taken;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await LockLineAsync(cancellationToken);
            now = Now;
            if (await db.BulkExportJobs.AnyAsync(j => j.State == BulkExportState.Running && j.LeaseUntil > now, cancellationToken))
            {
                return null;
            }

            while (true)
            {
                var next = await db.BulkExportJobs.AsNoTracking()
                    .Where(j => j.State == BulkExportState.Waiting || (j.State == BulkExportState.Running && j.LeaseUntil <= now))
                    .OrderBy(j => j.Sequence)
                    .FirstOrDefaultAsync(cancellationToken);
                if (next is null)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return null;
                }

                var takeover = next.State == BulkExportState.Running;
                if (takeover && next.LeaseUntil > now + LeaseLength)
                {
                    // Written by a server whose clock is ahead: keep the servers' clocks in sync.
                    logger.LogWarning("The lease on bulk export {JobId} ends at {LeaseUntil}, further ahead than a lease lasts: check that the servers' clocks agree.", next.Id, next.LeaseUntil);
                }

                if (takeover && next.Takeovers >= MaxTakeovers)
                {
                    await Matching(next).ExecuteUpdateAsync(
                        s => s.SetProperty(j => j.State, BulkExportState.Failed)
                            .SetProperty(j => j.Failure, BulkExportFailure.System)
                            .SetProperty(j => j.FinishedAt, now)
                            .SetProperty(j => j.ActiveOwnerId, (Guid?)null)
                            .SetProperty(j => j.LeaseOwner, (string?)null)
                            .SetProperty(j => j.LeaseUntil, (DateTime?)null),
                        cancellationToken);
                    logger.LogError("The bulk export {JobId} stopped: its server stopped {Takeovers} times while it ran, last at {System}.", next.Id, next.Takeovers + 1, next.Current ?? "its start");
                    continue;
                }

                var leaseUntil = now + LeaseLength;
                if (await Matching(next).ExecuteUpdateAsync(
                    s => s.SetProperty(j => j.State, BulkExportState.Running)
                        .SetProperty(j => j.Attempt, next.Attempt + 1)
                        .SetProperty(j => j.Takeovers, next.Takeovers + (takeover ? 1 : 0))
                        .SetProperty(j => j.LeaseOwner, owner)
                        .SetProperty(j => j.LeaseUntil, leaseUntil)
                        .SetProperty(j => j.Total, 0)
                        .SetProperty(j => j.Done, 0)
                        .SetProperty(j => j.Current, (string?)null),
                    cancellationToken) != 1)
                {
                    return null;
                }

                await transaction.CommitAsync(cancellationToken);
                (next.State, next.Attempt, next.Takeovers, next.LeaseOwner, next.LeaseUntil, next.Total, next.Done, next.Current) = (BulkExportState.Running, next.Attempt + 1, next.Takeovers + (takeover ? 1 : 0), owner, leaseUntil, 0, 0, null);
                taken = next;
                break;
            }
        }

        if (taken.Attempt > 1)
        {
            logger.LogWarning("The bulk export {JobId} is started again (attempt {Attempt}): the server running it stopped.", taken.Id, taken.Attempt);
            await DeleteChunksAsync(taken.Id, before: taken.Attempt);
        }

        return Snapshot(taken);
    }

    /// <summary>Extends the lease of a job this attempt still holds. False when it doesn't (another server took it over).</summary>
    public async Task<bool> RenewAsync(Guid id, int attempt, CancellationToken cancellationToken = default)
    {
        var leaseUntil = Now + LeaseLength;
        return await Held(id, attempt).ExecuteUpdateAsync(s => s.SetProperty(j => j.LeaseUntil, leaseUntil), cancellationToken) == 1;
    }

    /// <summary>Records how far the job has got (and renews its lease). False when this attempt no longer holds it.</summary>
    public async Task<bool> ProgressAsync(Guid id, int attempt, int total, int done, string? current, CancellationToken cancellationToken = default)
    {
        var leaseUntil = Now + LeaseLength;
        return await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.Total, total).SetProperty(j => j.Done, done).SetProperty(j => j.Current, current).SetProperty(j => j.LeaseUntil, leaseUntil),
            cancellationToken) == 1;
    }

    /// <summary>Stops the job, saying why (and at which system). False when this attempt no longer holds it.</summary>
    public async Task<bool> FailAsync(Guid id, int attempt, BulkExportFailure failure, string? current, CancellationToken cancellationToken = default)
    {
        var now = Now;
        var stopped = await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Failed)
                .SetProperty(j => j.Failure, failure)
                .SetProperty(j => j.Current, current)
                .SetProperty(j => j.FinishedAt, now)
                .SetProperty(j => j.ActiveOwnerId, (Guid?)null)
                .SetProperty(j => j.LeaseOwner, (string?)null)
                .SetProperty(j => j.LeaseUntil, (DateTime?)null),
            cancellationToken) == 1;

        // Only this attempt's own: a job another attempt finished keeps its file.
        if (stopped)
        {
            await DeleteChunksAsync(id, before: attempt + 1);
        }

        return stopped;
    }

    /// <summary>
    /// Puts the job back in line, first, so another server takes it at once (VITALS is stopping): it isn't a takeover,
    /// and its chunks so far are deleted.
    /// </summary>
    public async Task ReleaseAsync(Guid id, int attempt)
    {
        if (await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Waiting).SetProperty(j => j.LeaseOwner, (string?)null).SetProperty(j => j.LeaseUntil, (DateTime?)null),
            CancellationToken.None) == 1)
        {
            await DeleteChunksAsync(id, before: attempt + 1);
        }
    }

    /// <summary>Keeps the finished .zip in the database, 4 MB a chunk, for this attempt. Returns its size.</summary>
    public async Task<long> StoreFileAsync(Guid id, int attempt, Stream zip, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(zip);
        var buffer = new byte[ChunkBytes];
        long total = 0;
        int read;
        for (var index = 0; (read = await zip.ReadAtLeastAsync(buffer, ChunkBytes, throwOnEndOfStream: false, cancellationToken)) > 0; index++)
        {
            var data = read == ChunkBytes ? buffer : buffer[..read];
            await db.Database.ExecuteSqlAsync($"INSERT INTO BulkExportChunks (JobId, Attempt, ChunkIndex, Data) VALUES ({id}, {attempt}, {index}, {data})", cancellationToken);
            total += read;
        }

        return total;
    }

    /// <summary>
    /// Makes the job ready to download, once every chunk of its file is there for this attempt. False when this attempt
    /// no longer holds the job; an <see cref="IOException"/> when its file isn't whole.
    /// </summary>
    public async Task<bool> FinishAsync(Guid id, int attempt, BulkExportFinished finished, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(finished);
        var chunks = await db.BulkExportChunks.AsNoTracking().Where(c => c.JobId == id && c.Attempt == attempt).OrderBy(c => c.ChunkIndex).Select(c => new { c.ChunkIndex, Length = (long)c.Data.Length }).ToListAsync(cancellationToken);
        var expected = (int)((finished.SizeBytes + ChunkBytes - 1) / ChunkBytes);
        if (chunks.Count != expected || chunks.Sum(c => c.Length) != finished.SizeBytes || chunks.Where((c, i) => c.ChunkIndex != i).Any())
        {
            throw new IOException($"The bulk export {id}'s file isn't whole in the database: {chunks.Count} of {expected} chunks.");
        }

        var now = Now;
        var expires = now + KeptFor;
        var notExported = finished.NotExported.ToList();
        return await Held(id, attempt).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Ready)
                .SetProperty(j => j.Done, j => j.Total)
                .SetProperty(j => j.Current, (string?)null)
                .SetProperty(j => j.FinishedAt, now)
                .SetProperty(j => j.ExpiresAt, expires)
                .SetProperty(j => j.FileName, finished.FileName)
                .SetProperty(j => j.SizeBytes, finished.SizeBytes)
                .SetProperty(j => j.SystemFiles, finished.SystemFiles)
                .SetProperty(j => j.NotExported, notExported)
                .SetProperty(j => j.JsonBytes, finished.JsonBytes)
                .SetProperty(j => j.ReadmeBytes, finished.ReadmeBytes)
                .SetProperty(j => j.ActiveOwnerId, (Guid?)null)
                .SetProperty(j => j.LeaseOwner, (string?)null)
                .SetProperty(j => j.LeaseUntil, (DateTime?)null),
            cancellationToken) == 1;
    }

    /// <summary>A ready job's file, a chunk at a time, through this queue's context; null when it is gone.</summary>
    public async Task<Stream?> OpenFileAsync(BulkExportJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        var (id, attempt) = (job.Id, job.Attempt);
        var chunks = await db.BulkExportChunks.AsNoTracking().Where(c => c.JobId == id && c.Attempt == attempt).Select(c => (long)c.Data.Length).ToListAsync(cancellationToken);
        if (chunks.Count == 0 || chunks.Sum() != job.SizeBytes)
        {
            return null;
        }

        IQueryable<byte[]> Chunk(int index) => db.BulkExportChunks.AsNoTracking().Where(c => c.JobId == id && c.Attempt == attempt && c.ChunkIndex == index).Select(c => c.Data);
        return new ChunkedReadStream(chunks.Sum(), ChunkBytes, index => Chunk(index).SingleOrDefault(), (index, cancel) => Chunk(index).SingleOrDefaultAsync(cancel));
    }

    /// <summary>The file has been downloaded in full: the job says so, and the sweep deletes its chunks an hour later.</summary>
    public Task DownloadedAsync(Guid id, int attempt, CancellationToken cancellationToken = default)
    {
        var now = Now;
        return db.BulkExportJobs.Where(j => j.Id == id && j.Attempt == attempt && j.State == BulkExportState.Ready).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Removed).SetProperty(j => j.RemovedAt, now).SetProperty(j => j.RemovedBecause, BulkExportRemoval.Downloaded),
            cancellationToken);
    }

    /// <summary>
    /// The clean-up: files a day old are removed, chunks nothing owns are deleted, and finished jobs a week old are
    /// forgotten. Every step is one statement, so two servers sweeping together do no harm. Returns how many jobs'
    /// files were removed and how many chunks deleted.
    /// </summary>
    public async Task<(int Expired, int Chunks)> SweepAsync(CancellationToken cancellationToken = default)
    {
        var now = Now;
        var expired = await db.BulkExportJobs.Where(j => j.State == BulkExportState.Ready && j.ExpiresAt <= now).ExecuteUpdateAsync(
            s => s.SetProperty(j => j.State, BulkExportState.Removed).SetProperty(j => j.RemovedAt, j => j.ExpiresAt).SetProperty(j => j.RemovedBecause, BulkExportRemoval.Expired),
            cancellationToken);
        var grace = now - RemovedGrace;
        var chunks = await db.BulkExportChunks
            .Where(c => !db.BulkExportJobs.Any(j => j.Id == c.JobId && j.Attempt == c.Attempt
                && (j.State == BulkExportState.Running || j.State == BulkExportState.Ready || (j.State == BulkExportState.Removed && j.RemovedAt > grace))))
            .ExecuteDeleteAsync(cancellationToken);
        var forgotten = now - FinishedKeptFor;
        await db.BulkExportJobs
            .Where(j => (j.State == BulkExportState.Failed && j.FinishedAt < forgotten) || (j.State == BulkExportState.Removed && j.RemovedAt < forgotten))
            .ExecuteDeleteAsync(cancellationToken);
        return (expired, chunks);
    }

    /// <summary>The job as the API shows it: a ready file whose day has passed is removed from that moment on.</summary>
    private BulkExportJob Snapshot(BulkExportJobEntity job)
    {
        var expired = job.State == BulkExportState.Ready && job.ExpiresAt <= Now;
        return new BulkExportJob
        {
            Id = job.Id,
            Format = job.Format,
            IncludeArchived = job.IncludeArchived,
            Chosen = job.Chosen is null ? null : JsonSerializer.Deserialize<List<ChosenSystem>>(job.Chosen, Json),
            StartedAt = job.StartedAt,
            StartedById = job.OwnerId,
            StartedBy = job.OwnerName,
            State = expired ? BulkExportState.Removed : job.State,
            Ticket = job.Sequence,
            Attempt = job.Attempt,
            Total = job.Total,
            Done = job.Done,
            Current = job.Current,
            Failure = job.Failure,
            FinishedAt = job.FinishedAt,
            ExpiresAt = job.ExpiresAt,
            FileName = job.FileName,
            SizeBytes = job.SizeBytes,
            SystemFiles = job.SystemFiles,
            JsonBytes = job.JsonBytes,
            ReadmeBytes = job.ReadmeBytes,
            NotExported = job.NotExported,
            RemovedAt = expired ? job.ExpiresAt : job.RemovedAt,
            RemovedBecause = expired ? BulkExportRemoval.Expired : job.RemovedBecause,
        };
    }

    /// <summary>The job exactly as it was read: the conditional update that takes it, or fails it.</summary>
    private IQueryable<BulkExportJobEntity> Matching(BulkExportJobEntity seen) =>
        db.BulkExportJobs.Where(j => j.Id == seen.Id && j.Attempt == seen.Attempt && j.State == seen.State && j.LeaseUntil == seen.LeaseUntil);

    /// <summary>The job while this attempt holds it.</summary>
    private IQueryable<BulkExportJobEntity> Held(Guid id, int attempt) =>
        db.BulkExportJobs.Where(j => j.Id == id && j.Attempt == attempt && j.State == BulkExportState.Running);

    /// <summary>The line's counter row exists before anything locks it (a rival adding it at the same moment is fine).</summary>
    private async Task EnsureLineAsync(CancellationToken cancellationToken)
    {
        if (await db.Counters.AnyAsync(c => c.Name == LineCounter, cancellationToken))
        {
            return;
        }

        db.Counters.Add(new CounterEntity { Name = LineCounter, Value = 0 });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another server added it first.
        }

        db.ChangeTracker.Clear();
    }

    /// <summary>Raises the line's counter, first in a transaction: the lock every start and take waits on. Returns its new value.</summary>
    private async Task<long> LockLineAsync(CancellationToken cancellationToken)
    {
        if (await db.Counters.Where(c => c.Name == LineCounter).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, c => c.Value + 1), cancellationToken) != 1)
        {
            throw new InvalidOperationException($"The counter {LineCounter} is missing.");
        }

        return await db.Counters.AsNoTracking().Where(c => c.Name == LineCounter).Select(c => c.Value).SingleAsync(cancellationToken);
    }

    /// <summary>Deletes a job's chunks from attempts before <paramref name="before"/>. A failure is logged: the sweep deletes them later.</summary>
    private async Task DeleteChunksAsync(Guid id, int before)
    {
        try
        {
            await db.BulkExportChunks.Where(c => c.JobId == id && c.Attempt < before).ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The stored file of bulk export {JobId} could not be deleted yet; the sweep deletes it.", id);
        }
    }
}
