using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Vitals.Core.Fields;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Reviews;

public sealed class ReviewServiceTests : RecordTestBase
{
    private ReviewService Service(VitalsDbContext db) => new(db, TestServices.ReviewSchedule(db), Clock, User);

    private async Task<OperationResult<AddedReview>> AddAsync(Guid recordId, string? note = null, params IInterceptor[] interceptors)
    {
        await using var db = Database.CreateContext(interceptors);
        return await Service(db).AddAsync(recordId, note);
    }

    [Fact]
    public async Task A_review_moves_the_review_dates_without_changing_the_stamp()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));

        var result = await AddAsync(system.Id, " Checked the support contacts. ");

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal((TestData.Now.AddDays(10), Today.AddDays(100)), (result.Value.LastReviewedAt, result.Value.NextReviewDue));
        Assert.Equal(("Michael Munnis", "Checked the support contacts."), (result.Value.Review.ReviewedBy, result.Value.Review.Note));
        await using var db = Database.CreateContext();
        var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal(
            (TestData.Now.AddDays(10), "Michael Munnis", Today.AddDays(100), system.ConcurrencyStamp),
            (stored.LastReviewedAt, stored.LastReviewedBy, stored.NextReviewDue, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_component_review_uses_its_systems_class()
    {
        var system = await CreateSystemAsync(SystemInput(classCode: "B"));
        var feed = await CreateComponentAsync(system.Id);

        var result = await AddAsync(feed.Id);

        Assert.Equal(Today.AddDays(180), result.Value!.NextReviewDue);
    }

    [Fact]
    public async Task A_review_never_makes_an_open_edit_fail()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));
        Assert.True((await AddAsync(system.Id)).IsOk);

        await using var db = Database.CreateContext();
        var edit = await Records(db).UpdateAsync(system.Id, Edit(system) with { ShortDescription = "HR and payroll." });

        Assert.True(edit.IsOk, Describe(edit));
        Assert.Equal((TestData.Now.AddDays(10), Today.AddDays(100)), (edit.Value.LastReviewedAt, edit.Value.NextReviewDue));
    }

    [Fact]
    public async Task A_review_that_collides_with_an_editors_save_is_retried()
    {
        var system = await CreateSystemAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Records(other).UpdateAsync(system.Id, Edit(system) with { Name = "Harbor HR Cloud" })).IsOk);
        });

        var result = await AddAsync(system.Id, "Looked fine.", rival);

        Assert.True(result.IsOk, Describe(result));
        await using var db = Database.CreateContext();
        var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal(("Harbor HR Cloud", TestData.Now), (stored.Name, stored.LastReviewedAt));
        Assert.Single(await db.Reviews.ToListAsync());
    }

    [Fact]
    public async Task Two_collisions_in_a_row_are_a_conflict_and_nothing_is_saved()
    {
        var system = await CreateSystemAsync();
        var rival = new BeforeEachSave(async () =>
        {
            await using var other = Database.CreateContext();
            (await other.Records.SingleAsync(r => r.Id == system.Id)).ConcurrencyStamp = Guid.NewGuid();
            await other.SaveChangesAsync();
        });

        var result = await AddAsync(system.Id, null, rival);

        Assert.Equal((OperationStatus.Conflict, "Someone else is saving this record right now. Try again."), (result.Status, result.Message));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.Reviews.ToListAsync());
        Assert.Null((await db.Records.SingleAsync(r => r.Id == system.Id)).LastReviewedAt);
    }

    [Fact]
    public async Task Reviews_are_listed_newest_first()
    {
        var system = await CreateSystemAsync();
        await AddAsync(system.Id, "First");
        Clock.Advance(TimeSpan.FromDays(30));
        await AddAsync(system.Id, "Second");

        await using var db = Database.CreateContext();
        var reviews = (await Service(db).ListAsync(system.Id)).Value!;

        Assert.Equal(["Second", "First"], reviews.Select(r => r.Note));
    }

    [Fact]
    public async Task Long_notes_missing_records_and_archived_records_are_refused()
    {
        var system = await CreateSystemAsync();
        var archived = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(archived.Id)).IsOk);
        }

        var tooLong = await AddAsync(system.Id, new string('n', 4001));
        var missing = await AddAsync(Guid.NewGuid());
        var onArchived = await AddAsync(archived.Id);
        await using var context = Database.CreateContext();
        var listMissing = await Service(context).ListAsync(Guid.NewGuid());

        Assert.Equal(new FieldError("note", "Use at most 4000 characters."), Assert.Single(tooLong.Errors));
        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.Conflict, "This record is archived. Restore it before reviewing it."), (onArchived.Status, onArchived.Message));
        Assert.Equal(OperationStatus.NotFound, listMissing.Status);
    }
}
