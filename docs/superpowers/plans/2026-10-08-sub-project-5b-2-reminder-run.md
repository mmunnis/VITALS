# VITALS sub-project 5b, plan 2: the daily run and the reminders' API. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 5b's reminders, running (spec 5 section 3 "5b"; sections 4 to 6 where they apply), on plan 1's email, settings, tables and planner. Each day at the run time, one server of however many there are claims the day's run with a database lease and sends each person one digest, everything recorded before it is sent; a digest that isn't delivered is tried again at the next runs; a server that stops mid-run is taken over without anyone getting a digest twice; a server that was down at the run time runs it when it starts, and a day never has two runs. Editors acknowledge a reminder with a required note, which quiets it until its next window; renewing a date or reviewing the record closes it. Each record's reminders have a history, and Administrators read the log and set reminders up through the API. Plan 3 (`2026-10-08-sub-project-5b-3-reminder-screens.md`) builds the screens on it.

**Architecture:**
- **The run (Task 6):** `Vitals.Data/Reminders/ReminderRunner`: claim (the day's `ReminderRuns` row, a five-minute lease, take-over by a conditional update), plan, record (one transaction), send (Sending, then Delivered, Failed, Gave up, Withdrawn or Unconfirmed), tidy, finish. `FakeEmailSender` for its tests.
- **The job (Task 7):** `Vitals.Data/Reminders/ReminderSchedule` (when a run is due, in the server's time zone; named by its UTC day) and `Vitals.Api/Reminders/ReminderJob`, a hosted service on every server that looks once a minute and renews its lease while it runs.
- **Acknowledging (Task 8):** `Vitals.Data/Reminders/ReminderService` (acknowledge, close on save and on review, a record's reminders) and `ReminderModels`; the dashboard's rows carry their reminder.
- **API (Task 9):** `ReminderEndpoints`: `GET`/`PUT settings/reminders`, `POST settings/reminders/test` (Administrators), `GET records/{id}/reminders` (Readers), `POST reminders/acknowledge` (Editors), `GET reminders` (the log, Administrators); `ReminderLog`; OpenAPI; client types regenerated.

**Tech Stack:** .NET 10, EF Core 10 (SQLite and SQL Server), xUnit, `Microsoft.Extensions.TimeProvider.Testing` (already used), as before. No new package.

**Spec:** spec 5 (`docs/superpowers/specs/2026-10-08-vitals-dashboard-reminders-design.md`) section 3 "5b", and sections 4 to 6. **Plan 1:** `2026-10-08-sub-project-5b-1-email-and-data.md` (Decisions 96 to 100). **Earlier plans:** the multi-server plans (`2026-10-07-multi-server-2-servers.md`: the bulk export's lease and the startup lock).

**Out of scope here:** the screens (plan 3).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The job: a hosted service on every server; each daily run claimed with a database lease, so exactly one server runs it; a crashed run taken over without double-sending (spec 5 sections 3 and 5) | Tasks 6 and 7, Decisions 101 and 102 |
| A schedule: cron-like or a daily time and zone; decide and record (the brief; spec 5's "configurable schedule") | A daily time in the server's time zone (Decision 102) |
| Runs once per scheduled time across servers; missed runs; never twice a day (spec 5 section 6; the brief) | Task 7's tests: two servers on one database, a fake clock |
| One digest per person; a reminder log with dedup, retries and overdue repeats (the brief; spec 5 section 3) | Tasks 5 (plan 1) and 6, Decision 101 |
| SMTP failures recorded per digest and retried at the next run; "Send a test email" reports the relay's error in plain words (spec 5 section 5) | Tasks 6 and 9, Decisions 101 and 104 |
| Acknowledge with a required note, from the dashboard or the record page (after sign-in); quiet until the next window; closed on renew or review; who, when and the note kept and audited (spec 5 section 3; the brief) | Task 8, Decision 103 |
| A record's reminders history: what was sent, to whom, when; acknowledgements with notes (spec 5 section 3) | Task 8 (`ForRecordAsync`), Task 9 (`GET records/{id}/reminders`) |
| The endpoints and their roles: `GET records/{id}/reminders` (Readers), `POST reminders/{id}/acknowledge` (Editors), `GET reminders` (Administrators), `GET`/`PUT settings/reminders` and `POST settings/reminders/test` (Administrators) (spec 5 section 4) | Task 9, Decision 104 (acknowledging is `POST reminders/acknowledge`, keyed by record and date: see there) |
| A log API with filters (the brief) | Task 9: record, person, state, days, paged |
| Tests: roles for every endpoint, acknowledgement auditing, the log filters; the lease (one sender across two hosts on one database), missed runs, never twice a day; SMTP failure and retry (spec 5 section 6) | Tasks 6 to 9 |
| Password redaction end to end: the settings endpoints never return it (the brief) | Task 9's tests |
| An independent review of the plans and code while they were written, with a security lens (the brief) | Done; its findings are folded in (Decision 112, in plan 3) |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 1's (96 to 100). Plan 3 continues with 105 to 112 and records 96 to 112 in `docs/design-log.md`.

101. **A day's run** (Task 6). **Claiming:** a run is the day's `ReminderRuns` row (unique by day): the first server to insert it holds its lease for five minutes; another server takes over only a run whose lease has lapsed, by a conditional update on the lease, so two can't. The lease is renewed inside the transaction that records the digests and, from the job, every minute (`RenewLeaseAsync`); a server that finds its lease lost stops sending. **Recording first:** review dates are brought up to date, the planner runs, and one transaction records the items opened, closed (with why) and moved (conditional updates, so a save meanwhile isn't overwritten), and each person's digest, rendered, with its items marked as sent at their windows; a digest of the person's still waiting (a relay problem held it back) is merged into the new one and marked Withdrawn ("merged"). **Sending:** digests a stopped server left Sending become Unconfirmed ("may have arrived; isn't sent again"); the run connects to the relay before it takes any digest, and when it can't, every waiting digest keeps waiting with the reason and no try counted; each digest is withdrawn when all its items were acknowledged or closed meanwhile, else marked Sending, sent, and marked Delivered, Failed (tried again at the next runs) or Gave up (after three tries); a problem that ends the connection stops the sending, the rest waiting. **Tidying:** digests and runs older than a year are removed (acknowledgements and items stay with their records). The run's counts (digests made, delivered, failed, retried) and problem are kept; a failure is logged and is the run's state, never an exception. *Why:* spec 5 sections 3 and 5; the review (Decision 112) found the lease could lapse during a long run, held-back digests sent beside the next day's, and acknowledged items still sent on a retry.
102. **The schedule and the job** (Task 7). A daily time (`RunAt`, `HH:mm`) in the server's time zone, not a cron expression: one digest a day is the design, and a time is what the sample's settings show. A run is due once today's time has passed and today's run hasn't happened, so a server that was down then runs it when it starts; a day missed altogether isn't made up the next morning (that morning's run sends whatever is due then). It is named by the UTC day of its scheduled time, so servers agree whatever their zones, and a day never has two; a time a clock change skips is taken an hour later. `ReminderJob` runs on every server (registered unless the OpenAPI document is being generated), looks once a minute, and when reminders are on and the run is due, claims and runs it with a heartbeat renewing the lease every minute; a check that fails is logged and tried the next minute. *Why:* spec 5 section 3; the review (Decision 112) asked for the UTC day of the scheduled time rather than the server's local day.
103. **Acknowledging and closing** (Task 8). `POST reminders/acknowledge` names the record, the subject (`expiry` with field key and item id, or `review`) and the due date, and a note (required, trimmed, at most 500 characters). An archived record, a date that changed or is further off than the first window, and a review no longer overdue are conflicts that say so; acknowledging again adds another note. When no reminder went for the date yet (it is in a window, or past), the item opens then (if the run opened it at the same moment, that one is acknowledged). The acknowledgement keeps who, when, the note, the window it was made at and the quiet day: a date is quiet until its next window (after the day itself, until it is renewed), a review for one repeat; the planner then skips it until then. It is audited, and isn't one of "Recently updated by you". A save that changes a date's expiry closes its item as renewed (with the new date), one that removes it as removed, both by the person saving, in the same save; marking a record reviewed closes its review item as reviewed. `ForRecordAsync` gives the record's items (open, acknowledged and closed) with their history (each digest that carried them, to whom and how it went; each acknowledgement), the windows, the run time, whether reminders are on, who the emails go to and who never gets them (external contacts), the dates and overdue review no reminder went for yet (with when the first goes), and a system's components' open counts. The dashboard's expiring and review rows carry their reminder's state (`ReminderMark`). *Why:* spec 5 section 3 "5b".
104. **The endpoints** (Task 9). Roles as spec 5 section 4 has them, each in `EndpointProtectionTests`. `GET settings/reminders` answers the settings (never the password: `passwordSet`), what the configuration sets and its problems, the server's time zone, the Administrator's own address, how reminders stand (the last run, the next, digests waiting and the first of them, the last 30 days), and the version; `PUT` takes them all with `expectedVersion` (409 when someone else saved first). `POST settings/reminders/test` takes the same body (the page's values, saved or not), sends `RenderTest` to the Administrator's own account address only (400 keyed `to` when there is none: it takes no address, so it can't send mail anywhere else), answers `delivered` and the problem in plain words, and logs who sent it through which relay. `POST reminders/acknowledge` differs from the spec's `reminders/{id}/acknowledge`: a date can be acknowledged before any reminder went for it, when there is no id yet, so the request names the record and the date, as the dashboard and the record page know them. `GET reminders` takes `record` and `person` (text in the record's, its system's or the item's name; in the address, name or who acknowledged), `state` (`delivered`, `notDelivered`, `acknowledged`, `closed`), `days` (7, 30, 90 or 365) and the page (1 to 100 a page), and answers the entries newest first with the runs of the days they cover. *Why:* spec 5 section 4; the brief.

## Conventions for every task

- Continue on `feature/5b-reminders`, after plan 1's tasks.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Task 9) does.
- **Never real email:** the run's tests use `FakeEmailSender`; the job's tests and the endpoints' run an SMTP server in the test process on 127.0.0.1 (`FakeSmtpServer`, linked from the Email tests).
- The job's tests use a fake clock; the rest count days from the real UTC date: don't run them across midnight UTC.
- **Counts at the start** (where plan 1 ended): Email 30, Search 112, Export 191, Core 578, Data 874, Api 888 tests; the client 763; Playwright 106.

## File map (created or changed in this plan)

```
src/Vitals.Data/Reminders/ReminderRunner.cs, ReminderSchedule.cs,
  ReminderService.cs, ReminderModels.cs, ReminderLog.cs (new)                the run, the schedule, acknowledging, the log
src/Vitals.Data/Records/RecordService.cs, Reviews/ReviewService.cs            closing on save and on review
src/Vitals.Data/Dashboard/DashboardModels.cs, DashboardService.cs             the rows' reminders
src/Vitals.Data/ServiceCollectionExtensions.cs                                registrations
src/Vitals.Api/Reminders/ReminderJob.cs (new), Program.cs                     the job on every server; the endpoints
src/Vitals.Api/Contracts/ReminderContracts.cs (new), DashboardContracts.cs,
  Endpoints/ReminderEndpoints.cs (new), Http/OpenApiSetup.cs                  the API
client/src/app/api/schema.d.ts, client/src/app/dashboard/testing.ts           regenerated; the test rows' reminder
tests/…                                                                        the tests of each task
```

---

### Task 6: A day's run

Decision 101 (spec 5 section 3: "a crashed run is taken over without double-sending"; "SMTP failures are recorded per digest and retried at the next run"). `ReminderRunner.ClaimAsync` claims the day's run by inserting its row (unique by day) with a five-minute lease, or takes over a run whose lease has lapsed with a conditional update; `RenewLeaseAsync` is the job's heartbeat. `RunAsync` brings review dates up to date, plans, and in one transaction (renewing the lease) records the items opened, closed and moved and each person's digest, as rendered; then sends: digests a stopped server left Sending become Unconfirmed and are never sent again; it connects before it claims any digest, and when the relay can't be reached every digest waits for the next run with the reason; each digest is marked Sending, then Delivered, Failed (tried again at the next runs, three tries in all) or Gave up; one whose items were all acknowledged or closed meanwhile is Withdrawn; one still waiting when the person's next is made is merged into it. Then it removes digests and runs older than a year and finishes the run with its counts. A failure is the run's state and problem, logged, never thrown. The tests use `FakeEmailSender`.

**Files:**
- Create: `src/Vitals.Data/Reminders/ReminderRunner.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Reminders/ReminderRunnerTests.cs`, `tests/Vitals.Data.Tests/Support/FakeEmailSender.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Support/FakeEmailSender.cs`:

~~~~csharp
using System.Collections.Concurrent;
using Vitals.Email;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// A sender that keeps what it is given and never sends anything: addresses in <see cref="Refused"/> are refused (that
/// message only), <see cref="Down"/> makes every connection fail, and <see cref="BeforeConnect"/> and
/// <see cref="AfterSend"/> run before each connection and after each message (a test holds the run there for good, as a
/// server that stops would).
/// </summary>
internal sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public HashSet<string> Refused { get; } = new(StringComparer.OrdinalIgnoreCase);

    public EmailProblem? Down { get; set; }

    public Func<Task>? BeforeConnect { get; set; }

    public Func<EmailMessage, Task>? AfterSend { get; set; }

    /// <summary>A task that never ends: what a server that stopped never comes back from.</summary>
    public static Task Forever() => new TaskCompletionSource().Task;

    public List<SmtpRelay> Relays { get; } = [];

    public async Task<IEmailConnection> ConnectAsync(SmtpRelay relay, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BeforeConnect is { } before)
        {
            await before();
        }

        Relays.Add(relay);
        if (Down is { } problem)
        {
            throw new EmailException(problem);
        }

        return new Connection(this);
    }

    public static EmailProblem Unreachable(string host = "relay.riverton.example") =>
        new(EmailProblemKind.Unreachable, $"Couldn’t reach {host} on port 25", "Nothing answered within 30 seconds.", "Connection timed out");

    private sealed class Connection(FakeEmailSender sender) : IEmailConnection
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sender.Refused.Contains(message.To.Address))
            {
                throw new EmailException(new EmailProblem(EmailProblemKind.Recipient, $"The relay refused {message.To.Address}", "Fix the address.", "550 5.1.1 No such mailbox", EndsConnection: false));
            }

            sender.Sent.Enqueue(message);
            if (sender.AfterSend is { } after)
            {
                await after(message);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
~~~~

Create `tests/Vitals.Data.Tests/Reminders/ReminderRunnerTests.cs`:

~~~~csharp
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
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'ReminderRunResult' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ReminderRunner' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The runner**

Create `src/Vitals.Data/Reminders/ReminderRunner.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Email;

namespace Vitals.Data.Reminders;

/// <summary>What a run did: its state, the digests it recorded, delivered and failed, the earlier ones it tried again, and why it stopped.</summary>
public sealed record ReminderRunResult(ReminderRunState State, int Digests, int Delivered, int Failed, int Retried, string? Problem);

/// <summary>
/// A day's reminder run (sub-project 5 spec 3 "5b"), on whichever server claims it (<see cref="ClaimAsync"/>: the day's
/// row in <c>ReminderRuns</c> is unique, and a run whose lease ran out is taken over). <see cref="RunAsync"/>:
/// <list type="number">
/// <item>recomputes every review date (the design log's backstop);</item>
/// <item>plans (<see cref="ReminderPlanner"/>) from the active records, their dates, contacts and open items, then records
/// everything in one transaction that first renews the lease: the items it opens and closes, each due reminder's window
/// as sent, and one digest a person (<c>ReminderDeliveries</c>, Pending, with its message) before anything is sent, so a
/// run that stops part way never sends a digest twice;</item>
/// <item>sends: a digest is marked Sending before it goes and Delivered or Failed after; Failed ones (and Pending ones a
/// relay problem held back) are tried again at the next runs, up to <see cref="MaxAttempts"/> tries, as the message they
/// were (unless everything in them has closed or been acknowledged since: withdrawn), and a person's digest that hasn't
/// gone when a new one is recorded for them goes into the new one; a digest left Sending by a server that stopped is
/// Unconfirmed and never sent again;</item>
/// <item>removes digests and runs older than <see cref="KeptFor"/>; acknowledgements and items stay with their records.</item>
/// </list>
/// Days for windows and reviews are UTC days, as the dashboard's; a digest is dated with the server's local day. The run's
/// own day (<see cref="ReminderRunEntity.Day"/>) is the UTC day of its scheduled time, which the job works out.
/// </summary>
public sealed class ReminderRunner(
    VitalsDbContext db,
    ReminderSettingsService settings,
    ReviewScheduleService reviewSchedule,
    ExportThemeService theme,
    IEmailSender sender,
    TimeProvider clock,
    ILogger<ReminderRunner> logger)
{
    /// <summary>How long a run's lease lasts unless it is renewed (every phase and every digest renews it).</summary>
    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(5);

    /// <summary>Digests and runs are kept this long (the log's "Kept for a year").</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(365);

    /// <summary>A digest is tried at most this many times, at one run each.</summary>
    public const int MaxAttempts = 3;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Today in the server's time zone: the day a digest is dated.</summary>
    private DateOnly LocalToday => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), clock.LocalTimeZone).DateTime);

    /// <summary>
    /// Claims <paramref name="day"/>'s run for <paramref name="owner"/>: a new run, or one whose lease ran out (taken
    /// over). Null when the day's run is held by another server or already done.
    /// </summary>
    public async Task<ReminderRunEntity?> ClaimAsync(DateOnly day, string owner, string server, CancellationToken cancellationToken = default)
    {
        var now = Now;
        var existing = await db.ReminderRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Day == day, cancellationToken);
        if (existing is null)
        {
            var run = new ReminderRunEntity { Day = day, State = ReminderRunState.Running, Owner = owner, Server = server, StartedAt = now, LeaseUntil = now + LeaseLength };
            db.ReminderRuns.Add(run);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                db.Entry(run).State = EntityState.Detached;
                return run;
            }
            catch (DbUpdateException)
            {
                // Another server claimed the day first.
                db.ChangeTracker.Clear();
                return null;
            }
        }

        if (existing.State != ReminderRunState.Running || existing.LeaseUntil > now)
        {
            return null;
        }

        var taken = await db.ReminderRuns
            .Where(r => r.Id == existing.Id && r.Owner == existing.Owner && r.State == ReminderRunState.Running && r.LeaseUntil <= now)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.Owner, owner).SetProperty(r => r.Server, server).SetProperty(r => r.LeaseUntil, now + LeaseLength).SetProperty(r => r.Takeovers, r => r.Takeovers + 1),
                cancellationToken);
        if (taken == 0)
        {
            return null;
        }

        logger.LogWarning("The reminder run for {Day} was taken over from {Server}, whose lease ran out.", day, existing.Server);
        return await db.ReminderRuns.AsNoTracking().SingleAsync(r => r.Id == existing.Id, cancellationToken);
    }

    /// <summary>Runs a claimed run to its end. Never throws but for the caller's cancellation: a failure is the run's state and problem, and is logged.</summary>
    public async Task<ReminderRunResult> RunAsync(ReminderRunEntity run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        var counts = new Counts();
        try
        {
            if (!await RenewAsync(run, cancellationToken))
            {
                return Lost(run, counts);
            }

            await reviewSchedule.RecomputeAllAsync("the daily reminder run", cancellationToken);
            db.ChangeTracker.Clear();

            if (!await RecordAsync(run, counts, cancellationToken))
            {
                return Lost(run, counts);
            }

            var problem = await SendAsync(run, counts, cancellationToken);
            if (problem is LostLease)
            {
                return Lost(run, counts);
            }

            await TidyAsync(cancellationToken);
            return await FinishAsync(run, ReminderRunState.Finished, counts, problem, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            logger.LogError(ex, "The reminder run for {Day} failed.", run.Day);
            return await FinishAsync(run, ReminderRunState.Failed, counts, "The run stopped on an error; the server’s log has the details. Nothing recorded is lost, and digests not yet sent go at the next run.", CancellationToken.None);
        }
    }

    /// <summary>Plans and records the run, retrying once when someone opened an item meanwhile. False when the lease was lost.</summary>
    private async Task<bool> RecordAsync(ReminderRunEntity run, Counts counts, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await RecordOnceAsync(run, counts, cancellationToken);
            }
            catch (DbUpdateException) when (attempt == 1)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task<bool> RecordOnceAsync(ReminderRunEntity run, Counts counts, CancellationToken cancellationToken)
    {
        counts.Digests = 0;
        var values = (await settings.GetAsync(cancellationToken)).Values;
        var rules = new ReminderRules(values.Windows, values.OverdueRepeatDays);
        var now = Now;
        var today = DateOnly.FromDateTime(now);

        var records = await db.Records.AsNoTracking()
            .Where(r => !r.IsArchived)
            .Select(r => new RecordFacts(
                r.Id,
                r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                r is ComponentRecord,
                r.Name,
                r.NextReviewDue,
                r.LastReviewedAt,
                r.LastReviewedBy,
                r.CreatedAt,
                r is SystemRecord ? ((SystemRecord)r).ClassCode : null))
            .ToListAsync(cancellationToken);
        var active = records.Select(r => r.Id).ToHashSet();
        var watches = (await db.ExpiryWatches.AsNoTracking().ToListAsync(cancellationToken))
            .Where(w => active.Contains(w.RecordId))
            .Select(w => new PlannedWatch(w.RecordId, w.SystemId, w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn))
            .ToList();
        var contacts = (await db.RecordContacts.AsNoTracking().OrderBy(c => c.RecordId).ThenBy(c => c.Position).ToListAsync(cancellationToken))
            .Where(c => active.Contains(c.RecordId))
            .Select(c => new PlannedContact(c.RecordId, c.Role, c.Name, c.Email))
            .ToList();
        var open = await db.ReminderItems.Where(i => i.OpenKey != null).ToListAsync(cancellationToken);
        var plan = ReminderPlanner.Plan(
            today,
            rules,
            [.. records.Select(r => new PlannedRecord(r.Id, r.SystemId, r.Name, r.NextReviewDue))],
            watches,
            contacts,
            [.. open.Select(i => new PlannedItem(i.Id, i.Subject, i.RecordId, i.FieldKey, i.ItemId, i.DueOn, i.SentWindow, i.SentCount, i.LastSentOn, i.AcknowledgedWindow, i.QuietUntil))]);

        var items = open.ToDictionary(i => i.Id);
        foreach (var closed in plan.Closed)
        {
            var item = items[closed.Id];
            (item.OpenKey, item.ClosedAt, item.ClosedReason, item.ChangedTo) = (null, now, closed.Reason, closed.ChangedTo);
        }

        // A moved review takes its new key only while it is still open: a review recorded meanwhile has closed it.
        var moves = new List<(Guid Id, string OldKey, string NewKey)>();
        foreach (var moved in plan.Moved)
        {
            var item = items[moved.Id];
            moves.Add((item.Id, item.OpenKey!, ReminderItemEntity.KeyOf(item.Subject, item.RecordId, item.FieldKey, item.ItemId, moved.DueOn)));
            item.DueOn = moved.DueOn;
        }

        foreach (var opened in plan.Opened)
        {
            var item = new ReminderItemEntity
            {
                Id = opened.Id,
                RecordId = opened.RecordId,
                SystemId = opened.SystemId,
                Subject = opened.Subject,
                FieldKey = opened.FieldKey,
                ItemId = opened.ItemId,
                Kind = opened.Kind,
                Name = Text.Truncate(opened.Name, ColumnLengths.ExpiryWatchName),
                DueOn = opened.DueOn,
                OpenKey = ReminderItemEntity.KeyOf(opened.Subject, opened.RecordId, opened.FieldKey, opened.ItemId, opened.DueOn),
                OpenedAt = now,
            };
            db.ReminderItems.Add(item);
            items[item.Id] = item;
        }

        foreach (var due in plan.Due)
        {
            var item = items[due.ItemId];
            item.SentWindow = due.Window is { } window ? Math.Min(window, item.SentWindow ?? int.MaxValue) : item.SentWindow;
            item.SentCount++;
            item.LastSentOn = today;
        }

        var byId = records.ToDictionary(r => r.Id);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var organization = (await theme.GetAsync(cancellationToken)).Theme.OrganizationName;
        var baseUrl = values.PublicBaseUrl ?? string.Empty;
        var people = plan.Due.SelectMany(d => d.Recipients.Select(r => (Due: d, Recipient: r))).GroupBy(x => x.Recipient.Email, StringComparer.Ordinal).ToList();

        // A person's earlier digest that hasn't gone yet (the relay was away, or refused it) goes into today's: its
        // reminders still open and not quieted join today's, and it is withdrawn, so nobody gets a pile of old digests.
        var emails = people.Select(p => p.Key).ToList();
        var held = await db.ReminderDeliveries.AsNoTracking()
            .Where(d => (d.State == ReminderDeliveryState.Pending || d.State == ReminderDeliveryState.Failed) && emails.Contains(d.Email))
            .Select(d => new { d.Id, d.Email })
            .ToListAsync(cancellationToken);
        var heldIds = held.Select(d => d.Id).ToList();
        var heldItems = (await db.ReminderDeliveryItems.AsNoTracking().Where(i => heldIds.Contains(i.DeliveryId)).ToListAsync(cancellationToken)).ToLookup(i => i.DeliveryId);
        var live = await LiveAsync(heldItems.SelectMany(g => g).Select(i => i.ReminderId), today, cancellationToken);
        var closedNow = plan.Closed.Select(c => c.Id).ToHashSet();
        foreach (var person in people)
        {
            var dues = person.Select(x => x.Due).ToList();
            foreach (var earlier in held.Where(d => d.Email == person.Key).SelectMany(d => heldItems[d.Id]))
            {
                if (live.Contains(earlier.ReminderId) && !closedNow.Contains(earlier.ReminderId) && dues.All(d => d.ItemId != earlier.ReminderId))
                {
                    dues.Add(new DueReminder(earlier.ReminderId, earlier.Window, earlier.Ordinal, [person.First().Recipient]));
                }
            }

            var digest = Digest(LocalToday, today, person.Select(x => x.Recipient.Name).FirstOrDefault(n => n is not null), organization, baseUrl, values.OverdueRepeatDays, rules, cycles, dues, person.Select(x => x.Recipient).ToList(), items, byId);
            var message = DigestRenderer.Render(digest);
            var delivery = new ReminderDeliveryEntity
            {
                RunId = run.Id,
                Email = person.Key,
                Name = person.Select(x => x.Recipient.Name).FirstOrDefault(n => n is not null) is { } name ? Text.Truncate(name, ColumnLengths.Name) : null,
                State = ReminderDeliveryState.Pending,
                CreatedAt = now,
                Subject = Text.Truncate(message.Subject, ColumnLengths.ShortDescription),
                TextBody = message.Text,
                HtmlBody = message.Html,
            };
            db.ReminderDeliveries.Add(delivery);
            db.ReminderDeliveryItems.AddRange(dues.Select(d => new ReminderDeliveryItemEntity { DeliveryId = delivery.Id, ReminderId = d.ItemId, Window = d.Window, Ordinal = d.Ordinal }));
            counts.Digests++;
        }

        // The lease is renewed in the same transaction: a server that took the run over meanwhile makes this record nothing.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var until = Now + LeaseLength;
        var digests = counts.Digests;
        if (await db.ReminderRuns
            .Where(r => r.Id == run.Id && r.Owner == run.Owner && r.State == ReminderRunState.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LeaseUntil, until).SetProperty(r => r.Digests, r => r.Digests + digests), cancellationToken) != 1)
        {
            db.ChangeTracker.Clear();
            counts.Digests = 0;
            return false;
        }

        foreach (var (id, oldKey, newKey) in moves)
        {
            await db.ReminderItems.Where(i => i.Id == id && i.OpenKey == oldKey).ExecuteUpdateAsync(s => s.SetProperty(i => i.OpenKey, newKey), cancellationToken);
        }

        if (heldIds.Count > 0)
        {
            await db.ReminderDeliveries
                .Where(d => heldIds.Contains(d.Id) && (d.State == ReminderDeliveryState.Pending || d.State == ReminderDeliveryState.Failed))
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Withdrawn).SetProperty(d => d.Problem, MergedMessage), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        logger.LogInformation(
            "The reminder run for {Day} opened {Opened} items, closed {Closed} and recorded {Digests} digests for {Reminders} reminders.",
            run.Day,
            plan.Opened.Count,
            plan.Closed.Count,
            counts.Digests,
            plan.Due.Count);
        return true;
    }

    /// <summary>The digest one person gets: their items by system (each system's own first, then its components), and why.</summary>
    private static Digest Digest(
        DateOnly day,
        DateOnly today,
        string? name,
        string? organization,
        string baseUrl,
        int repeatDays,
        ReminderRules rules,
        ReviewCycles cycles,
        IReadOnlyList<DueReminder> dues,
        IReadOnlyList<Recipient> roles,
        IReadOnlyDictionary<Guid, ReminderItemEntity> items,
        IReadOnlyDictionary<Guid, RecordFacts> records)
    {
        var systems = dues
            .Select(d => (Due: d, Item: items[d.ItemId], Record: records[items[d.ItemId].RecordId]))
            .GroupBy(x => records.ContainsKey(x.Record.SystemId) ? x.Record.SystemId : x.Record.Id)
            .Select(g => (System: records[g.Key], Items: g.OrderBy(x => x.Record.IsComponent).ThenBy(x => x.Record.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Item.DueOn).ToList()))
            .OrderBy(g => g.System.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DigestSystem(g.System.Name, g.System.ClassCode, [.. g.Items.Select(x => Item(today, x.Due, x.Item, x.Record, g.System, repeatDays, rules, cycles))]))
            .ToList();
        string Where(Guid id) => records[id].Name;
        return new Digest(
            day,
            GreetingName(name),
            organization,
            baseUrl,
            systems,
            [.. roles.Where(r => r.Role == RecordContactRole.Owner).Select(r => Where(r.FoundOn)).Distinct()],
            [.. roles.Where(r => r.Role == RecordContactRole.Internal).Select(r => Where(r.FoundOn)).Distinct()]);
    }

    private static DigestItem Item(DateOnly today, DueReminder due, ReminderItemEntity item, RecordFacts record, RecordFacts system, int repeatDays, ReminderRules rules, ReviewCycles cycles)
    {
        if (item.Subject == ReminderSubject.Review)
        {
            var own = cycles.ForClass(system.ClassCode);
            return new DigestItem(item.Id, record.Id, record.Name, record.IsComponent, Review: new DigestReview(
                item.DueOn,
                today.DayNumber - item.DueOn.DayNumber,
                record.LastReviewedAt is { } last ? DateOnly.FromDateTime(last) : null,
                record.LastReviewedBy,
                DateOnly.FromDateTime(record.CreatedAt),
                system.ClassCode,
                own ?? cycles.DefaultCycleDays,
                own is not null,
                repeatDays));
        }

        var window = due.Window ?? 0;
        var next = ReminderPlanner.NextWindow(window, rules.Windows);
        var daysLeft = item.DueOn.DayNumber - today.DayNumber;
        var kind = item.Kind switch
        {
            WatchKind.Certificate => DigestExpiryKind.Certificate,
            WatchKind.Secret => DigestExpiryKind.Secret,
            _ => DigestExpiryKind.Date,
        };
        return new DigestItem(item.Id, record.Id, record.Name, record.IsComponent, Expiry: new DigestExpiry(
            kind,
            item.Name,
            item.DueOn,
            daysLeft,
            window,
            daysLeft > 0 ? next : null,
            daysLeft > 0 && next is { } n ? item.DueOn.AddDays(-n) : null));
    }

    /// <summary>"Marcus" for "Marcus Lee"; a team or desk keeps its whole name ("HRIS Team").</summary>
    internal static string? GreetingName(string? name)
    {
        var words = name?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        if (words.Length == 0)
        {
            return null;
        }

        string[] groups = ["team", "desk", "group", "support", "admins", "operations", "ops", "office", "services", "center", "centre"];
        return words.Length == 1 || groups.Contains(words[^1], StringComparer.OrdinalIgnoreCase) ? string.Join(' ', words) : words[0];
    }

    /// <summary>
    /// Sends the digests waiting: this run's, those a relay problem held back, and those that failed before (up to
    /// <see cref="MaxAttempts"/> tries). Returns why sending stopped, or null.
    /// </summary>
    private async Task<string?> SendAsync(ReminderRunEntity run, Counts counts, CancellationToken cancellationToken)
    {
        // Only the run's holder sends, so a digest still Sending was being sent by a server that stopped: it may have
        // gone, and is never sent again.
        var unconfirmed = await db.ReminderDeliveries.Where(d => d.State == ReminderDeliveryState.Sending)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Unconfirmed).SetProperty(d => d.Problem, "The server sending it stopped before the relay answered, so it may have arrived. It isn’t sent again."), cancellationToken);
        if (unconfirmed > 0)
        {
            logger.LogWarning("{Count} reminder digests were left unconfirmed by a server that stopped while sending them; they aren't sent again.", unconfirmed);
        }

        var waiting = await db.ReminderDeliveries.AsNoTracking()
            .Where(d => d.State == ReminderDeliveryState.Pending || (d.State == ReminderDeliveryState.Failed && d.Attempts < MaxAttempts))
            .OrderBy(d => d.CreatedAt)
            .ThenBy(d => d.Email)
            .Select(d => new { d.Id, d.RunId, d.State, d.Attempts, d.Email, d.Name, d.Subject, d.TextBody, d.HtmlBody })
            .ToListAsync(cancellationToken);
        if (waiting.Count == 0)
        {
            return null;
        }

        var sending = await settings.SendingAsync(cancellationToken: cancellationToken);
        if (!sending.IsOk)
        {
            return $"Nothing was sent: {string.Join(" ", sending.Errors.Select(e => $"{e.Path}: {e.Message}"))}";
        }

        IEmailConnection connection;
        try
        {
            connection = await sender.ConnectAsync(sending.Value.Relay, cancellationToken);
        }
        catch (EmailException ex)
        {
            // Not a try at anyone's address: every digest waits for the next run, saying why.
            var line = Text.Truncate(ex.Problem.Line, ColumnLengths.Description);
            var ids = waiting.Select(d => d.Id).ToList();
            await db.ReminderDeliveries.Where(d => ids.Contains(d.Id)).ExecuteUpdateAsync(s => s.SetProperty(d => d.Problem, line), CancellationToken.None);
            counts.Failed += waiting.Count;
            logger.LogWarning("The reminder run for {Day} couldn't send {Count} digests: {Problem}", run.Day, waiting.Count, ex.Problem.Line);
            return ex.Problem.Line;
        }

        await using (connection)
        {
            foreach (var (delivery, index) in waiting.Select((d, i) => (d, i)))
            {
                if (!await RenewAsync(run, cancellationToken))
                {
                    return LostLease;
                }

                // An earlier run's digest whose items have all closed (renewed, reviewed) or been acknowledged since isn't sent late.
                if (delivery.RunId != run.Id
                    && (await LiveAsync(await db.ReminderDeliveryItems.Where(i => i.DeliveryId == delivery.Id).Select(i => i.ReminderId).ToListAsync(cancellationToken), DateOnly.FromDateTime(Now), cancellationToken)).Count == 0)
                {
                    await db.ReminderDeliveries.Where(d => d.Id == delivery.Id && d.State == delivery.State)
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Withdrawn).SetProperty(d => d.Problem, WithdrawnMessage), cancellationToken);
                    continue;
                }

                var claimed = await db.ReminderDeliveries
                    .Where(d => d.Id == delivery.Id && d.State == delivery.State && d.Attempts == delivery.Attempts)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Sending).SetProperty(d => d.Attempts, d => d.Attempts + 1).SetProperty(d => d.LastTriedAt, Now), cancellationToken);
                if (claimed == 0)
                {
                    continue;
                }

                if (delivery.RunId != run.Id)
                {
                    counts.Retried++;
                }

                try
                {
                    await connection.SendAsync(new EmailMessage(sending.Value.Sender, new EmailAddress(delivery.Email, delivery.Name), delivery.Subject, delivery.TextBody, delivery.HtmlBody), cancellationToken);
                    await MarkAsync(delivery.Id, ReminderDeliveryState.Delivered, null);
                    counts.Delivered++;
                }
                catch (EmailException ex)
                {
                    var attempts = delivery.Attempts + 1;
                    await MarkAsync(delivery.Id, attempts >= MaxAttempts ? ReminderDeliveryState.GaveUp : ReminderDeliveryState.Failed, ex.Problem.Line);
                    counts.Failed++;
                    logger.LogWarning("A reminder digest to {Email} was not delivered (try {Attempt} of {Max}): {Problem}", delivery.Email, attempts, MaxAttempts, ex.Problem.Line);
                    if (ex.Problem.EndsConnection)
                    {
                        // The connection dropped: the rest wait for the next run, untried.
                        counts.Failed += waiting.Count - index - 1;
                        return ex.Problem.Line;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Writes the relay's answer; once the relay has answered, the answer is written even when VITALS is stopping. A
    /// digest delivered on a later try keeps the earlier try's problem, so its history can say both.
    /// </summary>
    private async Task MarkAsync(Guid id, ReminderDeliveryState state, string? problem)
    {
        var now = Now;
        if (problem is null)
        {
            await db.ReminderDeliveries.Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.State, state).SetProperty(d => d.DeliveredAt, now), CancellationToken.None);
            return;
        }

        var line = Text.Truncate(problem, ColumnLengths.Description);
        await db.ReminderDeliveries.Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.State, state).SetProperty(d => d.Problem, line), CancellationToken.None);
    }

    /// <summary>Removes digests and runs older than <see cref="KeptFor"/>.</summary>
    private async Task TidyAsync(CancellationToken cancellationToken)
    {
        var before = Now - KeptFor;
        var old = db.ReminderDeliveries.Where(d => d.CreatedAt < before).Select(d => d.Id);
        await db.ReminderDeliveryItems.Where(i => old.Contains(i.DeliveryId)).ExecuteDeleteAsync(cancellationToken);
        await db.ReminderDeliveries.Where(d => d.CreatedAt < before).ExecuteDeleteAsync(cancellationToken);
        var cutoff = DateOnly.FromDateTime(before);
        await db.ReminderRuns.Where(r => r.Day < cutoff && !db.ReminderDeliveries.Any(d => d.RunId == r.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    private Task<bool> RenewAsync(ReminderRunEntity run, CancellationToken cancellationToken) => RenewLeaseAsync(db, run, Now + LeaseLength, cancellationToken);

    /// <summary>
    /// Extends a run's lease to <paramref name="until"/> while <paramref name="run"/>'s owner still holds it: the job calls it
    /// every minute from a context of its own while the run goes on, so a long run (the review recompute, hundreds of
    /// digests) keeps its lease. False when another server took the run over.
    /// </summary>
    public static async Task<bool> RenewLeaseAsync(VitalsDbContext db, ReminderRunEntity run, DateTime until, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(run);
        return await db.ReminderRuns
            .Where(r => r.Id == run.Id && r.Owner == run.Owner && r.State == ReminderRunState.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LeaseUntil, until), cancellationToken) == 1;
    }

    /// <summary>The reminders among these that are open and not quieted by an acknowledgement.</summary>
    private async Task<HashSet<Guid>> LiveAsync(IEnumerable<Guid> reminderIds, DateOnly today, CancellationToken cancellationToken)
    {
        var ids = reminderIds.Distinct().ToList();
        var open = await db.ReminderItems.AsNoTracking().Where(i => ids.Contains(i.Id) && i.OpenKey != null).Select(i => i.Id).ToListAsync(cancellationToken);
        var quiet = (await db.ReminderAcknowledgements.AsNoTracking().Where(a => open.Contains(a.ReminderId)).ToListAsync(cancellationToken))
            .GroupBy(a => a.ReminderId)
            .Where(g => g.OrderByDescending(a => a.At).First().Quiets(today))
            .Select(g => g.Key)
            .ToHashSet();
        return [.. open.Where(id => !quiet.Contains(id))];
    }

    private const string MergedMessage = "Not sent on its own: its reminders still open went in the person’s next digest.";

    private const string WithdrawnMessage = "Not sent again: everything in it closed or was acknowledged before it could be tried again.";

    private async Task<ReminderRunResult> FinishAsync(ReminderRunEntity run, ReminderRunState state, Counts counts, string? problem, CancellationToken cancellationToken)
    {
        var line = problem is null ? null : Text.Truncate(problem, ColumnLengths.Description);
        await db.ReminderRuns
            .Where(r => r.Id == run.Id && r.Owner == run.Owner)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.State, state)
                    .SetProperty(r => r.FinishedAt, Now)
                    .SetProperty(r => r.Delivered, r => r.Delivered + counts.Delivered)
                    .SetProperty(r => r.Failed, r => r.Failed + counts.Failed)
                    .SetProperty(r => r.Retried, r => r.Retried + counts.Retried)
                    .SetProperty(r => r.Problem, line),
                cancellationToken);
        logger.LogInformation(
            "The reminder run for {Day} {State}: {Digests} digests recorded, {Delivered} delivered, {Failed} not delivered, {Retried} tried again. {Problem}",
            run.Day,
            state == ReminderRunState.Finished ? "finished" : "failed",
            counts.Digests,
            counts.Delivered,
            counts.Failed,
            counts.Retried,
            line ?? string.Empty);
        return new ReminderRunResult(state, counts.Digests, counts.Delivered, counts.Failed, counts.Retried, line);
    }

    private ReminderRunResult Lost(ReminderRunEntity run, Counts counts)
    {
        logger.LogWarning("The reminder run for {Day} was taken over by another server; this server stopped it.", run.Day);
        return new ReminderRunResult(ReminderRunState.Running, counts.Digests, counts.Delivered, counts.Failed, counts.Retried, LostLease);
    }

    private const string LostLease = "Another server took the run over.";

    private sealed class Counts
    {
        public int Digests { get; set; }

        public int Delivered { get; set; }

        public int Failed { get; set; }

        public int Retried { get; set; }
    }

    private sealed record RecordFacts(
        Guid Id,
        Guid SystemId,
        bool IsComponent,
        string Name,
        DateOnly NextReviewDue,
        DateTime? LastReviewedAt,
        string? LastReviewedBy,
        DateTime CreatedAt,
        string? ClassCode);
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Users;

namespace Vitals.Data;

~~~~

with:

~~~~csharp
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Users;
using Vitals.Email;

namespace Vitals.Data;

~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<DashboardService>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<ReminderSettingsService>(provider, configuration));
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

with:

~~~~csharp
        services.TryAddScoped<DashboardService>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<ReminderSettingsService>(provider, configuration));
        services.TryAddSingleton<IEmailSender>(_ => new MailKitEmailSender());
        services.TryAddScoped<ReminderRunner>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
Passed!  - Failed:     0, Passed:   894, Skipped:     0, Total:   894
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Reminders/ReminderRunner.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Data.Tests/Reminders/ReminderRunnerTests.cs tests/Vitals.Data.Tests/Support/FakeEmailSender.cs
git commit -q -F - <<'EOF'
feat(data): a day's reminder run: claimed once across servers, review dates first, everything recorded before it is sent, one digest a person, failures tried again, a stopped server's run taken over without sending twice

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 7: The schedule and the job on every server

Decision 102 (spec 5 section 3: "a hosted service on every server. It claims each daily run with a database lease"; "a configurable schedule"). `ReminderSchedule`: the run time in the server's time zone, each day; a run is due once today's time has passed and today's run hasn't happened; it is named by the UTC day of its scheduled time; a time a clock change skips is taken an hour later. `ReminderJob`, a hosted service on every server (not while the OpenAPI document is being generated), looks once a minute: when reminders are on and today's run is due, it claims it and runs it, renewing the lease every minute meanwhile. Its tests run two servers on one SQLite file with a fake clock and the in-process SMTP server: one run a day, one digest a person, made up at start when every server was down at the run time, never twice.

**Files:**
- Create: `src/Vitals.Api/Reminders/ReminderJob.cs`, `src/Vitals.Data/Reminders/ReminderSchedule.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/ReminderJobTests.cs`, `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`, `tests/Vitals.Data.Tests/Reminders/ReminderScheduleTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Reminders/ReminderScheduleTests.cs`:

~~~~csharp
using Vitals.Data.Reminders;

namespace Vitals.Data.Tests.Reminders;

/// <summary>When the daily run is due (sub-project 5 spec 3 "5b"): today's run time in the server's own time zone.</summary>
public sealed class ReminderScheduleTests
{
    private static readonly TimeOnly Seven = new(7, 0);
    private static readonly TimeZoneInfo Central = TimeZoneInfo.CreateCustomTimeZone("Central", TimeSpan.FromHours(-5), "Central", "Central");
    private static readonly TimeZoneInfo Sydney = TimeZoneInfo.CreateCustomTimeZone("Sydney", TimeSpan.FromHours(10), "Sydney", "Sydney");

    private static DateTimeOffset Utc(int day, int hour, int minute = 0) => new(2026, 10, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void A_run_is_due_once_today_s_run_time_has_passed_in_the_server_s_time_zone()
    {
        Assert.Null(ReminderSchedule.Passed(Utc(3, 11, 59), Central, Seven));
        Assert.Equal(Utc(3, 12), ReminderSchedule.Passed(Utc(3, 12), Central, Seven));
        Assert.Equal(Utc(3, 12), ReminderSchedule.Passed(Utc(4, 4, 59), Central, Seven));
        Assert.Null(ReminderSchedule.Passed(Utc(4, 5), Central, Seven));
    }

    [Fact]
    public void A_run_is_named_by_the_utc_day_of_its_scheduled_time_so_servers_in_any_zone_agree()
    {
        var central = ReminderSchedule.Passed(Utc(3, 13), Central, Seven)!.Value;
        var sydney = ReminderSchedule.Passed(Utc(3, 13), Sydney, Seven)!.Value;

        Assert.Equal((new DateOnly(2026, 10, 3), new DateOnly(2026, 10, 2)), (ReminderSchedule.DayOf(central), ReminderSchedule.DayOf(sydney)));
        Assert.Equal(Utc(2, 21), sydney);
    }

    [Fact]
    public void The_next_run_is_today_s_until_it_has_passed_then_tomorrow_s()
    {
        Assert.Equal(Utc(3, 12), ReminderSchedule.Next(Utc(3, 9), Central, Seven));
        Assert.Equal(Utc(4, 12), ReminderSchedule.Next(Utc(3, 12), Central, Seven));
    }

    [Fact]
    public void A_run_time_a_clock_change_skips_is_taken_an_hour_later()
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31),
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 8),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1));
        var zone = TimeZoneInfo.CreateCustomTimeZone("Changes", TimeSpan.FromHours(-6), "Changes", "Changes", "Changes summer", [rule]);

        Assert.Equal(new DateTimeOffset(2026, 3, 8, 3, 30, 0, TimeSpan.FromHours(-5)), ReminderSchedule.Next(new DateTimeOffset(2026, 3, 8, 0, 0, 0, TimeSpan.FromHours(-6)), zone, new TimeOnly(2, 30)));
    }
}
~~~~

In `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`, replace:

~~~~xml
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Api\Vitals.Api.csproj" />
  </ItemGroup>
</Project>
~~~~

with:

~~~~xml
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Api\Vitals.Api.csproj" />
  </ItemGroup>
  <ItemGroup>
    <!-- The fake mail relay the email tests use: reminders never leave the machine in a test. -->
    <Compile Include="..\Vitals.Email.Tests\Support\FakeSmtpServer.cs" Link="Support\FakeSmtpServer.cs" />
  </ItemGroup>
</Project>
~~~~

Create `tests/Vitals.Api.Tests/ReminderJobTests.cs`:

~~~~csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Reminders;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Email.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The daily reminder job end to end (sub-project 5 spec 6, "Job"): every server runs it, one sends; through MailKit to a
/// fake relay on this machine. The clock starts on Saturday, October 3, 2026 at 06:00 UTC, the servers' time zone; the
/// run time is 07:00.
/// </summary>
public sealed class ReminderJobTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IAsyncDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
    private readonly FakeSmtpServer _relay = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 3, 6, 0, 0, TimeSpan.Zero));

    public async ValueTask DisposeAsync()
    {
        await _relay.DisposeAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static string Day(int days) => new DateOnly(2026, 10, 3).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A server on the shared database, with reminders on (unless not) through the fake relay, on the shared clock.</summary>
    private WebApplicationFactory<Program> Server(bool on = true) =>
        factory.With(
                ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False"),
                (DataProtectionSetup.DatabaseKeysInTestsKey, "true"),
                ("Storage:BulkExportsPath", Path.Combine(_folder, $"bulk-{Guid.CreateVersion7():N}")),
                ("Reminders:Enabled", on ? "true" : "false"),
                ("Reminders:Smtp:Host", "127.0.0.1"),
                ("Reminders:Smtp:Port", _relay.Port.ToString(CultureInfo.InvariantCulture)),
                ("Reminders:Smtp:Security", "None"),
                ("Reminders:SenderAddress", "vitals@riverton.example"),
                ("Reminders:PublicBaseUrl", "https://vitals.riverton.example"),
                ("Reminders:RunAt", "07:00"))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock)));

    /// <summary>Harbor HR (Dana owns it) with a renewal 12 days off, and Permit Portal (Jordan) with one 30 days off.</summary>
    private static async Task EstateAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(host);
        foreach (var (name, owner, renewal) in new[] { ("Harbor HR", "dana.whitfield@riverton.example", Day(12)), ("Permit Portal", "jordan.castillo@riverton.example", Day(30)) })
        {
            var body = RecordApi.NewSystem(templates.System, name);
            body["ownerName"] = owner.Split('.')[0];
            body["ownerEmail"] = owner;
            body["values"] = new JsonObject { ["renewalDate"] = renewal, ["vendorName"] = "Northwind" };
            Assert.Equal(HttpStatusCode.Created, (await admin.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);
        }
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    /// <summary>
    /// Waits for the servers' jobs to finish this many runs, moving the clock on a poll at a time meanwhile, so a job that
    /// was between its run and its next minute's wait still wakes.
    /// </summary>
    private async Task<List<ReminderRunEntity>> FinishedRunsAsync(WebApplicationFactory<Program> host, int count)
    {
        for (var tries = 0; tries < 300; tries++)
        {
            var runs = await InScopeAsync(host, db => db.ReminderRuns.AsNoTracking().Where(r => r.State != ReminderRunState.Running).ToListAsync());
            if (runs.Count >= count)
            {
                return runs;
            }

            await Task.Delay(100);
            _clock.Advance(ReminderJob.PollEvery);
        }

        throw new TimeoutException("The reminder run didn't finish in 30 seconds.");
    }

    [Fact]
    public async Task Two_servers_on_one_database_send_each_person_one_digest_once()
    {
        await using var first = Server();
        await using var second = Server();
        await EstateAsync(first);
        _ = second.Services;

        // 07:00: both servers' jobs wake and race for the day's run.
        _clock.Advance(TimeSpan.FromHours(1));
        var runs = await FinishedRunsAsync(first, 1);
        var again = await Task.WhenAll(
            Task.Run(() => first.Services.GetRequiredService<ReminderJob>().RunDueAsync()),
            Task.Run(() => second.Services.GetRequiredService<ReminderJob>().RunDueAsync()));

        var run = Assert.Single(runs);
        Assert.Equal((new DateOnly(2026, 10, 3), ReminderRunState.Finished, 2, 2), (run.Day, run.State, run.Digests, run.Delivered));
        Assert.All(again, Assert.Null);
        Assert.Equal(["dana.whitfield@riverton.example", "jordan.castillo@riverton.example"], _relay.Messages.SelectMany(m => m.Recipients).Order());
        var dana = _relay.Messages.Single(m => m.Recipients[0].StartsWith("dana", StringComparison.Ordinal)).Mime;
        Assert.Equal("VITALS: 1 thing needs attention on Harbor HR", dana.Subject);
        Assert.Equal("vitals@riverton.example", dana.From.Mailboxes.Single().Address);
        Assert.Contains("https://vitals.riverton.example/systems/", dana.TextBody, StringComparison.Ordinal);
        Assert.Contains("?acknowledge=", dana.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_runs_while_reminders_are_off()
    {
        await using var off = Server(on: false);
        await EstateAsync(off);
        _clock.Advance(TimeSpan.FromHours(2));

        var result = await off.Services.GetRequiredService<ReminderJob>().RunDueAsync();

        Assert.Null(result);
        Assert.Empty(await InScopeAsync(off, db => db.ReminderRuns.ToListAsync()));
    }

    [Fact]
    public async Task Nothing_runs_before_the_run_time()
    {
        await using var on = Server();
        await EstateAsync(on);
        _clock.Advance(TimeSpan.FromMinutes(59));

        var result = await on.Services.GetRequiredService<ReminderJob>().RunDueAsync();

        Assert.Null(result);
        Assert.Empty(await InScopeAsync(on, db => db.ReminderRuns.ToListAsync()));
        Assert.Empty(_relay.Messages);
    }

    [Fact]
    public async Task A_server_that_starts_after_the_run_time_runs_the_day_once_and_the_next_day_again()
    {
        _clock.Advance(TimeSpan.FromHours(3));
        await using (var setup = Server(on: false))
        {
            await EstateAsync(setup);
        }

        await using var server = Server();
        _ = server.Services;
        var today = await FinishedRunsAsync(server, 1);
        var again = await server.Services.GetRequiredService<ReminderJob>().RunDueAsync();
        _clock.Advance(TimeSpan.FromDays(1));
        var tomorrow = (await FinishedRunsAsync(server, 2)).Single(r => r.Day == new DateOnly(2026, 10, 4));

        Assert.Equal(2, Assert.Single(today).Delivered);
        Assert.Null(again);
        Assert.Equal((0, 0), (tomorrow.Digests, tomorrow.Delivered));
        Assert.Equal([new DateOnly(2026, 10, 3), new DateOnly(2026, 10, 4)], await InScopeAsync(server, db => db.ReminderRuns.OrderBy(r => r.Day).Select(r => r.Day).ToListAsync()));
        Assert.Equal(2, _relay.Messages.Count);
    }

    [Fact]
    public async Task An_address_the_relay_refuses_is_tried_again_at_the_next_run()
    {
        _relay.RefusedRecipients["jordan.castillo@riverton.example"] = true;
        await using var server = Server();
        await EstateAsync(server);

        _clock.Advance(TimeSpan.FromHours(1));
        await FinishedRunsAsync(server, 1);
        _relay.RefusedRecipients.Clear();
        _clock.Advance(TimeSpan.FromDays(1));
        await FinishedRunsAsync(server, 2);

        var jordan = await InScopeAsync(server, db => db.ReminderDeliveries.SingleAsync(d => d.Email == "jordan.castillo@riverton.example"));
        Assert.Equal((ReminderDeliveryState.Delivered, 2, "The relay refused jordan.castillo@riverton.example: 550 5.1.1 No such mailbox"), (jordan.State, jordan.Attempts, jordan.Problem));
        Assert.Equal(["dana.whitfield@riverton.example", "jordan.castillo@riverton.example"], _relay.Messages.SelectMany(m => m.Recipients));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'ReminderSchedule' does not exist in the current context 
error CS0234: The type or namespace name 'Reminders' does not exist in the namespace 'Vitals.Api' (are you missing an assembly reference?) 
~~~~

- [ ] **Step 3: The schedule, the job and its registration**

Create `src/Vitals.Data/Reminders/ReminderSchedule.cs`:

~~~~csharp
namespace Vitals.Data.Reminders;

/// <summary>
/// When the daily run happens (sub-project 5 spec 3 "5b"): at the run time, in the server's own time zone, each day. A
/// run is due once today's run time has passed and today's run hasn't happened, so a server that was down at the run
/// time runs it when it starts; a day missed altogether isn't made up the next morning (that day's run sends whatever
/// is due by then). A run is named by the UTC day of its scheduled time, so servers agree on it whatever their time
/// zones, and a day never has two.
/// </summary>
public static class ReminderSchedule
{
    /// <summary>Today's scheduled time, as a UTC instant, when it has passed; null before it.</summary>
    public static DateTimeOffset? Passed(DateTimeOffset now, TimeZoneInfo zone, TimeOnly runAt)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var scheduled = Scheduled(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime), zone, runAt);
        return scheduled <= now ? scheduled : null;
    }

    /// <summary>The run's name: the UTC day of its scheduled time.</summary>
    public static DateOnly DayOf(DateTimeOffset scheduled) => DateOnly.FromDateTime(scheduled.UtcDateTime);

    /// <summary>The next scheduled time after <paramref name="now"/> (today's when it hasn't passed, otherwise tomorrow's).</summary>
    public static DateTimeOffset Next(DateTimeOffset now, TimeZoneInfo zone, TimeOnly runAt)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var scheduled = Scheduled(today, zone, runAt);
        return scheduled > now ? scheduled : Scheduled(today.AddDays(1), zone, runAt);
    }

    /// <summary>The instant <paramref name="runAt"/> happens on <paramref name="day"/> in <paramref name="zone"/>; a time a clock change skips is taken an hour later.</summary>
    private static DateTimeOffset Scheduled(DateOnly day, TimeZoneInfo zone, TimeOnly runAt)
    {
        var local = day.ToDateTime(runAt, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
~~~~

Create `src/Vitals.Api/Reminders/ReminderJob.cs`:

~~~~csharp
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;

namespace Vitals.Api.Reminders;

/// <summary>
/// The daily reminder run (sub-project 5 spec 3 "5b"), as a hosted service on every server: at start and then every
/// minute it asks whether today's run is due (<see cref="ReminderSchedule"/>: reminders on, today's run time passed in
/// this server's time zone, and no run for the day yet). The first server to claim the day's run in the database runs it
/// (<see cref="ReminderRunner.ClaimAsync"/>), renewing its lease every minute while it runs; the others find it claimed,
/// and take it over only when its lease runs out (its server stopped). A failure is logged and the next minute asks
/// again; a run never repeats a day.
/// </summary>
public sealed class ReminderJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ReminderJob> logger) : BackgroundService
{
    public static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(1);

    /// <summary>How often a running run's lease is renewed, well inside <see cref="ReminderRunner.LeaseLength"/>.</summary>
    public static readonly TimeSpan RenewEvery = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _running = new(1, 1);

    /// <summary>The name this server claims runs under, as the logs and the run show it.</summary>
    public string Owner { get; } = $"{Environment.MachineName}/{Environment.ProcessId}/{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Whether today's reminder run is due could not be checked; the next minute tries again.");
            }

            try
            {
                await Task.Delay(PollEvery, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Runs today's reminder run when it is due and this server claims it. Its result, or null when there was nothing to run here.</summary>
    public async Task<ReminderRunResult?> RunDueAsync(CancellationToken cancellationToken = default)
    {
        await _running.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var settings = (await scope.ServiceProvider.GetRequiredService<ReminderSettingsService>().GetAsync(cancellationToken)).Values;
            if (!settings.Enabled || ReminderSchedule.Passed(clock.GetUtcNow(), clock.LocalTimeZone, settings.RunAt) is not { } scheduled)
            {
                return null;
            }

            var runner = scope.ServiceProvider.GetRequiredService<ReminderRunner>();
            if (await runner.ClaimAsync(ReminderSchedule.DayOf(scheduled), Owner, Environment.MachineName, cancellationToken) is not { } run)
            {
                return null;
            }

            logger.LogInformation("This server is running the reminders for {Day}.", run.Day);
            using var done = new CancellationTokenSource();
            var renewing = RenewAsync(run, done.Token);
            try
            {
                return await runner.RunAsync(run, cancellationToken);
            }
            finally
            {
                await done.CancelAsync();
                await renewing;
            }
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>Renews the run's lease every <see cref="RenewEvery"/> from a context of its own until the run is done.</summary>
    private async Task RenewAsync(ReminderRunEntity run, CancellationToken done)
    {
        while (!done.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RenewEvery, clock, done);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await ReminderRunner.RenewLeaseAsync(scope.ServiceProvider.GetRequiredService<VitalsDbContext>(), run, clock.GetUtcNow().UtcDateTime + ReminderRunner.LeaseLength, done);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The database is busy for a moment: the lease lasts longer than one renewal.
                logger.LogWarning(ex, "The lease on the reminder run for {Day} could not be renewed; trying again.", run.Day);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Api.Users;
using Vitals.Core;
~~~~

with:

~~~~csharp
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Reminders;
using Vitals.Api.Search;
using Vitals.Api.Users;
using Vitals.Core;
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddScoped<BulkExportQueue>();
builder.Services.AddSingleton<BulkExportFiles>();
builder.Services.AddSingleton<BulkExportWorker>();
if (!BuildTimeDocument.IsGenerating)
{
    builder.Services.AddHostedService(services => services.GetRequiredService<BulkExportWorker>());
    builder.Services.AddHostedService<BulkExportSweeper>();
    builder.Services.AddHostedService<AttachmentMoveService>();
}
~~~~

with:

~~~~csharp
builder.Services.AddScoped<BulkExportQueue>();
builder.Services.AddSingleton<BulkExportFiles>();
builder.Services.AddSingleton<BulkExportWorker>();
builder.Services.AddSingleton<ReminderJob>();
if (!BuildTimeDocument.IsGenerating)
{
    builder.Services.AddHostedService(services => services.GetRequiredService<BulkExportWorker>());
    builder.Services.AddHostedService(services => services.GetRequiredService<ReminderJob>());
    builder.Services.AddHostedService<BulkExportSweeper>();
    builder.Services.AddHostedService<AttachmentMoveService>();
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   893, Skipped:     0, Total:   893
Passed!  - Failed:     0, Passed:   898, Skipped:     0, Total:   898
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Program.cs src/Vitals.Api/Reminders/ReminderJob.cs src/Vitals.Data/Reminders/ReminderSchedule.cs
git add tests/Vitals.Api.Tests/ReminderJobTests.cs tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj tests/Vitals.Data.Tests/Reminders/ReminderScheduleTests.cs
git commit -q -F - <<'EOF'
feat(api): the reminder job on every server: today's run once its time has passed (the server's time zone), claimed by one server, a missed run made up at start; a fake relay end to end

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 8: Acknowledging, closing, and a record's reminders

Decision 103 (spec 5 section 3: "Editors acknowledge an item, from the dashboard or from the record page ... with a required note"; "renewing it closes it"; "Each record: a reminders history"). `ReminderService.AcknowledgeAsync` takes the record, what the reminder is about and its date, and a note (required, at most 500 characters): it opens the item when no reminder went for it yet, keeps who, when, the note and the window, and quiets the item until its next window (a review: for one repeat); the acknowledgement is audited. `CloseForSaveAsync` (called from `RecordService.StoreDocumentAsync`) closes the open items of dates a save renewed or removed, and `CloseForReviewAsync` (from `ReviewService.AddAsync`) the review's, in the same save. `ForRecordAsync` gives a record's reminders with their history (what went to whom, how it went, acknowledgements), who they go to and who never gets them, the dates and overdue review no reminder went for yet, and a system's components' open counts. The dashboard's expiring and review rows gain their reminder (`ReminderMark`), and acknowledgements aren't "Recently updated by you".

**Files:**
- Create: `src/Vitals.Data/Reminders/ReminderModels.cs`, `src/Vitals.Data/Reminders/ReminderService.cs`
- Modify: `src/Vitals.Data/Dashboard/DashboardModels.cs`, `src/Vitals.Data/Dashboard/DashboardService.cs`, `src/Vitals.Data/Records/RecordService.cs`, `src/Vitals.Data/Reviews/ReviewService.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Reminders/ReminderServiceTests.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Reminders/ReminderServiceTests.cs`:

~~~~csharp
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
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
        var settings = scope.ServiceProvider.GetRequiredService<ReminderSettingsService>();

        Assert.Same(settings, scope.ServiceProvider.GetRequiredService<ReminderSettingsService>());
    }

    [Fact]
~~~~

with:

~~~~csharp
        var settings = scope.ServiceProvider.GetRequiredService<ReminderSettingsService>();

        Assert.Same(settings, scope.ServiceProvider.GetRequiredService<ReminderSettingsService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReminderService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReminderRunner>());
    }

    [Fact]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'RecordReminders' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ReminderService' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ReminderView' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: Acknowledging, closing, a record's reminders and the dashboard's marks**

Create `src/Vitals.Data/Reminders/ReminderModels.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Reminders;

/// <summary>Where a reminder stands: open (its next reminder will go), acknowledged (quiet until its next one, or for good), or closed.</summary>
public enum ReminderState
{
    Open,
    Acknowledged,
    Closed,
}

/// <summary>What happened to a reminder: one went (to whom, and how each delivery went), someone acknowledged it, or it closed.</summary>
public enum ReminderEventKind
{
    Sent,
    Acknowledged,
    Closed,
}

/// <summary>One person's copy of a reminder: where it went, how it went (a later try keeps the earlier one's problem), and when.</summary>
public sealed record ReminderDelivery(string Email, string? Name, ReminderDeliveryState State, int Attempts, DateTime? LastTriedAt, DateTime? DeliveredAt, string? Problem);

/// <summary>
/// One line of a reminder's history: a reminder that went (<see cref="Window"/> and <see cref="Ordinal"/>, and its
/// <see cref="Deliveries"/>), an acknowledgement (<see cref="By"/>, <see cref="Note"/>, <see cref="QuietUntil"/>; null
/// there means for good), or its closing (<see cref="By"/> when a person's change closed it).
/// </summary>
public sealed record ReminderEvent(
    DateTime At,
    ReminderEventKind Kind,
    int? Window = null,
    int? Ordinal = null,
    IReadOnlyList<ReminderDelivery>? Deliveries = null,
    string? By = null,
    string? Note = null,
    DateOnly? QuietUntil = null);

/// <summary>How a reminder closed: why, when, by whom (null: the daily run saw it), and a renewed date's new date.</summary>
public sealed record ReminderClosure(ReminderClosedReason Reason, DateTime At, string? By, DateOnly? ChangedTo);

/// <summary>
/// A reminder as a record shows it (sub-project 5 spec 3 "5b"): what it is about, its date and how far off (days left,
/// negative once passed; for a review, days overdue), where it stands, the window it is in (a date's), when its next
/// reminder goes (null once its last has gone, or it closed), how it closed, and its history. <see cref="Id"/> is null
/// for a date or an overdue review that no reminder has been about yet: acknowledging it opens one.
/// </summary>
public sealed record ReminderView(
    Guid? Id,
    ReminderSubject Subject,
    string? FieldKey,
    Guid? ItemId,
    WatchKind? Kind,
    string Name,
    DateOnly DueOn,
    int Days,
    ReminderState State,
    int? Window,
    NextReminder? Next,
    ReminderClosure? Closed,
    IReadOnlyList<ReminderEvent> Events);

/// <summary>Someone a record's reminders go to (its owner or an internal support contact with an address), or an external contact they never go to.</summary>
public sealed record ReminderPerson(string? Name, string? Email, RecordContactRole Role);

/// <summary>A component of a system, and how many of its reminders are open: components keep their own.</summary>
public sealed record ComponentReminders(Guid Id, string Name, int Open);

/// <summary>
/// A record's reminders (sub-project 5 spec 3 "5b"): whether they are on, when they go (the run time in the server's time
/// zone), the windows and the overdue repeat, today (UTC), who they go to and who never gets them, the reminders (those
/// coming and open first, then the closed ones, most recent first), and a system's components.
/// </summary>
public sealed record RecordReminders(
    bool Enabled,
    TimeOnly RunAt,
    string TimeZone,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays,
    DateOnly Today,
    IReadOnlyList<ReminderPerson> Recipients,
    IReadOnlyList<ReminderPerson> NeverEmailed,
    IReadOnlyList<ReminderView> Items,
    IReadOnlyList<ComponentReminders> Components);

/// <summary>What the dashboard shows of a row's reminder: its id, and the acknowledgement that quiets it (null while it is open).</summary>
public sealed record ReminderMark(Guid Id, ReminderAcknowledgement? Acknowledgement);

/// <summary>Who acknowledged a reminder, when, what they wrote, and the day it is quiet until (null: for good, until it closes).</summary>
public sealed record ReminderAcknowledgement(string By, DateTime At, string Note, DateOnly? QuietUntil);

/// <summary>
/// What an Editor acknowledges: the record, and the reminder's subject as the dashboard or the record page has it (a
/// date's field key, item id and date; a review's due date), with the note saying what was done.
/// </summary>
public sealed record AcknowledgeInput(Guid RecordId, ReminderSubject Subject, string? FieldKey, Guid? ItemId, DateOnly DueOn, string? Note);
~~~~

Create `src/Vitals.Data/Reminders/ReminderService.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Reminders;

/// <summary>
/// Acknowledging reminders and reading a record's (sub-project 5 spec 3 "5b").
/// <list type="bullet">
/// <item><b>Acknowledging</b> (<see cref="AcknowledgeAsync"/>): an Editor says what was done; the reminder is quiet until
/// its next window (a date's; none after the day itself) or for a repeat (a review), and the note is kept with who and
/// when, and audited. A date or review no reminder was about yet gets its reminder then.</item>
/// <item><b>Closing:</b> a save that changes or removes a date closes its reminder (<see cref="CloseForSaveAsync"/>), and
/// marking a record reviewed closes its review's (<see cref="CloseForReviewAsync"/>), both in the change's own save, by
/// the person who made it; the daily run closes the rest (archived records, review dates that moved).</item>
/// <item><b>Reading</b> (<see cref="ForRecordAsync"/>): a record's reminders with their history, who they go to, and a
/// system's components.</item>
/// </list>
/// An open reminder is acknowledged while its latest acknowledgement's quiet day is still to come (or it has none: quiet
/// until it closes).
/// </summary>
public sealed class ReminderService(VitalsDbContext db, ReminderSettingsService settings, TimeProvider clock, ICurrentUser user)
{
    public const int MaxNoteLength = 500;

    public const string NoteMissingMessage = "Say what was done, or what happens next.";

    private const string RecordMissingMessage = "This system or component does not exist.";

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    /// <summary>Acknowledges a reminder with a note, opening it first when no reminder was about it yet.</summary>
    public async Task<OperationResult<ReminderView>> AcknowledgeAsync(AcknowledgeInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var note = input.Note?.Trim();
        if (string.IsNullOrEmpty(note))
        {
            return OperationResult<ReminderView>.Invalid("note", NoteMissingMessage);
        }

        if (note.Length > MaxNoteLength || note.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
        {
            return OperationResult<ReminderView>.Invalid("note", $"Use at most {MaxNoteLength} characters of plain text.");
        }

        var record = await db.Records.AsNoTracking()
            .Where(r => r.Id == input.RecordId)
            .Select(r => new { r.Id, r.IsArchived, r.Name, r.NextReviewDue, SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id })
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<ReminderView>.NotFound(RecordMissingMessage);
        }

        if (record.IsArchived)
        {
            return OperationResult<ReminderView>.Conflict("This record is archived, so it has no reminders. Restore it first.");
        }

        var values = (await settings.GetAsync(cancellationToken)).Values;
        var today = Today;
        var key = ReminderItemEntity.KeyOf(input.Subject, record.Id, input.Subject == ReminderSubject.Expiry ? input.FieldKey : null, input.Subject == ReminderSubject.Expiry ? input.ItemId : null, input.DueOn);
        for (var attempt = 1; ; attempt++)
        {
            var item = await db.ReminderItems.SingleOrDefaultAsync(i => i.OpenKey == key, cancellationToken);
            if (item is null)
            {
                if (await NewItemAsync(input, record.SystemId, record.Name, record.NextReviewDue, values.Windows, today, cancellationToken) is not { } created)
                {
                    return OperationResult<ReminderView>.Conflict(input.Subject == ReminderSubject.Expiry
                        ? "There is no reminder for this date: it has changed, or is further off than the first reminder window."
                        : "This review isn’t overdue any more, so there is nothing to acknowledge.");
                }

                item = created;
                db.ReminderItems.Add(item);
            }

            int? window = null;
            DateOnly? quietUntil;
            if (item.Subject == ReminderSubject.Expiry)
            {
                window = ReminderPlanner.WindowOf(item.DueOn.DayNumber - today.DayNumber, values.Windows) ?? 0;
                item.AcknowledgedWindow = Math.Min(window.Value, item.AcknowledgedWindow ?? int.MaxValue);
                quietUntil = ReminderPlanner.ExpiryNext(today, item.DueOn, item.SentWindow, item.AcknowledgedWindow, values.Windows)?.On;
            }
            else
            {
                quietUntil = today.AddDays(values.OverdueRepeatDays);
                item.QuietUntil = quietUntil;
            }

            db.ReminderAcknowledgements.Add(new ReminderAcknowledgementEntity
            {
                ReminderId = item.Id,
                RecordId = item.RecordId,
                At = clock.GetUtcNow().UtcDateTime,
                UserId = user.UserId,
                UserName = UserStamp.Name(user),
                Note = note,
                Window = window,
                QuietUntil = quietUntil,
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException) when (attempt == 1)
            {
                // The daily run opened the same reminder meanwhile: acknowledge that one.
                db.ChangeTracker.Clear();
                continue;
            }

            db.ChangeTracker.Clear();
            var view = (await ForRecordAsync(record.Id, cancellationToken)).Value!.Items.Single(i => i.Id == item.Id);
            return OperationResult<ReminderView>.Ok(view);
        }
    }

    /// <summary>A new reminder for a date the record has now (at or past its first window), or for its overdue review; null when there is none.</summary>
    private async Task<ReminderItemEntity?> NewItemAsync(AcknowledgeInput input, Guid systemId, string recordName, DateOnly nextReviewDue, IReadOnlyList<int> windows, DateOnly today, CancellationToken cancellationToken)
    {
        if (input.Subject == ReminderSubject.Review)
        {
            return nextReviewDue == input.DueOn && nextReviewDue < today
                ? NewItem(input.RecordId, systemId, ReminderSubject.Review, null, null, null, recordName, input.DueOn)
                : null;
        }

        var watch = await db.ExpiryWatches.AsNoTracking()
            .Where(w => w.RecordId == input.RecordId && w.FieldKey == input.FieldKey && w.ItemId == input.ItemId && w.ExpiresOn == input.DueOn)
            .FirstOrDefaultAsync(cancellationToken);
        return watch is not null && ReminderPlanner.WindowOf(watch.ExpiresOn.DayNumber - today.DayNumber, windows) is not null
            ? NewItem(input.RecordId, systemId, ReminderSubject.Expiry, watch.FieldKey, watch.ItemId, watch.Kind, watch.Name, watch.ExpiresOn)
            : null;
    }

    private ReminderItemEntity NewItem(Guid recordId, Guid systemId, ReminderSubject subject, string? fieldKey, Guid? itemId, WatchKind? kind, string name, DateOnly dueOn) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        Subject = subject,
        FieldKey = fieldKey,
        ItemId = itemId,
        Kind = kind,
        Name = Text.Truncate(name, ColumnLengths.ExpiryWatchName),
        DueOn = dueOn,
        OpenKey = ReminderItemEntity.KeyOf(subject, recordId, fieldKey, itemId, dueOn),
        OpenedAt = clock.GetUtcNow().UtcDateTime,
    };

    /// <summary>
    /// Closes the open reminders of a record's dates that a save changed (renewed, with the new date) or removed. Called
    /// from the save, so the closing is written with it.
    /// </summary>
    public static async Task CloseForSaveAsync(VitalsDbContext db, Guid recordId, IReadOnlyList<WatchedDate> dates, string by, DateTime at, CancellationToken cancellationToken)
    {
        var open = await db.ReminderItems.Where(i => i.RecordId == recordId && i.Subject == ReminderSubject.Expiry && i.OpenKey != null).ToListAsync(cancellationToken);
        foreach (var item in open)
        {
            var same = dates.Where(d => d.FieldKey == item.FieldKey && d.ValueId == item.ItemId).ToList();
            if (same.Any(d => d.ExpiresOn == item.DueOn))
            {
                continue;
            }

            (item.OpenKey, item.ClosedAt, item.ClosedBy) = (null, at, by);
            (item.ClosedReason, item.ChangedTo) = same.Count > 0 ? (ReminderClosedReason.Renewed, same.Min(d => d.ExpiresOn)) : (ReminderClosedReason.Removed, (DateOnly?)null);
        }
    }

    /// <summary>Closes a record's open review reminder as reviewed. Called from the review, so the closing is written with it.</summary>
    public static async Task CloseForReviewAsync(VitalsDbContext db, Guid recordId, string by, DateTime at, CancellationToken cancellationToken)
    {
        foreach (var item in await db.ReminderItems.Where(i => i.RecordId == recordId && i.Subject == ReminderSubject.Review && i.OpenKey != null).ToListAsync(cancellationToken))
        {
            (item.OpenKey, item.ClosedAt, item.ClosedBy, item.ClosedReason) = (null, at, by, ReminderClosedReason.Reviewed);
        }
    }

    /// <summary>The open reminders of these records, by their open key, with what the dashboard shows of them.</summary>
    public static async Task<Dictionary<string, ReminderMark>> MarksAsync(VitalsDbContext db, IEnumerable<Guid> recordIds, DateOnly today, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        var items = await db.ReminderItems.AsNoTracking().Where(i => ids.Contains(i.RecordId) && i.OpenKey != null).ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();
        var latest = (await db.ReminderAcknowledgements.AsNoTracking().Where(a => itemIds.Contains(a.ReminderId)).ToListAsync(cancellationToken))
            .GroupBy(a => a.ReminderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.At).First());
        return items.ToDictionary(
            i => i.OpenKey!,
            i => new ReminderMark(i.Id, latest.TryGetValue(i.Id, out var a) && a.Quiets(today) ? new ReminderAcknowledgement(a.UserName, a.At, a.Note, a.QuietUntil) : null));
    }

    /// <summary>A record's reminders, with their history and who they go to.</summary>
    public async Task<OperationResult<RecordReminders>> ForRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        var record = await db.Records.AsNoTracking()
            .Where(r => r.Id == recordId)
            .Select(r => new { r.Id, r.IsArchived, r.Name, r.NextReviewDue, SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id })
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<RecordReminders>.NotFound(RecordMissingMessage);
        }

        var values = (await settings.GetAsync(cancellationToken)).Values;
        var today = Today;
        var places = record.SystemId == record.Id ? [record.Id] : new[] { record.Id, record.SystemId };
        var contacts = (await db.RecordContacts.AsNoTracking().Where(c => places.Contains(c.RecordId)).ToListAsync(cancellationToken))
            .OrderBy(c => c.RecordId == record.Id ? 0 : 1)
            .ThenBy(c => c.Position)
            .ToList();
        var recipients = ReminderPlanner.Recipients(
            contacts.Select(c => new PlannedContact(c.RecordId, c.Role, c.Name, c.Email)).ToLookup(c => c.RecordId),
            new PlannedRecord(record.Id, record.SystemId, record.Name, record.NextReviewDue));
        var never = contacts.Where(c => c.Role == RecordContactRole.External).Select(c => new ReminderPerson(c.Name, c.Email, c.Role)).DistinctBy(p => (p.Name, p.Email)).ToList();

        var items = await db.ReminderItems.AsNoTracking().Where(i => i.RecordId == recordId).ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();
        var acknowledgements = (await db.ReminderAcknowledgements.AsNoTracking().Where(a => itemIds.Contains(a.ReminderId)).ToListAsync(cancellationToken)).ToLookup(a => a.ReminderId);
        var sent = (await (
                from di in db.ReminderDeliveryItems.AsNoTracking()
                join d in db.ReminderDeliveries.AsNoTracking() on di.DeliveryId equals d.Id
                where itemIds.Contains(di.ReminderId)
                select new { di.ReminderId, di.Window, di.Ordinal, d.RunId, d.CreatedAt, d.Email, d.Name, d.State, d.Attempts, d.LastTriedAt, d.DeliveredAt, d.Problem })
            .ToListAsync(cancellationToken))
            .ToLookup(s => s.ReminderId);

        var views = new List<ReminderView>();
        foreach (var item in items)
        {
            var events = new List<ReminderEvent>();
            events.AddRange(sent[item.Id]
                .GroupBy(s => s.RunId)
                .Select(g => new ReminderEvent(
                    g.Min(s => s.CreatedAt),
                    ReminderEventKind.Sent,
                    g.First().Window,
                    g.First().Ordinal,
                    [.. g.OrderBy(s => s.Email, StringComparer.Ordinal).Select(s => new ReminderDelivery(s.Email, s.Name, s.State, s.Attempts, s.LastTriedAt, s.DeliveredAt, s.Problem))])));
            events.AddRange(acknowledgements[item.Id].Select(a => new ReminderEvent(a.At, ReminderEventKind.Acknowledged, a.Window, By: a.UserName, Note: a.Note, QuietUntil: a.QuietUntil)));
            ReminderClosure? closure = null;
            if (item.OpenKey is null && item.ClosedAt is { } closedAt)
            {
                closure = new ReminderClosure(item.ClosedReason ?? ReminderClosedReason.Removed, closedAt, item.ClosedBy, item.ChangedTo);
                events.Add(new ReminderEvent(closedAt, ReminderEventKind.Closed, By: item.ClosedBy));
            }

            var latest = acknowledgements[item.Id].OrderByDescending(a => a.At).FirstOrDefault();
            var state = closure is not null ? ReminderState.Closed : latest is not null && latest.Quiets(today) ? ReminderState.Acknowledged : ReminderState.Open;
            views.Add(View(item.Id, item.Subject, item.FieldKey, item.ItemId, item.Kind, item.Name, item.DueOn, state, item.SentWindow, item.SentCount, item.LastSentOn, item.AcknowledgedWindow, item.QuietUntil, closure, [.. events.OrderBy(e => e.At)], values, today));
        }

        // Dates and an overdue review that no reminder was about yet, so they can be acknowledged too.
        if (!record.IsArchived)
        {
            var open = items.Where(i => i.OpenKey is not null).Select(i => i.OpenKey!).ToHashSet(StringComparer.Ordinal);
            var watches = await db.ExpiryWatches.AsNoTracking().Where(w => w.RecordId == recordId).ToListAsync(cancellationToken);
            foreach (var watch in watches.Where(w => ReminderPlanner.WindowOf(w.ExpiresOn.DayNumber - today.DayNumber, values.Windows) is not null))
            {
                if (open.Add(ReminderItemEntity.KeyOf(ReminderSubject.Expiry, recordId, watch.FieldKey, watch.ItemId, watch.ExpiresOn)))
                {
                    views.Add(View(null, ReminderSubject.Expiry, watch.FieldKey, watch.ItemId, watch.Kind, watch.Name, watch.ExpiresOn, ReminderState.Open, null, 0, null, null, null, null, [], values, today));
                }
            }

            if (record.NextReviewDue < today && open.Add(ReminderItemEntity.KeyOf(ReminderSubject.Review, recordId, null, null, record.NextReviewDue)))
            {
                views.Add(View(null, ReminderSubject.Review, null, null, null, record.Name, record.NextReviewDue, ReminderState.Open, null, 0, null, null, null, null, [], values, today));
            }
        }

        var components = record.SystemId == record.Id
            ? await db.Records.OfType<ComponentRecord>().AsNoTracking()
                .Where(c => c.SystemId == record.Id && !c.IsArchived)
                .OrderBy(c => c.Name)
                .Select(c => new ComponentReminders(c.Id, c.Name, db.ReminderItems.Count(i => i.RecordId == c.Id && i.OpenKey != null)))
                .ToListAsync(cancellationToken)
            : [];

        return OperationResult<RecordReminders>.Ok(new RecordReminders(
            values.Enabled,
            values.RunAt,
            clock.LocalTimeZone.StandardName,
            values.Windows,
            values.OverdueRepeatDays,
            today,
            [.. recipients.Select(r => new ReminderPerson(r.Name, r.Email, r.Role))],
            never,
            [.. views.OrderBy(v => v.State == ReminderState.Closed ? 1 : 0).ThenBy(v => v.State == ReminderState.Closed ? -(v.Closed!.At.Ticks) : v.DueOn.DayNumber).ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)],
            components));
    }

    private static ReminderView View(
        Guid? id,
        ReminderSubject subject,
        string? fieldKey,
        Guid? itemId,
        WatchKind? kind,
        string name,
        DateOnly dueOn,
        ReminderState state,
        int? sentWindow,
        int sentCount,
        DateOnly? lastSentOn,
        int? acknowledgedWindow,
        DateOnly? quietUntil,
        ReminderClosure? closure,
        IReadOnlyList<ReminderEvent> events,
        ReminderSettingsValues values,
        DateOnly today)
    {
        var days = subject == ReminderSubject.Expiry ? dueOn.DayNumber - today.DayNumber : today.DayNumber - dueOn.DayNumber;
        var window = subject == ReminderSubject.Expiry ? ReminderPlanner.WindowOf(days, values.Windows) : null;
        var next = closure is not null ? null
            : subject == ReminderSubject.Expiry ? ReminderPlanner.ExpiryNext(today, dueOn, sentWindow, acknowledgedWindow, values.Windows)
            : ReminderPlanner.ReviewNext(today, dueOn, sentCount, lastSentOn, quietUntil, values.OverdueRepeatDays);
        return new ReminderView(id, subject, fieldKey, itemId, kind, name, dueOn, days, state, window, next, closure, events);
    }
}
~~~~

In `src/Vitals.Data/Records/RecordService.cs`, replace:

~~~~csharp
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;
using Vitals.Data.Validation;
~~~~

with:

~~~~csharp
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;
using Vitals.Data.Validation;
~~~~

In `src/Vitals.Data/Records/RecordService.cs`, replace:

~~~~csharp
    /// <summary>
    /// Stores a processed document and rebuilds the record's projection rows. The old rows are deleted and the new
    /// ones added through the change tracker, so they are written in the same SaveChanges (one transaction) as the record.
    /// A stored secret value whose secret is no longer in the document is deleted with them (spec 4.4).
    /// </summary>
    private async Task StoreDocumentAsync(
        RecordEntity record,
~~~~

with:

~~~~csharp
    /// <summary>
    /// Stores a processed document and rebuilds the record's projection rows. The old rows are deleted and the new
    /// ones added through the change tracker, so they are written in the same SaveChanges (one transaction) as the record.
    /// A stored secret value whose secret is no longer in the document is deleted with them (spec 4.4), and so is the open
    /// reminder of a date that changed or went (sub-project 5b), closed by the person saving.
    /// </summary>
    private async Task StoreDocumentAsync(
        RecordEntity record,
~~~~

In `src/Vitals.Data/Records/RecordService.cs`, replace:

~~~~csharp
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));
        await DashboardRows.ReplaceAsync(db, record, systemId, projection, cancellationToken);

        var secrets = SecretSlots.Find(document, EffectiveLayout.Build(definition, document), registry).ToHashSet();
        var values = await db.SecretValues.Where(s => s.RecordId == record.Id).ToListAsync(cancellationToken);
~~~~

with:

~~~~csharp
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));
        await DashboardRows.ReplaceAsync(db, record, systemId, projection, cancellationToken);
        await ReminderService.CloseForSaveAsync(db, record.Id, projection.WatchedDates, UserStamp.Name(user), clock.GetUtcNow().UtcDateTime, cancellationToken);

        var secrets = SecretSlots.Find(document, EffectiveLayout.Build(definition, document), registry).ToHashSet();
        var values = await db.SecretValues.Where(s => s.RecordId == record.Id).ToListAsync(cancellationToken);
~~~~

In `src/Vitals.Data/Reviews/ReviewService.cs`, replace:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Reviews;

~~~~

with:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;

namespace Vitals.Data.Reviews;

~~~~

In `src/Vitals.Data/Reviews/ReviewService.cs`, replace:

~~~~csharp
/// "Mark as reviewed" (spec 4.5). A review sets the record's <c>LastReviewed*</c> and <c>NextReviewDue</c>, which are
/// server-owned: the stamp is left alone, so a review never makes someone's open edit fail. A collision with an
/// editor's save is reloaded and retried once. Archived records cannot be reviewed. The new review and the record's
/// new dates are audited as Review.
/// </summary>
public sealed class ReviewService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
{
~~~~

with:

~~~~csharp
/// "Mark as reviewed" (spec 4.5). A review sets the record's <c>LastReviewed*</c> and <c>NextReviewDue</c>, which are
/// server-owned: the stamp is left alone, so a review never makes someone's open edit fail. A collision with an
/// editor's save is reloaded and retried once. Archived records cannot be reviewed. The new review and the record's
/// new dates are audited as Review, and the record's overdue review reminder closes with it (sub-project 5b).
/// </summary>
public sealed class ReviewService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
{
~~~~

In `src/Vitals.Data/Reviews/ReviewService.cs`, replace:

~~~~csharp
            record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
            var review = new ReviewEntity { RecordId = recordId, ReviewedAt = now, ReviewedBy = by, Note = trimmed };
            db.Reviews.Add(review);
            db.Audit.Label(review, AuditAction.Review);
            db.Audit.Label(record, AuditAction.Review);
            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
~~~~

with:

~~~~csharp
            record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
            var review = new ReviewEntity { RecordId = recordId, ReviewedAt = now, ReviewedBy = by, Note = trimmed };
            db.Reviews.Add(review);
            await ReminderService.CloseForReviewAsync(db, recordId, by, now, cancellationToken);
            db.Audit.Label(review, AuditAction.Review);
            db.Audit.Label(record, AuditAction.Review);
            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
~~~~

In `src/Vitals.Data/Dashboard/DashboardModels.cs`, replace:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Records;

namespace Vitals.Data.Dashboard;

~~~~

with:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Records;
using Vitals.Data.Reminders;

namespace Vitals.Data.Dashboard;

~~~~

In `src/Vitals.Data/Dashboard/DashboardModels.cs`, replace:

~~~~csharp
/// <summary>
/// A certificate, secret or watched date that expires within 90 days or has expired, with who to contact: the
/// record's owner and its first internal support contact other than the owner (a component without its own takes
/// its system's).
/// </summary>
public sealed record ExpiringRow(
    DashboardRecord Record,
~~~~

with:

~~~~csharp
/// <summary>
/// A certificate, secret or watched date that expires within 90 days or has expired, with who to contact: the
/// record's owner and its first internal support contact other than the owner (a component without its own takes
/// its system's). <see cref="Reminder"/> is its open reminder (sub-project 5b), when it has one.
/// </summary>
public sealed record ExpiringRow(
    DashboardRecord Record,
~~~~

In `src/Vitals.Data/Dashboard/DashboardModels.cs`, replace:

~~~~csharp
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact);

/// <summary>
/// A record past its review date, or not reviewed within the threshold. <see cref="CountedFrom"/> is its last review's
/// day, or the day it was added if it was never reviewed; <see cref="AgeDays"/> counts from it. <see cref="CycleDays"/>
/// is its class's cycle (a component's system's), or the default. <see cref="OverdueDays"/> is set when it is past its
/// review date, <see cref="DueInDays"/> otherwise (0: due today).
/// </summary>
public sealed record ReviewRow(
    DashboardRecord Record,
~~~~

with:

~~~~csharp
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact,
    ReminderMark? Reminder = null);

/// <summary>
/// A record past its review date, or not reviewed within the threshold. <see cref="CountedFrom"/> is its last review's
/// day, or the day it was added if it was never reviewed; <see cref="AgeDays"/> counts from it. <see cref="CycleDays"/>
/// is its class's cycle (a component's system's), or the default. <see cref="OverdueDays"/> is set when it is past its
/// review date, <see cref="DueInDays"/> otherwise (0: due today). <see cref="Reminder"/> is an overdue review's open
/// reminder (sub-project 5b), when it has one.
/// </summary>
public sealed record ReviewRow(
    DashboardRecord Record,
~~~~

In `src/Vitals.Data/Dashboard/DashboardModels.cs`, replace:

~~~~csharp
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays);

/// <summary>What a record is missing.</summary>
public enum GapKind
~~~~

with:

~~~~csharp
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays,
    ReminderMark? Reminder = null);

/// <summary>What a record is missing.</summary>
public enum GapKind
~~~~

In `src/Vitals.Data/Dashboard/DashboardService.cs`, replace:

~~~~csharp
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;

~~~~

with:

~~~~csharp
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;

~~~~

In `src/Vitals.Data/Dashboard/DashboardService.cs`, replace:

~~~~csharp
/// then, with a threshold, records not reviewed (or, never reviewed, added) that many days ago or more, oldest first.</item>
/// <item><b>Incomplete:</b> records with required fields left empty (<c>MissingFields</c>), systems without an owner
/// email, and systems with no knowledge entries on themselves or their active components, most gaps first.</item>
/// <item><b>Recently updated by you:</b> the records the signed-in person changed (the audit log; exports and reveals
/// aren't changes), the latest first, each with what that change was.</item>
/// </list>
/// <b>Only mine</b> narrows the first three to records whose owner or internal support contact has the account's email
/// (ignoring case, through <c>RecordContacts</c>); a component counts its system's people too. An account without an
/// email gets everything, and the result says so.
~~~~

with:

~~~~csharp
/// then, with a threshold, records not reviewed (or, never reviewed, added) that many days ago or more, oldest first.</item>
/// <item><b>Incomplete:</b> records with required fields left empty (<c>MissingFields</c>), systems without an owner
/// email, and systems with no knowledge entries on themselves or their active components, most gaps first.</item>
/// <item><b>Recently updated by you:</b> the records the signed-in person changed (the audit log; exports, reveals and
/// acknowledgements aren't changes), the latest first, each with what that change was.</item>
/// </list>
/// An expiring row and an overdue review carry their open reminder, and the acknowledgement that quiets it (sub-project 5b).
/// <b>Only mine</b> narrows the first three to records whose owner or internal support contact has the account's email
/// (ignoring case, through <c>RecordContacts</c>); a component counts its system's people too. An account without an
/// email gets everything, and the result says so.
~~~~

In `src/Vitals.Data/Dashboard/DashboardService.cs`, replace:

~~~~csharp
            .ToListAsync(cancellationToken);
        await records.LoadAsync(rows.Select(w => w.RecordId), cancellationToken);
        var contacts = await InternalContactsAsync(rows.SelectMany(w => new[] { w.RecordId, w.SystemId }), cancellationToken);

        var items = rows.Select(w =>
        {
            var daysLeft = w.ExpiresOn.DayNumber - today.DayNumber;
            var (owner, contact) = People(records.Get(w.RecordId), records.Get(w.SystemId), contacts);
            return new ExpiringRow(records.Describe(w.RecordId), w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn, daysLeft, SeverityOf(daysLeft), owner, contact);
        });
        return new DashboardPanel<ExpiringRow>([.. items], total, page.Page, page.PageSize);
    }
~~~~

with:

~~~~csharp
            .ToListAsync(cancellationToken);
        await records.LoadAsync(rows.Select(w => w.RecordId), cancellationToken);
        var contacts = await InternalContactsAsync(rows.SelectMany(w => new[] { w.RecordId, w.SystemId }), cancellationToken);
        var reminders = await ReminderService.MarksAsync(db, rows.Select(w => w.RecordId), today, cancellationToken);

        var items = rows.Select(w =>
        {
            var daysLeft = w.ExpiresOn.DayNumber - today.DayNumber;
            var (owner, contact) = People(records.Get(w.RecordId), records.Get(w.SystemId), contacts);
            var reminder = reminders.GetValueOrDefault(ReminderItemEntity.KeyOf(ReminderSubject.Expiry, w.RecordId, w.FieldKey, w.ItemId, w.ExpiresOn));
            return new ExpiringRow(records.Describe(w.RecordId), w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn, daysLeft, SeverityOf(daysLeft), owner, contact, reminder);
        });
        return new DashboardPanel<ExpiringRow>([.. items], total, page.Page, page.PageSize);
    }
~~~~

In `src/Vitals.Data/Dashboard/DashboardService.cs`, replace:

~~~~csharp
        var shown = ordered.Skip(Skip(page)).Take(page.PageSize).ToList();
        await records.LoadAsync(shown.Select(r => r.Id), cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);

        var items = shown.Select(r =>
        {
~~~~

with:

~~~~csharp
        var shown = ordered.Skip(Skip(page)).Take(page.PageSize).ToList();
        await records.LoadAsync(shown.Select(r => r.Id), cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var reminders = await ReminderService.MarksAsync(db, shown.Where(r => r.NextReviewDue < today).Select(r => r.Id), today, cancellationToken);

        var items = shown.Select(r =>
        {
~~~~

In `src/Vitals.Data/Dashboard/DashboardService.cs`, replace:

~~~~csharp
                cycles.ForClass(record.ClassCode) ?? cycles.DefaultCycleDays,
                r.NextReviewDue,
                overdue ? today.DayNumber - r.NextReviewDue.DayNumber : null,
                overdue ? null : r.NextReviewDue.DayNumber - today.DayNumber);
        });
        return new DashboardPanel<ReviewRow>([.. items], ordered.Count, page.Page, page.PageSize);
    }
~~~~

with:

~~~~csharp
                cycles.ForClass(record.ClassCode) ?? cycles.DefaultCycleDays,
                r.NextReviewDue,
                overdue ? today.DayNumber - r.NextReviewDue.DayNumber : null,
                overdue ? null : r.NextReviewDue.DayNumber - today.DayNumber,
                overdue ? reminders.GetValueOrDefault(ReminderItemEntity.KeyOf(ReminderSubject.Review, r.Id, null, null, r.NextReviewDue)) : null);
        });
        return new DashboardPanel<ReviewRow>([.. items], ordered.Count, page.Page, page.PageSize);
    }
~~~~

In `src/Vitals.Data/Dashboard/DashboardService.cs`, replace:

~~~~csharp
        var latest =
            from e in db.AuditEvents.AsNoTracking()
            where e.UserId == userId && e.RecordId != null && e.Action != AuditAction.Export && e.Action != AuditAction.Reveal
            group e by e.RecordId into g
            select new { RecordId = g.Key, At = g.Max(e => e.At) };
        var changed =
~~~~

with:

~~~~csharp
        var latest =
            from e in db.AuditEvents.AsNoTracking()
            where e.UserId == userId && e.RecordId != null && e.Action != AuditAction.Export && e.Action != AuditAction.Reveal
                && e.EntityType != Audit.AuditEntityTypes.ReminderAcknowledgement
            group e by e.RecordId into g
            select new { RecordId = g.Key, At = g.Max(e => e.At) };
        var changed =
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<ReminderSettingsService>(provider, configuration));
        services.TryAddSingleton<IEmailSender>(_ => new MailKitEmailSender());
        services.TryAddScoped<ReminderRunner>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

with:

~~~~csharp
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<ReminderSettingsService>(provider, configuration));
        services.TryAddSingleton<IEmailSender>(_ => new MailKitEmailSender());
        services.TryAddScoped<ReminderRunner>();
        services.TryAddScoped<ReminderService>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   893, Skipped:     0, Total:   893
Passed!  - Failed:     0, Passed:   908, Skipped:     0, Total:   908
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Dashboard/DashboardModels.cs src/Vitals.Data/Dashboard/DashboardService.cs src/Vitals.Data/Records/RecordService.cs src/Vitals.Data/Reminders/ReminderModels.cs src/Vitals.Data/Reminders/ReminderService.cs src/Vitals.Data/Reviews/ReviewService.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Data.Tests/Reminders/ReminderServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -q -F - <<'EOF'
feat(data): acknowledging a reminder (a note, quiet until the next window, audited), closing it when its date is renewed or the record reviewed, a record's reminders with their history, and the dashboard's rows with theirs

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 9: The reminders' endpoints

Decision 104 (spec 5 section 4, "API"). `GET` and `PUT settings/reminders` (Administrators; the settings, never the password, with how reminders stand and the Administrator's own address), `POST settings/reminders/test` (Administrators: to their own account address only, through the relay in the request, saved or not; 400 when they have none; logged), `GET records/{id}/reminders` (Readers), `POST reminders/acknowledge` (Editors; keyed by record, subject, field, item and date rather than the spec's `reminders/{id}/acknowledge`, since a date can be acknowledged before any reminder went for it) and `GET reminders` (the log, Administrators: record, person, `state` of `delivered`, `notDelivered`, `acknowledged` or `closed`, 7, 30, 90 or 365 `days`, paged). `ReminderLog` reads the log and how reminders stand. The dashboard's rows carry their reminder. OpenAPI declares the log's states; `EndpointProtectionTests` lists every endpoint; the client's types are regenerated (and the dashboard's test rows gain `reminder: null`).

**Files:**
- Create: `src/Vitals.Api/Contracts/ReminderContracts.cs`, `src/Vitals.Api/Endpoints/ReminderEndpoints.cs`, `src/Vitals.Data/Reminders/ReminderLog.cs`
- Modify: `src/Vitals.Api/Contracts/DashboardContracts.cs`, `src/Vitals.Api/Http/OpenApiSetup.cs`, `src/Vitals.Api/Program.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Generated: `client/src/app/api/schema.d.ts`
- Test: `client/src/app/dashboard/testing.ts`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/ReminderEndpointsTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/ReminderEndpointsTests.cs`:

~~~~csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data.Reminders;
using Vitals.Email.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The reminder endpoints (sub-project 5 spec 3 "5b", 4): the settings and the test email (Administrators), a record's
/// reminders (Readers), acknowledging (Editors), and the log (Administrators). Each test has a database of its own; email
/// only ever goes to a fake relay on this machine.
/// </summary>
public sealed class ReminderEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IAsyncDisposable
{
    private const string RelayPassword = "relay-pass-1";

    private readonly FakeSmtpServer _relay = new();

    public ValueTask DisposeAsync() => _relay.DisposeAsync();

    private static string Day(int days) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A host whose reminders go through the fake relay (on unless said otherwise), and its Harbor HR (Dana, a renewal 12 days off) and Permit Portal (Jordan, 30).</summary>
    private async Task<(WebApplicationFactory<Program> Host, Guid Harbor, Guid Permit)> EstateAsync(params (string Key, string? Value)[] more)
    {
        var host = factory.With(
            [
                ("Reminders:Smtp:Host", "127.0.0.1"),
                ("Reminders:Smtp:Port", _relay.Port.ToString(CultureInfo.InvariantCulture)),
                ("Reminders:Smtp:Security", "None"),
                ("Reminders:SenderAddress", "vitals@riverton.example"),
                ("Reminders:PublicBaseUrl", "https://vitals.riverton.example"),
                .. more,
            ]);
        var templates = await host.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(host);
        var ids = new List<Guid>();
        foreach (var (name, owner, days) in new[] { ("Harbor HR", "dana.whitfield@riverton.example", 12), ("Permit Portal", "jordan.castillo@riverton.example", 30) })
        {
            var body = RecordApi.NewSystem(templates.System, name);
            body["ownerEmail"] = owner;
            body["values"] = new JsonObject { ["renewalDate"] = Day(days), ["vendorName"] = "Northwind" };
            ids.Add((await (await admin.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync()).Id());
        }

        return (host, ids[0], ids[1]);
    }

    private static async Task RunAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var runner = scope.ServiceProvider.GetRequiredService<ReminderRunner>();
        var run = await runner.ClaimAsync(DateOnly.FromDateTime(DateTime.UtcNow), "test", "test");
        await runner.RunAsync(run!);
    }

    private object Settings(string? password = null, long? version = 0, string host = "smtp-relay.corp.riverton.example", int? port = null, bool enabled = true) => new
    {
        enabled,
        smtp = new { host, port = port ?? 587, security = "startTls", userName = "svc-vitals-mail", password },
        senderName = "VITALS",
        senderAddress = "vitals@riverton.example",
        publicBaseUrl = "https://vitals.riverton.example",
        runAt = "06:30",
        windows = new[] { 90, 30, 7 },
        overdueRepeatDays = 7,
        expectedVersion = version,
    };

    private object Relay(string? password = null) => new
    {
        enabled = false,
        smtp = new { host = "127.0.0.1", port = _relay.Port, security = "none", userName = (string?)null, password },
        senderName = "VITALS",
        senderAddress = "vitals@riverton.example",
        publicBaseUrl = "https://vitals.riverton.example",
        runAt = "07:00",
        windows = new[] { 90, 30, 7 },
        overdueRepeatDays = 7,
    };

    [Fact]
    public async Task Administrators_read_and_save_the_settings_and_the_password_is_never_returned()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);

        var defaults = await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync();
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(RelayPassword));
        var savedText = await saved.Content.ReadAsStringAsync();
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(version: 0));
        var read = await admin.Client.GetStringAsync("/api/v1/settings/reminders");

        Assert.Equal((false, 587, "startTls", false, "07:00", 0L), (defaults["enabled"]!.GetValue<bool>(), defaults["smtp"]!["port"]!.GetValue<int>(), defaults["smtp"]!["security"]!.GetValue<string>(), defaults["smtp"]!["passwordSet"]!.GetValue<bool>(), defaults["runAt"]!.GetValue<string>(), defaults["version"]!.GetValue<long>()));
        Assert.Null(defaults["status"]!["nextRunAt"]);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var body = JsonNode.Parse(savedText)!;
        Assert.Equal((true, true, "06:30", 1L), (body["enabled"]!.GetValue<bool>(), body["smtp"]!["passwordSet"]!.GetValue<bool>(), body["runAt"]!.GetValue<string>(), body["version"]!.GetValue<long>()));
        Assert.NotNull(body["status"]!["nextRunAt"]);
        Assert.DoesNotContain(RelayPassword, savedText + read, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var audit = await admin.Client.GetStringAsync("/api/v1/audit?entityType=Setting&pageSize=200");
        Assert.DoesNotContain(RelayPassword, audit, StringComparison.Ordinal);
        Assert.Contains("\"password\":{\"redacted\":true}", audit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saving_needs_the_version_and_keeps_the_rules()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);

        var noVersion = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(version: null));
        var bad = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(host: "smtp relay"));

        Assert.Equal(["Send the version you read."], (await noVersion.ErrorsAsync())["expectedVersion"]);
        Assert.Equal(["Enter a host name or IP address, for example smtp-relay.example.org."], (await bad.ErrorsAsync())["smtp.host"]);
    }

    [Fact]
    public async Task Settings_the_configuration_sets_are_named_and_win()
    {
        var host = factory.With(("Reminders:Smtp:Host", "relay.config.riverton.example"), ("Reminders:Smtp:Port", "lots"));
        var admin = await ApiSession.AdminAsync(host);

        var settings = await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync();

        Assert.Equal(["smtp.host"], settings["configured"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal("relay.config.riverton.example", settings["smtp"]!["host"]!.GetValue<string>());
        Assert.Equal(["Reminders:Smtp:Port isn’t valid, so it was ignored. Use a port from 1 to 65535."], settings["configurationProblems"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task A_test_email_goes_to_the_administrator_through_the_relay_on_the_page()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);
        var noEmail = await admin.Client.PostAsJsonAsync("/api/v1/settings/reminders/test", Relay());
        var me = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id()}", new { displayName = "Marcus Lee", email = "marcus.lee@riverton.example", roles = new[] { "Administrator" }, isActive = true });

        var sent = await (await admin.Client.PostAsJsonAsync("/api/v1/settings/reminders/test", Relay())).JsonAsync();

        Assert.Equal([ReminderEndpoints.NoEmailMessage], (await noEmail.ErrorsAsync())["to"]);
        Assert.Equal((true, "marcus.lee@riverton.example"), (sent["delivered"]!.GetValue<bool>(), sent["to"]!.GetValue<string>()));
        var message = Assert.Single(_relay.Messages);
        Assert.Equal(["marcus.lee@riverton.example"], message.Recipients);
        Assert.Equal("VITALS test email", message.Mime.Subject);
        Assert.Contains("accepted it on port", message.Mime.TextBody, StringComparison.Ordinal);
        Assert.Equal(0, (await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync())["version"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_test_email_that_fails_says_why_in_plain_words()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);
        var me = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id()}", new { displayName = "Marcus Lee", email = "marcus.lee@riverton.example", roles = new[] { "Administrator" }, isActive = true });
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var failed = await (await admin.Client.PostAsJsonAsync("/api/v1/settings/reminders/test", Settings(RelayPassword, host: "127.0.0.1", port: port))).JsonAsync();

        Assert.False(failed["delivered"]!.GetValue<bool>());
        Assert.Equal(("unreachable", $"Couldn’t reach 127.0.0.1 on port {port}"), (failed["problem"]!["kind"]!.GetValue<string>(), failed["problem"]!["title"]!.GetValue<string>()));
        Assert.Empty(_relay.Messages);
    }

    [Fact]
    public async Task Editors_acknowledge_a_reminder_readers_see_it_and_it_is_audited()
    {
        var (host, harbor, _) = await EstateAsync();
        var reader = await ApiSession.WithRoleAsync(host, Roles.Reader);
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var request = new { recordId = harbor, subject = "expiry", fieldKey = "renewalDate", itemId = (Guid?)null, dueOn = Day(12), note = "Renewal quote received; purchasing has the order." };

        var forbidden = await reader.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", request);
        var noNote = await editor.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", request with { note = " " });
        var acknowledged = await (await editor.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", request)).JsonAsync();
        var reminders = await (await reader.Client.GetAsync($"/api/v1/records/{harbor}/reminders")).JsonAsync();
        var dashboard = await (await reader.Client.GetAsync("/api/v1/dashboard")).JsonAsync();
        var admin = await ApiSession.AdminAsync(host);
        var audit = await (await admin.Client.GetAsync($"/api/v1/audit?entityType=ReminderAcknowledgement&recordId={harbor}")).JsonAsync();

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(["Say what was done, or what happens next."], (await noNote.ErrorsAsync())["note"]);
        Assert.Equal(("acknowledged", 30, 7), (acknowledged["state"]!.GetValue<string>(), acknowledged["window"]!.GetValue<int>(), acknowledged["next"]!["window"]!.GetValue<int>()));
        var item = reminders["items"]!.AsArray().Single(i => i!["id"] is not null)!;
        Assert.Equal(("acknowledged", "Renewal quote received; purchasing has the order."), (item["state"]!.GetValue<string>(), item["events"]![0]!["note"]!.GetValue<string>()));
        Assert.Equal(["dana.whitfield@riverton.example"], reminders["recipients"]!.AsArray().Select(r => r!["email"]!.GetValue<string>()));
        var row = dashboard["expiring"]!["items"]!.AsArray().Single(r => r!["record"]!["id"]!.GetValue<Guid>() == harbor)!;
        Assert.Equal(acknowledged["id"]!.GetValue<Guid>(), row["reminder"]!["id"]!.GetValue<Guid>());
        Assert.Equal("Renewal quote received; purchasing has the order.", row["reminder"]!["acknowledgement"]!["note"]!.GetValue<string>());
        Assert.Equal(1, audit["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task There_is_nothing_to_acknowledge_for_a_date_that_isnt_the_record_s()
    {
        var (host, harbor, _) = await EstateAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        var changed = await editor.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", new { recordId = harbor, subject = "expiry", fieldKey = "renewalDate", dueOn = Day(13), note = "Done." });
        var missing = await editor.Client.GetAsync($"/api/v1/records/{Guid.CreateVersion7()}/reminders");

        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_log_lists_digests_acknowledgements_and_closings_and_filters_them()
    {
        _relay.RefusedRecipients["jordan.castillo@riverton.example"] = true;
        var (host, harbor, _) = await EstateAsync();
        await RunAsync(host);
        var admin = await ApiSession.AdminAsync(host);
        await admin.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", new { recordId = harbor, subject = "expiry", fieldKey = "renewalDate", dueOn = Day(12), note = "Renewal requested." });

        async Task<JsonObject> LogAsync(string query) => await (await admin.Client.GetAsync($"/api/v1/reminders{query}")).JsonAsync();
        var all = await LogAsync("");
        var notDelivered = await LogAsync("?state=notDelivered");
        var dana = await LogAsync("?person=DANA");
        var permit = await LogAsync("?record=permit");
        var acknowledged = await LogAsync("?state=acknowledged");
        var bad = await admin.Client.GetAsync("/api/v1/reminders?state=lost&days=8");
        var reader = await (await ApiSession.WithRoleAsync(host, Roles.Reader)).Client.GetAsync("/api/v1/reminders");

        Assert.Equal(3, all["total"]!.GetValue<int>());
        Assert.Equal(["acknowledged", "digest", "digest"], all["entries"]!.AsArray().Select(e => e!["kind"]!.GetValue<string>()));
        var refused = Assert.Single(notDelivered["entries"]!.AsArray())!;
        Assert.Equal(("jordan.castillo@riverton.example", "failed", true, "Permit Portal"), (refused["email"]!.GetValue<string>(), refused["deliveryState"]!.GetValue<string>(), refused["willRetry"]!.GetValue<bool>(), refused["items"]![0]!["recordName"]!.GetValue<string>()));
        Assert.Equal("The relay refused jordan.castillo@riverton.example: 550 5.1.1 No such mailbox", refused["problem"]!.GetValue<string>());
        Assert.Equal(["dana.whitfield@riverton.example"], dana["entries"]!.AsArray().Select(e => e!["email"]!.GetValue<string>()));
        Assert.Equal(1, permit["total"]!.GetValue<int>());
        Assert.Equal("Renewal requested.", Assert.Single(acknowledged["entries"]!.AsArray())!["note"]!.GetValue<string>());
        var run = Assert.Single(all["runs"]!.AsArray())!;
        Assert.Equal((2, 1, 1), (run["digests"]!.GetValue<int>(), run["delivered"]!.GetValue<int>(), run["failed"]!.GetValue<int>()));
        var errors = await bad.ErrorsAsync();
        Assert.Equal(["Choose delivered, notDelivered, acknowledged or closed."], errors["state"]);
        Assert.Equal(HttpStatusCode.Forbidden, reader.StatusCode);
        var status = (await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync())["status"]!;
        Assert.Equal((1, "jordan.castillo@riverton.example", 2, 2, 1), (status["waiting"]!.GetValue<int>(), status["firstWaiting"]!.GetValue<string>(), status["digestsLast30Days"]!.GetValue<int>(), status["peopleLast30Days"]!.GetValue<int>(), status["acknowledgedLast30Days"]!.GetValue<int>()));
    }
}
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/search/quick", Policies.CanRead },
        { "POST api/v1/search/rebuild", Policies.CanAdminister },
        { "GET api/v1/dashboard", Policies.CanRead },
    };

    [Fact]
~~~~

with:

~~~~csharp
        { "GET api/v1/search/quick", Policies.CanRead },
        { "POST api/v1/search/rebuild", Policies.CanAdminister },
        { "GET api/v1/dashboard", Policies.CanRead },
        { "GET api/v1/settings/reminders", Policies.CanAdminister },
        { "PUT api/v1/settings/reminders", Policies.CanAdminister },
        { "POST api/v1/settings/reminders/test", Policies.CanAdminister },
        { "GET api/v1/records/{id:guid}/reminders", Policies.CanRead },
        { "POST api/v1/reminders/acknowledge", Policies.CanEdit },
        { "GET api/v1/reminders", Policies.CanAdminister },
    };

    [Fact]
~~~~

In `client/src/app/dashboard/testing.ts`, replace:

~~~~ts
export function expiring(item: Partial<DashboardExpiringItem> & Pick<DashboardExpiringItem, 'record' | 'name' | 'daysLeft'>): DashboardExpiringItem {
  const date = new Date(Date.UTC(2026, 9, 3 + item.daysLeft)).toISOString().slice(0, 10);
  const severity = item.daysLeft <= 7 ? 'critical' : item.daysLeft <= 30 ? 'warning' : 'upcoming';
  return { fieldKey: 'certificates', itemId: null, kind: 'certificate', expiresOn: date, severity, owner: null, contact: null, ...item };
}

export function reviewItem(item: Partial<DashboardReviewItem> & Pick<DashboardReviewItem, 'record' | 'ageDays' | 'cycleDays'>): DashboardReviewItem {
~~~~

with:

~~~~ts
export function expiring(item: Partial<DashboardExpiringItem> & Pick<DashboardExpiringItem, 'record' | 'name' | 'daysLeft'>): DashboardExpiringItem {
  const date = new Date(Date.UTC(2026, 9, 3 + item.daysLeft)).toISOString().slice(0, 10);
  const severity = item.daysLeft <= 7 ? 'critical' : item.daysLeft <= 30 ? 'warning' : 'upcoming';
  return { fieldKey: 'certificates', itemId: null, kind: 'certificate', expiresOn: date, severity, owner: null, contact: null, reminder: null, ...item };
}

export function reviewItem(item: Partial<DashboardReviewItem> & Pick<DashboardReviewItem, 'record' | 'ageDays' | 'cycleDays'>): DashboardReviewItem {
~~~~

In `client/src/app/dashboard/testing.ts`, replace:

~~~~ts
    nextReviewDue: due,
    overdueDays: overdue ? item.ageDays - item.cycleDays : null,
    dueInDays: overdue ? null : item.cycleDays - item.ageDays,
    ...item,
  };
}
~~~~

with:

~~~~ts
    nextReviewDue: due,
    overdueDays: overdue ? item.ageDays - item.cycleDays : null,
    dueInDays: overdue ? null : item.cycleDays - item.ageDays,
    reminder: null,
    ...item,
  };
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'ReminderEndpoints' does not exist in the current context 
~~~~

- [ ] **Step 3: The log, the contracts and the endpoints**

Create `src/Vitals.Data/Reminders/ReminderLog.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Reminders;

/// <summary>What the log is narrowed to: digests delivered or not, acknowledgements, or reminders that closed.</summary>
public enum ReminderLogState
{
    Delivered,
    NotDelivered,
    Acknowledged,
    Closed,
}

/// <summary>A line of the log: a digest to one person, an acknowledgement, or a reminder that closed.</summary>
public enum ReminderLogKind
{
    Digest,
    Acknowledged,
    Closed,
}

/// <summary>
/// The Reminders log's filters (sub-project 5 spec 3 "5b"): text in a record's (or its system's) name, text in a
/// recipient's address or a person's name, the state, how many days back (7, 30, 90 or 365), and the page.
/// </summary>
public sealed record ReminderLogQuery(string? Record = null, string? Person = null, ReminderLogState? State = null, int Days = 7, int Page = 1, int PageSize = 25)
{
    public static IReadOnlyList<int> DayChoices { get; } = [7, 30, 90, 365];

    public const int MaxPageSize = 100;
}

/// <summary>A reminder in a log line: its record and system, what it is about, and (a digest's) which window or which reminder it was.</summary>
public sealed record ReminderLogItem(Guid ReminderId, Guid RecordId, RecordKind RecordKind, string RecordName, Guid SystemId, string SystemName, ReminderSubject Subject, WatchKind? Kind, string Name, DateOnly DueOn, int? Window, int? Ordinal);

/// <summary>
/// A line of the log, newest first: a digest (to whom, how it went, its tries, the problem, and the run it is tried again
/// at when it will be), an acknowledgement (who, the note, quiet until when) or a closing (who, why, the new date).
/// </summary>
public sealed record ReminderLogEntry(
    DateTime At,
    ReminderLogKind Kind,
    IReadOnlyList<ReminderLogItem> Items,
    Guid? RunId = null,
    string? Email = null,
    string? Name = null,
    ReminderDeliveryState? DeliveryState = null,
    int Attempts = 0,
    string? Problem = null,
    bool WillRetry = false,
    string? By = null,
    string? Note = null,
    DateOnly? QuietUntil = null,
    ReminderClosedReason? Reason = null,
    DateOnly? ChangedTo = null);

/// <summary>A day's run, as the log's day headings and the settings page show it.</summary>
public sealed record ReminderRunSummary(Guid Id, DateOnly Day, DateTime StartedAt, DateTime? FinishedAt, string Server, ReminderRunState State, int Digests, int Delivered, int Failed, int Retried, string? Problem);

/// <summary>A page of the log, and the runs of the days it covers.</summary>
public sealed record ReminderLogPage(IReadOnlyList<ReminderLogEntry> Entries, int Total, int Page, int PageSize, IReadOnlyList<ReminderRunSummary> Runs);

/// <summary>
/// How reminders stand, for the settings page: the last run, when the next goes (null while they are off), the digests
/// waiting to be tried again (and the first of them), and the last 30 days' digests, people and acknowledgements.
/// </summary>
public sealed record ReminderStatus(ReminderRunSummary? LastRun, DateTimeOffset? NextRunAt, int Waiting, string? FirstWaiting, int FirstWaitingAttempts, int Digests30, int People30, int Acknowledged30);

/// <summary>The Reminders log and the reminders' status (sub-project 5 spec 3 "5b"), for Administrators.</summary>
public sealed class ReminderLog(VitalsDbContext db, ReminderSettingsService settings, TimeProvider clock)
{
    public async Task<OperationResult<ReminderLogPage>> GetAsync(ReminderLogQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (!ReminderLogQuery.DayChoices.Contains(query.Days))
        {
            errors.Add(new FieldError("days", "Choose 7, 30, 90 or 365 days."));
        }

        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > ReminderLogQuery.MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {ReminderLogQuery.MaxPageSize}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<ReminderLogPage>.Invalid(errors);
        }

        var since = clock.GetUtcNow().UtcDateTime.AddDays(-query.Days);
        var entries = new List<ReminderLogEntry>();
        if (query.State is null or ReminderLogState.Delivered or ReminderLogState.NotDelivered)
        {
            var deliveries = await db.ReminderDeliveries.AsNoTracking()
                .Where(d => d.CreatedAt >= since)
                .Select(d => new { d.Id, d.RunId, d.CreatedAt, d.Email, d.Name, d.State, d.Attempts, d.Problem })
                .ToListAsync(cancellationToken);
            var ids = deliveries.Select(d => d.Id).ToList();
            var links = await db.ReminderDeliveryItems.AsNoTracking().Where(i => ids.Contains(i.DeliveryId)).Select(i => new ItemLink(i.DeliveryId, i.ReminderId, i.Window, i.Ordinal)).ToListAsync(cancellationToken);
            var items = await ItemsAsync(links, cancellationToken);
            entries.AddRange(deliveries.Select(d => new ReminderLogEntry(
                d.CreatedAt,
                ReminderLogKind.Digest,
                items[d.Id].ToList(),
                d.RunId,
                d.Email,
                d.Name,
                d.State,
                d.Attempts,
                d.Problem,
                d.State is ReminderDeliveryState.Failed or ReminderDeliveryState.Pending)));
        }

        if (query.State is null or ReminderLogState.Acknowledged)
        {
            var acknowledgements = await db.ReminderAcknowledgements.AsNoTracking().Where(a => a.At >= since).ToListAsync(cancellationToken);
            var items = await ItemsAsync([.. acknowledgements.Select(a => new ItemLink(a.Id, a.ReminderId, a.Window, null))], cancellationToken);
            entries.AddRange(acknowledgements.Select(a => new ReminderLogEntry(a.At, ReminderLogKind.Acknowledged, items[a.Id].ToList(), By: a.UserName, Note: a.Note, QuietUntil: a.QuietUntil)));
        }

        if (query.State is null or ReminderLogState.Closed)
        {
            var closed = await db.ReminderItems.AsNoTracking().Where(i => i.OpenKey == null && i.ClosedAt >= since).ToListAsync(cancellationToken);
            var items = await ItemsAsync([.. closed.Select(i => new ItemLink(i.Id, i.Id, null, null))], cancellationToken);
            entries.AddRange(closed.Select(i => new ReminderLogEntry(i.ClosedAt!.Value, ReminderLogKind.Closed, items[i.Id].ToList(), By: i.ClosedBy, Reason: i.ClosedReason, ChangedTo: i.ChangedTo)));
        }

        var filtered = entries
            .Where(e => query.State switch
            {
                ReminderLogState.Delivered => e.DeliveryState == ReminderDeliveryState.Delivered,
                ReminderLogState.NotDelivered => e.Kind == ReminderLogKind.Digest && e.DeliveryState != ReminderDeliveryState.Delivered && (e.DeliveryState != ReminderDeliveryState.Pending || e.Problem is not null),
                _ => true,
            })
            .Where(e => string.IsNullOrWhiteSpace(query.Record) || e.Items.Any(i => Has(i.RecordName, query.Record) || Has(i.SystemName, query.Record) || Has(i.Name, query.Record)))
            .Where(e => string.IsNullOrWhiteSpace(query.Person) || Has(e.Email, query.Person) || Has(e.Name, query.Person) || Has(e.By, query.Person))
            .OrderByDescending(e => e.At)
            .ThenBy(e => e.Email, StringComparer.Ordinal)
            .ToList();
        var page = filtered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        var sinceDay = DateOnly.FromDateTime(since).AddDays(-1);
        var runs = await db.ReminderRuns.AsNoTracking().Where(r => r.Day >= sinceDay).OrderByDescending(r => r.Day).ToListAsync(cancellationToken);
        return OperationResult<ReminderLogPage>.Ok(new ReminderLogPage(page, filtered.Count, query.Page, query.PageSize, [.. runs.Select(Summary)]));
    }

    /// <summary>How reminders stand now.</summary>
    public async Task<ReminderStatus> StatusAsync(CancellationToken cancellationToken = default)
    {
        var values = (await settings.GetAsync(cancellationToken)).Values;
        var now = clock.GetUtcNow();
        var last = await db.ReminderRuns.AsNoTracking().OrderByDescending(r => r.Day).FirstOrDefaultAsync(cancellationToken);
        DateTimeOffset? next = null;
        if (values.Enabled)
        {
            var passed = ReminderSchedule.Passed(now, clock.LocalTimeZone, values.RunAt);
            next = passed is { } today && last?.Day != ReminderSchedule.DayOf(today) ? now : ReminderSchedule.Next(now, clock.LocalTimeZone, values.RunAt);
        }

        var waiting = await db.ReminderDeliveries.AsNoTracking()
            .Where(d => d.State == ReminderDeliveryState.Failed || (d.State == ReminderDeliveryState.Pending && d.Problem != null))
            .OrderBy(d => d.CreatedAt)
            .Select(d => new { d.Email, d.Attempts })
            .ToListAsync(cancellationToken);
        var since = now.UtcDateTime.AddDays(-30);
        var digests = await db.ReminderDeliveries.AsNoTracking().Where(d => d.CreatedAt >= since).Select(d => d.Email).ToListAsync(cancellationToken);
        var acknowledged = await db.ReminderAcknowledgements.CountAsync(a => a.At >= since, cancellationToken);
        return new ReminderStatus(
            last is null ? null : Summary(last),
            next,
            waiting.Count,
            waiting.FirstOrDefault()?.Email,
            waiting.FirstOrDefault()?.Attempts ?? 0,
            digests.Count,
            digests.Distinct(StringComparer.Ordinal).Count(),
            acknowledged);
    }

    private static ReminderRunSummary Summary(ReminderRunEntity r) => new(r.Id, r.Day, r.StartedAt, r.FinishedAt, r.Server, r.State, r.Digests, r.Delivered, r.Failed, r.Retried, r.Problem);

    private static bool Has(string? text, string query) => text?.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Each line's reminders, with their records' and systems' names.</summary>
    private async Task<ILookup<Guid, ReminderLogItem>> ItemsAsync(IReadOnlyList<ItemLink> list, CancellationToken cancellationToken)
    {
        var reminderIds = list.Select(l => l.ReminderId).Distinct().ToList();
        var reminders = await db.ReminderItems.AsNoTracking().Where(i => reminderIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);
        var recordIds = reminders.Values.SelectMany(i => new[] { i.RecordId, i.SystemId }).Distinct().ToList();
        var records = await db.Records.AsNoTracking()
            .Where(r => recordIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Name, IsSystem = r is SystemRecord })
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        return list
            .Where(l => reminders.ContainsKey(l.ReminderId))
            .Select(l =>
            {
                var item = reminders[l.ReminderId];
                var record = records[item.RecordId];
                return (l.Line, Item: new ReminderLogItem(item.Id, item.RecordId, record.IsSystem ? RecordKind.System : RecordKind.Component, record.Name, item.SystemId, records[item.SystemId].Name, item.Subject, item.Kind, item.Name, item.DueOn, l.Window, l.Ordinal));
            })
            .OrderBy(x => x.Item.SystemName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Item.RecordKind)
            .ThenBy(x => x.Item.RecordName, StringComparer.OrdinalIgnoreCase)
            .ToLookup(x => x.Line, x => x.Item);
    }

    private sealed record ItemLink(Guid Line, Guid ReminderId, int? Window, int? Ordinal);
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddSingleton<IEmailSender>(_ => new MailKitEmailSender());
        services.TryAddScoped<ReminderRunner>();
        services.TryAddScoped<ReminderService>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

with:

~~~~csharp
        services.TryAddSingleton<IEmailSender>(_ => new MailKitEmailSender());
        services.TryAddScoped<ReminderRunner>();
        services.TryAddScoped<ReminderService>();
        services.TryAddScoped<ReminderLog>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

Create `src/Vitals.Api/Contracts/ReminderContracts.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Email;

namespace Vitals.Api.Contracts;

/// <param name="PasswordSet">Whether the relay has a password: the password itself is never returned.</param>
public sealed record ReminderSmtpResponse(string? Host, int Port, SmtpSecurity Security, string? UserName, bool PasswordSet);

/// <summary>A day's run of the reminder job.</summary>
/// <param name="Day">The UTC day of the run's scheduled time.</param>
/// <param name="Server">The server that ran it.</param>
/// <param name="Digests">Digests it recorded; <paramref name="Delivered"/> and <paramref name="Failed"/> count those it tried, its own and earlier ones (<paramref name="Retried"/>).</param>
/// <param name="Problem">Why the run or its sending stopped, in plain words.</param>
public sealed record ReminderRunResponse(DateOnly Day, DateTime StartedAt, DateTime? FinishedAt, string Server, ReminderRunState State, int Digests, int Delivered, int Failed, int Retried, string? Problem)
{
    public static ReminderRunResponse From(ReminderRunSummary run) => new(run.Day, run.StartedAt, run.FinishedAt, run.Server, run.State, run.Digests, run.Delivered, run.Failed, run.Retried, run.Problem);
}

/// <param name="NextRunAt">When the next run goes (now, when today's is due); null while reminders are off.</param>
/// <param name="Waiting">Digests waiting to be tried again; <paramref name="FirstWaiting"/> is the oldest one's address.</param>
public sealed record ReminderStatusResponse(ReminderRunResponse? LastRun, DateTimeOffset? NextRunAt, int Waiting, string? FirstWaiting, int FirstWaitingAttempts, int DigestsLast30Days, int PeopleLast30Days, int AcknowledgedLast30Days)
{
    public static ReminderStatusResponse From(ReminderStatus status) =>
        new(status.LastRun is { } run ? ReminderRunResponse.From(run) : null, status.NextRunAt, status.Waiting, status.FirstWaiting, status.FirstWaitingAttempts, status.Digests30, status.People30, status.Acknowledged30);
}

/// <summary>The Reminders settings (sub-project 5 spec 3 "5b") with their version, and how reminders stand.</summary>
/// <param name="RunAt">The daily run time, HH:mm, in the server's time zone (<paramref name="TimeZone"/>).</param>
/// <param name="Windows">Days before a date a reminder goes, longest first; one also goes on the day itself.</param>
/// <param name="Configured">The settings the server's configuration sets (Reminders:*): read-only here. Names as the request's: enabled, smtp.host, smtp.port, smtp.security, smtp.userName, smtp.password, senderName, senderAddress, publicBaseUrl, runAt, windows, overdueRepeatDays.</param>
/// <param name="ConfigurationProblems">Configured values that break the rules and were ignored.</param>
/// <param name="YourEmail">The signed-in Administrator's address, where a test email goes; null when the account has none.</param>
public sealed record ReminderSettingsResponse(
    bool Enabled,
    ReminderSmtpResponse Smtp,
    string SenderName,
    string? SenderAddress,
    string? PublicBaseUrl,
    string RunAt,
    string TimeZone,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays,
    IReadOnlyList<string> Configured,
    IReadOnlyList<string> ConfigurationProblems,
    string? YourEmail,
    ReminderStatusResponse Status,
    long Version)
{
    public static ReminderSettingsResponse From(ReminderSettingsSnapshot snapshot, ReminderStatus status, string timeZone, string? yourEmail)
    {
        var v = snapshot.Values;
        return new(
            v.Enabled,
            new ReminderSmtpResponse(v.SmtpHost, v.SmtpPort, v.SmtpSecurity, v.SmtpUserName, snapshot.PasswordSet),
            v.SenderName,
            v.SenderAddress,
            v.PublicBaseUrl,
            v.RunAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            timeZone,
            v.Windows,
            v.OverdueRepeatDays,
            snapshot.Configured,
            snapshot.ConfigurationProblems,
            yourEmail,
            ReminderStatusResponse.From(status),
            snapshot.Version);
    }
}

/// <summary>The relay. Errors are keyed smtp.host, smtp.port, smtp.security, smtp.userName and smtp.password.</summary>
public sealed record ReminderSmtpRequest
{
    public string? Host { get; init; }

    public required int Port { get; init; }

    public required SmtpSecurity Security { get; init; }

    /// <summary>Optional; signing in needs STARTTLS or TLS.</summary>
    public string? UserName { get; init; }

    /// <summary>Null keeps the saved password; empty removes it; anything else replaces it. A changed relay needs it again.</summary>
    public string? Password { get; init; }
}

/// <summary>
/// The whole Reminders settings page: what PUT settings/reminders saves (with <see cref="ExpectedVersion"/>, the version
/// read), and what POST settings/reminders/test tries (saved or not). Settings the configuration sets are ignored.
/// </summary>
public sealed record ReminderSettingsRequest
{
    public required bool Enabled { get; init; }

    public required ReminderSmtpRequest Smtp { get; init; }

    public string? SenderName { get; init; }

    public string? SenderAddress { get; init; }

    /// <summary>The address people use to reach VITALS: every link in an email starts with it. http or https, nothing after the path.</summary>
    public string? PublicBaseUrl { get; init; }

    /// <summary>HH:mm, in the server's time zone.</summary>
    public string? RunAt { get; init; }

    /// <summary>Days before a date, longest first, each from 1 to 365.</summary>
    public IReadOnlyList<int>? Windows { get; init; }

    /// <summary>1 to 90.</summary>
    public required int OverdueRepeatDays { get; init; }

    /// <summary>Required to save; a test leaves it out.</summary>
    public long? ExpectedVersion { get; init; }

    public ReminderSettingsInput ToInput() =>
        new(Enabled, Smtp.Host, Smtp.Port, Smtp.Security, Smtp.UserName, Smtp.Password, SenderName, SenderAddress, PublicBaseUrl, RunAt, Windows, OverdueRepeatDays);
}

/// <param name="Title">What happened ("Couldn’t reach smtp-relay.example.org on port 587").</param>
/// <param name="Advice">What to check.</param>
/// <param name="Technical">What the relay or the network said.</param>
public sealed record TestEmailProblem(EmailProblemKind Kind, string Title, string Advice, string Technical);

/// <summary>How a test email went: delivered to <see cref="To"/> (the relay accepted it), or the problem in plain words.</summary>
public sealed record TestEmailResponse(bool Delivered, string To, TestEmailProblem? Problem);

/// <summary>Who acknowledged a reminder, when, what they wrote, and the day it is quiet until (null: until it closes).</summary>
public sealed record ReminderAcknowledgementResponse(string By, DateTime At, string Note, DateOnly? QuietUntil)
{
    public static ReminderAcknowledgementResponse? From(ReminderAcknowledgement? acknowledgement) =>
        acknowledgement is null ? null : new(acknowledgement.By, acknowledgement.At, acknowledgement.Note, acknowledgement.QuietUntil);
}

/// <summary>A dashboard row's open reminder: its id, and the acknowledgement that quiets it (null while it is open).</summary>
public sealed record DashboardReminder(Guid Id, ReminderAcknowledgementResponse? Acknowledgement)
{
    public static DashboardReminder? From(ReminderMark? mark) => mark is null ? null : new(mark.Id, ReminderAcknowledgementResponse.From(mark.Acknowledgement));
}

/// <summary>A reminder's next one: the window (a date's, in days; 0 is the day itself) and the day it goes.</summary>
public sealed record NextReminderResponse(int? Window, DateOnly On);

/// <param name="State">delivered, failed (tried again at the next run), gaveUp, unconfirmed (a server stopped while sending; not sent again), withdrawn, pending or sending.</param>
/// <param name="Problem">The last failure, kept after a later try delivered it.</param>
public sealed record ReminderDeliveryResponse(string Email, string? Name, ReminderDeliveryState State, int Attempts, DateTime? LastTriedAt, DateTime? DeliveredAt, string? Problem);

/// <param name="Window">A reminder's or an acknowledgement's window (days; 0 is the day itself).</param>
/// <param name="Ordinal">Which of the item's reminders it was (1 for the first).</param>
/// <param name="QuietUntil">An acknowledgement's quiet day; null: until it closes.</param>
public sealed record ReminderEventResponse(DateTime At, ReminderEventKind Kind, int? Window, int? Ordinal, IReadOnlyList<ReminderDeliveryResponse> Deliveries, string? By, string? Note, DateOnly? QuietUntil);

/// <param name="By">The person whose change closed it; null when the daily run did.</param>
public sealed record ReminderClosureResponse(ReminderClosedReason Reason, DateTime At, string? By, DateOnly? ChangedTo);

/// <summary>A reminder on a record: a date (certificate, secret or watched date) or an overdue review.</summary>
/// <param name="Id">Null for one no reminder was about yet: acknowledging it opens it.</param>
/// <param name="Days">Days until the date (negative once passed); for a review, days overdue.</param>
/// <param name="Window">The window a date is in now (days; 0 is the day itself and after).</param>
/// <param name="Next">When the next reminder goes; null once its last has gone, or it closed.</param>
public sealed record ReminderResponse(
    Guid? Id,
    ReminderSubject Subject,
    string? FieldKey,
    Guid? ItemId,
    WatchKind? Kind,
    string Name,
    DateOnly DueOn,
    int Days,
    ReminderState State,
    int? Window,
    NextReminderResponse? Next,
    ReminderClosureResponse? Closed,
    IReadOnlyList<ReminderEventResponse> Events)
{
    public static ReminderResponse From(ReminderView view) => new(
        view.Id,
        view.Subject,
        view.FieldKey,
        view.ItemId,
        view.Kind,
        view.Name,
        view.DueOn,
        view.Days,
        view.State,
        view.Window,
        view.Next is { } next ? new NextReminderResponse(next.Window, next.On) : null,
        view.Closed is { } closed ? new ReminderClosureResponse(closed.Reason, closed.At, closed.By, closed.ChangedTo) : null,
        [.. view.Events.Select(e => new ReminderEventResponse(
            e.At,
            e.Kind,
            e.Window,
            e.Ordinal,
            [.. (e.Deliveries ?? []).Select(d => new ReminderDeliveryResponse(d.Email, d.Name, d.State, d.Attempts, d.LastTriedAt, d.DeliveredAt, d.Problem))],
            e.By,
            e.Note,
            e.QuietUntil))]);
}

public sealed record ReminderPersonResponse(string? Name, string? Email, RecordContactRole Role);

/// <param name="Open">How many of the component's reminders are open.</param>
public sealed record ComponentRemindersResponse(Guid Id, string Name, int Open);

/// <summary>A record's reminders (sub-project 5 spec 3 "5b").</summary>
/// <param name="RunAt">HH:mm, in the server's time zone (<paramref name="TimeZone"/>).</param>
/// <param name="Today">The UTC day days are counted from.</param>
/// <param name="Recipients">Its owner and internal support contacts with an address (a component's system's too).</param>
/// <param name="NeverEmailed">Its external contacts: they never get reminders.</param>
/// <param name="Items">Open and acknowledged reminders, soonest first, then closed ones, most recent first.</param>
/// <param name="Components">A system's components, each with its open reminders: components keep their own.</param>
public sealed record RecordRemindersResponse(
    bool Enabled,
    string RunAt,
    string TimeZone,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays,
    DateOnly Today,
    IReadOnlyList<ReminderPersonResponse> Recipients,
    IReadOnlyList<ReminderPersonResponse> NeverEmailed,
    IReadOnlyList<ReminderResponse> Items,
    IReadOnlyList<ComponentRemindersResponse> Components)
{
    public static RecordRemindersResponse From(RecordReminders r) => new(
        r.Enabled,
        r.RunAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
        r.TimeZone,
        r.Windows,
        r.OverdueRepeatDays,
        r.Today,
        [.. r.Recipients.Select(p => new ReminderPersonResponse(p.Name, p.Email, p.Role))],
        [.. r.NeverEmailed.Select(p => new ReminderPersonResponse(p.Name, p.Email, p.Role))],
        [.. r.Items.Select(ReminderResponse.From)],
        [.. r.Components.Select(c => new ComponentRemindersResponse(c.Id, c.Name, c.Open))]);
}

/// <summary>
/// Acknowledges a reminder: the record, and the reminder's subject as GET records/{id}/reminders or GET dashboard gives
/// it (a date's fieldKey, itemId and dueOn; a review's dueOn), with a note saying what was done.
/// </summary>
public sealed record AcknowledgeReminderRequest
{
    public required Guid RecordId { get; init; }

    public required ReminderSubject Subject { get; init; }

    public string? FieldKey { get; init; }

    public Guid? ItemId { get; init; }

    public required DateOnly DueOn { get; init; }

    /// <summary>Required, at most 500 characters.</summary>
    public string? Note { get; init; }

    public AcknowledgeInput ToInput() => new(RecordId, Subject, FieldKey, ItemId, DueOn, Note);
}

/// <param name="Window">A digest's window for this item (days; 0 is the day itself).</param>
/// <param name="Ordinal">Which of the item's reminders it was.</param>
public sealed record ReminderLogItemResponse(Guid ReminderId, Guid RecordId, RecordKind RecordKind, string RecordName, Guid SystemId, string SystemName, ReminderSubject Subject, WatchKind? Kind, string Name, DateOnly DueOn, int? Window, int? Ordinal);

/// <summary>A line of the Reminders log: a digest to one person, an acknowledgement, or a reminder that closed.</summary>
/// <param name="WillRetry">A digest not delivered yet that the next run tries again.</param>
public sealed record ReminderLogEntryResponse(
    DateTime At,
    ReminderLogKind Kind,
    IReadOnlyList<ReminderLogItemResponse> Items,
    string? Email,
    string? Name,
    ReminderDeliveryState? DeliveryState,
    int Attempts,
    string? Problem,
    bool WillRetry,
    string? By,
    string? Note,
    DateOnly? QuietUntil,
    ReminderClosedReason? Reason,
    DateOnly? ChangedTo)
{
    public static ReminderLogEntryResponse From(ReminderLogEntry e) => new(
        e.At,
        e.Kind,
        [.. e.Items.Select(i => new ReminderLogItemResponse(i.ReminderId, i.RecordId, i.RecordKind, i.RecordName, i.SystemId, i.SystemName, i.Subject, i.Kind, i.Name, i.DueOn, i.Window, i.Ordinal))],
        e.Email,
        e.Name,
        e.DeliveryState,
        e.Attempts,
        e.Problem,
        e.WillRetry,
        e.By,
        e.Note,
        e.QuietUntil,
        e.Reason,
        e.ChangedTo);
}

/// <summary>A page of the Reminders log, newest first, and the runs of the days it covers.</summary>
public sealed record ReminderLogResponse(IReadOnlyList<ReminderLogEntryResponse> Entries, int Total, int Page, int PageSize, IReadOnlyList<ReminderRunResponse> Runs)
{
    public static ReminderLogResponse From(ReminderLogPage page) =>
        new([.. page.Entries.Select(ReminderLogEntryResponse.From)], page.Total, page.Page, page.PageSize, [.. page.Runs.Select(ReminderRunResponse.From)]);
}
~~~~

In `src/Vitals.Api/Contracts/DashboardContracts.cs`, replace:

~~~~csharp
/// <param name="Severity">Critical within 7 days or past, warning within 30, upcoming within 90.</param>
/// <param name="Owner">The record's owner (a component without one: its system's), by name or else email.</param>
/// <param name="Contact">The first internal support contact who isn't the owner (a component without any: its system's).</param>
public sealed record DashboardExpiringItem(
    DashboardRecordSummary Record,
    string FieldKey,
~~~~

with:

~~~~csharp
/// <param name="Severity">Critical within 7 days or past, warning within 30, upcoming within 90.</param>
/// <param name="Owner">The record's owner (a component without one: its system's), by name or else email.</param>
/// <param name="Contact">The first internal support contact who isn't the owner (a component without any: its system's).</param>
/// <param name="Reminder">Its open reminder, when it has one, and the acknowledgement that quiets it.</param>
public sealed record DashboardExpiringItem(
    DashboardRecordSummary Record,
    string FieldKey,
~~~~

In `src/Vitals.Api/Contracts/DashboardContracts.cs`, replace:

~~~~csharp
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact)
{
    public static DashboardExpiringItem From(ExpiringRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.FieldKey, row.ItemId, row.Kind, row.Name, row.ExpiresOn, row.DaysLeft, row.Severity, row.Owner, row.Contact);
}

/// <param name="CountedFrom">The day the age counts from: the last review's, or the day the record was added.</param>
~~~~

with:

~~~~csharp
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact,
    DashboardReminder? Reminder)
{
    public static DashboardExpiringItem From(ExpiringRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.FieldKey, row.ItemId, row.Kind, row.Name, row.ExpiresOn, row.DaysLeft, row.Severity, row.Owner, row.Contact, DashboardReminder.From(row.Reminder));
}

/// <param name="CountedFrom">The day the age counts from: the last review's, or the day the record was added.</param>
~~~~

In `src/Vitals.Api/Contracts/DashboardContracts.cs`, replace:

~~~~csharp
/// <param name="CycleDays">The record's review cycle: its class's (a component's system's), or the default.</param>
/// <param name="OverdueDays">Days past <paramref name="NextReviewDue"/>, when it has passed.</param>
/// <param name="DueInDays">Days until <paramref name="NextReviewDue"/> (0: today), when it hasn't passed.</param>
public sealed record DashboardReviewItem(
    DashboardRecordSummary Record,
    string? Owner,
~~~~

with:

~~~~csharp
/// <param name="CycleDays">The record's review cycle: its class's (a component's system's), or the default.</param>
/// <param name="OverdueDays">Days past <paramref name="NextReviewDue"/>, when it has passed.</param>
/// <param name="DueInDays">Days until <paramref name="NextReviewDue"/> (0: today), when it hasn't passed.</param>
/// <param name="Reminder">An overdue review's open reminder, when it has one, and the acknowledgement that quiets it.</param>
public sealed record DashboardReviewItem(
    DashboardRecordSummary Record,
    string? Owner,
~~~~

In `src/Vitals.Api/Contracts/DashboardContracts.cs`, replace:

~~~~csharp
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays)
{
    public static DashboardReviewItem From(ReviewRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.Owner, row.LastReviewedAt, row.CountedFrom, row.AgeDays, row.CycleDays, row.NextReviewDue, row.OverdueDays, row.DueInDays);
}

/// <param name="Gaps">Required fields left empty (in the record's order), then a system's missing owner email, then its missing knowledge entries.</param>
~~~~

with:

~~~~csharp
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays,
    DashboardReminder? Reminder)
{
    public static DashboardReviewItem From(ReviewRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.Owner, row.LastReviewedAt, row.CountedFrom, row.AgeDays, row.CycleDays, row.NextReviewDue, row.OverdueDays, row.DueInDays, DashboardReminder.From(row.Reminder));
}

/// <param name="Gaps">Required fields left empty (in the record's order), then a system's missing owner email, then its missing knowledge entries.</param>
~~~~

Create `src/Vitals.Api/Endpoints/ReminderEndpoints.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;
using Vitals.Email;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Reminders (sub-project 5 spec 3 "5b", 4): a record's reminders for everyone who can read; acknowledging for Editors;
/// the settings, the test email and the log for Administrators.
/// </summary>
public static class ReminderEndpoints
{
    public const string GetReminderLogName = "GetReminderLog";

    public const string NoEmailMessage = "Your account has no email address, so there is nowhere to send a test. An Administrator can add one with the users API.";

    public static RouteGroupBuilder MapReminderEndpoints(this RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings/reminders").WithTags("Reminders").RequireAuthorization(Policies.CanAdminister);

        settings.MapGet("", async (ReminderSettingsService service, ReminderLog log, TimeProvider clock, VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken) =>
                TypedResults.Ok(ReminderSettingsResponse.From(await service.GetAsync(cancellationToken), await log.StatusAsync(cancellationToken), clock.LocalTimeZone.StandardName, await EmailOfAsync(db, user, cancellationToken))))
            .Produces<ReminderSettingsResponse>()
            .WithName("GetReminderSettings")
            .WithSummary("The Reminders settings with their version (the relay's password only as passwordSet), which of them the server's configuration sets, and how reminders stand: the last run, the next, digests waiting, the last 30 days.");

        settings.MapPut("", async (ReminderSettingsRequest request, ReminderSettingsService service, ReminderLog log, TimeProvider clock, VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken) =>
            {
                if (request.ExpectedVersion is not { } version)
                {
                    return ApiResults.ValidationProblem([new FieldError("expectedVersion", "Send the version you read.")]);
                }

                var result = await service.UpdateAsync(request.ToInput(), version, cancellationToken);
                if (!result.IsOk)
                {
                    return ApiResults.Problem(result);
                }

                return TypedResults.Ok(ReminderSettingsResponse.From(result.Value, await log.StatusAsync(cancellationToken), clock.LocalTimeZone.StandardName, await EmailOfAsync(db, user, cancellationToken)));
            })
            .Produces<ReminderSettingsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateReminderSettings")
            .WithSummary("Saves the Reminders settings the configuration doesn't set. Turning reminders on needs the relay's host, the sender's address and the public address; signing in needs STARTTLS or TLS; smtp.password null keeps it, empty removes it, and a changed relay needs it again. expectedVersion must be the version read, or the save is a 409 carrying currentVersion.");

        settings.MapPost("/test", async (ReminderSettingsRequest request, ReminderSettingsService service, ExportThemeService theme, IEmailSender sender, TimeProvider clock, VitalsDbContext db, ICurrentUser user, ILoggerFactory loggers, CancellationToken cancellationToken) =>
            {
                if (await EmailOfAsync(db, user, cancellationToken) is not { } to)
                {
                    return ApiResults.ValidationProblem([new FieldError("to", NoEmailMessage)]);
                }

                var sending = await service.SendingAsync(request.ToInput(), cancellationToken);
                if (!sending.IsOk)
                {
                    return ApiResults.Problem(sending);
                }

                var (relay, from, baseUrl) = (sending.Value.Relay, sending.Value.Sender, sending.Value.PublicBaseUrl);
                var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), clock.LocalTimeZone).DateTime);
                var message = DigestRenderer.RenderTest(day, user.DisplayName, relay.Host, relay.Port, (await theme.GetAsync(cancellationToken)).Theme.OrganizationName, baseUrl);
                try
                {
                    await using var connection = await sender.ConnectAsync(relay, cancellationToken);
                    await connection.SendAsync(new EmailMessage(from, new EmailAddress(to, user.DisplayName), message.Subject, message.Text, message.Html), cancellationToken);
                }
                catch (EmailException ex)
                {
                    loggers.CreateLogger(typeof(ReminderEndpoints)).LogWarning("A test email through {Relay} failed: {Problem}", relay, ex.Problem.Line);
                    return Results.Ok(new TestEmailResponse(false, to, new TestEmailProblem(ex.Problem.Kind, ex.Problem.Title, ex.Problem.Advice, ex.Problem.Technical)));
                }

                loggers.CreateLogger(typeof(ReminderEndpoints)).LogInformation("{User} sent a test email through {Relay}.", user.DisplayName, relay);
                return Results.Ok(new TestEmailResponse(true, to, null));
            })
            .Produces<TestEmailResponse>()
            .ProducesValidationProblem()
            .WithName("SendTestReminderEmail")
            .WithSummary("Sends a test email to the signed-in Administrator's address, through the relay on the page (saved or not; configured values win). The answer says whether the relay took it, or what went wrong in plain words. 400 when the account has no email (to) or the page lacks what sending needs.");

        api.MapGet("/records/{id:guid}/reminders", async (Guid id, ReminderService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ForRecordAsync(id, cancellationToken), RecordRemindersResponse.From))
            .WithTags("Reminders")
            .Produces<RecordRemindersResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetRecordReminders")
            .WithSummary("A record's reminders: who they go to (never its external contacts), each date or overdue review with where it stands, its next reminder and its history (what went to whom and how each delivery went, acknowledgements with their notes, its closing), and a system's components.");

        api.MapPost("/reminders/acknowledge", async (AcknowledgeReminderRequest request, ReminderService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.AcknowledgeAsync(request.ToInput(), cancellationToken), ReminderResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .WithTags("Reminders")
            .Produces<ReminderResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("AcknowledgeReminder")
            .WithSummary("Acknowledges a reminder with a note (required, at most 500 characters): quiet until its next window (a date's) or for the overdue repeat (a review). 409 when there is nothing to acknowledge (the date changed, it is further off than the first window, the review isn't overdue, the record is archived).");

        api.MapGet("/reminders", async (
                    ReminderLog log,
                    CancellationToken cancellationToken,
                    string? record = null,
                    string? person = null,
                    string? state = null,
                    int days = 7,
                    int page = 1,
                    int pageSize = 25) =>
            {
                ReminderLogState? parsed = null;
                if (!string.IsNullOrWhiteSpace(state))
                {
                    if (!Enum.TryParse<ReminderLogState>(state.Trim(), ignoreCase: true, out var value) || !Enum.IsDefined(value) || int.TryParse(state, out _))
                    {
                        return ApiResults.ValidationProblem([new FieldError("state", "Choose delivered, notDelivered, acknowledged or closed.")]);
                    }

                    parsed = value;
                }

                return ApiResults.Ok(await log.GetAsync(new ReminderLogQuery(record, person, parsed, days, page, pageSize), cancellationToken), ReminderLogResponse.From);
            })
            .RequireAuthorization(Policies.CanAdminister)
            .WithTags("Reminders")
            .Produces<ReminderLogResponse>()
            .ProducesValidationProblem()
            .WithName(GetReminderLogName)
            .WithSummary("The Reminders log, newest first: every digest (to whom, how it went, its tries and the problem), acknowledgement and closing in the last days (7, 30, 90 or 365), with the runs of those days. Filters: record (text in a record's or system's name), person (text in an address or a name), state (delivered, notDelivered, acknowledged, closed); page from 1, pageSize 1 to 100 (25 unless set).");

        return api;
    }

    /// <summary>The signed-in person's account email, or null.</summary>
    private static async Task<string?> EmailOfAsync(VitalsDbContext db, ICurrentUser user, CancellationToken cancellationToken)
    {
        if (user.UserId is not { } id)
        {
            return null;
        }

        var email = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }
}
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
using Vitals.Api.Endpoints;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Core.Fields;

namespace Vitals.Api.Http;
~~~~

with:

~~~~csharp
using Vitals.Api.Endpoints;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Core.Fields;

namespace Vitals.Api.Http;
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp

                ListAuditFilters(operation, metadata);
                ListSearchKinds(operation, metadata);
                return Task.CompletedTask;
            });
        });
~~~~

with:

~~~~csharp

                ListAuditFilters(operation, metadata);
                ListSearchKinds(operation, metadata);
                ListReminderLogStates(operation, metadata);
                return Task.CompletedTask;
            });
        });
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
            {
                parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            }
        }
    }

~~~~

with:

~~~~csharp
            {
                parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            }
        }
    }

    /// <summary>The Reminders log's <c>state</c> filter lists the states it accepts; it stays a string in the handler, so a wrong one gets a 400 that says what to use.</summary>
    private static void ListReminderLogStates(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        if (metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName != ReminderEndpoints.GetReminderLogName || operation.Parameters is null)
        {
            return;
        }

        foreach (var parameter in operation.Parameters.OfType<OpenApiParameter>().Where(p => p.Name == "state"))
        {
            parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. Enum.GetNames<ReminderLogState>().Select(n => (JsonNode)JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(n))!)] };
        }
    }

~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
api.MapBulkExportEndpoints();
api.MapSearchEndpoints();
api.MapDashboardEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

with:

~~~~csharp
api.MapBulkExportEndpoints();
api.MapSearchEndpoints();
api.MapDashboardEndpoints();
api.MapReminderEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   907, Skipped:     0, Total:   907
Passed!  - Failed:     0, Passed:   908, Skipped:     0, Total:   908
~~~~

- [ ] **Step 5: Regenerate the client's types**

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/DashboardContracts.cs src/Vitals.Api/Contracts/ReminderContracts.cs src/Vitals.Api/Endpoints/ReminderEndpoints.cs src/Vitals.Api/Http/OpenApiSetup.cs src/Vitals.Api/Program.cs src/Vitals.Data/Reminders/ReminderLog.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add client/src/app/dashboard/testing.ts tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/ReminderEndpointsTests.cs
git commit -q -F - <<'EOF'
feat(api): reminder endpoints: the settings and a test email (Administrators), a record's reminders (Readers), acknowledging (Editors), the log (Administrators), and the dashboard's rows with their reminders; client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Plan 2 checks

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   907, Skipped:     0, Total:   907
Passed!  - Failed:     0, Passed:   908, Skipped:     0, Total:   908
      Tests  763 passed (763)
src/app/api/schema.d.ts matches the API.
~~~~

- The six .NET test projects pass with these counts and 0 warnings; the client's types match the API and its tests still pass.
- Then plan 3, on the same branch.

## Next: plan 3 (the screens)

`2026-10-08-sub-project-5b-3-reminder-screens.md`: Acknowledge on the dashboard and the record page, each record's Reminders section and the plate's tag, the email's Acknowledge link, the Reminder settings and Reminders log pages from the account menu, end-to-end tests with a mail relay of the test's own, and the README and design log for the three plans. It ends with sub-project 5b's exit criteria and "Status at merge".
