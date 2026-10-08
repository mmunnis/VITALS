using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Exports;
using Vitals.Core.Export;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The bulk exports of an instance (sub-project 3 spec 3c, 9): one waiting or running for each person, run one at a
/// time in turn, each person's own seen only by them, a finished file kept until it is downloaded or a day has passed,
/// files nobody knows removed once they are a day old, and the sweep that does it unasked.
/// </summary>
public sealed class BulkExportsTests : IDisposable
{
    private static readonly Guid Marcus = Guid.CreateVersion7();
    private static readonly Guid Ana = Guid.CreateVersion7();
    private static readonly IReadOnlyList<ChosenSystem> Two = [new(Guid.CreateVersion7(), "Harbor HR"), new(Guid.CreateVersion7(), "SQLCLUS01")];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly BulkExports _jobs;

    public BulkExportsTests()
    {
        Directory.CreateDirectory(_folder);
        _jobs = new BulkExports(Options.Create(new StorageOptions { BulkExportsPath = _folder }), _clock, NullLogger<BulkExports>.Instance);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A person's job made ready, with a file, as the worker leaves it.</summary>
    private BulkExportJob Ready(Guid? user = null)
    {
        var job = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, user ?? Guid.CreateVersion7(), "Marcus Lee").Started!;
        File.WriteAllBytes(_jobs.PathOf(job.Id), [1, 2, 3]);
        return _jobs.Update(job.Id, j => j with { State = BulkExportState.Ready, FinishedAt = _jobs.Now, ExpiresAt = _jobs.Now + BulkExports.KeptFor })!;
    }

    [Fact]
    public void Each_person_has_one_at_a_time_and_the_worker_takes_them_in_turn()
    {
        var marcus = _jobs.Start(ExportFormat.Pdf, includeArchived: true, null, Marcus, "Marcus Lee").Started!;
        var ana = _jobs.Start(ExportFormat.Html, includeArchived: true, Two, Ana, "Ana Okafor").Started!;
        var again = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, Marcus, "Marcus Lee");

        Assert.Equal((null, marcus, false), (again.Started, again.Active, again.LineFull));
        Assert.Equal((BulkExportState.Waiting, ExportFormat.Pdf, true, (IReadOnlyList<ChosenSystem>?)null, Marcus), (marcus.State, marcus.Format, marcus.IncludeArchived, marcus.Chosen, marcus.StartedById));
        Assert.Equal((false, Two), (ana.IncludeArchived, ana.Chosen));
        Assert.False(_jobs.Queue.TryRead(out _));

        _jobs.Run(marcus.Id);
        _jobs.Run(ana.Id);
        _jobs.Run(ana.Id);

        Assert.Equal((1, 2), (_jobs.PlaceInLine(_jobs.Find(marcus.Id)!), _jobs.PlaceInLine(_jobs.Find(ana.Id)!)));
        Assert.True(_jobs.Queue.TryRead(out var first));
        Assert.Equal(BulkExportState.Running, _jobs.Begin(first)!.State);
        Assert.Equal(marcus.Id, first);
        Assert.Equal(((int?)null, (int?)2), (_jobs.PlaceInLine(_jobs.Find(marcus.Id)!), _jobs.PlaceInLine(_jobs.Find(ana.Id)!)));
        Assert.Null(_jobs.Begin(first));

        _jobs.Update(marcus.Id, j => j with { State = BulkExportState.Failed });
        Assert.Equal(1, _jobs.PlaceInLine(_jobs.Find(ana.Id)!));
        Assert.True(_jobs.Queue.TryRead(out var second));
        Assert.Equal(ana.Id, second);
        Assert.False(_jobs.Queue.TryRead(out _));
        Assert.NotNull(_jobs.Start(ExportFormat.Json, includeArchived: false, null, Marcus, "Marcus Lee").Started);
    }

    [Fact]
    public void A_person_sees_only_their_own()
    {
        var marcus = _jobs.Start(ExportFormat.Pdf, includeArchived: false, Two, Marcus, "Marcus Lee").Started!;

        Assert.Equal(marcus, _jobs.Get(marcus.Id, Marcus));
        Assert.Equal(marcus, _jobs.Latest(Marcus));
        Assert.Null(_jobs.Get(marcus.Id, Ana));
        Assert.Null(_jobs.Latest(Ana));
    }

    [Fact]
    public void The_line_is_full_at_twenty_waiting()
    {
        for (var i = 0; i < BulkExports.MaxWaiting; i++)
        {
            Assert.NotNull(_jobs.Start(ExportFormat.Html, includeArchived: false, Two, Guid.CreateVersion7(), $"Person {i}").Started);
        }

        var full = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, Marcus, "Marcus Lee");

        Assert.Equal((null, null, true), (full.Started, full.Active, full.LineFull));
    }

    [Fact]
    public void A_job_never_handed_to_the_worker_is_forgotten_and_another_can_start()
    {
        var job = _jobs.Start(ExportFormat.Pdf, includeArchived: false, Two, Marcus, "Marcus Lee").Started!;

        _jobs.Abandon(job.Id);

        Assert.Null(_jobs.Find(job.Id));
        Assert.NotNull(_jobs.Start(ExportFormat.Html, includeArchived: false, Two, Marcus, "Marcus Lee").Started);
    }

    [Fact]
    public void A_ready_file_is_removed_exactly_a_day_after_it_was_finished()
    {
        var job = Ready(Marcus);

        _clock.Advance(BulkExports.KeptFor - TimeSpan.FromSeconds(1));
        Assert.Equal(BulkExportState.Ready, _jobs.Get(job.Id, Marcus)!.State);
        Assert.True(File.Exists(_jobs.PathOf(job.Id)));

        _clock.Advance(TimeSpan.FromSeconds(1));
        var expired = _jobs.Get(job.Id, Marcus)!;
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Expired, _jobs.Now), (expired.State, expired.RemovedBecause, expired.RemovedAt));
        Assert.False(File.Exists(_jobs.PathOf(job.Id)));
    }

    [Fact]
    public void A_downloaded_file_is_removed_and_a_persons_newer_export_replaces_their_waiting_file_only()
    {
        var downloaded = Ready(Marcus);
        _jobs.Downloaded(downloaded.Id);
        var waiting = Ready(Marcus);
        var anas = Ready(Ana);
        var newer = _jobs.Start(ExportFormat.Markdown, includeArchived: false, Two, Marcus, "Marcus Lee").Started!;
        Assert.Equal(BulkExportState.Ready, _jobs.Find(waiting.Id)!.State);

        // Replaced once the newer one is handed to the worker, that is once its request is in the audit log.
        _jobs.Run(newer.Id);

        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Downloaded), (_jobs.Find(downloaded.Id)!.State, _jobs.Find(downloaded.Id)!.RemovedBecause));
        Assert.Equal((BulkExportState.Removed, BulkExportRemoval.Replaced), (_jobs.Find(waiting.Id)!.State, _jobs.Find(waiting.Id)!.RemovedBecause));
        Assert.Equal(BulkExportState.Ready, _jobs.Find(anas.Id)!.State);
        Assert.Equal([_jobs.PathOf(anas.Id)], Directory.EnumerateFiles(_folder));
        Assert.Equal(newer.Id, _jobs.Latest(Marcus)!.Id);
    }

    [Fact]
    public void A_bulk_export_file_nobody_knows_is_removed_once_it_is_a_day_old_and_no_other_file_ever()
    {
        var job = Ready(Marcus);
        var orphan = Path.Combine(_folder, $"{Guid.CreateVersion7():N}.zip");
        var young = Path.Combine(_folder, $"{Guid.CreateVersion7():N}.zip.part");
        File.WriteAllBytes(orphan, [1]);
        File.WriteAllBytes(young, [1]);
        File.SetLastWriteTimeUtc(orphan, _jobs.Now - BulkExports.KeptFor);
        File.SetLastWriteTimeUtc(young, _jobs.Now - BulkExports.KeptFor + TimeSpan.FromMinutes(1));
        File.SetLastWriteTimeUtc(_jobs.PathOf(job.Id), _jobs.Now - BulkExports.KeptFor - TimeSpan.FromDays(1));
        var foreign = new[] { "vitals.dev.db", "notes.zip", $"{Guid.CreateVersion7():N}.zip.bak", $"{Guid.CreateVersion7():N}.ZIP" }.Select(name => Path.Combine(_folder, name)).ToList();
        foreach (var file in foreign)
        {
            File.WriteAllBytes(file, [1]);
            File.SetLastWriteTimeUtc(file, _jobs.Now - TimeSpan.FromDays(30));
        }

        Assert.Equal(0, _jobs.Expire());
        Assert.Equal(1, _jobs.Sweep());

        Assert.Equal(new[] { _jobs.PathOf(job.Id), young }.Concat(foreign).Order(StringComparer.Ordinal), Directory.EnumerateFiles(_folder).Order(StringComparer.Ordinal));
        Assert.True(BulkExports.IsBulkFile(Path.GetFileName(_jobs.ScratchPathOf(job.Id))));
    }

    [Fact]
    public void It_remembers_the_last_fifty_finished_and_never_forgets_one_under_way()
    {
        var waiting = _jobs.Start(ExportFormat.Html, includeArchived: false, Two, Ana, "Ana Okafor").Started!;
        var first = Ready(Marcus);
        _jobs.Downloaded(first.Id);
        for (var i = 0; i < BulkExports.Remembered; i++)
        {
            _jobs.Downloaded(Ready().Id);
        }

        Assert.Null(_jobs.Find(first.Id));
        Assert.NotNull(_jobs.Find(waiting.Id));
    }

    [Fact]
    public async Task The_sweep_removes_a_file_whose_day_has_passed_without_anyone_asking()
    {
        var job = Ready(Marcus);
        using var sweeper = new BulkExportSweeper(_jobs, _clock, NullLogger<BulkExportSweeper>.Instance);
        await sweeper.StartAsync(CancellationToken.None);

        // The sweeper starts its timer on a background thread: time moves on a sweep at a time until it has swept.
        _clock.Advance(BulkExports.KeptFor);
        for (var tries = 0; tries < 100 && File.Exists(_jobs.PathOf(job.Id)); tries++)
        {
            _clock.Advance(BulkExportSweeper.Every);
            await Task.Delay(20);
        }

        await sweeper.StopAsync(CancellationToken.None);
        Assert.False(File.Exists(_jobs.PathOf(job.Id)));
    }
}
