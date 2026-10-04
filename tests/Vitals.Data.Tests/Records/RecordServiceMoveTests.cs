using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceMoveTests : RecordTestBase
{
    private async Task<OperationResult<RecordDetails>> MoveAsync(RecordDetails component, Guid? parentId, int sortOrder = 0, Guid? stamp = null)
    {
        await using var db = Database.CreateContext();
        return await Records(db).MoveAsync(component.Id, parentId, sortOrder, stamp ?? component.ConcurrencyStamp);
    }

    [Fact]
    public async Task A_component_moves_under_a_sibling_and_back_to_the_top()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        var moved = await MoveAsync(sync, feed.Id, 4);
        var back = await MoveAsync(moved.Value!, null);

        Assert.Equal((feed.Id, 4), (moved.Value!.ParentComponentId, moved.Value.SortOrder));
        Assert.NotEqual(sync.ConcurrencyStamp, moved.Value.ConcurrencyStamp);
        Assert.Null(back.Value!.ParentComponentId);
    }

    [Fact]
    public async Task A_whole_record_save_with_a_placement_moves_the_component_too()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        await using var db = Database.CreateContext();
        var result = await Records(db).UpdateAsync(sync.Id, Edit(sync) with { Placement = new ComponentPlacement(feed.Id, 2) });

        Assert.Equal((feed.Id, 2), (result.Value!.ParentComponentId, result.Value.SortOrder));
    }

    [Fact]
    public async Task A_move_with_a_stale_stamp_is_a_conflict_that_carries_the_current_stamp()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        RecordDetails renamed;
        await using (var db = Database.CreateContext())
        {
            renamed = (await Records(db).UpdateAsync(sync.Id, Edit(sync) with { Name = "Roster sync" })).Value!;
        }

        var result = await MoveAsync(sync, feed.Id);

        Assert.Equal((OperationStatus.Conflict, renamed.ConcurrencyStamp), (result.Status, result.CurrentStamp));
    }

    [Fact]
    public async Task A_move_does_not_validate_the_document_again()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        await using (var db = Database.CreateContext())
        {
            // A value a save would now refuse ("Expected text."), for example after a rule was tightened.
            (await db.Records.SingleAsync(r => r.Id == sync.Id)).Document = """{"schemaVersion":1,"values":{"schedule":42}}""";
            await db.SaveChangesAsync();
        }

        var result = await MoveAsync(sync, feed.Id);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(42, result.Value.Document.Values["schedule"]!.GetValue<int>());
    }

    [Fact]
    public async Task A_component_cannot_be_its_own_parent()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);

        var result = await MoveAsync(feed, feed.Id);

        Assert.Equal(new FieldError("parentComponentId", "A component can't be its own parent."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_component_with_sub_components_stays_directly_under_its_system()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        var result = await MoveAsync(feed, sync.Id);

        Assert.Equal(new FieldError("parentComponentId", "Components can nest two levels deep."), Assert.Single(result.Errors));
        await using var db = Database.CreateContext();
        Assert.Null((await db.Records.OfType<ComponentRecord>().SingleAsync(c => c.Id == feed.Id)).ParentComponentId);
    }

    [Fact]
    public async Task A_component_cannot_move_under_a_sub_component_or_into_another_system()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var feed = await CreateComponentAsync(harbor.Id);
        var file = await CreateComponentAsync(harbor.Id, ComponentInput("Roster file", feed.Id));
        var sync = await CreateComponentAsync(harbor.Id, ComponentInput("Nightly roster sync"));
        var portalApi = await CreateComponentAsync(permit.Id, ComponentInput("Portal API"));

        var tooDeep = await MoveAsync(sync, file.Id);
        var otherSystem = await MoveAsync(sync, portalApi.Id);

        Assert.Equal(new FieldError("parentComponentId", "Components can nest two levels deep."), Assert.Single(tooDeep.Errors));
        Assert.Equal(new FieldError("parentComponentId", "Choose a component of the same system."), Assert.Single(otherSystem.Errors));
    }

    [Fact]
    public async Task A_negative_sort_order_is_refused()
    {
        var harbor = await CreateSystemAsync();
        var sync = await CreateComponentAsync(harbor.Id);

        var result = await MoveAsync(sync, null, sortOrder: -1);

        Assert.Equal(new FieldError("sortOrder", "Use 0 or more."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_move_checks_the_name_among_the_new_siblings()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var topLevelFile = await CreateComponentAsync(system.Id, ComponentInput("Roster file"));

        var result = await MoveAsync(topLevelFile, feed.Id);

        Assert.Equal((OperationStatus.Conflict, "A component named Roster file already exists here."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_component_cannot_move_under_an_archived_component()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
        }

        var result = await MoveAsync(sync, feed.Id);

        Assert.Equal(new FieldError("parentComponentId", "This component is archived. Choose another parent."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Only_existing_components_move()
    {
        var system = await CreateSystemAsync();

        await using var db = Database.CreateContext();
        var missing = await Records(db).MoveAsync(Guid.NewGuid(), null, 0, Guid.NewGuid());
        var aSystem = await Records(db).MoveAsync(system.Id, null, 0, system.ConcurrencyStamp);

        Assert.Equal((OperationStatus.NotFound, "This component does not exist."), (missing.Status, missing.Message));
        Assert.Equal(OperationStatus.NotFound, aSystem.Status);
    }

    [Fact]
    public async Task A_rival_save_that_lands_first_makes_the_move_a_conflict_that_carries_its_stamp()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        Guid rivalStamp = default;
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            rivalStamp = (await Records(other).UpdateAsync(sync.Id, Edit(sync) with { Name = "Roster sync" })).Value!.ConcurrencyStamp;
        });

        OperationResult<RecordDetails> result;
        await using (var db = Database.CreateContext(rival))
        {
            result = await Records(db).MoveAsync(sync.Id, feed.Id, 0, sync.ConcurrencyStamp);
        }

        Assert.Equal((OperationStatus.Conflict, rivalStamp), (result.Status, result.CurrentStamp));
        await using var read = Database.CreateContext();
        var stored = await read.Records.AsNoTracking().OfType<ComponentRecord>().SingleAsync(c => c.Id == sync.Id);
        Assert.Equal((null, "Roster sync"), (stored.ParentComponentId, stored.Name));
    }
}
