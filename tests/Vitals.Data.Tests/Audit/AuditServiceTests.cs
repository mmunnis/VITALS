using Vitals.Core.Fields;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

public sealed class AuditServiceTests : RecordTestBase
{
    /// <summary>Harbor HR created now, renamed an hour later and reviewed an hour after that.</summary>
    private async Task<Guid> HistoryAsync()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, Edit(system) with { Name = "Harbor HR Cloud" })).IsOk);
        }

        Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(system.Id, "Checked.")).IsOk);
        }

        return system.Id;
    }

    [Fact]
    public async Task A_records_history_is_newest_first_one_page_at_a_time()
    {
        var id = await HistoryAsync();
        await using var db = Database.CreateContext();

        var first = (await new AuditService(db).ListForRecordAsync(id, 1, 2)).Value!;
        var second = (await new AuditService(db).ListForRecordAsync(id, 2, 2)).Value!;

        Assert.Equal(4, first.Total);
        Assert.Equal([AuditAction.Review, AuditAction.Review], first.Items.Select(e => e.Action));
        Assert.Equal([AuditAction.Update, AuditAction.Create], second.Items.Select(e => e.Action));
        Assert.Equal("Harbor HR Cloud", second.Items[0].Changes["name"]!["new"]!.GetValue<string>());
        Assert.Equal(TestData.Now.AddHours(1), second.Items[0].At);
    }

    [Fact]
    public async Task An_unknown_record_has_no_history()
    {
        await using var db = Database.CreateContext();

        var result = await new AuditService(db).ListForRecordAsync(Guid.NewGuid(), 1, 25);

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (result.Status, result.Message));
    }

    [Fact]
    public async Task The_log_is_filtered_by_every_filter_given()
    {
        var id = await HistoryAsync();
        await using var db = Database.CreateContext();
        var audit = new AuditService(db);

        async Task<IReadOnlyList<AuditEventDetails>> Search(AuditQuery query) => (await audit.SearchAsync(query with { PageSize = 200 })).Value!.Items;

        Assert.Equal(3, (await Search(new AuditQuery(EntityType: "system", RecordId: id))).Count);
        Assert.Equal([AuditAction.Update], (await Search(new AuditQuery(EntityType: "System", Action: "update"))).Select(e => e.Action));
        Assert.Single(await Search(new AuditQuery(EntityId: id.ToString().ToUpperInvariant(), Action: "CREATE")));
        Assert.Equal([AuditAction.Update], (await Search(new AuditQuery(RecordId: id, From: TestData.Now.AddMinutes(30), To: TestData.Now.AddMinutes(90)))).Select(e => e.Action));
        Assert.All(await Search(new AuditQuery(UserId: User.UserId)), e => Assert.Equal("Michael Munnis", e.UserName));
        Assert.Empty(await Search(new AuditQuery(UserId: Guid.NewGuid())));
        Assert.Equal(2, (await Search(new AuditQuery(RecordId: id, From: TestData.Now.AddHours(2)))).Count);
    }

    [Fact]
    public async Task Bad_filters_are_reported_at_their_names()
    {
        await using var db = Database.CreateContext();

        var result = await new AuditService(db).SearchAsync(new AuditQuery(Page: 0, PageSize: 201, EntityType: "Widget", Action: "Peek", From: TestData.Now, To: TestData.Now));

        Assert.Equal(["page", "pageSize", "entityType", "action", "to"], result.Errors.Select(e => e.Path));
        Assert.Contains(new FieldError("action", "Use one of: create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset."), result.Errors);
    }
}
