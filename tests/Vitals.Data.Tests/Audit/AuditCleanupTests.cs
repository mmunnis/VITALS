using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

/// <summary>
/// The daily clean-up of sign-in activity (the audit history spec, 3.4): only sign-in events older than the period are
/// removed, one event says how many and the cut-off, it runs once a day after 02:00 on one server, under a lease.
/// </summary>
public sealed class AuditCleanupTests : IDisposable
{
    private readonly TestDatabase _database = new();

    /// <summary>Saturday, October 10, 2026, 03:00 in the server's time zone (UTC here).</summary>
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 10, 3, 0, 0, TimeSpan.Zero));

    public AuditCleanupTests() => _clock.SetLocalTimeZone(TimeZoneInfo.Utc);

    public void Dispose() => _database.Dispose();

    private AuditCleanup Cleanup(VitalsDbContext db, TimeProvider? clock = null) => new(db, clock ?? _clock, NullLogger<AuditCleanup>.Instance);

    private async Task AddAsync(int daysAgo, AuditAction action, string entityType = AuditEntityTypes.User)
    {
        await using var db = _database.CreateContext();
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = _clock.GetUtcNow().UtcDateTime.AddDays(-daysAgo),
            UserId = Guid.NewGuid(),
            UserName = "Rob Tanaka",
            EntityType = entityType,
            EntityId = Guid.NewGuid().ToString(),
            Action = action,
            Changes = "{}",
        });
        await db.SaveChangesAsync();
    }

    private async Task<List<AuditEventEntity>> EventsAsync()
    {
        await using var db = _database.CreateContext();
        return await db.AuditEvents.AsNoTracking().OrderBy(e => e.At).ToListAsync();
    }

    [Fact]
    public async Task Only_sign_in_activity_older_than_the_period_goes_and_one_event_says_how_much()
    {
        foreach (var action in new[] { AuditAction.SignIn, AuditAction.SignOut, AuditAction.WrongPassword, AuditAction.Lockout, AuditAction.SignInRefused })
        {
            await AddAsync(400, action);
        }

        await AddAsync(400, AuditAction.Update);
        await AddAsync(400, AuditAction.Create, AuditEntityTypes.System);
        await AddAsync(364, AuditAction.SignIn);
        await using var db = _database.CreateContext();

        var result = await Cleanup(db).RunDueAsync("vitals-app-02");

        Assert.Equal(new AuditCleanupResult(5, new DateTime(2025, 10, 10, 3, 0, 0, DateTimeKind.Utc), 365), result);
        var events = await EventsAsync();
        Assert.Equal([AuditAction.Update, AuditAction.Create, AuditAction.SignIn, AuditAction.Prune], events.Select(e => e.Action));
        var prune = events[^1];
        Assert.Equal((AuditEntityTypes.AuditLog, (Guid?)null, "System"), (prune.EntityType, prune.UserId, prune.UserName));
        var changes = JsonNode.Parse(prune.Changes)!;
        Assert.Equal((5, 365, "vitals-app-02"), (changes["removed"]!.GetValue<int>(), changes["days"]!.GetValue<int>(), changes["server"]!.GetValue<string>()));
        Assert.Equal(new DateTime(2025, 10, 10, 3, 0, 0, DateTimeKind.Utc), changes["before"]!.GetValue<DateTime>());
    }

    [Fact]
    public async Task It_keeps_the_period_settings_says()
    {
        await AddAsync(40, AuditAction.SignIn);
        await AddAsync(20, AuditAction.SignIn);
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], SignInRetentionDays: 30), 0)).IsOk);
        }

        await using var run = _database.CreateContext();
        var result = await Cleanup(run).RunDueAsync("vitals-app-01");

        Assert.Equal((1, 30), (result!.Removed, result.Days));
    }

    [Fact]
    public async Task It_runs_once_a_day_after_two_in_the_morning()
    {
        await AddAsync(400, AuditAction.SignIn);
        var early = new FakeTimeProvider(new DateTimeOffset(2026, 10, 10, 1, 59, 0, TimeSpan.Zero));
        early.SetLocalTimeZone(TimeZoneInfo.Utc);
        await using var db = _database.CreateContext();

        Assert.Null(await Cleanup(db, early).RunDueAsync("vitals-app-01"));
        Assert.NotNull(await Cleanup(db).RunDueAsync("vitals-app-01"));
        Assert.Null(await Cleanup(db).RunDueAsync("vitals-app-02"));
        _clock.Advance(TimeSpan.FromDays(1));
        var tomorrow = await Cleanup(db).RunDueAsync("vitals-app-02");

        Assert.Equal(0, tomorrow!.Removed);
        Assert.Single(await EventsAsync(), e => e.Action == AuditAction.Prune);
    }

    [Fact]
    public async Task Another_servers_lease_holds_it_off_until_it_runs_out()
    {
        await AddAsync(400, AuditAction.SignIn);
        await using (var db = _database.CreateContext())
        {
            db.Counters.Add(new CounterEntity { Name = AuditCleanup.LeaseCounter, Value = (_clock.GetUtcNow() + TimeSpan.FromMinutes(3)).UtcTicks });
            await db.SaveChangesAsync();
        }

        await using var run = _database.CreateContext();
        Assert.Null(await Cleanup(run).RunDueAsync("vitals-app-01"));
        _clock.Advance(TimeSpan.FromMinutes(4));

        Assert.Equal(1, (await Cleanup(run).RunDueAsync("vitals-app-01"))!.Removed);
        Assert.Equal(0, await run.Counters.Where(c => c.Name == AuditCleanup.LeaseCounter).Select(c => c.Value).SingleAsync());
    }

    [Fact]
    public async Task Nothing_old_enough_writes_no_event()
    {
        await AddAsync(10, AuditAction.SignIn);
        await using var db = _database.CreateContext();

        var result = await Cleanup(db).RunDueAsync("vitals-app-01");

        Assert.Equal(0, result!.Removed);
        Assert.DoesNotContain(await EventsAsync(), e => e.Action == AuditAction.Prune);
    }
}
