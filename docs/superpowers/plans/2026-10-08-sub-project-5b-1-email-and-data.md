# VITALS sub-project 5b, plan 1: email, the reminders' settings, tables and planner. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The foundations of sub-project 5b, reminders (spec 5 section 3 "5b", and sections 4 to 6 where they apply): a small `Vitals.Email` project that sends through an SMTP relay with MailKit (MIT, pinned) and renders the reminder digest exactly as the approved sample; the Reminders settings (on or off, the relay, the sender, the public address, the run time, the windows and the overdue repeat), with the relay's password encrypted at rest, never returned and redacted in the audit log, and configuration first; the reminders' tables (the `Reminders` migration, both providers); and the pure planner that decides what is due, to whom, and what opens and closes. Plan 2 (`2026-10-08-sub-project-5b-2-reminder-run.md`) runs it each day on one server and adds the endpoints; plan 3 (`2026-10-08-sub-project-5b-3-reminder-screens.md`) the screens.

**Architecture:**
- **Email (Tasks 1 and 3):** `src/Vitals.Email` (new): `IEmailSender` and `MailKitEmailSender` (one connection, one address a message, failures as `EmailProblem` in plain words), `DigestRenderer` (the digest and the test email, text and HTML). `tests/Vitals.Email.Tests` (new), with an SMTP server in the test process.
- **Settings (Task 2):** `Vitals.Data/Reminders/ReminderSettingsService` (stored in `AppSettings`, the password in a row of its own encrypted by `SecretProtector.EncryptSetting`, redacted by `AuditCapture`; `Reminders:*` configuration first).
- **Tables (Task 4):** `ReminderItems`, `ReminderAcknowledgements` (audited), `ReminderDeliveries`, `ReminderDeliveryItems`, `ReminderRuns`; the `Reminders` migration; client types regenerated (the audit log's entity types).
- **Planner (Task 5):** `Vitals.Data/Reminders/ReminderPlanner` (pure).

**Tech Stack:** .NET 10, EF Core 10 (SQLite and SQL Server), xUnit, as before; **MailKit 4.18.1** (new, MIT; with MimeKit 4.18.1 and BouncyCastle.Cryptography 2.7.0, MIT).

**Spec:** spec 5 (`docs/superpowers/specs/2026-10-08-vitals-dashboard-reminders-design.md`) section 3 "5b", and sections 4 (architecture), 5 (errors and safety) and 6 (testing) where they apply. **Samples (approved by Michael on 2026-10-08):** `docs/design-samples/sub-project-5/reminder-email.html` (the digest, HTML and plain text), `acknowledge.html`, `reminders-admin.html`. **Earlier plans:** the 5a plans (`2026-10-08-sub-project-5a-1-dashboard-api.md`, `-2-dashboard-screens.md`, "Next: sub-project 5b") and the multi-server plans (`2026-10-07-multi-server-1-storage.md`, `-2-servers.md`: leases, startup).

**Out of scope here:** the daily run, the job, the endpoints (plan 2); the screens (plan 3).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| MailKit (MIT, pinned) behind `IEmailSender`, with a test double in tests; its version and licence checked (spec 5 sections 3, 4 and 7; the brief) | Task 1, Decision 96 (4.18.1, MIT; MimeKit 4.18.1 and BouncyCastle.Cryptography 2.7.0, MIT; no known vulnerabilities) |
| Never send real email: tests use a fake SMTP server (the brief) | Task 1's `FakeSmtpServer` (in the test process, 127.0.0.1, a port the system picks); plan 2's fake sender; plan 3's in-test sink |
| The settings: on/off, the SMTP relay (host, port, TLS mode, optional user name and password), the sender name and address, the public base URL, the run time, windows and overdue repeat days; configuration can still set them (spec 5 section 3) | Task 2, Decision 97 |
| The SMTP password encrypted at rest, never returned or logged, redacted in the audit log; the design log's note that it must be redacted before this sub-project (spec 5 section 5) | Task 2 (AES-256-GCM under the secret values' key, bound to its row; `passwordSet` only; `{"password":{"redacted":true}}` in the audit log; `SmtpRelay` leaves it out of `ToString` and JSON), Decision 97 |
| One digest per recipient, items grouped by system, each with its kind, name, date, days left or overdue age, a link to the record and an Acknowledge link; HTML and plain text, as the sample (spec 5 section 3; the brief) | Task 3 (byte for byte the sample's own output), Decision 98 |
| Email links sign in normally, with no bypass of authentication (the brief) | Task 3: links carry no token (Decision 98); plan 3 opens them like any link |
| One migration for 5b's tables, both providers (spec 5 section 4) | Task 4, `Reminders`, Decision 99 |
| The planner's rules: each window, already-expired items, items that skip windows (created at 20 days left), acknowledged items returning at the next window, renewals closing items, overdue repeats; recipients: owner and internal contacts, never external (spec 5 sections 3 and 6) | Task 5, Decision 100 |
| An independent review of the plans and code while they were written, with a security lens (the brief) | Done; its findings are folded in (Decision 112, in plan 3) |
| Exit criteria are the plans' own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | Plan 3's "Sub-project 5b exit criteria" |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing the 5a plans' (82 to 95). Plan 2 continues with 101 to 104 and plan 3 with 105 to 112; plan 3's last task records 96 to 112 in `docs/design-log.md`.

96. **`Vitals.Email`, MailKit 4.18.1 pinned** (Task 1). The project references MailKit only (MimeKit comes with it); `Directory.Packages.props` pins `MailKit` to `4.18.1` (central package management, as every package). `IEmailSender.ConnectAsync(relay)` connects (STARTTLS when asked, TLS from the first byte when asked; none only when chosen), signs in when there is a user name, and gives an `IEmailConnection` that sends one `EmailMessage` (from, one to, subject, text and HTML) at a time, with `Auto-Submitted: auto-generated` and `X-Auto-Response-Suppress: All`. Every failure is an `EmailException` with an `EmailProblem`: its kind (unreachable, not found, refused, TLS, no STARTTLS, no sign-in offered, sign-in refused, sender refused, recipient refused, message refused, failed), a title and advice in plain words, the technical line the relay or the network gave (never the password), and whether it ends the connection (a refused recipient doesn't). Addresses are checked before the relay sees them; a relay that doesn't answer gives up after 30 seconds. *Why:* spec 5 section 4; a digest to one person must not fail everyone's; an Administrator must be able to act on a failure.
97. **The settings, the password, the configuration** (Task 2). Stored as one `AppSettings` row (`Reminders`), defaults off, port 587, STARTTLS, "VITALS", 07:00, windows 90, 30 and 7 (where they always were, `ExpiryReminderWindows`), repeat 7 days (1 to 90). A change needs the version read (`Versions.Reminders`); a change to the windows also changes the general settings' version, which hold them. The password: a row of its own, `Reminders:SmtpPassword`, encrypted with AES-256-GCM under the secret values' active key, with `vitals-setting-v1:Reminders:SmtpPassword` as associated data so it can't be moved to another row; `null` keeps it, `""` removes it, anything else replaces it; never returned (`PasswordSet`) and recorded in the audit log as `{"password":{"redacted":true}}`. A saved password goes only to the relay it was saved for: a request that changes the host, port, security or user name without a password (or its removal) is refused with "The relay changed, so enter its password again, or remove it". A password in the configuration is used only when the host, port, security and user name are configured too (otherwise it is ignored and named in `ConfigurationProblems`), so the page can't point it at another server. Signing in needs STARTTLS or TLS. Turning reminders on needs the relay's host, the sender's address and the public address (`http` or `https`, no query). `Reminders:*` in the configuration win (`Reminders:Enabled`, `Reminders:Smtp:Host`, `:Port`, `:Security`, `:UserName`, `:Password`, `Reminders:SenderName`, `:SenderAddress`, `:PublicBaseUrl`, `:RunAt`, `:Windows` as a list or `90,30,7`, `:OverdueRepeatDays`): they are `Configured`, kept as stored when the page saves, and one that isn't valid is left out and named in `ConfigurationProblems`. `SendingAsync` gives the relay, the sender and the public address in force, or from the page's draft for a test email (the saved password only to the saved relay). *Why:* spec 5 sections 3 and 5; the review (Decision 112) asked for the relay binding (for a configured password too) and for TLS under a sign-in.
98. **The digest** (Task 3). Ported from the approved sample's script, so the golden files (Marcus Lee's digest, as the sample renders it) are matched byte for byte. Subject: "VITALS: 3 things need attention on Harbor HR and 1 other system" (names cut at 60 characters); text wrapped at 72 characters; HTML in tables with Direction A's colours inline and `color-scheme: light only`. Each item: the kind, its name and record, the days left or overdue, the date, which reminder it is and when the next goes, "Acknowledge" (`{public address}/systems/{id}?acknowledge={reminder id}`, or `/components/`) and "Open record". Everything a record holds is HTML-escaped and made one line; a footer says why the person got it and that the links sign in first. The digest's date is the server's local day; the test email ("VITALS test email") says who sent it and through which relay. *Why:* the approved sample; links grant nothing, as the brief asks.
99. **The tables** (Task 4). `ReminderItems`: the record and its system, the subject (`Expiry` with field key, item id, kind and name, or `Review`), the due date, `OpenKey` (unique; null once closed), what went (`SentWindow`, `SentCount`, `LastSentOn`), `AcknowledgedWindow`, `QuietUntil`, and the closing (`ClosedAt`, `ClosedReason`: renewed, removed, reviewed, rescheduled, archived; `ClosedBy`, `ChangedTo`). `ReminderAcknowledgements`: the item, who (id and name), when, the note (500), the window and the quiet day; audited as `ReminderAcknowledgement`. `ReminderDeliveries`: the run, the address (indexed, for the log) and name, the subject, text and HTML as rendered, the state (Pending, Sending, Delivered, Failed, GaveUp, Unconfirmed, Withdrawn), tries, the last try, when delivered and the problem. `ReminderDeliveryItems`: the digest, the item, the window and which reminder of the item it was. `ReminderRuns`: the day (unique), the server and its lease, start and finish, the state and counts, the problem. Restrict foreign keys; only acknowledgements are audited. *Why:* spec 5 section 4; the log and each record's history are read from them.
100. **The planner** (Task 5). Pure and tested without a database or a clock. Days are UTC days, as the dashboard's. Windows: a date has crossed a window when it is that many days away or fewer, and the day itself (window 0) once it is today or past; it is due at the smallest window crossed unless a reminder went, or an acknowledgement was made, at that window or a smaller one (so a date first seen at 20 days gets the 30-day reminder only, and an acknowledgement at 30 days quiets it until 7). Reviews: due once `NextReviewDue` has passed, then every repeat after the last reminder, or after an acknowledgement's quiet day. Items open the first time their date reaches a window or their review goes overdue; close when the record is archived, the date changes (renewed) or goes (removed), or the review date moves to today or later (rescheduled); move (keeping their reminders) when an overdue review's date moves but is still past. Recipients: an allowlist of roles, the owner and internal support contacts with a valid address, a component's system's too, lower case, taken once, the owner first; external contacts never. An item with nobody to send to stays due. *Why:* spec 5 section 3 "5b"; the review (Decision 112) asked for an allowlist rather than leaving external contacts out.

## Conventions for every task

- Start from `main` (74e4a22, after PR #38, the 5a dashboard) on a new branch: `git switch -c feature/5b-reminders`. Commit the three plans first: `git add docs/superpowers/plans/2026-10-08-sub-project-5b-*.md && git commit -q -m "docs: the 5b plans (reminders)"` (with your own `Co-Authored-By` trailer). Plans 1 to 3 are one pull request; plan 3's last task fills in "Status at merge".
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Requirements"), after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Task 4) does.
- A test that doesn't compile fails its run, so a task's "see them fail" step shows the first compile errors.
- **Never real email:** every test sends to an SMTP server in its own process on 127.0.0.1, or to a fake sender; no setting or test names a real relay.
- The API's tests count days from the real UTC date, as the API does: don't run them across midnight UTC.
- **Counts at the start** (main at 74e4a22): Search 112, Export 191, Core 578, Data 797, Api 888 tests; the client 763; Playwright 106. The expected outputs below show each task's counts; Task 1 adds a sixth .NET test project, Email.

## File map (created or changed in this plan)

```
Directory.Packages.props, Vitals.slnx                                         MailKit pinned; the two new projects
src/Vitals.Email/ (new)                                                       EmailMessage, EmailProblem, IEmailSender, MailKitEmailSender,
                                                                                Digest, DigestRenderer
src/Vitals.Data/Reminders/ (new)                                              ReminderSettings, ReminderSettingsService, ReminderPlanner
src/Vitals.Data/Secrets/SecretProtector.cs, Audit/AuditCapture.cs,
  Settings/SettingsService.cs, Versions.cs, Vitals.Data.csproj,
  ServiceCollectionExtensions.cs                                              the password's encryption and redaction; shared window checks
src/Vitals.Data/Entities/ReminderEntities.cs, Configurations/ReminderConfigurations.cs,
  VitalsDbContext.cs, Audit/AuditEntityTypes.cs, Audit/AuditService.cs        the reminders' tables
src/Vitals.Api/Endpoints/AuditEndpoints.cs                                    the acknowledgement in the audit log's summaries
src/Vitals.Data.Sqlite/Migrations, src/Vitals.Data.SqlServer/Migrations      the Reminders migration (generated)
client/src/app/api/schema.d.ts                                               regenerated
tests/Vitals.Email.Tests/ (new), tests/…                                      the tests of each task
```

---

### Task 1: `Vitals.Email`: sending through an SMTP relay

Decision 96. A small project of its own (spec 5 section 4: "`Vitals.Email` (new, small): `IEmailSender`, the MailKit sender, and the digest renderer"). MailKit 4.18.1 is pinned in `Directory.Packages.props` (MIT, as is MimeKit 4.18.1, which it brings with BouncyCastle.Cryptography 2.7.0, MIT too; `dotnet list package --vulnerable` finds nothing). `IEmailSender.ConnectAsync` opens one connection to the relay (`SmtpRelay`: host, port, None, STARTTLS or TLS, an optional user name and password; its `ToString` and JSON leave the password out), and `IEmailConnection.SendAsync` sends one message to one address, so a refused address fails only its own message. Every failure is an `EmailException` carrying an `EmailProblem` in plain words: what happened, what to do, what the relay or the network said, and whether the connection is still usable. Messages say they were sent automatically (`Auto-Submitted`), and the sender checks addresses before it talks to the relay. The tests run an SMTP server in the test process on 127.0.0.1 (`FakeSmtpServer`: sign-in, refused recipients, a relay that never answers), so nothing leaves the machine.

**Files:**
- Create: `src/Vitals.Email/EmailMessage.cs`, `src/Vitals.Email/EmailProblem.cs`, `src/Vitals.Email/IEmailSender.cs`, `src/Vitals.Email/MailKitEmailSender.cs`, `src/Vitals.Email/Vitals.Email.csproj`
- Modify: `Directory.Packages.props`, `Vitals.slnx`
- Test: `tests/Vitals.Email.Tests/MailKitEmailSenderTests.cs`, `tests/Vitals.Email.Tests/Support/FakeSmtpServer.cs`, `tests/Vitals.Email.Tests/Vitals.Email.Tests.csproj`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Email.Tests/Vitals.Email.Tests.csproj`:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Email\Vitals.Email.csproj" />
  </ItemGroup>
</Project>
~~~~

Create `tests/Vitals.Email.Tests/Support/FakeSmtpServer.cs`:

~~~~csharp
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MimeKit;

namespace Vitals.Email.Tests.Support;

/// <summary>A message the fake relay accepted: who it was from and to on the envelope, and what was sent.</summary>
public sealed record ReceivedMessage(string MailFrom, IReadOnlyList<string> Recipients, string Data)
{
    public MimeMessage Mime => MimeMessage.Load(new MemoryStream(Encoding.UTF8.GetBytes(Data)));
}

/// <summary>
/// A mail relay for tests, on a free port of 127.0.0.1, that speaks just enough SMTP for MailKit: EHLO, AUTH PLAIN (when
/// <see cref="UserName"/> is set), MAIL, RCPT, DATA, RSET, NOOP and QUIT. It never sends anything anywhere: what it
/// accepts is kept in <see cref="Messages"/>. Recipients in <see cref="RefusedRecipients"/> get 550; with
/// <see cref="Silent"/> it accepts connections and never answers. Shared with the API's tests (linked there).
/// </summary>
public sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _accepting;

    public FakeSmtpServer()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = AcceptAsync();
    }

    public int Port { get; }

    /// <summary>When set, sign-in is offered (AUTH PLAIN) and required, and only this user name and <see cref="Password"/> pass.</summary>
    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Addresses the relay refuses with 550 5.1.1, ignoring case.</summary>
    public ConcurrentDictionary<string, bool> RefusedRecipients { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Accepts connections and never says a word.</summary>
    public bool Silent { get; set; }

    public ConcurrentQueue<ReceivedMessage> Messages { get; } = new();

    /// <summary>The user names and passwords sign-ins were tried with, in order.</summary>
    public ConcurrentQueue<(string UserName, string Password)> SignIns { get; } = new();

    public int Connections => _connections;

    private int _connections;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try
        {
            await _accepting;
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
        }

        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            Interlocked.Increment(ref _connections);
            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var _ = client;
        try
        {
            if (Silent)
            {
                await Task.Delay(Timeout.Infinite, _stop.Token);
                return;
            }

            var stream = client.GetStream();
            using var reader = new StreamReader(stream, new UTF8Encoding(false));
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 fake.relay ESMTP ready");
            var signedIn = UserName is null;
            string? from = null;
            var recipients = new List<string>();
            while (await reader.ReadLineAsync(_stop.Token) is { } line)
            {
                var verb = line.Split(' ')[0].ToUpperInvariant();
                switch (verb)
                {
                    case "EHLO":
                        await writer.WriteLineAsync(UserName is null ? "250-fake.relay\r\n250 8BITMIME" : "250-fake.relay\r\n250-AUTH PLAIN\r\n250 8BITMIME");
                        break;
                    case "HELO":
                        await writer.WriteLineAsync("250 fake.relay");
                        break;
                    case "AUTH":
                        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        var response = parts.Length > 2 ? parts[2] : null;
                        if (response is null)
                        {
                            await writer.WriteLineAsync("334 ");
                            response = await reader.ReadLineAsync(_stop.Token) ?? string.Empty;
                        }

                        var plain = Encoding.UTF8.GetString(Convert.FromBase64String(response)).Split('\0');
                        SignIns.Enqueue((plain[1], plain[2]));
                        signedIn = plain[1] == UserName && plain[2] == Password;
                        await writer.WriteLineAsync(signedIn ? "235 2.7.0 Authentication successful" : "535 5.7.8 Authentication credentials invalid");
                        break;
                    case "MAIL":
                        if (!signedIn)
                        {
                            await writer.WriteLineAsync("530 5.7.0 Authentication required");
                            break;
                        }

                        from = Address(line);
                        recipients.Clear();
                        await writer.WriteLineAsync("250 2.1.0 Sender OK");
                        break;
                    case "RCPT":
                        var to = Address(line);
                        if (RefusedRecipients.ContainsKey(to))
                        {
                            await writer.WriteLineAsync("550 5.1.1 No such mailbox");
                            break;
                        }

                        recipients.Add(to);
                        await writer.WriteLineAsync("250 2.1.5 Recipient OK");
                        break;
                    case "DATA":
                        await writer.WriteLineAsync("354 Send the message, end with <CRLF>.<CRLF>");
                        var data = new StringBuilder();
                        while (await reader.ReadLineAsync(_stop.Token) is { } dataLine && dataLine != ".")
                        {
                            data.Append(dataLine.StartsWith("..", StringComparison.Ordinal) ? dataLine[1..] : dataLine).Append("\r\n");
                        }

                        Messages.Enqueue(new ReceivedMessage(from ?? string.Empty, [.. recipients], data.ToString()));
                        recipients.Clear();
                        await writer.WriteLineAsync("250 2.0.0 Queued");
                        break;
                    case "RSET":
                        from = null;
                        recipients.Clear();
                        await writer.WriteLineAsync("250 2.0.0 OK");
                        break;
                    case "NOOP":
                        await writer.WriteLineAsync("250 2.0.0 OK");
                        break;
                    case "QUIT":
                        await writer.WriteLineAsync("221 2.0.0 Bye");
                        return;
                    default:
                        await writer.WriteLineAsync("502 5.5.2 Command not recognized");
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or SocketException)
        {
            // The client went, or the test is over.
        }
    }

    /// <summary>The address between the angle brackets of a MAIL FROM or RCPT TO line.</summary>
    private static string Address(string line)
    {
        var start = line.IndexOf('<', StringComparison.Ordinal);
        var end = line.IndexOf('>', start + 1);
        return start >= 0 && end > start ? line[(start + 1)..end] : string.Empty;
    }
}
~~~~

Create `tests/Vitals.Email.Tests/MailKitEmailSenderTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Sockets;
using Vitals.Email.Tests.Support;

namespace Vitals.Email.Tests;

/// <summary>The MailKit sender against a fake relay on this machine: nothing is ever sent anywhere else.</summary>
public sealed class MailKitEmailSenderTests : IAsyncDisposable
{
    private static readonly EmailAddress Sender = new("vitals@riverton.example", "VITALS");

    private readonly FakeSmtpServer _relay = new();
    private readonly MailKitEmailSender _sender = new(TimeSpan.FromSeconds(2));

    public ValueTask DisposeAsync() => _relay.DisposeAsync();

    private SmtpRelay Relay(string? userName = null, string? password = null) => new("127.0.0.1", _relay.Port, SmtpSecurity.None, userName, password);

    private static EmailMessage Message(string to, string subject = "VITALS: 1 thing needs attention on Harbor HR", string? name = "Marcus Lee") =>
        new(Sender, new EmailAddress(to, name), subject, "Hello Marcus,\n\nThe text part.", "<p>Hello Marcus,</p><p>The HTML part.</p>");

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Fact]
    public async Task A_message_goes_as_plain_text_and_html_to_one_recipient_marked_as_automatic()
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example"));
        }

        var received = Assert.Single(_relay.Messages);
        Assert.Equal("vitals@riverton.example", received.MailFrom);
        Assert.Equal(["marcus.lee@riverton.example"], received.Recipients);
        var mime = received.Mime;
        Assert.Equal("VITALS: 1 thing needs attention on Harbor HR", mime.Subject);
        Assert.Equal("\"VITALS\" <vitals@riverton.example>", mime.From.ToString());
        Assert.Equal("\"Marcus Lee\" <marcus.lee@riverton.example>", mime.To.ToString());
        Assert.Equal("auto-generated", mime.Headers["Auto-Submitted"]);
        Assert.Equal("multipart/alternative", mime.Body!.ContentType.MimeType);
        Assert.Contains("The text part.", mime.TextBody, StringComparison.Ordinal);
        Assert.Contains("<p>The HTML part.</p>", mime.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_connection_sends_several_messages()
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example"));
            await connection.SendAsync(Message("dana.whitfield@riverton.example", name: "Dana Whitfield"));
        }

        Assert.Equal(["marcus.lee@riverton.example", "dana.whitfield@riverton.example"], _relay.Messages.Select(m => m.Recipients.Single()));
        Assert.Equal(1, _relay.Connections);
    }

    [Fact]
    public async Task It_signs_in_with_the_user_name_and_password()
    {
        (_relay.UserName, _relay.Password) = ("svc-vitals-mail", "relay-pass-1");

        await using (var connection = await _sender.ConnectAsync(Relay("svc-vitals-mail", "relay-pass-1")))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example"));
        }

        Assert.Equal(("svc-vitals-mail", "relay-pass-1"), Assert.Single(_relay.SignIns));
        Assert.Single(_relay.Messages);
    }

    [Fact]
    public async Task A_refused_sign_in_says_so_without_the_password()
    {
        (_relay.UserName, _relay.Password) = ("svc-vitals-mail", "relay-pass-1");

        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay("svc-vitals-mail", "wrong-pass-9")))).Problem;

        Assert.Equal((EmailProblemKind.SignIn, "The relay refused the sign-in"), (problem.Kind, problem.Title));
        Assert.Contains("535", problem.Technical, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong-pass-9", problem.Title + problem.Advice + problem.Technical + problem.Line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_user_name_for_a_relay_without_sign_in_says_so()
    {
        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay("svc-vitals-mail", "relay-pass-1")))).Problem;

        Assert.Equal((EmailProblemKind.SignIn, "The relay doesn’t offer sign-in"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task A_port_nobody_listens_on_cant_be_reached()
    {
        var port = FreePort();

        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(new SmtpRelay("127.0.0.1", port, SmtpSecurity.None)))).Problem;

        Assert.Equal((EmailProblemKind.Unreachable, $"Couldn’t reach 127.0.0.1 on port {port}"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task A_relay_that_never_answers_times_out()
    {
        _relay.Silent = true;

        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay()))).Problem;

        Assert.Equal((EmailProblemKind.Unreachable, "Connection timed out"), (problem.Kind, problem.Technical));
        Assert.StartsWith("Nothing answered within 2 seconds.", problem.Advice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_name_that_doesnt_resolve_is_not_found()
    {
        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(new SmtpRelay("relay.vitals-test.invalid", 25, SmtpSecurity.None)))).Problem;

        Assert.Equal((EmailProblemKind.HostNotFound, "Couldn’t find relay.vitals-test.invalid"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task Starttls_from_a_relay_that_doesnt_offer_it_says_so()
    {
        var problem = (await Assert.ThrowsAsync<EmailException>(() => _sender.ConnectAsync(Relay() with { Security = SmtpSecurity.StartTls }))).Problem;

        Assert.Equal((EmailProblemKind.Secure, $"127.0.0.1 doesn’t offer STARTTLS on port {_relay.Port}"), (problem.Kind, problem.Title));
    }

    [Fact]
    public async Task A_refused_recipient_fails_that_message_only()
    {
        _relay.RefusedRecipients["fleet@riverton.example"] = true;

        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            var problem = (await Assert.ThrowsAsync<EmailException>(() => connection.SendAsync(Message("fleet@riverton.example")))).Problem;
            Assert.Equal((EmailProblemKind.Recipient, "The relay refused fleet@riverton.example", "550 5.1.1 No such mailbox", false), (problem.Kind, problem.Title, problem.Technical, problem.EndsConnection));
            Assert.Equal("The relay refused fleet@riverton.example: 550 5.1.1 No such mailbox", problem.Line);

            await connection.SendAsync(Message("rob.tanaka@riverton.example"));
        }

        Assert.Equal("rob.tanaka@riverton.example", Assert.Single(_relay.Messages).Recipients.Single());
    }

    [Fact]
    public async Task Line_breaks_in_a_subject_or_a_name_never_make_headers_or_recipients()
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            await connection.SendAsync(Message("marcus.lee@riverton.example", "Harbor HR\r\nBcc: evil@attacker.example", "Marcus\r\nCc: evil@attacker.example"));
        }

        var received = Assert.Single(_relay.Messages);
        Assert.Equal(["marcus.lee@riverton.example"], received.Recipients);
        Assert.DoesNotContain(received.Data.Split("\r\n"), line => line.StartsWith("Bcc:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Cc:", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Harbor HR Bcc: evil@attacker.example", received.Mime.Subject);
        Assert.Empty(received.Mime.Cc);
        Assert.Empty(received.Mime.Bcc);
    }

    [Theory]
    [InlineData("marcus")]
    [InlineData("marcus@riverton.example, evil@attacker.example")]
    [InlineData("Marcus <marcus@riverton.example>")]
    [InlineData("marcus@riverton.example\r\nBcc: evil@attacker.example")]
    public async Task An_address_that_isnt_one_address_is_refused_before_anything_goes(string address)
    {
        await using (var connection = await _sender.ConnectAsync(Relay()))
        {
            var problem = (await Assert.ThrowsAsync<EmailException>(() => connection.SendAsync(Message(address)))).Problem;
            Assert.Equal((EmailProblemKind.Recipient, "The recipient address isn’t one email address", false), (problem.Kind, problem.Title, problem.EndsConnection));
        }

        Assert.Empty(_relay.Messages);
    }

    [Fact]
    public void A_relay_never_shows_its_password_as_text_or_json()
    {
        var relay = new SmtpRelay("smtp-relay.corp.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", "relay-pass-1");

        Assert.Equal("smtp-relay.corp.riverton.example:587 (StartTls, as svc-vitals-mail)", relay.ToString());
        Assert.DoesNotContain("relay-pass-1", System.Text.Json.JsonSerializer.Serialize(relay), StringComparison.Ordinal);
        Assert.Equal("smtp-relay.corp.riverton.example:25 (None)", new SmtpRelay("smtp-relay.corp.riverton.example", 25, SmtpSecurity.None).ToString());
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

The test project refers to `src/Vitals.Email`, which isn't there yet, so building it fails:

Run:

~~~~bash
dotnet build tests/Vitals.Email.Tests 2>&1 | grep -oE "(error|warning) (CS|MSB|NU)[0-9]+: [^[]+" | sed -E "s/ +$//" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'EmailAddress' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'EmailMessage' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'MailKitEmailSender' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'MimeKit' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The project, MailKit and the sender**

In `Directory.Packages.props`, replace:

~~~~xml
    <PackageVersion Include="Lucene.Net" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Analysis.Common" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Highlighter" Version="4.8.0-beta00018" />
    <PackageVersion Include="Microsoft.AspNetCore.DataProtection.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
~~~~

with:

~~~~xml
    <PackageVersion Include="Lucene.Net" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Analysis.Common" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Highlighter" Version="4.8.0-beta00018" />
    <PackageVersion Include="MailKit" Version="4.18.1" />
    <PackageVersion Include="Microsoft.AspNetCore.DataProtection.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
~~~~

Create `src/Vitals.Email/Vitals.Email.csproj`:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <!-- MailKit (MIT) sends reminder email over SMTP (sub-project 5 spec 3 "5b"). -->
    <PackageReference Include="MailKit" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Email.Tests" />
  </ItemGroup>
</Project>
~~~~

Create `src/Vitals.Email/EmailMessage.cs`:

~~~~csharp
using System.Text.Json.Serialization;

namespace Vitals.Email;

/// <summary>How VITALS talks to the mail relay: plain text, plain then STARTTLS, or TLS from the first byte.</summary>
public enum SmtpSecurity
{
    /// <summary>Plain text, for a relay on the same network (usually port 25).</summary>
    None,

    /// <summary>Starts plain and switches to TLS (usually port 587). The relay must offer STARTTLS.</summary>
    StartTls,

    /// <summary>TLS from the first byte (usually port 465).</summary>
    Tls,
}

/// <summary>
/// The mail relay VITALS hands its email to. <see cref="UserName"/> and <see cref="Password"/> are optional: a relay that
/// accepts mail from the server without signing in needs neither. The password never appears in <see cref="ToString"/>
/// or in JSON.
/// </summary>
public sealed record SmtpRelay(string Host, int Port, SmtpSecurity Security, string? UserName = null, [property: JsonIgnore] string? Password = null)
{
    /// <summary>The host, the port and the security, never the password: what a log line may say.</summary>
    public override string ToString() => $"{Host}:{Port} ({Security}{(string.IsNullOrEmpty(UserName) ? string.Empty : $", as {UserName}")})";
}

/// <summary>An address and, optionally, the name shown with it.</summary>
public sealed record EmailAddress(string Address, string? Name = null);

/// <summary>One message: a plain-text part and an HTML part with the same words (sub-project 5 spec 3 "5b").</summary>
public sealed record EmailMessage(EmailAddress From, EmailAddress To, string Subject, string TextBody, string HtmlBody);
~~~~

Create `src/Vitals.Email/EmailProblem.cs`:

~~~~csharp
namespace Vitals.Email;

/// <summary>What went wrong sending email, as a person can act on it.</summary>
public enum EmailProblemKind
{
    /// <summary>The relay's name doesn't resolve.</summary>
    HostNotFound,

    /// <summary>Nothing answered on the host and port, or the connection was refused or dropped.</summary>
    Unreachable,

    /// <summary>The secure connection couldn't be made (STARTTLS not offered, a certificate not trusted).</summary>
    Secure,

    /// <summary>The relay refused the user name and password, or offers no sign-in.</summary>
    SignIn,

    /// <summary>The relay refused the sender's address.</summary>
    Sender,

    /// <summary>The relay refused the recipient's address.</summary>
    Recipient,

    /// <summary>Anything else the relay or the connection said no to.</summary>
    Other,
}

/// <summary>
/// A failure to send, in plain words: <see cref="Title"/> says what happened, <see cref="Advice"/> what to check, and
/// <see cref="Technical"/> what the relay or the network said (never a password). <see cref="Line"/> is the one line the
/// reminders log shows. <see cref="EndsConnection"/> is false when only this message failed and the connection can send
/// the next one.
/// </summary>
public sealed record EmailProblem(EmailProblemKind Kind, string Title, string Advice, string Technical, bool EndsConnection = true)
{
    public string Line => $"{Title}: {Technical}";
}

/// <summary>Sending failed; <see cref="Problem"/> says why.</summary>
public sealed class EmailException(EmailProblem problem, Exception? inner = null) : Exception(problem.Line, inner)
{
    public EmailProblem Problem { get; } = problem;
}
~~~~

Create `src/Vitals.Email/IEmailSender.cs`:

~~~~csharp
namespace Vitals.Email;

/// <summary>
/// Sends email through a relay (sub-project 5 spec 3 "5b"): <see cref="MailKitEmailSender"/> in the app, a test double in
/// tests. A connection sends any number of messages, one at a time.
/// </summary>
public interface IEmailSender
{
    /// <summary>Connects to the relay and signs in when it has a user name. Throws <see cref="EmailException"/>.</summary>
    Task<IEmailConnection> ConnectAsync(SmtpRelay relay, CancellationToken cancellationToken = default);
}

/// <summary>An open connection to the relay. Disposing it says goodbye to the relay.</summary>
public interface IEmailConnection : IAsyncDisposable
{
    /// <summary>
    /// Sends one message. Throws <see cref="EmailException"/>; when its problem doesn't end the connection (the relay
    /// refused this recipient), the next message can still go.
    /// </summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
~~~~

Create `src/Vitals.Email/MailKitEmailSender.cs`:

~~~~csharp
using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Vitals.Email;

/// <summary>
/// Sends email with MailKit (MIT) over SMTP. Each message is plain text plus HTML (<c>multipart/alternative</c>) and says
/// it was sent automatically (<c>Auto-Submitted: auto-generated</c>), so out-of-office replies stay away. Subjects and names
/// are made one line before they become headers, and every address must be exactly one address, so nothing a record
/// holds can add a header or a recipient. The relay's certificate is checked as the operating system checks it; nothing
/// turns that off. Every failure becomes an <see cref="EmailException"/> whose <see cref="EmailProblem"/> says what to
/// check, and never holds the password.
/// </summary>
/// <param name="timeout">How long the relay has to answer each step, the connection included: <see cref="DefaultTimeout"/> unless set.</param>
public sealed class MailKitEmailSender(TimeSpan? timeout = null) : IEmailSender
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private readonly TimeSpan _timeout = timeout ?? DefaultTimeout;

    public async Task<IEmailConnection> ConnectAsync(SmtpRelay relay, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(relay);
        var client = new SmtpClient { Timeout = (int)_timeout.TotalMilliseconds };
        try
        {
            await client.ConnectAsync(relay.Host, relay.Port, Options(relay.Security), cancellationToken);
            if (!string.IsNullOrEmpty(relay.UserName))
            {
                await client.AuthenticateAsync(relay.UserName, relay.Password ?? string.Empty, cancellationToken);
            }

            return new Connection(client, relay, _timeout);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            client.Dispose();
            throw new EmailException(Describe(ex, relay, null, _timeout), ex);
        }
    }

    /// <summary>The message as MIME, after checking that each address is one address.</summary>
    internal static MimeMessage ToMime(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var mime = new MimeMessage();
        mime.From.Add(Mailbox(message.From, EmailProblemKind.Sender));
        mime.To.Add(Mailbox(message.To, EmailProblemKind.Recipient));
        mime.Subject = OneLine(message.Subject);
        mime.Headers.Add("Auto-Submitted", "auto-generated");
        mime.Headers.Add("X-Auto-Response-Suppress", "All");
        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();
        return mime;
    }

    /// <summary>Text for a header: control characters (line breaks among them) become spaces, and runs of spaces one.</summary>
    internal static string OneLine(string? text) =>
        string.Join(' ', new string([.. (text ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c)]).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static MailboxAddress Mailbox(EmailAddress address, EmailProblemKind kind)
    {
        var text = address.Address?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Any(char.IsControl) || !MailboxAddress.TryParse(text, out var parsed)
            || parsed.Route.Count > 0 || !string.IsNullOrEmpty(parsed.Name) || parsed.LocalPart.Length == 0 || parsed.Domain.Length == 0 || !string.Equals(parsed.Address, text, StringComparison.OrdinalIgnoreCase))
        {
            var who = kind == EmailProblemKind.Sender ? "The sender address" : "The recipient address";
            throw new EmailException(new EmailProblem(
                kind,
                $"{who} isn’t one email address",
                kind == EmailProblemKind.Sender ? "Enter the sender address as name@example.org." : "Fix the address where it comes from: the record’s owner email or its support contacts.",
                OneLine(text),
                EndsConnection: false));
        }

        return new MailboxAddress(OneLine(address.Name), text);
    }

    private static SecureSocketOptions Options(SmtpSecurity security) => security switch
    {
        SmtpSecurity.None => SecureSocketOptions.None,
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        _ => SecureSocketOptions.SslOnConnect,
    };

    /// <summary>The failure in plain words. <paramref name="message"/> is the message being sent, when there was one.</summary>
    internal static EmailProblem Describe(Exception ex, SmtpRelay relay, EmailMessage? message, TimeSpan timeout)
    {
        var technical = Technical(ex);
        var reach = $"Couldn’t reach {relay.Host} on port {relay.Port}";
        return ex switch
        {
            EmailException email => email.Problem,
            SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain } => new(
                EmailProblemKind.HostNotFound,
                $"Couldn’t find {relay.Host}",
                "The name doesn’t resolve from this server. Check its spelling, or use the relay’s IP address.",
                technical),
            TimeoutException or OperationCanceledException or SocketException { SocketErrorCode: SocketError.TimedOut } => new(
                EmailProblemKind.Unreachable,
                reach,
                $"Nothing answered within {timeout.TotalSeconds:0} seconds. Check the host name and port, and that this server is allowed through the firewall to the relay.",
                "Connection timed out"),
            SocketException => new(
                EmailProblemKind.Unreachable,
                reach,
                "The connection was refused. Check the port, and that the relay is running and accepts connections from this server.",
                technical),
            SslHandshakeException => new(
                EmailProblemKind.Secure,
                $"Couldn’t make a secure connection to {relay.Host}",
                "The relay’s certificate isn’t trusted by this server, or the port doesn’t expect TLS. Check the security choice and the port.",
                technical),
            NotSupportedException when relay.Security == SmtpSecurity.StartTls && technical.Contains("STARTTLS", StringComparison.OrdinalIgnoreCase) => new(
                EmailProblemKind.Secure,
                $"{relay.Host} doesn’t offer STARTTLS on port {relay.Port}",
                "Choose None for a relay on the same network that only speaks plain text, or TLS if the port expects it from the first byte.",
                technical),
            NotSupportedException when !string.IsNullOrEmpty(relay.UserName) => new(
                EmailProblemKind.SignIn,
                "The relay doesn’t offer sign-in",
                "Leave the user name and password empty if the relay accepts mail from this server without signing in. Some relays offer sign-in only over a secure connection.",
                technical),
            AuthenticationException => new(
                EmailProblemKind.SignIn,
                "The relay refused the sign-in",
                "Check the user name and password, or leave them empty if the relay accepts mail from this server without signing in.",
                technical),
            SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted } command => new(
                EmailProblemKind.Sender,
                $"The relay refused the sender address {message?.From.Address}",
                "Use an address the relay accepts mail from, usually one in your organization’s domain.",
                Status(command),
                EndsConnection: false),
            SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted } command => new(
                EmailProblemKind.Recipient,
                $"The relay refused {message?.To.Address}",
                "If the address is wrong, fix it where it comes from: the record’s owner email or its support contacts.",
                Status(command),
                EndsConnection: false),
            SmtpCommandException command => new(
                EmailProblemKind.Other,
                "The relay refused the message",
                "The relay said why below. If it keeps happening, ask whoever runs the relay.",
                Status(command),
                EndsConnection: false),
            _ => new(
                EmailProblemKind.Other,
                $"The connection to {relay.Host} failed",
                "Try again. If it keeps happening, check the relay’s settings with whoever runs it.",
                technical),
        };
    }

    private static string Status(SmtpCommandException command) => Technical(new InvalidOperationException($"{(int)command.StatusCode} {command.Message}"));

    /// <summary>The first line of what was said, at most 300 characters.</summary>
    private static string Technical(Exception ex)
    {
        var line = OneLine(ex.Message.Split('\n')[0]);
        return line.Length <= 300 ? line : line[..300];
    }

    private sealed class Connection(SmtpClient client, SmtpRelay relay, TimeSpan timeout) : IEmailConnection
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            var mime = ToMime(message);
            try
            {
                await client.SendAsync(mime, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                var problem = Describe(ex, relay, message, timeout);
                throw new EmailException(client.IsConnected ? problem : problem with { EndsConnection = true }, ex);
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (client.IsConnected)
                {
                    using var quit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await client.DisconnectAsync(true, quit.Token);
                }
            }
            catch (Exception ex) when (ex is IOException or SocketException or ProtocolException or OperationCanceledException or ServiceNotConnectedException)
            {
                // Saying goodbye is a courtesy: the messages are already sent or refused.
            }
            finally
            {
                client.Dispose();
            }
        }
    }
}
~~~~

In `Vitals.slnx`, replace:

~~~~xml
    <Project Path="src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj" />
    <Project Path="src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj" />
    <Project Path="src/Vitals.Data/Vitals.Data.csproj" />
    <Project Path="src/Vitals.Export/Vitals.Export.csproj" />
    <Project Path="src/Vitals.Search/Vitals.Search.csproj" />
  </Folder>
~~~~

with:

~~~~xml
    <Project Path="src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj" />
    <Project Path="src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj" />
    <Project Path="src/Vitals.Data/Vitals.Data.csproj" />
    <Project Path="src/Vitals.Email/Vitals.Email.csproj" />
    <Project Path="src/Vitals.Export/Vitals.Export.csproj" />
    <Project Path="src/Vitals.Search/Vitals.Search.csproj" />
  </Folder>
~~~~

In `Vitals.slnx`, replace:

~~~~xml
    <Project Path="tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj" />
    <Project Path="tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj" />
    <Project Path="tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj" />
    <Project Path="tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj" />
    <Project Path="tests/Vitals.Search.Tests/Vitals.Search.Tests.csproj" />
  </Folder>
~~~~

with:

~~~~xml
    <Project Path="tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj" />
    <Project Path="tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj" />
    <Project Path="tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj" />
    <Project Path="tests/Vitals.Email.Tests/Vitals.Email.Tests.csproj" />
    <Project Path="tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj" />
    <Project Path="tests/Vitals.Search.Tests/Vitals.Search.Tests.csproj" />
  </Folder>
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
Passed!  - Failed:     0, Passed:    16, Skipped:     0, Total:    16
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   797, Skipped:     0, Total:   797
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add Directory.Packages.props Vitals.slnx src/Vitals.Email/EmailMessage.cs src/Vitals.Email/EmailProblem.cs src/Vitals.Email/IEmailSender.cs src/Vitals.Email/MailKitEmailSender.cs src/Vitals.Email/Vitals.Email.csproj
git add tests/Vitals.Email.Tests/MailKitEmailSenderTests.cs tests/Vitals.Email.Tests/Support/FakeSmtpServer.cs tests/Vitals.Email.Tests/Vitals.Email.Tests.csproj
git commit -q -F - <<'EOF'
feat(email): Vitals.Email sends through an SMTP relay with MailKit (MIT, pinned), one address a message, failures in plain words; a fake relay for tests

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The Reminders settings, with the relay's password encrypted

Decision 97 (spec 5 section 3 "Reminders settings"; spec 5 section 5 "The SMTP password is encrypted at rest, never returned or logged, and redacted in the audit log"). `ReminderSettingsService` keeps the settings in one `AppSettings` row (`Reminders`, JSON) and the windows where they always were (`ExpiryReminderWindows`, so the expiry tags and reminders agree); a change needs the version read (`Versions.Reminders`; a change to the windows also counts as a change to the general settings). The password has a row of its own (`Reminders:SmtpPassword`), encrypted with AES-256-GCM under the secret values' active key and bound to that row (`SecretProtector.EncryptSetting`); it is never returned (`PasswordSet` only), and the audit log records the row as `{"password":{"redacted":true}}` (`AuditCapture`). Settings under `Reminders` in the configuration win and are listed as `Configured`; one that isn't valid is ignored and said in `ConfigurationProblems`. Turning reminders on needs the relay, the sender's address and the public address; signing in needs STARTTLS or TLS; a saved password goes only to the relay it was saved for (a changed host, port or security needs it again, or its removal). `SendingAsync` gives what sending needs, from the settings in force or from a draft (the page's, for a test email). The windows' check moves to `SettingsService.WindowErrors`, shared.

**Files:**
- Create: `src/Vitals.Data/Reminders/ReminderSettings.cs`, `src/Vitals.Data/Reminders/ReminderSettingsService.cs`
- Modify: `src/Vitals.Data/Audit/AuditCapture.cs`, `src/Vitals.Data/Secrets/SecretProtector.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data/Settings/SettingsService.cs`, `src/Vitals.Data/Versions.cs`, `src/Vitals.Data/Vitals.Data.csproj`
- Test: `tests/Vitals.Data.Tests/Reminders/ReminderSettingsServiceTests.cs`, `tests/Vitals.Data.Tests/Secrets/SecretProtectorTests.cs`, `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Reminders/ReminderSettingsServiceTests.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;
using Vitals.Email;

namespace Vitals.Data.Tests.Reminders;

public sealed class ReminderSettingsServiceTests : IDisposable
{
    private const string Password = "relay-pass-1";

    private static readonly SecretProtector Protector = new(SecretKeyRing.Create("k1", [("k1", SecretKeyRing.NewKey())]));

    private readonly TestDatabase _database = new();
    private readonly TestUser _user = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private static ReminderSettingsService Service(VitalsDbContext db, params (string Key, string Value)[] configuration) =>
        new(db, Protector, new ConfigurationBuilder().AddInMemoryCollection(configuration.Select(c => new KeyValuePair<string, string?>(c.Key, c.Value))).Build());

    private static ReminderSettingsInput On(string? password = null) => new(
        Enabled: true,
        SmtpHost: "smtp-relay.corp.riverton.example",
        SmtpPort: 587,
        SmtpSecurity: SmtpSecurity.StartTls,
        SmtpUserName: "svc-vitals-mail",
        Password: password,
        SenderName: "VITALS",
        SenderAddress: "vitals@riverton.example",
        PublicBaseUrl: "https://vitals.riverton.example/",
        RunAt: "06:30",
        Windows: [60, 14, 1],
        OverdueRepeatDays: 5);

    private async Task<ReminderSettingsSnapshot> SaveAsync(ReminderSettingsInput input, long version = 0, params (string Key, string Value)[] configuration)
    {
        await using var db = Context();
        var result = await Service(db, configuration).UpdateAsync(input, version);
        Assert.True(result.IsOk, string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}")) + result.Message);
        return result.Value!;
    }

    [Fact]
    public async Task A_new_install_has_reminders_off_with_the_defaults()
    {
        await using var db = Context();

        var settings = await Service(db).GetAsync();

        Assert.Equal(ReminderSettingsValues.Defaults with { Windows = settings.Values.Windows }, settings.Values);
        Assert.Equal([90, 30, 7], settings.Values.Windows);
        Assert.Equal((false, false, 587, SmtpSecurity.StartTls, "VITALS", new TimeOnly(7, 0), 7), (settings.Values.Enabled, settings.PasswordSet, settings.Values.SmtpPort, settings.Values.SmtpSecurity, settings.Values.SenderName, settings.Values.RunAt, settings.Values.OverdueRepeatDays));
        Assert.Equal((0L, 0, 0), (settings.Version, settings.Configured.Count, settings.ConfigurationProblems.Count));
    }

    [Fact]
    public async Task Saved_settings_read_back_and_the_windows_are_the_app_wide_setting()
    {
        var saved = await SaveAsync(On(Password));

        Assert.Equal(
            new ReminderSettingsValues(true, "smtp-relay.corp.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", "VITALS", "vitals@riverton.example", "https://vitals.riverton.example", new TimeOnly(6, 30), saved.Values.Windows, 5),
            saved.Values);
        Assert.Equal([60, 14, 1], saved.Values.Windows);
        Assert.Equal((1L, true), (saved.Version, saved.PasswordSet));
        await using var db = Context();
        var appWide = await new SettingsService(db, TestServices.ReviewSchedule(db)).GetAsync();
        Assert.Equal([60, 14, 1], appWide.Values.ExpiryReminderWindows);
        Assert.Equal(1, appWide.Version);
    }

    [Fact]
    public async Task The_password_is_encrypted_at_rest_and_never_returned()
    {
        await SaveAsync(On(Password));

        await using var db = Context();
        var stored = await db.AppSettings.AsNoTracking().ToListAsync();
        Assert.DoesNotContain(stored, s => s.Value.Contains(Password, StringComparison.Ordinal));
        var row = Assert.Single(stored, s => s.Key == ReminderSettingsService.PasswordKey);
        Assert.Equal(["ciphertext", "keyId", "nonce", "tag"], JsonNode.Parse(row.Value)!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(typeof(ReminderSettingsSnapshot).GetProperties(), p => p.Name.Contains("Password", StringComparison.Ordinal) && p.PropertyType == typeof(string));
        var sending = await Service(db).SendingAsync();
        Assert.True(sending.IsOk);
        Assert.Equal(new SmtpRelay("smtp-relay.corp.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", Password), sending.Value.Relay);
        Assert.Equal((new EmailAddress("vitals@riverton.example", "VITALS"), "https://vitals.riverton.example"), (sending.Value.Sender, sending.Value.PublicBaseUrl));
    }

    [Fact]
    public async Task A_null_password_keeps_it_and_an_empty_one_removes_it()
    {
        await SaveAsync(On(Password));

        var kept = await SaveAsync(On(), 1);
        await using (var db = Context())
        {
            Assert.Equal(Password, (await Service(db).SendingAsync()).Value!.Relay.Password);
        }

        var removed = await SaveAsync(On(string.Empty), 2);

        Assert.Equal((true, false), (kept.PasswordSet, removed.PasswordSet));
        await using var read = Context();
        Assert.False(await read.AppSettings.AnyAsync(s => s.Key == ReminderSettingsService.PasswordKey));
        Assert.Null((await Service(read).SendingAsync()).Value!.Relay.Password);
    }

    [Fact]
    public async Task The_audit_log_records_only_that_the_password_changed()
    {
        await SaveAsync(On(Password));
        await SaveAsync(On("relay-pass-2"), 1);
        await SaveAsync(On(string.Empty), 2);

        await using var db = Context();
        var events = await db.AuditEvents.AsNoTracking().Where(e => e.EntityType == AuditEntityTypes.Setting).ToListAsync();
        Assert.All(events, e => Assert.DoesNotContain("relay-pass", e.Changes, StringComparison.Ordinal));
        var password = events.Where(e => e.EntityId == ReminderSettingsService.PasswordKey).ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Update, AuditAction.Delete], password.Select(e => e.Action));
        Assert.Equal(
            [
                """{"key":{"new":"Reminders:SmtpPassword"},"password":{"redacted":true}}""",
                """{"password":{"redacted":true}}""",
                """{"key":{"old":"Reminders:SmtpPassword"},"password":{"redacted":true}}""",
            ],
            password.Select(e => e.Changes));
        Assert.Contains(events, e => e.EntityId == ReminderSettingsService.SettingsKey && e.Changes.Contains("smtp-relay.corp.riverton.example", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Turning_reminders_on_needs_the_relay_the_sender_and_the_public_address()
    {
        await using var db = Context();

        var result = await Service(db).UpdateAsync(On() with { SmtpHost = " ", SenderAddress = null, PublicBaseUrl = "" }, 0);

        Assert.Equal(
            [
                new FieldError("smtp.host", ReminderSettingsService.RequiredToTurnOnMessage),
                new FieldError("senderAddress", ReminderSettingsService.RequiredToTurnOnMessage),
                new FieldError("publicBaseUrl", ReminderSettingsService.RequiredToTurnOnMessage),
            ],
            result.Errors);
        Assert.True((await Service(db).UpdateAsync(On() with { Enabled = false, SmtpHost = null, SenderAddress = null, PublicBaseUrl = null }, 0)).IsOk);
    }

    public static TheoryData<string, ReminderSettingsInput, string> BadInputs() => new()
    {
        { "smtp.host", On() with { SmtpHost = "smtp relay" }, "Enter a host name or IP address, for example smtp-relay.example.org." },
        { "smtp.port", On() with { SmtpPort = 0 }, "Use a port from 1 to 65535." },
        { "smtp.port", On() with { SmtpPort = 65536 }, "Use a port from 1 to 65535." },
        { "smtp.security", On() with { SmtpSecurity = (SmtpSecurity)7 }, "Choose None, STARTTLS or TLS." },
        { "smtp.userName", On() with { SmtpUserName = "svc\nvitals" }, "Use one line of at most 200 characters." },
        { "smtp.userName", On() with { SmtpSecurity = SmtpSecurity.None }, ReminderSettingsService.SignInNeedsTlsMessage },
        { "smtp.password", On("pass\r\nword"), "Use one line of at most 500 characters." },
        { "senderName", On() with { SenderName = " " }, "Enter the name emails come from, for example VITALS." },
        { "senderName", On() with { SenderName = "VITALS\r\nBcc: evil@attacker.example" }, "Use one line of at most 100 characters." },
        { "senderAddress", On() with { SenderAddress = "VITALS <vitals@riverton.example>" }, "Enter a valid email address." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "javascript:alert(1)" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "https://vitals.riverton.example/?next=evil" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "https://user:pass@vitals.riverton.example" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "publicBaseUrl", On() with { PublicBaseUrl = "ftp://vitals.riverton.example" }, "Enter the address people use to reach VITALS, for example https://vitals.example.org." },
        { "runAt", On() with { RunAt = "25:00" }, "Use a time of day as HH:mm, for example 07:00." },
        { "runAt", On() with { RunAt = "7am" }, "Use a time of day as HH:mm, for example 07:00." },
        { "windows", On() with { Windows = [] }, "Add at least one reminder window." },
        { "windows[1]", On() with { Windows = [30, 30] }, "This window is already in the list." },
        { "windows", On() with { Windows = [7, 30] }, "List the windows from longest to shortest, for example 90, 30, 7." },
        { "overdueRepeatDays", On() with { OverdueRepeatDays = 0 }, "Use a number of days from 1 to 90." },
        { "overdueRepeatDays", On() with { OverdueRepeatDays = 91 }, "Use a number of days from 1 to 90." },
    };

    [Theory]
    [MemberData(nameof(BadInputs))]
    public async Task Each_setting_keeps_its_rules(string path, ReminderSettingsInput input, string message)
    {
        await using var db = Context();

        var result = await Service(db).UpdateAsync(input, 0);

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task A_stale_version_is_a_conflict()
    {
        await SaveAsync(On(Password));

        await using var db = Context();
        var result = await Service(db).UpdateAsync(On() with { SenderName = "Riverton VITALS" }, 0);

        Assert.Equal((OperationStatus.Conflict, 1L), (result.Status, result.CurrentVersion));
        Assert.Equal("VITALS", (await Service(db).GetAsync()).Values.SenderName);
    }

    [Fact]
    public async Task Configuration_wins_and_its_settings_cant_be_changed_here()
    {
        (string, string)[] configuration =
        [
            ("Reminders:Smtp:Host", "relay.config.riverton.example"),
            ("Reminders:Smtp:Port", "465"),
            ("Reminders:Smtp:Security", "tls"),
            ("Reminders:Smtp:UserName", "svc-config"),
            ("Reminders:Smtp:Password", "configured-pass-3"),
            ("Reminders:PublicBaseUrl", "https://vitals.config.riverton.example"),
            ("Reminders:Windows", "45, 10"),
        ];

        var saved = await SaveAsync(On(Password), 0, configuration);

        Assert.Equal(["smtp.host", "smtp.port", "smtp.security", "smtp.userName", "smtp.password", "publicBaseUrl", "windows"], saved.Configured);
        Assert.Equal(("relay.config.riverton.example", 465, SmtpSecurity.Tls, "https://vitals.config.riverton.example"), (saved.Values.SmtpHost, saved.Values.SmtpPort, saved.Values.SmtpSecurity, saved.Values.PublicBaseUrl));
        Assert.Equal([45, 10], saved.Values.Windows);
        Assert.Equal(("svc-config", "VITALS", new TimeOnly(6, 30), true), (saved.Values.SmtpUserName, saved.Values.SenderName, saved.Values.RunAt, saved.PasswordSet));
        await using var db = Context();
        var stored = JsonNode.Parse((await db.AppSettings.SingleAsync(s => s.Key == ReminderSettingsService.SettingsKey)).Value)!;
        Assert.Null(stored["smtpHost"]);
        Assert.False(await db.AppSettings.AnyAsync(s => s.Key == ReminderSettingsService.PasswordKey || s.Key == SettingsService.ExpiryReminderWindowsKey));
        Assert.Equal("configured-pass-3", (await Service(db, configuration).SendingAsync()).Value!.Relay.Password);

        // Without the configuration, what was saved here applies.
        var unconfigured = await Service(db).GetAsync();
        Assert.Equal((null, 587, false), (unconfigured.Values.SmtpHost, unconfigured.Values.SmtpPort, unconfigured.PasswordSet));
    }

    [Fact]
    public async Task A_configured_password_goes_only_to_the_relay_configured_with_it()
    {
        await using var db = Context();
        (string, string)[] configuration = [("Reminders:Smtp:Host", "relay.config.riverton.example"), ("Reminders:Smtp:Password", "configured-pass-3")];

        var settings = await Service(db, configuration).GetAsync();
        var test = await Service(db, configuration).SendingAsync(On("typed-pass-4") with { SmtpHost = "relay.attacker.example", SmtpUserName = "someone" });
        var untyped = await Service(db, configuration).SendingAsync(On() with { SmtpUserName = "someone" });

        Assert.Equal(["smtp.host"], settings.Configured);
        Assert.False(settings.PasswordSet);
        Assert.Equal([ReminderSettingsService.ConfiguredPasswordAloneMessage], settings.ConfigurationProblems);
        Assert.Equal(new SmtpRelay("relay.config.riverton.example", 587, SmtpSecurity.StartTls, "someone", "typed-pass-4"), test.Value!.Relay);
        Assert.Equal(new FieldError("smtp.password", ReminderSettingsService.RelayChangedMessage), Assert.Single(untyped.Errors));
    }

    [Fact]
    public async Task A_configured_value_that_breaks_the_rules_is_ignored_and_said_so()
    {
        await using var db = Context();

        var settings = await Service(db, ("Reminders:Smtp:Port", "lots"), ("Reminders:Enabled", "yes"), ("Reminders:RunAt", "7")).GetAsync();

        Assert.Empty(settings.Configured);
        Assert.Equal((587, false, new TimeOnly(7, 0)), (settings.Values.SmtpPort, settings.Values.Enabled, settings.Values.RunAt));
        Assert.Equal(
            [
                "Reminders:Enabled isn’t valid, so it was ignored. Use true or false.",
                "Reminders:Smtp:Port isn’t valid, so it was ignored. Use a port from 1 to 65535.",
                "Reminders:RunAt isn’t valid, so it was ignored. Use a time of day as HH:mm, for example 07:00.",
            ],
            settings.ConfigurationProblems);
    }

    [Fact]
    public async Task A_test_uses_the_page_s_values_saved_or_not()
    {
        await SaveAsync(On(Password));
        await using var db = Context();

        var typed = await Service(db).SendingAsync(On("typed-pass-4") with { SmtpHost = "smtp2.riverton.example", Enabled = false });
        var keep = await Service(db).SendingAsync(On());
        var incomplete = await Service(db).SendingAsync(On() with { Enabled = false, SenderAddress = null });

        Assert.Equal(new SmtpRelay("smtp2.riverton.example", 587, SmtpSecurity.StartTls, "svc-vitals-mail", "typed-pass-4"), typed.Value!.Relay);
        Assert.Equal(Password, keep.Value!.Relay.Password);
        Assert.Equal(new FieldError("senderAddress", ReminderSettingsService.RequiredToTurnOnMessage), Assert.Single(incomplete.Errors));
    }

    [Fact]
    public async Task A_password_that_cant_be_read_is_asked_for_again()
    {
        await SaveAsync(On(Password));
        await using var db = Context();
        var row = await db.AppSettings.SingleAsync(s => s.Key == ReminderSettingsService.PasswordKey);
        var stored = JsonNode.Parse(row.Value)!;
        stored["ciphertext"] = Convert.ToBase64String(Protector.Encrypt(Password, Guid.CreateVersion7(), Guid.CreateVersion7()).Ciphertext);
        row.Value = stored.ToJsonString();
        await db.SaveChangesAsync();

        var sending = await Service(db).SendingAsync();

        Assert.Equal("smtp.password", Assert.Single(sending.Errors).Path);
        Assert.StartsWith("The stored password can’t be read", sending.Errors[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_saved_password_goes_only_to_the_relay_it_was_saved_for()
    {
        await SaveAsync(On(Password));
        await using var db = Context();
        var elsewhere = On() with { SmtpHost = "relay.attacker.example" };

        var test = await Service(db).SendingAsync(elsewhere);
        var save = await Service(db).UpdateAsync(elsewhere, 1);
        var otherUser = await Service(db).SendingAsync(On() with { SmtpUserName = "someone-else" });
        var typed = await Service(db).SendingAsync(elsewhere with { Password = "relay-pass-9" });
        var removed = await Service(db).UpdateAsync(elsewhere with { Password = string.Empty }, 1);

        Assert.Equal(new FieldError("smtp.password", ReminderSettingsService.RelayChangedMessage), Assert.Single(test.Errors));
        Assert.Equal(new FieldError("smtp.password", ReminderSettingsService.RelayChangedMessage), Assert.Single(save.Errors));
        Assert.Equal("smtp.password", Assert.Single(otherUser.Errors).Path);
        Assert.Equal("relay-pass-9", typed.Value!.Relay.Password);
        Assert.True(removed.IsOk);
        Assert.False(removed.Value!.PasswordSet);
    }

    [Fact]
    public async Task Signing_in_over_plain_text_is_never_done_even_when_configured()
    {
        await using var db = Context();

        var sending = await Service(db, ("Reminders:Smtp:Host", "relay.riverton.example"), ("Reminders:Smtp:Security", "None"), ("Reminders:Smtp:UserName", "svc-vitals-mail"), ("Reminders:SenderAddress", "vitals@riverton.example"), ("Reminders:PublicBaseUrl", "https://vitals.riverton.example")).SendingAsync();
        var saving = await Service(db, ("Reminders:Smtp:UserName", "svc-vitals-mail")).UpdateAsync(On() with { SmtpSecurity = SmtpSecurity.None }, 0);

        Assert.Equal(new FieldError("smtp.userName", ReminderSettingsService.SignInNeedsTlsMessage), Assert.Single(sending.Errors));
        Assert.Equal(new FieldError("smtp.security", ReminderSettingsService.SignInNeedsTlsMessage), Assert.Single(saving.Errors));
    }

    [Fact]
    public async Task The_windows_can_be_configured_as_a_list()
    {
        await using var db = Context();

        var settings = await Service(db, ("Reminders:Windows:0", "60"), ("Reminders:Windows:1", "14")).GetAsync();

        Assert.Equal(["windows"], settings.Configured);
        Assert.Equal([60, 14], settings.Values.Windows);
    }

    [Fact]
    public async Task A_save_from_before_the_windows_changed_on_the_settings_page_is_a_conflict()
    {
        await using (var db = Context())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [60, 14]), 0)).IsOk);
        }

        await using var read = Context();
        var stale = await Service(read).UpdateAsync(On() with { Windows = [90, 30, 7] }, 0);

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        var settings = await Service(read).GetAsync();
        Assert.Equal([60, 14], settings.Values.Windows);
        Assert.Equal(1, settings.Version);
    }

    [Fact]
    public void What_is_saved_never_shows_the_password_as_text()
    {
        Assert.DoesNotContain(Password, On(Password).ToString(), StringComparison.Ordinal);
        Assert.Contains("Password = (replaced)", On(Password).ToString(), StringComparison.Ordinal);
    }
}
~~~~

In `tests/Vitals.Data.Tests/Secrets/SecretProtectorTests.cs`, replace:

~~~~csharp
        Assert.False(SecretProtector.CanEncode("broken \udc00"));
        Assert.True(SecretProtector.CanEncode("fine 😀 value"));
    }
}
~~~~

with:

~~~~csharp
        Assert.False(SecretProtector.CanEncode("broken \udc00"));
        Assert.True(SecretProtector.CanEncode("fine 😀 value"));
    }

    [Fact]
    public void A_setting_decrypts_only_as_the_setting_it_was_encrypted_for()
    {
        var protector = Protector("k1", ("k1", K1));

        var encrypted = protector.EncryptSetting("relay-pass-1", "Reminders:SmtpPassword");

        Assert.Equal("relay-pass-1", protector.DecryptSetting(encrypted, "Reminders:SmtpPassword"));
        Assert.Throws<CryptographicException>(() => protector.DecryptSetting(encrypted, "Reminders:Other"));
        Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, RecordId, ItemId));
        Assert.Throws<CryptographicException>(() => protector.DecryptSetting(protector.Encrypt("relay-pass-1", RecordId, ItemId), "Reminders:SmtpPassword"));
    }
}
~~~~

In `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`, replace:

~~~~csharp

        await using var read = _database.CreateContext();
        Assert.Equal(2, (await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync()).Version);
        Assert.Equal("Settings", (await read.Counters.SingleAsync()).Name);
    }

    [Fact]
~~~~

with:

~~~~csharp

        await using var read = _database.CreateContext();
        Assert.Equal(2, (await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync()).Version);
        Assert.Equal(2, (await read.Counters.SingleAsync(c => c.Name == "Settings")).Value);

        // The windows changed twice, and the Reminders settings page shows them too.
        Assert.Equal(2, (await read.Counters.SingleAsync(c => c.Name == "Reminders")).Value);
    }

    [Fact]
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
~~~~

with:

~~~~csharp
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardRowsPass>());
    }

    [Fact]
~~~~

with:

~~~~csharp

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardRowsPass>());
    }

    [Fact]
    public void Reminder_services_resolve_per_scope()
    {
        using var provider = BuildProvider(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", SecretKeyRing.NewKey()));
        using var scope = provider.CreateScope();

        var settings = scope.ServiceProvider.GetRequiredService<ReminderSettingsService>();

        Assert.Same(settings, scope.ServiceProvider.GetRequiredService<ReminderSettingsService>());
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
error CS0234: The type or namespace name 'Email' does not exist in the namespace 'Vitals' (are you missing an assembly reference?) 
error CS0234: The type or namespace name 'Reminders' does not exist in the namespace 'Vitals.Data' (are you missing an assembly reference?) 
error CS0246: The type or namespace name 'ReminderSettingsInput' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ReminderSettingsService' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The settings, the password's encryption and redaction, and the registration**

In `src/Vitals.Data/Vitals.Data.csproj`, replace:

~~~~xml
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Data.Tests" />
~~~~

with:

~~~~xml
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Email\Vitals.Email.csproj" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Data.Tests" />
~~~~

In `src/Vitals.Data/Versions.cs`, replace:

~~~~csharp
    public const string Settings = "Settings";

    public const string ExportTheme = "ExportTheme";

    public static string Lookup(string category) => $"Lookup:{category}";

~~~~

with:

~~~~csharp
    public const string Settings = "Settings";

    public const string ExportTheme = "ExportTheme";

    public const string Reminders = "Reminders";

    public static string Lookup(string category) => $"Lookup:{category}";

~~~~

In `src/Vitals.Data/Secrets/SecretProtector.cs`, replace:

~~~~csharp
        }
    }

    public EncryptedSecret Encrypt(string plaintext, Guid recordId, Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
~~~~

with:

~~~~csharp
        }
    }

    public EncryptedSecret Encrypt(string plaintext, Guid recordId, Guid itemId) => Encrypt(plaintext, AssociatedData(recordId, itemId));

    /// <summary>
    /// The plaintext. Throws <see cref="InvalidOperationException"/> when the value's key is not configured, and
    /// <see cref="CryptographicException"/> when the stored bytes fail their integrity check (changed in the database,
    /// or copied from another secret).
    /// </summary>
    public string Decrypt(EncryptedSecret secret, Guid recordId, Guid itemId) => Decrypt(secret, AssociatedData(recordId, itemId));

    /// <summary>
    /// Encrypts a setting that must never be stored as it is (the mail relay's password, sub-project 5), bound to its
    /// setting's key: it decrypts only as that setting, never as a secret value or another setting.
    /// </summary>
    public EncryptedSecret EncryptSetting(string plaintext, string settingKey) => Encrypt(plaintext, SettingData(settingKey));

    /// <summary>A setting encrypted by <see cref="EncryptSetting"/>, failing as <see cref="Decrypt(EncryptedSecret, Guid, Guid)"/> does.</summary>
    public string DecryptSetting(EncryptedSecret secret, string settingKey) => Decrypt(secret, SettingData(settingKey));

    private EncryptedSecret Encrypt(string plaintext, byte[] associatedData)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
~~~~

In `src/Vitals.Data/Secrets/SecretProtector.cs`, replace:

~~~~csharp
        try
        {
            using var aes = new AesGcm(keys.Key(keys.ActiveKeyId), TagBytes);
            aes.Encrypt(nonce, plain, ciphertext, tag, AssociatedData(recordId, itemId));
        }
        finally
        {
~~~~

with:

~~~~csharp
        try
        {
            using var aes = new AesGcm(keys.Key(keys.ActiveKeyId), TagBytes);
            aes.Encrypt(nonce, plain, ciphertext, tag, associatedData);
        }
        finally
        {
~~~~

In `src/Vitals.Data/Secrets/SecretProtector.cs`, replace:

~~~~csharp
        return new EncryptedSecret(ciphertext, nonce, tag, keys.ActiveKeyId);
    }

    /// <summary>
    /// The plaintext. Throws <see cref="InvalidOperationException"/> when the value's key is not configured, and
    /// <see cref="CryptographicException"/> when the stored bytes fail their integrity check (changed in the database,
    /// or copied from another secret).
    /// </summary>
    public string Decrypt(EncryptedSecret secret, Guid recordId, Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.Nonce.Length != NonceBytes || secret.Tag.Length != TagBytes)
~~~~

with:

~~~~csharp
        return new EncryptedSecret(ciphertext, nonce, tag, keys.ActiveKeyId);
    }

    private string Decrypt(EncryptedSecret secret, byte[] associatedData)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (secret.Nonce.Length != NonceBytes || secret.Tag.Length != TagBytes)
~~~~

In `src/Vitals.Data/Secrets/SecretProtector.cs`, replace:

~~~~csharp
        try
        {
            using var aes = new AesGcm(keys.Key(secret.KeyId), TagBytes);
            aes.Decrypt(secret.Nonce, secret.Ciphertext, secret.Tag, plain, AssociatedData(recordId, itemId));
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
~~~~

with:

~~~~csharp
        try
        {
            using var aes = new AesGcm(keys.Key(secret.KeyId), TagBytes);
            aes.Decrypt(secret.Nonce, secret.Ciphertext, secret.Tag, plain, associatedData);
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
~~~~

In `src/Vitals.Data/Secrets/SecretProtector.cs`, replace:

~~~~csharp
    }

    private static byte[] AssociatedData(Guid recordId, Guid itemId) => Encoding.ASCII.GetBytes($"vitals-secret-v1:{recordId:N}:{itemId:N}");
}
~~~~

with:

~~~~csharp
    }

    private static byte[] AssociatedData(Guid recordId, Guid itemId) => Encoding.ASCII.GetBytes($"vitals-secret-v1:{recordId:N}:{itemId:N}");

    private static byte[] SettingData(string settingKey) => Encoding.UTF8.GetBytes($"vitals-setting-v1:{settingKey}");
}
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
using Microsoft.EntityFrameworkCore.Metadata;
using Vitals.Core;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Data.Audit;
~~~~

with:

~~~~csharp
using Microsoft.EntityFrameworkCore.Metadata;
using Vitals.Core;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;

namespace Vitals.Data.Audit;
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
/// <list type="bullet">
/// <item>bookkeeping that the event itself already says (who and when) or that changes on every save (stamps), and
/// storage details (a secret's key id, nonce and tag, an attachment's file name on disk), which are left out;</item>
/// <item>values that must never be stored twice (a password hash, a secret's ciphertext), which appear only as
/// <c>{ "redacted": true }</c> under a plain name;</item>
/// <item>a record's document, which is reduced to the field keys whose values changed (<see cref="DocumentDiff"/>).</item>
/// </list>
/// A logo uploaded for the export theme isn't audited until a save uses it (the save is a setting change).
~~~~

with:

~~~~csharp
/// <list type="bullet">
/// <item>bookkeeping that the event itself already says (who and when) or that changes on every save (stamps), and
/// storage details (a secret's key id, nonce and tag, an attachment's file name on disk), which are left out;</item>
/// <item>values that must never be stored twice (a password hash, a secret's ciphertext, the mail relay's encrypted
/// password), which appear only as <c>{ "redacted": true }</c> under a plain name;</item>
/// <item>a record's document, which is reduced to the field keys whose values changed (<see cref="DocumentDiff"/>).</item>
/// </list>
/// A logo uploaded for the export theme isn't audited until a save uses it (the save is a setting change).
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
            AuditEntityTypes.Setting,
            e => (string)e.Property(nameof(AppSettingEntity.Key)).CurrentValue!,
            _ => null,
            Skip: e => ExportThemeService.IsUploadKey((string?)e.Property(nameof(AppSettingEntity.Key)).CurrentValue)),
        [typeof(VitalsUser)] = new(
            AuditEntityTypes.User,
            e => Id(e),
~~~~

with:

~~~~csharp
            AuditEntityTypes.Setting,
            e => (string)e.Property(nameof(AppSettingEntity.Key)).CurrentValue!,
            _ => null,
            Skip: e => ExportThemeService.IsUploadKey((string?)e.Property(nameof(AppSettingEntity.Key)).CurrentValue),
            RedactedRow: e => ReminderSettingsService.IsPasswordKey((string?)e.Property(nameof(AppSettingEntity.Key)).CurrentValue) ? "password" : null),
        [typeof(VitalsUser)] = new(
            AuditEntityTypes.User,
            e => Id(e),
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
        var changes = new JsonObject();
        var added = entry.State == EntityState.Added;
        var deleted = entry.State == EntityState.Deleted;
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (Bookkeeping.Contains(name) || rule.Ignored.Contains(name))
            {
                continue;
            }

~~~~

with:

~~~~csharp
        var changes = new JsonObject();
        var added = entry.State == EntityState.Added;
        var deleted = entry.State == EntityState.Deleted;
        var redactedRow = rule.RedactedRow?.Invoke(entry);
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (Bookkeeping.Contains(name) || rule.Ignored.Contains(name))
            {
                continue;
            }

            if (redactedRow is not null && !property.Metadata.IsPrimaryKey())
            {
                if (added || deleted || !property.Metadata.GetValueComparer().Equals(property.OriginalValue, property.CurrentValue))
                {
                    changes[redactedRow] = new JsonObject { ["redacted"] = true };
                }

                continue;
            }

~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
    /// <param name="Ignored">Properties never recorded.</param>
    /// <param name="Redacted">Properties recorded only as changed, under the given name, never with their values.</param>
    /// <param name="Skip">Rows of the type that are not audited at all (a logo waiting for the export theme's next save).</param>
    private sealed record AuditRule(
        string EntityType,
        Func<EntityEntry, string> EntityId,
        Func<EntityEntry, Guid?> RecordId,
        string[]? Ignored = null,
        IReadOnlyDictionary<string, string>? Redacted = null,
        Func<EntityEntry, bool>? Skip = null)
    {
        public string[] Ignored { get; } = Ignored ?? [];

~~~~

with:

~~~~csharp
    /// <param name="Ignored">Properties never recorded.</param>
    /// <param name="Redacted">Properties recorded only as changed, under the given name, never with their values.</param>
    /// <param name="Skip">Rows of the type that are not audited at all (a logo waiting for the export theme's next save).</param>
    /// <param name="RedactedRow">
    /// For rows whose every value is secret (the mail relay's password setting), the name they are recorded as changed under, never with their values.
    /// </param>
    private sealed record AuditRule(
        string EntityType,
        Func<EntityEntry, string> EntityId,
        Func<EntityEntry, Guid?> RecordId,
        string[]? Ignored = null,
        IReadOnlyDictionary<string, string>? Redacted = null,
        Func<EntityEntry, bool>? Skip = null,
        Func<EntityEntry, string?>? RedactedRow = null)
    {
        public string[] Ignored { get; } = Ignored ?? [];

~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
        await UpsertAsync(DefaultReviewCycleDaysKey, JsonSerializer.Serialize(values.DefaultReviewCycleDays), cancellationToken);
        await UpsertAsync(ExpiryReminderWindowsKey, JsonSerializer.Serialize(values.ExpiryReminderWindows), cancellationToken);
        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, Versions.Settings, expectedVersion, cancellationToken))
        {
            return OperationResult<SettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Settings, cancellationToken));
~~~~

with:

~~~~csharp
        await UpsertAsync(DefaultReviewCycleDaysKey, JsonSerializer.Serialize(values.DefaultReviewCycleDays), cancellationToken);
        await UpsertAsync(ExpiryReminderWindowsKey, JsonSerializer.Serialize(values.ExpiryReminderWindows), cancellationToken);
        Versions.Bump(db, counter);
        if (!before.ExpiryReminderWindows.SequenceEqual(values.ExpiryReminderWindows))
        {
            // The Reminders settings page shows the windows too: a save from a copy read before this one is refused.
            Versions.Bump(db, await db.Counters.SingleOrDefaultAsync(c => c.Name == Versions.Reminders, cancellationToken) ?? new CounterEntity { Name = Versions.Reminders, Value = 0 });
        }
        if (!await Versions.SaveAsync(db, Versions.Settings, expectedVersion, cancellationToken))
        {
            return OperationResult<SettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Settings, cancellationToken));
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
            ? [new FieldError("defaultReviewCycleDays", $"Use a number of days from {LookupService.MinReviewCycleDays} to {LookupService.MaxReviewCycleDays}.")]
            : [];

    private static List<FieldError> WindowErrors(IReadOnlyList<int>? windows)
    {
        var path = FieldPath.Root("expiryReminderWindows");
        if (windows is null || windows.Count == 0)
        {
            return [new FieldError(path, "Add at least one reminder window.")];
~~~~

with:

~~~~csharp
            ? [new FieldError("defaultReviewCycleDays", $"Use a number of days from {LookupService.MinReviewCycleDays} to {LookupService.MaxReviewCycleDays}.")]
            : [];

    /// <summary>The reminder windows' problems, keyed under <paramref name="name"/> (the Reminders settings page says <c>windows</c>).</summary>
    internal static List<FieldError> WindowErrors(IReadOnlyList<int>? windows, string name = "expiryReminderWindows")
    {
        var path = FieldPath.Root(name);
        if (windows is null || windows.Count == 0)
        {
            return [new FieldError(path, "Add at least one reminder window.")];
~~~~

Create `src/Vitals.Data/Reminders/ReminderSettings.cs`:

~~~~csharp
using Vitals.Email;

namespace Vitals.Data.Reminders;

/// <summary>
/// How reminders are sent (sub-project 5 spec 3 "5b"): on or off, the mail relay (its host, port and security, and an
/// optional user name; the password is kept apart and never shown), the sender, the address people use to reach VITALS
/// (every link in an email starts with it), the time of the daily run (the server's local time), the windows (days
/// before a date) and how often an overdue review is reminded again. <see cref="Defaults"/> is what a new install has:
/// off, port 587 with STARTTLS, "VITALS", 07:00, 90, 30 and 7 days, every 7 days.
/// </summary>
public sealed record ReminderSettingsValues(
    bool Enabled,
    string? SmtpHost,
    int SmtpPort,
    SmtpSecurity SmtpSecurity,
    string? SmtpUserName,
    string SenderName,
    string? SenderAddress,
    string? PublicBaseUrl,
    TimeOnly RunAt,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays)
{
    public static ReminderSettingsValues Defaults { get; } = new(false, null, 587, SmtpSecurity.StartTls, null, "VITALS", null, null, new TimeOnly(7, 0), [90, 30, 7], 7);
}

/// <summary>
/// The settings in force with their version: <see cref="PasswordSet"/> says whether the relay has a password (never what
/// it is); <see cref="Configured"/> names the settings the server's configuration sets (<c>Reminders:*</c>), which win
/// over what is stored and can't be changed here; <see cref="ConfigurationProblems"/> says which configured values were
/// ignored because they break the rules.
/// </summary>
public sealed record ReminderSettingsSnapshot(
    ReminderSettingsValues Values,
    bool PasswordSet,
    IReadOnlyList<string> Configured,
    IReadOnlyList<string> ConfigurationProblems,
    long Version);

/// <summary>
/// What an Administrator saves (or tries with "Send a test email"). <see cref="Password"/> is null to keep the stored
/// password, empty to remove it, and anything else to replace it. Settings the configuration sets are ignored.
/// </summary>
public sealed record ReminderSettingsInput(
    bool Enabled,
    string? SmtpHost,
    int SmtpPort,
    SmtpSecurity SmtpSecurity,
    string? SmtpUserName,
    string? Password,
    string? SenderName,
    string? SenderAddress,
    string? PublicBaseUrl,
    string? RunAt,
    IReadOnlyList<int>? Windows,
    int OverdueRepeatDays)
{
    /// <summary>Every setting but the password, which says only whether it is kept, removed or replaced.</summary>
    public override string ToString() =>
        $"ReminderSettingsInput {{ Enabled = {Enabled}, SmtpHost = {SmtpHost}, SmtpPort = {SmtpPort}, SmtpSecurity = {SmtpSecurity}, SmtpUserName = {SmtpUserName}, "
        + $"Password = {(Password is null ? "(kept)" : Password.Length == 0 ? "(removed)" : "(replaced)")}, SenderName = {SenderName}, SenderAddress = {SenderAddress}, "
        + $"PublicBaseUrl = {PublicBaseUrl}, RunAt = {RunAt}, Windows = {(Windows is null ? null : string.Join(", ", Windows))}, OverdueRepeatDays = {OverdueRepeatDays} }}";
}

/// <summary>Everything sending needs: the relay (with its password), the sender, and the base of every link.</summary>
public sealed record ReminderSending(SmtpRelay Relay, EmailAddress Sender, string PublicBaseUrl);
~~~~

Create `src/Vitals.Data/Reminders/ReminderSettingsService.cs`:

~~~~csharp
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Email;

namespace Vitals.Data.Reminders;

/// <summary>
/// The Reminders settings (sub-project 5 spec 3 "5b"), stored in AppSettings: <see cref="SettingsKey"/> holds them as
/// JSON, the windows stay where they always were (<see cref="SettingsService.ExpiryReminderWindowsKey"/>), and the relay's
/// password has a row of its own (<see cref="PasswordKey"/>), encrypted with the secret values' key and bound to that key
/// (<see cref="SecretProtector.EncryptSetting"/>), so it is never stored as it is, never returned (only whether there is
/// one), and recorded in the audit log only as changed. Configuration (<c>Reminders:*</c>, for example
/// <c>Reminders:Smtp:Host</c>) sets the same values for automated installs and wins over what is stored; a configured
/// value that breaks the rules is ignored and said so. A save names the version it read, like every other settings page.
/// </summary>
public sealed class ReminderSettingsService(VitalsDbContext db, SecretProtector protector, IConfiguration configuration)
{
    public const string SettingsKey = "Reminders";

    public const string PasswordKey = "Reminders:SmtpPassword";

    public const string ConfigurationSection = "Reminders";

    public const int MaxOverdueRepeatDays = 90;

    public const string RequiredToTurnOnMessage = "Needed before reminders can be turned on.";

    public const string SignInNeedsTlsMessage = "Signing in needs STARTTLS or TLS, so the password never crosses the network as plain text. Choose STARTTLS or TLS, or leave the user name empty.";

    /// <summary>Said when <c>Reminders:Smtp:Password</c> is configured without the rest of the relay it belongs to.</summary>
    public const string ConfiguredPasswordAloneMessage = "Reminders:Smtp:Password is used only with Reminders:Smtp:Host, Reminders:Smtp:Port, Reminders:Smtp:Security and Reminders:Smtp:UserName configured too, so the relay it goes to can’t be changed on the page; it was ignored.";

    /// <summary>What a relay is, for a password: a configured password needs all of them configured.</summary>
    private static readonly string[] RelayParts = ["smtp.host", "smtp.port", "smtp.security", "smtp.userName"];

    public const string RelayChangedMessage = "The relay changed, so enter its password again, or remove it: a saved password only goes to the relay it was saved for.";

    private const string ChangedMessage = "Someone else changed the reminder settings. Reload them and try again.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Each setting by the name errors and <see cref="ReminderSettingsSnapshot.Configured"/> use, and its configuration key.</summary>
    public static IReadOnlyDictionary<string, string> ConfigurationKeys { get; } = new Dictionary<string, string>
    {
        ["enabled"] = "Reminders:Enabled",
        ["smtp.host"] = "Reminders:Smtp:Host",
        ["smtp.port"] = "Reminders:Smtp:Port",
        ["smtp.security"] = "Reminders:Smtp:Security",
        ["smtp.userName"] = "Reminders:Smtp:UserName",
        ["smtp.password"] = "Reminders:Smtp:Password",
        ["senderName"] = "Reminders:SenderName",
        ["senderAddress"] = "Reminders:SenderAddress",
        ["publicBaseUrl"] = "Reminders:PublicBaseUrl",
        ["runAt"] = "Reminders:RunAt",
        ["windows"] = "Reminders:Windows",
        ["overdueRepeatDays"] = "Reminders:OverdueRepeatDays",
    };

    /// <summary>True for the row that holds the relay's password: the audit log records only that it changed.</summary>
    public static bool IsPasswordKey(string? key) => string.Equals(key, PasswordKey, StringComparison.Ordinal);

    public async Task<ReminderSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next save is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Reminders, cancellationToken);
        var (values, configured, problems) = await EffectiveAsync(cancellationToken);
        var passwordSet = configured.Contains("smtp.password") || await db.AppSettings.AnyAsync(s => s.Key == PasswordKey, cancellationToken);
        return new ReminderSettingsSnapshot(values, passwordSet, configured, problems, version);
    }

    /// <summary>
    /// Checks and stores every setting the configuration doesn't set. With reminders turned on, the relay's host, the
    /// sender's address and the public address are needed. <paramref name="expectedVersion"/> is the version read; if the
    /// settings changed since, the result is Conflict and nothing is written. The windows are the app-wide setting
    /// (<c>GET settings</c> shows them too), so its version moves as well.
    /// </summary>
    public async Task<OperationResult<ReminderSettingsSnapshot>> UpdateAsync(ReminderSettingsInput input, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (current, configured, _) = await EffectiveAsync(cancellationToken);
        var (values, errors) = Check(input, current, configured);
        if (errors.Count == 0)
        {
            errors.AddRange(Required(values));
        }

        if (errors.Count == 0 && input.Password is null && !configured.Contains("smtp.password") && RelayChanged(values, current)
            && await db.AppSettings.AnyAsync(s => s.Key == PasswordKey, cancellationToken))
        {
            errors.Add(new FieldError("smtp.password", RelayChangedMessage));
        }

        if (errors.Count > 0)
        {
            return OperationResult<ReminderSettingsSnapshot>.Invalid(errors);
        }

        if (await Versions.CheckAsync(db, Versions.Reminders, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<ReminderSettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Reminders, cancellationToken));
        }

        var stored = await ReadStoredAsync(cancellationToken) ?? new StoredReminders();
        StoredReminders next = new()
        {
            Enabled = configured.Contains("enabled") ? stored.Enabled : values.Enabled,
            SmtpHost = configured.Contains("smtp.host") ? stored.SmtpHost : values.SmtpHost,
            SmtpPort = configured.Contains("smtp.port") ? stored.SmtpPort : values.SmtpPort,
            SmtpSecurity = configured.Contains("smtp.security") ? stored.SmtpSecurity : values.SmtpSecurity,
            SmtpUserName = configured.Contains("smtp.userName") ? stored.SmtpUserName : values.SmtpUserName,
            SenderName = configured.Contains("senderName") ? stored.SenderName : values.SenderName,
            SenderAddress = configured.Contains("senderAddress") ? stored.SenderAddress : values.SenderAddress,
            PublicBaseUrl = configured.Contains("publicBaseUrl") ? stored.PublicBaseUrl : values.PublicBaseUrl,
            RunAt = configured.Contains("runAt") ? stored.RunAt : values.RunAt.ToString("HH:mm", CultureInfo.InvariantCulture),
            OverdueRepeatDays = configured.Contains("overdueRepeatDays") ? stored.OverdueRepeatDays : values.OverdueRepeatDays,
        };
        await UpsertAsync(SettingsKey, JsonSerializer.Serialize(next, Json), cancellationToken);

        if (!configured.Contains("windows") && !current.Windows.SequenceEqual(values.Windows))
        {
            await UpsertAsync(SettingsService.ExpiryReminderWindowsKey, JsonSerializer.Serialize(values.Windows), cancellationToken);
            var settingsCounter = await db.Counters.SingleOrDefaultAsync(c => c.Name == Versions.Settings, cancellationToken) ?? new CounterEntity { Name = Versions.Settings, Value = 0 };
            Versions.Bump(db, settingsCounter);
        }

        if (!configured.Contains("smtp.password") && input.Password is { } password)
        {
            var row = await db.AppSettings.FindAsync([PasswordKey], cancellationToken);
            if (password.Length == 0)
            {
                if (row is not null)
                {
                    db.AppSettings.Remove(row);
                }
            }
            else
            {
                await UpsertAsync(PasswordKey, JsonSerializer.Serialize(StoredSecret.From(protector.EncryptSetting(password, PasswordKey)), Json), cancellationToken);
            }
        }

        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, Versions.Reminders, expectedVersion, cancellationToken))
        {
            return OperationResult<ReminderSettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Reminders, cancellationToken));
        }

        return OperationResult<ReminderSettingsSnapshot>.Ok(await GetAsync(cancellationToken));
    }

    /// <summary>
    /// What sending needs, from the settings in force, or from <paramref name="draft"/> (the page's values, saved or not:
    /// "Send a test email") over them, the configured ones still winning. Invalid, saying which, when the relay's host, the
    /// sender's address or the public address is missing, or the stored password can't be read. Whether reminders are on
    /// isn't asked: the job checks that itself, and a test email goes either way.
    /// </summary>
    public async Task<OperationResult<ReminderSending>> SendingAsync(ReminderSettingsInput? draft = null, CancellationToken cancellationToken = default)
    {
        var (current, configured, _) = await EffectiveAsync(cancellationToken);
        var values = current;
        var errors = new List<FieldError>();
        if (draft is not null)
        {
            (values, errors) = Check(draft, current, configured);
        }

        if (errors.Count == 0)
        {
            errors.AddRange(Required(values with { Enabled = true }));
        }

        if (values.SmtpUserName is not null && values.SmtpSecurity == SmtpSecurity.None && !errors.Any(e => e.Path == "smtp.userName"))
        {
            errors.Add(new FieldError("smtp.userName", SignInNeedsTlsMessage));
        }

        string? password;
        if (configured.Contains("smtp.password"))
        {
            password = configuration[ConfigurationKeys["smtp.password"]];
        }
        else if (draft?.Password is { } typed)
        {
            password = typed.Length > 0 ? typed : null;
        }
        else if (draft is not null && values.SmtpUserName is not null && RelayChanged(values, current))
        {
            // The saved password only goes to the relay it was saved for: a test of another one needs it typed.
            password = null;
            errors.Add(new FieldError("smtp.password", RelayChangedMessage));
        }
        else
        {
            (password, var problem) = await ReadStoredPasswordAsync(cancellationToken);
            if (problem is not null && !string.IsNullOrEmpty(values.SmtpUserName))
            {
                errors.Add(new FieldError("smtp.password", problem));
            }
        }

        if (errors.Count > 0)
        {
            return OperationResult<ReminderSending>.Invalid(errors);
        }

        return OperationResult<ReminderSending>.Ok(new ReminderSending(
            new SmtpRelay(values.SmtpHost!, values.SmtpPort, values.SmtpSecurity, values.SmtpUserName, string.IsNullOrEmpty(values.SmtpUserName) ? null : password),
            new EmailAddress(values.SenderAddress!, values.SenderName),
            values.PublicBaseUrl!));
    }

    /// <summary>The settings in force: the defaults, then what is stored (each value that keeps the rules), then configuration.</summary>
    private async Task<(ReminderSettingsValues Values, IReadOnlyList<string> Configured, IReadOnlyList<string> Problems)> EffectiveAsync(CancellationToken cancellationToken)
    {
        var defaults = ReminderSettingsValues.Defaults;
        var stored = await ReadStoredAsync(cancellationToken) ?? new StoredReminders();
        var windows = (await SettingsService.ReadValuesAsync(db, cancellationToken)).ExpiryReminderWindows;
        var host = Host(stored.SmtpHost, out var hostError);
        var user = OneLine(stored.SmtpUserName, ColumnLengths.UserName, out var userError);
        var senderName = OneLine(stored.SenderName, MaxSenderName, out var nameError);
        var address = Address(stored.SenderAddress, out var addressError);
        var url = BaseUrl(stored.PublicBaseUrl, out var urlError);
        var values = new ReminderSettingsValues(
            stored.Enabled ?? defaults.Enabled,
            hostError is null ? host : null,
            stored.SmtpPort is { } port && PortError(port) is null ? port : defaults.SmtpPort,
            stored.SmtpSecurity is { } security && Enum.IsDefined(security) ? security : defaults.SmtpSecurity,
            userError is null ? user : null,
            nameError is null && senderName is not null ? senderName : defaults.SenderName,
            addressError is null ? address : null,
            urlError is null ? url : null,
            (stored.RunAt is null ? null : Time(stored.RunAt, out _)) ?? defaults.RunAt,
            windows,
            stored.OverdueRepeatDays is { } repeat && RepeatError(repeat) is null ? repeat : defaults.OverdueRepeatDays);

        var configured = new List<string>();
        var problems = new List<string>();
        foreach (var (setting, key) in ConfigurationKeys)
        {
            // The windows may also be configured as a list (Reminders:Windows:0, Reminders:Windows:1, …).
            var text = configuration[key] ?? (setting == "windows" ? string.Join(',', configuration.GetSection(key).GetChildren().Select(c => c.Value)) : null);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            string? error = null;
            switch (setting)
            {
                case "enabled":
                    if (bool.TryParse(text.Trim(), out var enabled))
                    {
                        values = values with { Enabled = enabled };
                    }
                    else
                    {
                        error = "Use true or false.";
                    }

                    break;
                case "smtp.host":
                    values = Configure(values, Host(text, out error), error, v => values with { SmtpHost = v });
                    break;
                case "smtp.port":
                    if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var configuredPort) && PortError(configuredPort) is null)
                    {
                        values = values with { SmtpPort = configuredPort };
                    }
                    else
                    {
                        error = PortError(0);
                    }

                    break;
                case "smtp.security":
                    if (Enum.TryParse<SmtpSecurity>(text.Trim(), ignoreCase: true, out var configuredSecurity) && Enum.IsDefined(configuredSecurity) && !int.TryParse(text, out _))
                    {
                        values = values with { SmtpSecurity = configuredSecurity };
                    }
                    else
                    {
                        error = "Use None, StartTls or Tls.";
                    }

                    break;
                case "smtp.userName":
                    values = Configure(values, OneLine(text, ColumnLengths.UserName, out error), error, v => values with { SmtpUserName = v });
                    break;
                case "smtp.password":
                    break;
                case "senderName":
                    values = Configure(values, OneLine(text, MaxSenderName, out error), error, v => values with { SenderName = v! });
                    break;
                case "senderAddress":
                    values = Configure(values, Address(text, out error), error, v => values with { SenderAddress = v });
                    break;
                case "publicBaseUrl":
                    values = Configure(values, BaseUrl(text, out error), error, v => values with { PublicBaseUrl = v });
                    break;
                case "runAt":
                    if (Time(text, out error) is { } configuredTime)
                    {
                        values = values with { RunAt = configuredTime };
                    }

                    break;
                case "windows":
                    var parts = text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                    var parsed = parts.Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : -1).ToList();
                    if (parsed.Count > 0 && SettingsService.WindowErrors(parsed, "windows").Count == 0)
                    {
                        values = values with { Windows = parsed };
                    }
                    else
                    {
                        error = "List days from longest to shortest, each from 1 to 365, for example 90,30,7.";
                    }

                    break;
                case "overdueRepeatDays":
                    if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var configuredRepeat) && RepeatError(configuredRepeat) is null)
                    {
                        values = values with { OverdueRepeatDays = configuredRepeat };
                    }
                    else
                    {
                        error = RepeatError(0);
                    }

                    break;
            }

            if (error is null)
            {
                configured.Add(setting);
            }
            else
            {
                problems.Add($"{key} isn’t valid, so it was ignored. {error}");
            }
        }

        // A configured password goes only to the relay configured with it: with any part of that relay left to this page,
        // an Administrator could point it at another server and have VITALS sign in there with it.
        if (configured.Contains("smtp.password") && !RelayParts.All(configured.Contains))
        {
            configured.Remove("smtp.password");
            problems.Add(ConfiguredPasswordAloneMessage);
        }

        return (values, configured, problems);
    }

    private static ReminderSettingsValues Configure(ReminderSettingsValues values, string? value, string? error, Func<string?, ReminderSettingsValues> apply) =>
        error is null && value is not null ? apply(value) : values;

    /// <summary>Checks the input (all but whether what turning reminders on needs is there); the settings the configuration sets keep their configured values.</summary>
    private static (ReminderSettingsValues Values, List<FieldError> Errors) Check(ReminderSettingsInput input, ReminderSettingsValues current, IReadOnlyList<string> configured)
    {
        var errors = new List<FieldError>();
        void Add(string path, string? error)
        {
            if (error is not null && !configured.Contains(path))
            {
                errors.Add(new FieldError(path, error));
            }
        }

        var host = Host(input.SmtpHost, out var hostError);
        Add("smtp.host", hostError);
        Add("smtp.port", PortError(input.SmtpPort));
        Add("smtp.security", Enum.IsDefined(input.SmtpSecurity) ? null : "Choose None, STARTTLS or TLS.");
        var user = OneLine(input.SmtpUserName, ColumnLengths.UserName, out var userError);
        Add("smtp.userName", userError);
        if (userError is null && (configured.Contains("smtp.userName") ? current.SmtpUserName : user) is not null
            && (configured.Contains("smtp.security") ? current.SmtpSecurity : input.SmtpSecurity) == SmtpSecurity.None)
        {
            Add(configured.Contains("smtp.userName") ? "smtp.security" : "smtp.userName", SignInNeedsTlsMessage);
        }
        if (input.Password is { Length: > 0 } password && (password.Length > MaxPassword || password.Any(char.IsControl)))
        {
            Add("smtp.password", $"Use one line of at most {MaxPassword} characters.");
        }

        var senderName = OneLine(input.SenderName, MaxSenderName, out var nameError);
        Add("senderName", nameError ?? (senderName is null ? "Enter the name emails come from, for example VITALS." : null));
        var address = Address(input.SenderAddress, out var addressError);
        Add("senderAddress", addressError);
        var url = BaseUrl(input.PublicBaseUrl, out var urlError);
        Add("publicBaseUrl", urlError);
        var runAt = Time(input.RunAt, out var timeError);
        Add("runAt", timeError);
        if (!configured.Contains("windows"))
        {
            errors.AddRange(SettingsService.WindowErrors(input.Windows, "windows"));
        }

        Add("overdueRepeatDays", RepeatError(input.OverdueRepeatDays));

        bool Has(string path) => configured.Contains(path);
        var values = new ReminderSettingsValues(
            Has("enabled") ? current.Enabled : input.Enabled,
            Has("smtp.host") ? current.SmtpHost : host,
            Has("smtp.port") ? current.SmtpPort : input.SmtpPort,
            Has("smtp.security") ? current.SmtpSecurity : input.SmtpSecurity,
            Has("smtp.userName") ? current.SmtpUserName : user,
            Has("senderName") ? current.SenderName : senderName ?? current.SenderName,
            Has("senderAddress") ? current.SenderAddress : address,
            Has("publicBaseUrl") ? current.PublicBaseUrl : url,
            Has("runAt") ? current.RunAt : runAt ?? current.RunAt,
            Has("windows") ? current.Windows : input.Windows ?? current.Windows,
            Has("overdueRepeatDays") ? current.OverdueRepeatDays : input.OverdueRepeatDays);
        return (values, errors);
    }

    /// <summary>True when the relay is another one: its host, port, security or user name differ.</summary>
    private static bool RelayChanged(ReminderSettingsValues next, ReminderSettingsValues current) =>
        !string.Equals(next.SmtpHost, current.SmtpHost, StringComparison.OrdinalIgnoreCase)
        || next.SmtpPort != current.SmtpPort
        || next.SmtpSecurity != current.SmtpSecurity
        || !string.Equals(next.SmtpUserName, current.SmtpUserName, StringComparison.Ordinal);

    /// <summary>With reminders on, the relay's host, the sender's address and the public address are needed.</summary>
    private static IEnumerable<FieldError> Required(ReminderSettingsValues values)
    {
        if (!values.Enabled)
        {
            yield break;
        }

        if (values.SmtpHost is null)
        {
            yield return new FieldError("smtp.host", RequiredToTurnOnMessage);
        }

        if (values.SenderAddress is null)
        {
            yield return new FieldError("senderAddress", RequiredToTurnOnMessage);
        }

        if (values.PublicBaseUrl is null)
        {
            yield return new FieldError("publicBaseUrl", RequiredToTurnOnMessage);
        }
    }

    private const int MaxSenderName = 100;
    private const int MaxPassword = 500;
    private const int MaxUrl = 500;

    private static string? Host(string? text, out string? error)
    {
        error = null;
        var host = text?.Trim();
        if (string.IsNullOrEmpty(host))
        {
            return null;
        }

        if (!Validators.IsHostName(host) && !Validators.IsIpAddress(host))
        {
            error = "Enter a host name or IP address, for example smtp-relay.example.org.";
        }

        return host;
    }

    private static string? PortError(int port) => port is < 1 or > 65535 ? "Use a port from 1 to 65535." : null;

    private static string? RepeatError(int days) => days is < 1 or > MaxOverdueRepeatDays ? $"Use a number of days from 1 to {MaxOverdueRepeatDays}." : null;

    private static string? OneLine(string? text, int max, out string? error)
    {
        error = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > max || trimmed.Any(char.IsControl))
        {
            error = $"Use one line of at most {max} characters.";
        }

        return trimmed;
    }

    private static string? Address(string? text, out string? error)
    {
        error = null;
        var address = text?.Trim();
        if (string.IsNullOrEmpty(address))
        {
            return null;
        }

        if (address.Length > ColumnLengths.Email || !Validators.IsEmail(address))
        {
            error = "Enter a valid email address.";
        }

        return address;
    }

    /// <summary>An absolute http or https address with nothing after its path (no query, no fragment, no user name), without a trailing slash.</summary>
    private static string? BaseUrl(string? text, out string? error)
    {
        error = null;
        var url = text?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        if (url.Length > MaxUrl || url.Any(char.IsControl) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 || url.Contains(' ', StringComparison.Ordinal))
        {
            error = "Enter the address people use to reach VITALS, for example https://vitals.example.org.";
        }

        return url;
    }

    private static TimeOnly? Time(string? text, out string? error)
    {
        error = null;
        if (TimeOnly.TryParseExact(text?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return time;
        }

        error = "Use a time of day as HH:mm, for example 07:00.";
        return null;
    }

    private async Task<StoredReminders?> ReadStoredAsync(CancellationToken cancellationToken)
    {
        var json = await db.AppSettings.AsNoTracking().Where(s => s.Key == SettingsKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<StoredReminders>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The stored password, or why it can't be read. Neither when there is none.</summary>
    private async Task<(string? Password, string? Problem)> ReadStoredPasswordAsync(CancellationToken cancellationToken)
    {
        var json = await db.AppSettings.AsNoTracking().Where(s => s.Key == PasswordKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (json is null)
        {
            return (null, null);
        }

        try
        {
            var stored = JsonSerializer.Deserialize<StoredSecret>(json, Json) ?? throw new JsonException();
            return (protector.DecryptSetting(stored.ToEncrypted(), PasswordKey), null);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or CryptographicException or InvalidOperationException or ArgumentException)
        {
            return (null, "The stored password can’t be read: its key isn’t configured on this server, or it was changed in the database. Enter it again.");
        }
    }

    private async Task UpsertAsync(string key, string json, CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.FindAsync([key], cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = key, Value = json });
        }
        else
        {
            row.Value = json;
        }
    }

    /// <summary>The settings as stored. Every member may be missing or wrong in a stored value; <see cref="EffectiveAsync"/> decides.</summary>
    private sealed class StoredReminders
    {
        public bool? Enabled { get; set; }

        public string? SmtpHost { get; set; }

        public int? SmtpPort { get; set; }

        public SmtpSecurity? SmtpSecurity { get; set; }

        public string? SmtpUserName { get; set; }

        public string? SenderName { get; set; }

        public string? SenderAddress { get; set; }

        public string? PublicBaseUrl { get; set; }

        public string? RunAt { get; set; }

        public int? OverdueRepeatDays { get; set; }
    }

    /// <summary>The password as stored: its key's id and the AES-GCM parts, base64.</summary>
    private sealed class StoredSecret
    {
        public string KeyId { get; set; } = string.Empty;

        public string Nonce { get; set; } = string.Empty;

        public string Tag { get; set; } = string.Empty;

        public string Ciphertext { get; set; } = string.Empty;

        public static StoredSecret From(EncryptedSecret secret) => new()
        {
            KeyId = secret.KeyId,
            Nonce = Convert.ToBase64String(secret.Nonce),
            Tag = Convert.ToBase64String(secret.Tag),
            Ciphertext = Convert.ToBase64String(secret.Ciphertext),
        };

        public EncryptedSecret ToEncrypted() => new(Convert.FromBase64String(Ciphertext), Convert.FromBase64String(Nonce), Convert.FromBase64String(Tag), KeyId);
    }
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
~~~~

with:

~~~~csharp
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<DashboardService>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

with:

~~~~csharp
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<DashboardService>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<ReminderSettingsService>(provider, configuration));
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
Passed!  - Failed:     0, Passed:    16, Skipped:     0, Total:    16
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   837, Skipped:     0, Total:   837
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Audit/AuditCapture.cs src/Vitals.Data/Reminders/ReminderSettings.cs src/Vitals.Data/Reminders/ReminderSettingsService.cs src/Vitals.Data/Secrets/SecretProtector.cs src/Vitals.Data/ServiceCollectionExtensions.cs src/Vitals.Data/Settings/SettingsService.cs src/Vitals.Data/Versions.cs src/Vitals.Data/Vitals.Data.csproj
git add tests/Vitals.Data.Tests/Reminders/ReminderSettingsServiceTests.cs tests/Vitals.Data.Tests/Secrets/SecretProtectorTests.cs tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -q -F - <<'EOF'
feat(data): the Reminders settings: stored with the password encrypted (never returned, redacted in the audit log), configuration first, and what sending needs

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: The digest and the test email

Decision 98 (spec 5 section 3: "one digest per recipient: items grouped by system, each with its kind, name, date, days left or overdue age, a link to the record, and an 'Acknowledge' link"; the approved sample `docs/design-samples/sub-project-5/reminder-email.html`). `DigestRenderer.Render` makes the subject, the plain text and the HTML from a `Digest`, ported from the sample's own script: the golden files are the sample's output for Marcus Lee, and the renderer reproduces them byte for byte. Everything a record holds is escaped in the HTML and made one line in the text and the subject (a record name is cut at 60 characters in the subject), so a name can't add headers or markup. Links are the public address, the record's path and, for Acknowledge, `?acknowledge={reminder id}`: no token, so a link grants nothing by itself. `RenderTest` makes the test email.

**Files:**
- Create: `src/Vitals.Email/Digest.cs`, `src/Vitals.Email/DigestRenderer.cs`
- Test: `tests/Vitals.Email.Tests/DigestRendererTests.cs`, `tests/Vitals.Email.Tests/Golden/marcus-digest.html`, `tests/Vitals.Email.Tests/Golden/marcus-digest.txt`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Email.Tests/DigestRendererTests.cs`:

~~~~csharp
using System.Runtime.CompilerServices;

namespace Vitals.Email.Tests;

/// <summary>
/// The digest and the test email. Marcus Lee's digest is the approved sample's (<c>docs/design-samples/sub-project-5/
/// reminder-email.html</c>): <c>Golden/marcus-digest.txt</c> and <c>.html</c> are what the sample's own renderer writes.
/// </summary>
public sealed class DigestRendererTests
{
    private const string Base = "https://vitals.riverton.example";

    private static readonly DateOnly Thursday = new(2026, 10, 1);
    private static readonly Guid Feed = Guid.Parse("0192f3a4-71d0-7c3b-8e52-0b9d6a11f0c2");
    private static readonly Guid Permit = Guid.Parse("0192f3a2-9b17-7d40-a6c3-3e8f1b5d2a77");

    private static DigestItem SftpSecret(int daysLeft = 30, int window = 30, int? next = 7) => new(
        Guid.Parse("0192f6c9-0e44-7a18-b3f1-9c2d57e4a610"),
        Feed,
        "Payroll export feed",
        IsComponent: true,
        Expiry: new DigestExpiry(DigestExpiryKind.Secret, "svc_harbor_sftp", Thursday.AddDays(daysLeft), daysLeft, window, next, next is { } n ? Thursday.AddDays(daysLeft - n) : null));

    private static DigestItem PermitReview(DateOnly? lastReviewed = null, bool byClass = true) => new(
        Guid.Parse("0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25"),
        Permit,
        "Permit Portal",
        IsComponent: false,
        Review: new DigestReview(new DateOnly(2026, 6, 3), 120, lastReviewed, lastReviewed is null ? null : "Jordan Castillo", new DateOnly(2025, 1, 14), "A", byClass ? 90 : 365, byClass, 7));

    private static Digest Marcus(params DigestSystem[] systems) => new(
        Thursday,
        "Marcus",
        "Riverton County IT",
        Base,
        systems.Length > 0 ? systems : [new DigestSystem("Harbor HR", "A", [SftpSecret()]), new DigestSystem("Permit Portal", "A", [PermitReview(new DateOnly(2026, 3, 5))])],
        [],
        ["Harbor HR", "Permit Portal"]);

    /// <summary>The text part with each item's lines joined by spaces, so a test needn't know where the words wrap.</summary>
    private static string Flat(string text) => text.Replace("\n  ", " ", StringComparison.Ordinal);

    private static string Golden(string name, [CallerFilePath] string here = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "Golden", name)).ReplaceLineEndings("\n").TrimEnd('\n');

    [Fact]
    public void Marcus_s_digest_is_the_approved_sample_in_text_and_html()
    {
        var email = DigestRenderer.Render(Marcus());

        Assert.Equal("VITALS: 2 things need attention on Harbor HR and Permit Portal", email.Subject);
        Assert.Equal(Golden("marcus-digest.txt"), email.Text);
        Assert.Equal(Golden("marcus-digest.html"), email.Html);
    }

    [Fact]
    public void The_subject_counts_things_and_names_up_to_three_systems()
    {
        DigestSystem System(string name) => new(name, "B", [SftpSecret()]);

        Assert.Equal("VITALS: 1 thing needs attention on Harbor HR", DigestRenderer.Render(Marcus(System("Harbor HR"))).Subject);
        Assert.Equal("VITALS: 3 things need attention on Harbor HR, Permit Portal and Grants Tracker", DigestRenderer.Render(Marcus(System("Harbor HR"), System("Permit Portal"), System("Grants Tracker"))).Subject);
        Assert.Equal("VITALS: 4 things need attention on Harbor HR, Permit Portal and 2 other systems", DigestRenderer.Render(Marcus(System("Harbor HR"), System("Permit Portal"), System("Grants Tracker"), System("311 Request Hub"))).Subject);
        Assert.Contains("1 thing in VITALS needs attention today. It links to its record.", DigestRenderer.Render(Marcus(System("Harbor HR"))).Text, StringComparison.Ordinal);
        var long3 = DigestRenderer.Render(Marcus(System(new string('a', 200)), System(new string('b', 200)), System(new string('c', 200)))).Subject;
        Assert.Equal($"VITALS: 3 things need attention on {new string('a', 59)}…, {new string('b', 59)}… and {new string('c', 59)}…", long3);
    }

    [Fact]
    public void What_a_record_holds_is_escaped_and_made_one_line()
    {
        var item = SftpSecret() with { RecordName = "Feed <b>&</b>\r\nBcc: evil@attacker.example", Expiry = SftpSecret().Expiry! with { Name = "<script>alert('x')</script>" } };

        var email = DigestRenderer.Render(Marcus(new DigestSystem("Harbor \"HR\"", "A", [item])));

        Assert.DoesNotContain("<script", email.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", email.Html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;", email.Html, StringComparison.Ordinal);
        Assert.Contains("Harbor &quot;HR&quot;", email.Html, StringComparison.Ordinal);
        Assert.Contains("* Secret: <script>alert('x')</script> (Feed <b>&</b> Bcc: evil@attacker.example)", email.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", email.Text, StringComparison.Ordinal);
        Assert.Equal("VITALS: 1 thing needs attention on Harbor \"HR\"", email.Subject);
    }

    [Fact]
    public void Links_start_with_the_public_address_and_carry_only_the_record_and_the_reminder()
    {
        var email = DigestRenderer.Render(Marcus() with { PublicBaseUrl = "https://vitals.riverton.example/" });

        var links = email.Text.Split('\n').Where(l => l.Contains("https://", StringComparison.Ordinal)).Select(l => l[l.IndexOf("https://", StringComparison.Ordinal)..]).ToList();
        Assert.Equal(
            [
                $"{Base}/components/{Feed}?acknowledge=0192f6c9-0e44-7a18-b3f1-9c2d57e4a610",
                $"{Base}/components/{Feed}",
                $"{Base}/systems/{Permit}?acknowledge=0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25",
                $"{Base}/systems/{Permit}",
                "https://vitals.riverton.example/",
            ],
            links);
        Assert.Contains($"href=\"{Base}/systems/{Permit}?acknowledge=0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25\"", email.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(12, 30, 7, "12 days left", "Expires Tuesday, October 13, 2026.", "This is its 30-day reminder. The next is at 7 days, on October 6.")]
    [InlineData(5, 7, 0, "5 days left", "Expires Tuesday, October 6, 2026.", "This is its 7-day reminder. The next is on the day it expires, October 6.")]
    [InlineData(1, 7, 0, "1 day left", "Expires Friday, October 2, 2026.", "This is its 7-day reminder. The next is on the day it expires, October 2.")]
    [InlineData(0, 0, null, "Expires today", "Expires today, Thursday, October 1, 2026.", "This is its last reminder. Changing its expiry date in VITALS closes it.")]
    [InlineData(-3, 0, null, "Expired 3 days ago", "Expired Monday, September 28, 2026.", "This is its last reminder. Changing its expiry date in VITALS closes it.")]
    [InlineData(95, 90, 30, "95 days left", "Expires Monday, January 4, 2027.", "This is its 90-day reminder. The next is at 30 days, on December 5.")]
    public void An_expiry_says_how_far_off_it_is_and_when_the_next_reminder_goes(int daysLeft, int window, int? next, string count, string line, string more)
    {
        var text = DigestRenderer.Render(Marcus(new DigestSystem("Harbor HR", "A", [SftpSecret(daysLeft, window, next)]))).Text;

        Assert.Contains($" {count} {line} {more} Acknowledge: ", Flat(text), StringComparison.Ordinal);
    }

    [Fact]
    public void Each_expiry_has_its_colour_and_a_watched_date_its_label()
    {
        var date = SftpSecret(48, 90, 30) with { RecordId = Permit, IsComponent = false, RecordName = "Permit Portal", Expiry = SftpSecret(48, 90, 30).Expiry! with { Kind = DigestExpiryKind.Date, Name = "Contract renewal" } };

        var email = DigestRenderer.Render(Marcus(new DigestSystem("Permit Portal", "A", [date, SftpSecret(6, 7, 0), SftpSecret(-2, 0, null)])));

        Assert.Contains("* Watched date: Contract renewal\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:16px;line-height:22px;font-weight:700;color:#111B27;padding:2px 0 6px;word-break:break-word;\">Contract renewal</div>", email.Html, StringComparison.Ordinal);
        Assert.Contains("bgcolor=\"#FFFFFF\" style=\"background:#FFFFFF;border:1px solid #5A6675;", email.Html, StringComparison.Ordinal);
        Assert.Equal(2, email.Html.Split("bgcolor=\"#C62D1F\" style=\"background:#C62D1F;border:1px solid #C62D1F;").Length - 1);
        Assert.Contains(">expired</div><div style=\"font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:28px;line-height:30px;font-weight:700;color:#FFFFFF;\">2d</div>", email.Html, StringComparison.Ordinal);
        Assert.Contains("Contract renewal expires in 48 days · svc_harbor_sftp expires in 6 days · svc_harbor_sftp expired 2 days ago", email.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_review_says_when_it_was_last_reviewed_and_on_which_cycle()
    {
        var never = PermitReview(byClass: false);
        var component = PermitReview(new DateOnly(2025, 3, 5)) with { IsComponent = true, RecordName = "Permit intake API", Review = PermitReview().Review! with { DueOn = new DateOnly(2025, 12, 2), LastReviewedOn = new DateOnly(2025, 3, 5), LastReviewedBy = "Jordan Castillo" } };

        var text = DigestRenderer.Render(Marcus(new DigestSystem("Permit Portal", "A", [never, component]))).Text;

        Assert.Contains("* Review overdue: Permit Portal needs its review 120 days overdue Added January 14, 2025 and not reviewed since. Systems are reviewed every 365 days unless their class says otherwise, so it was due June 3. This repeats every 7 days until someone marks Permit Portal as reviewed.", Flat(text), StringComparison.Ordinal);
        Assert.Contains("* Review overdue: Permit intake API needs its review 120 days overdue Last reviewed March 5, 2025, by Jordan Castillo. Components of class A systems are reviewed every 90 days, so it was due December 2, 2025.", Flat(text), StringComparison.Ordinal);
    }

    [Fact]
    public void It_says_why_the_person_got_it_and_names_the_organization_when_there_is_one()
    {
        var owner = DigestRenderer.Render(Marcus() with { OwnerOf = ["Harbor HR"], ContactOn = [], Organization = null, FirstName = null });
        var both = DigestRenderer.Render(Marcus() with { OwnerOf = ["Harbor HR"], ContactOn = ["Permit Portal", "Grants Tracker", "311 Request Hub"] });

        Assert.StartsWith("VITALS reminders · Thursday, October 1, 2026\n\nHello,\n", owner.Text, StringComparison.Ordinal);
        Assert.Contains("<strong style=\"color:#111B27;\">Why you got this:</strong> you’re the owner of Harbor HR. VITALS emails only system owners", owner.Html, StringComparison.Ordinal);
        Assert.EndsWith("\n\nVITALS · https://vitals.riverton.example", owner.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Riverton County IT", owner.Html, StringComparison.Ordinal);
        Assert.Contains("you’re the owner of Harbor HR and an internal support contact on Permit Portal, Grants Tracker and 311 Request Hub.", both.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_test_email_says_who_sent_it_and_that_the_relay_took_it()
    {
        var email = DigestRenderer.RenderTest(Thursday, "Marcus Lee", "smtp-relay.corp.riverton.example", 587, "Riverton County IT", Base);

        Assert.Equal("VITALS test email", email.Subject);
        Assert.Equal(
            """
            VITALS test email · Thursday, October 1, 2026

            This is a test email from VITALS, sent by Marcus Lee from the Reminder
            settings page.

            smtp-relay.corp.riverton.example accepted it on port 587, so reminder
            emails can go out from this server.

            --
            VITALS · Riverton County IT · https://vitals.riverton.example
            """.ReplaceLineEndings("\n"),
            email.Text);
        Assert.Contains("VITALS · Test email<span style=\"float:right;\">Thursday, October 1, 2026</span>", email.Html, StringComparison.Ordinal);
        Assert.Contains("sent by Marcus Lee from the Reminder settings page.</p>", email.Html, StringComparison.Ordinal);
    }
}
~~~~

Create `tests/Vitals.Email.Tests/Golden/marcus-digest.txt`:

~~~~text
VITALS reminders · Thursday, October 1, 2026

Hello Marcus,

2 things in VITALS need attention today. Each one links to its record.
Acknowledge says what was done and quiets it until its next reminder.

HARBOR HR (class A)
===================

* Secret: svc_harbor_sftp (Payroll export feed)
  30 days left
  Expires Saturday, October 31, 2026.
  This is its 30-day reminder. The next is at 7 days, on October 24.
  Acknowledge: https://vitals.riverton.example/components/0192f3a4-71d0-7c3b-8e52-0b9d6a11f0c2?acknowledge=0192f6c9-0e44-7a18-b3f1-9c2d57e4a610
  Open record: https://vitals.riverton.example/components/0192f3a4-71d0-7c3b-8e52-0b9d6a11f0c2

PERMIT PORTAL (class A)
=======================

* Review overdue: Permit Portal needs its review
  120 days overdue
  Last reviewed March 5, 2026, by Jordan Castillo. Class A systems are
  reviewed every 90 days, so it was due June 3.
  This repeats every 7 days until someone marks Permit Portal as
  reviewed.
  Acknowledge: https://vitals.riverton.example/systems/0192f3a2-9b17-7d40-a6c3-3e8f1b5d2a77?acknowledge=0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25
  Open record: https://vitals.riverton.example/systems/0192f3a2-9b17-7d40-a6c3-3e8f1b5d2a77

--
Why you got this: you’re an internal support contact on Harbor HR and
Permit Portal. VITALS emails only system owners and internal support
contacts. External and vendor contacts never receive these reminders.

To stop them, ask the system’s owner to change its contacts. The links
open VITALS; you’ll sign in first if you aren’t already.

VITALS · Riverton County IT · https://vitals.riverton.example
~~~~

Create `tests/Vitals.Email.Tests/Golden/marcus-digest.html`:

~~~~html
<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="color-scheme" content="light only"><title>VITALS: 2 things need attention on Harbor HR and Permit Portal</title></head><body style="margin:0;padding:0;background:#E6E9EC;"><div style="display:none;max-height:0;overflow:hidden;">svc_harbor_sftp expires in 30 days · Permit Portal’s review is 120 days overdue</div><table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#E6E9EC" style="background:#E6E9EC;"><tr><td align="center" style="padding:24px 12px;"><table role="presentation" width="600" cellpadding="0" cellspacing="0" border="0" bgcolor="#FFFFFF" style="width:100%;max-width:600px;background:#FFFFFF;border:2px solid #3B4756;border-radius:3px;border-collapse:separate;"><tr><td colspan="2" bgcolor="#F7F8F9" style="padding:5px 20px;background:#F7F8F9;border-bottom:1px solid #C9CFD6;font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:11px;line-height:16px;font-weight:600;letter-spacing:1.5px;text-transform:uppercase;color:#5A6675;border-radius:3px 3px 0 0;">VITALS · Reminders<span style="float:right;">Thursday, October 1, 2026</span></td></tr><tr><td colspan="2" style="padding:18px 20px 6px;"><table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr><td width="38" height="38" align="center" style="width:34px;height:34px;border:2px solid #111B27;border-radius:2px;text-align:center;font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:22px;line-height:34px;font-weight:700;color:#111B27;">V</td><td style="padding-left:12px;"><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:13px;line-height:15px;font-weight:700;letter-spacing:2px;color:#111B27;">VITALS</div><div style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:12px;line-height:16px;color:#5A6675;">Riverton County IT</div></td></tr></table></td></tr><tr><td colspan="2" style="padding:10px 20px 18px;"><p style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:15px;line-height:23px;color:#111B27;margin:0;">Hello Marcus,</p><p style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:15px;line-height:23px;color:#111B27;margin:0;padding-top:6px;">2 things in VITALS need attention today. Each one links to its record. Acknowledge says what was done and quiets it until its next reminder.</p></td></tr><tr><td colspan="2" bgcolor="#F7F8F9" style="padding:0;border-top:2px solid #3B4756;border-bottom:1px solid #C9CFD6;background:#F7F8F9;"><table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr><td width="46" style="padding:10px 0 10px 20px;width:26px;"><div style="width:26px;height:26px;line-height:26px;text-align:center;background:#111B27;color:#FFFFFF;border-radius:2px;font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:17px;font-weight:700;">A</div></td><td style="padding:10px 12px;font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:18px;line-height:22px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#111B27;">Harbor HR</td><td align="right" style="padding:10px 20px 10px 0;text-align:right;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:13px;color:#5A6675;white-space:nowrap;">1 item</td></tr></table></td></tr><tr><td width="112" valign="top" style="padding:16px 0 8px 20px;vertical-align:top;width:92px;"><table role="presentation" width="92" cellpadding="0" cellspacing="0" border="0" style="border-collapse:separate;"><tr><td bgcolor="#F2A900" style="background:#F2A900;border:1px solid #B88000;border-radius:2px;padding:6px 8px 7px;"><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:11px;line-height:13px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#111B27;">days left</div><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:28px;line-height:30px;font-weight:700;color:#111B27;">30</div></td></tr></table></td><td valign="top" style="padding:14px 20px 8px 16px;vertical-align:top;"><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:12px;line-height:16px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#5A6675;">Secret · Payroll export feed</div><div style="font-family:'Martian Mono',Consolas,'Courier New',monospace;font-size:15px;line-height:22px;font-weight:500;color:#111B27;padding:2px 0 6px;word-break:break-word;">svc_harbor_sftp</div><div style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;line-height:21px;color:#111B27;">Expires Saturday, October 31, 2026.</div><div style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:13px;line-height:19px;color:#5A6675;padding:2px 0 12px;">This is its 30-day reminder. The next is at 7 days, on October 24.</div><table role="presentation" cellpadding="0" cellspacing="0" border="0" style="display:inline-table;margin:0 8px 8px 0;"><tr><td bgcolor="#1D4E89" style="border-radius:2px;background:#1D4E89;border:1px solid #1D4E89;"><a href="https://vitals.riverton.example/components/0192f3a4-71d0-7c3b-8e52-0b9d6a11f0c2?acknowledge=0192f6c9-0e44-7a18-b3f1-9c2d57e4a610" style="display:inline-block;padding:9px 14px;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;font-weight:600;line-height:16px;color:#FFFFFF;text-decoration:none;">Acknowledge</a></td></tr></table><table role="presentation" cellpadding="0" cellspacing="0" border="0" style="display:inline-table;margin:0 8px 8px 0;"><tr><td bgcolor="#FFFFFF" style="border-radius:2px;background:#FFFFFF;border:1px solid #5A6675;"><a href="https://vitals.riverton.example/components/0192f3a4-71d0-7c3b-8e52-0b9d6a11f0c2" style="display:inline-block;padding:9px 14px;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;font-weight:600;line-height:16px;color:#111B27;text-decoration:none;">Open record</a></td></tr></table></td></tr><tr><td colspan="2" bgcolor="#F7F8F9" style="padding:0;border-top:2px solid #3B4756;border-bottom:1px solid #C9CFD6;background:#F7F8F9;"><table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr><td width="46" style="padding:10px 0 10px 20px;width:26px;"><div style="width:26px;height:26px;line-height:26px;text-align:center;background:#111B27;color:#FFFFFF;border-radius:2px;font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:17px;font-weight:700;">A</div></td><td style="padding:10px 12px;font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:18px;line-height:22px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#111B27;">Permit Portal</td><td align="right" style="padding:10px 20px 10px 0;text-align:right;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:13px;color:#5A6675;white-space:nowrap;">1 item</td></tr></table></td></tr><tr><td width="112" valign="top" style="padding:16px 0 8px 20px;vertical-align:top;width:92px;"><table role="presentation" width="92" cellpadding="0" cellspacing="0" border="0" style="border-collapse:separate;"><tr><td bgcolor="#C62D1F" style="background:#C62D1F;border:1px solid #C62D1F;border-radius:2px;padding:6px 8px 7px;"><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:11px;line-height:13px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#FFFFFF;">days overdue</div><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:28px;line-height:30px;font-weight:700;color:#FFFFFF;">120</div></td></tr></table></td><td valign="top" style="padding:14px 20px 8px 16px;vertical-align:top;"><div style="font-family:'Barlow Condensed','Arial Narrow',Arial,sans-serif;font-size:12px;line-height:16px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#5A6675;">Review overdue</div><div style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:16px;line-height:22px;font-weight:700;color:#111B27;padding:2px 0 6px;word-break:break-word;">Permit Portal needs its review</div><div style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;line-height:21px;color:#111B27;">Last reviewed March 5, 2026, by Jordan Castillo. Class A systems are reviewed every 90 days, so it was due June 3.</div><div style="font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:13px;line-height:19px;color:#5A6675;padding:2px 0 12px;">This repeats every 7 days until someone marks Permit Portal as reviewed.</div><table role="presentation" cellpadding="0" cellspacing="0" border="0" style="display:inline-table;margin:0 8px 8px 0;"><tr><td bgcolor="#1D4E89" style="border-radius:2px;background:#1D4E89;border:1px solid #1D4E89;"><a href="https://vitals.riverton.example/systems/0192f3a2-9b17-7d40-a6c3-3e8f1b5d2a77?acknowledge=0192f6ca-58b2-7f61-9d07-4a1e3c8b9e25" style="display:inline-block;padding:9px 14px;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;font-weight:600;line-height:16px;color:#FFFFFF;text-decoration:none;">Acknowledge</a></td></tr></table><table role="presentation" cellpadding="0" cellspacing="0" border="0" style="display:inline-table;margin:0 8px 8px 0;"><tr><td bgcolor="#FFFFFF" style="border-radius:2px;background:#FFFFFF;border:1px solid #5A6675;"><a href="https://vitals.riverton.example/systems/0192f3a2-9b17-7d40-a6c3-3e8f1b5d2a77" style="display:inline-block;padding:9px 14px;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;font-weight:600;line-height:16px;color:#111B27;text-decoration:none;">Open record</a></td></tr></table></td></tr><tr><td colspan="2" bgcolor="#F7F8F9" style="padding:16px 20px 18px;border-top:2px solid #3B4756;background:#F7F8F9;font-family:'Public Sans','Segoe UI',Arial,Helvetica,sans-serif;font-size:12px;line-height:18px;color:#5A6675;border-radius:0 0 3px 3px;"><p style="margin:0 0 8px;"><strong style="color:#111B27;">Why you got this:</strong> you’re an internal support contact on Harbor HR and Permit Portal. VITALS emails only system owners and internal support contacts. External and vendor contacts never receive these reminders.</p><p style="margin:0 0 8px;">To stop them, ask the system’s owner to change its contacts. The links open VITALS; you’ll sign in first if you aren’t already.</p><p style="margin:0;">VITALS · Riverton County IT · <a href="https://vitals.riverton.example" style="color:#1D4E89;">vitals.riverton.example</a></p></td></tr></table></td></tr></table></body></html>
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'Digest' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'DigestItem' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'DigestSystem' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The digest's model and renderer**

Create `src/Vitals.Email/Digest.cs`:

~~~~csharp
namespace Vitals.Email;

/// <summary>
/// One person's reminders from one run (sub-project 5 spec 3 "5b"): the run's day, their first name when it is known,
/// the organization (the export theme's), the address every link starts with, the items grouped by system, and why they
/// got it: the records they own (<see cref="OwnerOf"/>) and those they are an internal support contact on
/// (<see cref="ContactOn"/>).
/// </summary>
public sealed record Digest(
    DateOnly Day,
    string? FirstName,
    string? Organization,
    string PublicBaseUrl,
    IReadOnlyList<DigestSystem> Systems,
    IReadOnlyList<string> OwnerOf,
    IReadOnlyList<string> ContactOn);

/// <summary>A system and its items (its components' among them), with its class when it has one.</summary>
public sealed record DigestSystem(string Name, string? ClassCode, IReadOnlyList<DigestItem> Items);

/// <summary>
/// One reminder: which reminder it is (the Acknowledge link names it), the record it is on (a system or a component),
/// and either the date that is coming (<see cref="Expiry"/>) or the review that is overdue (<see cref="Review"/>).
/// </summary>
public sealed record DigestItem(Guid ReminderId, Guid RecordId, string RecordName, bool IsComponent, DigestExpiry? Expiry = null, DigestReview? Review = null);

public enum DigestExpiryKind
{
    Certificate,
    Secret,
    Date,
}

/// <summary>
/// A certificate, a secret or a watched date: its name, when it expires and in how many days (negative when it has),
/// the window this reminder is for (days before the date; 0 is the day itself), and the next window and its day, when
/// there is one.
/// </summary>
public sealed record DigestExpiry(DigestExpiryKind Kind, string Name, DateOnly ExpiresOn, int DaysLeft, int Window, int? NextWindow, DateOnly? NextOn);

/// <summary>
/// An overdue review: when it was due and how many days ago, the last review (day and who) or, never reviewed, the day
/// the record was added, the class, the cycle and whether the class set it (<see cref="ByClass"/>; otherwise the
/// default cycle did), and how often it is reminded again.
/// </summary>
public sealed record DigestReview(DateOnly DueOn, int DaysOverdue, DateOnly? LastReviewedOn, string? LastReviewedBy, DateOnly AddedOn, string? ClassCode, int CycleDays, bool ByClass, int RepeatDays);

/// <summary>A message's subject and its two parts.</summary>
public sealed record RenderedEmail(string Subject, string Text, string Html);
~~~~

Create `src/Vitals.Email/DigestRenderer.cs`:

~~~~csharp
using System.Globalization;
using System.Text;

namespace Vitals.Email;

/// <summary>
/// Writes the reminder digest (sub-project 5 spec 3 "5b"; the approved sample <c>docs/design-samples/sub-project-5/
/// reminder-email.html</c>) and the test email. The HTML part is Direction A in tables and inline styles (mail apps ignore
/// style sheets and custom properties): Direction A's light tokens are written once below, under the names they come
/// from. The text part has the same words, wrapped at 72 characters, links never broken. Everything a record holds is
/// made one line and escaped; nothing secret is ever in a digest (names, dates and links only), and the links carry no
/// sign-in token.
/// </summary>
public static class DigestRenderer
{
    private const string Bg = "#E6E9EC";          // --c-bg
    private const string Panel = "#F7F8F9";       // --c-panel
    private const string Raised = "#FFFFFF";      // --c-raised
    private const string Ink = "#111B27";         // --c-ink, --c-block
    private const string Steel = "#5A6675";       // --c-steel
    private const string Hair = "#C9CFD6";        // --c-hairline
    private const string Edge = "#3B4756";        // --c-plate-edge
    private const string Amber = "#F2A900";
    private const string AmberLine = "#B88000";
    private const string OnAmber = "#111B27";
    private const string Red = "#C62D1F";
    private const string OnRed = "#FFFFFF";
    private const string Link = "#1D4E89";
    private const string OnLink = "#FFFFFF";
    private const string LabelFont = "'Barlow Condensed','Arial Narrow',Arial,sans-serif";
    private const string BodyFont = "'Public Sans','Segoe UI',Arial,Helvetica,sans-serif";
    private const string MonoFont = "'Martian Mono',Consolas,'Courier New',monospace";

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>The digest's subject, HTML part and text part.</summary>
    public static RenderedEmail Render(Digest digest)
    {
        ArgumentNullException.ThrowIfNull(digest);
        var items = digest.Systems.SelectMany(s => s.Items).ToList();
        var subject = Subject(digest, items.Count);
        return new RenderedEmail(subject, Text(digest, items.Count), Html(digest, subject, items));
    }

    /// <summary>
    /// The test email "Send a test email" sends: who sent it, and that the relay accepted it.
    /// </summary>
    public static RenderedEmail RenderTest(DateOnly day, string sentBy, string relayHost, int relayPort, string? organization, string publicBaseUrl)
    {
        const string subject = "VITALS test email";
        var first = $"This is a test email from VITALS, sent by {OneLine(sentBy)} from the Reminder settings page.";
        var second = $"{OneLine(relayHost)} accepted it on port {relayPort.ToString(Culture)}, so reminder emails can go out from this server.";
        var lines = new List<string> { $"VITALS test email · {Long(day)}", string.Empty };
        lines.AddRange(Wrap(first));
        lines.Add(string.Empty);
        lines.AddRange(Wrap(second));
        lines.AddRange([string.Empty, "--", Signature(organization, publicBaseUrl)]);
        var p = $"font-family:{BodyFont};font-size:15px;line-height:23px;color:{Ink};margin:0;";
        var body =
            Row(Td("padding:10px 20px 18px;", $"<p style=\"{p}\">{Esc(first)}</p><p style=\"{p}padding-top:6px;\">{Esc(second)}</p>", "colspan=\"2\""))
            + Footer($"<p style=\"margin:0;\">{FooterLine(organization, publicBaseUrl)}</p>");
        return new RenderedEmail(subject, string.Join('\n', lines), Page(subject, null, "Test email", day, organization, body));
    }

    private static string Subject(Digest digest, int count)
    {
        // Each name at most 60 characters, so the subject stays short whatever the systems are called.
        var names = digest.Systems.Select(s => OneLine(s.Name)).Select(n => n.Length <= 60 ? n : n[..59].TrimEnd() + "…").ToList();
        var where = names.Count switch
        {
            1 => names[0],
            2 => $"{names[0]} and {names[1]}",
            3 => $"{names[0]}, {names[1]} and {names[2]}",
            _ => $"{names[0]}, {names[1]} and {names.Count - 2} other systems",
        };
        return $"VITALS: {Things(count)} {(count == 1 ? "needs" : "need")} attention on {where}";
    }

    private static string Things(int count) => count == 1 ? "1 thing" : $"{count.ToString(Culture)} things";

    private static string Intro(int count) =>
        $"{Things(count)} in VITALS {(count == 1 ? "needs" : "need")} attention today. {(count == 1 ? "It links to its record." : "Each one links to its record.")} Acknowledge says what was done and quiets it until its next reminder.";

    private static string Why(Digest digest)
    {
        var owner = digest.OwnerOf.Count > 0 ? $"the owner of {List(digest.OwnerOf)}" : null;
        var contact = digest.ContactOn.Count > 0 ? $"an internal support contact on {List(digest.ContactOn)}" : null;
        var who = owner is not null && contact is not null ? $"{owner} and {contact}" : owner ?? contact ?? "on the reminders list of these records";
        return $"you’re {who}. VITALS emails only system owners and internal support contacts. External and vendor contacts never receive these reminders.";
    }

    private const string StopThem = "To stop them, ask the system’s owner to change its contacts. The links open VITALS; you’ll sign in first if you aren’t already.";

    private static string List(IReadOnlyList<string> names)
    {
        var clean = names.Select(OneLine).ToList();
        return clean.Count == 1 ? clean[0] : $"{string.Join(", ", clean.Take(clean.Count - 1))} and {clean[^1]}";
    }

    private static string Greeting(Digest digest) => string.IsNullOrWhiteSpace(digest.FirstName) ? "Hello," : $"Hello {OneLine(digest.FirstName)},";

    /// <summary>"Thursday, October 1, 2026".</summary>
    private static string Long(DateOnly day) => day.ToString("dddd, MMMM d, yyyy", Culture);

    /// <summary>"March 5, 2026".</summary>
    private static string Full(DateOnly day) => day.ToString("MMMM d, yyyy", Culture);

    /// <summary>"June 3" in the run's year, "June 3, 2025" otherwise.</summary>
    private static string Short(DateOnly day, DateOnly today) => day.Year == today.Year ? day.ToString("MMMM d", Culture) : Full(day);

    private static string Days(int days) => days == 1 ? "1 day" : $"{days.ToString(Culture)} days";

    private static string Url(Digest digest, DigestItem item) =>
        $"{digest.PublicBaseUrl.TrimEnd('/')}/{(item.IsComponent ? "components" : "systems")}/{item.RecordId.ToString("D", Culture)}";

    private static string AckUrl(Digest digest, DigestItem item) => $"{Url(digest, item)}?acknowledge={item.ReminderId.ToString("D", Culture)}";

    /// <summary>What an item says: its kind, where it is, its name, the big number and its label, its two sentences, and its colour.</summary>
    private sealed record ItemWords(string Kind, string? Where, string Name, bool Mono, string Big, string BigLabel, string TextCount, string Line, string More, string Severity, string Preheader);

    private static ItemWords Words(Digest digest, DigestItem item)
    {
        var record = OneLine(item.RecordName);
        if (item.Review is { } review)
        {
            var reviewed = review.LastReviewedOn is { } last
                ? $"Last reviewed {Full(last)}{(string.IsNullOrWhiteSpace(review.LastReviewedBy) ? string.Empty : $", by {OneLine(review.LastReviewedBy)}")}."
                : $"Added {Full(review.AddedOn)} and not reviewed since.";
            var who = item.IsComponent ? "Components" : "Systems";
            var cycle = review.ByClass && review.ClassCode is { } code
                ? $"{(item.IsComponent ? $"Components of class {OneLine(code)} systems" : $"Class {OneLine(code)} systems")} are reviewed every {review.CycleDays.ToString(Culture)} days"
                : $"{who} are reviewed every {review.CycleDays.ToString(Culture)} days unless their class says otherwise";
            return new ItemWords(
                "Review overdue",
                null,
                $"{record} needs its review",
                false,
                review.DaysOverdue.ToString(Culture),
                "days overdue",
                $"{Days(review.DaysOverdue)} overdue",
                $"{reviewed} {cycle}, so it was due {Short(review.DueOn, digest.Day)}.",
                $"This repeats every {Days(review.RepeatDays)} until someone marks {record} as reviewed.",
                "crit",
                $"{record}’s review is {Days(review.DaysOverdue)} overdue");
        }

        var expiry = item.Expiry ?? throw new ArgumentException("A digest item is an expiry or a review.", nameof(item));
        var name = OneLine(expiry.Name);
        var kind = expiry.Kind switch
        {
            DigestExpiryKind.Certificate => "Certificate",
            DigestExpiryKind.Secret => "Secret",
            _ => "Watched date",
        };
        var days = expiry.DaysLeft;
        var (big, label, count, line, preheader) = days switch
        {
            > 0 => (days.ToString(Culture), days == 1 ? "day left" : "days left", $"{Days(days)} left", $"Expires {Long(expiry.ExpiresOn)}.", $"{name} expires in {Days(days)}"),
            0 => ("Today", "expires", "Expires today", $"Expires today, {Long(expiry.ExpiresOn)}.", $"{name} expires today"),
            _ => ($"{(-days).ToString(Culture)}d", "expired", $"Expired {Days(-days)} ago", $"Expired {Long(expiry.ExpiresOn)}.", $"{name} expired {Days(-days)} ago"),
        };
        var more = days switch
        {
            < 0 => "This is its last reminder. Changing its expiry date in VITALS closes it.",
            _ when expiry.Window == 0 => "This is its last reminder. Changing its expiry date in VITALS closes it.",
            _ => $"This is its {expiry.Window.ToString(Culture)}-day reminder."
                + (expiry.NextWindow, expiry.NextOn) switch
                {
                    (0, { } on) => $" The next is on the day it expires, {Short(on, digest.Day)}.",
                    ({ } next, { } on) => $" The next is at {Days(next)}, on {Short(on, digest.Day)}.",
                    _ => string.Empty,
                },
        };
        var severity = days <= 7 ? "crit" : days <= 30 ? "warn" : "upcoming";
        return new ItemWords(kind, item.IsComponent ? record : null, name, expiry.Kind != DigestExpiryKind.Date, big, label, count, line, more, severity, preheader);
    }

    private static string Text(Digest digest, int count)
    {
        var lines = new List<string> { $"VITALS reminders · {Long(digest.Day)}", string.Empty, Greeting(digest), string.Empty };
        lines.AddRange(Wrap(Intro(count)));
        lines.Add(string.Empty);
        foreach (var system in digest.Systems)
        {
            var head = OneLine(system.Name).ToUpper(Culture) + (system.ClassCode is { Length: > 0 } code ? $" (class {OneLine(code)})" : string.Empty);
            lines.Add(head);
            lines.Add(new string('=', head.Length));
            lines.Add(string.Empty);
            foreach (var item in system.Items)
            {
                var words = Words(digest, item);
                lines.Add($"* {words.Kind}: {words.Name}{(words.Where is null ? string.Empty : $" ({words.Where})")}");
                lines.Add($"  {words.TextCount}");
                lines.AddRange(Wrap(words.Line, "  "));
                lines.AddRange(Wrap(words.More, "  "));
                lines.Add($"  Acknowledge: {AckUrl(digest, item)}");
                lines.Add($"  Open record: {Url(digest, item)}");
                lines.Add(string.Empty);
            }
        }

        lines.Add("--");
        lines.AddRange(Wrap($"Why you got this: {Why(digest)}"));
        lines.Add(string.Empty);
        lines.AddRange(Wrap(StopThem));
        lines.Add(string.Empty);
        lines.Add(Signature(digest.Organization, digest.PublicBaseUrl));
        return string.Join('\n', lines);
    }

    private static string Signature(string? organization, string publicBaseUrl) =>
        string.IsNullOrWhiteSpace(organization) ? $"VITALS · {publicBaseUrl}" : $"VITALS · {OneLine(organization)} · {publicBaseUrl}";

    /// <summary>Words wrapped at 72 characters (less the indent), as the sample's text part has them; a link is never broken.</summary>
    private static List<string> Wrap(string text, string indent = "")
    {
        var output = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && (line + " " + word).Length > 72 - indent.Length)
            {
                output.Add(indent + line);
                line = word;
            }
            else
            {
                line = line.Length > 0 ? line + " " + word : word;
            }
        }

        if (line.Length > 0)
        {
            output.Add(indent + line);
        }

        return output;
    }

    private static string Html(Digest digest, string subject, IReadOnlyList<DigestItem> items)
    {
        var p = $"font-family:{BodyFont};font-size:15px;line-height:23px;color:{Ink};margin:0;";
        var preheader = string.Join(" · ", items.Take(3).Select(i => Words(digest, i).Preheader));
        var body =
            Row(Td("padding:10px 20px 18px;", $"<p style=\"{p}\">{Esc(Greeting(digest))}</p><p style=\"{p}padding-top:6px;\">{Esc(Intro(items.Count))}</p>", "colspan=\"2\""))
            + string.Concat(digest.Systems.Select(s => Group(digest, s)))
            + Footer(
                $"<p style=\"margin:0 0 8px;\"><strong style=\"color:{Ink};\">Why you got this:</strong> {Esc(Why(digest))}</p>"
                + $"<p style=\"margin:0 0 8px;\">{Esc(StopThem)}</p>"
                + $"<p style=\"margin:0;\">{FooterLine(digest.Organization, digest.PublicBaseUrl)}</p>");
        return Page(subject, preheader, "Reminders", digest.Day, digest.Organization, body);
    }

    /// <summary>The page around a message's body: the strip, the masthead, then the body's rows.</summary>
    private static string Page(string subject, string? preheader, string strip, DateOnly day, string? organization, string body) =>
        "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><meta name=\"color-scheme\" content=\"light only\">"
        + $"<title>{Esc(subject)}</title></head>"
        + $"<body style=\"margin:0;padding:0;background:{Bg};\">"
        + (preheader is null ? string.Empty : $"<div style=\"display:none;max-height:0;overflow:hidden;\">{Esc(preheader)}</div>")
        + $"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" bgcolor=\"{Bg}\" style=\"background:{Bg};\"><tr><td align=\"center\" style=\"padding:24px 12px;\">"
        + $"<table role=\"presentation\" width=\"600\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" bgcolor=\"{Raised}\" style=\"width:100%;max-width:600px;background:{Raised};border:2px solid {Edge};border-radius:3px;border-collapse:separate;\">"
        + Row(Td(
            $"padding:5px 20px;background:{Panel};border-bottom:1px solid {Hair};font-family:{LabelFont};font-size:11px;line-height:16px;font-weight:600;letter-spacing:1.5px;text-transform:uppercase;color:{Steel};border-radius:3px 3px 0 0;",
            $"VITALS · {strip}<span style=\"float:right;\">{Esc(Long(day))}</span>",
            $"colspan=\"2\" bgcolor=\"{Panel}\""))
        + Row(Td(
            "padding:18px 20px 6px;",
            "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\"><tr>"
            + Td($"width:34px;height:34px;border:2px solid {Ink};border-radius:2px;text-align:center;font-family:{LabelFont};font-size:22px;line-height:34px;font-weight:700;color:{Ink};", "V", "width=\"38\" height=\"38\" align=\"center\"")
            + Td(
                "padding-left:12px;",
                $"<div style=\"font-family:{LabelFont};font-size:13px;line-height:15px;font-weight:700;letter-spacing:2px;color:{Ink};\">VITALS</div>"
                + (string.IsNullOrWhiteSpace(organization) ? string.Empty : $"<div style=\"font-family:{BodyFont};font-size:12px;line-height:16px;color:{Steel};\">{Esc(OneLine(organization))}</div>"))
            + "</tr></table>",
            "colspan=\"2\""))
        + body
        + "</table></td></tr></table></body></html>";

    private static string Footer(string inner) =>
        Row(Td(
            $"padding:16px 20px 18px;border-top:2px solid {Edge};background:{Panel};font-family:{BodyFont};font-size:12px;line-height:18px;color:{Steel};border-radius:0 0 3px 3px;",
            inner,
            $"colspan=\"2\" bgcolor=\"{Panel}\""));

    /// <summary>"VITALS · Riverton County IT · vitals.riverton.example", the address a link.</summary>
    private static string FooterLine(string? organization, string publicBaseUrl)
    {
        var shown = publicBaseUrl.Contains("://", StringComparison.Ordinal) ? publicBaseUrl[(publicBaseUrl.IndexOf("://", StringComparison.Ordinal) + 3)..] : publicBaseUrl;
        var link = $"<a href=\"{Esc(publicBaseUrl)}\" style=\"color:{Link};\">{Esc(shown)}</a>";
        return string.IsNullOrWhiteSpace(organization) ? $"VITALS · {link}" : $"VITALS · {Esc(OneLine(organization))} · {link}";
    }

    private static string Group(Digest digest, DigestSystem system)
    {
        var badge = system.ClassCode is { Length: > 0 } code
            ? Td("padding:10px 0 10px 20px;width:26px;", $"<div style=\"width:26px;height:26px;line-height:26px;text-align:center;background:{Ink};color:{Raised};border-radius:2px;font-family:{LabelFont};font-size:17px;font-weight:700;\">{Esc(OneLine(code))}</div>", "width=\"46\"")
            : string.Empty;
        var name = Td(
            $"padding:10px 12px{(badge.Length == 0 ? " 10px 20px" : string.Empty)};font-family:{LabelFont};font-size:18px;line-height:22px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{Ink};",
            Esc(OneLine(system.Name)));
        var count = Td(
            $"padding:10px 20px 10px 0;text-align:right;font-family:{BodyFont};font-size:13px;color:{Steel};white-space:nowrap;",
            system.Items.Count + (system.Items.Count == 1 ? " item" : " items"),
            "align=\"right\"");
        var head = Row(Td(
            $"padding:0;border-top:2px solid {Edge};border-bottom:1px solid {Hair};background:{Panel};",
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\"><tr>" + badge + name + count + "</tr></table>",
            $"colspan=\"2\" bgcolor=\"{Panel}\""));
        return head + string.Concat(system.Items.Select(i => Item(digest, i)));
    }

    private static string Item(Digest digest, DigestItem item)
    {
        var words = Words(digest, item);
        var (bg, fg, border) = words.Severity switch
        {
            "crit" => (Red, OnRed, Red),
            "warn" => (Amber, OnAmber, AmberLine),
            _ => (Raised, Ink, Steel),
        };
        var plate = "<table role=\"presentation\" width=\"92\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"border-collapse:separate;\">"
            + Row(Td(
                $"background:{bg};border:1px solid {border};border-radius:2px;padding:6px 8px 7px;",
                $"<div style=\"font-family:{LabelFont};font-size:11px;line-height:13px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{fg};\">{Esc(words.BigLabel)}</div>"
                + $"<div style=\"font-family:{LabelFont};font-size:28px;line-height:30px;font-weight:700;color:{fg};\">{Esc(words.Big)}</div>",
                $"bgcolor=\"{bg}\""))
            + "</table>";
        var main =
            $"<div style=\"font-family:{LabelFont};font-size:12px;line-height:16px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{Steel};\">{Esc(words.Kind)}{(words.Where is null ? string.Empty : " · " + Esc(words.Where))}</div>"
            + $"<div style=\"font-family:{(words.Mono ? MonoFont : BodyFont)};font-size:{(words.Mono ? "15px" : "16px")};line-height:22px;font-weight:{(words.Mono ? "500" : "700")};color:{Ink};padding:2px 0 6px;word-break:break-word;\">{Esc(words.Name)}</div>"
            + $"<div style=\"font-family:{BodyFont};font-size:14px;line-height:21px;color:{Ink};\">{Esc(words.Line)}</div>"
            + $"<div style=\"font-family:{BodyFont};font-size:13px;line-height:19px;color:{Steel};padding:2px 0 12px;\">{Esc(words.More)}</div>"
            + Button("Acknowledge", AckUrl(digest, item), primary: true)
            + Button("Open record", Url(digest, item), primary: false);
        return Row(
            Td("padding:16px 0 8px 20px;vertical-align:top;width:92px;", plate, "width=\"112\" valign=\"top\"")
            + Td("padding:14px 20px 8px 16px;vertical-align:top;", main, "valign=\"top\""));
    }

    private static string Button(string label, string href, bool primary) =>
        "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"display:inline-table;margin:0 8px 8px 0;\">"
        + Row(Td(
            $"border-radius:2px;background:{(primary ? Link : Raised)};border:1px solid {(primary ? Link : Steel)};",
            $"<a href=\"{Esc(href)}\" style=\"display:inline-block;padding:9px 14px;font-family:{BodyFont};font-size:14px;font-weight:600;line-height:16px;color:{(primary ? OnLink : Ink)};text-decoration:none;\">{Esc(label)}</a>",
            $"bgcolor=\"{(primary ? Link : Raised)}\""))
        + "</table>";

    private static string Row(string cells) => $"<tr>{cells}</tr>";

    private static string Td(string style, string inner, string? attributes = null) =>
        $"<td{(attributes is null ? string.Empty : " " + attributes)} style=\"{style}\">{inner}</td>";

    /// <summary>Text for HTML, as the sample escapes it: &amp;, &lt;, &gt;, " and '.</summary>
    private static string Esc(string? text)
    {
        var output = new StringBuilder();
        foreach (var c in text ?? string.Empty)
        {
            output.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\'' => "&#39;",
                _ => c.ToString(),
            });
        }

        return output.ToString();
    }

    /// <summary>Text from a record made one line: control characters (line breaks among them) become spaces, and runs of spaces one.</summary>
    private static string OneLine(string? text) => MailKitEmailSender.OneLine(text);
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
Passed!  - Failed:     0, Passed:   837, Skipped:     0, Total:   837
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Email/Digest.cs src/Vitals.Email/DigestRenderer.cs
git add tests/Vitals.Email.Tests/DigestRendererTests.cs tests/Vitals.Email.Tests/Golden/marcus-digest.html tests/Vitals.Email.Tests/Golden/marcus-digest.txt
git commit -q -F - <<'EOF'
feat(email): the reminder digest (text and HTML, as the approved sample) and the test email, everything a record holds escaped and one line

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The reminders' tables (the `Reminders` migration)

Decision 99 (spec 5 section 4: "One migration adds ... `ReminderItems`, `ReminderDeliveries` and `ReminderRuns` (the lease and the last run)"; 5a's already added `RecordContacts`). `ReminderItems`: one per date or overdue review a reminder is about, with what went (the smallest window, how many, the last day), what was acknowledged and until when, and why it closed; an open item has an `OpenKey` (record, field, item and date, or the review), unique, so a date has one open item at a time. `ReminderAcknowledgements`: who, when, the note and the window, audited (`ReminderAcknowledgement`). `ReminderDeliveries`: a digest to one person, as rendered (subject, text, HTML), its state, tries and problem, indexed by address for the log; `ReminderDeliveryItems`: the items in it, with the window and which reminder it was. `ReminderRuns`: one a day (unique), with its server, lease and counts. Foreign keys are Restrict; items, deliveries and runs aren't audited (the run is logged, and the log page shows them). The audit log's list of entity types gains the acknowledgement, so the client's types are regenerated.

**Files:**
- Create: `src/Vitals.Data/Configurations/ReminderConfigurations.cs`, `src/Vitals.Data/Entities/ReminderEntities.cs`
- Modify: `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Data/Audit/AuditCapture.cs`, `src/Vitals.Data/Audit/AuditEntityTypes.cs`, `src/Vitals.Data/Audit/AuditService.cs`, `src/Vitals.Data/VitalsDbContext.cs`
- Generated: `client/src/app/api/schema.d.ts`, `src/Vitals.Data.SqlServer/Migrations` (new migration and model snapshot), `src/Vitals.Data.Sqlite/Migrations` (new migration and model snapshot)
- Test: `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, `tests/Vitals.Data.Tests/Model/ReminderModelTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Model/ReminderModelTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

/// <summary>
/// The reminders' tables (sub-project 5 spec 3 "5b"): the items, their acknowledgements, the digests with their items, and
/// the runs, one a day.
/// </summary>
public sealed class ReminderModelTests : RecordTestBase
{
    private static ReminderItemEntity Item(Guid recordId, DateOnly dueOn, bool open = true) => new()
    {
        RecordId = recordId,
        SystemId = recordId,
        Subject = ReminderSubject.Expiry,
        FieldKey = "renewalDate",
        Kind = WatchKind.Date,
        Name = "Renewal date",
        DueOn = dueOn,
        OpenKey = open ? ReminderItemEntity.KeyOf(ReminderSubject.Expiry, recordId, "renewalDate", null, dueOn) : null,
        OpenedAt = TestData.Now,
    };

    private static ReminderRunEntity Run(DateOnly day) => new() { Day = day, Owner = "vitals-app-01/42/abc", Server = "vitals-app-01", StartedAt = TestData.Now, LeaseUntil = TestData.Now.AddMinutes(2) };

    [Fact]
    public async Task A_thing_has_one_open_item_and_any_number_of_closed_ones()
    {
        var system = await CreateSystemAsync();
        await using (var db = Context())
        {
            db.ReminderItems.AddRange(Item(system.Id, Today), Item(system.Id, Today, open: false), Item(system.Id, Today, open: false), Item(system.Id, Today.AddDays(1)));
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            db.ReminderItems.Add(Item(system.Id, Today));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = Context();
        Assert.Equal(4, await read.ReminderItems.CountAsync());
        Assert.Equal($"Expiry:{system.Id:N}:renewalDate::{Today:yyyy-MM-dd}", (await read.ReminderItems.FirstAsync(i => i.OpenKey != null && i.DueOn == Today)).OpenKey);
    }

    [Fact]
    public async Task A_day_has_one_run()
    {
        await using (var db = Context())
        {
            db.ReminderRuns.AddRange(Run(Today), Run(Today.AddDays(-1)));
            await db.SaveChangesAsync();
        }

        await using var again = Context();
        again.ReminderRuns.Add(Run(Today));
        await Assert.ThrowsAsync<DbUpdateException>(() => again.SaveChangesAsync());
    }

    [Fact]
    public async Task A_digest_keeps_its_message_its_items_and_their_acknowledgements_their_record()
    {
        var system = await CreateSystemAsync();
        var item = Item(system.Id, Today);
        var run = Run(Today);
        var delivery = new ReminderDeliveryEntity
        {
            RunId = run.Id,
            Email = "marcus.lee@riverton.example",
            Name = "Marcus Lee",
            CreatedAt = TestData.Now,
            Subject = "VITALS: 1 thing needs attention on Harbor HR",
            TextBody = new string('t', 20_000),
            HtmlBody = new string('h', 60_000),
        };
        await using (var db = Context())
        {
            db.AddRange(item, run, delivery);
            db.ReminderDeliveryItems.Add(new ReminderDeliveryItemEntity { DeliveryId = delivery.Id, ReminderId = item.Id, Window = 90, Ordinal = 1 });
            db.ReminderAcknowledgements.Add(new ReminderAcknowledgementEntity { ReminderId = item.Id, RecordId = system.Id, At = TestData.Now, UserName = "Dana Whitfield", Note = "Renewal requested.", Window = 90, QuietUntil = Today.AddDays(60) });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            db.ReminderItems.Add(Item(Guid.CreateVersion7(), Today.AddDays(5)));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = Context();
        var stored = await read.ReminderDeliveries.SingleAsync();
        Assert.Equal((ReminderDeliveryState.Pending, 0, 20_000, 60_000), (stored.State, stored.Attempts, stored.TextBody.Length, stored.HtmlBody.Length));
        Assert.Equal((item.Id, 90, 1), await read.ReminderDeliveryItems.Select(i => ValueTuple.Create(i.ReminderId, i.Window, i.Ordinal)).SingleAsync());
        Assert.Equal(system.Id, (await read.ReminderAcknowledgements.SingleAsync()).RecordId);
    }
}
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, replace:

~~~~csharp
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(RecordContactEntity), typeof(MissingFieldEntity), // the dashboard's projections, rebuilt from the record's audited save
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(AttachmentChunkEntity), typeof(BulkExportJobEntity), typeof(BulkExportChunkEntity), // file contents and the line: uploads and bulk exports are audited as themselves
            typeof(DataProtectionKey), // keys that must never be copied anywhere, the audit log included
~~~~

with:

~~~~csharp
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(RecordContactEntity), typeof(MissingFieldEntity), // the dashboard's projections, rebuilt from the record's audited save
            typeof(ReminderItemEntity), typeof(ReminderDeliveryEntity), typeof(ReminderDeliveryItemEntity), typeof(ReminderRunEntity), // the reminders' own log: acknowledgements are audited
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(AttachmentChunkEntity), typeof(BulkExportJobEntity), typeof(BulkExportChunkEntity), // file contents and the line: uploads and bulk exports are audited as themselves
            typeof(DataProtectionKey), // keys that must never be copied anywhere, the audit log included
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, replace:

~~~~csharp
                ["LookupValueEntity"] = "category code id inverseLabel isActive label reviewCycleDays sortOrder",
                ["AppSettingEntity"] = "key value",
                ["VitalsUser"] = "displayName email emailConfirmed id isActive lockoutEnabled lockoutEnd password phoneNumber phoneNumberConfirmed twoFactorEnabled userName",
                ["IdentityUserRole`1"] = "roleId userId",
            },
            recorded);
~~~~

with:

~~~~csharp
                ["LookupValueEntity"] = "category code id inverseLabel isActive label reviewCycleDays sortOrder",
                ["AppSettingEntity"] = "key value",
                ["VitalsUser"] = "displayName email emailConfirmed id isActive lockoutEnabled lockoutEnd password phoneNumber phoneNumberConfirmed twoFactorEnabled userName",
                ["ReminderAcknowledgementEntity"] = "id note quietUntil recordId reminderId window",
                ["IdentityUserRole`1"] = "roleId userId",
            },
            recorded);
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole", "BulkExport" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal("string", QueryParameter("action")["schema"]!["type"]!.GetValue<string>());
        Assert.Equal("string", QueryParameter("entityType")["schema"]!["type"]!.GetValue<string>());
~~~~

with:

~~~~csharp
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole", "BulkExport", "ReminderAcknowledgement" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal("string", QueryParameter("action")["schema"]!["type"]!.GetValue<string>());
        Assert.Equal("string", QueryParameter("entityType")["schema"]!["type"]!.GetValue<string>());
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
    [
        "AppSettings", "AttachmentChunks", "AttachmentText", "Attachments", "AuditEvents", "BulkExportChunks", "BulkExportJobs", "Counters",
        "DataProtectionKeys", "ExpiryWatches", "FieldIndex", "KnowledgeEntries", "LookupValues", "MissingFields", "RecordContacts", "RecordLinks", "Records", "Reviews",
        "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
~~~~

with:

~~~~csharp
    [
        "AppSettings", "AttachmentChunks", "AttachmentText", "Attachments", "AuditEvents", "BulkExportChunks", "BulkExportJobs", "Counters",
        "DataProtectionKeys", "ExpiryWatches", "FieldIndex", "KnowledgeEntries", "LookupValues", "MissingFields", "RecordContacts", "RecordLinks", "Records", "Reviews",
        "ReminderAcknowledgements", "ReminderDeliveries", "ReminderDeliveryItems", "ReminderItems", "ReminderRuns",
        "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

~~~~

with:

~~~~csharp
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }
~~~~

with:

~~~~csharp
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'ReminderItemEntity' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ReminderRunEntity' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The entities, their configuration and the audit's new type**

Create `src/Vitals.Data/Entities/ReminderEntities.cs`:

~~~~csharp
using Vitals.Core.Fields;

namespace Vitals.Data.Entities;

/// <summary>What a reminder is about: a date that is coming (a certificate, a secret or a watched date) or an overdue review.</summary>
public enum ReminderSubject
{
    Expiry,
    Review,
}

/// <summary>
/// Why a reminder closed: its date changed (renewed), its date went from the record (removed), the record was marked
/// reviewed, its review date moved for another reason (a class or cycle change), or the record was archived.
/// </summary>
public enum ReminderClosedReason
{
    Renewed,
    Removed,
    Reviewed,
    Rescheduled,
    Archived,
}

/// <summary>
/// One thing reminders are about (sub-project 5 spec 3 "5b"), from the first time it is due, or acknowledged, until it
/// closes: a watched date of a record (its field key, item id and date, as <c>ExpiryWatches</c> has them; that table is
/// rebuilt on every save, so its ids can't be kept) or a record's overdue review (its due date). A changed date is a
/// new item. While it is open, <see cref="OpenKey"/> names it and is unique, so two servers (or the job and someone
/// acknowledging) never open the same item twice; closing clears it.
/// <list type="bullet">
/// <item><see cref="SentWindow"/>: for a date, the smallest window (days before it; 0 is the day itself, and after) a
/// reminder was recorded at; <see cref="AcknowledgedWindow"/> the window it was last acknowledged at. The next reminder
/// goes at a smaller window than both.</item>
/// <item><see cref="SentCount"/> and <see cref="LastSentOn"/>: how many reminders were recorded, and the last one's day;
/// for a review the next goes a repeat later, and not before <see cref="QuietUntil"/> (an acknowledgement).</item>
/// </list>
/// </summary>
public sealed class ReminderItemEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public ReminderSubject Subject { get; set; }

    /// <summary>A date's field key (the column's, in a table); null for a review.</summary>
    public string? FieldKey { get; set; }

    /// <summary>A date's list item or table row; null for a date field of its own and for a review.</summary>
    public Guid? ItemId { get; set; }

    /// <summary>A date's kind; null for a review.</summary>
    public WatchKind? Kind { get; set; }

    /// <summary>The certificate's subject, the secret's name or the date field's label; the record's name for a review.</summary>
    public required string Name { get; set; }

    /// <summary>The date it expires on, or the review's due date.</summary>
    public DateOnly DueOn { get; set; }

    /// <summary>Set while the item is open (see the class summary); null once it is closed.</summary>
    public string? OpenKey { get; set; }

    public DateTime OpenedAt { get; set; }

    public int? SentWindow { get; set; }

    public int SentCount { get; set; }

    public DateOnly? LastSentOn { get; set; }

    public int? AcknowledgedWindow { get; set; }

    public DateOnly? QuietUntil { get; set; }

    public DateTime? ClosedAt { get; set; }

    public string? ClosedBy { get; set; }

    public ReminderClosedReason? ClosedReason { get; set; }

    /// <summary>For a renewed date, what its date changed to.</summary>
    public DateOnly? ChangedTo { get; set; }

    /// <summary>The key of an open item: what it is about, on which record, and its date.</summary>
    public static string KeyOf(ReminderSubject subject, Guid recordId, string? fieldKey, Guid? itemId, DateOnly dueOn) =>
        $"{subject}:{recordId:N}:{fieldKey}:{itemId:N}:{dueOn:yyyy-MM-dd}";
}

/// <summary>
/// Someone said what was done about a reminder (sub-project 5 spec 3 "5b"): who, when, their note, the window it was
/// at (a date's) and the day it stays quiet until (null when no reminder is left to come). Audited, and kept with the
/// record's reminders.
/// </summary>
public sealed class ReminderAcknowledgementEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid ReminderId { get; set; }

    public Guid RecordId { get; set; }

    public DateTime At { get; set; }

    public Guid? UserId { get; set; }

    public required string UserName { get; set; }

    public required string Note { get; set; }

    public int? Window { get; set; }

    public DateOnly? QuietUntil { get; set; }

    /// <summary>True while this acknowledgement still quiets its reminder on <paramref name="today"/>: its quiet day is still to come, or it has none.</summary>
    public bool Quiets(DateOnly today) => QuietUntil is not { } until || until > today;
}

/// <summary>
/// Where a digest is: recorded and waiting to go, going now, delivered, refused (tried again at the next runs), given up
/// after the last try, left unconfirmed because the server sending it stopped before the relay answered (it isn't sent
/// again, so nobody gets it twice), or withdrawn because everything in it closed before it could be tried again.
/// </summary>
public enum ReminderDeliveryState
{
    Pending,
    Sending,
    Delivered,
    Failed,
    GaveUp,
    Unconfirmed,
    Withdrawn,
}

/// <summary>
/// One digest to one person (sub-project 5 spec 3 "5b"): recorded with its message before anything is sent, so a run
/// that stops part way never sends it twice, and a retry sends the same message.
/// </summary>
public sealed class ReminderDeliveryEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RunId { get; set; }

    /// <summary>Lower case.</summary>
    public required string Email { get; set; }

    public string? Name { get; set; }

    public ReminderDeliveryState State { get; set; }

    public int Attempts { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastTriedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    /// <summary>The last failure, in one line of plain words (never a password).</summary>
    public string? Problem { get; set; }

    public required string Subject { get; set; }

    public required string TextBody { get; set; }

    public required string HtmlBody { get; set; }
}

/// <summary>A reminder in a digest: which item, the window it was for (a date's), and which of its reminders this was.</summary>
public sealed class ReminderDeliveryItemEntity
{
    public Guid DeliveryId { get; set; }

    public Guid ReminderId { get; set; }

    public int? Window { get; set; }

    public int Ordinal { get; set; }
}

public enum ReminderRunState
{
    Running,
    Finished,
    Failed,
}

/// <summary>
/// A day's run of the reminder job (sub-project 5 spec 3 "5b"; the multi-server spec, 3.3): one a day, whichever server
/// takes it (<see cref="Day"/> is unique), held by a lease (<see cref="Owner"/> until <see cref="LeaseUntil"/>) that the
/// server renews; a server takes over a run whose lease ran out. It says what the run did.
/// </summary>
public sealed class ReminderRunEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The UTC day of the run's scheduled time (the daily time, in the server's own time zone): servers agree on it
    /// whatever their time zones.
    /// </summary>
    public DateOnly Day { get; set; }

    public ReminderRunState State { get; set; }

    public required string Owner { get; set; }

    /// <summary>The server's name, as the log shows it.</summary>
    public required string Server { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime LeaseUntil { get; set; }

    public DateTime? FinishedAt { get; set; }

    public int Takeovers { get; set; }

    public int Digests { get; set; }

    public int Delivered { get; set; }

    public int Failed { get; set; }

    public int Retried { get; set; }

    /// <summary>Why the run, or its sending, stopped, in plain words.</summary>
    public string? Problem { get; set; }
}
~~~~

Create `src/Vitals.Data/Configurations/ReminderConfigurations.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class ReminderItemConfiguration : IEntityTypeConfiguration<ReminderItemEntity>
{
    public void Configure(EntityTypeBuilder<ReminderItemEntity> builder)
    {
        builder.ToTable("ReminderItems");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(r => r.Name).HasMaxLength(ColumnLengths.ExpiryWatchName);
        builder.Property(r => r.OpenKey).HasMaxLength(ColumnLengths.SettingKey);
        builder.Property(r => r.ClosedBy).HasMaxLength(ColumnLengths.UserName);

        // One open item for each thing, whichever server (or person) opens it; closed items keep no key.
        builder.HasIndex(r => r.OpenKey).IsUnique();
        builder.HasIndex(r => r.RecordId);
        builder.HasIndex(r => r.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(r => r.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(r => r.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderAcknowledgementConfiguration : IEntityTypeConfiguration<ReminderAcknowledgementEntity>
{
    public void Configure(EntityTypeBuilder<ReminderAcknowledgementEntity> builder)
    {
        builder.ToTable("ReminderAcknowledgements");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.UserName).HasMaxLength(ColumnLengths.UserName);
        builder.Property(a => a.Note).HasMaxLength(ColumnLengths.Note);
        builder.HasIndex(a => new { a.ReminderId, a.At });
        builder.HasIndex(a => a.RecordId);
        builder.HasIndex(a => a.At);
        builder.HasOne<ReminderItemEntity>()
            .WithMany()
            .HasForeignKey(a => a.ReminderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderDeliveryConfiguration : IEntityTypeConfiguration<ReminderDeliveryEntity>
{
    public void Configure(EntityTypeBuilder<ReminderDeliveryEntity> builder)
    {
        builder.ToTable("ReminderDeliveries");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Email).HasMaxLength(ColumnLengths.Email);
        builder.Property(d => d.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(d => d.Problem).HasMaxLength(ColumnLengths.Description);
        builder.Property(d => d.Subject).HasMaxLength(ColumnLengths.ShortDescription);
        builder.HasIndex(d => d.RunId);
        builder.HasIndex(d => new { d.State, d.CreatedAt });
        builder.HasIndex(d => d.CreatedAt);
        builder.HasIndex(d => d.Email);
        builder.HasOne<ReminderRunEntity>()
            .WithMany()
            .HasForeignKey(d => d.RunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderDeliveryItemConfiguration : IEntityTypeConfiguration<ReminderDeliveryItemEntity>
{
    public void Configure(EntityTypeBuilder<ReminderDeliveryItemEntity> builder)
    {
        builder.ToTable("ReminderDeliveryItems");
        builder.HasKey(i => new { i.DeliveryId, i.ReminderId });
        builder.HasIndex(i => i.ReminderId);
        builder.HasOne<ReminderDeliveryEntity>()
            .WithMany()
            .HasForeignKey(i => i.DeliveryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReminderItemEntity>()
            .WithMany()
            .HasForeignKey(i => i.ReminderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderRunConfiguration : IEntityTypeConfiguration<ReminderRunEntity>
{
    public void Configure(EntityTypeBuilder<ReminderRunEntity> builder)
    {
        builder.ToTable("ReminderRuns");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Owner).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.Server).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.Problem).HasMaxLength(ColumnLengths.Description);

        // One run a day, whichever server takes it.
        builder.HasIndex(r => r.Day).IsUnique();
    }
}
~~~~

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp

    public DbSet<BulkExportChunkEntity> BulkExportChunks => Set<BulkExportChunkEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

~~~~

with:

~~~~csharp

    public DbSet<BulkExportChunkEntity> BulkExportChunks => Set<BulkExportChunkEntity>();

    public DbSet<ReminderItemEntity> ReminderItems => Set<ReminderItemEntity>();

    public DbSet<ReminderAcknowledgementEntity> ReminderAcknowledgements => Set<ReminderAcknowledgementEntity>();

    public DbSet<ReminderDeliveryEntity> ReminderDeliveries => Set<ReminderDeliveryEntity>();

    public DbSet<ReminderDeliveryItemEntity> ReminderDeliveryItems => Set<ReminderDeliveryItemEntity>();

    public DbSet<ReminderRunEntity> ReminderRuns => Set<ReminderRunEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

~~~~

In `src/Vitals.Data/Audit/AuditEntityTypes.cs`, replace:

~~~~csharp

    /// <summary>A bulk export of every system (sub-project 3c): started, then downloaded. Its id is the job's.</summary>
    public const string BulkExport = "BulkExport";
}
~~~~

with:

~~~~csharp

    /// <summary>A bulk export of every system (sub-project 3c): started, then downloaded. Its id is the job's.</summary>
    public const string BulkExport = "BulkExport";

    /// <summary>Someone acknowledged a reminder (sub-project 5b): the note, the window and the day it stays quiet until.</summary>
    public const string ReminderAcknowledgement = "ReminderAcknowledgement";
}
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
            _ => null,
            Ignored: [nameof(VitalsUser.NormalizedUserName), nameof(VitalsUser.NormalizedEmail), nameof(VitalsUser.SecurityStamp), nameof(VitalsUser.AccessFailedCount)],
            Redacted: new Dictionary<string, string> { [nameof(VitalsUser.PasswordHash)] = "password" }),
        [typeof(IdentityUserRole<Guid>)] = new(
            AuditEntityTypes.UserRole,
            e => $"{e.Property(nameof(IdentityUserRole<Guid>.UserId)).CurrentValue}/{e.Property(nameof(IdentityUserRole<Guid>.RoleId)).CurrentValue}",
~~~~

with:

~~~~csharp
            _ => null,
            Ignored: [nameof(VitalsUser.NormalizedUserName), nameof(VitalsUser.NormalizedEmail), nameof(VitalsUser.SecurityStamp), nameof(VitalsUser.AccessFailedCount)],
            Redacted: new Dictionary<string, string> { [nameof(VitalsUser.PasswordHash)] = "password" }),
        [typeof(ReminderAcknowledgementEntity)] = new(
            AuditEntityTypes.ReminderAcknowledgement,
            e => Id(e),
            e => RecordIdOf(e, nameof(ReminderAcknowledgementEntity.RecordId)),
            Ignored: [nameof(ReminderAcknowledgementEntity.At), nameof(ReminderAcknowledgementEntity.UserId), nameof(ReminderAcknowledgementEntity.UserName)]),
        [typeof(IdentityUserRole<Guid>)] = new(
            AuditEntityTypes.UserRole,
            e => $"{e.Property(nameof(IdentityUserRole<Guid>.UserId)).CurrentValue}/{e.Property(nameof(IdentityUserRole<Guid>.RoleId)).CurrentValue}",
~~~~

In `src/Vitals.Data/Audit/AuditService.cs`, replace:

~~~~csharp
        AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.Template, AuditEntityTypes.TemplateVersion,
        AuditEntityTypes.KnowledgeEntry, AuditEntityTypes.Review, AuditEntityTypes.Link, AuditEntityTypes.Attachment,
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole, AuditEntityTypes.BulkExport,
    ];

    /// <summary>The events of one system or component (archived or not), newest first.</summary>
~~~~

with:

~~~~csharp
        AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.Template, AuditEntityTypes.TemplateVersion,
        AuditEntityTypes.KnowledgeEntry, AuditEntityTypes.Review, AuditEntityTypes.Link, AuditEntityTypes.Attachment,
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole, AuditEntityTypes.BulkExport, AuditEntityTypes.ReminderAcknowledgement,
    ];

    /// <summary>The events of one system or component (archived or not), newest first.</summary>
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
            .ProducesValidationProblem()
            .WithName(SearchAuditName)
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export), from (inclusive) and to (exclusive), in UTC.");

        return api;
    }
~~~~

with:

~~~~csharp
            .ProducesValidationProblem()
            .WithName(SearchAuditName)
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport, ReminderAcknowledgement), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export), from (inclusive) and to (exclusive), in UTC.");

        return api;
    }
~~~~

Then add the migration for both providers. Run:

~~~~bash
dotnet tool restore > /dev/null
dotnet tool run dotnet-ef migrations add Reminders --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations 2>&1 | tail -1
dotnet tool run dotnet-ef migrations add Reminders --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations 2>&1 | tail -1
grep -c "CreateTable\|CreateIndex" src/Vitals.Data.Sqlite/Migrations/*_Reminders.cs src/Vitals.Data.SqlServer/Migrations/*_Reminders.cs | sed -E "s/[0-9]{14}_//" | sort
~~~~

Expected (each provider gets `<timestamp>_Reminders.cs` and `<timestamp>_Reminders.Designer.cs`, and its `VitalsDbContextModelSnapshot.cs` gains the five entities; `Up` creates the five tables and their indexes, `Down` drops them):

~~~~text
Done. To undo this action, use 'ef migrations remove'
Done. To undo this action, use 'ef migrations remove'
src/Vitals.Data.SqlServer/Migrations/Reminders.cs:17
src/Vitals.Data.Sqlite/Migrations/Reminders.cs:17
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
Passed!  - Failed:     0, Passed:   840, Skipped:     0, Total:   840
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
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
git add client/src/app/api/schema.d.ts src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Data.SqlServer/Migrations src/Vitals.Data.Sqlite/Migrations src/Vitals.Data/Audit/AuditCapture.cs src/Vitals.Data/Audit/AuditEntityTypes.cs src/Vitals.Data/Audit/AuditService.cs src/Vitals.Data/Configurations/ReminderConfigurations.cs src/Vitals.Data/Entities/ReminderEntities.cs src/Vitals.Data/VitalsDbContext.cs
git add tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Model/ReminderModelTests.cs
git commit -q -F - <<'EOF'
feat(data): the reminders' tables: items, acknowledgements (audited), digests with their items, and a run a day (Reminders migration, both providers)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: The reminder planner

Decision 100 (spec 5 section 3 "5b": the windows, expired items, items that skip windows, acknowledged items returning at the next window, overdue repeats, recipients). `ReminderPlanner` is pure: from the active records, their watched dates and contacts, and the open items, it says which items open, close or move, and which reminders go today to whom. A date is due at the smallest window it has crossed (the windows, then the day itself) unless a reminder already went, or someone acknowledged it, at that window or a smaller one; a review is due once its date has passed, then every repeat. An item closes when its record is archived, its date changes (renewed, with the new date) or goes (removed), or its review date moves to today or later (rescheduled); a review date that moves but is still past keeps its item. Recipients are the owner and internal support contacts with a valid address, a component's system's too, taken once ignoring case, the owner first: never an external contact. `ExpiryNext` and `ReviewNext` say when the next reminder goes, for the screens.

**Files:**
- Create: `src/Vitals.Data/Reminders/ReminderPlanner.cs`
- Test: `tests/Vitals.Data.Tests/Reminders/ReminderPlannerTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Reminders/ReminderPlannerTests.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;

namespace Vitals.Data.Tests.Reminders;

/// <summary>The planner's rules (sub-project 5 spec 6, "Planner"), without a database: today is Saturday, October 3, 2026.</summary>
public sealed class ReminderPlannerTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);
    private static readonly ReminderRules Rules = new([90, 30, 7], 7);
    private static readonly Guid Harbor = Guid.CreateVersion7();
    private static readonly Guid Feed = Guid.CreateVersion7();
    private static readonly Guid Cert = Guid.CreateVersion7();

    private static PlannedRecord HarborRecord(DateOnly? due = null) => new(Harbor, Harbor, "Harbor HR", due ?? Today.AddDays(49));

    private static PlannedRecord FeedRecord(DateOnly? due = null) => new(Feed, Harbor, "Payroll export feed", due ?? Today.AddDays(100));

    private static PlannedWatch Watch(int daysLeft, Guid? record = null, Guid? item = null) =>
        new(record ?? Harbor, Harbor, "certificates", item ?? Cert, WatchKind.Certificate, "harbor.riverton.example (TLS)", Today.AddDays(daysLeft));

    private static PlannedItem Open(int daysLeft, int? sent = null, int? acknowledged = null, Guid? id = null) =>
        new(id ?? Guid.CreateVersion7(), ReminderSubject.Expiry, Harbor, "certificates", Cert, Today.AddDays(daysLeft), sent, sent is null ? 0 : 1, sent is null ? null : Today.AddDays(-10), acknowledged);

    private static readonly PlannedContact[] HarborPeople =
    [
        new(Harbor, RecordContactRole.Owner, "Dana Whitfield", "dana.whitfield@riverton.example"),
        new(Harbor, RecordContactRole.Internal, "HRIS Team", "hris@riverton.example"),
        new(Harbor, RecordContactRole.External, "Northwind Support Desk", "support@northwind.example"),
    ];

    private static ReminderPlan Plan(IReadOnlyList<PlannedWatch> watches, IReadOnlyList<PlannedItem>? items = null, IReadOnlyList<PlannedRecord>? records = null, IReadOnlyList<PlannedContact>? contacts = null, ReminderRules? rules = null) =>
        ReminderPlanner.Plan(Today, rules ?? Rules, records ?? [HarborRecord()], watches, contacts ?? HarborPeople, items ?? []);

    [Theory]
    [InlineData(91, null)]
    [InlineData(90, 90)]
    [InlineData(31, 90)]
    [InlineData(30, 30)]
    [InlineData(8, 30)]
    [InlineData(7, 7)]
    [InlineData(1, 7)]
    [InlineData(0, 0)]
    [InlineData(-3, 0)]
    public void A_date_is_in_the_smallest_window_it_has_crossed(int daysLeft, int? window)
    {
        Assert.Equal(window, ReminderPlanner.WindowOf(daysLeft, Rules.Windows));
    }

    [Theory]
    [InlineData(90, 90)]
    [InlineData(30, 30)]
    [InlineData(7, 7)]
    [InlineData(0, 0)]
    public void A_new_date_opens_an_item_and_is_due_at_its_window(int daysLeft, int window)
    {
        var plan = Plan([Watch(daysLeft)]);

        var opened = Assert.Single(plan.Opened);
        Assert.Equal((ReminderSubject.Expiry, Harbor, "certificates", Cert, Today.AddDays(daysLeft)), (opened.Subject, opened.RecordId, opened.FieldKey, opened.ItemId, opened.DueOn));
        var due = Assert.Single(plan.Due);
        Assert.Equal((opened.Id, window, 1), (due.ItemId, due.Window, due.Ordinal));
    }

    [Fact]
    public void A_date_further_away_than_the_first_window_opens_nothing()
    {
        var plan = Plan([Watch(91)]);

        Assert.Equal((0, 0, 0, 0), (plan.Opened.Count, plan.Closed.Count, plan.Moved.Count, plan.Due.Count));
    }

    [Fact]
    public void A_date_first_seen_20_days_ahead_gets_one_reminder_at_30_days_not_two()
    {
        var plan = Plan([Watch(20)]);

        Assert.Equal(30, Assert.Single(plan.Due).Window);
    }

    [Fact]
    public void An_expired_date_gets_its_last_reminder_once()
    {
        var first = Plan([Watch(-3)], [Open(-3, sent: 7)]);
        var after = Plan([Watch(-3)], [Open(-3, sent: 0)]);

        Assert.Equal(0, Assert.Single(first.Due).Window);
        Assert.Empty(after.Due);
        Assert.Null(ReminderPlanner.ExpiryNext(Today, Today.AddDays(-3), 0, null, Rules.Windows));
    }

    [Theory]
    [InlineData(12, 30, null)]
    [InlineData(29, 30, null)]
    [InlineData(31, 90, null)]
    [InlineData(5, 0, null)]
    public void A_window_whose_reminder_went_isnt_sent_again(int daysLeft, int sent, int? due)
    {
        Assert.Equal(due, Plan([Watch(daysLeft)], [Open(daysLeft, sent: sent)]).Due.SingleOrDefault()?.Window);
    }

    [Fact]
    public void The_next_window_s_reminder_goes_when_the_date_reaches_it()
    {
        var plan = Plan([Watch(7)], [Open(7, sent: 30)]);

        var due = Assert.Single(plan.Due);
        Assert.Equal((7, 2), (due.Window, due.Ordinal));
        Assert.Empty(plan.Opened);
    }

    [Fact]
    public void An_acknowledgement_quiets_a_date_until_its_next_window()
    {
        Assert.Empty(Plan([Watch(12)], [Open(12, sent: 90, acknowledged: 30)]).Due);
        Assert.Empty(Plan([Watch(8)], [Open(8, acknowledged: 30)]).Due);
        Assert.Equal(7, Assert.Single(Plan([Watch(7)], [Open(7, sent: 90, acknowledged: 30)]).Due).Window);
        Assert.Equal(new NextReminder(7, Today.AddDays(5)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(12), 90, 30, Rules.Windows));
        Assert.Equal(new NextReminder(0, Today.AddDays(6)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(6), 30, 7, Rules.Windows));
    }

    [Fact]
    public void The_next_reminder_is_today_when_due_and_the_first_window_before_any()
    {
        Assert.Equal(new NextReminder(30, Today), ReminderPlanner.ExpiryNext(Today, Today.AddDays(12), 90, null, Rules.Windows));
        Assert.Equal(new NextReminder(90, Today.AddDays(10)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(100), null, null, Rules.Windows));
        Assert.Equal(new NextReminder(7, Today.AddDays(5)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(12), 30, null, Rules.Windows));
    }

    [Fact]
    public void Windows_follow_the_settings()
    {
        var rules = new ReminderRules([60, 14], 7);

        Assert.Equal([60, 14, 0], ReminderPlanner.Ladder(rules.Windows));
        Assert.Equal(14, Assert.Single(Plan([Watch(12)], [Open(12, sent: 30)], rules: rules).Due).Window);
        Assert.Equal(60, Assert.Single(Plan([Watch(45)], rules: rules).Due).Window);
    }

    [Fact]
    public void A_changed_date_closes_its_item_as_renewed_and_its_new_date_starts_afresh()
    {
        var old = Open(12, sent: 30);

        var plan = Plan([Watch(80)], [old]);

        Assert.Equal(new ClosedItem(old.Id, ReminderClosedReason.Renewed, Today.AddDays(80)), Assert.Single(plan.Closed));
        Assert.Equal(Today.AddDays(80), Assert.Single(plan.Opened).DueOn);
        Assert.Equal(90, Assert.Single(plan.Due).Window);
    }

    [Fact]
    public void A_date_that_goes_closes_its_item_as_removed_and_an_archived_record_closes_all_of_them()
    {
        var removed = Open(12, sent: 30);
        var review = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, Today.AddDays(-15), SentCount: 2, LastSentOn: Today.AddDays(-1));

        var gone = Plan([], [removed]);
        var archived = Plan([Watch(12)], [Open(12, sent: 30, id: removed.Id), review], records: []);

        Assert.Equal(new ClosedItem(removed.Id, ReminderClosedReason.Removed), Assert.Single(gone.Closed));
        Assert.Equal([new ClosedItem(removed.Id, ReminderClosedReason.Archived), new ClosedItem(review.Id, ReminderClosedReason.Archived)], archived.Closed);
        Assert.Empty(archived.Opened);
        Assert.Empty(archived.Due);
    }

    [Fact]
    public void A_review_is_due_the_day_after_its_date_then_every_repeat_until_it_is_reviewed()
    {
        var dueOn = Today.AddDays(-1);
        var first = Plan([], records: [HarborRecord(dueOn)]);
        var opened = Assert.Single(first.Opened);
        Assert.Equal((ReminderSubject.Review, dueOn, "Harbor HR"), (opened.Subject, opened.DueOn, opened.Name));
        Assert.Equal((null, 1), (Assert.Single(first.Due).Window, first.Due[0].Ordinal));

        PlannedItem Item(int sentDaysAgo, int count) => new(opened.Id, ReminderSubject.Review, Harbor, null, null, dueOn, SentCount: count, LastSentOn: Today.AddDays(-sentDaysAgo));

        Assert.Empty(Plan([], [Item(6, 1)], [HarborRecord(dueOn)]).Due);
        Assert.Equal(3, Assert.Single(Plan([], [Item(7, 2)], [HarborRecord(dueOn)]).Due).Ordinal);
        Assert.Empty(Plan([], records: [HarborRecord(Today)]).Opened);
    }

    [Fact]
    public void An_acknowledged_review_is_quiet_until_its_day()
    {
        var dueOn = Today.AddDays(-15);
        var quiet = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, dueOn, SentCount: 3, LastSentOn: Today.AddDays(-8), QuietUntil: Today.AddDays(4));

        Assert.Empty(Plan([], [quiet], [HarborRecord(dueOn)]).Due);
        Assert.Equal(new NextReminder(null, Today.AddDays(4)), ReminderPlanner.ReviewNext(Today, dueOn, 3, Today.AddDays(-8), Today.AddDays(4), 7));
        Assert.Equal(new NextReminder(null, Today.AddDays(5)), ReminderPlanner.ReviewNext(Today, Today.AddDays(4), 0, null, null, 7));
    }

    [Fact]
    public void A_review_date_that_moves_closes_its_item()
    {
        var item = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, Today.AddDays(-15), SentCount: 1, LastSentOn: Today.AddDays(-14));

        var plan = Plan([], [item], [HarborRecord(Today.AddDays(75))]);

        Assert.Equal(new ClosedItem(item.Id, ReminderClosedReason.Rescheduled), Assert.Single(plan.Closed));
        Assert.Empty(plan.Opened);
    }

    [Fact]
    public void A_review_date_that_moves_while_still_past_keeps_its_item_and_its_reminders()
    {
        var item = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, Today.AddDays(-15), SentCount: 2, LastSentOn: Today.AddDays(-1), QuietUntil: Today.AddDays(5));

        var plan = Plan([], [item], [HarborRecord(Today.AddDays(-5))]);

        Assert.Equal(new MovedItem(item.Id, Today.AddDays(-5)), Assert.Single(plan.Moved));
        Assert.Empty(plan.Closed);
        Assert.Empty(plan.Opened);
        Assert.Empty(plan.Due);
    }

    [Fact]
    public void Reminders_go_to_the_owner_and_internal_contacts_never_an_external_one()
    {
        var recipients = Assert.Single(Plan([Watch(30)]).Due).Recipients;

        Assert.Equal(
            [
                new Recipient("dana.whitfield@riverton.example", "Dana Whitfield", RecordContactRole.Owner, Harbor),
                new Recipient("hris@riverton.example", "HRIS Team", RecordContactRole.Internal, Harbor),
            ],
            recipients);
    }

    [Fact]
    public void A_component_s_reminders_go_to_its_people_and_its_system_s_each_address_once()
    {
        PlannedContact[] people =
        [
            .. HarborPeople,
            new(Feed, RecordContactRole.Internal, "Priya Raman", "Priya.Raman@Riverton.example"),
            new(Feed, RecordContactRole.Internal, "HRIS Team (feed)", "HRIS@riverton.example"),
            new(Feed, RecordContactRole.External, "Northwind", "feed@northwind.example"),
            new(Feed, RecordContactRole.Internal, "No address", null),
            new(Feed, RecordContactRole.Internal, "Not an address", "priya"),
        ];

        var plan = Plan([Watch(30, Feed)], records: [HarborRecord(), FeedRecord()], contacts: people);

        Assert.Equal(
            ["priya.raman@riverton.example", "hris@riverton.example", "dana.whitfield@riverton.example"],
            Assert.Single(plan.Due).Recipients.Select(r => r.Email));
        Assert.Equal([Feed, Feed, Harbor], plan.Due[0].Recipients.Select(r => r.FoundOn));
    }

    [Fact]
    public void An_item_with_nobody_to_send_to_stays_due()
    {
        var plan = Plan([Watch(30)], contacts: [new(Harbor, RecordContactRole.External, "Northwind Support Desk", "support@northwind.example")]);

        Assert.Single(plan.Opened);
        Assert.Empty(plan.Due);
    }

    [Fact]
    public void Two_dates_on_one_record_are_two_items()
    {
        var plan = Plan([Watch(30), Watch(5, item: Guid.CreateVersion7())]);

        Assert.Equal([30, 7], plan.Due.Select(d => d.Window).Order().Reverse());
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
error CS0246: The type or namespace name 'PlannedContact' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'PlannedItem' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'PlannedRecord' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'PlannedWatch' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The planner**

Create `src/Vitals.Data/Reminders/ReminderPlanner.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Reminders;

/// <summary>A watched date of an active record, as the planner sees it (from <c>ExpiryWatches</c>).</summary>
public sealed record PlannedWatch(Guid RecordId, Guid SystemId, string FieldKey, Guid? ItemId, WatchKind Kind, string Name, DateOnly ExpiresOn);

/// <summary>An active record: its system (itself for a system), its name and its review due date.</summary>
public sealed record PlannedRecord(Guid RecordId, Guid SystemId, string Name, DateOnly NextReviewDue);

/// <summary>An open reminder item and what has gone for it so far.</summary>
public sealed record PlannedItem(
    Guid Id,
    ReminderSubject Subject,
    Guid RecordId,
    string? FieldKey,
    Guid? ItemId,
    DateOnly DueOn,
    int? SentWindow = null,
    int SentCount = 0,
    DateOnly? LastSentOn = null,
    int? AcknowledgedWindow = null,
    DateOnly? QuietUntil = null);

/// <summary>A record's owner or support contact (<c>RecordContacts</c>).</summary>
public sealed record PlannedContact(Guid RecordId, RecordContactRole Role, string? Name, string? Email);

/// <summary>The windows (days before a date, longest first) and how often an overdue review is reminded again.</summary>
public sealed record ReminderRules(IReadOnlyList<int> Windows, int OverdueRepeatDays);

/// <summary>A reminder item to open: a date that has reached its first window, or a review that has gone overdue.</summary>
public sealed record OpenedItem(Guid Id, ReminderSubject Subject, Guid RecordId, Guid SystemId, string? FieldKey, Guid? ItemId, WatchKind? Kind, string Name, DateOnly DueOn);

/// <summary>An open item that closes, why, and (renewed) what its date changed to.</summary>
public sealed record ClosedItem(Guid Id, ReminderClosedReason Reason, DateOnly? ChangedTo = null);

/// <summary>An overdue review whose due date moved but is still past: the item keeps its reminders and takes the new date.</summary>
public sealed record MovedItem(Guid Id, DateOnly DueOn);

/// <summary>Someone a reminder goes to: their address (lower case), name, and whether they are the owner of the record they were found on.</summary>
public sealed record Recipient(string Email, string? Name, RecordContactRole Role, Guid FoundOn);

/// <summary>A reminder that goes today: the item, the window it is for (a date's), which of its reminders it is, and to whom.</summary>
public sealed record DueReminder(Guid ItemId, int? Window, int Ordinal, IReadOnlyList<Recipient> Recipients);

/// <summary>What a run does with the items: which open, which close, which move to a new due date, and which reminders go.</summary>
public sealed record ReminderPlan(IReadOnlyList<OpenedItem> Opened, IReadOnlyList<ClosedItem> Closed, IReadOnlyList<MovedItem> Moved, IReadOnlyList<DueReminder> Due);

/// <summary>When an item's next reminder goes: the window (a date's) and the day; null when none is left to come.</summary>
public sealed record NextReminder(int? Window, DateOnly On);

/// <summary>
/// The reminder planner (sub-project 5 spec 3 "5b"): pure, so every rule is tested without a database or a clock.
/// <list type="bullet">
/// <item><b>Dates:</b> the windows (90, 30 and 7 days unless set otherwise) and the day itself: a date has crossed a
/// window when it is that many days away or fewer, and the day itself once it is today or past. A date is due at the
/// smallest window it has crossed, unless a reminder already went, or someone acknowledged it, at that window or a
/// smaller one: so a date first seen 20 days ahead gets one reminder (30 days), not two, and an acknowledgement quiets it
/// until the next window.</item>
/// <item><b>Reviews:</b> a record whose review date has passed is due at once, then every repeat (7 days unless set
/// otherwise) until it is reviewed; an acknowledgement quiets it for a repeat from the day it was made.</item>
/// <item><b>Items:</b> an item opens the first time its date reaches a window, or its review goes overdue. It closes when
/// its record is archived, its date changes (renewed) or goes (removed), or its review date moves to today or later
/// (rescheduled; a review closes its items itself, as reviewed). A review date that moves but is still past keeps its
/// item, its reminders so far and any quiet days.</item>
/// <item><b>Recipients:</b> the record's owner and its internal support contacts with an address, and for a component its
/// system's too: only those two roles, so never an external contact. Addresses are checked and taken once, ignoring case, the owner first. An item
/// with nobody to send to stays due, so the first person added gets it.</item>
/// </list>
/// </summary>
public static class ReminderPlanner
{
    /// <summary>The windows, longest first, then the day itself (0).</summary>
    public static IReadOnlyList<int> Ladder(IReadOnlyList<int> windows) => [.. windows.Where(w => w > 0).Distinct().OrderDescending(), 0];

    /// <summary>The smallest window a date <paramref name="daysLeft"/> days away has crossed (0 on the day and after), or null before the first.</summary>
    public static int? WindowOf(int daysLeft, IReadOnlyList<int> windows) =>
        Ladder(windows).Where(w => daysLeft <= w).Select(w => (int?)w).LastOrDefault();

    /// <summary>The window after <paramref name="window"/>, or null after the day itself.</summary>
    public static int? NextWindow(int window, IReadOnlyList<int> windows) =>
        Ladder(windows).Where(w => w < window).Select(w => (int?)w).FirstOrDefault();

    /// <summary>The window a date is due at today, or null when it isn't due.</summary>
    public static int? ExpiryDue(int daysLeft, int? sentWindow, int? acknowledgedWindow, IReadOnlyList<int> windows)
    {
        if (WindowOf(daysLeft, windows) is not { } window)
        {
            return null;
        }

        var handled = Handled(sentWindow, acknowledgedWindow);
        return handled is null || window < handled ? window : null;
    }

    /// <summary>Whether an overdue review is due today.</summary>
    public static bool ReviewDue(DateOnly today, DateOnly dueOn, int sentCount, DateOnly? lastSentOn, DateOnly? quietUntil, int repeatDays) =>
        today > dueOn
        && (quietUntil is not { } quiet || today >= quiet)
        && (sentCount == 0 || lastSentOn is not { } last || today >= last.AddDays(repeatDays));

    /// <summary>When a date's next reminder goes (today when it is due), or null when its last has gone.</summary>
    public static NextReminder? ExpiryNext(DateOnly today, DateOnly expiresOn, int? sentWindow, int? acknowledgedWindow, IReadOnlyList<int> windows)
    {
        var daysLeft = expiresOn.DayNumber - today.DayNumber;
        if (ExpiryDue(daysLeft, sentWindow, acknowledgedWindow, windows) is { } due)
        {
            return new NextReminder(due, today);
        }

        var below = Handled(sentWindow, acknowledgedWindow) ?? int.MaxValue;
        if (WindowOf(daysLeft, windows) is { } current)
        {
            below = Math.Min(below, current);
        }

        return Ladder(windows).Where(w => w < below).Select(w => new NextReminder(w, expiresOn.AddDays(-w))).FirstOrDefault();
    }

    /// <summary>When a review's next reminder goes (today when it is due, the day after its due date before then).</summary>
    public static NextReminder ReviewNext(DateOnly today, DateOnly dueOn, int sentCount, DateOnly? lastSentOn, DateOnly? quietUntil, int repeatDays)
    {
        if (ReviewDue(today, dueOn, sentCount, lastSentOn, quietUntil, repeatDays))
        {
            return new NextReminder(null, today);
        }

        var next = dueOn.AddDays(1);
        if (sentCount > 0 && lastSentOn is { } last && last.AddDays(repeatDays) > next)
        {
            next = last.AddDays(repeatDays);
        }

        if (quietUntil is { } quiet && quiet > next)
        {
            next = quiet;
        }

        return new NextReminder(null, next < today ? today : next);
    }

    /// <summary>The smallest window a reminder went at or someone acknowledged at.</summary>
    public static int? Handled(int? sentWindow, int? acknowledgedWindow) =>
        (sentWindow, acknowledgedWindow) switch
        {
            ({ } sent, { } acknowledged) => Math.Min(sent, acknowledged),
            ({ } sent, null) => sent,
            (null, { } acknowledged) => acknowledged,
            _ => null,
        };

    /// <summary>The run's plan for <paramref name="today"/> (a UTC day, as the dashboard's), from the active records, their dates and contacts, and the open items.</summary>
    public static ReminderPlan Plan(
        DateOnly today,
        ReminderRules rules,
        IReadOnlyList<PlannedRecord> records,
        IReadOnlyList<PlannedWatch> watches,
        IReadOnlyList<PlannedContact> contacts,
        IReadOnlyList<PlannedItem> openItems,
        Func<Guid>? newId = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        newId ??= Guid.CreateVersion7;
        var active = records.ToDictionary(r => r.RecordId);
        var opened = new List<OpenedItem>();
        var closed = new List<ClosedItem>();
        var moved = new List<MovedItem>();
        var keep = new List<PlannedItem>();

        // Dates: an open item stays while its date is still there; another date in its place is a renewal.
        var byThing = watches.ToLookup(w => (w.RecordId, w.FieldKey, w.ItemId));
        var matched = new HashSet<PlannedWatch>();
        foreach (var item in openItems.Where(i => i.Subject == ReminderSubject.Expiry))
        {
            if (!active.ContainsKey(item.RecordId))
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Archived));
                continue;
            }

            var dates = byThing[(item.RecordId, item.FieldKey ?? string.Empty, item.ItemId)].ToList();
            if (dates.FirstOrDefault(w => w.ExpiresOn == item.DueOn && !matched.Contains(w)) is { } same)
            {
                matched.Add(same);
                keep.Add(item);
            }
            else if (dates.Count > 0)
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Renewed, dates.Min(w => w.ExpiresOn)));
            }
            else
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Removed));
            }
        }

        foreach (var watch in watches.Where(w => !matched.Contains(w) && active.ContainsKey(w.RecordId)))
        {
            if (WindowOf(watch.ExpiresOn.DayNumber - today.DayNumber, rules.Windows) is null)
            {
                continue;
            }

            var item = new OpenedItem(newId(), ReminderSubject.Expiry, watch.RecordId, watch.SystemId, watch.FieldKey, watch.ItemId, watch.Kind, watch.Name, watch.ExpiresOn);
            opened.Add(item);
            keep.Add(new PlannedItem(item.Id, item.Subject, item.RecordId, item.FieldKey, item.ItemId, item.DueOn));
        }

        // Reviews: an open item stays while its record is overdue on the same due date.
        var openReviews = new HashSet<(Guid, DateOnly)>();
        foreach (var item in openItems.Where(i => i.Subject == ReminderSubject.Review))
        {
            if (!active.TryGetValue(item.RecordId, out var record))
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Archived));
            }
            else if (record.NextReviewDue != item.DueOn && record.NextReviewDue < today && !openReviews.Contains((item.RecordId, record.NextReviewDue)))
            {
                moved.Add(new MovedItem(item.Id, record.NextReviewDue));
                openReviews.Add((item.RecordId, record.NextReviewDue));
                keep.Add(item with { DueOn = record.NextReviewDue });
            }
            else if (record.NextReviewDue != item.DueOn)
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Rescheduled));
            }
            else
            {
                openReviews.Add((item.RecordId, item.DueOn));
                keep.Add(item);
            }
        }

        foreach (var record in records.Where(r => r.NextReviewDue < today && !openReviews.Contains((r.RecordId, r.NextReviewDue))))
        {
            var item = new OpenedItem(newId(), ReminderSubject.Review, record.RecordId, record.SystemId, null, null, null, record.Name, record.NextReviewDue);
            opened.Add(item);
            keep.Add(new PlannedItem(item.Id, item.Subject, item.RecordId, null, null, item.DueOn));
        }

        // What goes today, to whom.
        var people = contacts.ToLookup(c => c.RecordId);
        var due = new List<DueReminder>();
        foreach (var item in keep)
        {
            int? window;
            if (item.Subject == ReminderSubject.Expiry)
            {
                window = ExpiryDue(item.DueOn.DayNumber - today.DayNumber, item.SentWindow, item.AcknowledgedWindow, rules.Windows);
                if (window is null)
                {
                    continue;
                }
            }
            else if (ReviewDue(today, item.DueOn, item.SentCount, item.LastSentOn, item.QuietUntil, rules.OverdueRepeatDays))
            {
                window = null;
            }
            else
            {
                continue;
            }

            var record = active[item.RecordId];
            var recipients = Recipients(people, record);
            if (recipients.Count > 0)
            {
                due.Add(new DueReminder(item.Id, window, item.SentCount + 1, recipients));
            }
        }

        return new ReminderPlan(opened, closed, moved, due);
    }

    /// <summary>
    /// Who a record's reminders go to: its owner and internal support contacts with an address, then (a component) its
    /// system's; never an external contact; each address once, ignoring case.
    /// </summary>
    public static IReadOnlyList<Recipient> Recipients(ILookup<Guid, PlannedContact> contacts, PlannedRecord record)
    {
        var recipients = new List<Recipient>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var places = record.SystemId == record.RecordId ? [record.RecordId] : new[] { record.RecordId, record.SystemId };
        foreach (var place in places)
        {
            foreach (var contact in contacts[place].OrderBy(c => c.Role == RecordContactRole.Owner ? 0 : 1))
            {
                if (contact.Role is not (RecordContactRole.Owner or RecordContactRole.Internal) || contact.Email?.Trim().ToLowerInvariant() is not { Length: > 0 } email
                    || email.Length > ColumnLengths.Email || !Validators.IsEmail(email) || !seen.Add(email))
                {
                    continue;
                }

                recipients.Add(new Recipient(email, string.IsNullOrWhiteSpace(contact.Name) ? null : contact.Name.Trim(), contact.Role, place));
            }
        }

        return recipients;
    }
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
Passed!  - Failed:     0, Passed:   874, Skipped:     0, Total:   874
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Reminders/ReminderPlanner.cs
git add tests/Vitals.Data.Tests/Reminders/ReminderPlannerTests.cs
git commit -q -F - <<'EOF'
feat(data): the reminder planner (pure): windows, expired dates, acknowledgements, renewals, overdue repeats, and recipients (owners and internal contacts, never external)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Plan 1 checks

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
dotnet list Vitals.slnx package --vulnerable --include-transitive 2>&1 | grep -cE "has the following vulnerable"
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
Passed!  - Failed:     0, Passed:   874, Skipped:     0, Total:   874
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
0
      Tests  763 passed (763)
src/app/api/schema.d.ts matches the API.
~~~~

- The six .NET test projects pass with these counts and 0 warnings; no package has a known vulnerability (the last count, 0); the client's types match the API and its tests still pass.
- Then plan 2, on the same branch.

## Next: plan 2 (the run and the API)

`2026-10-08-sub-project-5b-2-reminder-run.md`: a day's run (claimed once across servers, recorded before it is sent, failures tried again, a stopped server's run taken over without sending twice), the schedule and the job on every server, acknowledging and closing, a record's reminders, and the endpoints.
