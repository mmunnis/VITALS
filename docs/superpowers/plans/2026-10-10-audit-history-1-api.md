# VITALS 7, plan 1: the audit history's API. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The API for sub-project 7 (the audit history spec, sections 3.1 to 3.5 and 4, and the fourteen choices Michael approved with the samples, section 3.6). **Sign-in activity:** every sign-in (with Microsoft or a password; break-glass still says so), Sign out, wrong password, lockout and refused sign-in is an event, with the browser's address (after the forwarded headers) and its user agent; a user name nobody has is kept only as its first two characters and its length (choice 7); refused Microsoft sign-ins record the address and browser too (choice 6); logging never stops a sign-in; an account's Recent activity stays changes only (choice 13). **The Audit log grouped by save** (`GET audit/saves`): the events of one save as one entry, newest first, a page at a time (choice 11), filtered by area, action, person (an account, VITALS, or no account: choice 12), dates and a text, each save with what it was about by name and its fields labelled from the template version in force; the flat `GET audit` gains the area, person and text filters. **A record's history** (`GET records/{id}/history`): the record and everything under it, with a kind for each event, counts by kind (choice 2), the people in it, and filters. **The CSV** (`GET audit/export.csv`): streamed, no row limit, formulas escaped, secrets redacted, logged as an Export once complete (choice 10). **Keep sign-in activity for** (Settings, 30 to 3,650 days, 365 by default), the **daily clean-up** under a lease with its own event, the estimate of what a shorter period removes and the overview's Audit log figures (choice 8). Three indexes in one migration (`AuditHistory`) for both providers. All in OpenAPI, `EndpointProtectionTests` and the client's regenerated types.

**Architecture:**
- **Data (Tasks 1, 2 and 5):** `AuditAction` gains `SignOut`, `WrongPassword`, `Lockout` and `Prune`; `AuditEntityTypes.AuditLog`; `Audit/AuditActions.cs` (which actions are sign-in activity), `Audit/AuditAreas.cs` (the areas and the history's kinds), `Audit/AuditCleanup.cs` (the clean-up, under a lease); `AuditCapture` leaves out the lockout's bare update; `AuditService.SearchAsync` takes extra filters; `SettingsService` keeps `SignInRetentionDays`; the indexes and their migration.
- **API (Tasks 1 to 6):** `Auth/SignInLog.cs` (Task 1); `Audit/AuditLogFilter.cs`, `AuditSaves.cs`, `AuditNames.cs`, `AuditWords.cs`, `AuditLog.cs` (Task 2); `Audit/RecordHistory.cs` (Task 3); `Audit/AuditCsv.cs` (Task 4); `Audit/AuditCleanupJob.cs` (Task 5); `Endpoints/AuditEndpoints.cs`, `Contracts/AuditContracts.cs`, `Http/OpenApiSetup.cs`, `Program.cs`; `AuthEndpoints`, `MicrosoftSignIn`, `UserActivity`, `UserAdministration`, `SignInStatus`, `AdminOverview` and the settings contract.
- **Client (Tasks 1 to 6):** `api/schema.d.ts` is regenerated after each task; Task 5 fills in the overview's and the settings' new members where the client's tests build them.

**Tech Stack:** .NET 10, EF Core 10 (SQLite and SQL Server), xUnit, as before. No new package. Angular 22 and Vitest for the client's types.

**Spec:** `docs/superpowers/specs/2026-10-10-vitals-audit-history-design.md`, with the fourteen choices of section 3.6 (binding). **Samples (approved by Michael on 2026-10-10):** `docs/design-samples/audit-history/record-history.html`, `audit-log.html`, `admin-additions.html`. **Plans 2 and 3** (`2026-10-10-audit-history-2-history-view.md`, `2026-10-10-audit-history-3-audit-log-and-admin.md`) build the screens on this API.

**Out of scope here:** the screens (plans 2 and 3). Out of scope for sub-project 7 (spec section 6): undo or restore from history, logging session timeouts, finer roles, the Windows and SQL Server first run.

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Sign-in activity: success by Microsoft or password (break-glass marked), sign-out, wrong password, lockout; refused Microsoft sign-ins as they were; the time, the account, the method, the IP after forwarded headers, the user agent cut short; no session timeouts (spec 3.3) | Task 1, Decision 176 |
| An unknown user name partly hidden: the first two characters and the length (choice 7) | Task 1, Decision 176 |
| Refused Microsoft sign-ins record the IP and browser too (choice 6) | Task 1, Decision 176 |
| Sign-in logging never blocks or slows sign-in; a failure is logged and sign-in goes on (spec 4) | Task 1, Decision 176 |
| An account's recent activity stays changes-only (choice 13) | Task 1, Decision 176 |
| One entry per save; newest first; Show more (spec 3.1, choice 11) | Task 2, Decision 177 |
| `GET audit` adds area and q and a grouped form; the flat form stays (spec 3.5) | Task 2, Decision 178 |
| The Area filter's areas; the text matches names of what changed and sign-in names (spec 3.2) | Task 2, Decision 178 |
| The Person filter includes VITALS (automatic) and No account (choice 12) | Tasks 2 and 6, Decision 178 |
| Field labels from the template version in force, falling back to the key; resolved on the server (spec 3.1, 3.5) | Task 2, Decision 179 |
| Links and record references by the target's name (spec 3.1) | Tasks 2 and 6, Decision 179 |
| `GET records/{id}/history` for Readers: the record and everything under it, links in both directions, archived and deleted things kept, filters by kind, person and dates, paged (spec 3.1, 3.5) | Tasks 3 and 6, Decision 180 |
| Counts by kind and a total (choice 2) | Task 3, Decision 180 |
| `GET audit/export.csv`: the same filters, streamed, logged; columns when, who, area, action, what, field, old, new; secrets redacted; formula escaping (spec 3.2, 3.5, 4) | Task 4, Decision 181 |
| No row limit; a download that breaks off isn't logged (choice 10) | Task 4, Decision 181 |
| Keep changes forever; remove sign-in events after "Keep sign-in activity for" (30 to 3,650, 365); changing it is audited (spec 3.4) | Task 5, Decision 182 |
| One server removes them daily under a lease; one event with how many and the cut-off (spec 3.4) | Task 5, Decision 182 |
| The overview row's figures; Settings' estimate (choice 8) | Task 5, Decision 182 |
| Any indexes, in one migration for SQLite and SQL Server (spec 3.5) | Task 2, Decision 182 |
| Secrets never in responses or the CSV; the Audit log and CSV for Administrators only (spec 4) | Tasks 2 to 4 |
| OpenAPI, `EndpointProtectionTests`, regenerated client types (spec 3.5) | Every task |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing sub-project 6's (159 to 175). Plan 3's last task records 176 to 187 in `docs/design-log.md`.

176. **Sign-in activity** (Task 1). `SignInLog` writes each event from a context of its own after the sign-in's own work; a failure to write it is logged as a warning and the sign-in goes on. Events: `SignIn` (`with`: `password` or `microsoft`, the Microsoft account's `email`, `mode: sso` for break-glass), `SignOut`, `WrongPassword` (`failures` in a row, or `empty`), `Lockout` (`until`, `failures`, `already` for an attempt while locked) and `SignInRefused` (`reason`; a password refused for a deactivated account or because passwords are off is `with: password`). Each also has `ip` (an IPv4-mapped address as IPv4) and `userAgent` (at most 512 characters) when known. Activity that named an account is a `User` event of that account, by that account; a user name nobody has is `SignIn` by "No account", with `typed` (its first two characters) and `length`, its id the two characters and a dot for each one more. A Microsoft refusal that named an account is now by that account, with the address and browser; the link history still shows "Microsoft sign-in" as who refused it, and leaves password refusals out. The lockout's own `lockoutEnd` update, which Identity saves as nobody, isn't recorded beside its `Lockout` event. Recent activity, the Users row's last change and the Sign-in page's break-glass and refusal counts leave sign-in activity out. *Why:* spec 3.3 and 4, choices 6, 7 and 13.
177. **A save** (Task 2). The events with the same `At`, `UserId` and `UserName` (one SaveChanges reads the clock once); a save of an account's roles only, by the same person, within 10 seconds after a save of that account, joins it. `AuditSaves.PageAsync` takes `take` saves (default 15, at most 100) newest first, keeps a moment two saves share on one page, and answers `next`, the oldest event's time, for the next page's `before`. No new column. *Why:* spec 3.1, choice 11.
178. **The Audit log's filters** (Task 2). `area` (`records`, `templates`, `users`, `lookups`, `settings`, `signIn`: sign-in activity and the clean-up; `exports`: record exports, bulk exports and CSV downloads), `action` (one or more, repeated or comma-separated), `userId`, `who` (`automatic`: no account and not `SignIn`; `noAccount`: `SignIn`), `q` (at most 200 characters: the current names of records, templates, accounts by name, user name or email, lookup values by code or label, settings by key or name, and, for sign-in activity, what the event recorded, ignoring case), `from` and `to`. `GET audit` takes `area`, `who` and `q` too; the grouped form is `GET audit/saves` (Administrators), with how many saves and events match, the whole log's saves and its first event. *Why:* spec 3.2 and 3.5, choice 12.
179. **Names and labels** (Task 2). `AuditNames` reads, for a page of events, the records (with their systems), accounts (with their highest role), templates, lookup values, knowledge entries and files they name, and each event's `what` (as it is now, or as recorded). A system's or component's event (and a secret's) gets its fields: each document key, labelled from the template version in force when it was saved (from the record's `Create` and `UpgradeTemplate` events' `templateVersion`; before the first known one, the first upgrade's old version; otherwise the record's own), with its section's title, type and settings, in the record's order; a record's own fields from the event's document or the record's; else the key. An upgrade's event says both versions (`fromVersion`), each field's `inBefore` and `inAfter`. Records that links and link fields point at are named too (Task 6). *Why:* spec 3.1 and 3.5.
180. **A record's history** (Task 3). `GET records/{id}/history` (everyone who can read): the record's events and those of its components (a system's: every component of it; a component's: its own), archived ones too, and of the links whose events name the record or one under it (so links pointing at it, removed ones too). Each event's `kind`: an export is `exports`; knowledge, attachments, links, reviews and secret values by their type; anything else of the record itself `record`, of one under it `components`. The answer has the total and first event of the whole history, each kind's saves, the components (and how many are archived), the people (accounts by name, VITALS for none), and the page. Filters: `kind`, `userId`, `userName`, `who`, `from`, `to`. *Why:* spec 3.1 and 3.5, choices 2 and 4.
181. **The CSV** (Task 4). `GET audit/export.csv` (Administrators) with the Audit log's filters: UTF-8 with a byte-order mark, `When,Who,Area,Action,What,Field,Old,New`; when in UTC; who as recorded, or VITALS, or No account; one row per document field (by section and label; rich text as plain text) and changed property (a redacted one as "(not recorded)"), one row for an action ("Label: value; …"). A cell starting with `=`, `+`, `-`, `@`, a tab or a carriage return gets an apostrophe; then it is quoted when it holds a comma, a quote or a line break. Events newest first in batches of 500, up to the moment it started; then, once written, an `AuditLog` `Export` event with the file name, the rows and the filters. *Why:* spec 3.2 and 4, choice 10.
182. **Keeping sign-in activity, and the figures** (Tasks 2 and 5). `SignInRetentionDays` (30 to 3,650, 365 unless set; stored once changed; `PUT settings` keeps it when left out). `AuditCleanup` runs after 02:00 in the server's time zone, once a day (`Audit:CleanupDay`), under a lease (`Audit:CleanupLease`, 5 minutes, taken and given back as moving attachments does); in one transaction it removes sign-in activity older than the period, writes `Prune` (`AuditLog`, by VITALS, with `removed`, `before`, `days`, `server`) when it removed any, and marks the day. `AuditCleanupJob` asks every 10 minutes on every server. `GET audit/retention?days=` answers what keeping `days` would remove now, the period saved, the first event and when the clean-up runs. The overview's `audit`: saves that are changes in the last 7 days (not sign-in activity or the clean-up), sign-ins since the server's midnight, wrong passwords, refusals and new lockouts in the last 7 days, the lockouts, the period, and the newest change. Indexes (Action, At), (UserId, At) and (EntityType, At), in the migration `AuditHistory`. *Why:* spec 3.4 and 3.5, choices 8 and 9.

## Conventions for every task

- Start from main after PR #46 (the spec and its samples) merges, on a new branch `feature/audit-history`. Plans 1 to 3 are one pull request; "Status at merge", at the end of plan 3, is filled in when it merges.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Requirements"), after `npm ci` in `client/` and `dotnet tool restore`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- A test that names a type not yet written fails the whole build, so a task's "see them fail" step shows the first compile errors; a task whose tests only call the API shows its failing tests instead.
- `npm run generate:api` regenerates `client/src/app/api/schema.d.ts` from the API's OpenAPI document (written by every build); the plans don't show its text.
- The migration is generated by `dotnet-ef` (`dotnet tool restore` installs it); its file names start with the time it was made.
- **Counts at the start:** Email 30, Search 112, Export 191, Core 595, Data 989, Api 1026 tests; the client 1074; Playwright 137.

## File map (created or changed in this plan)

```
src/Vitals.Data/Entities/SecretAndAuditEntities.cs, Audit/AuditEntityTypes.cs,
  Audit/AuditActions.cs (new), Audit/AuditCapture.cs                                 sign-in actions (Task 1)
src/Vitals.Api/Auth/SignInLog.cs (new), AuthSetup.cs, MicrosoftSignIn.cs,
  Endpoints/AuthEndpoints.cs, Users/UserActivity.cs, UserAdministration.cs,
  SignInStatus.cs, Admin/AdminOverview.cs                                           sign-in activity (Task 1)
src/Vitals.Data/Audit/AuditAreas.cs (new), AuditService.cs,
  Configurations/SecretAndAuditConfigurations.cs, Migrations (both providers)       areas, indexes (Task 2)
src/Vitals.Api/Audit/AuditLogFilter.cs, AuditSaves.cs, AuditNames.cs, AuditWords.cs,
  AuditLog.cs (new), Contracts/AuditContracts.cs, Endpoints/AuditEndpoints.cs,
  Http/OpenApiSetup.cs, Program.cs                                                  the Audit log (Task 2)
src/Vitals.Api/Audit/RecordHistory.cs (new)                                         a record's history (Task 3)
src/Vitals.Api/Audit/AuditCsv.cs (new)                                              the CSV (Task 4)
src/Vitals.Data/Settings/SettingsService.cs, Audit/AuditCleanup.cs (new),
  ServiceCollectionExtensions.cs, src/Vitals.Api/Audit/AuditCleanupJob.cs (new),
  Contracts/ReferenceDataContracts.cs, AdminContracts.cs,
  Endpoints/ReferenceDataEndpoints.cs                                               retention, clean-up, figures (Task 5)
client/src/app/api/schema.d.ts, admin/testing.ts, admin/settings-page.spec.ts       the types (every task; Task 5)
tests/...                                                                           each task's tests
```

---

### Task 1: Sign-in activity in the audit log

Decision 176. `SignInLog` records each password sign-in, wrong password, lockout and refusal (`POST auth/login`), each Sign out (`POST auth/logout`), and each Microsoft sign-in and refusal, as the account it named or as "No account". The lockout's bare update is left out; Recent activity, the Users row's last change and the Sign-in page's counts leave sign-in activity out.

**Files:**
- Create: `src/Vitals.Data/Audit/AuditActions.cs`, `src/Vitals.Api/Auth/SignInLog.cs`
- Modify: `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`, `src/Vitals.Data/Audit/AuditEntityTypes.cs`, `src/Vitals.Data/Audit/AuditCapture.cs`, `src/Vitals.Api/Auth/AuthSetup.cs`, `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, `src/Vitals.Api/Users/UserActivity.cs`, `src/Vitals.Api/Users/UserAdministration.cs`, `src/Vitals.Api/Users/SignInStatus.cs`, `src/Vitals.Api/Admin/AdminOverview.cs`
- Test: `tests/Vitals.Api.Tests/SignInActivityTests.cs` (new), `AuthTests.cs`, `BuildTimeDocumentTests.cs`, `MicrosoftSignInTests.cs`, `SignInModeTests.cs`, `UserAuditTests.cs`, `tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/AuthTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task A_sign_in_is_recorded_on_the_account_without_an_audit_event()
    {
~~~~

with:

~~~~csharp
    [Fact]
    public async Task A_sign_in_is_recorded_on_the_account_and_as_sign_in_activity()
    {
~~~~

In `tests/Vitals.Api.Tests/AuthTests.cs`, replace:

~~~~csharp
        var audit = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=User&entityId={user.Id}");
        Assert.Equal(["create"], audit!["items"]!.AsArray().Select(e => (string?)e!["action"]));
    }
~~~~

with:

~~~~csharp
        var audit = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=User&entityId={user.Id}");
        Assert.Equal(["signIn", "wrongPassword", "create"], audit!["items"]!.AsArray().Select(e => (string?)e!["action"]));
    }
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
        Assert.Equal(
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export", "publish", "link", "unlink", "signIn", "signInRefused" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

with:

~~~~csharp
        Assert.Equal(
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export", "publish", "link", "unlink", "signIn", "signInRefused", "signOut", "wrongPassword", "lockout", "prune" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    [InlineData("AuditAction", new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export", "publish", "link", "unlink", "signIn", "signInRefused" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
~~~~

with:

~~~~csharp
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    [InlineData("AuditAction", new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export", "publish", "link", "unlink", "signIn", "signInRefused", "signOut", "wrongPassword", "lockout", "prune" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
~~~~

In `tests/Vitals.Api.Tests/MicrosoftSignInTests.cs`, replace:

~~~~csharp
        Assert.Equal(1, await InScopeAsync(host, db => db.UserLogins.CountAsync()));
    }
~~~~

with:

~~~~csharp
        Assert.Equal(1, await InScopeAsync(host, db => db.UserLogins.CountAsync()));
    }

    [Fact]
    public async Task A_microsoft_sign_in_and_a_refusal_that_named_an_account_are_that_accounts_sign_in_activity()
    {
        var (host, _) = await HybridAsync();
        var dana = await host.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);
        var alan = await host.CreateUserWithEmailAsync("alan.pierce@riverton.example", Roles.Editor, active: false);
        var browser = await ApiSession.StartAsync(host);
        browser.Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:131.0) Gecko/20100101 Firefox/131.0");

        await browser.MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example"));
        await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("alan.pierce@riverton.example"));

        var signIn = await InScopeAsync(host, db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignIn && e.UserId == dana.Id));
        Assert.Equal((AuditEntityTypes.User, dana.Id.ToString(), dana.DisplayName), (signIn.EntityType, signIn.EntityId, signIn.UserName));
        Assert.Equal(
            new JsonObject { ["with"] = "microsoft", ["email"] = "dana.whitfield@riverton.example", ["userAgent"] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:131.0) Gecko/20100101 Firefox/131.0" }.ToJsonString(),
            signIn.Changes);
        var refusal = Assert.Single(await RefusalsAsync(host));
        Assert.Equal((AuditEntityTypes.User, alan.Id.ToString(), (Guid?)alan.Id, alan.DisplayName, "deactivated"), (refusal.EntityType, refusal.EntityId, refusal.UserId, refusal.UserName, Reason(refusal)));
        Assert.Equal("microsoft", JsonNode.Parse(refusal.Changes)!["with"]!.GetValue<string>());
    }
~~~~

Create `tests/Vitals.Api.Tests/SignInActivityTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// Sign-in activity in the audit log (the audit history spec, 3.3): sign-ins, sign-outs, wrong passwords and lockouts,
/// each with the method, the browser's address (after the forwarded headers) and its user agent; a user name nobody has
/// only by its first two characters and its length (choice 7); a failure to log never stops a sign-in (spec 4).
/// </summary>
public class SignInActivityTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Who the request comes from, as the network would say: a test server has no address of its own.</summary>
    private const string From = "X-Test-Remote-Address";

    private const string Edge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36 Edg/129.0.2792.79";

    /// <summary>A host behind a load balancer at 10.0.0.5 that says who the browser is.</summary>
    private WebApplicationFactory<Program> BehindProxy() => factory.With(("Proxy:KnownProxies:0", "10.0.0.5")).WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, RemoteAddressFromHeader>()));

    private static async Task<ApiSession> BrowserAsync(WebApplicationFactory<Program> host, string forwardedFor = "203.0.113.7", string userAgent = Edge)
    {
        var session = new ApiSession(host);
        session.Client.DefaultRequestHeaders.Add(From, "10.0.0.5");
        session.Client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        session.Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", userAgent);
        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        return session;
    }

    private static async Task<List<JsonNode?>> EventsAsync(ApiSession admin, string query) =>
        [.. (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?pageSize=200&{query}"))!["items"]!.AsArray()];

    [Fact]
    public async Task A_password_sign_in_and_sign_out_are_logged_with_the_browsers_address_and_user_agent()
    {
        await using var host = BehindProxy();
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("seen"), Roles.Reader);
        var browser = await BrowserAsync(host);

        Assert.Equal(HttpStatusCode.OK, (await browser.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);

        var events = await EventsAsync(await ApiSession.AdminAsync(host), $"entityType=User&entityId={user.Id}");
        Assert.Equal(["signOut", "signIn", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        var signIn = events[1]!;
        Assert.Equal((user.Id, user.DisplayName), (signIn["userId"]!.GetValue<Guid>(), signIn["userName"]!.GetValue<string>()));
        Assert.Equal(
            new JsonObject { ["with"] = "password", ["ip"] = "203.0.113.7", ["userAgent"] = Edge }.ToJsonString(),
            signIn["changes"]!.ToJsonString());
        Assert.Equal(new JsonObject { ["ip"] = "203.0.113.7", ["userAgent"] = Edge }.ToJsonString(), events[0]!["changes"]!.ToJsonString());
    }

    [Fact]
    public async Task Wrong_passwords_count_up_and_the_fifth_locks_the_account_out()
    {
        await using var host = BehindProxy();
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("guess"), Roles.Reader);
        var browser = await BrowserAsync(host);
        for (var attempt = 1; attempt <= AuthSetup.MaxFailedSignIns + 1; attempt++)
        {
            await browser.LoginAsync(user.UserName!, "Wrong-Password-1");
        }

        var events = await EventsAsync(await ApiSession.AdminAsync(host), $"entityType=User&entityId={user.Id}");

        Assert.Equal(["lockout", "lockout", "wrongPassword", "wrongPassword", "wrongPassword", "wrongPassword", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal([4, 3, 2, 1], events.Skip(2).Take(4).Select(e => e!["changes"]!["failures"]!.GetValue<int>()));
        var locked = events[1]!["changes"]!;
        Assert.Equal(("password", AuthSetup.MaxFailedSignIns, false), (locked["with"]!.GetValue<string>(), locked["failures"]!.GetValue<int>(), locked.AsObject().ContainsKey("already")));
        Assert.InRange(locked["until"]!.GetValue<DateTime>(), DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
        Assert.True(events[0]!["changes"]!["already"]!.GetValue<bool>());
    }

    [Fact]
    public async Task A_user_name_nobody_has_keeps_only_its_first_two_characters_and_its_length()
    {
        await using var host = BehindProxy();
        var browser = await BrowserAsync(host);

        await browser.LoginAsync("jsmith-Pa55word!", "Wrong-Password-1");

        var admin = await ApiSession.AdminAsync(host);
        var unknown = Assert.Single(await EventsAsync(admin, "entityType=SignIn&action=wrongPassword"))!;
        Assert.Equal(("js" + new string('•', 14), "No account", null), (unknown["entityId"]!.GetValue<string>(), unknown["userName"]!.GetValue<string>(), unknown["userId"]?.GetValue<Guid>()));
        Assert.Equal(
            new JsonObject { ["with"] = "password", ["typed"] = "js", ["length"] = 16, ["ip"] = "203.0.113.7", ["userAgent"] = Edge }.ToJsonString(),
            unknown["changes"]!.ToJsonString());
        Assert.DoesNotContain("smith", await admin.Client.GetStringAsync("/api/v1/audit?pageSize=200"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_right_password_for_a_deactivated_account_is_a_refused_sign_in()
    {
        await using var host = BehindProxy();
        var admin = await ApiSession.AdminAsync(host);
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("gone"), Roles.Reader);
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = user.DisplayName, email = (string?)null, roles = new[] { Roles.Reader }, isActive = false });

        var refused = await (await BrowserAsync(host)).LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        var events = await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=signInRefused");
        Assert.Equal("deactivated", Assert.Single(events)!["changes"]!["reason"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_long_user_agent_is_cut_and_a_sign_in_without_one_says_none()
    {
        await using var host = BehindProxy();
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("long"), Roles.Reader);
        var browser = await BrowserAsync(host, userAgent: $"Mozilla/5.0 {new string('x', 1000)}");
        await browser.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        var signIn = Assert.Single(await EventsAsync(await ApiSession.AdminAsync(host), $"entityType=User&entityId={user.Id}&action=signIn"))!;

        Assert.Equal(SignInLog.MaxUserAgentLength, signIn["changes"]!["userAgent"]!.GetValue<string>().Length);
    }

    [Fact]
    public async Task A_sign_in_goes_on_when_its_activity_cant_be_written_and_the_failure_is_logged()
    {
        var logs = new LogCollector();
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddSingleton(provider => new SignInLog(
                new BrokenScopes(),
                provider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>(),
                TimeProvider.System,
                provider.GetRequiredService<ILogger<SignInLog>>())));
        });
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("calm"), Roles.Reader);

        var signedIn = await (await ApiSession.StartAsync(host)).LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Category == typeof(SignInLog).FullName && e.Message.Contains("couldn’t record a SignIn event", StringComparison.Ordinal));
    }

    private sealed class BrokenScopes : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => throw new InvalidOperationException("The database isn't answering.");
    }

    private sealed class RemoteAddressFromHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers[From] is [{ } address])
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
~~~~

In `tests/Vitals.Api.Tests/SignInModeTests.cs`, replace:

~~~~csharp
        await using var check = host.Services.CreateAsyncScope();
        var signIn = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignIn);
        Assert.Equal((AuditEntityTypes.User, "Administrator", """{"with":"password","mode":"sso"}"""), (signIn.EntityType, signIn.UserName, signIn.Changes));
    }
~~~~

with:

~~~~csharp
        await using var check = host.Services.CreateAsyncScope();
        var signIn = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignIn && e.Changes.Contains("sso"));
        Assert.Equal((AuditEntityTypes.User, "Administrator", """{"with":"password","mode":"sso"}"""), (signIn.EntityType, signIn.UserName, signIn.Changes));
        var refused = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignInRefused && e.EntityId == other.Id.ToString());
        Assert.Equal("""{"with":"password","reason":"deactivated"}""", refused.Changes);
    }
~~~~

In `tests/Vitals.Api.Tests/UserAuditTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task A_lockout_is_recorded_but_failed_sign_ins_and_sign_outs_are_not()
    {
~~~~

with:

~~~~csharp
    [Fact]
    public async Task Sign_ins_sign_outs_failed_sign_ins_and_the_lockout_are_sign_in_activity_not_updates()
    {
~~~~

In `tests/Vitals.Api.Tests/UserAuditTests.cs`, replace:

~~~~csharp
        var stranger = await ApiSession.StartAsync(factory);
        for (var attempt = 1; attempt < 5; attempt++)
        {
~~~~

with:

~~~~csharp
        var stranger = await ApiSession.StartAsync(factory);
        for (var attempt = 1; attempt <= 5; attempt++)
        {
~~~~

In `tests/Vitals.Api.Tests/UserAuditTests.cs`, replace:

~~~~csharp

        Assert.Empty(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"));
        await stranger.LoginAsync(user.UserName!, "Wrong-Password-1");

        var locked = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"))!;
        Assert.NotNull(locked["changes"]!["lockoutEnd"]!["new"]);
        Assert.Equal("System", locked["userName"]!.GetValue<string>());
        Assert.Null(locked["userId"]);
    }
~~~~

with:

~~~~csharp

        var events = await EventsAsync(admin, $"entityType=User&entityId={user.Id}");
        Assert.Equal(
            ["lockout", "wrongPassword", "wrongPassword", "wrongPassword", "wrongPassword", "signOut", "signIn", "create"],
            events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.All(events.SkipLast(1), e => Assert.Equal((user.Id, user.DisplayName), (e!["userId"]!.GetValue<Guid>(), e["userName"]!.GetValue<string>())));
        Assert.Equal(4, events[1]!["changes"]!["failures"]!.GetValue<int>());
        Assert.NotNull(events[0]!["changes"]!["until"]);
    }
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs`, replace:

~~~~csharp
        Assert.Equal(["page", "pageSize", "entityType", "action", "to"], result.Errors.Select(e => e.Path));
        Assert.Contains(new FieldError("action", "Use one of: create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export, publish, link, unlink, signIn, signInRefused."), result.Errors);
    }
~~~~

with:

~~~~csharp
        Assert.Equal(["page", "pageSize", "entityType", "action", "to"], result.Errors.Select(e => e.Path));
        Assert.Contains(new FieldError("action", "Use one of: create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export, publish, link, unlink, signIn, signInRefused, signOut, wrongPassword, lockout, prune."), result.Errors);
    }
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'SignInLog' does not exist in the current context
error CS0246: The type or namespace name 'SignInLog' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The actions, the log and where sign-in writes to it**

In `src/Vitals.Api/Admin/AdminOverview.cs`, replace:

~~~~csharp
            .AsNoTracking()
            .Where(e => (e.EntityType == AuditEntityTypes.User || e.EntityType == AuditEntityTypes.UserRole) && e.UserId != null
                && e.Action != AuditAction.Link && e.Action != AuditAction.SignIn)
            .OrderByDescending(e => e.At)
~~~~

with:

~~~~csharp
            .AsNoTracking()
            .Where(e => (e.EntityType == AuditEntityTypes.User || e.EntityType == AuditEntityTypes.UserRole) && e.UserId != null && e.Action != AuditAction.Link)
            .Where(AuditActions.IsChange)
            .OrderByDescending(e => e.At)
~~~~

In `src/Vitals.Api/Auth/AuthSetup.cs`, replace:

~~~~csharp
        services.AddScoped<MicrosoftSignIn>();
        services.ConfigureApplicationCookie(options =>
~~~~

with:

~~~~csharp
        services.AddScoped<MicrosoftSignIn>();
        services.AddSingleton<SignInLog>();
        services.ConfigureApplicationCookie(options =>
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp
    IDataProtectionProvider protection,
    TimeProvider time,
~~~~

with:

~~~~csharp
    IDataProtectionProvider protection,
    SignInLog log,
    TimeProvider time,
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp

    /// <summary>Who refusals are audited as: nobody signed in.</summary>
    public const string RefusalActor = "Microsoft sign-in";
~~~~

with:

~~~~csharp

    /// <summary>Who a refusal that named no account is audited as: nobody signed in.</summary>
    public const string RefusalActor = "Microsoft sign-in";
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp
            return linked.IsActive
                ? await SignInAsync(linked, cancellationToken)
                : await RefuseAsync(MicrosoftRefusal.Deactivated, linked, email, objectId, null, cancellationToken);
~~~~

with:

~~~~csharp
            return linked.IsActive
                ? await SignInAsync(linked, email, cancellationToken)
                : await RefuseAsync(MicrosoftRefusal.Deactivated, linked, email, objectId, null, cancellationToken);
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp

            return raced.IsActive ? await SignInAsync(raced, cancellationToken) : await RefuseAsync(MicrosoftRefusal.Deactivated, raced, email, objectId, null, cancellationToken);
        }

        logger.LogInformation("{User}’s account was linked to the Microsoft account {Email} at its first Microsoft sign-in.", user.UserName, email);
        return await SignInAsync(user, cancellationToken);
    }
~~~~

with:

~~~~csharp

            return raced.IsActive ? await SignInAsync(raced, email, cancellationToken) : await RefuseAsync(MicrosoftRefusal.Deactivated, raced, email, objectId, null, cancellationToken);
        }

        logger.LogInformation("{User}’s account was linked to the Microsoft account {Email} at its first Microsoft sign-in.", user.UserName, email);
        return await SignInAsync(user, email, cancellationToken);
    }
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp

    private async Task<MicrosoftOutcome> SignInAsync(VitalsUser user, CancellationToken cancellationToken)
    {
        await signIn.SignInAsync(user, isPersistent: false, authenticationMethod: EntraSignIn.Scheme);

        // Written straight to the row, as a password sign-in does: no new concurrency stamp, no audit event.
        var now = time.GetUtcNow().UtcDateTime;
~~~~

with:

~~~~csharp

    private async Task<MicrosoftOutcome> SignInAsync(VitalsUser user, string? email, CancellationToken cancellationToken)
    {
        await signIn.SignInAsync(user, isPersistent: false, authenticationMethod: EntraSignIn.Scheme);

        // Written straight to the row, as a password sign-in does: no new concurrency stamp; the sign-in log says it.
        var now = time.GetUtcNow().UtcDateTime;
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp
            cancellationToken);
        return new MicrosoftOutcome(user, null, null);
~~~~

with:

~~~~csharp
            cancellationToken);
        await log.SignedInAsync(user, SignInLog.Microsoft, new JsonObject { ["email"] = email });
        return new MicrosoftOutcome(user, null, null);
~~~~

In `src/Vitals.Api/Auth/MicrosoftSignIn.cs`, replace:

~~~~csharp

        db.ChangeTracker.Clear();
        Audit(
            named?.Id.ToString() ?? objectId ?? "-",
            named is null ? AuditEntityTypes.SignIn : AuditEntityTypes.User,
            AuditAction.SignInRefused,
            null,
            RefusalActor,
            changes);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("A Microsoft sign-in{Who} was refused: {Reason}.", refusal == MicrosoftRefusal.OtherTenant ? string.Empty : $" as {email ?? "an account without an email"}", refusal);
~~~~

with:

~~~~csharp

        // Since sub-project 7 a refusal that named an account is that account's, with the browser's address (choice 6).
        db.ChangeTracker.Clear();
        await log.RefusedAsync(named, SignInLog.Microsoft, changes, RefusalActor, objectId ?? "-");
        logger.LogWarning("A Microsoft sign-in{Who} was refused: {Reason}.", refusal == MicrosoftRefusal.OtherTenant ? string.Empty : $" as {email ?? "an account without an email"}", refusal);
~~~~

Create `src/Vitals.Api/Auth/SignInLog.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>
/// Sign-in activity in the audit log (the audit history spec, 3.3): each sign-in (with Microsoft or a password; a
/// break-glass one says so), each Sign out, each wrong password, each lockout and each refused sign-in, with the
/// browser's address (after the forwarded headers, the multi-server spec) and its user agent, cut to
/// <see cref="MaxUserAgentLength"/>. Activity is recorded as the account it named (<c>User</c>, the account's id, by the
/// account), or, for a user name nobody has, as <c>SignIn</c> by <see cref="NoAccount"/>, keeping only the name's first two
/// characters and its length (choice 7: people sometimes type a password there). Each event is written from a context of
/// its own after the sign-in's own work: a failure to write it is logged as a warning, and the sign-in goes on (spec 4).
/// </summary>
public sealed class SignInLog(IServiceScopeFactory scopes, IHttpContextAccessor http, TimeProvider clock, ILogger<SignInLog> logger)
{
    /// <summary>How much of a user agent is kept.</summary>
    public const int MaxUserAgentLength = 512;

    /// <summary>Who activity that named no account is recorded as.</summary>
    public const string NoAccount = "No account";

    /// <summary>How someone signed in, in each event's <c>with</c>.</summary>
    public const string Password = "password";

    public const string Microsoft = "microsoft";

    /// <summary>How many characters of a user name nobody has are kept.</summary>
    public const int TypedKept = 2;

    /// <summary>A successful sign-in. <paramref name="more"/> adds what the method knows (the Microsoft account, break-glass).</summary>
    public Task SignedInAsync(VitalsUser user, string with, JsonObject? more = null) =>
        WriteAsync(AuditAction.SignIn, user, With(with, more));

    /// <summary>Someone chose Sign out.</summary>
    public Task SignedOutAsync(VitalsUser user) => WriteAsync(AuditAction.SignOut, user, []);

    /// <summary>A wrong password for an account: <paramref name="failures"/> in a row so far, or null for an empty one.</summary>
    public Task WrongPasswordAsync(VitalsUser user, int? failures) =>
        WriteAsync(AuditAction.WrongPassword, user, With(Password, failures is { } count ? new JsonObject { ["failures"] = count } : new JsonObject { ["empty"] = true }));

    /// <summary>A password sign-in with a user name no account has: only its first two characters and its length are kept.</summary>
    public Task UnknownNameAsync(string typed)
    {
        var name = typed.Trim();
        var kept = name[..Math.Min(TypedKept, name.Length)];
        var changes = With(Password, new JsonObject { ["typed"] = kept, ["length"] = name.Length });
        return WriteAsync(AuditAction.WrongPassword, AuditEntityTypes.SignIn, Masked(kept, name.Length), null, NoAccount, changes);
    }

    /// <summary>
    /// A wrong password locked the account out until <paramref name="until"/>, or (<paramref name="already"/>) someone
    /// tried while it was locked out.
    /// </summary>
    public Task LockedOutAsync(VitalsUser user, DateTimeOffset? until, bool already)
    {
        var details = new JsonObject { ["until"] = until?.UtcDateTime, ["failures"] = AuthSetup.MaxFailedSignIns };
        if (already)
        {
            details["already"] = true;
        }

        return WriteAsync(AuditAction.Lockout, user, With(Password, details));
    }

    /// <summary>
    /// A refused sign-in: <paramref name="details"/> says why. One that named an account is that account's; one that named
    /// none is recorded by <paramref name="nobody"/>, under <paramref name="entityId"/>.
    /// </summary>
    public Task RefusedAsync(VitalsUser? user, string with, JsonObject details, string nobody = NoAccount, string entityId = "-") =>
        user is null
            ? WriteAsync(AuditAction.SignInRefused, AuditEntityTypes.SignIn, entityId, null, nobody, With(with, details))
            : WriteAsync(AuditAction.SignInRefused, user, With(with, details));

    /// <summary>What a user name nobody has is recorded under: its first characters, then a dot for each one more.</summary>
    public static string Masked(string kept, int length) => kept + new string('•', Math.Max(0, length - kept.Length));

    private Task WriteAsync(AuditAction action, VitalsUser user, JsonObject changes) =>
        WriteAsync(action, AuditEntityTypes.User, user.Id.ToString(), user.Id, user.DisplayName, changes);

    private async Task WriteAsync(AuditAction action, string entityType, string entityId, Guid? userId, string userName, JsonObject changes)
    {
        try
        {
            var context = http.HttpContext;
            if (context?.Connection.RemoteIpAddress is { } address)
            {
                changes["ip"] = (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
            }

            if (context?.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent)
            {
                changes["userAgent"] = agent.Length <= MaxUserAgentLength ? agent : agent[..MaxUserAgentLength];
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = clock.GetUtcNow().UtcDateTime,
                UserId = userId,
                UserName = Shortened(userName, ColumnLengths.UserName),
                EntityType = entityType,
                EntityId = Shortened(entityId, ColumnLengths.AuditEntityId),
                Action = action,
                Changes = changes.ToJsonString(),
            });
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The audit log couldn’t record a {Action} event for {Who}; the sign-in went on.", action.ToString(), userName);
        }
    }

    private static JsonObject With(string with, JsonObject? more)
    {
        var changes = new JsonObject { ["with"] = with };
        foreach (var (key, value) in more ?? [])
        {
            changes[key] = value?.DeepClone();
        }

        return changes;
    }

    private static string Shortened(string value, int length) => value.Length <= length ? value : value[..length];
}
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp
            .WithName("Login")
            .WithSummary("Signs in with a user name and password. The response carries a new XSRF-TOKEN cookie. While sign-in is SSO only, only an active Administrator with a password can (every such sign-in is audited), and every refusal is the same 403.");

~~~~

with:

~~~~csharp
            .WithName("Login")
            .WithSummary("Signs in with a user name and password. The response carries a new XSRF-TOKEN cookie. While sign-in is SSO only, only an active Administrator with a password can, and every refusal is the same 403. Every attempt is sign-in activity in the audit log (a user name nobody has only by its first two characters and its length).");

~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp
        SignInSettingsService settings,
        VitalsDbContext db,
~~~~

with:

~~~~csharp
        SignInSettingsService settings,
        SignInLog log,
        VitalsDbContext db,
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp

            return ssoOnly ? RefusedPassword() : Refused(IncorrectTitle);
        }

        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (ssoOnly)
~~~~

with:

~~~~csharp

            // Every attempt that named someone is sign-in activity: a name nobody has only by its first characters.
            if (user is not null)
            {
                await log.WrongPasswordAsync(user, null);
            }
            else if (!string.IsNullOrWhiteSpace(request.UserName))
            {
                await log.UnknownNameAsync(request.UserName);
            }

            return ssoOnly ? RefusedPassword() : Refused(IncorrectTitle);
        }

        var lockedBefore = await users.IsLockedOutAsync(user);
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            await log.LockedOutAsync(user, await users.GetLockoutEndDateAsync(user), lockedBefore);
        }
        else if (!result.Succeeded)
        {
            await log.WrongPasswordAsync(user, await users.GetAccessFailedCountAsync(user));
        }

        if (ssoOnly)
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp
            {
                return RefusedPassword();
~~~~

with:

~~~~csharp
            {
                if (result.Succeeded)
                {
                    await log.RefusedAsync(user, SignInLog.Password, new JsonObject { ["reason"] = user.IsActive ? "passwordsOff" : "deactivated" });
                }

                return RefusedPassword();
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp
        {
            return Refused(InactiveTitle);
~~~~

with:

~~~~csharp
        {
            await log.RefusedAsync(user, SignInLog.Password, new JsonObject { ["reason"] = "deactivated" });
            return Refused(InactiveTitle);
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp
        // Written straight to the row: it neither changes the account's concurrency stamp (an Administrator's edit at
        // the same moment still succeeds) nor writes an audit event.
        var now = time.GetUtcNow().UtcDateTime;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(setters => setters.SetProperty(u => u.LastSignInAt, now).SetProperty(u => u.LastSignInWith, SignInMethod.Password));

        // Break-glass: every password sign-in while sign-in is SSO only is audited.
        if (ssoOnly)
        {
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = now,
                UserId = user.Id,
                UserName = user.DisplayName,
                EntityType = AuditEntityTypes.User,
                EntityId = user.Id.ToString(),
                Action = AuditAction.SignIn,
                Changes = new JsonObject { ["with"] = "password", ["mode"] = "sso" }.ToJsonString(),
            });
            await db.SaveChangesAsync();
            loggers.CreateLogger(typeof(AuthEndpoints)).LogWarning("{User} signed in with a VITALS password while sign-in is SSO only.", user.UserName);
~~~~

with:

~~~~csharp
        // Written straight to the row: it neither changes the account's concurrency stamp (an Administrator's edit at
        // the same moment still succeeds) nor writes an audit event; the sign-in log says it.
        var now = time.GetUtcNow().UtcDateTime;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(setters => setters.SetProperty(u => u.LastSignInAt, now).SetProperty(u => u.LastSignInWith, SignInMethod.Password));

        // Break-glass: a password sign-in while sign-in is SSO only says so, and is logged as a warning too.
        await log.SignedInAsync(user, SignInLog.Password, ssoOnly ? new JsonObject { ["mode"] = "sso" } : null);
        if (ssoOnly)
        {
            loggers.CreateLogger(typeof(AuthEndpoints)).LogWarning("{User} signed in with a VITALS password while sign-in is SSO only.", user.UserName);
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp

    private static async Task<NoContent> LogoutAsync(HttpContext context, UserManager<VitalsUser> users, SignInManager<VitalsUser> signIn)
    {
~~~~

with:

~~~~csharp

    private static async Task<NoContent> LogoutAsync(HttpContext context, UserManager<VitalsUser> users, SignInManager<VitalsUser> signIn, SignInLog log)
    {
~~~~

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

~~~~csharp
            await users.UpdateSecurityStampAsync(user);
        }
~~~~

with:

~~~~csharp
            await users.UpdateSecurityStampAsync(user);
            await log.SignedOutAsync(user);
        }
~~~~

In `src/Vitals.Api/Users/SignInStatus.cs`, replace:

~~~~csharp
        var since = clock.GetUtcNow().UtcDateTime.AddDays(-7);
        var refused = await db.AuditEvents.AsNoTracking().Where(e => e.Action == AuditAction.SignInRefused && e.At >= since).Select(e => e.Changes).ToListAsync(cancellationToken);
        var reasons = refused
~~~~

with:

~~~~csharp
        var since = clock.GetUtcNow().UtcDateTime.AddDays(-7);
        var refused = await db.AuditEvents.AsNoTracking().Where(e => e.Action == AuditAction.SignInRefused && e.At >= since && !e.Changes.Contains("\"with\":\"password\"")).Select(e => e.Changes).ToListAsync(cancellationToken);
        var reasons = refused
~~~~

In `src/Vitals.Api/Users/SignInStatus.cs`, replace:

~~~~csharp
        var password = await db.AuditEvents.AsNoTracking()
            .Where(e => e.Action == AuditAction.SignIn)
            .OrderByDescending(e => e.At)
~~~~

with:

~~~~csharp
        var password = await db.AuditEvents.AsNoTracking()
            .Where(e => e.Action == AuditAction.SignIn && e.Changes.Contains("\"mode\":\"sso\""))
            .OrderByDescending(e => e.At)
~~~~

In `src/Vitals.Api/Users/UserActivity.cs`, replace:

~~~~csharp
        var limit = take * 20;
        var events = await db.AuditEvents
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.At)
~~~~

with:

~~~~csharp
        var limit = take * 20;
        // Changes only (sub-project 7, choice 13): the account's sign-ins and sign-outs are in the audit log.
        var events = await db.AuditEvents
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Where(AuditActions.IsChange)
            .OrderByDescending(e => e.At)
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp

    /// <summary>The account's linking, unlinking and refused Microsoft sign-ins that named it, newest first, from the audit log.</summary>
    private async Task<IReadOnlyList<MicrosoftLinkEventResponse>> LinkHistoryAsync(Guid id, CancellationToken cancellationToken)
~~~~

with:

~~~~csharp

    /// <summary>The account's linking, unlinking and refused Microsoft sign-ins that named it (not its password sign-ins), newest first, from the audit log.</summary>
    private async Task<IReadOnlyList<MicrosoftLinkEventResponse>> LinkHistoryAsync(Guid id, CancellationToken cancellationToken)
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
            .Where(e => e.EntityType == AuditEntityTypes.User && e.EntityId == key
                && (e.Action == AuditAction.Link || e.Action == AuditAction.Unlink || e.Action == AuditAction.SignInRefused))
            .OrderByDescending(e => e.At)
~~~~

with:

~~~~csharp
            .Where(e => e.EntityType == AuditEntityTypes.User && e.EntityId == key
                && (e.Action == AuditAction.Link || e.Action == AuditAction.Unlink || e.Action == AuditAction.SignInRefused)
                && !e.Changes.Contains("\"with\":\"password\""))
            .OrderByDescending(e => e.At)
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
                MicrosoftRefusal? reason = Enum.TryParse<MicrosoftRefusal>(Read("reason"), ignoreCase: true, out var parsed) ? parsed : null;
                return new MicrosoftLinkEventResponse(e.At, kind, e.UserId, e.UserName, Read("email"), Read("objectId"), kind == MicrosoftLinkEventKind.Refused ? reason : null, Read("linkedObjectId"));
            })
~~~~

with:

~~~~csharp
                MicrosoftRefusal? reason = Enum.TryParse<MicrosoftRefusal>(Read("reason"), ignoreCase: true, out var parsed) ? parsed : null;
                // A refusal is recorded as the account it named (sub-project 7), but nobody refused it: Microsoft sign-in did.
                return kind == MicrosoftLinkEventKind.Refused
                    ? new MicrosoftLinkEventResponse(e.At, kind, null, MicrosoftSignIn.RefusalActor, Read("email"), Read("objectId"), reason, Read("linkedObjectId"))
                    : new MicrosoftLinkEventResponse(e.At, kind, e.UserId, e.UserName, Read("email"), Read("objectId"), null, Read("linkedObjectId"));
            })
~~~~

Create `src/Vitals.Data/Audit/AuditActions.cs`:

~~~~csharp
using System.Linq.Expressions;
using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>
/// Which audit events are sign-in activity (the audit history spec, 3.3 and 3.4): sign-ins, sign-outs, wrong
/// passwords, lockouts and refused sign-ins. They are removed once older than "Keep sign-in activity for"; everything
/// else in the log is a change, kept for good (the daily clean-up's own event too).
/// </summary>
public static class AuditActions
{
    /// <summary>The sign-in activity actions, in the order the Audit log's Action filter lists them.</summary>
    public static IReadOnlyList<AuditAction> SignInActivity { get; } =
        [AuditAction.SignIn, AuditAction.SignOut, AuditAction.WrongPassword, AuditAction.Lockout, AuditAction.SignInRefused];

    /// <summary>An event that is sign-in activity, as a query can use it.</summary>
    public static Expression<Func<AuditEventEntity, bool>> IsSignInActivity { get; } = e =>
        e.Action == AuditAction.SignIn || e.Action == AuditAction.SignOut || e.Action == AuditAction.WrongPassword
        || e.Action == AuditAction.Lockout || e.Action == AuditAction.SignInRefused;

    /// <summary>An event that is a change: anything but sign-in activity.</summary>
    public static Expression<Func<AuditEventEntity, bool>> IsChange { get; } = e =>
        e.Action != AuditAction.SignIn && e.Action != AuditAction.SignOut && e.Action != AuditAction.WrongPassword
        && e.Action != AuditAction.Lockout && e.Action != AuditAction.SignInRefused;

    public static bool IsSignInAction(AuditAction action) =>
        action is AuditAction.SignIn or AuditAction.SignOut or AuditAction.WrongPassword or AuditAction.Lockout or AuditAction.SignInRefused;
}
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
            var changes = Changes(db, entry, rule);
            if (changes.Count == 0 && label is null)
            {
~~~~

with:

~~~~csharp
            var changes = Changes(db, entry, rule);
            if ((changes.Count == 0 && label is null) || LockoutOnly(entry, changes, user, label))
            {
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp

    /// <summary>The role's name, when the role is tracked (Identity loads it to add or remove a user's role).</summary>
~~~~

with:

~~~~csharp

    /// <summary>
    /// A wrong password locking an account out, which Identity saves as nobody (the request isn't signed in): the sign-in
    /// log's Lockout event says it, with the browser's address, so the bare change of <c>lockoutEnd</c> isn't recorded
    /// twice (sub-project 7). An Administrator's change of it (a password reset ends a lockout) is still recorded.
    /// </summary>
    private static bool LockoutOnly(EntityEntry entry, JsonObject changes, ICurrentUser user, AuditAction? label) =>
        entry.Entity is VitalsUser && entry.State == EntityState.Modified && user.UserId is null && label is null
        && changes.Count == 1 && changes.ContainsKey("lockoutEnd");

    /// <summary>The role's name, when the role is tracked (Identity loads it to add or remove a user's role).</summary>
~~~~

In `src/Vitals.Data/Audit/AuditEntityTypes.cs`, replace:

~~~~csharp

    /// <summary>A refused Microsoft sign-in that named no account (the SSO spec, 3.1); one that named an account is a User event.</summary>
    public const string SignIn = "SignIn";

~~~~

with:

~~~~csharp

    /// <summary>
    /// Sign-in activity that named no account (the audit history spec, 3.3): a user name nobody has, or a refused
    /// Microsoft sign-in that matched no account. Activity that named an account is a User event.
    /// </summary>
    public const string SignIn = "SignIn";

    /// <summary>The audit log itself (sub-project 7): a CSV download of it, and each night's clean-up of old sign-in activity.</summary>
    public const string AuditLog = "AuditLog";

~~~~

In `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`, replace:

~~~~csharp

    /// <summary>An Administrator signed in with a password while sign-in is SSO only (break-glass, the SSO spec, 3.1).</summary>
    SignIn,
~~~~

with:

~~~~csharp

    /// <summary>
    /// Someone signed in, with Microsoft or a password (the audit history spec, 3.3). Before sub-project 7 only an
    /// Administrator's password sign-in while sign-in is SSO only (break-glass) was logged; it still says so.
    /// </summary>
    SignIn,
~~~~

In `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`, replace:

~~~~csharp
    SignInRefused,
}
~~~~

with:

~~~~csharp
    SignInRefused,

    /// <summary>Someone chose Sign out (the audit history spec, 3.3); sessions that time out aren't logged.</summary>
    SignOut,

    /// <summary>A password sign-in with a wrong password, or a user name no account has (only its first two characters and its length).</summary>
    WrongPassword,

    /// <summary>A wrong password locked the account out, or someone tried while it was locked out.</summary>
    Lockout,

    /// <summary>The daily clean-up removed sign-in activity older than the period Settings keeps it for (the audit history spec, 3.4).</summary>
    Prune,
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
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   989, Skipped:     0, Total:   989
Passed!  - Failed:     0, Passed:  1033, Skipped:     0, Total:  1033
~~~~

- [ ] **Step 5: Regenerate the client's types and run its tests**

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests ")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1074 passed (1074)
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Admin/AdminOverview.cs src/Vitals.Api/Auth/AuthSetup.cs src/Vitals.Api/Auth/MicrosoftSignIn.cs src/Vitals.Api/Auth/SignInLog.cs
git add src/Vitals.Api/Endpoints/AuthEndpoints.cs src/Vitals.Api/Users/SignInStatus.cs src/Vitals.Api/Users/UserActivity.cs src/Vitals.Api/Users/UserAdministration.cs src/Vitals.Data/Audit/AuditActions.cs
git add src/Vitals.Data/Audit/AuditCapture.cs src/Vitals.Data/Audit/AuditEntityTypes.cs src/Vitals.Data/Entities/SecretAndAuditEntities.cs tests/Vitals.Api.Tests/AuthTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git add tests/Vitals.Api.Tests/MicrosoftSignInTests.cs tests/Vitals.Api.Tests/SignInActivityTests.cs tests/Vitals.Api.Tests/SignInModeTests.cs tests/Vitals.Api.Tests/UserAuditTests.cs tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs
git commit -q -F - <<'EOF'
feat(api): sign-in activity in the audit log

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The Audit log grouped by save, its filters, names and labels

Decisions 177 to 179, and 182's indexes. `GET audit/saves` (Administrators) answers a page of saves, each event with its area, what it was about by name and its fields labelled from the template version in force; `GET audit` takes the area, who and text filters too. The three indexes and their migration.

**Files:**
- Create: `src/Vitals.Data/Audit/AuditAreas.cs`, `src/Vitals.Api/Audit/AuditLogFilter.cs`, `AuditSaves.cs`, `AuditNames.cs`, `AuditWords.cs`, `AuditLog.cs` (all in `src/Vitals.Api/Audit/`)
- Modify: `src/Vitals.Data/Audit/AuditService.cs`, `src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs`, `src/Vitals.Api/Contracts/AuditContracts.cs`, `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Api/Http/OpenApiSetup.cs`, `src/Vitals.Api/Program.cs`; the migration `AuditHistory` (both providers)
- Test: `tests/Vitals.Api.Tests/AuditLogTests.cs` (new), `BuildTimeDocumentTests.cs`, `EndpointProtectionTests.cs`, `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/AuditLogTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The Audit log (the audit history spec, 3.2 and 3.5; choices 11 and 12): every event grouped by save, newest first, a
/// page at a time; the area, action, person, date and text filters; what each save was about by name, and the fields it
/// changed by their labels from the template version in force.
/// </summary>
public class AuditLogTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly DateTime Start = new(2020, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private async Task AddAsync(params AuditEventEntity[] events)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        db.AuditEvents.AddRange(events);
        await db.SaveChangesAsync();
    }

    private static AuditEventEntity Event(DateTime at, Guid? userId, string entityType, AuditAction action, string changes = "{}", string userName = "Dana Whitfield", string? entityId = null, Guid? recordId = null) => new()
    {
        At = at,
        UserId = userId,
        UserName = userName,
        EntityType = entityType,
        EntityId = entityId ?? Guid.NewGuid().ToString(),
        RecordId = recordId,
        Action = action,
        Changes = changes,
    };

    private static async Task<JsonObject> SavesAsync(ApiSession admin, string query) =>
        (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit/saves?{query}"))!;

    private static IEnumerable<string> Actions(JsonNode save) => save["events"]!.AsArray().Select(e => e!["action"]!.GetValue<string>());

    [Fact]
    public async Task The_events_of_one_save_are_one_entry_with_the_records_own_event_first()
    {
        var dana = Guid.NewGuid();
        var record = Guid.NewGuid();
        await AddAsync(
            Event(Start, dana, AuditEntityTypes.Attachment, AuditAction.Create, """{"fileName":{"new":"runbook.pdf"}}""", recordId: record),
            Event(Start, dana, AuditEntityTypes.System, AuditAction.Update, """{"name":{"old":"Harbor","new":"Harbor HR"}}""", entityId: record.ToString(), recordId: record),
            Event(Start.AddMinutes(5), dana, AuditEntityTypes.Review, AuditAction.Review, recordId: record));
        var admin = await ApiSession.AdminAsync(factory);

        var page = await SavesAsync(admin, $"userId={dana}");

        var saves = page["saves"]!.AsArray();
        Assert.Equal([["review"], ["update", "create"]], saves.Select(s => Actions(s!).ToArray()));
        Assert.Equal((Start, dana, "Dana Whitfield"), (saves[1]!["at"]!.GetValue<DateTime>(), saves[1]!["userId"]!.GetValue<Guid>(), saves[1]!["userName"]!.GetValue<string>()));
        Assert.Equal(("Harbor HR", "records"), (saves[1]!["events"]![0]!["what"]!.GetValue<string>(), saves[1]!["events"]![0]!["area"]!.GetValue<string>()));
        Assert.Equal("runbook.pdf", saves[1]!["events"]![1]!["what"]!.GetValue<string>());
        Assert.Equal((2, 3), (page["matching"]!.GetValue<int>(), page["events"]!.GetValue<int>()));
        Assert.Null(page["next"]);
    }

    [Fact]
    public async Task Show_more_pages_back_by_save_and_keeps_a_moment_two_saves_share_on_one_page()
    {
        var who = Guid.NewGuid();
        await AddAsync(
            Event(Start.AddMinutes(5), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"),
            Event(Start.AddMinutes(4), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"),
            Event(Start.AddMinutes(4), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "B"),
            Event(Start.AddMinutes(3), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"),
            Event(Start.AddMinutes(2), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"));
        var admin = await ApiSession.AdminAsync(factory);

        var first = await SavesAsync(admin, $"userId={who}&take=2");
        var second = await SavesAsync(admin, $"userId={who}&take=2&before={first["next"]!.GetValue<DateTime>():O}");

        Assert.Equal([Start.AddMinutes(5), Start.AddMinutes(4), Start.AddMinutes(4)], first["saves"]!.AsArray().Select(s => s!["at"]!.GetValue<DateTime>()));
        Assert.Equal(Start.AddMinutes(4), first["next"]!.GetValue<DateTime>());
        Assert.Equal([Start.AddMinutes(3), Start.AddMinutes(2)], second["saves"]!.AsArray().Select(s => s!["at"]!.GetValue<DateTime>()));
        Assert.Null(second["next"]);
        Assert.Equal(5, first["matching"]!.GetValue<int>());
    }

    [Fact]
    public async Task An_accounts_roles_saved_just_after_it_join_its_save()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var by = Guid.NewGuid();
        var account = Guid.NewGuid();
        await AddAsync(
            Event(Start, by, AuditEntityTypes.User, AuditAction.Update, """{"displayName":{"old":"Grace","new":"Grace Liu"}}""", "Sam Whitaker", account.ToString()),
            Event(Start.AddSeconds(1), by, AuditEntityTypes.UserRole, AuditAction.Delete, """{"role":{"old":"Reader"}}""", "Sam Whitaker", $"{account}/{Guid.NewGuid()}"),
            Event(Start.AddSeconds(1), by, AuditEntityTypes.UserRole, AuditAction.Create, """{"role":{"new":"Editor"}}""", "Sam Whitaker", $"{account}/{Guid.NewGuid()}"));

        var saves = (await SavesAsync(admin, $"userId={by}"))["saves"]!.AsArray();

        var save = Assert.Single(saves)!;
        Assert.Equal(["update", "create", "delete"], [Actions(save).First(), .. Actions(save).Skip(1).Order(StringComparer.Ordinal)]);
        Assert.Equal(Start, save["at"]!.GetValue<DateTime>());
        Assert.All(save["events"]!.AsArray(), e => Assert.Equal("users", e!["area"]!.GetValue<string>()));
        Assert.Equal("Grace Liu", save["events"]![0]!["what"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_area_action_and_person_filters_narrow_the_log()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var day = Start.AddDays(40);
        var marker = Guid.NewGuid();
        await AddAsync(
            Event(day, null, AuditEntityTypes.SignIn, AuditAction.WrongPassword, $$"""{"with":"password","typed":"js","length":6,"marker":"{{marker}}"}""", "No account", "js••••"),
            Event(day.AddMinutes(1), null, AuditEntityTypes.AuditLog, AuditAction.Prune, $$"""{"removed":4,"marker":"{{marker}}"}""", "System", "sign-in-activity"),
            Event(day.AddMinutes(2), null, AuditEntityTypes.Setting, AuditAction.Update, $$"""{"marker":"{{marker}}"}""", "System", "OrganizationName"),
            Event(day.AddMinutes(3), null, AuditEntityTypes.System, AuditAction.Archive, $$"""{"marker":"{{marker}}"}""", "System"),
            Event(day.AddMinutes(4), null, AuditEntityTypes.System, AuditAction.Restore, $$"""{"marker":"{{marker}}"}""", "System"));
        var range = $"from={day:O}&to={day.AddMinutes(5):O}";

        async Task<IEnumerable<string>> ActionsAsync(string query) =>
            (await SavesAsync(admin, $"{range}&{query}"))["saves"]!.AsArray().SelectMany(s => Actions(s!));

        Assert.Equal(["prune", "wrongPassword"], await ActionsAsync("area=signIn"));
        Assert.Equal(["restore", "archive"], await ActionsAsync("action=archive,restore"));
        Assert.Equal(["restore", "archive"], await ActionsAsync("action=archive&action=restore"));
        Assert.Equal(["wrongPassword"], await ActionsAsync("who=noAccount"));
        Assert.Equal(["restore", "archive", "update", "prune"], await ActionsAsync("who=automatic"));
        Assert.Equal(["update"], await ActionsAsync("area=settings&who=automatic"));
        var unknown = (await SavesAsync(admin, $"{range}&area=signIn&action=wrongPassword"))["saves"]![0]!["events"]![0]!;
        Assert.Equal("js•••• (6 characters)", unknown["what"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_text_matches_names_of_what_changed_and_sign_in_names()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var name = RecordApi.UniqueName("Quokka");
        var system = await editor.CreateSystemAsync(templates.System, name);
        var admin = await (await ApiSession.AdminAsync(factory)).Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        var session = await ApiSession.AdminAsync(factory);
        var marker = $"quokka-{Guid.NewGuid():N}"[..20];
        await AddAsync(
            Event(Start.AddDays(50), null, AuditEntityTypes.SignIn, AuditAction.SignInRefused, $$"""{"with":"microsoft","reason":"noAccount","email":"{{marker}}@riverton.example"}""", "Microsoft sign-in"),
            Event(Start.AddDays(51), admin!.Id(), AuditEntityTypes.Setting, AuditAction.Update, """{"value":{"old":"365","new":"180"}}""", "Administrator", "DefaultReviewCycleDays"));

        var byRecord = await SavesAsync(session, $"q={name.ToUpperInvariant()}&area=records");
        var byEmail = await SavesAsync(session, $"q={marker}");
        var bySetting = await SavesAsync(session, "q=default%20review&take=1");

        var created = Assert.Single(byRecord["saves"]!.AsArray())!;
        Assert.Equal((system.Id().ToString(), name), (created["events"]![0]!["entityId"]!.GetValue<string>(), created["events"]![0]!["what"]!.GetValue<string>()));
        Assert.Equal(["signInRefused"], byEmail["saves"]!.AsArray().SelectMany(s => Actions(s!)));
        Assert.Equal(("DefaultReviewCycleDays", "Default review cycle"), (bySetting["saves"]![0]!["events"]![0]!["entityId"]!.GetValue<string>(), bySetting["saves"]![0]!["events"]![0]!["what"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Fields_are_labelled_from_the_template_version_in_force_when_they_were_saved()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var template = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new
        {
            name = RecordApi.UniqueName("Labelled"),
            appliesTo = "system",
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new[] { new { key = "code", section = "build", label = "Code", type = "text", order = 10 } },
        })).JsonAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("labels"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var body = RecordApi.NewSystem(template.Id());
        body["values"] = new JsonObject { ["code"] = "A-1" };
        var system = await (await session.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", new
        {
            expectedVersion = 1,
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new object[]
            {
                new { key = "code", section = "build", label = "Build code", type = "text", order = 10 },
                new { key = "notes", section = "build", label = "Build notes", type = "richText", order = 20 },
            },
        })).StatusCode);
        var update = RecordApi.UpdateOf(system);
        update["values"] = new JsonObject { ["code"] = "A-2" };
        var updated = await (await session.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();
        var upgraded = (await (await session.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = updated.Stamp() })).JsonAsync())["record"]!;
        update = RecordApi.UpdateOf(upgraded.AsObject());
        update["values"] = new JsonObject { ["code"] = "A-3", ["notes"] = "<p>Built.</p>" };
        Assert.Equal(HttpStatusCode.OK, (await session.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).StatusCode);

        var saves = (await SavesAsync(admin, $"userId={editor.Id}&area=records"))["saves"]!.AsArray().Select(s => s!["events"]![0]!).ToList();

        Assert.Equal(["update", "upgradeTemplate", "update", "create"], saves.Select(e => e["action"]!.GetValue<string>()));
        Assert.Equal(["Build code", "Build notes"], saves[0]["fields"]!.AsArray().Select(f => f!["label"]!.GetValue<string>()));
        Assert.Equal(("Build", "richText"), (saves[0]["fields"]![1]!["section"]!.GetValue<string>(), saves[0]["fields"]![1]!["type"]!.GetValue<string>()));
        Assert.Equal((2, (int?)1), (saves[1]["template"]!["version"]!.GetValue<int>(), saves[1]["template"]!["fromVersion"]?.GetValue<int>()));
        Assert.Equal(["Code"], saves[2]["fields"]!.AsArray().Select(f => f!["label"]!.GetValue<string>()));
        Assert.Equal((1, (int?)null), (saves[2]["template"]!["version"]!.GetValue<int>(), saves[2]["template"]!["fromVersion"]?.GetValue<int>()));
        Assert.Contains("Code", saves[3]["fields"]!.AsArray().Select(f => f!["label"]!.GetValue<string>()));
        Assert.Equal(template["name"]!.GetValue<string>(), saves[3]["template"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Links_knowledge_entries_and_secrets_are_named()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("names"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var harbor = await session.CreateSystemAsync(templates.System, "Harbor HR");
        var kiosk = await session.CreateSystemAsync(templates.System, "Timekeeping Kiosk");
        await session.Client.PostAsJsonAsync($"/api/v1/records/{kiosk.Id()}/links", new { toRecordId = harbor.Id(), linkTypeCode = "depends-on" });
        await session.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/knowledge-entries", new { title = "Payroll file rejected", solution = "<p>Resend.</p>" });
        var admin = await ApiSession.AdminAsync(factory);

        var page = await SavesAsync(admin, $"userId={editor.Id}&area=records");

        var whats = page["saves"]!.AsArray().Select(s => s!["events"]![0]!["what"]!.GetValue<string>()).ToList();
        Assert.Matches("^KB-[0-9]{4} Payroll file rejected$", whats[0]);
        Assert.Equal(["Timekeeping Kiosk depends on Harbor HR", "Timekeeping Kiosk", "Harbor HR"], whats.Skip(1));
        Assert.Equal(["Harbor HR", "Timekeeping Kiosk"], page["records"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        var account = Assert.Single(page["accounts"]!.AsArray())!;
        Assert.Equal((editor.UserName, "Editor"), (account["userName"]!.GetValue<string>(), account["role"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Only_administrators_read_the_saves_and_bad_filters_are_refused()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);

        var forbidden = await editor.Client.GetAsync("/api/v1/audit/saves");
        var errors = await (await admin.Client.GetAsync("/api/v1/audit/saves?area=widgets&action=peek&who=someone&take=0&from=2026-10-04T00:00:00Z&to=2026-10-03T00:00:00Z")).ErrorsAsync();
        var flat = await (await admin.Client.GetAsync("/api/v1/audit?area=widgets")).ErrorsAsync();

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(["action", "area", "to", "who"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Use one of: records, templates, users, lookups, settings, signIn, exports.", errors["area"].Single());
        Assert.Equal(["area"], flat.Keys);
    }

    [Fact]
    public async Task The_flat_log_takes_the_area_and_the_text_too()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var marker = $"wombat-{Guid.NewGuid():N}"[..20];
        await AddAsync(Event(Start.AddDays(60), null, AuditEntityTypes.SignIn, AuditAction.SignInRefused, $$"""{"with":"microsoft","reason":"noAccount","email":"{{marker}}@riverton.example"}""", "Microsoft sign-in"));

        var found = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?area=signIn&q={marker}"))!;

        Assert.Equal(1, found["total"]!.GetValue<int>());
    }
}
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("/api/v1/audit", "get", "#/components/schemas/PagedResultOfAuditEventResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
~~~~

with:

~~~~csharp
    [InlineData("/api/v1/audit", "get", "#/components/schemas/PagedResultOfAuditEventResponse")]
    [InlineData("/api/v1/audit/saves", "get", "#/components/schemas/AuditSavesResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("/api/v1/audit", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", new[] { "401", "403", "404" })]
~~~~

with:

~~~~csharp
    [InlineData("/api/v1/audit", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/audit/saves", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", new[] { "401", "403", "404" })]
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [Theory]
    [InlineData("/api/v1/audit")]
    [InlineData("/api/v1/records/{recordId}/audit")]
~~~~

with:

~~~~csharp
    [Theory]
    [InlineData("/api/v1/audit")]
    [InlineData("/api/v1/audit/saves")]
    [InlineData("/api/v1/records/{recordId}/audit")]
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "TemplateDraft", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole", "BulkExport", "ReminderAcknowledgement", "SignIn" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

with:

~~~~csharp
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "TemplateDraft", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole", "BulkExport", "ReminderAcknowledgement", "SignIn", "AuditLog" },
            QueryParameter("entityType")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp

    private static JsonNode QueryParameter(string name) =>
        Document()["paths"]!["/api/v1/audit"]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;

~~~~

with:

~~~~csharp

    [Fact]
    public void The_audit_logs_filters_list_the_areas_people_and_actions_they_accept()
    {
        Assert.Equal(new[] { "records", "templates", "users", "lookups", "settings", "signIn", "exports" }, QueryParameter("area", "/api/v1/audit/saves")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(new[] { "automatic", "noAccount" }, QueryParameter("who", "/api/v1/audit/saves")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal("array", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["type"]!.GetValue<string>());
        Assert.Contains("wrongPassword", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(new[] { "records", "templates", "users", "lookups", "settings", "signIn", "exports" }, QueryParameter("area")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }

    private static JsonNode QueryParameter(string name, string path = "/api/v1/audit") =>
        Document()["paths"]![path]!["get"]!["parameters"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == name)!;

~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/audit", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
~~~~

with:

~~~~csharp
        { "GET api/v1/audit", Policies.CanAdminister },
        { "GET api/v1/audit/saves", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders", "LastSignIn", "TemplateDrafts", "MicrosoftSignIn"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
~~~~

with:

~~~~csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders", "LastSignIn", "TemplateDrafts", "MicrosoftSignIn", "AuditHistory"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders", "LastSignIn", "TemplateDrafts", "MicrosoftSignIn"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
~~~~

with:

~~~~csharp

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders", "LastSignIn", "TemplateDrafts", "MicrosoftSignIn", "AuditHistory"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
~~~~

In `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task Audit_events_are_indexed_by_time_record_user_and_entity_and_a_persons_changes_by_record()
    {
~~~~

with:

~~~~csharp
    [Fact]
    public async Task Audit_events_are_indexed_by_time_record_user_action_and_entity_and_a_persons_changes_by_record()
    {
~~~~

In `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`, replace:

~~~~csharp
            [
                nameof(AuditEventEntity.At),
                $"{nameof(AuditEventEntity.EntityId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.EntityId)}",
                $"{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.UserId)},{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)},{nameof(AuditEventEntity.Action)}",
~~~~

with:

~~~~csharp
            [
                $"{nameof(AuditEventEntity.Action)},{nameof(AuditEventEntity.At)}",
                nameof(AuditEventEntity.At),
                $"{nameof(AuditEventEntity.EntityId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.EntityId)}",
                $"{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.UserId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.UserId)},{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)},{nameof(AuditEventEntity.Action)}",
~~~~

- [ ] **Step 2: Run them and see them fail**

The new tests only call the API, so they build and fail:

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~AuditLogTests|FullyQualifiedName~BuildTimeDocumentTests|FullyQualifiedName~EndpointProtectionTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
dotnet test tests/Vitals.Data.Tests --no-build --filter "FullyQualifiedName~MigrationTests|FullyQualifiedName~SecretAndAuditModelTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
Failed!  - Failed:    15, Passed:   264, Skipped:     0, Total:   279
Failed!  - Failed:     3, Passed:     6, Skipped:     0, Total:     9
~~~~

- [ ] **Step 3: The areas, the filters, saves, names and labels**

Create `src/Vitals.Api/Audit/AuditLog.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Data;

namespace Vitals.Api.Audit;

/// <summary>
/// The Audit log (the audit history spec, 3.2): every audited event, grouped by save, newest first, filtered and a page
/// at a time, each save with what it was about by name and the fields it changed by their labels.
/// </summary>
public sealed class AuditLog(VitalsDbContext db, AuditNames names)
{
    /// <summary>A page of the saves that match <paramref name="filter"/>, older than <paramref name="before"/> when it is set.</summary>
    public async Task<OperationResult<AuditSavesResponse>> SavesAsync(AuditLogFilter filter, DateTime? before, int take, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (take is < 1 or > AuditSaves.MaxTake)
        {
            return OperationResult<AuditSavesResponse>.Invalid("take", $"Use a number from 1 to {AuditSaves.MaxTake}.");
        }

        var events = await filter.ApplyAsync(db.AuditEvents.AsNoTracking(), db, cancellationToken);
        var (saves, next) = await AuditSaves.PageAsync(events, before, take, cancellationToken);
        var named = await names.ReadAsync([.. saves.SelectMany(s => s)], saves.Select(s => s[0].UserId), cancellationToken);
        return OperationResult<AuditSavesResponse>.Ok(new AuditSavesResponse(
            [.. saves.Select(s => new AuditSaveResponse(s[0].At, s[0].UserId, s[0].UserName, [.. s.Select(e => named.Event(e))]))],
            await AuditSaves.CountAsync(events, cancellationToken),
            await events.CountAsync(cancellationToken),
            await AuditSaves.CountAsync(db.AuditEvents.AsNoTracking(), cancellationToken),
            await db.AuditEvents.AsNoTracking().MinAsync(e => (DateTime?)e.At, cancellationToken),
            next,
            named.Records,
            named.Accounts));
    }
}
~~~~

Create `src/Vitals.Api/Audit/AuditLogFilter.cs`:

~~~~csharp
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Audit;

/// <summary>Who did something when no account did: VITALS on its own, or nobody signed in with a name no account has.</summary>
public enum AuditWho
{
    /// <summary>VITALS (automatic): startup, seeding, the daily clean-up.</summary>
    Automatic,

    /// <summary>No account (unknown names): a user name nobody has, a Microsoft sign-in that matched no account.</summary>
    NoAccount,
}

/// <summary>
/// The Audit log's filters (the audit history spec, 3.2): area, actions, person (an account, VITALS, or nobody), dates,
/// and a text that matches the name of what changed (a record's, a template's, an account's name, user name or email,
/// a lookup value, a setting) and the email or user name in sign-in activity. Every filter is optional; they all apply.
/// </summary>
public sealed record AuditLogFilter
{
    public const int MaxTextLength = 200;

    public AuditArea? Area { get; init; }

    public IReadOnlyList<AuditAction> Actions { get; init; } = [];

    public Guid? UserId { get; init; }

    public AuditWho? Who { get; init; }

    public string? Text { get; init; }

    /// <summary>Inclusive, UTC.</summary>
    public DateTime? From { get; init; }

    /// <summary>Exclusive, UTC.</summary>
    public DateTime? To { get; init; }

    /// <summary>The filters from a request's query, or what is wrong with them, by parameter.</summary>
    public static OperationResult<AuditLogFilter> Parse(string? area, IReadOnlyList<string>? action, Guid? userId, string? who, string? q, DateTime? from, DateTime? to)
    {
        var errors = new List<FieldError>();
        AuditArea? parsedArea = null;
        if (!string.IsNullOrWhiteSpace(area))
        {
            parsedArea = Named<AuditArea>(area);
            if (parsedArea is null)
            {
                errors.Add(new FieldError("area", $"Use one of: {Names<AuditArea>()}."));
            }
        }

        var actions = new List<AuditAction>();
        foreach (var name in (action ?? []).SelectMany(a => a.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            if (Named<AuditAction>(name) is { } parsed)
            {
                actions.Add(parsed);
            }
            else
            {
                errors.Add(new FieldError("action", $"Use one of: {Names<AuditAction>()}."));
                break;
            }
        }

        AuditWho? parsedWho = null;
        if (!string.IsNullOrWhiteSpace(who))
        {
            parsedWho = Named<AuditWho>(who);
            if (parsedWho is null)
            {
                errors.Add(new FieldError("who", $"Use one of: {Names<AuditWho>()}."));
            }
        }

        var text = q?.Trim();
        if (text is { Length: > MaxTextLength })
        {
            errors.Add(new FieldError("q", $"Use at most {MaxTextLength} characters."));
        }

        var start = Utc(from);
        var end = Utc(to);
        if (start is not null && end is not null && start >= end)
        {
            errors.Add(new FieldError("to", "Use a time after the start time."));
        }

        return errors.Count > 0
            ? OperationResult<AuditLogFilter>.Invalid(errors)
            : OperationResult<AuditLogFilter>.Ok(new AuditLogFilter
            {
                Area = parsedArea,
                Actions = actions.Distinct().ToList(),
                UserId = userId,
                Who = parsedWho,
                Text = string.IsNullOrEmpty(text) ? null : text,
                From = start,
                To = end,
            });
    }

    /// <summary>The events that match every filter.</summary>
    public async Task<IQueryable<AuditEventEntity>> ApplyAsync(IQueryable<AuditEventEntity> events, VitalsDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(db);
        if (Area is { } area)
        {
            events = events.Where(AuditAreas.Filter(area));
        }

        if (Actions.Count > 0)
        {
            var e = Expression.Parameter(typeof(AuditEventEntity), "e");
            // As the compiler writes e.Action == AuditAction.X, so the column's conversion to text applies.
            var any = Actions
                .Select(a => (Expression)Expression.Equal(Expression.Convert(Expression.Property(e, nameof(AuditEventEntity.Action)), typeof(int)), Expression.Constant((int)a)))
                .Aggregate(Expression.OrElse);
            events = events.Where(Expression.Lambda<Func<AuditEventEntity, bool>>(any, e));
        }

        if (UserId is { } userId)
        {
            events = events.Where(e => e.UserId == userId);
        }

        events = Who switch
        {
            AuditWho.Automatic => events.Where(e => e.UserId == null && e.EntityType != AuditEntityTypes.SignIn),
            AuditWho.NoAccount => events.Where(e => e.UserId == null && e.EntityType == AuditEntityTypes.SignIn),
            _ => events,
        };

        if (From is { } start)
        {
            events = events.Where(e => e.At >= start);
        }

        if (To is { } end)
        {
            events = events.Where(e => e.At < end);
        }

        return Text is { } text ? events.Where(await TextAsync(db, text, cancellationToken)) : events;
    }

    /// <summary>What the text matches: the names of what changed (as they are now), and what sign-in activity recorded.</summary>
    private static async Task<Expression<Func<AuditEventEntity, bool>>> TextAsync(VitalsDbContext db, string text, CancellationToken cancellationToken)
    {
        bool Has(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

        var records = (await db.Records.AsNoTracking().Select(r => new { r.Id, r.Name }).ToListAsync(cancellationToken))
            .Where(r => Has(r.Name)).Select(r => (Guid?)r.Id).ToList();
        var templates = (await db.Templates.AsNoTracking().Select(t => new { t.Id, t.Name }).ToListAsync(cancellationToken))
            .Where(t => Has(t.Name)).Select(t => t.Id).ToList();
        var templateIds = templates.Select(t => t.ToString()).ToList();
        var versionIds = (await db.TemplateVersions.AsNoTracking().Where(v => templates.Contains(v.TemplateId)).Select(v => new { v.TemplateId, v.Version }).ToListAsync(cancellationToken))
            .Select(v => $"{v.TemplateId}/{v.Version}").ToList();
        var accounts = (await db.Users.AsNoTracking().Select(u => new { u.Id, u.DisplayName, u.UserName, u.Email }).ToListAsync(cancellationToken))
            .Where(u => Has(u.DisplayName) || Has(u.UserName) || Has(u.Email)).Select(u => u.Id).ToList();
        var accountIds = accounts.Select(a => a.ToString()).ToList();
        var roles = await db.Roles.AsNoTracking().Select(r => r.Id).ToListAsync(cancellationToken);
        var accountRoleIds = accounts.SelectMany(a => roles.Select(r => $"{a}/{r}")).ToList();
        var lookups = (await db.LookupValues.AsNoTracking().Select(l => new { l.Id, l.Code, l.Label }).ToListAsync(cancellationToken))
            .Where(l => Has(l.Code) || Has(l.Label)).Select(l => l.Id.ToString()).ToList();
        var settings = AuditWords.SettingNames.Where(s => Has(s.Key) || Has(s.Value)).Select(s => s.Key).ToList();
        var lowered = text.ToLowerInvariant();
        return e => (e.RecordId != null && records.Contains(e.RecordId))
            || ((e.EntityType == AuditEntityTypes.Template || e.EntityType == AuditEntityTypes.TemplateDraft) && templateIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.TemplateVersion && versionIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.User && accountIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.UserRole && accountRoleIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.LookupValue && lookups.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.Setting && settings.Contains(e.EntityId))
            || ((e.Action == AuditAction.SignIn || e.Action == AuditAction.SignOut || e.Action == AuditAction.WrongPassword || e.Action == AuditAction.Lockout
                || e.Action == AuditAction.SignInRefused) && e.Changes.ToLower().Contains(lowered));
    }

    private static T? Named<T>(string name)
        where T : struct, Enum =>
        Enum.GetNames<T>().FirstOrDefault(n => n.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } found ? Enum.Parse<T>(found) : null;

    private static string Names<T>()
        where T : struct, Enum => string.Join(", ", Enum.GetNames<T>().Select(JsonNamingPolicy.CamelCase.ConvertName));

    private static DateTime? Utc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
    };
}
~~~~

Create `src/Vitals.Api/Audit/AuditNames.cs`:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Core;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Records;

namespace Vitals.Api.Audit;

/// <summary>
/// Names what a page of audit events is about (sub-project 7): the records, accounts, templates, lookup values,
/// knowledge entries and files it names, as they are now (or as the event recorded them, when they are gone), and the
/// fields a record's events changed, labelled from the template version in force when each was saved (spec 3.1),
/// falling back to the record's own fields and then to the key.
/// </summary>
public sealed class AuditNames(VitalsDbContext db)
{
    private static readonly string[] RecordTypes = [AuditEntityTypes.System, AuditEntityTypes.Component];

    /// <summary>Everything <see cref="Named.Event"/> needs to describe <paramref name="events"/>, read in a few queries.</summary>
    public async Task<Named> ReadAsync(IReadOnlyCollection<AuditEventEntity> events, IEnumerable<Guid?> actors, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);
        var changes = events.ToDictionary(e => e.Id, e => Parse(e.Changes));

        // Records: whose events these are, what links point at, where components were placed, and their systems.
        var recordIds = events.Select(e => e.RecordId).OfType<Guid>()
            .Concat(events.Where(e => e.EntityType == AuditEntityTypes.Link).SelectMany(e => Guids(changes[e.Id], "toRecordId", "fromRecordId")))
            .Concat(events.Where(e => RecordTypes.Contains(e.EntityType)).SelectMany(e => Guids(changes[e.Id], "parentComponentId")))
            .ToHashSet();
        var systems = await db.Records.OfType<SystemRecord>().AsNoTracking().Where(r => recordIds.Contains(r.Id))
            .Select(r => new RecordRow(r.Id, RecordKind.System, r.Name, null, r.IsArchived, r.TemplateId, r.TemplateVersion, r.Document)).ToListAsync(cancellationToken);
        var components = await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(r => recordIds.Contains(r.Id))
            .Select(r => new RecordRow(r.Id, RecordKind.Component, r.Name, r.SystemId, r.IsArchived, r.TemplateId, r.TemplateVersion, r.Document)).ToListAsync(cancellationToken);
        var records = systems.Concat(components).ToDictionary(r => r.Id);
        var missingSystems = components.Select(c => c.SystemId!.Value).Where(id => !records.ContainsKey(id)).ToHashSet();
        var systemNames = (await db.Records.OfType<SystemRecord>().AsNoTracking().Where(r => missingSystems.Contains(r.Id)).Select(r => new { r.Id, r.Name }).ToListAsync(cancellationToken))
            .ToDictionary(r => r.Id, r => r.Name);
        foreach (var system in systems)
        {
            systemNames[system.Id] = system.Name;
        }

        // Accounts: who made each save, and the accounts the events are about.
        var accountIds = actors.OfType<Guid>()
            .Concat(events.Where(e => e.EntityType is AuditEntityTypes.User or AuditEntityTypes.UserRole).Select(e => Guid.TryParse(e.EntityId.Split('/')[0], out var id) ? id : Guid.Empty))
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        var users = await db.Users.AsNoTracking().Where(u => accountIds.Contains(u.Id)).Select(u => new { u.Id, u.DisplayName, u.UserName, u.Email, u.IsActive }).ToListAsync(cancellationToken);
        var roles = (await (from userRole in db.UserRoles.AsNoTracking()
                            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                            where accountIds.Contains(userRole.UserId)
                            select new { userRole.UserId, role.Name }).ToListAsync(cancellationToken))
            .ToLookup(r => r.UserId, r => r.Name);
        var accounts = users.ToDictionary(
            u => u.Id,
            u => new AuditAccountRefResponse(u.Id, u.DisplayName, u.UserName!, u.Email, Roles.Ordered(roles[u.Id]).LastOrDefault(), u.IsActive));

        // Templates, lookup values, knowledge entries and files, by id.
        var templateIds = events.Where(e => e.EntityType is AuditEntityTypes.Template or AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft)
            .Select(e => Guid.TryParse(e.EntityId.Split('/')[0], out var id) ? id : Guid.Empty)
            .Concat(records.Values.Select(r => r.TemplateId))
            .ToHashSet();
        var templates = await db.Templates.AsNoTracking().Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var lookupIds = IdsOf(events, AuditEntityTypes.LookupValue);
        var lookups = await db.LookupValues.AsNoTracking().Where(l => lookupIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => (l.Category, l.Code, l.Label), cancellationToken);
        var linkTypes = await db.LookupValues.AsNoTracking().Where(l => l.Category == LookupCategories.LinkType).ToDictionaryAsync(l => l.Code, l => l.Label, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var entryIds = IdsOf(events, AuditEntityTypes.KnowledgeEntry);
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => entryIds.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => (k.Number, k.Title), cancellationToken);
        var fileIds = IdsOf(events, AuditEntityTypes.Attachment);
        var files = await db.Attachments.AsNoTracking().Where(a => fileIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.FileName, cancellationToken);

        // The template version each record was on over time: its creation and each upgrade say which.
        var labelled = events.Where(e => e.RecordId is not null && (RecordTypes.Contains(e.EntityType) || e.EntityType == AuditEntityTypes.SecretValue))
            .Select(e => e.RecordId!.Value).ToHashSet();
        var moves = (await db.AuditEvents.AsNoTracking()
                .Where(e => (e.EntityType == AuditEntityTypes.System || e.EntityType == AuditEntityTypes.Component) && e.RecordId != null && labelled.Contains(e.RecordId.Value)
                    && (e.Action == AuditAction.Create || e.Action == AuditAction.UpgradeTemplate))
                .Select(e => new { e.RecordId, e.At, e.Changes })
                .ToListAsync(cancellationToken))
            .Select(m => (RecordId: m.RecordId!.Value, m.At, Pair: Parse(m.Changes)["templateVersion"] as JsonObject, TemplateId: Text(Parse(m.Changes), "templateId")))
            .Where(m => m.Pair is not null)
            .GroupBy(m => m.RecordId)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.At).Select(m => new VersionMove(m.At, Int(m.Pair!["old"]), Int(m.Pair!["new"]), Guid.TryParse(m.TemplateId, out var t) ? t : null)).ToList());

        var named = new Named(records, systemNames, accounts, templates, lookups, linkTypes, entries, files, changes, moves);
        var wanted = new HashSet<(Guid, int)>();
        foreach (var e in events.Where(e => e.RecordId is { } id && labelled.Contains(id)))
        {
            if (named.VersionOf(e) is { } inForce)
            {
                wanted.Add((inForce.TemplateId, inForce.Version));
                if (inForce.From is { } from)
                {
                    wanted.Add((inForce.TemplateId, from));
                }
            }
        }

        var wantedTemplates = wanted.Select(w => w.Item1).ToHashSet();
        var definitions = (await db.TemplateVersions.AsNoTracking().Where(v => wantedTemplates.Contains(v.TemplateId)).Select(v => new { v.TemplateId, v.Version, v.Definition }).ToListAsync(cancellationToken))
            .Where(v => wanted.Contains((v.TemplateId, v.Version)))
            .ToDictionary(v => (v.TemplateId, v.Version), v => Layout(v.Definition));
        named.Definitions = definitions;
        return named;
    }

    private static HashSet<Guid> IdsOf(IEnumerable<AuditEventEntity> events, string entityType) =>
        events.Where(e => e.EntityType == entityType).Select(e => Guid.TryParse(e.EntityId, out var id) ? id : Guid.Empty).ToHashSet();

    /// <summary>A template version's fields (with the core ones), by key, in the order a record shows them.</summary>
    private static Dictionary<string, FieldLabel> Layout(string definition)
    {
        try
        {
            var template = JsonSerializer.Deserialize<TemplateDefinition>(definition, VitalsJson.Options) ?? new TemplateDefinition();
            var layout = EffectiveLayout.Build(template, new RecordDocument());
            var order = 0;
            return layout.Sections
                .SelectMany(s => s.Fields.Select(f => (s.Section, f.Definition)))
                .ToDictionary(x => x.Definition.Key, x => new FieldLabel(x.Definition.Label, x.Section.Title, x.Definition.Type, x.Definition.Settings, order++), StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static JsonObject Parse(string changes)
    {
        try
        {
            return JsonNode.Parse(changes) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>A value an event recorded: a pair's new value (or its old one, for something deleted), or a plain value.</summary>
    internal static JsonNode? Value(JsonObject changes, string name) =>
        changes[name] is JsonObject pair && (pair.ContainsKey("new") || pair.ContainsKey("old")) ? pair["new"] ?? pair["old"] : changes[name];

    internal static string? Text(JsonObject changes, string name) =>
        Value(changes, name) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    private static IEnumerable<Guid> Guids(JsonObject changes, params string[] names)
    {
        foreach (var name in names)
        {
            var pair = changes[name] as JsonObject;
            foreach (var node in pair is null ? [changes[name]] : new[] { pair["old"], pair["new"] })
            {
                if (node is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id))
                {
                    yield return id;
                }
            }
        }
    }

    internal sealed record RecordRow(Guid Id, RecordKind Kind, string Name, Guid? SystemId, bool IsArchived, Guid TemplateId, int TemplateVersion, string Document);

    internal sealed record VersionMove(DateTime At, int? Old, int? New, Guid? TemplateId);

    internal sealed record FieldLabel(string Label, string? Section, string Type, JsonObject? Settings, int Order);

    /// <summary>The template version in force for an event, and for an upgrade the one before.</summary>
    public sealed record InForce(Guid TemplateId, int Version, int? From);

    /// <summary>What a page of events names, and how to describe each event.</summary>
    public sealed class Named
    {
        private readonly Dictionary<Guid, RecordRow> _records;
        private readonly Dictionary<Guid, string> _systemNames;
        private readonly Dictionary<Guid, AuditAccountRefResponse> _accounts;
        private readonly Dictionary<Guid, string> _templates;
        private readonly Dictionary<Guid, (string Category, string Code, string Label)> _lookups;
        private readonly Dictionary<string, string> _linkTypes;
        private readonly Dictionary<Guid, (long Number, string Title)> _entries;
        private readonly Dictionary<Guid, string> _files;
        private readonly Dictionary<Guid, JsonObject> _changes;
        private readonly Dictionary<Guid, List<VersionMove>> _moves;

        internal Named(
            Dictionary<Guid, RecordRow> records,
            Dictionary<Guid, string> systemNames,
            Dictionary<Guid, AuditAccountRefResponse> accounts,
            Dictionary<Guid, string> templates,
            Dictionary<Guid, (string Category, string Code, string Label)> lookups,
            Dictionary<string, string> linkTypes,
            Dictionary<Guid, (long Number, string Title)> entries,
            Dictionary<Guid, string> files,
            Dictionary<Guid, JsonObject> changes,
            Dictionary<Guid, List<VersionMove>> moves)
        {
            _records = records;
            _systemNames = systemNames;
            _accounts = accounts;
            _templates = templates;
            _lookups = lookups;
            _linkTypes = linkTypes;
            _entries = entries;
            _files = files;
            _changes = changes;
            _moves = moves;
        }

        internal Dictionary<(Guid, int), Dictionary<string, FieldLabel>> Definitions { get; set; } = [];

        /// <summary>The records the page names, as they are now.</summary>
        public IReadOnlyList<AuditRecordRefResponse> Records =>
            [.. _records.Values.Select(r => new AuditRecordRefResponse(r.Id, r.Kind, r.Name, r.SystemId, r.SystemId is { } s ? _systemNames.GetValueOrDefault(s) : null, r.IsArchived))];

        /// <summary>The accounts the page names, as they are now.</summary>
        public IReadOnlyList<AuditAccountRefResponse> Accounts => [.. _accounts.Values];

        /// <summary>An event, described.</summary>
        public AuditSaveEventResponse Event(AuditEventEntity e, HistoryKind? kind = null)
        {
            var changes = _changes[e.Id];
            var inForce = VersionOf(e);
            var template = RecordTypes.Contains(e.EntityType) && inForce is not null
                ? new AuditTemplateResponse(inForce.TemplateId, _templates.GetValueOrDefault(inForce.TemplateId, "A template"), inForce.Version, inForce.From)
                : null;
            return new AuditSaveEventResponse(e.Id, e.EntityType, e.EntityId, e.RecordId, e.Action, AuditAreas.Of(e.EntityType, e.Action), What(e), changes, Fields(e, changes, inForce), template, kind);
        }

        /// <summary>The template version in force when <paramref name="e"/> was saved, for a record's own event or a secret's.</summary>
        public InForce? VersionOf(AuditEventEntity e)
        {
            if (e.RecordId is not { } recordId || !_records.TryGetValue(recordId, out var record))
            {
                return null;
            }

            var moves = _moves.GetValueOrDefault(recordId) ?? [];
            var templateId = moves.Select(m => m.TemplateId).OfType<Guid>().FirstOrDefault(record.TemplateId);
            if (e.Action == AuditAction.UpgradeTemplate && RecordTypes.Contains(e.EntityType) && moves.FirstOrDefault(m => m.At == e.At) is { New: { } upgraded } move)
            {
                return new InForce(templateId, upgraded, move.Old);
            }

            if (moves.LastOrDefault(m => m.At <= e.At && m.New is not null) is { New: { } was })
            {
                return new InForce(templateId, was, null);
            }

            return moves.FirstOrDefault(m => m.At > e.At && m.Old is not null) is { Old: { } before }
                ? new InForce(templateId, before, null)
                : new InForce(templateId, record.TemplateVersion, null);
        }

        /// <summary>The name of what an event changed.</summary>
        public string What(AuditEventEntity e)
        {
            var changes = _changes[e.Id];
            var record = e.RecordId is { } id ? _records.GetValueOrDefault(id) : null;
            switch (e.EntityType)
            {
                case AuditEntityTypes.System or AuditEntityTypes.Component:
                    return record?.Name ?? Text(changes, "name") ?? (e.EntityType == AuditEntityTypes.System ? "A system" : "A component");
                case AuditEntityTypes.KnowledgeEntry:
                {
                    var found = Guid.TryParse(e.EntityId, out var entryId) && _entries.TryGetValue(entryId, out var entry) ? entry : ((long Number, string Title)?)null;
                    var number = found?.Number ?? (Value(changes, "number") is JsonValue n && n.TryGetValue<long>(out var recorded) ? recorded : (long?)null);
                    var title = found?.Title ?? Text(changes, "title");
                    return number is { } kb ? $"{KnowledgeEntryService.FormatNumber(kb)} {title}".TrimEnd() : title ?? "A knowledge entry";
                }

                case AuditEntityTypes.Attachment:
                    return (Guid.TryParse(e.EntityId, out var fileId) ? _files.GetValueOrDefault(fileId) : null) ?? Text(changes, "fileName") ?? "A file";
                case AuditEntityTypes.Link:
                {
                    var from = Guid.TryParse(Text(changes, "fromRecordId"), out var f) ? _records.GetValueOrDefault(f)?.Name : null;
                    var to = Guid.TryParse(Text(changes, "toRecordId"), out var t) ? _records.GetValueOrDefault(t)?.Name : null;
                    var type = Text(changes, "linkTypeCode") is { } code ? _linkTypes.GetValueOrDefault(code, code) : "links to";
                    return $"{from ?? "A record"} {type.ToLowerInvariant()} {to ?? "a record"}";
                }

                case AuditEntityTypes.SecretValue:
                    return SecretName(e, changes, record) ?? "A secret";
                case AuditEntityTypes.Review or AuditEntityTypes.ReminderAcknowledgement:
                    return record?.Name ?? "A record";
                case AuditEntityTypes.Template or AuditEntityTypes.TemplateDraft:
                    return TemplateName(e.EntityId) ?? Text(changes, "name") ?? "A template";
                case AuditEntityTypes.TemplateVersion:
                    return $"{TemplateName(e.EntityId) ?? "A template"} v{e.EntityId.Split('/').ElementAtOrDefault(1)}";
                case AuditEntityTypes.LookupValue:
                {
                    var (category, code, label) = Guid.TryParse(e.EntityId, out var lookupId) && _lookups.TryGetValue(lookupId, out var value)
                        ? value
                        : (Text(changes, "category") ?? string.Empty, Text(changes, "code") ?? string.Empty, Text(changes, "label") ?? Text(changes, "code") ?? "A value");
                    return $"{AuditWords.CategoryNames.GetValueOrDefault(category, category)}: {label}".TrimStart(':', ' ');
                }

                case AuditEntityTypes.Setting:
                    return AuditWords.SettingNames.GetValueOrDefault(e.EntityId, e.EntityId);
                case AuditEntityTypes.User or AuditEntityTypes.UserRole:
                    return Guid.TryParse(e.EntityId.Split('/')[0], out var accountId) && _accounts.TryGetValue(accountId, out var account)
                        ? account.DisplayName
                        : Text(changes, "displayName") ?? Text(changes, "userName") ?? "An account";
                case AuditEntityTypes.SignIn:
                    return Text(changes, "typed") is { } typed && Value(changes, "length") is JsonValue length && length.TryGetValue<int>(out var characters)
                        ? AuditWords.Typed(typed, characters)
                        : Text(changes, "email") ?? "No account";
                case AuditEntityTypes.BulkExport:
                    return "Every system";
                case AuditEntityTypes.AuditLog:
                    return e.Action == AuditAction.Prune ? "Sign-in activity" : "The audit log";
                default:
                    return e.EntityId;
            }
        }

        private string? TemplateName(string entityId) => Guid.TryParse(entityId.Split('/')[0], out var id) ? _templates.GetValueOrDefault(id) : null;

        /// <summary>A secret's name: what a reveal recorded, else its description in the record now.</summary>
        private static string? SecretName(AuditEventEntity e, JsonObject changes, RecordRow? record)
        {
            if (Text(changes, "name") is { } recorded)
            {
                return recorded;
            }

            if (record is null || Text(changes, "fieldKey") is not { } key || Text(changes, "itemId") is not { } itemId)
            {
                return null;
            }

            var value = RecordDocument.FromJson(record.Document).Values[key];
            var items = value is JsonArray list ? list.OfType<JsonObject>() : value is JsonObject single ? [single] : [];
            return items.FirstOrDefault(i => string.Equals(Text(i, "id"), itemId, StringComparison.OrdinalIgnoreCase)) is { } item ? Text(item, "name") : null;
        }

        /// <summary>The fields a record's event (or a secret's) names, labelled, in the record's order.</summary>
        private IReadOnlyList<AuditFieldResponse> Fields(AuditEventEntity e, JsonObject changes, InForce? inForce)
        {
            List<string> keys;
            if (RecordTypes.Contains(e.EntityType))
            {
                keys = (changes["document"]?["values"] as JsonObject)?.Select(v => v.Key).ToList() ?? [];
            }
            else if (e.EntityType == AuditEntityTypes.SecretValue && Text(changes, "fieldKey") is { } fieldKey)
            {
                keys = [fieldKey];
            }
            else
            {
                return [];
            }

            if (keys.Count == 0)
            {
                return [];
            }

            var after = inForce is null ? null : Definitions.GetValueOrDefault((inForce.TemplateId, inForce.Version));
            var before = inForce?.From is { } from ? Definitions.GetValueOrDefault((inForce.TemplateId, from)) : null;
            var own = OwnFields(e, changes);
            return keys
                .Select(key =>
                {
                    var label = after?.GetValueOrDefault(key) ?? before?.GetValueOrDefault(key) ?? own.GetValueOrDefault(key);
                    return (Order: label?.Order ?? int.MaxValue, Field: new AuditFieldResponse(
                        key,
                        label?.Label ?? key,
                        label?.Section,
                        label?.Type ?? "unknown",
                        label?.Settings,
                        before?.ContainsKey(key) ?? false,
                        after?.ContainsKey(key) ?? false));
                })
                .OrderBy(x => x.Order)
                .ThenBy(x => x.Field.Label, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Field)
                .ToList();
        }

        /// <summary>The record's own fields: those the event's document recorded, then those the record has now.</summary>
        private Dictionary<string, FieldLabel> OwnFields(AuditEventEntity e, JsonObject changes)
        {
            var own = new Dictionary<string, FieldLabel>(StringComparer.Ordinal);
            var sections = new Dictionary<string, string>(StringComparer.Ordinal);
            var definitions = new List<FieldDefinition>();
            void Add(JsonNode? fields, JsonNode? extraSections)
            {
                try
                {
                    definitions.AddRange(fields?.Deserialize<List<FieldDefinition>>(VitalsJson.Options) ?? []);
                    foreach (var section in extraSections?.Deserialize<List<SectionDefinition>>(VitalsJson.Options) ?? [])
                    {
                        sections.TryAdd(section.Key, section.Title);
                    }
                }
                catch (JsonException)
                {
                    // Said by its key.
                }
            }

            var document = changes["document"] as JsonObject;
            Add(document?["extraFields"]?["new"], document?["extraSections"]?["new"]);
            Add(document?["extraFields"]?["old"], document?["extraSections"]?["old"]);
            if (e.RecordId is { } id && _records.TryGetValue(id, out var record))
            {
                var now = RecordDocument.FromJson(record.Document);
                definitions.AddRange(now.ExtraFields.Where(f => f is not null));
                foreach (var section in now.ExtraSections.Where(s => s is not null))
                {
                    sections.TryAdd(section.Key, section.Title);
                }
            }

            foreach (var field in definitions.Where(f => f?.Key is not null))
            {
                own.TryAdd(field.Key, new FieldLabel(field.Label, sections.GetValueOrDefault(field.Section) ?? CoreSection(field.Section), field.Type, field.Settings, int.MaxValue - 1));
            }

            return own;
        }

        private static string? CoreSection(string key) => CoreFields.CreateSections().FirstOrDefault(s => s.Key == key)?.Title;
    }
}
~~~~

Create `src/Vitals.Api/Audit/AuditSaves.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Audit;

/// <summary>
/// Audit events grouped by save, newest first, a page at a time (sub-project 7). One SaveChanges writes its events at one
/// moment by one person, so a save is the events with the same time and the same author. Identity saves an account and
/// then its roles: a save of roles only, by the same person within a few seconds of the account's save, joins it. A page
/// ends between saves, never inside one, and a moment two saves share stays on one page; the next page starts before the
/// oldest event shown.
/// </summary>
public static class AuditSaves
{
    public const int DefaultTake = 15;

    public const int MaxTake = 100;

    /// <summary>How long after an account's save its roles' save still joins it.</summary>
    public static readonly TimeSpan RolesJoinWithin = TimeSpan.FromSeconds(10);

    /// <summary>A page of saves, each its events (the account's or the record's own first), and where the next page starts.</summary>
    public static async Task<(List<List<AuditEventEntity>> Saves, DateTime? Next)> PageAsync(IQueryable<AuditEventEntity> events, DateTime? before, int take, CancellationToken cancellationToken)
    {
        var scoped = before is { } start ? events.Where(e => e.At < start) : events;
        var keys = await scoped
            .GroupBy(e => new { e.At, e.UserId, e.UserName })
            .Select(g => g.Key)
            .OrderByDescending(k => k.At)
            .Take(take + 1)
            .ToListAsync(cancellationToken);
        if (keys.Count == 0)
        {
            return ([], null);
        }

        // Two saves at the same moment (two people) stay on the same page.
        if (keys.Count > take && keys[take].At == keys[take - 1].At)
        {
            var edge = keys[take - 1].At;
            var shared = await scoped.Where(e => e.At == edge).GroupBy(e => new { e.At, e.UserId, e.UserName }).Select(g => g.Key).ToListAsync(cancellationToken);
            keys = [.. keys.Where(k => k.At > edge), .. shared];
        }

        var oldest = keys.Min(k => k.At);
        var newest = keys.Max(k => k.At);
        var wanted = keys.Select(k => (k.At, k.UserId, k.UserName)).ToHashSet();
        var loaded = (await scoped.Where(e => e.At >= oldest && e.At <= newest).AsNoTracking().ToListAsync(cancellationToken))
            .Where(e => wanted.Contains((e.At, e.UserId, e.UserName)))
            .GroupBy(e => (e.At, e.UserId, e.UserName))
            .OrderByDescending(g => g.Key.At)
            .ThenBy(g => g.Key.UserName, StringComparer.Ordinal)
            .Select(g => g.OrderBy(Primary).ThenBy(e => e.Id).ToList())
            .ToList();

        var saves = new List<List<AuditEventEntity>>();
        foreach (var save in loaded)
        {
            if (saves.Count > 0 && JoinsRoles(saves[^1], save))
            {
                saves[^1] = [.. save, .. saves[^1]];
                continue;
            }

            saves.Add(save);
        }

        // Cut after `take` saves, keeping a shared moment whole.
        var kept = saves.Count;
        if (saves.Count > take)
        {
            kept = take;
            while (kept < saves.Count && saves[kept].Min(e => e.At) == saves[kept - 1].Min(e => e.At))
            {
                kept++;
            }
        }

        var page = saves.Take(kept).ToList();
        var last = page.Min(s => s.Min(e => e.At));
        var more = kept < saves.Count || await scoped.AnyAsync(e => e.At < last, cancellationToken);
        return (page, more ? last : null);
    }

    /// <summary>How many saves match: distinct moments and authors.</summary>
    public static Task<int> CountAsync(IQueryable<AuditEventEntity> events, CancellationToken cancellationToken) =>
        events.Select(e => new { e.At, e.UserId, e.UserName }).Distinct().CountAsync(cancellationToken);

    /// <summary>A save of an account's roles only, just after a save of the same account by the same person.</summary>
    private static bool JoinsRoles(List<AuditEventEntity> roles, List<AuditEventEntity> account) =>
        roles.All(e => e.EntityType == AuditEntityTypes.UserRole)
        && account.FirstOrDefault(e => e.EntityType == AuditEntityTypes.User) is { } user
        && roles[0].UserId == user.UserId && roles[0].UserName == user.UserName
        && roles.All(e => e.EntityId.StartsWith($"{user.EntityId}/", StringComparison.Ordinal))
        && roles[0].At - user.At < RolesJoinWithin;

    /// <summary>The event that speaks for a save comes first: the record's, the account's, the template's.</summary>
    private static int Primary(AuditEventEntity e) => e.EntityType switch
    {
        AuditEntityTypes.System or AuditEntityTypes.Component or AuditEntityTypes.User or AuditEntityTypes.Template => 0,
        _ => 1,
    };
}
~~~~

Create `src/Vitals.Api/Audit/AuditWords.cs`:

~~~~csharp
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;

namespace Vitals.Api.Audit;

/// <summary>The words the audit log's CSV and its names use, as the screens say them (the audit history spec, 3.2).</summary>
public static class AuditWords
{
    /// <summary>Each setting by the name its page gives it.</summary>
    public static IReadOnlyDictionary<string, string> SettingNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [SettingsService.OrganizationNameKey] = "Organization name",
        [SettingsService.DefaultReviewCycleDaysKey] = "Default review cycle",
        [SettingsService.PublicAddressKey] = "Public address",
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [ExportThemeService.ThemeKey] = "Export theme",
        [ReminderSettingsService.SettingsKey] = "Reminder settings",
        [ReminderSettingsService.PasswordKey] = "Reminder settings",
        [SignInSettingsService.SettingsKey] = "Sign-in settings",
        [SignInSettingsService.SecretKey] = "Sign-in settings",
    };

    /// <summary>Each lookup list by its name on the Lookups page.</summary>
    public static IReadOnlyDictionary<string, string> CategoryNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [LookupCategories.SystemType] = "System types",
        [LookupCategories.SystemClass] = "System classes",
        [LookupCategories.Environment] = "Environments",
        [LookupCategories.LinkType] = "Link types",
    };

    /// <summary>The Area filter's names.</summary>
    public static string Area(AuditArea area) => area switch
    {
        AuditArea.Records => "Records",
        AuditArea.Templates => "Templates",
        AuditArea.Users => "Users and roles",
        AuditArea.Lookups => "Lookups",
        AuditArea.Settings => "Settings",
        AuditArea.SignIn => "Sign-in",
        _ => "Exports",
    };

    /// <summary>What an event did, in a word or two.</summary>
    public static string Action(AuditAction action) => action switch
    {
        AuditAction.Create => "Created",
        AuditAction.Update => "Changed",
        AuditAction.Delete => "Deleted",
        AuditAction.Reveal => "Viewed a secret",
        AuditAction.Review => "Marked reviewed",
        AuditAction.UpgradeTemplate => "Upgraded the template",
        AuditAction.Archive => "Archived",
        AuditAction.Restore => "Restored",
        AuditAction.PasswordReset => "Reset a password",
        AuditAction.Export => "Exported",
        AuditAction.Publish => "Published",
        AuditAction.Link => "Linked to Microsoft",
        AuditAction.Unlink => "Unlinked from Microsoft",
        AuditAction.SignIn => "Signed in",
        AuditAction.SignInRefused => "Sign-in refused",
        AuditAction.SignOut => "Signed out",
        AuditAction.WrongPassword => "Wrong password",
        AuditAction.Lockout => "Locked out",
        _ => "Removed old sign-in activity",
    };

    /// <summary>A user name nobody has, as both logs show it: "js•••• (6 characters)".</summary>
    public static string Typed(string kept, int length) => $"{Vitals.Api.Auth.SignInLog.Masked(kept, length)} ({length} {(length == 1 ? "character" : "characters")})";
}
~~~~

In `src/Vitals.Api/Contracts/AuditContracts.cs`, replace:

~~~~csharp
}

~~~~

with:

~~~~csharp
}

/// <summary>
/// One save (sub-project 7): the events one SaveChanges wrote, by one person at one moment, which both logs show as one
/// entry. An account's save and its roles' save (Identity writes them one after the other) are one save.
/// </summary>
/// <param name="UserId">Who made it: the account, or null when VITALS acted on its own or nobody was signed in.</param>
/// <param name="UserName">Their name as it was recorded.</param>
public sealed record AuditSaveResponse(DateTime At, Guid? UserId, string UserName, IReadOnlyList<AuditSaveEventResponse> Events);

/// <summary>
/// One event of a save, with what it was about by name and the labels of the fields it changed.
/// </summary>
/// <param name="Area">Where the Audit log files it.</param>
/// <param name="What">The name of what changed, as it is now when it still exists: a record's name, a knowledge entry's number and title, a file's name, a template's name, an account's name, a lookup value, a setting.</param>
/// <param name="Changes">The event's changes, as <c>GET audit</c> returns them.</param>
/// <param name="Fields">The template fields (and record-only fields) the event names, in the record's order, labelled from the template version in force when it was saved.</param>
/// <param name="Template">For a system's or component's own event: the template version in force (and the one before, for a template upgrade).</param>
/// <param name="Kind">In a record's history: what it is about there.</param>
public sealed record AuditSaveEventResponse(
    Guid Id,
    string EntityType,
    string EntityId,
    Guid? RecordId,
    AuditAction Action,
    AuditArea Area,
    string What,
    JsonObject Changes,
    IReadOnlyList<AuditFieldResponse> Fields,
    AuditTemplateResponse? Template,
    HistoryKind? Kind);

/// <summary>A field an event changed, by its label in the template version in force (or the record's own field), falling back to its key.</summary>
/// <param name="Section">The title of its section.</param>
/// <param name="Type">Its field type (<c>GET field-types</c>), with its settings: a list's item type, a table's columns.</param>
/// <param name="InBefore">For a template upgrade: the version before has it.</param>
/// <param name="InAfter">For a template upgrade: the version after has it.</param>
public sealed record AuditFieldResponse(string Key, string Label, string? Section, string Type, JsonObject? Settings, bool InBefore, bool InAfter);

/// <param name="FromVersion">For a template upgrade, the version it moved from.</param>
public sealed record AuditTemplateResponse(Guid Id, string Name, int Version, int? FromVersion);

/// <summary>A system or component a page of saves names, as it is now.</summary>
public sealed record AuditRecordRefResponse(Guid Id, RecordKind Kind, string Name, Guid? SystemId, string? SystemName, bool IsArchived);

/// <summary>An account a page of saves names, as it is now: its name, user name and highest role.</summary>
public sealed record AuditAccountRefResponse(Guid Id, string DisplayName, string UserName, string? Email, string? Role, bool IsActive);

/// <summary>
/// A page of saves, newest first (sub-project 7): the Audit log's (<c>GET audit/saves</c>) and a record's history's.
/// </summary>
/// <param name="Matching">Saves that match the filters.</param>
/// <param name="Events">Events that match the filters: about the CSV's rows.</param>
/// <param name="Total">Saves in the whole log, whatever the filters.</param>
/// <param name="FirstAt">When the oldest event in the log was saved.</param>
/// <param name="Next">Ask with <c>before</c> set to this for the next page; null on the last.</param>
public sealed record AuditSavesResponse(
    IReadOnlyList<AuditSaveResponse> Saves,
    int Matching,
    int Events,
    int Total,
    DateTime? FirstAt,
    DateTime? Next,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Audit;
~~~~

with:

~~~~csharp
using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data;
using Vitals.Data.Audit;
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
/// <summary>
/// The audit log (spec 4.8, 5), newest first: a record's history for every reader, and the whole log, filtered, for
/// administrators. The history view arrives with sub-project 6.
/// </summary>
~~~~

with:

~~~~csharp
/// <summary>
/// The audit log (spec 4.8, 5; the audit history spec, 3.5), newest first: a record's own events for every reader, and
/// the whole log for administrators, as events or grouped by save, filtered by area, action, person, dates and text.
/// </summary>
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
    public const string SearchAuditName = "SearchAudit";

~~~~

with:

~~~~csharp
    public const string SearchAuditName = "SearchAudit";
    public const string ListAuditSavesName = "ListAuditSaves";

    /// <summary>What the Audit log's own filters are, for the endpoints that take them.</summary>
    public const string FiltersDescription =
        " Filters: area (records, templates, users, lookups, settings, signIn, exports), action (one or more, repeated or comma-separated), userId (who acted), "
        + "who (automatic: VITALS on its own; noAccount: a user name nobody has, or a Microsoft sign-in that matched no account), "
        + "q (the name of what changed: a record, template, account (name, user name or email), lookup value or setting; and the email or user name in sign-in activity), "
        + "from (inclusive) and to (exclusive), in UTC.";

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    AuditService audit,
                    CancellationToken cancellationToken,
~~~~

with:

~~~~csharp
                    AuditService audit,
                    VitalsDbContext db,
                    CancellationToken cancellationToken,
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    DateTime? from = null,
                    DateTime? to = null) =>
                ApiResults.Ok(
                    await audit.SearchAsync(new AuditQuery(page, pageSize, entityType, entityId, recordId, userId, action, from, to), cancellationToken),
                    AuditEventResponse.Page))
            .WithTags("Audit")
~~~~

with:

~~~~csharp
                    DateTime? from = null,
                    DateTime? to = null,
                    string? area = null,
                    string? who = null,
                    string? q = null) =>
                {
                    var filter = AuditLogFilter.Parse(area, null, null, who, q, null, null);
                    if (!filter.IsOk)
                    {
                        return ApiResults.Problem(filter);
                    }

                    return ApiResults.Ok(
                        await audit.SearchAsync(new AuditQuery(page, pageSize, entityType, entityId, recordId, userId, action, from, to), events => filter.Value.ApplyAsync(events, db, cancellationToken), cancellationToken),
                        AuditEventResponse.Page);
                })
            .WithTags("Audit")
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, TemplateDraft, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport, ReminderAcknowledgement, SignIn), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export, publish, link, unlink, signIn, signInRefused), from (inclusive) and to (exclusive), in UTC.");

        return api;
    }
}
~~~~

with:

~~~~csharp
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, TemplateDraft, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport, ReminderAcknowledgement, SignIn, AuditLog), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export, publish, link, unlink, signIn, signInRefused, signOut, wrongPassword, lockout, prune), from (inclusive) and to (exclusive), in UTC; and the Audit log's area, who and q.");

        api.MapGet("/audit/saves", async (
                    AuditLog log,
                    CancellationToken cancellationToken,
                    string? area = null,
                    [FromQuery] string[]? action = null,
                    Guid? userId = null,
                    string? who = null,
                    string? q = null,
                    DateTime? from = null,
                    DateTime? to = null,
                    DateTime? before = null,
                    int take = AuditSaves.DefaultTake) =>
                {
                    var filter = AuditLogFilter.Parse(area, action, userId, who, q, from, to);
                    return filter.IsOk
                        ? ApiResults.Ok(await log.SavesAsync(filter.Value, Utc(before), take, cancellationToken))
                        : ApiResults.Problem(filter);
                })
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<AuditSavesResponse>()
            .ProducesValidationProblem()
            .WithName(ListAuditSavesName)
            .WithDescription(ChangesDescription + FiltersDescription)
            .WithSummary("The Audit log: every audited event grouped by save (one person, one moment), newest first, a page at a time (take, at most 100; before: the page's next), with what each was about by name and the fields it changed by their labels from the template version in force.");

        return api;
    }

    /// <summary>A time from the query as UTC: one without a zone is read as UTC.</summary>
    private static DateTime? Utc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
    };
}
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
    /// <summary>
    /// The audit log's <c>action</c> and <c>entityType</c> filters list the names they accept. They stay strings in the
    /// handler, so a wrong name still gets a 400 that says what to use.
    /// </summary>
    private static void ListAuditFilters(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        if (metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName != AuditEndpoints.SearchAuditName || operation.Parameters is null)
        {
~~~~

with:

~~~~csharp
    /// <summary>
    /// The audit log's filters list the names they accept: <c>action</c> and <c>entityType</c> on <c>GET audit</c>, and the
    /// Audit log's <c>area</c>, <c>who</c> and <c>action</c> (one or more) on the endpoints that take them. They stay
    /// strings in the handlers, so a wrong name still gets a 400 that says what to use.
    /// </summary>
    private static void ListAuditFilters(OpenApiOperation operation, IEnumerable<object> metadata)
    {
        var endpoint = metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName;
        if (endpoint is not (AuditEndpoints.SearchAuditName or AuditEndpoints.ListAuditSavesName) || operation.Parameters is null)
        {
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
                "entityType" => AuditService.EntityTypes,
                _ => null,
            };
            if (names is not null)
            {
                parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            }
        }
~~~~

with:

~~~~csharp
                "entityType" => AuditService.EntityTypes,
                "area" => Enum.GetNames<AuditArea>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                "who" => Enum.GetNames<Audit.AuditWho>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                _ => null,
            };
            if (names is null)
            {
                continue;
            }

            var list = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            parameter.Schema = parameter.Name == "action" && endpoint != AuditEndpoints.SearchAuditName
                ? new OpenApiSchema { Type = JsonSchemaType.Array, Items = list }
                : list;
        }
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
using Vitals.Api.Admin;
using Vitals.Api.Auth;
~~~~

with:

~~~~csharp
using Vitals.Api.Admin;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddScoped<SignInStatus>();
builder.Services.AddSingleton<ServerReadiness>();
~~~~

with:

~~~~csharp
builder.Services.AddScoped<SignInStatus>();
builder.Services.AddScoped<AuditNames>();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddSingleton<ServerReadiness>();
~~~~

Create `src/Vitals.Data/Audit/AuditAreas.cs`:

~~~~csharp
using System.Linq.Expressions;
using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>Where the Audit log files an event (the audit history spec, 3.2): its Area filter.</summary>
public enum AuditArea
{
    /// <summary>Systems and components and what hangs off them: knowledge, attachments, links, reviews, secrets, reminders acknowledged.</summary>
    Records,

    /// <summary>Templates, their versions and their drafts.</summary>
    Templates,

    /// <summary>Accounts and their roles, and their Microsoft links.</summary>
    Users,

    Lookups,

    Settings,

    /// <summary>Sign-in activity, and the daily clean-up that removes the old.</summary>
    SignIn,

    /// <summary>Records exported, bulk exports, and the audit log downloaded as CSV.</summary>
    Exports,
}

/// <summary>What an event in a record's history is about (the History tab's filter, the audit history spec, 3.1).</summary>
public enum HistoryKind
{
    /// <summary>The record itself: its fields, archiving, a template upgrade, its reminders acknowledged.</summary>
    Record,

    /// <summary>Its components (and theirs), archived ones too.</summary>
    Components,

    Knowledge,

    Attachments,

    /// <summary>Links from it and to it.</summary>
    Links,

    Reviews,

    /// <summary>Secret values set, cleared and viewed (never the values).</summary>
    Secrets,

    Exports,
}

/// <summary>The Audit log's areas, for one event and as a query's filter.</summary>
public static class AuditAreas
{
    private static readonly HashSet<string> RecordTypes =
    [
        AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.KnowledgeEntry, AuditEntityTypes.Review, AuditEntityTypes.Link,
        AuditEntityTypes.Attachment, AuditEntityTypes.SecretValue, AuditEntityTypes.ReminderAcknowledgement,
    ];

    /// <summary>The area of an event.</summary>
    public static AuditArea Of(string entityType, AuditAction action)
    {
        if (AuditActions.IsSignInAction(action) || action == AuditAction.Prune)
        {
            return AuditArea.SignIn;
        }

        if (action == AuditAction.Export || entityType == AuditEntityTypes.BulkExport)
        {
            return AuditArea.Exports;
        }

        return entityType switch
        {
            AuditEntityTypes.Template or AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft => AuditArea.Templates,
            AuditEntityTypes.User or AuditEntityTypes.UserRole => AuditArea.Users,
            AuditEntityTypes.LookupValue => AuditArea.Lookups,
            AuditEntityTypes.Setting => AuditArea.Settings,
            _ when RecordTypes.Contains(entityType) => AuditArea.Records,
            _ => AuditArea.Settings,
        };
    }

    /// <summary>The events of an area, as a query can use it: <see cref="Of"/>, said in SQL.</summary>
    public static Expression<Func<AuditEventEntity, bool>> Filter(AuditArea area) => area switch
    {
        AuditArea.SignIn => e => e.Action == AuditAction.SignIn || e.Action == AuditAction.SignOut || e.Action == AuditAction.WrongPassword
            || e.Action == AuditAction.Lockout || e.Action == AuditAction.SignInRefused || e.Action == AuditAction.Prune,
        AuditArea.Exports => e => e.Action == AuditAction.Export || e.EntityType == AuditEntityTypes.BulkExport,
        AuditArea.Records => e => e.Action != AuditAction.Export
            && (e.EntityType == AuditEntityTypes.System || e.EntityType == AuditEntityTypes.Component || e.EntityType == AuditEntityTypes.KnowledgeEntry
                || e.EntityType == AuditEntityTypes.Review || e.EntityType == AuditEntityTypes.Link || e.EntityType == AuditEntityTypes.Attachment
                || e.EntityType == AuditEntityTypes.SecretValue || e.EntityType == AuditEntityTypes.ReminderAcknowledgement),
        AuditArea.Templates => e => e.EntityType == AuditEntityTypes.Template || e.EntityType == AuditEntityTypes.TemplateVersion || e.EntityType == AuditEntityTypes.TemplateDraft,
        AuditArea.Users => e => (e.EntityType == AuditEntityTypes.User || e.EntityType == AuditEntityTypes.UserRole)
            && e.Action != AuditAction.SignIn && e.Action != AuditAction.SignOut && e.Action != AuditAction.WrongPassword
            && e.Action != AuditAction.Lockout && e.Action != AuditAction.SignInRefused,
        AuditArea.Lookups => e => e.EntityType == AuditEntityTypes.LookupValue,
        _ => e => e.EntityType == AuditEntityTypes.Setting,
    };
}
~~~~

In `src/Vitals.Data/Audit/AuditService.cs`, replace:

~~~~csharp
/// <summary>
/// Reads the audit log (spec 4.8): a record's history, and the whole log filtered, newest first and one page at a time.
/// Events are kept for good: there is no retention period yet.
/// </summary>
~~~~

with:

~~~~csharp
/// <summary>
/// Reads the audit log (spec 4.8): a record's own events, and the whole log filtered, newest first and one page at a
/// time. Changes are kept for good; sign-in activity only for the period Settings keeps it (sub-project 7).
/// </summary>
~~~~

In `src/Vitals.Data/Audit/AuditService.cs`, replace:

~~~~csharp
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole, AuditEntityTypes.BulkExport, AuditEntityTypes.ReminderAcknowledgement, AuditEntityTypes.SignIn,
    ];
~~~~

with:

~~~~csharp
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole, AuditEntityTypes.BulkExport, AuditEntityTypes.ReminderAcknowledgement, AuditEntityTypes.SignIn, AuditEntityTypes.AuditLog,
    ];
~~~~

In `src/Vitals.Data/Audit/AuditService.cs`, replace:

~~~~csharp
    /// <summary>The events that match every filter in <paramref name="query"/>, newest first.</summary>
    public async Task<OperationResult<PagedResult<AuditEventDetails>>> SearchAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
~~~~

with:

~~~~csharp
    /// <summary>The events that match every filter in <paramref name="query"/>, newest first.</summary>
    public Task<OperationResult<PagedResult<AuditEventDetails>>> SearchAsync(AuditQuery query, CancellationToken cancellationToken = default) =>
        SearchAsync(query, null, cancellationToken);

    /// <summary>
    /// The events that match every filter in <paramref name="query"/> and <paramref name="refine"/> (the Audit log's own
    /// filters, sub-project 7), newest first.
    /// </summary>
    public async Task<OperationResult<PagedResult<AuditEventDetails>>> SearchAsync(
        AuditQuery query,
        Func<IQueryable<AuditEventEntity>, Task<IQueryable<AuditEventEntity>>>? refine,
        CancellationToken cancellationToken = default)
    {
~~~~

In `src/Vitals.Data/Audit/AuditService.cs`, replace:

~~~~csharp

        var total = await events.CountAsync(cancellationToken);
~~~~

with:

~~~~csharp

        if (refine is not null)
        {
            events = await refine(events);
        }

        var total = await events.CountAsync(cancellationToken);
~~~~

In `src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs`, replace:

~~~~csharp
        builder.HasIndex(a => new { a.UserId, a.RecordId, a.At, a.Action });
    }
~~~~

with:

~~~~csharp
        builder.HasIndex(a => new { a.UserId, a.RecordId, a.At, a.Action });

        // The Audit log (sub-project 7), newest first: by action (sign-in activity, its daily clean-up, the overview's
        // counts), by person, and by kind of thing (the Area filter).
        builder.HasIndex(a => new { a.Action, a.At });
        builder.HasIndex(a => new { a.UserId, a.At });
        builder.HasIndex(a => new { a.EntityType, a.At });
    }
~~~~

- [ ] **Step 4: The migration, for both providers**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Error\(" | sort -u
dotnet tool run dotnet-ef migrations add AuditHistory --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations 2>&1 | tail -1
dotnet tool run dotnet-ef migrations add AuditHistory --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations 2>&1 | tail -1
grep -c "CreateIndex" src/Vitals.Data.Sqlite/Migrations/*_AuditHistory.cs src/Vitals.Data.SqlServer/Migrations/*_AuditHistory.cs | sed -E "s/[0-9]{14}_//" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
Done. To undo this action, use 'ef migrations remove'
Done. To undo this action, use 'ef migrations remove'
src/Vitals.Data.SqlServer/Migrations/AuditHistory.cs:3
src/Vitals.Data.Sqlite/Migrations/AuditHistory.cs:3
~~~~

- [ ] **Step 5: Run the tests and see them pass**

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
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   989, Skipped:     0, Total:   989
Passed!  - Failed:     0, Passed:  1047, Skipped:     0, Total:  1047
~~~~

- [ ] **Step 6: Regenerate the client's types and run its tests**

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests ")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1074 passed (1074)
~~~~

- [ ] **Step 7: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Audit/AuditLog.cs src/Vitals.Api/Audit/AuditLogFilter.cs src/Vitals.Api/Audit/AuditNames.cs src/Vitals.Api/Audit/AuditSaves.cs
git add src/Vitals.Api/Audit/AuditWords.cs src/Vitals.Api/Contracts/AuditContracts.cs src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Api/Http/OpenApiSetup.cs src/Vitals.Api/Program.cs
git add src/Vitals.Data.SqlServer/Migrations src/Vitals.Data.Sqlite/Migrations src/Vitals.Data/Audit/AuditAreas.cs src/Vitals.Data/Audit/AuditService.cs src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs
git add tests/Vitals.Api.Tests/AuditLogTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs
git commit -q -F - <<'EOF'
feat(api): the audit log grouped by save, with area, action, person and text filters

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: A record's history

Decision 180. `GET records/{id}/history` (everyone who can read the record): its events and those of everything under it, each with its kind, counts by kind, the people, filters, a page at a time.

**Files:**
- Create: `src/Vitals.Api/Audit/RecordHistory.cs`
- Modify: `src/Vitals.Api/Contracts/AuditContracts.cs`, `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Api/Http/OpenApiSetup.cs`, `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/RecordHistoryTests.cs` (new), `BuildTimeDocumentTests.cs`, `EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("/api/v1/audit/saves", "get", "#/components/schemas/AuditSavesResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
~~~~

with:

~~~~csharp
    [InlineData("/api/v1/audit/saves", "get", "#/components/schemas/AuditSavesResponse")]
    [InlineData("/api/v1/records/{recordId}/history", "get", "#/components/schemas/RecordHistoryResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("/api/v1/audit/saves", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", new[] { "401", "403", "404" })]
~~~~

with:

~~~~csharp
    [InlineData("/api/v1/audit/saves", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/history", "get", new[] { "400", "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/attachments", "get", new[] { "401", "403", "404" })]
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
        Assert.Equal(new[] { "records", "templates", "users", "lookups", "settings", "signIn", "exports" }, QueryParameter("area")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }
~~~~

with:

~~~~csharp
        Assert.Equal(new[] { "records", "templates", "users", "lookups", "settings", "signIn", "exports" }, QueryParameter("area")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "record", "components", "knowledge", "attachments", "links", "reviews", "secrets", "exports" },
            QueryParameter("kind", "/api/v1/records/{recordId}/history")["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/records/{recordId:guid}/audit", Policies.CanRead },
        { "GET api/v1/audit", Policies.CanAdminister },
~~~~

with:

~~~~csharp
        { "GET api/v1/records/{recordId:guid}/audit", Policies.CanRead },
        { "GET api/v1/records/{recordId:guid}/history", Policies.CanRead },
        { "GET api/v1/audit", Policies.CanAdminister },
~~~~

Create `tests/Vitals.Api.Tests/RecordHistoryTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// A system's or component's history (the audit history spec, 3.1 and 3.5; choices 2 and 4): the record and everything
/// under it, grouped by save, with a kind for each, counts by kind, the people in it, and filters by kind, person and
/// dates; readable by everyone who can read the record.
/// </summary>
public class RecordHistoryTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static async Task<JsonObject> HistoryAsync(ApiSession session, Guid id, string query = "") =>
        (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{id}/history?{query}"))!;

    private static List<(string Kind, string Action, string EntityType)> Events(JsonObject history) =>
        [.. history["saves"]!.AsArray().SelectMany(s => s!["events"]!.AsArray()).Select(e => (e!["kind"]!.GetValue<string>(), e["action"]!.GetValue<string>(), e["entityType"]!.GetValue<string>()))];

    private static int Count(JsonObject history, string kind) =>
        history["kinds"]!.AsArray().Single(k => k!["kind"]!.GetValue<string>() == kind)!["saves"]!.GetValue<int>();

    /// <summary>
    /// Harbor HR with a component (archived later) and a knowledge entry on it, a file, a review, a secret set and
    /// revealed, an export, a link to another system and one from a third (removed again).
    /// </summary>
    private async Task<(ApiSession Editor, JsonObject Harbor, JsonObject Feed, JsonObject Erp)> HarborAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var request = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Harbor HR"));
        request["values"] = new JsonObject { ["apiKey"] = new JsonObject { ["name"] = "svc_harbor_sftp" } };
        request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" });
        var harbor = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", request)).JsonAsync();
        var feed = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{harbor.Id()}/components", new { templateId = templates.Component, name = "Payroll export feed" })).JsonAsync();
        var erp = await editor.CreateSystemAsync(templates.System, RecordApi.UniqueName("Riverton ERP"));
        var kiosk = await editor.CreateSystemAsync(templates.System, RecordApi.UniqueName("Timekeeping Kiosk"));

        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{feed.Id()}/knowledge-entries", new { title = "Payroll file rejected", solution = "<p>Resend.</p>" })).StatusCode);
        var file = new ByteArrayContent("diagram"u8.ToArray());
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsync($"/api/v1/records/{harbor.Id()}/attachments", new MultipartFormDataContent { { file, "file", "harbor-architecture.txt" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/reviews", new { note = "Checked." })).StatusCode);
        var secretUrl = $"/api/v1/records/{harbor.Id()}/secrets/apiKey/{harbor["values"]!["apiKey"]!["id"]!.GetValue<Guid>()}";
        Assert.True((await editor.Client.PutAsJsonAsync(secretUrl, new { value = "Never-Shown-81f2" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsync($"{secretUrl}/reveal", content: null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/export", new { format = "md" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/links", new { toRecordId = erp.Id(), linkTypeCode = "depends-on" })).StatusCode);
        var incoming = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{kiosk.Id()}/links", new { toRecordId = harbor.Id(), linkTypeCode = "depends-on" })).JsonAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.DeleteAsync($"/api/v1/links/{incoming.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.DeleteAsync($"/api/v1/components/{feed.Id()}")).StatusCode);
        return (editor, harbor, feed, erp);
    }

    [Fact]
    public async Task A_systems_history_has_everything_under_it_each_save_with_its_kind()
    {
        var (_, harbor, _, _) = await HarborAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var history = await HistoryAsync(reader, harbor.Id(), "take=100");

        var events = Events(history);
        Assert.Equal(
            [
                ("components", "archive", "Component"), ("links", "delete", "Link"), ("links", "create", "Link"), ("links", "create", "Link"),
                ("exports", "export", "System"), ("secrets", "reveal", "SecretValue"), ("secrets", "create", "SecretValue"),
            ],
            events.Take(7));
        Assert.Contains(("reviews", "review", "Review"), events);
        Assert.Contains(("record", "review", "System"), events);
        Assert.Contains(("attachments", "create", "Attachment"), events);
        Assert.Contains(("knowledge", "create", "KnowledgeEntry"), events);
        Assert.Contains(("components", "create", "Component"), events);
        Assert.Equal(("record", "create", "System"), events[^1]);
        Assert.Equal((harbor.Id(), "system", harbor["name"]!.GetValue<string>()), (history["recordId"]!.GetValue<Guid>(), history["kind"]!.GetValue<string>(), history["name"]!.GetValue<string>()));
        Assert.Equal((1, 1), (history["components"]!.GetValue<int>(), history["archivedComponents"]!.GetValue<int>()));
        Assert.Equal(history["total"]!.GetValue<int>(), history["matching"]!.GetValue<int>());
        Assert.Equal(
            [("record", 2), ("components", 2), ("knowledge", 1), ("attachments", 1), ("links", 3), ("reviews", 1), ("secrets", 2), ("exports", 1)],
            history["kinds"]!.AsArray().Select(k => (k!["kind"]!.GetValue<string>(), k["saves"]!.GetValue<int>())));
        Assert.DoesNotContain("Never-Shown-81f2", history.ToJsonString(), StringComparison.Ordinal);
        var reveal = history["saves"]!.AsArray().SelectMany(s => s!["events"]!.AsArray()).First(e => e!["action"]!.GetValue<string>() == "reveal")!;
        Assert.Equal(("svc_harbor_sftp", "API key"), (reveal["what"]!.GetValue<string>(), reveal["fields"]![0]!["label"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Kind_person_and_date_filters_narrow_it_and_show_more_pages_back()
    {
        var (editor, harbor, _, _) = await HarborAsync();
        var me = (await editor.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!;

        var links = await HistoryAsync(editor, harbor.Id(), "kind=links&kind=exports");
        var mine = await HistoryAsync(editor, harbor.Id(), $"userId={me.Id()}&kind=record,components&take=2");
        var older = await HistoryAsync(editor, harbor.Id(), $"userId={me.Id()}&kind=record,components&take=2&before={mine["next"]!.GetValue<DateTime>():O}");
        var future = await HistoryAsync(editor, harbor.Id(), $"from={DateTime.UtcNow.AddDays(1):O}");

        Assert.Equal(["links", "links", "links", "exports"], Events(links).Select(e => e.Kind));
        Assert.Equal(4, links["matching"]!.GetValue<int>());
        Assert.Equal(["components", "record"], Events(mine).Select(e => e.Kind));
        Assert.Equal(4, mine["matching"]!.GetValue<int>());
        Assert.Equal(2, older["saves"]!.AsArray().Count);
        Assert.Empty(future["saves"]!.AsArray());
        Assert.True(future["total"]!.GetValue<int>() > 0);
        var person = Assert.Single(links["people"]!.AsArray())!;
        Assert.Equal((me.Id(), me["displayName"]!.GetValue<string>(), me["userName"]!.GetValue<string>()), (person["userId"]!.GetValue<Guid>(), person["name"]!.GetValue<string>(), person["userName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_components_history_is_its_own_and_what_hangs_off_it()
    {
        var (editor, _, feed, _) = await HarborAsync();

        var history = await HistoryAsync(editor, feed.Id());

        Assert.Equal([("record", "archive", "Component"), ("knowledge", "create", "KnowledgeEntry"), ("record", "create", "Component")], Events(history));
        Assert.Equal(("component", 0), (history["kind"]!.GetValue<string>(), history["components"]!.GetValue<int>()));
    }

    [Fact]
    public async Task A_new_record_has_one_save_and_unknown_records_and_bad_filters_are_refused()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var fresh = await editor.CreateSystemAsync(templates.System);

        var history = await HistoryAsync(editor, fresh.Id());
        var missing = await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/history");
        var errors = await (await editor.Client.GetAsync($"/api/v1/records/{fresh.Id()}/history?kind=widgets&take=500")).ErrorsAsync();

        Assert.Equal((1, 1), (history["total"]!.GetValue<int>(), history["saves"]!.AsArray().Count));
        Assert.Null(history["next"]);
        Assert.Equal("This system or component does not exist.", await missing.ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(["kind", "take"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.Unauthorized, (await new ApiSession(factory).Client.GetAsync($"/api/v1/records/{fresh.Id()}/history")).StatusCode);
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~RecordHistoryTests|FullyQualifiedName~BuildTimeDocumentTests|FullyQualifiedName~EndpointProtectionTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
Failed!  - Failed:     8, Passed:   269, Skipped:     0, Total:   277
~~~~

- [ ] **Step 3: The history, its kinds and its counts**

Create `src/Vitals.Api/Audit/RecordHistory.cs`:

~~~~csharp
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Audit;

/// <summary>
/// A system's or component's history (the audit history spec, 3.1; choices 2 and 4): the record's own events and those
/// of everything under it, grouped by save, newest first, filtered by kind, person and dates, a page at a time, with how
/// many saves each kind has. A system covers its components (and theirs, archived ones too); a component covers its own
/// components. Links count from the record and to it: a link's events name the record it points at, so the links that
/// pointed at it are found even after they were removed. Events have no foreign keys, so what was deleted keeps its
/// events.
/// </summary>
public sealed class RecordHistory(VitalsDbContext db, AuditNames names)
{
    public const string NotFoundMessage = "This system or component does not exist.";

    private static readonly string[] OwnTypes = [AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.ReminderAcknowledgement];

    public async Task<OperationResult<RecordHistoryResponse>> GetAsync(
        Guid recordId,
        IReadOnlyList<string>? kind,
        Guid? userId,
        DateTime? from,
        DateTime? to,
        DateTime? before,
        int take,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<FieldError>();
        var kinds = new List<HistoryKind>();
        foreach (var name in (kind ?? []).SelectMany(k => k.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            if (Enum.GetNames<HistoryKind>().FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } found)
            {
                kinds.Add(Enum.Parse<HistoryKind>(found));
            }
            else
            {
                errors.Add(new FieldError("kind", $"Use one of: {string.Join(", ", Enum.GetNames<HistoryKind>().Select(JsonNamingPolicy.CamelCase.ConvertName))}."));
                break;
            }
        }

        if (take is < 1 or > AuditSaves.MaxTake)
        {
            errors.Add(new FieldError("take", $"Use a number from 1 to {AuditSaves.MaxTake}."));
        }

        var filter = AuditLogFilter.Parse(null, null, userId, null, null, from, to);
        errors.AddRange(filter.Errors);
        if (errors.Count > 0)
        {
            return OperationResult<RecordHistoryResponse>.Invalid(errors);
        }

        var record = await db.Records.AsNoTracking().Where(r => r.Id == recordId).Select(r => new { r.Id, r.Name, IsSystem = r is SystemRecord }).SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<RecordHistoryResponse>.NotFound(NotFoundMessage);
        }

        // Everything under it: a system's components (and theirs), or a component's own.
        var components = record.IsSystem
            ? await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(c => c.SystemId == recordId).Select(c => new { c.Id, c.IsArchived }).ToListAsync(cancellationToken)
            : await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(c => c.ParentComponentId == recordId).Select(c => new { c.Id, c.IsArchived }).ToListAsync(cancellationToken);
        var scope = components.Select(c => c.Id).Append(recordId).ToList();

        // The links that pointed at it (or at what is under it), from the events that made or removed them.
        var e = Expression.Parameter(typeof(AuditEventEntity), "e");
        var mentions = scope
            .Select(id => (Expression)Expression.Call(
                Expression.Property(e, nameof(AuditEventEntity.Changes)),
                typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!,
                Expression.Constant(id.ToString())))
            .Aggregate(Expression.OrElse);
        var incoming = await db.AuditEvents.AsNoTracking()
            .Where(e => e.EntityType == AuditEntityTypes.Link)
            .Where(Expression.Lambda<Func<AuditEventEntity, bool>>(mentions, e))
            .Select(e => e.EntityId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var history = db.AuditEvents.AsNoTracking()
            .Where(e => (e.RecordId != null && scope.Contains(e.RecordId.Value)) || (e.EntityType == AuditEntityTypes.Link && incoming.Contains(e.EntityId)));
        var filtered = await filter.Value!.ApplyAsync(kinds.Count > 0 ? history.Where(Of(kinds, recordId)) : history, db, cancellationToken);

        var (saves, next) = await AuditSaves.PageAsync(filtered, before, take, cancellationToken);
        var named = await names.ReadAsync([.. saves.SelectMany(s => s)], saves.Select(s => s[0].UserId), cancellationToken);
        var counts = new List<HistoryKindCountResponse>();
        foreach (var each in Enum.GetValues<HistoryKind>())
        {
            counts.Add(new HistoryKindCountResponse(each, await AuditSaves.CountAsync(history.Where(Of([each], recordId)), cancellationToken)));
        }

        var people = await PeopleAsync(history, cancellationToken);
        return OperationResult<RecordHistoryResponse>.Ok(new RecordHistoryResponse(
            record.Id,
            record.IsSystem ? RecordKind.System : RecordKind.Component,
            record.Name,
            await AuditSaves.CountAsync(history, cancellationToken),
            await history.MinAsync(e => (DateTime?)e.At, cancellationToken),
            counts,
            components.Count,
            components.Count(c => c.IsArchived),
            people,
            [.. saves.Select(s => new AuditSaveResponse(s[0].At, s[0].UserId, s[0].UserName, [.. s.Select(x => named.Event(x, KindOf(x, recordId)))]))],
            await AuditSaves.CountAsync(filtered, cancellationToken),
            next,
            named.Records,
            named.Accounts));
    }

    /// <summary>What an event in the history of <paramref name="recordId"/> is about.</summary>
    public static HistoryKind KindOf(AuditEventEntity e, Guid recordId) => e.Action == AuditAction.Export
        ? HistoryKind.Exports
        : e.EntityType switch
        {
            AuditEntityTypes.KnowledgeEntry => HistoryKind.Knowledge,
            AuditEntityTypes.Attachment => HistoryKind.Attachments,
            AuditEntityTypes.Link => HistoryKind.Links,
            AuditEntityTypes.Review => HistoryKind.Reviews,
            AuditEntityTypes.SecretValue => HistoryKind.Secrets,
            _ => e.RecordId == recordId ? HistoryKind.Record : HistoryKind.Components,
        };

    /// <summary><see cref="KindOf"/> for a query: the events about any of <paramref name="kinds"/>.</summary>
    private static Expression<Func<AuditEventEntity, bool>> Of(IReadOnlyList<HistoryKind> kinds, Guid recordId)
    {
        Expression<Func<AuditEventEntity, bool>> Kind(HistoryKind kind) => kind switch
        {
            HistoryKind.Record => e => e.Action != AuditAction.Export && OwnTypes.Contains(e.EntityType) && e.RecordId == recordId,
            HistoryKind.Components => e => e.Action != AuditAction.Export && OwnTypes.Contains(e.EntityType) && e.RecordId != recordId,
            HistoryKind.Knowledge => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.KnowledgeEntry,
            HistoryKind.Attachments => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.Attachment,
            HistoryKind.Links => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.Link,
            HistoryKind.Reviews => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.Review,
            HistoryKind.Secrets => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.SecretValue,
            _ => e => e.Action == AuditAction.Export,
        };

        var e = Expression.Parameter(typeof(AuditEventEntity), "e");
        var any = kinds.Distinct().Select(Kind).Select(lambda => new Swap(lambda.Parameters[0], e).Visit(lambda.Body)!).Aggregate(Expression.OrElse);
        return Expression.Lambda<Func<AuditEventEntity, bool>>(any, e);
    }

    /// <summary>Everyone who made a save in the history: accounts by their name now, VITALS for what it did on its own.</summary>
    private async Task<IReadOnlyList<HistoryPersonResponse>> PeopleAsync(IQueryable<AuditEventEntity> history, CancellationToken cancellationToken)
    {
        var authors = await history.Select(e => new { e.UserId, e.UserName }).Distinct().ToListAsync(cancellationToken);
        var ids = authors.Select(a => a.UserId).OfType<Guid>().ToHashSet();
        var accounts = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.DisplayName, u.UserName), cancellationToken);
        return authors
            .GroupBy(a => a.UserId)
            .Select(g => g.Key is { } id && accounts.TryGetValue(id, out var account)
                ? new HistoryPersonResponse(id, account.DisplayName, account.UserName)
                : new HistoryPersonResponse(g.Key, g.Key is null ? "VITALS" : g.First().UserName, null))
            .OrderBy(p => p.UserId is null ? 1 : 0)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Puts one lambda's parameter in place of another's, so filters can be joined with OR.</summary>
    private sealed class Swap(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
~~~~

In `src/Vitals.Api/Contracts/AuditContracts.cs`, replace:

~~~~csharp
    IReadOnlyList<AuditAccountRefResponse> Accounts);

~~~~

with:

~~~~csharp
    IReadOnlyList<AuditAccountRefResponse> Accounts);

/// <summary>How many saves of a record's history are about one kind of thing.</summary>
public sealed record HistoryKindCountResponse(HistoryKind Kind, int Saves);

/// <summary>Someone in a record's history: an account (by its name now, or as recorded), or VITALS when <see cref="UserId"/> is null.</summary>
public sealed record HistoryPersonResponse(Guid? UserId, string Name, string? UserName);

/// <summary>
/// A system's or component's history (the audit history spec, 3.1): its own events and those of everything under it
/// (components, archived ones too; knowledge entries; attachments; links from it and to it; reviews; secret values set,
/// cleared and viewed; exports), grouped by save, newest first, a page at a time.
/// </summary>
/// <param name="Total">Saves in the whole history, whatever the filters.</param>
/// <param name="FirstAt">When its oldest event was saved.</param>
/// <param name="Kinds">Each kind with how many saves of the whole history are about it.</param>
/// <param name="Components">Its components (and theirs) now, archived ones too.</param>
/// <param name="ArchivedComponents">Of those, how many are archived.</param>
/// <param name="People">Everyone who made a save in the whole history, by name.</param>
/// <param name="Matching">Saves that match the filters.</param>
/// <param name="Next">Ask with <c>before</c> set to this for the next page; null on the last.</param>
public sealed record RecordHistoryResponse(
    Guid RecordId,
    RecordKind Kind,
    string Name,
    int Total,
    DateTime? FirstAt,
    IReadOnlyList<HistoryKindCountResponse> Kinds,
    int Components,
    int ArchivedComponents,
    IReadOnlyList<HistoryPersonResponse> People,
    IReadOnlyList<AuditSaveResponse> Saves,
    int Matching,
    DateTime? Next,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
    public const string ListAuditSavesName = "ListAuditSaves";

~~~~

with:

~~~~csharp
    public const string ListAuditSavesName = "ListAuditSaves";
    public const string GetRecordHistoryName = "GetRecordHistory";

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
            .WithSummary("A system's or component's history, newest first: its own changes and those of its knowledge entries, reviews, outgoing links, attachments and secret values (never the values).");

~~~~

with:

~~~~csharp
            .WithSummary("A system's or component's history, newest first: its own changes and those of its knowledge entries, reviews, outgoing links, attachments and secret values (never the values).");

        api.MapGet("/records/{recordId:guid}/history", async (
                    Guid recordId,
                    RecordHistory history,
                    CancellationToken cancellationToken,
                    [FromQuery] string[]? kind = null,
                    Guid? userId = null,
                    DateTime? from = null,
                    DateTime? to = null,
                    DateTime? before = null,
                    int take = AuditSaves.DefaultTake) =>
                ApiResults.Ok(await history.GetAsync(recordId, kind, userId, from, to, Utc(before), take, cancellationToken)))
            .WithTags("Audit")
            .Produces<RecordHistoryResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName(GetRecordHistoryName)
            .WithDescription(ChangesDescription)
            .WithSummary("A system's or component's history for everyone who can read it: its own events and those of everything under it (components, archived ones too; knowledge entries; attachments; links from it and to it; reviews; secret values set, cleared and viewed, never the values; exports), grouped by save, newest first, a page at a time (take, at most 100; before: the page's next). Filters: kind (record, components, knowledge, attachments, links, reviews, secrets, exports; one or more), userId, from (inclusive) and to (exclusive), in UTC. With how many saves each kind has, and who made them.");

~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
        var endpoint = metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName;
        if (endpoint is not (AuditEndpoints.SearchAuditName or AuditEndpoints.ListAuditSavesName) || operation.Parameters is null)
        {
~~~~

with:

~~~~csharp
        var endpoint = metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName;
        if (endpoint is not (AuditEndpoints.SearchAuditName or AuditEndpoints.ListAuditSavesName or AuditEndpoints.GetRecordHistoryName) || operation.Parameters is null)
        {
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
                "who" => Enum.GetNames<Audit.AuditWho>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                _ => null,
~~~~

with:

~~~~csharp
                "who" => Enum.GetNames<Audit.AuditWho>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                "kind" => Enum.GetNames<HistoryKind>().Select(JsonNamingPolicy.CamelCase.ConvertName),
                _ => null,
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
            var list = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            parameter.Schema = parameter.Name == "action" && endpoint != AuditEndpoints.SearchAuditName
                ? new OpenApiSchema { Type = JsonSchemaType.Array, Items = list }
~~~~

with:

~~~~csharp
            var list = new OpenApiSchema { Type = JsonSchemaType.String, Enum = [.. names.Select(n => (JsonNode)JsonValue.Create(n)!)] };
            parameter.Schema = parameter.Name is "action" or "kind" && endpoint != AuditEndpoints.SearchAuditName
                ? new OpenApiSchema { Type = JsonSchemaType.Array, Items = list }
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddScoped<AuditLog>();
builder.Services.AddSingleton<ServerReadiness>();
~~~~

with:

~~~~csharp
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<RecordHistory>();
builder.Services.AddSingleton<ServerReadiness>();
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
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   989, Skipped:     0, Total:   989
Passed!  - Failed:     0, Passed:  1054, Skipped:     0, Total:  1054
~~~~

- [ ] **Step 5: Regenerate the client's types and run its tests**

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests ")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1074 passed (1074)
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Audit/RecordHistory.cs src/Vitals.Api/Contracts/AuditContracts.cs src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Api/Http/OpenApiSetup.cs
git add src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/RecordHistoryTests.cs
git commit -q -F - <<'EOF'
feat(api): a record's history

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The audit log as CSV

Decision 181. `GET audit/export.csv` (Administrators) streams what the filters match, one row per changed field, and logs the download once its last row is written.

**Files:**
- Create: `src/Vitals.Api/Audit/AuditCsv.cs`
- Modify: `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Api/Http/OpenApiSetup.cs`, `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/AuditCsvTests.cs` (new), `BuildTimeDocumentTests.cs`, `EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/AuditCsvTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The Audit log as CSV (the audit history spec, 3.2 and 4; choice 10): the columns, a row per changed field with its
/// label, secrets redacted, formulas made harmless, and the download logged as an Export only once it is complete.
/// </summary>
public class AuditCsvTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly DateTime Start = new(2021, 5, 4, 8, 0, 0, DateTimeKind.Utc);

    /// <summary>The CSV's rows, split into cells (no cell in these tests holds a line break).</summary>
    private static List<List<string>> Parse(string csv)
    {
        var rows = new List<List<string>>();
        foreach (var line in csv.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var cells = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted && c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = !quoted;
                }
                else if (c == ',' && !quoted)
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                }
                else
                {
                    cell.Append(c);
                }
            }

            cells.Add(cell.ToString());
            rows.Add(cells);
        }

        return rows;
    }

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]
    [InlineData("+1 555 0100", "'+1 555 0100")]
    [InlineData("-2", "'-2")]
    [InlineData("@user", "'@user")]
    [InlineData("\tTabbed", "'\tTabbed")]
    [InlineData("Harbor HR, Payroll", "\"Harbor HR, Payroll\"")]
    [InlineData("Say \"hi\"", "\"Say \"\"hi\"\"\"")]
    [InlineData("=A1,B1", "\"'=A1,B1\"")]
    [InlineData("Plain", "Plain")]
    public void Cells_that_a_spreadsheet_would_run_start_with_an_apostrophe_and_commas_and_quotes_are_quoted(string value, string cell) =>
        Assert.Equal(cell, AuditCsv.Cell(value));

    [Fact]
    public async Task A_rows_per_changed_field_with_labels_and_secrets_redacted()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("csv"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var request = RecordApi.NewSystem(templates.System, "=Harbor HR");
        request["values"] = new JsonObject { ["vendorName"] = "Northwind", ["apiKey"] = new JsonObject { ["name"] = "svc_harbor_sftp" }, ["longDescription"] = "<p>Hosted by <strong>Northwind</strong>.</p>" };
        request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" });
        var system = await (await session.Client.PostAsJsonAsync("/api/v1/systems", request)).JsonAsync();
        await session.Client.PutAsJsonAsync($"/api/v1/records/{system.Id()}/secrets/apiKey/{system["values"]!["apiKey"]!["id"]!.GetValue<Guid>()}", new { value = "Never-In-A-Csv-77" });
        var update = RecordApi.UpdateOf(system);
        update["values"]!["vendorName"] = "Northwind Cloud";
        Assert.Equal(HttpStatusCode.OK, (await session.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).StatusCode);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/v1/audit/export.csv?userId={editor.Id}&area=records");
        var csv = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Matches("^attachment; filename=\"vitals-audit-[0-9]{4}-[0-9]{2}-[0-9]{2}\\.csv\"$", response.Content.Headers.ContentDisposition!.ToString());
        var rows = Parse(csv);
        Assert.Equal(["When", "Who", "Area", "Action", "What", "Field", "Old", "New"], rows[0]);
        var vendor = Assert.Single(rows, r => r[5] == "Vendor › Vendor name" && r[3] == "Changed");
        Assert.Equal((editor.DisplayName, "Records", "'=Harbor HR", "Northwind", "Northwind Cloud"), (vendor[1], vendor[2], vendor[4], vendor[6], vendor[7]));
        Assert.Matches("^20[0-9]{2}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$", vendor[0]);
        Assert.Contains(rows, r => r[5] == "Overview › Long description" && r[7] == "Hosted by Northwind.");
        Assert.Contains(rows, r => r[3] == "Created" && r[4] == "svc_harbor_sftp" && r[5] == "Value" && r[7] == "(not recorded)");
        Assert.DoesNotContain("Never-In-A-Csv-77", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_download_is_logged_as_an_export_with_its_filters_and_rows()
    {
        var who = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.AuditEvents.AddRange(
                new AuditEventEntity { At = Start, UserId = who, UserName = "Rob Tanaka", EntityType = AuditEntityTypes.User, EntityId = who.ToString(), Action = AuditAction.SignIn, Changes = """{"with":"password","ip":"10.20.18.52","userAgent":"-Mozilla"}""" },
                new AuditEventEntity { At = Start.AddMinutes(1), UserId = who, UserName = "Rob Tanaka", EntityType = AuditEntityTypes.User, EntityId = who.ToString(), Action = AuditAction.SignOut, Changes = "{}" });
            await db.SaveChangesAsync();
        }

        var admin = await ApiSession.AdminAsync(factory);
        var me = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!;

        var rows = Parse(await admin.Client.GetStringAsync($"/api/v1/audit/export.csv?userId={who}&area=signIn&from=2021-01-01T00:00:00Z"));

        Assert.Equal(3, rows.Count);
        Assert.Equal(("Rob Tanaka", "Sign-in", "Signed out", ""), (rows[1][1], rows[1][2], rows[1][3], rows[1][7]));
        Assert.Equal("Method: password; IP address: 10.20.18.52; Browser: -Mozilla", rows[2][7]);
        var logged = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit/saves?userId={me.Id()}&area=exports&take=1"))!["saves"]![0]!["events"]![0]!;
        Assert.Equal(("AuditLog", "export", "The audit log"), (logged["entityType"]!.GetValue<string>(), logged["action"]!.GetValue<string>(), logged["what"]!.GetValue<string>()));
        var changes = logged["changes"]!;
        Assert.Equal(("csv", 2, "signIn", who), (changes["format"]!.GetValue<string>(), changes["rows"]!.GetValue<int>(), changes["filters"]!["area"]!.GetValue<string>(), changes["filters"]!["userId"]!.GetValue<Guid>()));
        Assert.StartsWith("vitals-audit-", changes["fileName"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_download_that_breaks_off_is_not_logged()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        db.AuditEvents.Add(new AuditEventEntity { At = Start, UserId = null, UserName = "System", EntityType = AuditEntityTypes.Setting, EntityId = "OrganizationName", Action = AuditAction.Update, Changes = """{"value":{"new":"Riverton"}}""" });
        await db.SaveChangesAsync();
        var before = await db.AuditEvents.CountAsync(e => e.EntityType == AuditEntityTypes.AuditLog);
        var context = new DefaultHttpContext();
        context.Response.Body = new BrokenStream();

        await Assert.ThrowsAsync<IOException>(() => scope.ServiceProvider.GetRequiredService<AuditCsv>().WriteAsync(context.Response, new AuditLogFilter(), CancellationToken.None));

        Assert.Equal(before, await db.AuditEvents.CountAsync(e => e.EntityType == AuditEntityTypes.AuditLog));
    }

    [Fact]
    public async Task Only_administrators_download_it_and_bad_filters_are_refused()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/audit/export.csv")).StatusCode);
        Assert.Equal(["area"], (await (await admin.Client.GetAsync("/api/v1/audit/export.csv?area=widgets")).ErrorsAsync()).Keys);
    }

    /// <summary>A connection that drops as soon as anything is written.</summary>
    private sealed class BrokenStream : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("The connection dropped.");

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new IOException("The connection dropped.");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("The connection dropped.");
    }
}
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("/api/v1/audit/saves", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/history", "get", new[] { "400", "401", "403", "404" })]
~~~~

with:

~~~~csharp
    [InlineData("/api/v1/audit/saves", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/audit/export.csv", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/records/{recordId}/history", "get", new[] { "400", "401", "403", "404" })]
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
        Assert.Equal("array", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["type"]!.GetValue<string>());
        Assert.Contains("wrongPassword", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

with:

~~~~csharp
        Assert.Equal("array", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["type"]!.GetValue<string>());
        Assert.Equal("array", QueryParameter("action", "/api/v1/audit/export.csv")["schema"]!["type"]!.GetValue<string>());
        Assert.NotNull(Response("/api/v1/audit/export.csv", "get", "200")["content"]!["text/csv"]);
        Assert.Contains("wrongPassword", QueryParameter("action", "/api/v1/audit/saves")["schema"]!["items"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/audit/saves", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
~~~~

with:

~~~~csharp
        { "GET api/v1/audit/saves", Policies.CanAdminister },
        { "GET api/v1/audit/export.csv", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'AuditCsv' does not exist in the current context
error CS0246: The type or namespace name 'AuditCsv' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The CSV**

Create `src/Vitals.Api/Audit/AuditCsv.cs`:

~~~~csharp
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Audit;

/// <summary>
/// The Audit log as CSV (the audit history spec, 3.2 and 4; choice 10): every event the filters match, newest first, one
/// row per changed field (one per event for sign-in activity and other actions), with when (UTC), who, area, action,
/// what, field, old and new. Secrets stay redacted, as the log holds them. A cell that starts with <c>=</c>, <c>+</c>,
/// <c>-</c>, <c>@</c>, a tab or a carriage return gets a leading apostrophe, so a spreadsheet shows it rather than runs it.
/// It streams, with no row limit; the download is logged as an Export once its last row is written, so a download that
/// broke off isn't.
/// </summary>
public sealed partial class AuditCsv(VitalsDbContext db, AuditNames names, ICurrentUser user, TimeProvider clock)
{
    public const string ContentType = "text/csv; charset=utf-8";

    /// <summary>How many events are read and named at a time.</summary>
    public const int Batch = 500;

    public static readonly string[] Columns = ["When", "Who", "Area", "Action", "What", "Field", "Old", "New"];

    private static readonly char[] Formula = ['=', '+', '-', '@', '\t', '\r'];

    /// <summary>Plain words for the properties events record, where the key alone doesn't say it.</summary>
    private static readonly Dictionary<string, string> Properties = new(StringComparer.Ordinal)
    {
        ["shortDescription"] = "Description",
        ["aliases"] = "Also known as",
        ["typeCode"] = "Type",
        ["classCode"] = "Class",
        ["ownerName"] = "Owner",
        ["ownerEmail"] = "Owner’s email",
        ["parentComponentId"] = "Part of",
        ["nextReviewDue"] = "Next review due",
        ["lastReviewedAt"] = "Last reviewed",
        ["isArchived"] = "Archived",
        ["templateVersion"] = "Template version",
        ["displayName"] = "Name",
        ["userName"] = "User name",
        ["isActive"] = "Active",
        ["lockoutEnd"] = "Locked out until",
        ["with"] = "Method",
        ["ip"] = "IP address",
        ["userAgent"] = "Browser",
        ["fileName"] = "File name",
        ["linkTypeCode"] = "Link type",
        ["toRecordId"] = "To",
        ["fromRecordId"] = "From",
        ["extraFields"] = "Fields added to this record",
        ["extraSections"] = "Sections added to this record",
    };

    /// <summary>The file's name: the day it was made.</summary>
    public string FileName => $"vitals-audit-{DateOnly.FromDateTime(clock.GetLocalNow().DateTime):yyyy-MM-dd}.csv";

    /// <summary>Writes the CSV of the events <paramref name="filter"/> matches to <paramref name="response"/>, then logs the download.</summary>
    public async Task WriteAsync(HttpResponse response, AuditLogFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(filter);
        var fileName = FileName;
        var until = clock.GetUtcNow().UtcDateTime;
        var events = (await filter.ApplyAsync(db.AuditEvents.AsNoTracking(), db, cancellationToken)).Where(e => e.At <= until);
        response.ContentType = ContentType;
        response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";
        response.Headers.CacheControl = "no-store";

        var rows = 0;
        await using (var writer = new StreamWriter(response.Body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true))
        {
            await WriteRowAsync(writer, Columns);
            for (var skip = 0; ; skip += Batch)
            {
                var batch = await events.OrderByDescending(e => e.At).ThenByDescending(e => e.Id).Skip(skip).Take(Batch).ToListAsync(cancellationToken);
                if (batch.Count == 0)
                {
                    break;
                }

                var named = await names.ReadAsync(batch, batch.Select(e => e.UserId), cancellationToken);
                foreach (var e in batch)
                {
                    foreach (var row in Rows(e, named.Event(e)))
                    {
                        await WriteRowAsync(writer, row);
                        rows++;
                    }
                }

                await writer.FlushAsync(cancellationToken);
            }
        }

        await response.Body.FlushAsync(cancellationToken);

        // The download is complete: it goes in the log under Exports, with the filters it used.
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = string.IsNullOrWhiteSpace(user.DisplayName) ? "Unknown user" : user.DisplayName,
            EntityType = AuditEntityTypes.AuditLog,
            EntityId = "csv",
            Action = AuditAction.Export,
            Changes = new JsonObject
            {
                ["format"] = "csv",
                ["fileName"] = fileName,
                ["rows"] = rows,
                ["filters"] = Filters(filter),
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>A cell as a spreadsheet should take it: formulas made harmless, then quoted when it needs to be.</summary>
    public static string Cell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && Formula.Contains(text[0]))
        {
            text = "'" + text;
        }

        return text.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : text;
    }

    private static Task WriteRowAsync(StreamWriter writer, IEnumerable<string?> cells) => writer.WriteAsync(string.Join(',', cells.Select(Cell)) + "\r\n");

    /// <summary>An event's rows: one per changed field, or one for an action.</summary>
    private static IEnumerable<string?[]> Rows(AuditEventEntity e, AuditSaveEventResponse described)
    {
        var who = e.UserId is not null ? e.UserName : e.EntityType == AuditEntityTypes.SignIn ? "No account" : "VITALS";
        string?[] Row(string? field, string? old, string? current) =>
            [e.At.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture), who, AuditWords.Area(described.Area), AuditWords.Action(e.Action), described.What, field, old, current];

        var changes = described.Changes;
        var paired = changes.Where(c => c.Value is JsonObject pair && (pair.ContainsKey("old") || pair.ContainsKey("new") || pair.ContainsKey("redacted"))).ToList();
        var rows = new List<string?[]>();
        if (changes["document"] is JsonObject document)
        {
            var labels = described.Fields.ToDictionary(f => f.Key, f => f);
            foreach (var (key, value) in document["values"] as JsonObject ?? [])
            {
                var field = labels.GetValueOrDefault(key);
                var label = field is null ? key : field.Section is { } section ? $"{section} › {field.Label}" : field.Label;
                var rich = field?.Type == "richText";
                rows.Add(Row(label, Text(value?["old"], rich), Text(value?["new"], rich)));
            }

            foreach (var part in new[] { "extraFields", "extraSections" }.Where(document.ContainsKey))
            {
                rows.Add(Row(Properties[part], Text(document[part]?["old"]), Text(document[part]?["new"])));
            }
        }

        if (paired.Count > 0 && paired.Count == changes.Count(c => c.Key != "document"))
        {
            foreach (var (key, value) in paired.Where(p => p.Key != "document"))
            {
                rows.Add(value is JsonObject secret && secret.ContainsKey("redacted")
                    ? Row(Label(key), null, "(not recorded)")
                    : Row(Label(key), Text(value!["old"]), Text(value["new"])));
            }
        }
        else if (changes.Any(c => c.Key != "document"))
        {
            // An action (a sign-in, a reveal, an export, the clean-up): what it recorded, in one row.
            rows.Add(Row(null, null, string.Join("; ", changes.Where(c => c.Key != "document").Select(c => $"{Label(c.Key)}: {Text(c.Value)}"))));
        }

        return rows.Count > 0 ? rows : [Row(null, null, null)];
    }

    /// <summary>A property in words: its own name for it, or its key split into words ("defaultReviewCycleDays": "Default review cycle days").</summary>
    private static string Label(string key)
    {
        if (Properties.TryGetValue(key, out var label))
        {
            return label;
        }

        var words = Words().Replace(key, " $1").ToLowerInvariant();
        return words.Length == 0 ? key : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>A value as text: words as they are, rich text without its markup, anything else as JSON.</summary>
    private static string? Text(JsonNode? node, bool rich = false) => node switch
    {
        null => null,
        JsonValue value when value.TryGetValue<string>(out var text) => rich ? WebUtility.HtmlDecode(Tags().Replace(Blocks().Replace(text, "\n"), string.Empty)).Trim() : text,
        JsonValue value => value.ToJsonString(),
        _ => node.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
    };

    private static JsonObject Filters(AuditLogFilter filter)
    {
        var filters = new JsonObject();
        if (filter.Area is { } area)
        {
            filters["area"] = JsonNamingPolicy.CamelCase.ConvertName(area.ToString());
        }

        if (filter.Actions.Count > 0)
        {
            filters["action"] = new JsonArray([.. filter.Actions.Select(a => (JsonNode)JsonNamingPolicy.CamelCase.ConvertName(a.ToString()))]);
        }

        if (filter.UserId is { } userId)
        {
            filters["userId"] = userId;
        }

        if (filter.Who is { } who)
        {
            filters["who"] = JsonNamingPolicy.CamelCase.ConvertName(who.ToString());
        }

        if (filter.Text is { } text)
        {
            filters["q"] = text;
        }

        if (filter.From is { } from)
        {
            filters["from"] = from;
        }

        if (filter.To is { } to)
        {
            filters["to"] = to;
        }

        return filters;
    }

    [GeneratedRegex("(?<=[a-z])([A-Z])")]
    private static partial Regex Words();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex("</(p|li|h[1-6]|div|pre|blockquote)>|<br\\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex Blocks();
}
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
    public const string GetRecordHistoryName = "GetRecordHistory";

~~~~

with:

~~~~csharp
    public const string GetRecordHistoryName = "GetRecordHistory";
    public const string ExportAuditCsvName = "ExportAuditCsv";

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp

        return api;
~~~~

with:

~~~~csharp

        api.MapGet("/audit/export.csv", async (
                    HttpContext context,
                    AuditCsv csv,
                    string? area = null,
                    [FromQuery] string[]? action = null,
                    Guid? userId = null,
                    string? who = null,
                    string? q = null,
                    DateTime? from = null,
                    DateTime? to = null) =>
                {
                    var filter = AuditLogFilter.Parse(area, action, userId, who, q, from, to);
                    if (!filter.IsOk)
                    {
                        return ApiResults.Problem(filter);
                    }

                    await csv.WriteAsync(context.Response, filter.Value, context.RequestAborted);
                    return Results.Empty;
                })
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<Stream>(StatusCodes.Status200OK, "text/csv")
            .ProducesValidationProblem()
            .WithName(ExportAuditCsvName)
            .WithDescription("The columns are When (UTC), Who, Area, Action, What, Field, Old and New: one row per changed field, or one per event for sign-in activity and other actions. Secrets stay redacted. A cell that starts with =, +, -, @, a tab or a carriage return starts with an apostrophe, so a spreadsheet doesn't run it." + FiltersDescription)
            .WithSummary("Downloads every event the Audit log's filters match as CSV, newest first. It streams, with no row limit, and once its last row is written the download is logged as an Export.");

        return api;
~~~~

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

~~~~csharp
        var endpoint = metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName;
        if (endpoint is not (AuditEndpoints.SearchAuditName or AuditEndpoints.ListAuditSavesName or AuditEndpoints.GetRecordHistoryName) || operation.Parameters is null)
        {
~~~~

with:

~~~~csharp
        var endpoint = metadata.OfType<IEndpointNameMetadata>().FirstOrDefault()?.EndpointName;
        if (endpoint is not (AuditEndpoints.SearchAuditName or AuditEndpoints.ListAuditSavesName or AuditEndpoints.GetRecordHistoryName or AuditEndpoints.ExportAuditCsvName)
            || operation.Parameters is null)
        {
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddScoped<RecordHistory>();
builder.Services.AddSingleton<ServerReadiness>();
~~~~

with:

~~~~csharp
builder.Services.AddScoped<RecordHistory>();
builder.Services.AddScoped<AuditCsv>();
builder.Services.AddSingleton<ServerReadiness>();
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
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   989, Skipped:     0, Total:   989
Passed!  - Failed:     0, Passed:  1069, Skipped:     0, Total:  1069
~~~~

- [ ] **Step 5: Regenerate the client's types and run its tests**

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests ")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1074 passed (1074)
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Audit/AuditCsv.cs src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Api/Http/OpenApiSetup.cs src/Vitals.Api/Program.cs
git add tests/Vitals.Api.Tests/AuditCsvTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -q -F - <<'EOF'
feat(api): the audit log as CSV

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: Keep sign-in activity for, the daily clean-up, the estimate and the overview's figures

Decision 182. `SignInRetentionDays` in Settings; `AuditCleanup` and `AuditCleanupJob`; `GET audit/retention`; the overview's `audit`. The client's tests build the overview and the settings with their new members.

**Files:**
- Create: `src/Vitals.Data/Audit/AuditCleanup.cs`, `src/Vitals.Api/Audit/AuditCleanupJob.cs`
- Modify: `src/Vitals.Data/Settings/SettingsService.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Api/Audit/AuditLog.cs`, `src/Vitals.Api/Audit/AuditWords.cs`, `src/Vitals.Api/Admin/AdminOverview.cs`, `src/Vitals.Api/Contracts/AdminContracts.cs`, `src/Vitals.Api/Contracts/AuditContracts.cs`, `src/Vitals.Api/Contracts/ReferenceDataContracts.cs`, `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs`, `src/Vitals.Api/Program.cs`, `src/Vitals.Api/Users/UserActivity.cs`
- Test: `tests/Vitals.Data.Tests/Audit/AuditCleanupTests.cs` (new), `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`, `tests/Vitals.Api.Tests/AuditRetentionTests.cs` (new), `AdminOverviewTests.cs`, `BuildTimeDocumentTests.cs`, `EndpointProtectionTests.cs`, `SettingsEndpointsTests.cs`; `client/src/app/admin/testing.ts`, `client/src/app/admin/settings-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/AdminOverviewTests.cs`, replace:

~~~~csharp
        Assert.Equal(("Interface v1", (Guid?)null), (overview.Templates.LastChange!.What, overview.Templates.LastChange.ById));
    }
~~~~

with:

~~~~csharp
        Assert.Equal(("Interface v1", (Guid?)null), (overview.Templates.LastChange!.What, overview.Templates.LastChange.ById));
        Assert.Equal((1, 5, 1, 365), (overview.Audit.SignInsToday, overview.Audit.FailedLast7Days, overview.Audit.LockoutsLast7Days, overview.Audit.KeptDays));
        Assert.InRange(overview.Audit.ChangesLast7Days, 4, 100);
        Assert.Equal(("Harbor HR", me.Id), (overview.Audit.Newest!.Events[0].What, overview.Audit.Newest.UserId));
    }
~~~~

Create `tests/Vitals.Api.Tests/AuditRetentionTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// How long sign-in activity is kept (the audit history spec, 3.4; choices 8 and 9): Settings' estimate of what a period
/// would remove, and the daily clean-up on the server, logged as VITALS'.
/// </summary>
public class AuditRetentionTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Saturday, October 10, 2026, 01:00: an hour before the clean-up's time.</summary>
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 10, 1, 0, 0, TimeSpan.Zero));

    private WebApplicationFactory<Program> Host()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        return factory.With().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock)));
    }

    private async Task SignInsAsync(WebApplicationFactory<Program> host, params int[] daysAgo)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        foreach (var days in daysAgo)
        {
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = _clock.GetUtcNow().UtcDateTime.AddDays(-days),
                UserId = Guid.NewGuid(),
                UserName = "Rob Tanaka",
                EntityType = AuditEntityTypes.User,
                EntityId = Guid.NewGuid().ToString(),
                Action = AuditAction.SignIn,
                Changes = """{"with":"password"}""",
            });
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Settings_learns_what_a_shorter_period_would_remove()
    {
        await using var host = Host();
        await SignInsAsync(host, 400, 401, 402, 100);
        var admin = await ApiSession.AdminAsync(host);

        var kept = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/retention"))!;
        var shorter = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/retention?days=90"))!;

        Assert.Equal((365, 365, 3), (kept["days"]!.GetValue<int>(), kept["keptDays"]!.GetValue<int>(), kept["removes"]!.GetValue<int>()));
        Assert.Equal((90, 4, "02:00:00"), (shorter["days"]!.GetValue<int>(), shorter["removes"]!.GetValue<int>(), shorter["runsAt"]!.GetValue<string>()));
        Assert.Equal(new DateTime(2026, 7, 12, 1, 0, 0, DateTimeKind.Utc), shorter["before"]!.GetValue<DateTime>());
        Assert.Equal(new DateTime(2025, 9, 3, 1, 0, 0, DateTimeKind.Utc), kept["firstAt"]!.GetValue<DateTime>());
    }

    [Fact]
    public async Task The_estimate_is_for_administrators_and_a_period_from_30_to_3650_days()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        Assert.Equal(["Use a whole number of days from 30 to 3,650."], (await (await admin.Client.GetAsync("/api/v1/audit/retention?days=20")).ErrorsAsync())["days"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/audit/retention")).StatusCode);
    }

    [Fact]
    public async Task Each_server_runs_the_clean_up_after_two_and_one_removes_old_sign_in_activity_and_says_so()
    {
        await using var host = Host();
        await SignInsAsync(host, 400, 401, 10);
        var admin = await ApiSession.AdminAsync(host);
        var job = host.Services.GetRequiredService<AuditCleanupJob>();
        Assert.Null(await job.RunDueAsync());

        // The job polls every ten minutes: past 02:00 one poll runs it.
        JsonArray saves = [];
        for (var poll = 0; poll < 100 && saves.Count == 0; poll++)
        {
            _clock.Advance(AuditCleanupJob.PollEvery);
            await Task.Delay(100);
            saves = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/saves?area=signIn&who=automatic"))!["saves"]!.AsArray();
        }

        Assert.Null(await job.RunDueAsync());
        var prune = Assert.Single(saves)!["events"]![0]!;
        Assert.Equal(("prune", "Sign-in activity", 2), (prune["action"]!.GetValue<string>(), prune["what"]!.GetValue<string>(), prune["changes"]!["removed"]!.GetValue<int>()));
        Assert.Equal(0, (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/retention"))!["removes"]!.GetValue<int>());
    }
}
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("/api/v1/records/{recordId}/history", "get", "#/components/schemas/RecordHistoryResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
~~~~

with:

~~~~csharp
    [InlineData("/api/v1/records/{recordId}/history", "get", "#/components/schemas/RecordHistoryResponse")]
    [InlineData("/api/v1/audit/retention", "get", "#/components/schemas/AuditRetentionResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/audit/export.csv", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
~~~~

with:

~~~~csharp
        { "GET api/v1/audit/export.csv", Policies.CanAdminister },
        { "GET api/v1/audit/retention", Policies.CanAdminister },
        { "GET api/v1/records/{recordId:guid}/attachments", Policies.CanRead },
~~~~

In `tests/Vitals.Api.Tests/SettingsEndpointsTests.cs`, replace:

~~~~csharp

        Assert.Equal("""{"defaultReviewCycleDays":365,"expiryReminderWindows":[90,30,7],"organizationName":null,"publicAddress":null,"publicAddressConfigured":false,"version":0}""", settings);
    }
~~~~

with:

~~~~csharp

        Assert.Equal("""{"defaultReviewCycleDays":365,"expiryReminderWindows":[90,30,7],"organizationName":null,"publicAddress":null,"publicAddressConfigured":false,"signInRetentionDays":365,"version":0}""", settings);
    }
~~~~

In `tests/Vitals.Api.Tests/SettingsEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal(
            $$"""{"defaultReviewCycleDays":400,"expiryReminderWindows":[60,14],"organizationName":"Riverton County IT","publicAddress":"https://vitals.riverton.example","publicAddressConfigured":false,"version":{{read["version"]!.GetValue<long>() + 1}}}""",
            await saved.Content.ReadAsStringAsync());
~~~~

with:

~~~~csharp
        Assert.Equal(
            $$"""{"defaultReviewCycleDays":400,"expiryReminderWindows":[60,14],"organizationName":"Riverton County IT","publicAddress":"https://vitals.riverton.example","publicAddressConfigured":false,"signInRetentionDays":365,"version":{{read["version"]!.GetValue<long>() + 1}}}""",
            await saved.Content.ReadAsStringAsync());
~~~~

In `tests/Vitals.Api.Tests/SettingsEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal(read["version"]!.GetValue<long>() + 1, problem["currentVersion"]!.GetValue<long>());
    }
~~~~

with:

~~~~csharp
        Assert.Equal(read["version"]!.GetValue<long>() + 1, problem["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task Keep_sign_in_activity_for_is_saved_audited_and_kept_when_a_save_leaves_it_out()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);
        var request = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = (string?)null, publicAddress = (string?)null, signInRetentionDays = 90, expectedVersion = 0 };

        var saved = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request)).JsonAsync();
        var again = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 180, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = (string?)null, publicAddress = (string?)null, expectedVersion = 1 })).JsonAsync();
        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request with { signInRetentionDays = 20, expectedVersion = 2 })).ErrorsAsync();

        Assert.Equal((90, 90), (saved["signInRetentionDays"]!.GetValue<int>(), again["signInRetentionDays"]!.GetValue<int>()));
        Assert.Equal(["Use a whole number of days from 30 to 3,650."], errors["signInRetentionDays"]);
        var changed = Assert.Single((await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit?entityType=Setting&entityId=SignInRetentionDays"))!["items"]!.AsArray())!;
        Assert.Equal(("create", "90"), (changed["action"]!.GetValue<string>(), changed["changes"]!["value"]!["new"]!.GetValue<string>()));
    }
~~~~

Create `tests/Vitals.Data.Tests/Audit/AuditCleanupTests.cs`:

~~~~csharp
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
~~~~

In `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`, replace:

~~~~csharp
        Assert.Empty(await db.AppSettings.ToListAsync());
    }
~~~~

with:

~~~~csharp
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task Sign_in_activity_is_kept_365_days_until_a_save_changes_it()
    {
        await using (var db = _database.CreateContext())
        {
            var service = new SettingsService(db, TestServices.ReviewSchedule(db));
            Assert.Equal(365, (await service.GetAsync()).Values.SignInRetentionDays);
            Assert.True((await service.UpdateAsync(new AppSettingsValues(365, [90, 30, 7]), 0)).IsOk);
            Assert.False(await db.AppSettings.AnyAsync(s => s.Key == SettingsService.SignInRetentionDaysKey));
            Assert.True((await service.UpdateAsync(new AppSettingsValues(365, [90, 30, 7], SignInRetentionDays: 90), 1)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("90", (await read.AppSettings.SingleAsync(s => s.Key == SettingsService.SignInRetentionDaysKey)).Value);
        Assert.Equal(90, await SettingsService.SignInRetentionDaysAsync(read));
    }

    [Theory]
    [InlineData(29)]
    [InlineData(3651)]
    public async Task Sign_in_activity_is_kept_30_to_3650_days(int days)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], SignInRetentionDays: days), 0);

        Assert.Equal(new FieldError("signInRetentionDays", "Use a whole number of days from 30 to 3,650."), Assert.Single(result.Errors));
    }
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'AuditCleanupJob' does not exist in the current context
error CS0246: The type or namespace name 'AuditCleanup' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'AuditCleanupJob' could not be found (are you missing a using directive or an assembly reference?)
error CS1061: 'AdminOverviewResponse' does not contain a definition for 'Audit' and no accessible extension method 'Audit' accepting a first argument of type 'AdminOverviewResponse' could be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The setting, the clean-up, the estimate and the figures**

In `src/Vitals.Api/Admin/AdminOverview.cs`, replace:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
~~~~

with:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Audit;
using Vitals.Api.Contracts;
~~~~

In `src/Vitals.Api/Admin/AdminOverview.cs`, replace:

~~~~csharp
    SignInStatus signInStatus,
    TimeProvider clock)
{
    private static readonly string[] GeneralSettings =
        [SettingsService.OrganizationNameKey, SettingsService.DefaultReviewCycleDaysKey, SettingsService.PublicAddressKey, SettingsService.ExpiryReminderWindowsKey];

~~~~

with:

~~~~csharp
    SignInStatus signInStatus,
    AuditNames names,
    TimeProvider clock)
{
    private static readonly string[] GeneralSettings =
    [
        SettingsService.OrganizationNameKey, SettingsService.DefaultReviewCycleDaysKey, SettingsService.PublicAddressKey, SettingsService.ExpiryReminderWindowsKey,
        SettingsService.SignInRetentionDaysKey,
    ];

~~~~

In `src/Vitals.Api/Admin/AdminOverview.cs`, replace:

~~~~csharp
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
    };
~~~~

with:

~~~~csharp
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [SettingsService.SignInRetentionDaysKey] = "Keep sign-in activity for",
    };
~~~~

In `src/Vitals.Api/Admin/AdminOverview.cs`, replace:

~~~~csharp

        return new AdminOverviewResponse(usersResponse, signInResponse, lookups, templatesResponse, settingsResponse, themeResponse, remindersResponse, clock.GetUtcNow().UtcDateTime);
    }
~~~~

with:

~~~~csharp

        return new AdminOverviewResponse(usersResponse, signInResponse, lookups, templatesResponse, settingsResponse, themeResponse, remindersResponse, await AuditAsync(general.Values.SignInRetentionDays, cancellationToken), clock.GetUtcNow().UtcDateTime);
    }

    /// <summary>The Audit log's readouts (choice 8) and its newest change.</summary>
    private async Task<OverviewAuditResponse> AuditAsync(int keptDays, CancellationToken cancellationToken)
    {
        var week = clock.GetUtcNow().UtcDateTime.AddDays(-7);
        var local = clock.GetLocalNow();
        var today = new DateTimeOffset(local.Date, local.Offset).UtcDateTime;
        var events = db.AuditEvents.AsNoTracking();
        var changes = events.Where(AuditActions.IsChange).Where(e => e.Action != AuditAction.Prune);
        var (newest, _) = await AuditSaves.PageAsync(changes, null, 1, cancellationToken);
        var named = newest.Count > 0 ? await names.ReadAsync(newest[0], [newest[0][0].UserId], cancellationToken) : null;
        return new OverviewAuditResponse(
            await AuditSaves.CountAsync(changes.Where(e => e.At >= week), cancellationToken),
            await events.CountAsync(e => e.Action == AuditAction.SignIn && e.At >= today, cancellationToken),
            await events.CountAsync(e => (e.Action == AuditAction.WrongPassword || e.Action == AuditAction.SignInRefused || (e.Action == AuditAction.Lockout && !e.Changes.Contains("\"already\""))) && e.At >= week, cancellationToken),
            await events.CountAsync(e => e.Action == AuditAction.Lockout && !e.Changes.Contains("\"already\"") && e.At >= week, cancellationToken),
            keptDays,
            named is null ? null : new AuditSaveResponse(newest[0][0].At, newest[0][0].UserId, newest[0][0].UserName, [.. newest[0].Select(e => named.Event(e))]),
            named?.Records ?? [],
            named?.Accounts ?? []);
    }
~~~~

Create `src/Vitals.Api/Audit/AuditCleanupJob.cs`:

~~~~csharp
using Vitals.Data.Audit;

namespace Vitals.Api.Audit;

/// <summary>
/// The audit log's daily clean-up (the audit history spec, 3.4), as a hosted service on every server: at start and then
/// every <see cref="PollEvery"/> it asks whether today's clean-up is due (<see cref="AuditCleanup.RunDueAsync"/>: after
/// 02:00 in this server's time zone, not yet run today); the server that takes the lease runs it, the others find it done.
/// A failure is logged and the next poll tries again.
/// </summary>
public sealed class AuditCleanupJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AuditCleanupJob> logger) : BackgroundService
{
    public static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(10);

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
                logger.LogError(ex, "The audit log's clean-up of old sign-in activity failed; it tries again in {Minutes} minutes.", PollEvery.TotalMinutes);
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

    /// <summary>Runs today's clean-up when it is due and this server takes it: what it removed, or null.</summary>
    public async Task<AuditCleanupResult?> RunDueAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AuditCleanup>().RunDueAsync(Environment.MachineName, cancellationToken);
    }
}
~~~~

In `src/Vitals.Api/Audit/AuditLog.cs`, replace:

~~~~csharp
using Vitals.Data;

~~~~

with:

~~~~csharp
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Settings;

~~~~

In `src/Vitals.Api/Audit/AuditLog.cs`, replace:

~~~~csharp
/// </summary>
public sealed class AuditLog(VitalsDbContext db, AuditNames names)
{
    /// <summary>A page of the saves that match <paramref name="filter"/>, older than <paramref name="before"/> when it is set.</summary>
~~~~

with:

~~~~csharp
/// </summary>
public sealed class AuditLog(VitalsDbContext db, AuditNames names, TimeProvider clock)
{
    /// <summary>What keeping sign-in activity for <paramref name="days"/> (the saved period when null) would remove now.</summary>
    public async Task<OperationResult<AuditRetentionResponse>> RetentionAsync(int? days, CancellationToken cancellationToken = default)
    {
        if (days is < SettingsService.MinSignInRetentionDays or > SettingsService.MaxSignInRetentionDays)
        {
            return OperationResult<AuditRetentionResponse>.Invalid("days", "Use a whole number of days from 30 to 3,650.");
        }

        var kept = await SettingsService.SignInRetentionDaysAsync(db, cancellationToken);
        var asked = days ?? kept;
        var before = clock.GetUtcNow().UtcDateTime.AddDays(-asked);
        return OperationResult<AuditRetentionResponse>.Ok(new AuditRetentionResponse(
            asked,
            kept,
            before,
            await db.AuditEvents.AsNoTracking().Where(AuditActions.IsSignInActivity).CountAsync(e => e.At < before, cancellationToken),
            await db.AuditEvents.AsNoTracking().MinAsync(e => (DateTime?)e.At, cancellationToken),
            AuditCleanup.RunAt));
    }

    /// <summary>A page of the saves that match <paramref name="filter"/>, older than <paramref name="before"/> when it is set.</summary>
~~~~

In `src/Vitals.Api/Audit/AuditWords.cs`, replace:

~~~~csharp
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [ExportThemeService.ThemeKey] = "Export theme",
~~~~

with:

~~~~csharp
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [SettingsService.SignInRetentionDaysKey] = "Keep sign-in activity for",
        [ExportThemeService.ThemeKey] = "Export theme",
~~~~

In `src/Vitals.Api/Contracts/AdminContracts.cs`, replace:

~~~~csharp
public sealed record OverviewSignInResponse(Vitals.Data.Settings.AuthMode Mode, int Active, int Linked, SignInMomentResponse? LastMicrosoftSignIn, OverviewChangeResponse? LastChange);

/// <summary>
~~~~

with:

~~~~csharp
public sealed record OverviewSignInResponse(Vitals.Data.Settings.AuthMode Mode, int Active, int Linked, SignInMomentResponse? LastMicrosoftSignIn, OverviewChangeResponse? LastChange);

/// <summary>The Audit log's row (sub-project 7, choice 8): its readouts, and its newest change.</summary>
/// <param name="ChangesLast7Days">Saves in the last 7 days that were changes (not sign-in activity or the clean-up).</param>
/// <param name="SignInsToday">Sign-ins since midnight, in the server's time zone.</param>
/// <param name="FailedLast7Days">Wrong passwords, lockouts and refused sign-ins in the last 7 days.</param>
/// <param name="LockoutsLast7Days">Of those, the lockouts.</param>
/// <param name="KeptDays">How many days sign-in activity is kept.</param>
/// <param name="Newest">The newest change, as the Audit log shows it; null when there is none.</param>
public sealed record OverviewAuditResponse(
    int ChangesLast7Days,
    int SignInsToday,
    int FailedLast7Days,
    int LockoutsLast7Days,
    int KeptDays,
    AuditSaveResponse? Newest,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

/// <summary>
~~~~

In `src/Vitals.Api/Contracts/AdminContracts.cs`, replace:

~~~~csharp
    OverviewRemindersResponse Reminders,
    DateTime At);
~~~~

with:

~~~~csharp
    OverviewRemindersResponse Reminders,
    OverviewAuditResponse Audit,
    DateTime At);
~~~~

In `src/Vitals.Api/Contracts/AuditContracts.cs`, replace:

~~~~csharp
    int Matching,
    DateTime? Next,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

~~~~

with:

~~~~csharp
    int Matching,
    DateTime? Next,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

/// <summary>
/// How long sign-in activity is kept (the audit history spec, 3.4; choice 8), and what keeping it for <see cref="Days"/>
/// would remove: the Settings page's estimate before a shorter period is saved.
/// </summary>
/// <param name="Days">The period asked about.</param>
/// <param name="KeptDays">The period saved now.</param>
/// <param name="Before">The cut-off keeping <see cref="Days"/> would use now: sign-in activity saved before it goes.</param>
/// <param name="Removes">How many sign-in events are older than <see cref="Before"/>.</param>
/// <param name="FirstAt">When the oldest event in the log was saved.</param>
/// <param name="RunsAt">When the daily clean-up runs, in the server's time zone.</param>
public sealed record AuditRetentionResponse(int Days, int KeptDays, DateTime Before, int Removes, DateTime? FirstAt, TimeOnly RunsAt);

~~~~

In `src/Vitals.Api/Contracts/ReferenceDataContracts.cs`, replace:

~~~~csharp
/// <param name="PublicAddressConfigured">The server's configuration sets the public address, so a save leaves it as it is.</param>
/// <param name="Version">Send it back when updating.</param>
public sealed record SettingsResponse(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows, string? OrganizationName, string? PublicAddress, bool PublicAddressConfigured, long Version)
{
~~~~

with:

~~~~csharp
/// <param name="PublicAddressConfigured">The server's configuration sets the public address, so a save leaves it as it is.</param>
/// <param name="SignInRetentionDays">How many days sign-in activity is kept in the audit log (30 to 3,650).</param>
/// <param name="Version">Send it back when updating.</param>
public sealed record SettingsResponse(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows, string? OrganizationName, string? PublicAddress, bool PublicAddressConfigured, int SignInRetentionDays, long Version)
{
~~~~

In `src/Vitals.Api/Contracts/ReferenceDataContracts.cs`, replace:

~~~~csharp
            snapshot.PublicAddressConfigured,
            snapshot.Version);
~~~~

with:

~~~~csharp
            snapshot.PublicAddressConfigured,
            snapshot.Values.SignInRetentionDays,
            snapshot.Version);
~~~~

In `src/Vitals.Api/Contracts/ReferenceDataContracts.cs`, replace:

~~~~csharp

    public required long ExpectedVersion { get; init; }

    public AppSettingsValues ToValues() => new(DefaultReviewCycleDays, ExpiryReminderWindows, OrganizationName, PublicAddress);
}
~~~~

with:

~~~~csharp

    /// <summary>"Keep sign-in activity for", in days: 30 to 3,650. Left out, it stays as it is.</summary>
    public int? SignInRetentionDays { get; init; }

    public required long ExpectedVersion { get; init; }

    /// <param name="keptDays">The days sign-in activity is kept for now, kept when the request leaves them out.</param>
    public AppSettingsValues ToValues(int keptDays) => new(DefaultReviewCycleDays, ExpiryReminderWindows, OrganizationName, PublicAddress, SignInRetentionDays ?? keptDays);
}
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp

        api.MapGet("/audit/export.csv", async (
~~~~

with:

~~~~csharp

        api.MapGet("/audit/retention", async (AuditLog log, CancellationToken cancellationToken, int? days = null) =>
                ApiResults.Ok(await log.RetentionAsync(days, cancellationToken)))
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<AuditRetentionResponse>()
            .ProducesValidationProblem()
            .WithName("GetAuditRetention")
            .WithSummary("How long sign-in activity is kept (Settings' \"Keep sign-in activity for\"), and how many sign-in events keeping it for days (30 to 3,650; the saved period unless given) would remove now: what the next daily clean-up would remove after a save. Changes are kept for good.");

        api.MapGet("/audit/export.csv", async (
~~~~

In `src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs`, replace:

~~~~csharp
        settings.MapPut("", async (UpdateSettingsRequest request, SettingsService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpdateAsync(request.ToValues(), request.ExpectedVersion, cancellationToken), SettingsResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
~~~~

with:

~~~~csharp
        settings.MapPut("", async (UpdateSettingsRequest request, SettingsService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpdateAsync(request.ToValues((await service.GetAsync(cancellationToken)).Values.SignInRetentionDays), request.ExpectedVersion, cancellationToken), SettingsResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddSingleton<ReminderJob>();
if (!BuildTimeDocument.IsGenerating)
~~~~

with:

~~~~csharp
builder.Services.AddSingleton<ReminderJob>();
builder.Services.AddSingleton<AuditCleanupJob>();
if (!BuildTimeDocument.IsGenerating)
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
    builder.Services.AddHostedService(services => services.GetRequiredService<ReminderJob>());
    builder.Services.AddHostedService<BulkExportSweeper>();
~~~~

with:

~~~~csharp
    builder.Services.AddHostedService(services => services.GetRequiredService<ReminderJob>());
    builder.Services.AddHostedService(services => services.GetRequiredService<AuditCleanupJob>());
    builder.Services.AddHostedService<BulkExportSweeper>();
~~~~

In `src/Vitals.Api/Users/UserActivity.cs`, replace:

~~~~csharp
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [ExportThemeService.ThemeKey] = "Export theme",
~~~~

with:

~~~~csharp
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [SettingsService.SignInRetentionDaysKey] = "Keep sign-in activity for",
        [ExportThemeService.ThemeKey] = "Export theme",
~~~~

In `src/Vitals.Api/Users/UserActivity.cs`, replace:

~~~~csharp
        SettingsService.ExpiryReminderWindowsKey,
        ExportThemeService.ThemeKey,
~~~~

with:

~~~~csharp
        SettingsService.ExpiryReminderWindowsKey,
        SettingsService.SignInRetentionDaysKey,
        ExportThemeService.ThemeKey,
~~~~

Create `src/Vitals.Data/Audit/AuditCleanup.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Data.Audit;

/// <summary>What a clean-up removed: how many sign-in events, saved before when, with the period it kept.</summary>
public sealed record AuditCleanupResult(int Removed, DateTime Before, int Days);

/// <summary>
/// The daily clean-up of sign-in activity (the audit history spec, 3.4): once a day, after <see cref="RunAt"/> in the
/// server's time zone, one server removes the sign-in events (sign-ins, sign-outs, wrong passwords, lockouts and refused
/// sign-ins) older than "Keep sign-in activity for", and writes one event saying how many it removed and the cut-off,
/// when it removed any. Changes are never removed. One server runs it: it holds a lease (a counter holding when the
/// lease ends, taken by a conditional update, as moving attachments does), and the day it last ran is kept, so the
/// others find it done.
/// </summary>
public sealed class AuditCleanup(VitalsDbContext db, TimeProvider clock, ILogger<AuditCleanup> logger)
{
    /// <summary>The counter holding when the current lease ends (in ticks; 0 when nobody holds it).</summary>
    public const string LeaseCounter = "Audit:CleanupLease";

    /// <summary>The counter holding the last day the clean-up ran (its day number in the server's time zone).</summary>
    public const string DayCounter = "Audit:CleanupDay";

    /// <summary>Who the clean-up's event is by: VITALS, on its own.</summary>
    public const string Actor = "System";

    /// <summary>When it runs each day, in the server's time zone.</summary>
    public static readonly TimeOnly RunAt = new(2, 0);

    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Runs today's clean-up when it is due and this server takes the lease: what it removed, or null when there was
    /// nothing to run here (not yet 02:00, already done today, or another server holds the lease).
    /// </summary>
    public async Task<AuditCleanupResult?> RunDueAsync(string server, CancellationToken cancellationToken = default)
    {
        var local = clock.GetLocalNow();
        if (TimeOnly.FromDateTime(local.DateTime) < RunAt)
        {
            return null;
        }

        long today = DateOnly.FromDateTime(local.DateTime).DayNumber;
        if (await DayAsync(cancellationToken) >= today || await TakeLeaseAsync(cancellationToken) is not { } lease)
        {
            return null;
        }

        try
        {
            // Again under the lease: another server may have finished today's meanwhile.
            if (await DayAsync(cancellationToken) >= today)
            {
                return null;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var result = await RemoveAsync(server, cancellationToken);
            if (await db.Counters.Where(c => c.Name == DayCounter).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, today), cancellationToken) == 0)
            {
                db.Counters.Add(new CounterEntity { Name = DayCounter, Value = today });
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally
        {
            await ReleaseLeaseAsync(lease);
        }
    }

    /// <summary>
    /// Removes the sign-in events older than the period Settings keeps them for, and when it removed any, writes the event
    /// that says so.
    /// </summary>
    public async Task<AuditCleanupResult> RemoveAsync(string server, CancellationToken cancellationToken = default)
    {
        var days = await SettingsService.SignInRetentionDaysAsync(db, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var before = now.AddDays(-days);
        var removed = await db.AuditEvents.Where(AuditActions.IsSignInActivity).Where(e => e.At < before).ExecuteDeleteAsync(cancellationToken);
        if (removed > 0)
        {
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = now,
                UserId = null,
                UserName = Actor,
                EntityType = AuditEntityTypes.AuditLog,
                EntityId = "sign-in-activity",
                Action = AuditAction.Prune,
                Changes = new JsonObject { ["removed"] = removed, ["before"] = before, ["days"] = days, ["server"] = server }.ToJsonString(VitalsJson.Options),
            });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("The audit log's clean-up removed {Removed} sign-in events from before {Before:u}.", removed, before);
        }

        return new AuditCleanupResult(removed, before, days);
    }

    private async Task<long> DayAsync(CancellationToken cancellationToken) =>
        await db.Counters.AsNoTracking().Where(c => c.Name == DayCounter).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken) ?? 0;

    private async Task<long?> TakeLeaseAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcTicks;
        var held = await db.Counters.AsNoTracking().Where(c => c.Name == LeaseCounter).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken);
        if (held > now)
        {
            return null;
        }

        var lease = NewLease();
        if (held is null)
        {
            db.Counters.Add(new CounterEntity { Name = LeaseCounter, Value = lease });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another server took it first.
                db.ChangeTracker.Clear();
                return null;
            }

            db.ChangeTracker.Clear();
            return lease;
        }

        return await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == held).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, lease), cancellationToken) == 0
            ? null
            : lease;
    }

    /// <summary>Lets another server take the lease at once (when it is still this one's).</summary>
    private async Task ReleaseLeaseAsync(long lease)
    {
        try
        {
            await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == lease).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, 0L), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The lease on the audit log's clean-up could not be given back; another server takes over when it runs out.");
        }
    }

    /// <summary>When a lease taken now ends, in ticks, with a random part below a millisecond so two servers never hold the same value.</summary>
    private long NewLease()
    {
        var until = (clock.GetUtcNow() + LeaseLength).UtcTicks;
        return until - (until % TimeSpan.TicksPerMillisecond) + Random.Shared.NextInt64(1, TimeSpan.TicksPerMillisecond);
    }
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddSingleton<DiskAttachmentStore>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AuditCleanup>();
        services.TryAddSingleton<DiskAttachmentStore>();
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
/// reminder windows, the organization's name (shown on the sign-in page, the dashboard and every record's plate, and the
/// export theme's default) and the public address (the bare origin every link in an email starts with). A name or an
/// address left out is null: saving null clears it.
/// </summary>
public sealed record AppSettingsValues(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows, string? OrganizationName = null, string? PublicAddress = null);

~~~~

with:

~~~~csharp
/// reminder windows, the organization's name (shown on the sign-in page, the dashboard and every record's plate, and the
/// export theme's default), the public address (the bare origin every link in an email starts with) and how many days
/// sign-in activity is kept in the audit log (the audit history spec, 3.4). A name or an address left out is null:
/// saving null clears it.
/// </summary>
public sealed record AppSettingsValues(
    int DefaultReviewCycleDays,
    IReadOnlyList<int> ExpiryReminderWindows,
    string? OrganizationName = null,
    string? PublicAddress = null,
    int SignInRetentionDays = SettingsService.DefaultSignInRetentionDays);

~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
    public const string PublicAddressKey = "PublicAddress";
    public const string InternalKeyPrefix = "Seed:";
~~~~

with:

~~~~csharp
    public const string PublicAddressKey = "PublicAddress";
    public const string SignInRetentionDaysKey = "SignInRetentionDays";
    public const string InternalKeyPrefix = "Seed:";
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
    public const int MaxAddressLength = 500;

~~~~

with:

~~~~csharp
    public const int MaxAddressLength = 500;

    /// <summary>"Keep sign-in activity for": 30 to 3,650 days, 365 unless changed (the audit history spec, 3.4).</summary>
    public const int MinSignInRetentionDays = 30;
    public const int MaxSignInRetentionDays = 3650;
    public const int DefaultSignInRetentionDays = 365;

~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
            .AsNoTracking()
            .Where(s => s.Key == DefaultReviewCycleDaysKey || s.Key == ExpiryReminderWindowsKey || s.Key == OrganizationNameKey || s.Key == PublicAddressKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);
~~~~

with:

~~~~csharp
            .AsNoTracking()
            .Where(s => s.Key == DefaultReviewCycleDaysKey || s.Key == ExpiryReminderWindowsKey || s.Key == OrganizationNameKey || s.Key == PublicAddressKey || s.Key == SignInRetentionDaysKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
        var address = TryRead<string>(stored, PublicAddressKey, out var storedAddress) && Address(storedAddress, out var addressError) is { } valid && addressError is null ? valid : null;
        return new AppSettingsValues(days, windows, string.IsNullOrEmpty(name) ? null : name, address);
    }
~~~~

with:

~~~~csharp
        var address = TryRead<string>(stored, PublicAddressKey, out var storedAddress) && Address(storedAddress, out var addressError) is { } valid && addressError is null ? valid : null;
        var kept = TryRead<int>(stored, SignInRetentionDaysKey, out var storedKept) && RetentionErrors(storedKept).Count == 0 ? storedKept : DefaultSignInRetentionDays;
        return new AppSettingsValues(days, windows, string.IsNullOrEmpty(name) ? null : name, address, kept);
    }
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
        (await GetAsync(cancellationToken)).Values.DefaultReviewCycleDays;

    /// <summary>
~~~~

with:

~~~~csharp
        (await GetAsync(cancellationToken)).Values.DefaultReviewCycleDays;

    /// <summary>How many days sign-in activity is kept: the daily clean-up removes what is older.</summary>
    public static async Task<int> SignInRetentionDaysAsync(VitalsDbContext db, CancellationToken cancellationToken = default) =>
        (await ReadValuesAsync(db, cancellationToken)).SignInRetentionDays;

    /// <summary>
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
        ArgumentNullException.ThrowIfNull(values);
        var errors = CycleErrors(values.DefaultReviewCycleDays).Concat(WindowErrors(values.ExpiryReminderWindows)).ToList();
        var name = values.OrganizationName?.Trim();
~~~~

with:

~~~~csharp
        ArgumentNullException.ThrowIfNull(values);
        var errors = CycleErrors(values.DefaultReviewCycleDays).Concat(WindowErrors(values.ExpiryReminderWindows)).Concat(RetentionErrors(values.SignInRetentionDays)).ToList();
        var name = values.OrganizationName?.Trim();
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp
        await UpsertAsync(OrganizationNameKey, string.IsNullOrEmpty(name) ? null : JsonSerializer.Serialize(name), cancellationToken);
        if (!configured)
~~~~

with:

~~~~csharp
        await UpsertAsync(OrganizationNameKey, string.IsNullOrEmpty(name) ? null : JsonSerializer.Serialize(name), cancellationToken);
        if (values.SignInRetentionDays != before.SignInRetentionDays)
        {
            // Stored only once it is changed, so a save that keeps 365 doesn't record it as a change.
            await UpsertAsync(SignInRetentionDaysKey, JsonSerializer.Serialize(values.SignInRetentionDays), cancellationToken);
        }
        if (!configured)
~~~~

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

~~~~csharp

    private static List<FieldError> CycleErrors(int days) =>
~~~~

with:

~~~~csharp

    private static List<FieldError> RetentionErrors(int days) =>
        days is < MinSignInRetentionDays or > MaxSignInRetentionDays
            ? [new FieldError("signInRetentionDays", "Use a whole number of days from 30 to 3,650.")]
            : [];

    private static List<FieldError> CycleErrors(int days) =>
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
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   997, Skipped:     0, Total:   997
Passed!  - Failed:     0, Passed:  1075, Skipped:     0, Total:  1075
~~~~

- [ ] **Step 5: Regenerate the client's types; the overview and the settings in its tests**

The overview now has `audit`, and the settings `signInRetentionDays`: the client's tests build both.

In `client/src/app/admin/settings-page.spec.ts`, replace:

~~~~ts
function settings(overrides: Partial<Settings> = {}): Settings {
  return { defaultReviewCycleDays: 365, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT', publicAddress: 'https://vitals.riverton.example', publicAddressConfigured: false, version: 4, ...overrides };
}
~~~~

with:

~~~~ts
function settings(overrides: Partial<Settings> = {}): Settings {
  return { defaultReviewCycleDays: 365, expiryReminderWindows: [30, 14, 7], organizationName: 'Riverton County IT', publicAddress: 'https://vitals.riverton.example', publicAddressConfigured: false, signInRetentionDays: 365, version: 4, ...overrides };
}
~~~~

In `client/src/app/admin/testing.ts`, replace:

~~~~ts
    },
    at: at(10, 3, 14, 32),
~~~~

with:

~~~~ts
    },
    audit: { changesLast7Days: 146, signInsToday: 9, failedLast7Days: 4, lockoutsLast7Days: 1, keptDays: 365, newest: null, records: [], accounts: [] },
    at: at(10, 3, 14, 32),
~~~~

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1074 passed (1074)
All files pass linting.
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/admin/settings-page.spec.ts client/src/app/admin/testing.ts client/src/app/api/schema.d.ts src/Vitals.Api/Admin/AdminOverview.cs src/Vitals.Api/Audit/AuditCleanupJob.cs
git add src/Vitals.Api/Audit/AuditLog.cs src/Vitals.Api/Audit/AuditWords.cs src/Vitals.Api/Contracts/AdminContracts.cs src/Vitals.Api/Contracts/AuditContracts.cs src/Vitals.Api/Contracts/ReferenceDataContracts.cs
git add src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs src/Vitals.Api/Program.cs src/Vitals.Api/Users/UserActivity.cs src/Vitals.Data/Audit/AuditCleanup.cs
git add src/Vitals.Data/ServiceCollectionExtensions.cs src/Vitals.Data/Settings/SettingsService.cs tests/Vitals.Api.Tests/AdminOverviewTests.cs tests/Vitals.Api.Tests/AuditRetentionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git add tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/SettingsEndpointsTests.cs tests/Vitals.Data.Tests/Audit/AuditCleanupTests.cs tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs
git commit -q -F - <<'EOF'
feat(api): keep sign-in activity for a period, the daily clean-up under a lease, the estimate and the overview's audit row

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: The person by user name, VITALS in a history, and records named in link fields

Decisions 178 to 180. The screens' addresses name a person by user name (`person=dwhitfield`): `GET audit/saves`, `GET audit/export.csv` and `GET records/{id}/history` take `userName` (an account nobody has matches nothing), and the history takes `who`. A link field's target is named, as a link's are.

**Files:**
- Modify: `src/Vitals.Api/Audit/AuditLogFilter.cs`, `src/Vitals.Api/Audit/AuditNames.cs`, `src/Vitals.Api/Audit/RecordHistory.cs`, `src/Vitals.Api/Endpoints/AuditEndpoints.cs`
- Test: `tests/Vitals.Api.Tests/AuditPeopleTests.cs` (new)

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/AuditPeopleTests.cs`:

~~~~csharp
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The person filter as the screens' addresses say it (<c>person=dwhitfield</c>, the audit history spec, 3.1 and 3.2):
/// by user name, or VITALS; and the records a link field points at, named.
/// </summary>
public class AuditPeopleTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_log_and_a_history_filter_by_user_name_and_a_history_by_vitals()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("people"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var system = await session.CreateSystemAsync(templates.System);
        var admin = await ApiSession.AdminAsync(factory);

        var byName = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit/saves?userName={editor.UserName!.ToUpperInvariant()}&area=records"))!;
        var nobody = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/saves?userName=nobody-at-all"))!;
        var history = (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/history?userName={editor.UserName}"))!;
        var vitals = (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/history?who=automatic"))!;

        Assert.Equal(system.Id().ToString(), Assert.Single(byName["saves"]!.AsArray())!["events"]![0]!["entityId"]!.GetValue<string>());
        Assert.Empty(nobody["saves"]!.AsArray());
        Assert.Single(history["saves"]!.AsArray());
        Assert.Empty(vitals["saves"]!.AsArray());
    }

    [Fact]
    public async Task The_record_a_link_field_points_at_is_named()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var upstream = await editor.CreateSystemAsync(templates.System, RecordApi.UniqueName("Riverton ERP"));
        var request = RecordApi.NewSystem(templates.System);
        request["values"] = new JsonObject { ["upstream"] = new JsonObject { ["recordId"] = upstream.Id() } };
        request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "upstream", ["section"] = "vendor", ["label"] = "Upstream system", ["type"] = "recordLink" });
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", request)).JsonAsync();

        var history = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/history"))!;

        Assert.Contains(upstream["name"]!.GetValue<string>(), history["records"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()));
        var field = Assert.Single(history["saves"]![0]!["events"]![0]!["fields"]!.AsArray(), f => f!["key"]!.GetValue<string>() == "upstream")!;
        Assert.Equal(("Upstream system", "recordLink"), (field["label"]!.GetValue<string>(), field["type"]!.GetValue<string>()));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~AuditPeopleTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2
~~~~

- [ ] **Step 3: The user name, who, and link fields' targets**

In `src/Vitals.Api/Audit/AuditLogFilter.cs`, replace:

~~~~csharp
    public Guid? UserId { get; init; }

~~~~

with:

~~~~csharp
    public Guid? UserId { get; init; }

    /// <summary>Who acted, by user name, as the screens' addresses say it (<c>person=dwhitfield</c>): an account nobody has matches nothing.</summary>
    public string? UserName { get; init; }

~~~~

In `src/Vitals.Api/Audit/AuditLogFilter.cs`, replace:

~~~~csharp

        events = Who switch
~~~~

with:

~~~~csharp

        if (!string.IsNullOrWhiteSpace(UserName))
        {
            var normalized = UserName.Trim().ToUpperInvariant();
            var account = await db.Users.AsNoTracking().Where(u => u.NormalizedUserName == normalized).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken) ?? Guid.Empty;
            events = events.Where(e => e.UserId == account);
        }

        events = Who switch
~~~~

In `src/Vitals.Api/Audit/AuditNames.cs`, replace:

~~~~csharp
            .Concat(events.Where(e => RecordTypes.Contains(e.EntityType)).SelectMany(e => Guids(changes[e.Id], "parentComponentId")))
            .ToHashSet();
~~~~

with:

~~~~csharp
            .Concat(events.Where(e => RecordTypes.Contains(e.EntityType)).SelectMany(e => Guids(changes[e.Id], "parentComponentId")))
            .Concat(events.Where(e => RecordTypes.Contains(e.EntityType)).SelectMany(e => LinkedRecords(changes[e.Id])))
            .ToHashSet();
~~~~

In `src/Vitals.Api/Audit/AuditNames.cs`, replace:

~~~~csharp
    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

~~~~

with:

~~~~csharp
    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    /// <summary>The records a record's link fields point at, before and after (so a reference is said by its name).</summary>
    private static IEnumerable<Guid> LinkedRecords(JsonObject changes)
    {
        foreach (var (_, pair) in changes["document"]?["values"] as JsonObject ?? [])
        {
            foreach (var side in new[] { pair?["old"], pair?["new"] })
            {
                var items = side is JsonArray list ? list.OfType<JsonObject>() : side is JsonObject one ? [one] : [];
                foreach (var item in items)
                {
                    if (item["recordId"] is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id))
                    {
                        yield return id;
                    }
                }
            }
        }
    }

~~~~

In `src/Vitals.Api/Audit/RecordHistory.cs`, replace:

~~~~csharp
        Guid? userId,
        DateTime? from,
~~~~

with:

~~~~csharp
        Guid? userId,
        string? userName,
        string? who,
        DateTime? from,
~~~~

In `src/Vitals.Api/Audit/RecordHistory.cs`, replace:

~~~~csharp

        var filter = AuditLogFilter.Parse(null, null, userId, null, null, from, to);
        errors.AddRange(filter.Errors);
~~~~

with:

~~~~csharp

        var filter = AuditLogFilter.Parse(null, null, userId, who, null, from, to);
        errors.AddRange(filter.Errors);
~~~~

In `src/Vitals.Api/Audit/RecordHistory.cs`, replace:

~~~~csharp
            .Where(e => (e.RecordId != null && scope.Contains(e.RecordId.Value)) || (e.EntityType == AuditEntityTypes.Link && incoming.Contains(e.EntityId)));
        var filtered = await filter.Value!.ApplyAsync(kinds.Count > 0 ? history.Where(Of(kinds, recordId)) : history, db, cancellationToken);

~~~~

with:

~~~~csharp
            .Where(e => (e.RecordId != null && scope.Contains(e.RecordId.Value)) || (e.EntityType == AuditEntityTypes.Link && incoming.Contains(e.EntityId)));
        var filtered = await (filter.Value! with { UserName = userName }).ApplyAsync(kinds.Count > 0 ? history.Where(Of(kinds, recordId)) : history, db, cancellationToken);

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
    public const string FiltersDescription =
        " Filters: area (records, templates, users, lookups, settings, signIn, exports), action (one or more, repeated or comma-separated), userId (who acted), "
        + "who (automatic: VITALS on its own; noAccount: a user name nobody has, or a Microsoft sign-in that matched no account), "
~~~~

with:

~~~~csharp
    public const string FiltersDescription =
        " Filters: area (records, templates, users, lookups, settings, signIn, exports), action (one or more, repeated or comma-separated), userId or userName (who acted), "
        + "who (automatic: VITALS on its own; noAccount: a user name nobody has, or a Microsoft sign-in that matched no account), "
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    Guid? userId = null,
                    DateTime? from = null,
~~~~

with:

~~~~csharp
                    Guid? userId = null,
                    string? userName = null,
                    string? who = null,
                    DateTime? from = null,
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    int take = AuditSaves.DefaultTake) =>
                ApiResults.Ok(await history.GetAsync(recordId, kind, userId, from, to, Utc(before), take, cancellationToken)))
            .WithTags("Audit")
~~~~

with:

~~~~csharp
                    int take = AuditSaves.DefaultTake) =>
                ApiResults.Ok(await history.GetAsync(recordId, kind, userId, userName, who, from, to, Utc(before), take, cancellationToken)))
            .WithTags("Audit")
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
            .WithDescription(ChangesDescription)
            .WithSummary("A system's or component's history for everyone who can read it: its own events and those of everything under it (components, archived ones too; knowledge entries; attachments; links from it and to it; reviews; secret values set, cleared and viewed, never the values; exports), grouped by save, newest first, a page at a time (take, at most 100; before: the page's next). Filters: kind (record, components, knowledge, attachments, links, reviews, secrets, exports; one or more), userId, from (inclusive) and to (exclusive), in UTC. With how many saves each kind has, and who made them.");

~~~~

with:

~~~~csharp
            .WithDescription(ChangesDescription)
            .WithSummary("A system's or component's history for everyone who can read it: its own events and those of everything under it (components, archived ones too; knowledge entries; attachments; links from it and to it; reviews; secret values set, cleared and viewed, never the values; exports), grouped by save, newest first, a page at a time (take, at most 100; before: the page's next). Filters: kind (record, components, knowledge, attachments, links, reviews, secrets, exports; one or more), userId or userName (who acted), who (automatic: VITALS on its own), from (inclusive) and to (exclusive), in UTC. With how many saves each kind has, and who made them.");

~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    CancellationToken cancellationToken,
                    string? area = null,
                    [FromQuery] string[]? action = null,
                    Guid? userId = null,
                    string? who = null,
                    string? q = null,
                    DateTime? from = null,
~~~~

with:

~~~~csharp
                    CancellationToken cancellationToken,
                    string? area = null,
                    [FromQuery] string[]? action = null,
                    Guid? userId = null,
                    string? userName = null,
                    string? who = null,
                    string? q = null,
                    DateTime? from = null,
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    return filter.IsOk
                        ? ApiResults.Ok(await log.SavesAsync(filter.Value, Utc(before), take, cancellationToken))
                        : ApiResults.Problem(filter);
~~~~

with:

~~~~csharp
                    return filter.IsOk
                        ? ApiResults.Ok(await log.SavesAsync(filter.Value with { UserName = userName }, Utc(before), take, cancellationToken))
                        : ApiResults.Problem(filter);
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp
                    Guid? userId = null,
                    string? who = null,
~~~~

with:

~~~~csharp
                    Guid? userId = null,
                    string? userName = null,
                    string? who = null,
~~~~

In `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, replace:

~~~~csharp

                    await csv.WriteAsync(context.Response, filter.Value, context.RequestAborted);
                    return Results.Empty;
~~~~

with:

~~~~csharp

                    await csv.WriteAsync(context.Response, filter.Value with { UserName = userName }, context.RequestAborted);
                    return Results.Empty;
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
Passed!  - Failed:     0, Passed:   595, Skipped:     0, Total:   595
Passed!  - Failed:     0, Passed:   997, Skipped:     0, Total:   997
Passed!  - Failed:     0, Passed:  1077, Skipped:     0, Total:  1077
~~~~

- [ ] **Step 5: Regenerate the client's types, and run its tests, lint and build**

Run:

~~~~bash
(cd client && npm run generate:api > /dev/null 2>&1; npm run check:api 2>&1 | tail -1)
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR" | sed -E "s/ +\| +[0-9.]+ kB *$//")
~~~~

Expected:

~~~~text
src/app/api/schema.d.ts matches the API.
      Tests  1074 passed (1074)
All files pass linting.
                    | Initial total          | 536.40 kB
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Audit/AuditLogFilter.cs src/Vitals.Api/Audit/AuditNames.cs src/Vitals.Api/Audit/RecordHistory.cs src/Vitals.Api/Endpoints/AuditEndpoints.cs
git add tests/Vitals.Api.Tests/AuditPeopleTests.cs
git commit -q -F - <<'EOF'
feat(api): the person filter by user name, VITALS in a history, and records named in link fields

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Next

Plan 2, `2026-10-10-audit-history-2-history-view.md`: the History view under a record's plate, with words marked.
