using System.Diagnostics;
using Vitals.Core.Fields;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>
/// The dashboard over a large estate: 500 systems with four components each, every record with two watched dates, an
/// owner and two contacts, a third of them with a required field left empty, most systems with knowledge entries, and
/// 10,000 changes by the signed-in person. Rows are added directly, as the services would have left them.
/// </summary>
public sealed class DashboardPerformanceTests : RecordTestBase
{
    private const int Systems = 500;
    private const int ComponentsEach = 4;

    [Fact]
    public async Task Every_panel_answers_within_a_quarter_of_a_second_for_hundreds_of_systems()
    {
        await AddEstateAsync();
        var query = new DashboardQuery { Mine = true, ReviewThresholdDays = 30, Expiring = new(3, 25), Review = new(2, 25), Incomplete = new(4, 25), Recent = new(2, 25) };

        var timings = new List<double>();
        DashboardResult? last = null;
        for (var run = 0; run < 7; run++)
        {
            await using var db = Context();
            var started = Stopwatch.GetTimestamp();
            var result = await new DashboardService(db, TestServices.ReviewSchedule(db), Clock, User).GetAsync(query);
            timings.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            Assert.True(result.IsOk, Describe(result));
            last = result.Value;
        }

        // Only mine: the person owns every fifth system (and so its components).
        Assert.Equal((Systems / 5, 25, 25, 25, 25), (last!.Systems, last.Expiring.Items.Count, last.Review.Items.Count, last.Incomplete.Items.Count, last.Recent.Items.Count));
        Assert.Equal(Systems / 5 * (1 + ComponentsEach) * 2, last.Expiring.Total);
        Assert.Equal(Systems * (1 + ComponentsEach), last.Recent.Total);
        var median = timings.Order().ElementAt(timings.Count / 2);
        Assert.True(median < 250, $"The dashboard took {median:F0} ms at the median ({string.Join(", ", timings.Select(t => $"{t:F0}"))}).");
    }

    private async Task AddEstateAsync()
    {
        await using (var db = Database.CreateContext())
        {
            db.Users.Add(new VitalsUser("dana") { Id = User.UserId!.Value, DisplayName = "Dana Whitfield", Email = "dana@riverton.example" });
            await db.SaveChangesAsync();
        }

        for (var s = 0; s < Systems; s++)
        {
            await using var db = Database.CreateContext();
            var system = Record(new SystemRecord { Name = $"System {s:D3}", ClassCode = "ABCD"[s % 4].ToString(), CreatedBy = "Test", UpdatedBy = "Test" }, s);
            system.OwnerEmail = s % 5 == 0 ? "dana@riverton.example" : $"owner{s}@riverton.example";
            db.Records.Add(system);
            Rows(db, system, system.Id, s);
            if (s % 3 != 0)
            {
                db.KnowledgeEntries.Add(new KnowledgeEntryEntity { Number = s + 1, RecordId = system.Id, Title = "Export fails", Solution = "<p>Restart it.</p>", CreatedBy = "Test", UpdatedBy = "Test", CreatedAt = TestData.Now, UpdatedAt = TestData.Now });
            }

            for (var c = 0; c < ComponentsEach; c++)
            {
                var component = Record(new ComponentRecord { Name = $"Component {c}", SystemId = system.Id, SortOrder = c, CreatedBy = "Test", UpdatedBy = "Test" }, s + c);
                component.TemplateId = ComponentTemplateId;
                db.Records.Add(component);
                Rows(db, component, system.Id, s + c);
            }

            await db.SaveChangesAsync();
        }
    }

    private T Record<T>(T record, int n)
        where T : RecordEntity
    {
        record.TemplateId = SystemTemplateId;
        record.TemplateVersion = 1;
        record.CreatedAt = TestData.Now.AddDays(-(n % 400));
        record.UpdatedAt = record.CreatedAt;
        record.NextReviewDue = Today.AddDays((n % 300) - 150);
        record.LastReviewedAt = n % 2 == 0 ? record.CreatedAt.AddDays(10) : null;
        return record;
    }

    private void Rows(VitalsDbContext db, RecordEntity record, Guid systemId, int n)
    {
        db.ExpiryWatches.AddRange(
            ExpiryWatchEntity.Create(record.Id, systemId, new WatchedDate("certificates", Guid.CreateVersion7(), WatchKind.Certificate, $"cert{n}.riverton.example", Today.AddDays((n % 110) - 20))),
            ExpiryWatchEntity.Create(record.Id, systemId, new WatchedDate("secrets", Guid.CreateVersion7(), WatchKind.Secret, $"svc_{n}", Today.AddDays(n % 90))));
        db.RecordContacts.AddRange(RecordContactEntity.For(
            record,
            systemId,
            [new($"Team {n}", $"team{n}@riverton.example", true), new("Vendor desk", $"desk{n}@vendor.example", false)]));
        if (n % 3 == 0)
        {
            db.MissingFields.Add(MissingFieldEntity.Create(record.Id, systemId, new("vendorName", "Vendor name"), 0));
        }

        for (var e = 0; e < 4; e++)
        {
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = TestData.Now.AddMinutes(-(n * 10) - e),
                UserId = User.UserId,
                UserName = "Dana Whitfield",
                EntityType = record is SystemRecord ? "System" : "Component",
                EntityId = record.Id.ToString(),
                RecordId = record.Id,
                Action = e == 3 ? AuditAction.Create : AuditAction.Update,
                Changes = """{"document":{"values":{"vendorName":{"old":"A","new":"B"}}}}""",
            });
        }
    }
}
