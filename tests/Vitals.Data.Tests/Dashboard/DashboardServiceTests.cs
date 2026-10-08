using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>The dashboard's panels (sub-project 5 spec 3 "5a"). Today is Saturday, October 3, 2026 (UTC) unless a test moves on.</summary>
public sealed class DashboardServiceTests : RecordTestBase
{
    private const string Dana = """{"name":"Dana Whitfield","email":"dana.whitfield@riverton.example","isInternal":true}""";
    private const string Hris = """{"name":"HRIS Team","email":"hris@riverton.example","isInternal":true}""";
    private const string Northwind = """{"name":"Northwind Support Desk","email":"help@northwind.example","isInternal":false}""";

    [Fact]
    public async Task Expiring_lists_what_expires_within_90_days_and_what_has_expired_soonest_first()
    {
        var harbor = await CreateSystemAsync(SystemInput(valuesJson: $$"""
            {"vendorName":"Northwind","renewalDate":"{{Day(30)}}","certificates":[
              {"subject":"harbor.riverton.example","expiresOn":"{{Day(12)}}"},
              {"subject":"old.riverton.example","expiresOn":"{{Day(-3)}}"},
              {"subject":"later.riverton.example","expiresOn":"{{Day(91)}}"},
              {"subject":"edge.riverton.example","expiresOn":"{{Day(90)}}"}
            ]}
            """));
        var feed = await CreateComponentAsync(harbor.Id, ComponentInput() with { Document = Doc($$"""{"secrets":[{"name":"svc_harbor_sftp","expiresOn":"{{Day(7)}}"}]}""") });

        var expiring = (await DashboardAsync(new DashboardQuery { Expiring = new(1, 10) })).Expiring;

        Assert.Equal(
            [
                ("old.riverton.example", WatchKind.Certificate, -3, ExpirySeverity.Critical, "Harbor HR"),
                ("svc_harbor_sftp", WatchKind.Secret, 7, ExpirySeverity.Critical, "Payroll export feed"),
                ("harbor.riverton.example", WatchKind.Certificate, 12, ExpirySeverity.Warning, "Harbor HR"),
                ("Renewal date", WatchKind.Date, 30, ExpirySeverity.Warning, "Harbor HR"),
                ("edge.riverton.example", WatchKind.Certificate, 90, ExpirySeverity.Upcoming, "Harbor HR"),
            ],
            expiring.Items.Select(i => (i.Name, i.Kind, i.DaysLeft, i.Severity, i.Record.Name)));
        Assert.Equal(5, expiring.Total);
        var secret = expiring.Items[1];
        Assert.Equal(
            (feed.Id, RecordKind.Component, harbor.Id, "Harbor HR", "A", "secrets", Today.AddDays(7)),
            (secret.Record.Id, secret.Record.Kind, secret.Record.SystemId, secret.Record.SystemName, secret.Record.ClassCode, secret.FieldKey, secret.ExpiresOn));
        Assert.NotNull(secret.ItemId);
    }

    [Theory]
    [InlineData(-400, ExpirySeverity.Critical)]
    [InlineData(0, ExpirySeverity.Critical)]
    [InlineData(7, ExpirySeverity.Critical)]
    [InlineData(8, ExpirySeverity.Warning)]
    [InlineData(30, ExpirySeverity.Warning)]
    [InlineData(31, ExpirySeverity.Upcoming)]
    [InlineData(90, ExpirySeverity.Upcoming)]
    public void Severity_is_critical_within_7_days_or_past_warning_within_30_and_upcoming_after(int daysLeft, ExpirySeverity severity) =>
        Assert.Equal(severity, DashboardService.SeverityOf(daysLeft));

    [Fact]
    public async Task An_expiring_item_names_the_owner_and_the_first_internal_contact_who_isnt_the_owner()
    {
        var harbor = await CreateSystemAsync(SystemInput(valuesJson: $$"""{"supportContacts":[{{Dana}},{{Northwind}},{{Hris}}],"certificates":[{"subject":"harbor","expiresOn":"{{Day(12)}}"}]}""")
            with { OwnerName = "Dana Whitfield", OwnerEmail = "Dana.Whitfield@riverton.example" });
        await CreateComponentAsync(harbor.Id, ComponentInput() with { Document = Doc($$"""{"secrets":[{"name":"svc_harbor_sftp","expiresOn":"{{Day(28)}}"}]}""") });
        var permit = await CreateSystemAsync(SystemInput("Permit Portal", $$"""{"supportContacts":[{{Northwind}}],"certificates":[{"subject":"permit","expiresOn":"{{Day(40)}}"}]}"""));

        var expiring = (await DashboardAsync(new DashboardQuery())).Expiring;

        Assert.Equal(
            [("harbor", "Dana Whitfield", "HRIS Team"), ("svc_harbor_sftp", "Dana Whitfield", "HRIS Team"), ("permit", null, null)],
            expiring.Items.Select(i => (i.Name, i.Owner, i.Contact)));
        Assert.Equal(permit.Id, expiring.Items[2].Record.Id);
    }

    [Fact]
    public async Task Needs_review_lists_records_past_their_review_date_most_overdue_first()
    {
        var permit = await CreateSystemAsync(SystemInput("Permit Portal") with { OwnerName = "Jordan Castillo" });
        Clock.Advance(TimeSpan.FromDays(100));
        var fleetwise = await CreateSystemAsync(SystemInput("Fleetwise Maintenance"));
        var feed = await CreateComponentAsync(fleetwise.Id);
        await CreateSystemAsync(SystemInput("Riverton ERP", classCode: "C"));

        // 200 days after Permit Portal was added: class A's 90 days ran out 110 days ago; Fleetwise's 10 days ago.
        var review = (await DashboardAsync(new DashboardQuery { Review = new(1, 10) }, TestData.Now.AddDays(200))).Review;

        Assert.Equal(
            [("Permit Portal", 110, 200, 90, "Jordan Castillo"), ("Fleetwise Maintenance", 10, 100, 90, null), ("Payroll export feed", 10, 100, 90, null)],
            review.Items.Select(r => (r.Record.Name, r.OverdueDays!.Value, r.AgeDays, r.CycleDays, r.Owner)));
        var row = review.Items[0];
        Assert.Equal((null, Today, Today.AddDays(90), (int?)null), (row.LastReviewedAt, row.CountedFrom, row.NextReviewDue, row.DueInDays));
        Assert.Equal((feed.Id, RecordKind.Component, "Fleetwise Maintenance"), (review.Items[2].Record.Id, review.Items[2].Record.Kind, review.Items[2].Record.SystemName));
        Assert.Equal(permit.Id, row.Record.Id);
    }

    [Fact]
    public async Task A_review_restarts_the_count()
    {
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        Clock.Advance(TimeSpan.FromDays(150));
        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(permit.Id, null)).IsOk);
        }

        var review = (await DashboardAsync(new DashboardQuery { ReviewThresholdDays = 30 }, TestData.Now.AddDays(200))).Review;

        var row = Assert.Single(review.Items);
        Assert.Equal((Today.AddDays(150), 50, 40, (int?)null), (row.CountedFrom, row.AgeDays, row.DueInDays, row.OverdueDays));
        Assert.Equal(TestData.Now.AddDays(150), row.LastReviewedAt);
    }

    [Fact]
    public async Task A_threshold_adds_records_not_reviewed_in_that_many_days_or_more_oldest_first()
    {
        await CreateSystemAsync(SystemInput("Riverton ERP", classCode: "C"));
        Clock.Advance(TimeSpan.FromDays(10));
        await CreateSystemAsync(SystemInput("Active Directory", classCode: "C"));
        Clock.Advance(TimeSpan.FromDays(1));
        await CreateSystemAsync(SystemInput("Grants Tracker", classCode: "B"));
        var at = TestData.Now.AddDays(100);

        var off = (await DashboardAsync(new DashboardQuery(), at)).Review;
        var ninety = (await DashboardAsync(new DashboardQuery { ReviewThresholdDays = 90 }, at)).Review;

        Assert.Empty(off.Items);
        Assert.Equal(0, off.Total);
        Assert.Equal(
            [("Riverton ERP", 100, 365, 265), ("Active Directory", 90, 365, 275)],
            ninety.Items.Select(r => (r.Record.Name, r.AgeDays, r.CycleDays, r.DueInDays!.Value)));
    }

    [Fact]
    public async Task A_component_is_reviewed_on_its_systems_cycle()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP", classCode: "C"));
        await CreateComponentAsync(erp.Id, ComponentInput("Roster file"));

        var review = (await DashboardAsync(new DashboardQuery { ReviewThresholdDays = 1 }, TestData.Now.AddDays(5))).Review;

        Assert.Equal([("Riverton ERP", 365), ("Roster file", 365)], review.Items.Select(r => (r.Record.Name, r.CycleDays)));
    }

    [Fact]
    public async Task Incomplete_lists_every_gap_most_gaps_first()
    {
        var jobs = await AddTemplateJsonAsync("Scheduled Job", TemplateAppliesTo.Component, """
            { "sections": [ { "key": "job", "title": "Job", "order": 40 } ],
              "fields": [ { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "required": true, "order": 10 } ] }
            """);
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP", "{}"));
        var permit = await CreateSystemAsync(SystemInput("Permit Portal", """{"vendorName":"Contoso"}""") with { OwnerEmail = "jordan@riverton.example" });
        var harbor = await CreateSystemAsync(SystemInput("Harbor HR", """{"vendorName":"Northwind"}""") with { OwnerEmail = "dana@riverton.example" });
        var feed = await CreateComponentAsync(harbor.Id, ComponentInput() with { TemplateId = jobs });
        await AddEntryAsync(feed.Id);

        var incomplete = (await DashboardAsync(new DashboardQuery { Incomplete = new(1, 10) })).Incomplete;

        Assert.Equal(
            [
                ("Riverton ERP", "Required vendorName Vendor name; OwnerEmail; Knowledge"),
                ("Payroll export feed", "Required schedule Schedule"),
                ("Permit Portal", "Knowledge"),
            ],
            incomplete.Items.Select(i => (i.Record.Name, string.Join("; ", i.Gaps.Select(g => $"{g.Kind} {g.FieldKey} {g.Label}".Trim())))));
        Assert.Equal(3, incomplete.Total);
        Assert.Equal((erp.Id, permit.Id), (incomplete.Items[0].Record.Id, incomplete.Items[2].Record.Id));
        Assert.Equal(("Harbor HR", RecordKind.Component), (incomplete.Items[1].Record.SystemName, incomplete.Items[1].Record.Kind));
    }

    [Fact]
    public async Task Only_mine_narrows_the_panels_to_records_the_accounts_email_owns_or_supports_ignoring_case()
    {
        await SetEmailAsync(" Dana.Whitfield@RIVERTON.example ");
        var owned = await CreateSystemAsync(SystemInput("Harbor HR", $$"""{"certificates":[{"subject":"harbor","expiresOn":"{{Day(5)}}"}]}""") with { OwnerEmail = "dana.whitfield@riverton.example" });
        var feed = await CreateComponentAsync(owned.Id, ComponentInput() with { Document = Doc($$"""{"secrets":[{"name":"svc_harbor_sftp","expiresOn":"{{Day(6)}}"}]}""") });
        var supported = await CreateSystemAsync(SystemInput("Permit Portal", $$"""{"supportContacts":[{{Dana}}],"certificates":[{"subject":"permit","expiresOn":"{{Day(7)}}"}]}"""));
        await CreateSystemAsync(SystemInput("Keystone Access", $$"""{"supportContacts":[{"name":"Dana Whitfield","email":"dana.whitfield@riverton.example","isInternal":false}],"certificates":[{"subject":"keystone","expiresOn":"{{Day(8)}}"}]}"""));
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP", $$"""{"certificates":[{"subject":"erp","expiresOn":"{{Day(9)}}"}]}"""));
        var sync = await CreateComponentAsync(erp.Id, ComponentInput("Roster sync") with
        {
            Document = Doc($$"""{"supportContacts":[{{Dana}}],"secrets":[{"name":"svc_roster","expiresOn":"{{Day(10)}}"}]}"""),
        });

        var mine = await DashboardAsync(new DashboardQuery { Mine = true, ReviewThresholdDays = 1, Expiring = new(1, 10), Review = new(1, 10), Incomplete = new(1, 10) }, TestData.Now.AddDays(2));
        var everything = await DashboardAsync(new DashboardQuery { ReviewThresholdDays = 1 }, TestData.Now.AddDays(2));

        // Harbor HR and Permit Portal, and Riverton ERP for its Roster sync.
        Assert.Equal((true, "dana.whitfield@riverton.example", 3), (mine.Mine, mine.Email, mine.Systems));
        Assert.Equal((false, "dana.whitfield@riverton.example", 4), (everything.Mine, everything.Email, everything.Systems));
        Assert.Equal(["harbor", "svc_harbor_sftp", "permit", "svc_roster"], mine.Expiring.Items.Select(i => i.Name));
        Assert.Equal(
            new[] { owned.Id, feed.Id, supported.Id, sync.Id }.Order(),
            mine.Review.Items.Select(r => r.Record.Id).Order());
        Assert.Equal(new[] { owned.Id, supported.Id }.Order(), mine.Incomplete.Items.Select(i => i.Record.Id).Order());
        Assert.Equal(6, everything.Expiring.Total);
    }

    [Fact]
    public async Task An_account_without_an_email_gets_everything_and_is_told_so()
    {
        await SetEmailAsync(null);
        await CreateSystemAsync(SystemInput(valuesJson: $$"""{"certificates":[{"subject":"harbor","expiresOn":"{{Day(5)}}"}]}""") with { OwnerEmail = "dana@riverton.example" });

        var dashboard = await DashboardAsync(new DashboardQuery { Mine = true });

        Assert.Equal((false, null, 1, 1), (dashboard.Mine, dashboard.Email, dashboard.Systems, dashboard.Expiring.Total));
    }

    [Fact]
    public async Task Archived_records_are_left_out_of_every_panel()
    {
        await SetEmailAsync("dana@riverton.example");
        var harbor = await CreateSystemAsync(SystemInput(valuesJson: $$"""{"certificates":[{"subject":"harbor","expiresOn":"{{Day(5)}}"}]}""") with { OwnerEmail = "dana@riverton.example" });
        await CreateComponentAsync(harbor.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(harbor.Id)).IsOk);
        }

        var dashboard = await DashboardAsync(new DashboardQuery { Mine = true, ReviewThresholdDays = 1 }, TestData.Now.AddDays(400));

        Assert.Equal((0, 0, 0, 0, 0), (dashboard.Systems, dashboard.Expiring.Total, dashboard.Review.Total, dashboard.Incomplete.Total, dashboard.Recent.Total));
    }

    [Fact]
    public async Task A_system_isnt_yours_for_an_archived_component_you_support()
    {
        await SetEmailAsync("dana@riverton.example");
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var sync = await CreateComponentAsync(erp.Id, ComponentInput("Roster sync") with { OwnerEmail = "dana@riverton.example" });
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(sync.Id)).IsOk);
        }

        var dashboard = await DashboardAsync(new DashboardQuery { Mine = true });

        Assert.Equal((true, 0, 0), (dashboard.Mine, dashboard.Systems, dashboard.Incomplete.Total));
    }

    [Fact]
    public async Task Each_panel_pages_on_its_own()
    {
        for (var i = 1; i <= 7; i++)
        {
            await CreateSystemAsync(SystemInput($"System {i}", $$"""{"certificates":[{"subject":"cert{{i}}","expiresOn":"{{Day(i)}}"}]}"""));
            Clock.Advance(TimeSpan.FromMinutes(1));
        }

        var dashboard = await DashboardAsync(new DashboardQuery { Expiring = new(3, 3), Incomplete = new(2, 5), Recent = new(1, 2) });

        Assert.Equal(["cert7"], dashboard.Expiring.Items.Select(i => i.Name));
        Assert.Equal((7, 3, 3), (dashboard.Expiring.Total, dashboard.Expiring.Page, dashboard.Expiring.PageSize));
        Assert.Equal((2, 7), (dashboard.Incomplete.Items.Count, dashboard.Incomplete.Total));
        Assert.Equal(["System 7", "System 6"], dashboard.Recent.Items.Select(r => r.Record.Name));
        Assert.Equal(7, dashboard.Recent.Total);
        Assert.Empty((await DashboardAsync(new DashboardQuery { Expiring = new(4, 3) })).Expiring.Items);
    }

    [Fact]
    public async Task Pages_and_the_threshold_are_checked()
    {
        await using var db = Context();

        var result = await Service(db, Clock).GetAsync(new DashboardQuery
        {
            ReviewThresholdDays = 3651,
            Expiring = new(0, 5),
            Review = new(1, 0),
            Incomplete = new(1, 101),
            Recent = new(-1, 5),
        });

        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Equal(
            ["expiringPage", "reviewPageSize", "incompletePageSize", "recentPage", "reviewThresholdDays"],
            result.Errors.Select(e => e.Path));
    }

    [Fact]
    public async Task Recently_updated_lists_the_records_you_changed_latest_first_with_what_changed()
    {
        var harbor = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        Clock.Advance(TimeSpan.FromMinutes(1));
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(harbor.Id, Edit(harbor) with { Name = "Harbor HR Cloud", Document = Doc("""{"vendorName":"Northwind HR"}""") })).IsOk);
        }

        Clock.Advance(TimeSpan.FromMinutes(1));
        await AddEntryAsync(permit.Id);
        Clock.Advance(TimeSpan.FromMinutes(1));
        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(erp.Id, null)).IsOk);
        }

        // Someone else's change isn't yours.
        Clock.Advance(TimeSpan.FromMinutes(1));
        await using (var db = Database.CreateContext(new Vitals.Data.Audit.AuditInterceptor(new TestUser("Dana Whitfield"), Clock)))
        {
            var stored = await Records(db).GetAsync(harbor.Id);
            Assert.True((await new RecordService(db, Registry, new(Registry), new(Registry), TestServices.ReviewSchedule(db), Clock, new TestUser("Dana Whitfield"))
                .UpdateAsync(harbor.Id, Edit(stored.Value!) with { ShortDescription = "Dana's change" })).IsOk);
        }

        var recent = (await DashboardAsync(new DashboardQuery())).Recent;

        Assert.Equal(
            [("Riverton ERP", "Marked as reviewed"), ("Permit Portal", "Added KB-0001"), ("Harbor HR Cloud", "Changed Identity and Vendor")],
            recent.Items.Select(r => (r.Record.Name, r.Change)));
        Assert.Equal(TestData.Now.AddMinutes(3), recent.Items[0].At);
    }

    [Fact]
    public async Task Exports_and_reveals_arent_changes()
    {
        var harbor = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            foreach (var (action, minutes) in new[] { (AuditAction.Export, 5), (AuditAction.Reveal, 6) })
            {
                db.AuditEvents.Add(new AuditEventEntity
                {
                    At = TestData.Now.AddMinutes(minutes),
                    UserId = User.UserId,
                    UserName = User.DisplayName,
                    EntityType = action == AuditAction.Export ? "System" : "SecretValue",
                    EntityId = harbor.Id.ToString(),
                    RecordId = harbor.Id,
                    Action = action,
                    Changes = "{}",
                });
            }

            await db.SaveChangesAsync();
        }

        var recent = (await DashboardAsync(new DashboardQuery(), TestData.Now.AddHours(1))).Recent;

        var row = Assert.Single(recent.Items);
        Assert.Equal(("Created", TestData.Now), (row.Change, row.At));
    }

    [Fact]
    public async Task Only_mine_leaves_recently_updated_as_it_is()
    {
        await SetEmailAsync("dana@riverton.example");
        await CreateSystemAsync();

        var recent = (await DashboardAsync(new DashboardQuery { Mine = true })).Recent;

        Assert.Equal([("Harbor HR", "Created")], recent.Items.Select(r => (r.Record.Name, r.Change)));
    }

    private static string Day(int days) => Today.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private DashboardService Service(VitalsDbContext db, TimeProvider clock) => new(db, TestServices.ReviewSchedule(db), clock, User);

    private async Task<DashboardResult> DashboardAsync(DashboardQuery query, DateTime? at = null)
    {
        await using var db = Context();
        var result = await Service(db, new FakeTimeProvider(new DateTimeOffset(at ?? Clock.GetUtcNow().UtcDateTime))).GetAsync(query);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    /// <summary>The signed-in account (<see cref="RecordTestBase.User"/>) with this email address.</summary>
    private async Task SetEmailAsync(string? email)
    {
        await using var db = Database.CreateContext();
        db.Users.Add(new VitalsUser("dana") { Id = User.UserId!.Value, DisplayName = "Dana Whitfield", Email = email });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> AddTemplateJsonAsync(string name, TemplateAppliesTo appliesTo, string definition)
    {
        await using var db = Context();
        return await AddTemplateAsync(db, name, appliesTo, definition);
    }

    private async Task AddEntryAsync(Guid recordId)
    {
        await using var db = Context();
        var result = await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(recordId, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" });
        Assert.True(result.IsOk, Describe(result));
    }
}
