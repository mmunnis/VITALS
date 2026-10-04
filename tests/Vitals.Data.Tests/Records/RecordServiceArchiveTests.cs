using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceArchiveTests : RecordTestBase
{
    private async Task<OperationResult<RecordDetails>> ArchiveAsync(Guid id, RecordKind? kind = null)
    {
        await using var db = Database.CreateContext();
        return await Records(db).ArchiveAsync(id, kind);
    }

    private async Task<OperationResult<RecordDetails>> RestoreAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        return await Records(db).RestoreAsync(id);
    }

    private async Task<Dictionary<Guid, RecordEntity>> StoredAsync()
    {
        await using var db = Database.CreateContext();
        return await db.Records.AsNoTracking().ToDictionaryAsync(r => r.Id);
    }

    [Fact]
    public async Task Archiving_a_system_archives_its_components_and_gives_each_a_new_stamp()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """
            { "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ] }
            """));
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        Clock.Advance(TimeSpan.FromHours(1));

        var result = await ArchiveAsync(system.Id);

        Assert.True(result.Value!.IsArchived);
        var stored = await StoredAsync();
        var batch = stored[system.Id].ArchiveBatchId;
        Assert.NotNull(batch);
        foreach (var before in new[] { system, feed, file })
        {
            var after = stored[before.Id];
            Assert.Equal((true, batch), (after.IsArchived, after.ArchiveBatchId));
            Assert.NotEqual(before.ConcurrencyStamp, after.ConcurrencyStamp);
            Assert.Equal((TestData.Now.AddHours(1), "Michael Munnis"), (after.UpdatedAt, after.UpdatedBy));
        }

        await using var db = Database.CreateContext();
        Assert.Single(await db.ExpiryWatches.ToListAsync());
    }

    [Fact]
    public async Task Archiving_a_component_archives_its_sub_components_only()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        await ArchiveAsync(feed.Id);

        var stored = await StoredAsync();
        Assert.Equal(
            [false, true, true, false],
            new[] { system.Id, feed.Id, file.Id, sync.Id }.Select(id => stored[id].IsArchived));
        Assert.Equal(system.ConcurrencyStamp, stored[system.Id].ConcurrencyStamp);
    }

    [Fact]
    public async Task Archiving_an_archived_record_changes_nothing()
    {
        var system = await CreateSystemAsync();
        var first = (await ArchiveAsync(system.Id)).Value!;

        var second = await ArchiveAsync(system.Id);

        Assert.True(second.IsOk);
        Assert.Equal(first.ConcurrencyStamp, second.Value.ConcurrencyStamp);
    }

    [Fact]
    public async Task An_open_edit_of_a_component_fails_once_its_system_is_archived()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await ArchiveAsync(system.Id);

        await using var db = Database.CreateContext();
        var result = await Records(db).UpdateAsync(feed.Id, Edit(feed) with { Name = "Payroll feed" });

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal((await StoredAsync())[feed.Id].ConcurrencyStamp, result.CurrentStamp);
    }

    [Fact]
    public async Task Restoring_a_system_brings_back_the_components_archived_with_it()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed"));
        Clock.Advance(TimeSpan.FromHours(1));
        await ArchiveAsync(retired.Id);
        Clock.Advance(TimeSpan.FromHours(1));
        var archived = (await ArchiveAsync(system.Id)).Value!;
        Clock.Advance(TimeSpan.FromHours(1));

        var result = await RestoreAsync(system.Id);

        Assert.False(result.Value!.IsArchived);
        Assert.NotEqual(archived.ConcurrencyStamp, result.Value.ConcurrencyStamp);
        var stored = await StoredAsync();
        Assert.Equal([false, false, false, true], new[] { system.Id, feed.Id, file.Id, retired.Id }.Select(id => stored[id].IsArchived));
        Assert.Equal([null, null, null], new[] { system.Id, feed.Id, file.Id }.Select(id => stored[id].ArchiveBatchId));
        Assert.NotNull(stored[retired.Id].ArchiveBatchId);
        Assert.Equal(TestData.Now.AddHours(3), stored[feed.Id].UpdatedAt);
    }

    [Fact]
    public async Task Restoring_checks_the_name_again()
    {
        var old = await CreateSystemAsync();
        await ArchiveAsync(old.Id);
        await CreateSystemAsync();

        var result = await RestoreAsync(old.Id);

        Assert.Equal((OperationStatus.Conflict, "A system named Harbor HR already exists."), (result.Status, result.Message));
        Assert.True((await StoredAsync())[old.Id].IsArchived);
    }

    [Fact]
    public async Task A_component_comes_back_only_under_an_active_system_and_parent()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await ArchiveAsync(feed.Id);

        var underArchivedParent = await RestoreAsync(file.Id);
        await ArchiveAsync(system.Id);
        var underArchivedSystem = await RestoreAsync(feed.Id);

        Assert.Equal((OperationStatus.Conflict, "This component's parent is archived. Restore the parent first."), (underArchivedParent.Status, underArchivedParent.Message));
        Assert.Equal((OperationStatus.Conflict, "This component's system is archived. Restore the system first."), (underArchivedSystem.Status, underArchivedSystem.Message));
    }

    [Fact]
    public async Task Restoring_an_active_record_changes_nothing()
    {
        var system = await CreateSystemAsync();

        var result = await RestoreAsync(system.Id);

        Assert.Equal(system.ConcurrencyStamp, result.Value!.ConcurrencyStamp);
    }

    [Fact]
    public async Task Missing_records_and_records_of_the_other_kind_are_not_found()
    {
        var system = await CreateSystemAsync();

        var archiveMissing = await ArchiveAsync(Guid.NewGuid());
        var archiveWrongKind = await ArchiveAsync(system.Id, RecordKind.Component);
        var restoreMissing = await RestoreAsync(Guid.NewGuid());

        Assert.Equal(OperationStatus.NotFound, archiveMissing.Status);
        Assert.Equal((OperationStatus.NotFound, "This component does not exist."), (archiveWrongKind.Status, archiveWrongKind.Message));
        Assert.Equal(OperationStatus.NotFound, restoreMissing.Status);
    }

    [Fact]
    public async Task An_archive_that_collides_with_an_editors_save_is_retried()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Records(other).UpdateAsync(feed.Id, Edit(feed) with { Name = "Payroll feed" })).IsOk);
        });

        await using (var db = Database.CreateContext(rival))
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        var stored = (await StoredAsync())[feed.Id];
        Assert.Equal((true, "Payroll feed"), (stored.IsArchived, stored.Name));
    }

    [Fact]
    public async Task Restoring_a_component_archived_on_its_own_brings_back_its_sub_components_and_clears_the_batch()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var older = await CreateComponentAsync(system.Id, ComponentInput("Old roster file", feed.Id));
        await ArchiveAsync(older.Id);
        await ArchiveAsync(feed.Id);

        var result = await RestoreAsync(feed.Id);

        Assert.True(result.IsOk, Describe(result));
        var stored = await StoredAsync();
        Assert.Equal([false, false, true], new[] { feed.Id, file.Id, older.Id }.Select(id => stored[id].IsArchived));
        Assert.Equal([null, null], new[] { feed.Id, file.Id }.Select(id => stored[id].ArchiveBatchId));
        Assert.NotNull(stored[older.Id].ArchiveBatchId);
        Assert.Equal([file.Id], result.Value!.Components.Select(c => c.Id));
    }

    [Fact]
    public async Task Restoring_a_component_checks_the_name_among_its_siblings_again()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await ArchiveAsync(feed.Id);
        await CreateComponentAsync(system.Id);

        var result = await RestoreAsync(feed.Id);

        Assert.Equal((OperationStatus.Conflict, "A component named Payroll export feed already exists here."), (result.Status, result.Message));
        Assert.True((await StoredAsync())[feed.Id].IsArchived);
    }
}
