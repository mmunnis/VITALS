using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Exports;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The line of bulk exports in the database (the multi-server spec, 3.3 and 6): one a person and twenty waiting, whoever's
/// server asks; one running at a time across servers, under a lease that is renewed, runs out and is taken over; the
/// finished file in 4 MB chunks, downloaded once; and the clean-up.
/// </summary>
public sealed class BulkExportQueueTests : IDisposable
{
    private static readonly IReadOnlyList<ChosenSystem> Two = [new(Guid.CreateVersion7(), "Harbor HR"), new(Guid.CreateVersion7(), "SQLCLUS01")];

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 7, 12, 0, 0, TimeSpan.Zero));

    public BulkExportQueueTests()
    {
        using var db = Context();
        db.Database.Migrate();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
        {
            File.Delete(_file + suffix);
        }
    }

    /// <summary>A context of its own, on a connection of its own, as each request and each server has.</summary>
    private VitalsDbContext Context()
    {
        var options = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(options, DatabaseProvider.Sqlite, $"Data Source={_file};Pooling=False");
        return new(options.Options);
    }

    private async Task<T> OnAsync<T>(Func<BulkExportQueue, Task<T>> work)
    {
        await using var db = Context();
        return await work(new BulkExportQueue(db, _clock, NullLogger<BulkExportQueue>.Instance));
    }

    private Task<BulkExportStart> StartAsync(Guid user, IReadOnlyList<ChosenSystem>? chosen = null) =>
        OnAsync(q => q.StartAsync(ExportFormat.Html, includeArchived: chosen is null, chosen, user, "Ana Okafor", (_, _) => Task.CompletedTask));

    private static byte[] Zip(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }

    /// <summary>A job taken by <paramref name="server"/>, its file stored and finished.</summary>
    private async Task<BulkExportJob> ReadyAsync(Guid user, byte[] zip, string server = "one")
    {
        var started = (await StartAsync(user, Two)).Started!;
        var taken = (await OnAsync(q => q.TakeAsync(server)))!;
        Assert.Equal(started.Id, taken.Id);
        await OnAsync(q => q.StoreFileAsync(taken.Id, taken.Attempt, new MemoryStream(zip)));
        Assert.True(await OnAsync(q => q.FinishAsync(taken.Id, taken.Attempt, new BulkExportFinished("vitals-export-2026-10-07.zip", zip.Length, 2, ["Zz Retired Kiosk"], 10, 20))));
        return (await OnAsync(q => q.FindAsync(taken.Id)))!;
    }

    private async Task<int> ChunksAsync(Guid id)
    {
        await using var db = Context();
        return await db.BulkExportChunks.CountAsync(c => c.JobId == id);
    }

    [Fact]
    public async Task Each_person_has_one_waiting_or_running_and_twenty_wait_at_most()
    {
        var ana = Guid.CreateVersion7();
        var first = (await StartAsync(ana, Two)).Started!;

        var again = await StartAsync(ana);
        var others = new List<BulkExportStart>();
        for (var i = 0; i < BulkExportQueue.MaxWaiting; i++)
        {
            others.Add(await StartAsync(Guid.CreateVersion7()));
        }

        Assert.Equal((null, first.Id, false), (again.Started, again.Active!.Id, again.LineFull));
        Assert.Equal((BulkExportState.Waiting, ExportFormat.Html, false, "SQLCLUS01"), (first.State, first.Format, first.IncludeArchived, first.Chosen![1].Name));
        Assert.Equal(BulkExportQueue.MaxWaiting - 1, others.Count(o => o.Started is not null));
        Assert.True(others[^1].LineFull);
    }

    [Fact]
    public async Task Two_servers_asking_at_the_same_moment_keep_both_rules()
    {
        var ana = Guid.CreateVersion7();

        var same = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => StartAsync(ana))));
        var many = await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => Task.Run(() => StartAsync(Guid.CreateVersion7()))));

        Assert.Single(same, s => s.Started is not null);
        Assert.Equal(3, same.Count(s => s.Active is not null));
        Assert.Equal(BulkExportQueue.MaxWaiting - 1, many.Count(s => s.Started is not null));
        Assert.Equal(5, many.Count(s => s.LineFull));
    }

    [Fact]
    public async Task A_request_that_cannot_be_recorded_does_not_happen()
    {
        var ana = Guid.CreateVersion7();

        await Assert.ThrowsAsync<InvalidOperationException>(() => OnAsync(q => q.StartAsync(ExportFormat.Pdf, false, Two, ana, "Ana Okafor", (_, _) => throw new InvalidOperationException("The audit log is down."))));

        Assert.Null(await OnAsync(q => q.LatestAsync(ana)));
        Assert.NotNull((await StartAsync(ana, Two)).Started);
    }

    [Fact]
    public async Task A_person_sees_only_their_own_and_their_newest()
    {
        var (ana, marcus) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var first = await ReadyAsync(ana, Zip(10));
        var second = (await StartAsync(ana, Two)).Started!;

        Assert.Equal(first.Id, (await OnAsync(q => q.GetAsync(first.Id, ana)))!.Id);
        Assert.Null(await OnAsync(q => q.GetAsync(first.Id, marcus)));
        Assert.Equal(second.Id, (await OnAsync(q => q.LatestAsync(ana)))!.Id);
        Assert.Null(await OnAsync(q => q.LatestAsync(marcus)));
    }

    [Fact]
    public async Task One_job_runs_at_a_time_across_servers_in_the_order_they_were_asked_for()
    {
        var first = (await StartAsync(Guid.CreateVersion7())).Started!;
        var second = (await StartAsync(Guid.CreateVersion7())).Started!;
        var third = (await StartAsync(Guid.CreateVersion7())).Started!;
        Assert.Equal((1, 2, 3), (await OnAsync(q => q.PlaceInLineAsync(first)), await OnAsync(q => q.PlaceInLineAsync(second)), await OnAsync(q => q.PlaceInLineAsync(third))));

        var taken = await Task.WhenAll(Task.Run(() => OnAsync(q => q.TakeAsync("one"))), Task.Run(() => OnAsync(q => q.TakeAsync("two"))));

        var running = Assert.Single(taken, t => t is not null)!;
        Assert.Equal((first.Id, BulkExportState.Running, 1), (running.Id, running.State, running.Attempt));
        Assert.Null(await OnAsync(q => q.PlaceInLineAsync(running)));
        Assert.Equal((2, 3), (await OnAsync(q => q.PlaceInLineAsync(second)), await OnAsync(q => q.PlaceInLineAsync(third))));
        Assert.Null(await OnAsync(q => q.TakeAsync("two")));

        Assert.True(await OnAsync(q => q.FailAsync(running.Id, running.Attempt, BulkExportFailure.System, "Harbor HR")));

        Assert.Equal(second.Id, (await OnAsync(q => q.TakeAsync("two")))!.Id);
        Assert.Equal(2, await OnAsync(q => q.PlaceInLineAsync(third)));
        Assert.NotNull((await StartAsync(running.StartedById)).Started);
    }

    [Fact]
    public async Task A_lease_that_is_renewed_holds_and_one_that_runs_out_is_taken_over_from_the_start()
    {
        var started = (await StartAsync(Guid.CreateVersion7())).Started!;
        var one = (await OnAsync(q => q.TakeAsync("one")))!;
        Assert.True(await OnAsync(q => q.ProgressAsync(one.Id, one.Attempt, 12, 7, "Harbor HR")));
        await OnAsync(q => q.StoreFileAsync(one.Id, one.Attempt, new MemoryStream(Zip(5))));

        _clock.Advance(BulkExportQueue.LeaseLength - TimeSpan.FromSeconds(10));
        Assert.True(await OnAsync(q => q.RenewAsync(one.Id, one.Attempt)));
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Null(await OnAsync(q => q.TakeAsync("two")));

        _clock.Advance(BulkExportQueue.LeaseLength);
        var two = (await OnAsync(q => q.TakeAsync("two")))!;

        Assert.Equal((started.Id, 2, BulkExportState.Running, 0, 0, (string?)null), (two.Id, two.Attempt, two.State, two.Total, two.Done, two.Current));
        Assert.Equal(0, await ChunksAsync(started.Id));
        Assert.False(await OnAsync(q => q.RenewAsync(one.Id, one.Attempt)));
        Assert.False(await OnAsync(q => q.ProgressAsync(one.Id, one.Attempt, 12, 8, "Keystone Access")));
        Assert.False(await OnAsync(q => q.FailAsync(one.Id, one.Attempt, BulkExportFailure.System, "Keystone Access")));
        Assert.Equal(BulkExportState.Running, (await OnAsync(q => q.FindAsync(started.Id)))!.State);
    }

    [Fact]
    public async Task A_job_given_back_is_taken_at_once_however_often_and_one_taken_over_too_often_fails()
    {
        var job = (await StartAsync(Guid.CreateVersion7())).Started!;
        var next = (await StartAsync(Guid.CreateVersion7())).Started!;

        // A rolling restart: each server gives the job back as it stops.
        for (var attempt = 1; attempt <= BulkExportQueue.MaxTakeovers + 1; attempt++)
        {
            var taken = (await OnAsync(q => q.TakeAsync($"server {attempt}")))!;
            Assert.Equal((job.Id, attempt), (taken.Id, taken.Attempt));
            await OnAsync(async q => { await q.ReleaseAsync(taken.Id, taken.Attempt); return 0; });
            Assert.Equal((BulkExportState.Waiting, 1), ((await OnAsync(q => q.FindAsync(job.Id)))!.State, await OnAsync(q => q.PlaceInLineAsync(job))));
        }

        // A job that stops every server running it: its leases run out.
        for (var takeover = 0; takeover <= BulkExportQueue.MaxTakeovers; takeover++)
        {
            Assert.Equal(job.Id, (await OnAsync(q => q.TakeAsync($"crashing {takeover}")))!.Id);
            _clock.Advance(BulkExportQueue.LeaseLength + TimeSpan.FromSeconds(1));
        }

        var after = (await OnAsync(q => q.TakeAsync("server 9")))!;

        Assert.Equal(next.Id, after.Id);
        var failed = (await OnAsync(q => q.FindAsync(job.Id)))!;
        Assert.Equal((BulkExportState.Failed, BulkExportFailure.System), (failed.State, failed.Failure));
        Assert.NotNull((await StartAsync(job.StartedById)).Started);
    }

    [Fact]
    public async Task Failing_or_giving_back_a_job_another_attempt_finished_keeps_its_file()
    {
        var ready = await ReadyAsync(Guid.CreateVersion7(), Zip(10));

        Assert.False(await OnAsync(q => q.FailAsync(ready.Id, ready.Attempt, BulkExportFailure.Storage, null)));
        await OnAsync(async q => { await q.ReleaseAsync(ready.Id, ready.Attempt); return 0; });

        Assert.Equal((BulkExportState.Ready, 1), ((await OnAsync(q => q.FindAsync(ready.Id)))!.State, await ChunksAsync(ready.Id)));
    }

    [Fact]
    public async Task The_finished_file_is_kept_in_4_MB_chunks_and_downloaded_once()
    {
        var ana = Guid.CreateVersion7();
        var zip = Zip((2 * BulkExportQueue.ChunkBytes) + 7);

        var ready = await ReadyAsync(ana, zip);

        Assert.Equal((BulkExportState.Ready, zip.LongLength, 3, "Zz Retired Kiosk"), (ready.State, ready.SizeBytes, await ChunksAsync(ready.Id), Assert.Single(ready.NotExported)));
        Assert.Equal((ready.FinishedAt + BulkExportQueue.KeptFor, 2, 10L, 20L), (ready.ExpiresAt, ready.SystemFiles, ready.JsonBytes, ready.ReadmeBytes));
        await using (var db = Context())
        {
            var queue = new BulkExportQueue(db, _clock, NullLogger<BulkExportQueue>.Instance);
            await using var file = (await queue.OpenFileAsync(ready))!;
            using var copy = new MemoryStream();
            await file.CopyToAsync(copy);
            Assert.Equal(zip, copy.ToArray());
        }

        await OnAsync(async q => { await q.DownloadedAsync(ready.Id, ready.Attempt); return 0; });

        var removed = (await OnAsync(q => q.FindAsync(ready.Id)))!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Downloaded), (removed.State, removed.RemovedBecause));
        _clock.Advance(BulkExportQueue.RemovedGrace);
        await OnAsync(q => q.SweepAsync());
        Assert.Equal(0, await ChunksAsync(ready.Id));
        Assert.Null(await OnAsync(q => q.OpenFileAsync(ready)));
    }

    [Fact]
    public async Task A_file_not_whole_in_the_database_is_never_made_ready()
    {
        var started = (await StartAsync(Guid.CreateVersion7())).Started!;
        var taken = (await OnAsync(q => q.TakeAsync("one")))!;
        await OnAsync(q => q.StoreFileAsync(taken.Id, taken.Attempt, new MemoryStream(Zip(BulkExportQueue.ChunkBytes + 1))));
        await using (var db = Context())
        {
            await db.BulkExportChunks.Where(c => c.ChunkIndex == 1).ExecuteDeleteAsync();
        }

        await Assert.ThrowsAsync<IOException>(() => OnAsync(q => q.FinishAsync(taken.Id, taken.Attempt, new BulkExportFinished("x.zip", BulkExportQueue.ChunkBytes + 1, 1, [], 1, 1))));

        Assert.Equal(BulkExportState.Running, (await OnAsync(q => q.FindAsync(started.Id)))!.State);
    }

    [Fact]
    public async Task A_persons_next_export_replaces_their_waiting_file_and_nobody_elses()
    {
        var (ana, marcus) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var anas = await ReadyAsync(ana, Zip(10));
        var marcuss = await ReadyAsync(marcus, Zip(10), server: "two");

        await StartAsync(ana);

        var replaced = (await OnAsync(q => q.FindAsync(anas.Id)))!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Replaced), (replaced.State, replaced.RemovedBecause));
        Assert.Equal(BulkExportState.Ready, (await OnAsync(q => q.FindAsync(marcuss.Id)))!.State);
    }

    [Fact]
    public async Task A_file_is_removed_a_day_after_it_was_finished_and_the_sweep_cleans_up_on_any_server()
    {
        var ready = await ReadyAsync(Guid.CreateVersion7(), Zip(10));
        var replaced = await ReadyAsync(Guid.CreateVersion7(), Zip(10), server: "two");
        await StartAsync(replaced.StartedById);
        await using (var db = Context())
        {
            db.BulkExportChunks.Add(new BulkExportChunkEntity { JobId = Guid.NewGuid(), Attempt = 1, ChunkIndex = 0, Data = [1] });
            await db.SaveChangesAsync();
        }

        // Only the chunks nothing owns go at once; a replaced file's an hour later, so a download under way finishes.
        Assert.Equal((0, 1), await OnAsync(q => q.SweepAsync()));
        Assert.Equal((1, 1), (await ChunksAsync(ready.Id), await ChunksAsync(replaced.Id)));
        _clock.Advance(BulkExportQueue.RemovedGrace);
        Assert.Equal((0, 1), await OnAsync(q => q.SweepAsync()));
        Assert.Equal((1, 0), (await ChunksAsync(ready.Id), await ChunksAsync(replaced.Id)));

        _clock.Advance(BulkExportQueue.KeptFor - BulkExportQueue.RemovedGrace - TimeSpan.FromSeconds(1));
        Assert.Equal(BulkExportState.Ready, (await OnAsync(q => q.FindAsync(ready.Id)))!.State);
        _clock.Advance(TimeSpan.FromSeconds(1));
        var expired = (await OnAsync(q => q.FindAsync(ready.Id)))!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Expired, ready.ExpiresAt), (expired.State, expired.RemovedBecause, expired.RemovedAt));

        var swept = await Task.WhenAll(Task.Run(() => OnAsync(q => q.SweepAsync())), Task.Run(() => OnAsync(q => q.SweepAsync())));

        Assert.Equal(1, swept.Sum(s => s.Expired));
        Assert.Equal(1, await ChunksAsync(ready.Id));
        _clock.Advance(BulkExportQueue.RemovedGrace);
        await OnAsync(q => q.SweepAsync());
        Assert.Equal(0, await ChunksAsync(ready.Id));

        _clock.Advance(BulkExportQueue.FinishedKeptFor);
        await OnAsync(q => q.SweepAsync());
        Assert.Null(await OnAsync(q => q.FindAsync(ready.Id)));
    }
}
