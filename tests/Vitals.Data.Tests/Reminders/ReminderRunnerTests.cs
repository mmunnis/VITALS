using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;
using Vitals.Email;

namespace Vitals.Data.Tests.Reminders;

/// <summary>
/// A day's run (sub-project 5 spec 6, "Job"): one digest a person, recorded before it is sent, never twice; failures tried
/// again; a run taken over when its server stops. Today is Saturday, October 3, 2026 (UTC); the sender is a fake.
/// </summary>
public sealed class ReminderRunnerTests : RecordTestBase
{
    private const string Dana = """{"name":"Dana Whitfield","email":"dana.whitfield@riverton.example","isInternal":true}""";
    private const string Hris = """{"name":"HRIS Team","email":"hris@riverton.example","isInternal":true}""";
    private const string Priya = """{"name":"Priya Raman","email":"priya.raman@riverton.example","isInternal":true}""";
    private const string Northwind = """{"name":"Northwind Support Desk","email":"help@northwind.example","isInternal":false}""";

    private static readonly (string Key, string Value)[] On =
    [
        ("Reminders:Enabled", "true"),
        ("Reminders:Smtp:Host", "relay.riverton.example"),
        ("Reminders:Smtp:Port", "25"),
        ("Reminders:Smtp:Security", "None"),
        ("Reminders:SenderAddress", "vitals@riverton.example"),
        ("Reminders:PublicBaseUrl", "https://vitals.riverton.example"),
    ];

    private static readonly SecretProtector Protector = new(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())]));

    private readonly FakeEmailSender _sender = new();

    private static string Day(int days) => Today.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private ReminderRunner Runner(VitalsDbContext db, params (string Key, string Value)[] configuration)
    {
        var settings = new ReminderSettingsService(db, Protector, new ConfigurationBuilder().AddInMemoryCollection((configuration.Length > 0 ? configuration : On).Select(c => new KeyValuePair<string, string?>(c.Key, c.Value))).Build());
        var theme = new ExportThemeService(db, new DatabaseAttachmentStore(db), Clock, User, NullLogger<ExportThemeService>.Instance);
        return new ReminderRunner(db, settings, TestServices.ReviewSchedule(db), theme, _sender, Clock, NullLogger<ReminderRunner>.Instance);
    }

    /// <summary>Claims today's (or the given day's) run as <paramref name="owner"/> and runs it.</summary>
    private async Task<ReminderRunResult?> RunAsync(string owner = "server-1", DateOnly? day = null, CancellationToken cancellationToken = default)
    {
        await using var db = Context();
        var runner = Runner(db);
        var run = await runner.ClaimAsync(day ?? DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime), owner, owner, cancellationToken);
        return run is null ? null : await runner.RunAsync(run, cancellationToken);
    }

    /// <summary>Harbor HR (Dana owns it; HRIS Team and Northwind support it) with a certificate 12 days off; its Payroll export feed (Priya) with a secret 28 days off; Permit Portal (Dana supports it) with one 30 days off.</summary>
    private async Task<(Guid Harbor, Guid Feed, Guid Permit)> EstateAsync()
    {
        var harbor = await CreateSystemAsync(SystemInput(valuesJson: $$"""{"supportContacts":[{{Hris}},{{Northwind}}],"certificates":[{"subject":"harbor.riverton.example (TLS)","expiresOn":"{{Day(12)}}"}]}""")
            with { OwnerName = "Dana Whitfield", OwnerEmail = "Dana.Whitfield@riverton.example" });
        var feed = await CreateComponentAsync(harbor.Id, ComponentInput() with { Document = Doc($$"""{"supportContacts":[{{Priya}}],"secrets":[{"name":"svc_harbor_sftp","expiresOn":"{{Day(28)}}"}]}""") });
        var permit = await CreateSystemAsync(SystemInput("Permit Portal", $$"""{"supportContacts":[{{Dana}},{{Northwind}}],"certificates":[{"subject":"permit.riverton.example","expiresOn":"{{Day(30)}}"}]}"""));
        return (harbor.Id, feed.Id, permit.Id);
    }

    private async Task<List<ReminderDeliveryEntity>> DeliveriesAsync()
    {
        await using var db = Context();
        return await db.ReminderDeliveries.AsNoTracking().OrderBy(d => d.Email).ToListAsync();
    }

    [Fact]
    public async Task Each_person_gets_one_digest_grouped_by_system_and_external_contacts_none()
    {
        await EstateAsync();

        var result = await RunAsync();

        Assert.Equal(new ReminderRunResult(ReminderRunState.Finished, 3, 3, 0, 0, null), result);
        var sent = _sender.Sent.OrderBy(m => m.To.Address).ToList();
        Assert.Equal(["dana.whitfield@riverton.example", "hris@riverton.example", "priya.raman@riverton.example"], sent.Select(m => m.To.Address).Distinct());
        Assert.DoesNotContain(sent, m => m.To.Address.Contains("northwind", StringComparison.Ordinal));
        Assert.Equal(
            [
                "VITALS: 3 things need attention on Harbor HR and Permit Portal",
                "VITALS: 2 things need attention on Harbor HR",
                "VITALS: 1 thing needs attention on Harbor HR",
            ],
            sent.Select(m => m.Subject));
        Assert.Equal(new EmailAddress("vitals@riverton.example", "VITALS"), sent[0].From);
        Assert.Contains("Why you got this: you’re the owner of Harbor HR and an internal support contact on Permit Portal.", sent[0].TextBody.Replace('\n', ' '), StringComparison.Ordinal);
        Assert.Contains("Hello HRIS Team,", sent[1].TextBody, StringComparison.Ordinal);
        Assert.Contains("* Secret: svc_harbor_sftp (Payroll export feed)", sent[2].TextBody, StringComparison.Ordinal);
        Assert.StartsWith("Hello Priya,", sent[2].TextBody.Split('\n')[2], StringComparison.Ordinal);
        Assert.All(await DeliveriesAsync(), d => Assert.Equal((ReminderDeliveryState.Delivered, 1), (d.State, d.Attempts)));
        await using var db = Context();
        Assert.Equal([30, 30, 30], (await db.ReminderItems.ToListAsync()).Select(i => i.SentWindow!.Value));
    }

    [Fact]
    public async Task A_window_s_reminder_goes_once_and_the_next_window_s_when_it_comes()
    {
        await EstateAsync();
        await RunAsync();
        var first = _sender.Sent.Count;

        Clock.Advance(TimeSpan.FromDays(1));
        var nextDay = await RunAsync();
        Clock.Advance(TimeSpan.FromDays(4));
        var sevenDays = await RunAsync();

        Assert.Equal((0, 0), (nextDay!.Digests, nextDay.Delivered));
        Assert.Equal(2, sevenDays!.Digests);
        var harbor = _sender.Sent.Skip(first).Where(m => m.TextBody.Contains("harbor.riverton.example (TLS)", StringComparison.Ordinal)).ToList();
        Assert.Equal(["dana.whitfield@riverton.example", "hris@riverton.example"], harbor.Select(m => m.To.Address).Order());
        Assert.Contains("This is its 7-day reminder.", harbor[0].TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_day_s_run_is_claimed_once_and_taken_over_only_when_its_lease_runs_out()
    {
        await using var db = Context();
        var runner = Runner(db);

        var first = await runner.ClaimAsync(Today, "server-1", "vitals-app-01");
        var second = await runner.ClaimAsync(Today, "server-2", "vitals-app-02");
        Clock.Advance(ReminderRunner.LeaseLength);
        var takeover = await runner.ClaimAsync(Today, "server-2", "vitals-app-02");
        var lost = await runner.RunAsync(first!);

        Assert.Null(second);
        Assert.Equal(("server-2", "vitals-app-02", 1), (takeover!.Owner, takeover.Server, takeover.Takeovers));
        Assert.Equal((ReminderRunState.Running, "Another server took the run over."), (lost.State, lost.Problem));
        Assert.Null(await runner.ClaimAsync(Today, "server-3", "vitals-app-03"));
    }

    /// <summary>Starts a run as server-1 and leaves it where the sender holds it for good, as a server that stops; then the lease runs out.</summary>
    private async Task ServerOneStopsAsync(Func<int, bool> stopped)
    {
        var context = Context();
        var runner = Runner(context);
        var run = await runner.ClaimAsync(Today, "server-1", "vitals-app-01");
        _ = Task.Run(() => runner.RunAsync(run!));
        for (var waited = 0; !stopped(_sender.Sent.Count) && waited < 200; waited++)
        {
            await Task.Delay(25);
        }

        Assert.True(stopped(_sender.Sent.Count), "Server 1 didn't get to where it stops.");
        await Task.Delay(100);
        Clock.Advance(ReminderRunner.LeaseLength);
    }

    [Fact]
    public async Task A_server_that_stops_after_the_relay_took_a_digest_never_sends_it_again()
    {
        await EstateAsync();
        _sender.AfterSend = _ => FakeEmailSender.Forever();
        await ServerOneStopsAsync(sent => sent == 1);
        var halfway = await DeliveriesAsync();
        _sender.AfterSend = null;

        var takeover = await RunAsync("server-2");

        Assert.Equal([ReminderDeliveryState.Sending, ReminderDeliveryState.Pending, ReminderDeliveryState.Pending], halfway.Select(d => d.State).OrderBy(s => s == ReminderDeliveryState.Sending ? 0 : 1));
        Assert.Equal((0, 2), (takeover!.Digests, takeover.Delivered));
        Assert.Equal(3, _sender.Sent.Count);
        Assert.Equal(3, _sender.Sent.Select(m => m.To.Address).Distinct().Count());
        var unconfirmed = Assert.Single(await DeliveriesAsync(), d => d.State == ReminderDeliveryState.Unconfirmed);
        Assert.Equal("The server sending it stopped before the relay answered, so it may have arrived. It isn’t sent again.", unconfirmed.Problem);
        await using var db = Context();
        var run = await db.ReminderRuns.SingleAsync();
        Assert.Equal((ReminderRunState.Finished, 1, "server-2", 3, 2), (run.State, run.Takeovers, run.Owner, run.Digests, run.Delivered));
    }

    [Fact]
    public async Task A_server_that_stops_between_recording_and_sending_leaves_each_digest_to_go_once()
    {
        await EstateAsync();
        var held = new TaskCompletionSource();
        _sender.BeforeConnect = () => { held.TrySetResult(); return FakeEmailSender.Forever(); };
        await ServerOneStopsAsync(_ => held.Task.IsCompleted);
        var recorded = await DeliveriesAsync();
        _sender.BeforeConnect = null;

        var takeover = await RunAsync("server-2");
        Clock.Advance(TimeSpan.FromDays(1));
        var nextDay = await RunAsync("server-2");

        Assert.All(recorded, d => Assert.Equal(ReminderDeliveryState.Pending, d.State));
        Assert.Equal((0, 3), (takeover!.Digests, takeover.Delivered));
        Assert.Equal((0, 0), (nextDay!.Digests, nextDay.Delivered));
        Assert.Equal(3, _sender.Sent.Count);
        Assert.Equal(3, _sender.Sent.Select(m => m.To.Address).Distinct().Count());
    }

    [Fact]
    public async Task A_refused_address_is_tried_at_the_next_two_runs_then_given_up()
    {
        await EstateAsync();
        _sender.Refused.Add("hris@riverton.example");

        var first = await RunAsync();
        Clock.Advance(TimeSpan.FromDays(1));
        var second = await RunAsync();
        Clock.Advance(TimeSpan.FromDays(1));
        var third = await RunAsync();
        Clock.Advance(TimeSpan.FromDays(1));
        var fourth = await RunAsync();

        Assert.Equal((3, 2, 1, 0), (first!.Digests, first.Delivered, first.Failed, first.Retried));
        Assert.Equal((0, 0, 1, 1), (second!.Digests, second.Delivered, second.Failed, second.Retried));
        Assert.Equal((1, 1, 0), (third!.Failed, third.Retried, fourth!.Retried));
        var hris = Assert.Single(await DeliveriesAsync(), d => d.Email == "hris@riverton.example");
        Assert.Equal((ReminderDeliveryState.GaveUp, 3, "The relay refused hris@riverton.example: 550 5.1.1 No such mailbox"), (hris.State, hris.Attempts, hris.Problem));
    }

    [Fact]
    public async Task A_digest_whose_items_all_closed_is_withdrawn_rather_than_sent_late()
    {
        await EstateAsync();
        _sender.Refused.Add("hris@riverton.example");
        await RunAsync();
        await using (var db = Context())
        {
            // Both of HRIS Team's dates are renewed before the next run.
            var hris = await db.ReminderDeliveries.SingleAsync(d => d.Email == "hris@riverton.example");
            var records = db.ReminderDeliveryItems.Where(i => i.DeliveryId == hris.Id).Join(db.ReminderItems, i => i.ReminderId, r => r.Id, (i, r) => r.RecordId);
            await db.ExpiryWatches.Where(w => records.Contains(w.RecordId)).ExecuteUpdateAsync(s => s.SetProperty(w => w.ExpiresOn, Today.AddDays(400)));
        }

        _sender.Refused.Clear();
        Clock.Advance(TimeSpan.FromDays(1));
        var next = await RunAsync();

        Assert.Equal((0, 0), (next!.Retried, next.Delivered));
        var withdrawn = Assert.Single(await DeliveriesAsync(), d => d.Email == "hris@riverton.example");
        Assert.Equal((ReminderDeliveryState.Withdrawn, 1, "Not sent again: everything in it closed or was acknowledged before it could be tried again."), (withdrawn.State, withdrawn.Attempts, withdrawn.Problem));
        Assert.DoesNotContain(_sender.Sent, m => m.To.Address == "hris@riverton.example");
    }

    [Fact]
    public async Task A_digest_held_back_by_a_relay_problem_goes_into_the_person_s_next_digest()
    {
        await EstateAsync();
        _sender.Down = FakeEmailSender.Unreachable();
        await RunAsync();
        _sender.Down = null;

        // Five days on, Harbor HR's certificate reaches its 7-day window: Dana and HRIS Team have a new reminder.
        Clock.Advance(TimeSpan.FromDays(5));
        var next = await RunAsync();

        Assert.Equal((2, 3, 1), (next!.Digests, next.Delivered, next.Retried));
        var deliveries = await DeliveriesAsync();
        Assert.Equal(2, deliveries.Count(d => d.State == ReminderDeliveryState.Withdrawn && d.Problem == "Not sent on its own: its reminders still open went in the person’s next digest."));
        var dana = Assert.Single(_sender.Sent, m => m.To.Address == "dana.whitfield@riverton.example");
        Assert.Equal("VITALS: 3 things need attention on Harbor HR and Permit Portal", dana.Subject);
        Assert.Contains("This is its 7-day reminder.", dana.TextBody, StringComparison.Ordinal);
        Assert.Single(_sender.Sent, m => m.To.Address == "priya.raman@riverton.example");
    }

    [Fact]
    public async Task A_run_s_lease_is_kept_while_its_server_renews_it()
    {
        await using var db = Context();
        var runner = Runner(db);
        var run = await runner.ClaimAsync(Today, "server-1", "vitals-app-01");

        Clock.Advance(TimeSpan.FromMinutes(4));
        var renewed = await ReminderRunner.RenewLeaseAsync(db, run!, Clock.GetUtcNow().UtcDateTime + ReminderRunner.LeaseLength);
        Clock.Advance(TimeSpan.FromMinutes(4));
        var held = await runner.ClaimAsync(Today, "server-2", "vitals-app-02");
        Clock.Advance(TimeSpan.FromMinutes(2));
        var taken = await runner.ClaimAsync(Today, "server-2", "vitals-app-02");

        Assert.True(renewed);
        Assert.Null(held);
        Assert.Equal("server-2", taken!.Owner);
        Assert.False(await ReminderRunner.RenewLeaseAsync(db, run!, Clock.GetUtcNow().UtcDateTime + ReminderRunner.LeaseLength));
    }

    [Fact]
    public async Task A_digest_is_dated_with_the_server_s_own_day()
    {
        await EstateAsync();
        Clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Riverton +10", TimeSpan.FromHours(10), "Riverton +10", "Riverton +10"));

        await RunAsync();

        Assert.All(_sender.Sent, m => Assert.StartsWith("VITALS reminders · Sunday, October 4, 2026", m.TextBody, StringComparison.Ordinal));
        Assert.Contains("Expires Thursday, October 15, 2026.", _sender.Sent.First(m => m.To.Address == "hris@riverton.example").TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_relay_that_cant_be_reached_holds_every_digest_for_the_next_run()
    {
        await EstateAsync();
        _sender.Down = FakeEmailSender.Unreachable();

        var down = await RunAsync();
        var held = await DeliveriesAsync();
        _sender.Down = null;
        Clock.Advance(TimeSpan.FromDays(1));
        var up = await RunAsync();

        Assert.Equal((ReminderRunState.Finished, 3, 0, 3, "Couldn’t reach relay.riverton.example on port 25: Connection timed out"), (down!.State, down.Digests, down.Delivered, down.Failed, down.Problem));
        Assert.All(held, d => Assert.Equal((ReminderDeliveryState.Pending, 0, down.Problem), (d.State, d.Attempts, d.Problem)));
        Assert.Equal((0, 3, 3), (up!.Digests, up.Delivered, up.Retried));
        Assert.All(await DeliveriesAsync(), d => Assert.Equal(ReminderDeliveryState.Delivered, d.State));
    }

    [Fact]
    public async Task Without_what_sending_needs_the_run_records_and_sends_nothing()
    {
        await EstateAsync();
        await using var db = Context();
        var runner = Runner(db, ("Reminders:Enabled", "true"));
        var run = await runner.ClaimAsync(Today, "server-1", "server-1");

        var result = await runner.RunAsync(run!);

        Assert.Equal((ReminderRunState.Finished, 3, 0), (result.State, result.Digests, result.Delivered));
        Assert.StartsWith("Nothing was sent: smtp.host: Needed before reminders can be turned on.", result.Problem, StringComparison.Ordinal);
        Assert.Empty(_sender.Sent);
        Assert.All(await DeliveriesAsync(), d => Assert.Equal(ReminderDeliveryState.Pending, d.State));
    }

    [Fact]
    public async Task The_run_recomputes_review_dates_first_and_reminds_about_overdue_reviews()
    {
        var harbor = await CreateSystemAsync(SystemInput() with { OwnerName = "Dana Whitfield", OwnerEmail = "dana.whitfield@riverton.example" });
        await using (var db = Context())
        {
            await db.Records.Where(r => r.Id == harbor.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAt, TestData.Now.AddDays(-200)).SetProperty(r => r.NextReviewDue, Today.AddDays(30)));
        }

        var result = await RunAsync();

        Assert.Equal(1, result!.Delivered);
        var text = Assert.Single(_sender.Sent).TextBody;
        Assert.Contains("* Review overdue: Harbor HR needs its review", text, StringComparison.Ordinal);
        Assert.Contains("Class A systems are", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_date_that_changed_closes_its_item_as_renewed_at_the_next_run()
    {
        await EstateAsync();
        await RunAsync();
        await using (var db = Context())
        {
            var item = await db.ReminderItems.SingleAsync(i => i.Name == "permit.riverton.example");
            var permit = await db.Records.SingleAsync(r => r.Id == item.RecordId);
            permit.Document = permit.Document.Replace(Day(30), Day(400), StringComparison.Ordinal);
            await db.ExpiryWatches.Where(w => w.RecordId == permit.Id).ExecuteUpdateAsync(s => s.SetProperty(w => w.ExpiresOn, Today.AddDays(400)));
            await db.SaveChangesAsync();
        }

        Clock.Advance(TimeSpan.FromDays(1));
        await RunAsync();

        await using var read = Context();
        var closed = await read.ReminderItems.SingleAsync(i => i.Name == "permit.riverton.example");
        Assert.Equal((null, ReminderClosedReason.Renewed, Today.AddDays(400)), (closed.OpenKey, closed.ClosedReason, closed.ChangedTo));
    }

    [Fact]
    public async Task Digests_and_runs_older_than_a_year_are_removed()
    {
        await EstateAsync();
        await RunAsync();

        Clock.Advance(TimeSpan.FromDays(366));
        await RunAsync();

        await using var db = Context();
        Assert.DoesNotContain(await db.ReminderDeliveries.ToListAsync(), d => d.CreatedAt < Clock.GetUtcNow().UtcDateTime.AddDays(-365));
        Assert.Equal([Today.AddDays(366)], await db.ReminderRuns.Select(r => r.Day).ToListAsync());
        Assert.Equal((3, 3), (await db.ReminderItems.CountAsync(i => i.Subject == ReminderSubject.Expiry), await db.ReminderItems.CountAsync(i => i.Subject == ReminderSubject.Review)));
    }

    [Fact]
    public async Task A_preview_is_the_digest_the_next_run_would_send_the_person_and_sends_and_records_nothing()
    {
        await EstateAsync();
        ReminderPreview preview;
        await using (var db = Context())
        {
            preview = await Runner(db).PreviewAsync(" Dana.Whitfield@Riverton.example ", "Dana Whitfield");
        }

        await using (var db = Context())
        {
            Assert.Equal((0, 0, 0), (await db.ReminderItems.CountAsync(), await db.ReminderDeliveries.CountAsync(), await db.ReminderRuns.CountAsync()));
        }

        Assert.Empty(_sender.Sent);
        Assert.Empty(_sender.Relays);
        Assert.False(preview.IsExample);

        await RunAsync();
        var sent = _sender.Sent.Single(m => m.To.Address == "dana.whitfield@riverton.example");
        static string WithoutIds(string text) => System.Text.RegularExpressions.Regex.Replace(text, "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", "{id}");
        Assert.Equal(sent.Subject, preview.Email.Subject);
        Assert.Equal(WithoutIds(sent.TextBody), WithoutIds(preview.Email.Text));
        Assert.Equal(WithoutIds(sent.HtmlBody), WithoutIds(preview.Email.Html));
    }

    [Fact]
    public async Task With_nothing_due_for_the_person_the_preview_is_an_example_in_the_settings_in_force()
    {
        await EstateAsync();
        await RunAsync();
        var sent = _sender.Sent.Count;
        await using var db = Context();

        var afterTheRun = await Runner(db).PreviewAsync("dana.whitfield@riverton.example", "Dana Whitfield");
        var noAddress = await Runner(db, [.. On, ("Reminders:Windows", "60,14"), ("Reminders:OverdueRepeatDays", "5")]).PreviewAsync(null, "Marcus Lee");

        Assert.True(afterTheRun.IsExample);
        Assert.True(noAddress.IsExample);
        Assert.Equal("VITALS: 3 things need attention on Harbor HR and Permit Portal", noAddress.Email.Subject);
        var text = System.Text.RegularExpressions.Regex.Replace(noAddress.Email.Text, "\n +", " ");
        Assert.StartsWith("VITALS reminders · Saturday, October 3, 2026", text, StringComparison.Ordinal);
        Assert.Contains("Hello Marcus,", text, StringComparison.Ordinal);
        Assert.Contains("* Certificate: harbor.riverton.example (TLS)", text, StringComparison.Ordinal);
        Assert.Contains("This is its 14-day reminder. The next is on the day it", text, StringComparison.Ordinal);
        Assert.Contains("* Secret: svc_harbor_sftp (Payroll export feed)", text, StringComparison.Ordinal);
        Assert.Contains("This is its 60-day reminder. The next is at 14 days", text, StringComparison.Ordinal);
        Assert.Contains("* Review overdue: Permit Portal needs its review", text, StringComparison.Ordinal);
        Assert.Contains("This repeats every 5 days until someone marks Permit Portal", text, StringComparison.Ordinal);
        Assert.Contains("https://vitals.riverton.example/systems/", text, StringComparison.Ordinal);
        Assert.Equal(sent, _sender.Sent.Count);
        Assert.Empty(await db.ReminderDeliveries.Where(d => d.Email == "marcus.lee@riverton.example").ToListAsync());

        // Without a public address yet, links start with a stand-in, never an empty link.
        var noPublicAddress = await Runner(db, ("Reminders:Enabled", "false")).PreviewAsync(null, "Marcus Lee");
        Assert.Contains("Open record: https://vitals.example.org/systems/", noPublicAddress.Email.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"\"", noPublicAddress.Email.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Marcus Lee", "Marcus")]
    [InlineData("HRIS Team", "HRIS Team")]
    [InlineData("Northwind Support Desk", "Northwind Support Desk")]
    [InlineData("Priya", "Priya")]
    [InlineData(" ", null)]
    public void A_person_is_greeted_by_their_first_name_and_a_team_by_its_name(string name, string? greeting)
    {
        Assert.Equal(greeting, ReminderRunner.GreetingName(name));
    }
}
