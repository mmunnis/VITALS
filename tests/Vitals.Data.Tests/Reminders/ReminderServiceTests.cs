using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Reminders;

/// <summary>
/// Acknowledging, closing, and a record's reminders (sub-project 5 spec 3 "5b"). Today is Saturday, October 3, 2026
/// (UTC); reminders go through a fake sender.
/// </summary>
public sealed class ReminderServiceTests : RecordTestBase
{
    private const string Hris = """{"name":"HRIS Team","email":"hris@riverton.example","isInternal":true}""";
    private const string Priya = """{"name":"Priya Raman","email":"priya.raman@riverton.example","isInternal":true}""";
    private const string Northwind = """{"name":"Northwind Support Desk","email":"help@northwind.example","isInternal":false}""";

    private static readonly SecretProtector Protector = new(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())]));

    private static readonly IConfiguration On = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Reminders:Enabled"] = "true",
        ["Reminders:Smtp:Host"] = "relay.riverton.example",
        ["Reminders:Smtp:Security"] = "None",
        ["Reminders:SenderAddress"] = "vitals@riverton.example",
        ["Reminders:PublicBaseUrl"] = "https://vitals.riverton.example",
    }).Build();

    private readonly FakeEmailSender _sender = new();

    private static string Day(int days) => Today.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private ReminderService Service(VitalsDbContext db) => new(db, new ReminderSettingsService(db, Protector, On), Clock, User);

    private async Task RunAsync()
    {
        await using var db = Context();
        var runner = new ReminderRunner(db, new ReminderSettingsService(db, Protector, On), TestServices.ReviewSchedule(db), new ExportThemeService(db, new DatabaseAttachmentStore(db), Clock, User, NullLogger<ExportThemeService>.Instance), _sender, Clock, NullLogger<ReminderRunner>.Instance);
        var run = await runner.ClaimAsync(DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime), "server-1", "server-1");
        await runner.RunAsync(run!);
    }

    private async Task<OperationResult<ReminderView>> AcknowledgeAsync(Guid recordId, ReminderSubject subject, string? fieldKey, Guid? itemId, DateOnly dueOn, string? note = "Renewal requested through the PKI form, RITM0041877.")
    {
        await using var db = Context();
        return await Service(db).AcknowledgeAsync(new AcknowledgeInput(recordId, subject, fieldKey, itemId, dueOn, note));
    }

    private async Task<RecordReminders> RemindersAsync(Guid recordId)
    {
        await using var db = Context();
        return (await Service(db).ForRecordAsync(recordId)).Value!;
    }

    /// <summary>Harbor HR (owned by Dana, supported by HRIS Team and Northwind) with a certificate 12 days off, and its Payroll export feed (Priya).</summary>
    private async Task<(RecordDetails Harbor, RecordDetails Feed, Guid Certificate)> HarborAsync()
    {
        var certificate = Guid.CreateVersion7();
        var harbor = await CreateSystemAsync(SystemInput(valuesJson: $$"""{"supportContacts":[{{Hris}},{{Northwind}}],"certificates":[{"id":"{{certificate}}","subject":"harbor.riverton.example (TLS)","expiresOn":"{{Day(12)}}"}]}""")
            with { OwnerName = "Dana Whitfield", OwnerEmail = "dana.whitfield@riverton.example" });
        var feed = await CreateComponentAsync(harbor.Id, ComponentInput() with { Document = Doc($$"""{"supportContacts":[{{Priya}}],"secrets":[{"name":"svc_harbor_sftp","expiresOn":"{{Day(28)}}"}]}""") });
        return (harbor, feed, certificate);
    }

    [Fact]
    public async Task Acknowledging_a_date_opens_its_reminder_quiets_it_until_the_next_window_and_is_audited()
    {
        var (harbor, _, certificate) = await HarborAsync();

        var result = await AcknowledgeAsync(harbor.Id, ReminderSubject.Expiry, "certificates", certificate, Today.AddDays(12), "  Renewal requested.  ");

        Assert.True(result.IsOk, Describe(result));
        var view = result.Value!;
        Assert.Equal((ReminderState.Acknowledged, 30, new NextReminder(7, Today.AddDays(5))), (view.State, view.Window, view.Next));
        var acknowledged = Assert.Single(view.Events);
        Assert.Equal((ReminderEventKind.Acknowledged, "Michael Munnis", "Renewal requested.", Today.AddDays(5), 30), (acknowledged.Kind, acknowledged.By, acknowledged.Note, acknowledged.QuietUntil, acknowledged.Window));
        var audit = Assert.Single(await AuditEventsAsync(), e => e.EntityType == AuditEntityTypes.ReminderAcknowledgement);
        Assert.Equal((AuditAction.Create, harbor.Id), (audit.Action, audit.RecordId));
        Assert.Contains("Renewal requested.", audit.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_acknowledged_date_is_not_reminded_until_its_next_window_then_speaks_up_again()
    {
        var (harbor, _, certificate) = await HarborAsync();
        await AcknowledgeAsync(harbor.Id, ReminderSubject.Expiry, "certificates", certificate, Today.AddDays(12));

        await RunAsync();
        var quiet = _sender.Sent.Where(m => m.TextBody.Contains("harbor.riverton.example", StringComparison.Ordinal)).ToList();
        Clock.Advance(TimeSpan.FromDays(5));
        var again = (await RemindersAsync(harbor.Id)).Items.Single(i => i.Kind == WatchKind.Certificate);
        await RunAsync();

        Assert.Empty(quiet);
        Assert.Equal((ReminderState.Open, 7), (again.State, again.Window));
        Assert.Contains(_sender.Sent, m => m.TextBody.Contains("This is its 7-day reminder.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null, "Say what was done, or what happens next.")]
    [InlineData("   ", "Say what was done, or what happens next.")]
    public async Task An_acknowledgement_needs_a_note(string? note, string message)
    {
        var (harbor, _, certificate) = await HarborAsync();

        var result = await AcknowledgeAsync(harbor.Id, ReminderSubject.Expiry, "certificates", certificate, Today.AddDays(12), note);

        Assert.Equal(new FieldError("note", message), Assert.Single(result.Errors));
        Assert.Equal(new FieldError("note", "Use at most 500 characters of plain text."), Assert.Single((await AcknowledgeAsync(harbor.Id, ReminderSubject.Expiry, "certificates", certificate, Today.AddDays(12), new string('x', 501))).Errors));
    }

    [Fact]
    public async Task Only_a_date_within_its_windows_or_an_overdue_review_can_be_acknowledged()
    {
        var (harbor, _, certificate) = await HarborAsync();

        var changed = await AcknowledgeAsync(harbor.Id, ReminderSubject.Expiry, "certificates", certificate, Today.AddDays(13));
        var review = await AcknowledgeAsync(harbor.Id, ReminderSubject.Review, null, null, harbor.NextReviewDue);
        var missing = await AcknowledgeAsync(Guid.CreateVersion7(), ReminderSubject.Review, null, null, Today);

        Assert.Equal(OperationStatus.Conflict, changed.Status);
        Assert.Equal("This review isn’t overdue any more, so there is nothing to acknowledge.", review.Message);
        Assert.Equal(OperationStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task Renewing_a_date_closes_its_reminder_as_the_person_who_renewed_it()
    {
        var (harbor, _, certificate) = await HarborAsync();
        await RunAsync();

        await using (var db = Context())
        {
            var edit = Edit(harbor) with { Document = Doc(harbor.Document.Values.ToJsonString().Replace(Day(12), Day(400), StringComparison.Ordinal)) };
            Assert.True((await Records(db).UpdateAsync(harbor.Id, edit)).IsOk);
        }

        var reminders = await RemindersAsync(harbor.Id);
        var closed = Assert.Single(reminders.Items, i => i.State == ReminderState.Closed);
        Assert.Equal(new ReminderClosure(ReminderClosedReason.Renewed, TestData.Now, "Michael Munnis", Today.AddDays(400)), closed.Closed);
        Assert.Equal([ReminderEventKind.Sent, ReminderEventKind.Closed], closed.Events.Select(e => e.Kind));
        Assert.Null(closed.Next);
        Assert.Equal(certificate, closed.ItemId);
    }

    [Fact]
    public async Task Marking_a_record_reviewed_closes_its_overdue_review_reminder()
    {
        var (harbor, _, _) = await HarborAsync();
        Clock.Advance(TimeSpan.FromDays(91));
        var due = harbor.NextReviewDue;
        var acknowledged = await AcknowledgeAsync(harbor.Id, ReminderSubject.Review, null, null, due, "Jordan reviews it with the Applications Team on Monday.");

        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(harbor.Id, null)).IsOk);
        }

        Assert.Equal((ReminderState.Acknowledged, new NextReminder(null, Today.AddDays(98))), (acknowledged.Value!.State, acknowledged.Value.Next));
        var closed = Assert.Single((await RemindersAsync(harbor.Id)).Items, i => i.Subject == ReminderSubject.Review);
        Assert.Equal((ReminderState.Closed, ReminderClosedReason.Reviewed, "Michael Munnis"), (closed.State, closed.Closed!.Reason, closed.Closed.By));
    }

    [Fact]
    public async Task A_record_s_reminders_say_who_they_go_to_what_went_and_what_comes_next()
    {
        var (harbor, feed, certificate) = await HarborAsync();
        _sender.Refused.Add("hris@riverton.example");
        await RunAsync();

        var system = await RemindersAsync(harbor.Id);
        var component = await RemindersAsync(feed.Id);

        Assert.Equal((true, new TimeOnly(7, 0), 7, Today), (system.Enabled, system.RunAt, system.OverdueRepeatDays, system.Today));
        Assert.Equal([90, 30, 7], system.Windows);
        Assert.Equal(["Dana Whitfield", "HRIS Team"], system.Recipients.Select(r => r.Name));
        Assert.Equal(["Northwind Support Desk"], system.NeverEmailed.Select(r => r.Name));
        Assert.Equal(["Priya Raman", "Dana Whitfield", "HRIS Team"], component.Recipients.Select(r => r.Name));
        var item = Assert.Single(system.Items);
        Assert.Equal((certificate, ReminderState.Open, 12, 30, new NextReminder(7, Today.AddDays(5))), (item.ItemId, item.State, item.Days, item.Window, item.Next));
        var sent = Assert.Single(item.Events);
        Assert.Equal((ReminderEventKind.Sent, 30, 1), (sent.Kind, sent.Window, sent.Ordinal));
        Assert.Equal(
            [("dana.whitfield@riverton.example", ReminderDeliveryState.Delivered, null), ("hris@riverton.example", ReminderDeliveryState.Failed, "The relay refused hris@riverton.example: 550 5.1.1 No such mailbox")],
            sent.Deliveries!.Select(d => (d.Email, d.State, d.Problem)));
        Assert.Equal([new ComponentReminders(feed.Id, "Payroll export feed", 1)], system.Components);
        Assert.Empty(component.Components);
    }

    [Fact]
    public async Task A_date_or_overdue_review_no_reminder_was_about_yet_can_still_be_acknowledged()
    {
        var (harbor, _, certificate) = await HarborAsync();
        Clock.Advance(TimeSpan.FromDays(91));

        var reminders = await RemindersAsync(harbor.Id);

        Assert.Equal(
            [(null, ReminderSubject.Review, ReminderState.Open, 1), (null, ReminderSubject.Expiry, ReminderState.Open, -79)],
            reminders.Items.Select(i => (i.Id, i.Subject, i.State, i.Days)).OrderBy(i => i.Subject == ReminderSubject.Review ? 0 : 1));
        Assert.Equal(certificate, reminders.Items.Single(i => i.Subject == ReminderSubject.Expiry).ItemId);
    }

    [Fact]
    public async Task The_dashboard_shows_a_row_s_reminder_and_its_acknowledgement_and_acknowledging_isn_t_a_change()
    {
        var (harbor, _, certificate) = await HarborAsync();
        var acknowledged = (await AcknowledgeAsync(harbor.Id, ReminderSubject.Expiry, "certificates", certificate, Today.AddDays(12))).Value!;

        await using var db = Context();
        var dashboard = (await new DashboardService(db, TestServices.ReviewSchedule(db), Clock, User).GetAsync(new DashboardQuery())).Value!;

        var rows = dashboard.Expiring.Items;
        var marked = Assert.Single(rows, r => r.Reminder is not null);
        Assert.Equal(acknowledged.Id, marked.Reminder!.Id);
        Assert.Equal(("Michael Munnis", "Renewal requested through the PKI form, RITM0041877.", Today.AddDays(5)), (marked.Reminder.Acknowledgement!.By, marked.Reminder.Acknowledgement.Note, marked.Reminder.Acknowledgement.QuietUntil));
        Assert.Null(Assert.Single(rows, r => r.Kind == WatchKind.Secret).Reminder);
        Assert.Equal("Created", dashboard.Recent.Items.Single(r => r.Record.Id == harbor.Id).Change);
    }
}
