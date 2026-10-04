using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Reviews;

public sealed class ReviewScheduleServiceTests : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(TestData.Now);

    private readonly TestDatabase _database = new();
    private readonly TestLogger<ReviewScheduleService> _logger = new();

    public async Task InitializeAsync()
    {
        await using var db = _database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
    }

    public Task DisposeAsync()
    {
        _database.Dispose();
        return Task.CompletedTask;
    }

    // Class B (180 days): TestData stores NextReviewDue 2027-01-01, which is exactly TestData.Now + 90 days (class A).
    private async Task<(SystemRecord System, ComponentRecord Component)> AddSystemWithComponentAsync(string name = "Harbor HR", string classCode = "B")
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db, name);
        system.ClassCode = classCode;
        var component = TestData.Component(system);
        db.Records.Add(component);
        await db.SaveChangesAsync();
        return (system, component);
    }

    private async Task SetCycleAsync(string classCode, int days)
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Category == "SystemClass" && l.Code == classCode)).ReviewCycleDays = days;
        await db.SaveChangesAsync();
    }

    private ReviewScheduleService Service(VitalsDbContext db) => new(db, _logger);

    private async Task<RecordEntity> ReadAsync(Guid id)
    {
        await using var db = _database.CreateContext();
        return await db.Records.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    [Fact]
    public async Task Cycles_come_from_the_classes_and_the_default_setting()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "B")).IsActive = false;
            db.AppSettings.Add(new AppSettingEntity { Key = SettingsService.DefaultReviewCycleDaysKey, Value = "200" });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var cycles = await Service(read).LoadCyclesAsync();

        Assert.Equal(90, cycles.ForClass("a"));
        Assert.Equal(180, cycles.ForClass("B"));
        Assert.Null(cycles.ForClass("Z"));
        Assert.Null(cycles.ForClass(null));
        Assert.Equal(200, cycles.DefaultCycleDays);
    }

    [Fact]
    public void The_due_date_counts_from_the_last_review_or_else_from_creation()
    {
        var cycles = new ReviewCycles(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 90 }, 365);
        var record = TestData.System(TestData.Template());

        Assert.Equal(Today.AddDays(90), cycles.NextReviewDue(record, "A"));
        Assert.Equal(Today.AddDays(365), cycles.NextReviewDue(record, "Z"));

        record.LastReviewedAt = TestData.Now.AddDays(10);
        Assert.Equal(Today.AddDays(100), cycles.NextReviewDue(record, "A"));
    }

    [Fact]
    public async Task The_class_of_a_component_is_its_systems_class()
    {
        var (system, component) = await AddSystemWithComponentAsync(classCode: "C");

        await using var db = _database.CreateContext();
        var service = Service(db);

        Assert.Equal("C", await service.SystemClassAsync(await db.Records.SingleAsync(r => r.Id == system.Id)));
        Assert.Equal("C", await service.SystemClassAsync(await db.Records.SingleAsync(r => r.Id == component.Id)));
    }

    [Fact]
    public async Task Recomputing_everything_updates_systems_and_components_without_touching_their_stamps()
    {
        var (system, component) = await AddSystemWithComponentAsync(classCode: "A");
        await SetCycleAsync("A", 30);

        await using (var db = _database.CreateContext())
        {
            var result = await Service(db).RecomputeAllAsync("a test");

            Assert.Equal((2, 0, true), (result.Updated, result.Failed, result.IsComplete));
        }

        var storedSystem = await ReadAsync(system.Id);
        var storedComponent = await ReadAsync(component.Id);
        Assert.Equal((Today.AddDays(30), system.ConcurrencyStamp), (storedSystem.NextReviewDue, storedSystem.ConcurrencyStamp));
        Assert.Equal((Today.AddDays(30), component.ConcurrencyStamp), (storedComponent.NextReviewDue, storedComponent.ConcurrencyStamp));
    }

    [Fact]
    public async Task Recomputing_a_system_touches_only_that_system_and_its_components()
    {
        var (harbor, payroll) = await AddSystemWithComponentAsync("Harbor HR");
        var (permit, _) = await AddSystemWithComponentAsync("Permit Portal");

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(2, (await Service(db).RecomputeSystemAsync(harbor.Id)).Updated);
        }

        Assert.Equal(Today.AddDays(180), (await ReadAsync(harbor.Id)).NextReviewDue);
        Assert.Equal(Today.AddDays(180), (await ReadAsync(payroll.Id)).NextReviewDue);
        Assert.Equal(new DateOnly(2027, 1, 1), (await ReadAsync(permit.Id)).NextReviewDue);
    }

    [Fact]
    public async Task A_collision_with_an_editors_save_is_retried_and_keeps_the_editors_change()
    {
        var (system, _) = await AddSystemWithComponentAsync();
        var editorStamp = Guid.NewGuid();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            var record = await other.Records.SingleAsync(r => r.Id == system.Id);
            record.Name = "Harbor HR (renamed)";
            record.ConcurrencyStamp = editorStamp;
            await other.SaveChangesAsync();
        });

        await using (var db = _database.CreateContext(rival))
        {
            Assert.True((await Service(db).RecomputeAllAsync("a test")).IsComplete);
        }

        var stored = await ReadAsync(system.Id);
        Assert.Equal(("Harbor HR (renamed)", editorStamp, Today.AddDays(180)), (stored.Name, stored.ConcurrencyStamp, stored.NextReviewDue));
    }

    [Fact]
    public async Task A_system_that_collides_twice_is_logged_and_skipped_while_the_others_are_updated()
    {
        var (busy, busyComponent) = await AddSystemWithComponentAsync("Harbor HR");
        var (quiet, quietComponent) = await AddSystemWithComponentAsync("Permit Portal");
        var rival = new BeforeEachSave(async () =>
        {
            await using var other = _database.CreateContext();
            (await other.Records.SingleAsync(r => r.Id == busy.Id)).ConcurrencyStamp = Guid.NewGuid();
            await other.SaveChangesAsync();
        });

        RecomputeResult result;
        await using (var db = _database.CreateContext(rival))
        {
            result = await Service(db).RecomputeAllAsync("a test");
        }

        Assert.Equal((2, 1, false), (result.Updated, result.Failed, result.IsComplete));
        Assert.Equal([busy.Id], result.FailedSystemIds);
        Assert.Equal(new DateOnly(2027, 1, 1), (await ReadAsync(busy.Id)).NextReviewDue);
        Assert.Equal(new DateOnly(2027, 1, 1), (await ReadAsync(busyComponent.Id)).NextReviewDue); // its system and components are saved together or not at all
        Assert.Equal(Today.AddDays(180), (await ReadAsync(quiet.Id)).NextReviewDue);
        Assert.Equal(Today.AddDays(180), (await ReadAsync(quietComponent.Id)).NextReviewDue);
        var warning = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(busy.Id.ToString(), warning.Message, StringComparison.Ordinal);
        Assert.Contains("after a test", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_database_error_is_logged_and_reported_never_thrown()
    {
        await AddSystemWithComponentAsync();

        RecomputeResult result;
        await using (var db = _database.CreateContext(new ThrowOnSave()))
        {
            result = await Service(db).RecomputeAllAsync("a test");
        }

        Assert.Equal((0, 1), (result.Updated, result.Failed));
        Assert.Contains(_logger.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Archived_systems_and_components_are_recomputed_too()
    {
        var (system, component) = await AddSystemWithComponentAsync();
        await using (var db = _database.CreateContext())
        {
            foreach (var record in await db.Records.ToListAsync())
            {
                record.IsArchived = true;
            }

            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(2, (await Service(db).RecomputeAllAsync("a test")).Updated);
        }

        Assert.Equal(Today.AddDays(180), (await ReadAsync(system.Id)).NextReviewDue);
        Assert.Equal(Today.AddDays(180), (await ReadAsync(component.Id)).NextReviewDue);
    }

    [Fact]
    public void Cycles_ignore_case_whatever_dictionary_they_are_given()
    {
        var given = new Dictionary<string, int> { ["A"] = 90 };
        var cycles = new ReviewCycles(given, 365);

        given["B"] = 30;

        Assert.Equal(90, cycles.ForClass("a"));
        Assert.Null(cycles.ForClass("B"));
    }

    [Fact]
    public async Task A_finished_run_logs_one_information_line()
    {
        await AddSystemWithComponentAsync();

        await using (var db = _database.CreateContext())
        {
            await Service(db).RecomputeAllAsync("a test");
        }

        var line = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Information);
        Assert.Equal("Recomputed 2 review dates after a test.", line.Message);
    }

    [Fact]
    public async Task A_full_recompute_does_not_leave_every_record_tracked()
    {
        await AddSystemWithComponentAsync("Harbor HR");
        await AddSystemWithComponentAsync("Permit Portal");

        await using var db = _database.CreateContext();
        await Service(db).RecomputeAllAsync("a test");

        Assert.Empty(db.ChangeTracker.Entries<RecordEntity>());
    }

    [Fact]
    public async Task A_cancellation_the_caller_did_not_ask_for_is_reported_not_thrown()
    {
        var (system, _) = await AddSystemWithComponentAsync();

        RecomputeResult result;
        await using (var db = _database.CreateContext(new ThrowCancelledOnSave()))
        {
            result = await Service(db).RecomputeAllAsync("a test");
        }

        Assert.Equal([system.Id], result.FailedSystemIds);
        Assert.Contains(_logger.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task The_callers_own_cancellation_is_rethrown()
    {
        await AddSystemWithComponentAsync();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await using var db = _database.CreateContext();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(db).RecomputeAllAsync("a test", cancelled.Token));
    }

    [Fact]
    public async Task Class_codes_that_differ_only_by_case_do_not_throw_and_the_first_wins()
    {
        var cycles = new ReviewCycles(new Dictionary<string, int> { ["A"] = 90, ["a"] = 30 }, 365);

        Assert.Equal(90, cycles.ForClass("a"));
    }
}
