# VITALS sub-project 5a, plan 1: the dashboard's API. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 5a's server side (spec 5 section 3 "5a", and sections 4 to 6 where they apply to it): `GET dashboard` answers the dashboard's four panels for everyone who can read, each paged on its own and counted. **Expiring soon:** certificates, secrets and watched dates that expire within 90 days or have expired, soonest first, each with its days left and severity (critical within 7 days or past, warning within 30, upcoming within 90), its system › component, kind, owner and first internal support contact. **Needs review:** records past their review date, most overdue first, then, with the person's review threshold, records not reviewed in that many days, each with its age against its class's cycle. **Incomplete:** records with required fields left empty (which ones), systems without an owner email and systems with no knowledge entries, each row saying what is missing. **Recently updated by you:** the signed-in person's latest change to each record, from the audit log. Archived records are left out. "Only mine" narrows the panels to records whose owner or internal support contact has the account's email, ignoring case, through a new `RecordContacts` projection, refreshed on every save and filled once for existing records; accounts get an email address in the users API. Plan 2 (`2026-10-08-sub-project-5a-2-dashboard-screens.md`) builds the screens on it.

**Architecture:**
- **Accounts (Task 1):** `email` in the users API (`POST users`, `PUT users/{id}`, `GET users`), set by Administrators.
- **Core (Task 2):** `RecordProjector` also reads a document's required fields left empty (`MissingField`) and its support contacts (`SupportContact`).
- **Data (Tasks 3 to 5):** two projections, `RecordContacts` (a record's owner and support contacts, emails lower case) and `MissingFields` (required fields left empty, with their labels), rebuilt with every save by `DashboardRows`; the `Dashboard` migration (both providers), which also indexes the audit log by person, record, time and action; `DashboardRowsPass`, which fills the projections once for records saved before them (at startup, under the startup lock); `DashboardService` (the four panels, Only mine, paging) and `DashboardChanges` (what a change was, in a few words), in the new `Vitals.Data/Dashboard`.
- **API (Task 6):** `GET dashboard` (Readers) with `mine`, `reviewThresholdDays` and each panel's page and page size; OpenAPI, `EndpointProtectionTests`, client types regenerated.

**Tech Stack:** .NET 10, EF Core 10 (SQLite and SQL Server), xUnit, as before. No new package.

**Spec:** spec 5 (`docs/superpowers/specs/2026-10-08-vitals-dashboard-reminders-design.md`) section 3 "5a", and sections 4 (architecture), 5 (errors and safety) and 6 (testing: "Dashboard") where they apply to 5a. **Samples (approved by Michael on 2026-10-08):** `docs/design-samples/sub-project-5/dashboard.html` (and `index.html`), from Direction A's Dashboard (`docs/design-samples/direction-a-nameplate.html`). **Earlier plans:** the 4b plan (`2026-10-07-sub-project-4b-search-screens.md`, "Next: sub-project 5") and the multi-server plans (`2026-10-07-multi-server-1-storage.md`, `-2-servers.md`).

**Out of scope here (5b):** reminders, the job, email, acknowledgements and their log, the Reminders settings page, a record's reminders history (spec 5 section 3 "5b"). The dashboard's rows carry what 5b needs to acknowledge an item (its record, field key and item id), and the screens leave room for Acknowledge (plan 2, Decision 92).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The four panels and their rules: expiring (sorted by date, expired included, days left, severity at 7, 30 and 90 days, system › component, kind, owner and first internal contact); needs review (past the review date, or not reviewed within the threshold; age against the class's cycle); incomplete (required fields empty, which ones; systems with no knowledge entries; systems without an owner email); recently updated by you (the audit log) (spec 5 section 3 "5a") | Task 5, Decisions 86 to 88 |
| Archived records are left out (spec 5 section 3) | Task 5 (a test archives a system and finds nothing of it in any panel) |
| Only mine: owner email or an internal support contact's email equal to the account's email, ignoring case; an account with no email gets the switch disabled (spec 5 section 3) | Tasks 1, 3 and 5, Decisions 82, 84 and 86; the switch in plan 2 |
| `GET dashboard?mine=&reviewThresholdDays=&page...` returns the four panels with counts (Readers) (spec 5 sections 3 and 4) | Task 6, Decision 90 |
| `RecordContacts` (record id, email lower-cased, internal), refreshed on every save, and a one-off pass for existing records (spec 5 section 3) | Tasks 3 and 4, Decisions 84 and 85 |
| One migration (spec 5 section 4) | 5a's own, `Dashboard` (Task 3); 5b adds its tables in its own (Decision 84) |
| Whether "Recently updated by you" needs an audit index on (user, time) (spec 5 section 8) | Yes: (person, record, time, action), in place of (person) (Task 3, Decision 88) |
| How "today" is defined (spec 5 section 8) | Today's UTC date, as review dates are (design log, Phase 2b; Decision 87) |
| Performance for hundreds of systems (the brief) | Task 5's test: 500 systems with four components each, the whole dashboard within a quarter of a second at the median (Decision 89) |
| The design log's note that systems without an owner should show as incomplete (Phase 2b) | Task 5 (`ownerEmail` gaps) |
| Tests: each panel's rules, Mine (owner and internal contact, ignoring case, an account with no email), the threshold, paging, archived records left out, `RecordContacts` refreshed on save; roles for the endpoint (spec 5 section 6) | Tasks 3 to 6 |
| An independent review of the plan and code while it was written: plan quality, the date and threshold rules, the Mine matching and performance (the brief) | Done; its findings are folded in (Decision 95) |
| Exit criteria are the plans' own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | Plan 2's "Sub-project 5a exit criteria" |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing the 4b plan's (65 to 81). Plan 2 continues with 91 to 94, and records 82 to 95 in `docs/design-log.md`.

82. **An account has an email address, set by Administrators** (Task 1). Identity's `Email` column was there but unused. `POST users` takes `email` (optional), `PUT users/{id}` must send it (as every member of a PUT; null or empty clears it), and `GET users` shows it; it is one address (`Validators.IsEmail`), at most 256 characters (Identity's column), trimmed, and set directly rather than with Identity's `SetEmailAsync`, which would change the security stamp and sign the person out everywhere. The dashboard reads it for the signed-in person and says it back (`email`, lower case), so the page knows whether Only mine can work without another field in `me`. *Why:* spec 5 section 3 matches "the account's email", and no account had one; single sign-on (sub-project 6) will supply it. `me` stays as it is, so the client's many test users need no new member.
83. **The projector reads what the dashboard needs** (Task 2). `RecordProjection` gains `MissingRequired` (key and label, in layout order, by the rule a save reports as `missingRequired`; a type this build doesn't know counts as filled when it has a value, as `DocumentProcessor` does) and `SupportContacts` (the core `supportContacts` list in its order: name, email in lower case invariant, internal or not; a contact needs a name or an email). *Why:* one place reads a document for every projection.
84. **Two projections, one migration** (Task 3). `RecordContacts` holds a record's owner (position 0, when it has an owner name or email) and support contacts (from position 1), with their role (owner, internal, external), name and email in lower case; `MissingFields` a record's required fields left empty, with their labels and places. Both carry the record's system, are rebuilt in the same SaveChanges as the record (create, update and template upgrade all store the document through `StoreDocumentAsync`), use Restrict foreign keys, and aren't audited (the record's save is, and the audit classification test lists them). 5a's migration is `Dashboard`; 5b adds `ReminderItems`, `ReminderDeliveries` and `ReminderRuns` in one of its own. *Why:* spec 5 asks for `RecordContacts` (and the owner's row makes the match exact on both databases whatever their collation); counting every record's empty required fields by reading every document would grow with the estate; each phase is one pull request.
85. **The one-off pass** (Task 4). `DashboardRowsPass` runs at every start, under the startup lock, right after the migrations, and does nothing once the counter `Dashboard:Rows` says it finished (version 1). It writes a system and its components in one SaveChanges; a save that meanwhile replaced rows the pass read makes it fail (those rows are gone), and the system is read again and written once more (a record that had no rows yet has nothing to collide on, so a save landing then could leave its rows twice until its next save: saves don't land during the pass unless a server on the older version still runs, which the README rules out, or an earlier pass failed); a record whose document or template version can't be read is logged and left without rows; a system that fails twice is logged and left for its records' next saves; the counter is set at the end. A failure is logged and never stops startup; the pass runs again at the next start. *Why:* spec 5 section 3; the review found that one bad record would otherwise stop the pass at every start, holding the lock.
86. **Only mine** (Task 5). The account's email, trimmed and lower case, is matched exactly against `RecordContacts.Email` for owners and internal contacts (never external ones). A record is the person's when it is one of those records, or a component of one (a component takes its system's people, as 5b's reminders will). The page's "N systems you own or support" counts the active systems with any of the person's active records, a component's included (an archived record's contacts match nothing). Only mine narrows Expiring soon (in the database), Needs review (in the database) and Incomplete (in memory, with a set); "Recently updated by you" is the person's already. `mine=true` from an account without an email answers everything with `mine: false` and `email: null`. *Why:* spec 5 section 3.
87. **The dates and the panels' rules** (Task 5). Days count from today's UTC date. Expiring soon: watches up to 90 days ahead and every one already past, soonest first (by date, then name, then id), severity critical up to 7 days or past, warning up to 30, upcoming up to 90, edges included; the owner is the record's (name, else email), or its system's for a component without one, and the contact the first internal support contact other than the owner (by email, else name), the record's or else its system's. Needs review: overdue when `NextReviewDue` is before today, by how many days; with a threshold of N days (1 to 3,650; 0 is off), also records whose last review, or creation when never reviewed, is N days ago or more (the day it counts from is on or before today − N); overdue first, most overdue first, then oldest first; each with its age, its cycle (its class's, a component's system's, or the default) and its due date. Incomplete: every record's required fields left empty; for systems, no owner email, and no knowledge entries on the system or its active components; most gaps first, then by name. *Why:* spec 5 section 3 "5a"; the approved sample; the design log's UTC days.
88. **Recently updated by you** (Tasks 3 and 5). The person's audit events with a record, except exports and reveals (they change nothing), grouped by record, the latest first, active records only; answered from the new index on (person, record, time, action). What the change was comes from that save's events: the record's own event speaks for it ("Created", "Marked as reviewed", "Moved to its template’s new version", "Restored"), its fields by their sections' titles in the record's order and its columns as Identity, as the edit page groups them ("Changed Identity and Environments"), else the child's ("Added KB-0031", "Uploaded runbook.pdf", "Removed a link", "Stored a secret’s value"). *Why:* the sample's "Changed Certificates and secrets"; spec 5 section 8's open point on the index.
89. **Performance** (Task 5). Expiring soon and Recently updated count and page in the database. Needs review and Incomplete read a few columns of the candidate records and page in memory (their order needs both overdue days and age, and gaps from three sources); only a page's rows read names, owners, contacts, labels and layouts. A test builds 500 systems with four components each (two watched dates, an owner and two contacts each, a third with a required field empty, two thirds with knowledge entries) and 10,000 changes, and the whole dashboard with Only mine, a threshold and later pages answers within a quarter of a second at the median (about 20 ms on the development machine). *Why:* the brief's "hundreds of systems".
90. **`GET dashboard`** (Task 6). One request answers all four panels with their totals: `mine` (false unless true), `reviewThresholdDays` (0 to 3,650), and `expiringPage`, `expiringPageSize`, `reviewPage`, … `recentPageSize` (pages from 1, sizes 1 to 100, 5 unless set); problems are a 400 keyed by the parameter. Each row names its record (`id`, `kind`, `name`, and its system's `systemId`, `systemName` and `classCode`); an expiring row also has `fieldKey` and `itemId`, for 5b's acknowledgements. Enums are camelCase strings, as everywhere. *Why:* spec 5 sections 3 and 4.

The independent review is Decision 95 (in plan 2, which records it for both plans).

## Conventions for every task

- Start from `main` after PR #37 (the spec and the samples) merged, on a new branch: `git switch -c feature/5a-dashboard`. Commit both plans first: `git add docs/superpowers/plans/2026-10-08-sub-project-5a-*.md && git commit -q -m "docs: the 5a plans (the dashboard)"` (with your own `Co-Authored-By` trailer). Plans 1 and 2 are one pull request; plan 2's last task fills in "Status at merge".
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Requirements"), after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 1 and 6) does.
- A test that doesn't compile fails its run, so a task's "see them fail" step shows the first compile errors.
- The API's tests count days from the real UTC date, as the API does: don't run them across midnight UTC.
- **Counts at the start** (main after PR #37): Search 112, Export 191, Core 571, Data 740, Api 877 tests; the client 738; Playwright 103. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Api/Contracts.cs, Users/UserAdministration.cs, Endpoints/UserEndpoints.cs   an account's email
src/Vitals.Core/Records/RecordProjector.cs                                             missing fields, support contacts
src/Vitals.Data/Entities/ProjectionEntities.cs, Configurations/ProjectionConfigurations.cs,
  Configurations/SecretAndAuditConfigurations.cs, VitalsDbContext.cs                  RecordContacts, MissingFields, the audit index
src/Vitals.Data.Sqlite/Migrations, src/Vitals.Data.SqlServer/Migrations               the Dashboard migration (generated)
src/Vitals.Data/Dashboard/ (new)                                                       DashboardRows, DashboardRowsPass, DashboardModels,
                                                                                         DashboardService, DashboardChanges
src/Vitals.Data/Records/RecordService.cs, ServiceCollectionExtensions.cs              the rows on every save; registrations
src/Vitals.Api/Hosting/StartupWork.cs                                                  the pass at startup
src/Vitals.Api/Contracts/DashboardContracts.cs, Endpoints/DashboardEndpoints.cs (new),
  Program.cs                                                                           GET dashboard
client/src/app/api/schema.d.ts                                                        regenerated
tests/…                                                                                the tests of each task
```

---

### Task 1: An account has an email address

Decision 82. "Only mine" matches the signed-in account's email address (spec 5 section 3), and accounts have none yet: Identity's `Email` column is there, but the users API neither sets nor shows it. Administrators set it now: `email` in `POST users` (optional) and in `PUT users/{id}` (required, as every member of a PUT is; null or empty clears it), checked as one address of at most 256 characters, and shown in `GET users`. It is set directly rather than with Identity's `SetEmailAsync`, which would change the security stamp and sign the person out everywhere. The audit log already records it (`email`, old and new). The existing tests' updates now say `email`.

**Files:**
- Modify: `src/Vitals.Api/Contracts.cs`, `src/Vitals.Api/Endpoints/UserEndpoints.cs`, `src/Vitals.Api/Users/UserAdministration.cs`
- Generated: `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, `tests/Vitals.Api.Tests/UserAuditTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, replace:

~~~~csharp
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Renamed Reader", roles = new[] { "Editor" }, isActive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([Roles.Editor], (await response.Content.ReadFromJsonAsync<UserSummary>())!.Roles);
~~~~

with:

~~~~csharp
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Renamed Reader", email = (string?)null, roles = new[] { "Editor" }, isActive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([Roles.Editor], (await response.Content.ReadFromJsonAsync<UserSummary>())!.Roles);
~~~~

In `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, replace:

~~~~csharp
    }

    [Fact]
    public async Task A_deactivated_user_is_signed_out_on_their_next_request()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("leaver"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Leaver", roles = new[] { "Reader" }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
~~~~

with:

~~~~csharp
    }

    [Fact]
    public async Task An_administrator_sets_changes_and_clears_an_accounts_email()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var userName = FactoryExtensions.NewUserName("mail");

        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "Marcus Lee", email = " Marcus.Lee@Riverton.example ", password = VitalsApiFactory.UserPassword, roles = new[] { "Editor" } }))
            .Content.ReadFromJsonAsync<UserSummary>();
        var session = await ApiSession.SignInAsync(factory, userName, VitalsApiFactory.UserPassword);
        var changed = await (await admin.Client.PutAsJsonAsync($"/api/v1/users/{created!.Id}", new { displayName = "Marcus Lee", email = "marcus@riverton.example", roles = new[] { "Editor" }, isActive = true }))
            .Content.ReadFromJsonAsync<UserSummary>();
        var cleared = await (await admin.Client.PutAsJsonAsync($"/api/v1/users/{created.Id}", new { displayName = "Marcus Lee", email = " ", roles = new[] { "Editor" }, isActive = true }))
            .Content.ReadFromJsonAsync<UserSummary>();

        Assert.Equal(("Marcus.Lee@Riverton.example", "marcus@riverton.example", null), (created.Email, changed!.Email, cleared!.Email));
        Assert.Null((await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{created.Id}"))!.Email);

        // Changing the email address doesn't sign the person out.
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Theory]
    [InlineData("marcus")]
    [InlineData("marcus lee@riverton.example")]
    [InlineData("Marcus <marcus@riverton.example>")]
    public async Task An_email_that_isnt_one_address_is_refused(string email)
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("bad-mail"), Roles.Reader);

        var created = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = FactoryExtensions.NewUserName("bad-mail"), displayName = "Bad Mail", email, password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });
        var updated = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Bad Mail", email, roles = new[] { "Reader" }, isActive = true });
        var tooLong = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Bad Mail", email = new string('m', 250) + "@riverton.example", roles = new[] { "Reader" }, isActive = true });

        Assert.Equal(["Enter a valid email address."], (await created.ErrorsAsync())["email"]);
        Assert.Equal(["Enter a valid email address."], (await updated.ErrorsAsync())["email"]);
        Assert.Equal(["Use at most 256 characters."], (await tooLong.ErrorsAsync())["email"]);
    }

    [Fact]
    public async Task An_update_must_say_the_email_even_when_there_is_none()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("no-mail"), Roles.Reader);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "No Mail", roles = new[] { "Reader" }, isActive = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_deactivated_user_is_signed_out_on_their_next_request()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("leaver"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Leaver", email = (string?)null, roles = new[] { "Reader" }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
~~~~

In `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, replace:

~~~~csharp
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");

        var demote = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id}", new { displayName = "Administrator", roles = new[] { "Editor" }, isActive = true });
        var deactivate = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", roles = new[] { "Administrator" }, isActive = false });

        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
        Assert.Equal(UserAdministration.LastAdministratorMessage, (await demote.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);

        await fresh.CreateUserAsync("second-admin", Roles.Administrator);
        var allowed = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", roles = new[] { "Editor" }, isActive = true });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

~~~~

with:

~~~~csharp
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");

        var demote = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Editor" }, isActive = true });
        var deactivate = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Administrator" }, isActive = false });

        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
        Assert.Equal(UserAdministration.LastAdministratorMessage, (await demote.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);

        await fresh.CreateUserAsync("second-admin", Roles.Administrator);
        var allowed = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Editor" }, isActive = true });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

~~~~

In `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, replace:

~~~~csharp
        var stampBefore = await AdministratorRoleStampAsync(fresh);

        var responses = await Task.WhenAll(
            Task.Run(() => firstSession.Client.PutAsJsonAsync($"/api/v1/users/{second.Id}", new { displayName = "Second", roles = new[] { "Editor" }, isActive = true })),
            Task.Run(() => secondSession.Client.PutAsJsonAsync($"/api/v1/users/{first!.Id}", new { displayName = "Administrator", roles = new[] { "Editor" }, isActive = true })));

        // The loser is refused by the rule (409), or by its own demotion if that landed before its request began (403).
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
~~~~

with:

~~~~csharp
        var stampBefore = await AdministratorRoleStampAsync(fresh);

        var responses = await Task.WhenAll(
            Task.Run(() => firstSession.Client.PutAsJsonAsync($"/api/v1/users/{second.Id}", new { displayName = "Second", email = (string?)null, roles = new[] { "Editor" }, isActive = true })),
            Task.Run(() => secondSession.Client.PutAsJsonAsync($"/api/v1/users/{first!.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Editor" }, isActive = true })));

        // The loser is refused by the rule (409), or by its own demotion if that landed before its request began (403).
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
~~~~

In `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, replace:

~~~~csharp
        var id = Guid.CreateVersion7();

        var get = await admin.Client.GetAsync($"/api/v1/users/{id}");
        var put = await admin.Client.PutAsJsonAsync($"/api/v1/users/{id}", new { displayName = "Nobody", roles = new[] { "Reader" }, isActive = true });
        var reset = await admin.Client.PostAsJsonAsync($"/api/v1/users/{id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        foreach (var response in new[] { get, put, reset })
~~~~

with:

~~~~csharp
        var id = Guid.CreateVersion7();

        var get = await admin.Client.GetAsync($"/api/v1/users/{id}");
        var put = await admin.Client.PutAsJsonAsync($"/api/v1/users/{id}", new { displayName = "Nobody", email = (string?)null, roles = new[] { "Reader" }, isActive = true });
        var reset = await admin.Client.PostAsJsonAsync($"/api/v1/users/{id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        foreach (var response in new[] { get, put, reset })
~~~~

In `tests/Vitals.Api.Tests/UserAuditTests.cs`, replace:

~~~~csharp
    }

    [Fact]
    public async Task Changing_roles_and_deactivating_are_recorded()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("roles"), "Editor");

        var updated = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = user.DisplayName, roles = new[] { "Reader" }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var account = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"))!;
        Assert.Equal((true, false), (account["changes"]!["isActive"]!["old"]!.GetValue<bool>(), account["changes"]!["isActive"]!["new"]!.GetValue<bool>()));
        var roles = (await EventsAsync(admin, "entityType=UserRole")).Where(e => e!["entityId"]!.GetValue<string>().StartsWith($"{user.Id}/", StringComparison.Ordinal)).ToList();
        Assert.Contains(roles, e => e!["action"]!.GetValue<string>() == "delete" && e["changes"]!["role"]!["old"]!.GetValue<string>() == "Editor");
        Assert.Contains(roles, e => e!["action"]!.GetValue<string>() == "create" && e["changes"]!["role"]!["new"]!.GetValue<string>() == "Reader");
~~~~

with:

~~~~csharp
    }

    [Fact]
    public async Task Changing_roles_the_email_and_deactivating_are_recorded()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("roles"), "Editor");

        var updated = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = user.DisplayName, email = "roles@riverton.example", roles = new[] { "Reader" }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var account = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"))!;
        Assert.Equal((true, false), (account["changes"]!["isActive"]!["old"]!.GetValue<bool>(), account["changes"]!["isActive"]!["new"]!.GetValue<bool>()));
        Assert.Equal("roles@riverton.example", account["changes"]!["email"]!["new"]!.GetValue<string>());
        var roles = (await EventsAsync(admin, "entityType=UserRole")).Where(e => e!["entityId"]!.GetValue<string>().StartsWith($"{user.Id}/", StringComparison.Ordinal)).ToList();
        Assert.Contains(roles, e => e!["action"]!.GetValue<string>() == "delete" && e["changes"]!["role"]!["old"]!.GetValue<string>() == "Editor");
        Assert.Contains(roles, e => e!["action"]!.GetValue<string>() == "create" && e["changes"]!["role"]!["new"]!.GetValue<string>() == "Reader");
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS1061: 'UserSummary' does not contain a definition for 'Email' and no accessible extension method 'Email' accepting a first argument of type 'UserSummary' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The account's email in the users API**

In `src/Vitals.Api/Contracts.cs`, replace:

~~~~csharp
/// <param name="Roles">Every role the user has, including the ones their highest role implies (an Administrator is also an Editor and a Reader), lowest first.</param>
public sealed record MeResponse(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles);

/// <param name="Roles">The roles assigned to the user, lowest first.</param>
/// <param name="LockedOutUntil">Set while too many failed sign-ins keep the user out (UTC).</param>
public sealed record UserSummary(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles, bool IsActive, DateTime? LockedOutUntil);

public sealed record CreateUserRequest
{
    public required string UserName { get; init; }

    public required string DisplayName { get; init; }

    public required string Password { get; init; }

~~~~

with:

~~~~csharp
/// <param name="Roles">Every role the user has, including the ones their highest role implies (an Administrator is also an Editor and a Reader), lowest first.</param>
public sealed record MeResponse(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles);

/// <param name="Email">The account's email address, or null: the dashboard's "Only mine" matches it against owners and internal contacts.</param>
/// <param name="Roles">The roles assigned to the user, lowest first.</param>
/// <param name="LockedOutUntil">Set while too many failed sign-ins keep the user out (UTC).</param>
public sealed record UserSummary(Guid Id, string UserName, string DisplayName, string? Email, IReadOnlyList<string> Roles, bool IsActive, DateTime? LockedOutUntil);

public sealed record CreateUserRequest
{
    public required string UserName { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>Optional. The dashboard's "Only mine" matches it against owners and internal contacts, ignoring case.</summary>
    public string? Email { get; init; }

    public required string Password { get; init; }

~~~~

In `src/Vitals.Api/Contracts.cs`, replace:

~~~~csharp
{
    public required string DisplayName { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    public required bool IsActive { get; init; }
~~~~

with:

~~~~csharp
{
    public required string DisplayName { get; init; }

    /// <summary>The account's email address; null or empty clears it.</summary>
    public required string? Email { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    public required bool IsActive { get; init; }
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
{
    public const int MaxPageSize = 200;
    public const int MaxUserNameLength = 256;
    public const string LastAdministratorMessage = "VITALS needs at least one active administrator. Make another user an administrator first.";
    public const string NotFoundMessage = "This user does not exist.";
    public const string ChangedMessage = "Someone else changed this user. Reload and try again.";
~~~~

with:

~~~~csharp
{
    public const int MaxPageSize = 200;
    public const int MaxUserNameLength = 256;

    /// <summary>Identity's own column length for an email address.</summary>
    public const int MaxEmailLength = 256;
    public const string LastAdministratorMessage = "VITALS needs at least one active administrator. Make another user an administrator first.";
    public const string NotFoundMessage = "This user does not exist.";
    public const string ChangedMessage = "Someone else changed this user. Reload and try again.";
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
        }

        var displayName = CheckDisplayName(request.DisplayName, errors);
        var roles = CheckRoles(request.Roles, errors);
        var user = new VitalsUser(userName) { DisplayName = displayName, IsActive = request.IsActive };
        if (string.IsNullOrEmpty(request.Password))
        {
            errors.Add(new FieldError("password", "Enter a password."));
~~~~

with:

~~~~csharp
        }

        var displayName = CheckDisplayName(request.DisplayName, errors);
        var email = CheckEmail(request.Email, errors);
        var roles = CheckRoles(request.Roles, errors);
        var user = new VitalsUser(userName) { DisplayName = displayName, Email = email, IsActive = request.IsActive };
        if (string.IsNullOrEmpty(request.Password))
        {
            errors.Add(new FieldError("password", "Enter a password."));
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
        ArgumentNullException.ThrowIfNull(request);
        var errors = new List<FieldError>();
        var displayName = CheckDisplayName(request.DisplayName, errors);
        var roles = CheckRoles(request.Roles, errors);
        if (errors.Count > 0)
        {
~~~~

with:

~~~~csharp
        ArgumentNullException.ThrowIfNull(request);
        var errors = new List<FieldError>();
        var displayName = CheckDisplayName(request.DisplayName, errors);
        var email = CheckEmail(request.Email, errors);
        var roles = CheckRoles(request.Roles, errors);
        if (errors.Count > 0)
        {
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp

        var deactivated = user.IsActive && !request.IsActive;
        user.DisplayName = displayName;
        user.IsActive = request.IsActive;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded)
~~~~

with:

~~~~csharp

        var deactivated = user.IsActive && !request.IsActive;
        user.DisplayName = displayName;
        user.Email = email;
        user.IsActive = request.IsActive;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded)
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
        return displayName;
    }

    private static IReadOnlyList<string> CheckRoles(IReadOnlyList<string?>? values, List<FieldError> errors)
    {
        if (values is null || values.Count == 0)
~~~~

with:

~~~~csharp
        return displayName;
    }

    /// <summary>
    /// The account's email address, trimmed, or null when it is empty. Set directly rather than with Identity's
    /// <c>SetEmailAsync</c>, which would also change the security stamp and so sign the user out everywhere.
    /// </summary>
    private static string? CheckEmail(string? value, List<FieldError> errors)
    {
        var email = value?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            return null;
        }

        if (email.Length > MaxEmailLength)
        {
            errors.Add(new FieldError("email", $"Use at most {MaxEmailLength} characters."));
        }
        else if (!Validators.IsEmail(email))
        {
            errors.Add(new FieldError("email", "Enter a valid email address."));
        }

        return email;
    }

    private static IReadOnlyList<string> CheckRoles(IReadOnlyList<string?>? values, List<FieldError> errors)
    {
        if (values is null || values.Count == 0)
~~~~

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

~~~~csharp
        user.Id,
        user.UserName!,
        user.DisplayName,
        Roles.Ordered(roles),
        user.IsActive,
        user.LockoutEnd is { } end && end > time.GetUtcNow() ? end.UtcDateTime : null);
~~~~

with:

~~~~csharp
        user.Id,
        user.UserName!,
        user.DisplayName,
        user.Email,
        Roles.Ordered(roles),
        user.IsActive,
        user.LockoutEnd is { } end && end > time.GetUtcNow() ? end.UtcDateTime : null);
~~~~

In `src/Vitals.Api/Endpoints/UserEndpoints.cs`, replace:

~~~~csharp
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateUser")
            .WithSummary("Changes a user's display name, roles and whether they can sign in. The last active administrator cannot be removed.");

        users.MapPost("/{id:guid}/reset-password", async (Guid id, ResetPasswordRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await admin.ResetPasswordAsync(id, request.NewPassword, cancellationToken)))
~~~~

with:

~~~~csharp
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateUser")
            .WithSummary("Changes a user's display name, email address, roles and whether they can sign in. The last active administrator cannot be removed.");

        users.MapPost("/{id:guid}/reset-password", async (Guid id, ResetPasswordRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await admin.ResetPasswordAsync(id, request.NewPassword, cancellationToken)))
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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   571, Skipped:     0, Total:   571
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   882, Skipped:     0, Total:   882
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
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts.cs src/Vitals.Api/Endpoints/UserEndpoints.cs src/Vitals.Api/Users/UserAdministration.cs
git add tests/Vitals.Api.Tests/UserAdministrationTests.cs tests/Vitals.Api.Tests/UserAuditTests.cs
git commit -q -F - <<'EOF'
feat(api): an account has an email address, set by Administrators through the users API (the dashboard's Only mine matches it); client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: What the projector reads for the dashboard: required fields left empty and the support contacts

Decision 83. `RecordProjector` already reads what automation needs from a saved document (watched dates, index terms, search text). It now also reads the required fields left empty, with their labels and in layout order, by the rule a save reports as `missingRequired` (a test checks they agree), and the core support contacts list in its order: each contact's name, its email address in lower case (invariant) and whether it is internal. Task 3 stores both on every save.

**Files:**
- Modify: `src/Vitals.Core/Records/RecordProjector.cs`
- Test: `tests/Vitals.Core.Tests/Records/RecordProjectorTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Core.Tests/Records/RecordProjectorTests.cs`, replace:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;
~~~~

In `tests/Vitals.Core.Tests/Records/RecordProjectorTests.cs`, replace:

~~~~csharp
        Assert.Single(_projector.Project(document, SampleTemplates.Vended()).IndexTerms, t => t.Kind == IndexTermKind.Environment);
    }

    [Fact]
    public void Broken_record_structure_does_not_throw()
    {
~~~~

with:

~~~~csharp
        Assert.Single(_projector.Project(document, SampleTemplates.Vended()).IndexTerms, t => t.Kind == IndexTermKind.Environment);
    }

    [Theory]
    [InlineData("""{}""", new[] { "supportContacts", "vendorName" })]
    [InlineData("""{"vendorName":"Northwind","supportContacts":[]}""", new[] { "supportContacts" })]
    [InlineData("""{"vendorName":"Northwind","supportContacts":[{"name":"HRIS Team"}]}""", new string[0])]
    [InlineData("""{"vendorName":" ","supportContacts":null}""", new[] { "supportContacts", "vendorName" })]
    public void Required_fields_left_empty_are_listed_as_the_save_reports_them(string valuesJson, string[] keys)
    {
        var template = WithRequiredContacts();
        var document = new DocumentProcessor(F.Registry).Process(new RecordDocument { Values = F.Obj(valuesJson) }, template, FakeContext.Default);

        var missing = _projector.Project(document.Document, template).MissingRequired;

        Assert.Equal(keys, missing.Select(m => m.FieldKey));
        Assert.Equal(document.MissingRequired, missing.Select(m => m.FieldKey));
    }

    [Fact]
    public void A_missing_field_carries_its_label()
    {
        var missing = _projector.Project(new RecordDocument(), WithRequiredContacts()).MissingRequired;

        Assert.Equal([new MissingField("supportContacts", "Support contacts"), new MissingField("vendorName", "Vendor name")], missing);
    }

    [Fact]
    public void Support_contacts_are_read_in_order_with_their_email_in_lower_case()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""
                {"supportContacts":[
                  {"name":"Dana Whitfield","email":"Dana.Whitfield@Riverton.example","isInternal":true},
                  {"name":"Northwind Support Desk","directoryUrl":"https://support.northwind.example","isInternal":false},
                  {"name":" HRIS Team ","email":"hris@riverton.example","isInternal":true},
                  {"role":"Nobody in particular"},
                  {"email":"oncall@riverton.example"}
                ]}
                """),
        };

        var contacts = _projector.Project(document, SampleTemplates.Vended()).SupportContacts;

        Assert.Equal(
            [
                new SupportContact("Dana Whitfield", "dana.whitfield@riverton.example", true),
                new SupportContact("Northwind Support Desk", null, false),
                new SupportContact("HRIS Team", "hris@riverton.example", true),
                new SupportContact(null, "oncall@riverton.example", false),
            ],
            contacts);
    }

    [Fact]
    public void A_record_without_support_contacts_has_none()
    {
        Assert.Empty(_projector.Project(new RecordDocument { Values = F.Obj("""{"supportContacts":"not a list"}""") }, SampleTemplates.Vended()).SupportContacts);
        Assert.Empty(_projector.Project(new RecordDocument(), SampleTemplates.Vended()).SupportContacts);
    }

    /// <summary>The Vended sample with support contacts required, as the seeded system templates have them.</summary>
    private static TemplateDefinition WithRequiredContacts()
    {
        var template = SampleTemplates.Vended();
        return template with
        {
            Fields =
            [
                new FieldDefinition { Key = "supportContacts", Section = "supportContacts", Label = "Support contacts", Type = "list", Settings = new JsonObject { ["itemType"] = "contact" }, Required = true, Order = 10 },
                .. template.Fields,
            ],
        };
    }

    [Fact]
    public void Broken_record_structure_does_not_throw()
    {
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'MissingField' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SupportContact' could not be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'RecordProjection' does not contain a definition for 'MissingRequired' and no accessible extension method 'MissingRequired' accepting a first argument of type 'RecordProjection' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'RecordProjection' does not contain a definition for 'SupportContacts' and no accessible extension method 'SupportContacts' accepting a first argument of type 'RecordProjection' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: Missing fields and support contacts in the projection**

In `src/Vitals.Core/Records/RecordProjector.cs`, replace:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;
~~~~

In `src/Vitals.Core/Records/RecordProjector.cs`, replace:

~~~~csharp

public sealed record FieldSearchText(string FieldKey, string FieldLabel, string Text, SearchWeight Weight);

public sealed record RecordProjection(
    IReadOnlyList<WatchedDate> WatchedDates,
    IReadOnlyList<FieldIndexTerm> IndexTerms,
    IReadOnlyList<FieldSearchText> SearchTexts);

/// <summary>
/// Extracts what automation needs from a saved document: ExpiryWatches and FieldIndex rows (Phase 2)
/// and search text (sub-project 4). Run it on a document that DocumentProcessor has already normalized.
/// </summary>
public sealed class RecordProjector(FieldTypeRegistry registry)
{
~~~~

with:

~~~~csharp

public sealed record FieldSearchText(string FieldKey, string FieldLabel, string Text, SearchWeight Weight);

/// <summary>A required field left empty, by its key and its label, in layout order.</summary>
public sealed record MissingField(string FieldKey, string Label);

/// <summary>
/// One of a record's support contacts (the core <c>supportContacts</c> list), in the list's order: its name, its email
/// address in lower case (invariant), and whether it is internal. A contact needs a name or an email to count.
/// </summary>
public sealed record SupportContact(string? Name, string? Email, bool IsInternal);

public sealed record RecordProjection(
    IReadOnlyList<WatchedDate> WatchedDates,
    IReadOnlyList<FieldIndexTerm> IndexTerms,
    IReadOnlyList<FieldSearchText> SearchTexts,
    IReadOnlyList<MissingField> MissingRequired,
    IReadOnlyList<SupportContact> SupportContacts);

/// <summary>
/// Extracts what automation needs from a saved document: ExpiryWatches and FieldIndex rows (Phase 2), search text
/// (sub-project 4), and for the dashboard (sub-project 5) the required fields left empty (the rule DocumentProcessor
/// reports as <c>missingRequired</c>) and the support contacts. Run it on a document that DocumentProcessor has already
/// normalized.
/// </summary>
public sealed class RecordProjector(FieldTypeRegistry registry)
{
~~~~

In `src/Vitals.Core/Records/RecordProjector.cs`, replace:

~~~~csharp
        var watched = new List<WatchedDate>();
        var terms = new List<FieldIndexTerm>();
        var texts = new List<FieldSearchText>();

        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            if (value is null || !registry.TryGet(definition.Type, out var type))
            {
                continue;
            }
~~~~

with:

~~~~csharp
        var watched = new List<WatchedDate>();
        var terms = new List<FieldIndexTerm>();
        var texts = new List<FieldSearchText>();
        var missing = new List<MissingField>();

        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            if (!registry.TryGet(definition.Type, out var type))
            {
                // A type this build doesn't know: a value is all it can tell.
                if (definition.Required && value is null)
                {
                    missing.Add(new MissingField(definition.Key, definition.Label));
                }

                continue;
            }

            if (definition.Required && !type.HasValue(value, definition))
            {
                missing.Add(new MissingField(definition.Key, definition.Label));
            }

            if (value is null)
            {
                continue;
            }
~~~~

In `src/Vitals.Core/Records/RecordProjector.cs`, replace:

~~~~csharp
            texts.AddRange(type.GetSearchText(value, definition).Select(t => new FieldSearchText(definition.Key, definition.Label, t.Text, t.Weight)));
        }

        return new RecordProjection(watched, terms.Distinct().ToList(), texts);
    }
}
~~~~

with:

~~~~csharp
            texts.AddRange(type.GetSearchText(value, definition).Select(t => new FieldSearchText(definition.Key, definition.Label, t.Text, t.Weight)));
        }

        return new RecordProjection(watched, terms.Distinct().ToList(), texts, missing, Contacts(document));
    }

    /// <summary>The core support contacts list, as written: each contact with a name or an email, in order.</summary>
    private static List<SupportContact> Contacts(RecordDocument document) =>
        (document.Values[CoreFields.SupportContacts] as JsonArray ?? [])
            .Select(c => new SupportContact(
                ObjectValue.Str(c, "name")?.Trim() is { Length: > 0 } name ? name : null,
                ObjectValue.Str(c, "email")?.Trim() is { Length: > 0 } email ? email.ToLowerInvariant() : null,
                ContactFieldType.IsInternal(c)))
            .Where(c => c.Name is not null || c.Email is not null)
            .ToList();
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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   740, Skipped:     0, Total:   740
Passed!  - Failed:     0, Passed:   882, Skipped:     0, Total:   882
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Core/Records/RecordProjector.cs
git add tests/Vitals.Core.Tests/Records/RecordProjectorTests.cs
git commit -q -F - <<'EOF'
feat(core): the projector reads a record's required fields left empty and its support contacts

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: `RecordContacts` and `MissingFields`, rebuilt on every save (the `Dashboard` migration)

Decision 84 (spec 5 section 3: "a `RecordContacts` table (record id, email lower-cased, internal) is refreshed on every save, like the other projections"). Two tables, rebuilt with `ExpiryWatches` and `FieldIndex` in the same SaveChanges as the record (`DashboardRows`, from `RecordService.StoreDocumentAsync`, which a create, an update and a template upgrade all go through): `RecordContacts` holds the owner (position 0, when the record has an owner name or email) and the support contacts in order (from 1), internal or external, emails lower case; `MissingFields` the required fields left empty with their labels. Foreign keys are Restrict, and neither is audited (the record's save is). The audit log gets an index on (person, record, time, action) for "Recently updated by you" (Task 5), in place of the one on the person alone. One migration, `Dashboard`, for both providers. The bulk export test that deletes a record outright now deletes its new rows first.

**Files:**
- Create: `src/Vitals.Data/Dashboard/DashboardRows.cs`
- Modify: `src/Vitals.Data/Configurations/ProjectionConfigurations.cs`, `src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs`, `src/Vitals.Data/Entities/ProjectionEntities.cs`, `src/Vitals.Data/Records/RecordService.cs`, `src/Vitals.Data/VitalsDbContext.cs`
- Generated: `src/Vitals.Data.SqlServer/Migrations` (new migration and model snapshot), `src/Vitals.Data.Sqlite/Migrations` (new migration and model snapshot)
- Test: `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, `tests/Vitals.Data.Tests/Dashboard/DashboardRowsTests.cs`, `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Dashboard/DashboardRowsTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>The dashboard's projections (sub-project 5 spec 3 "5a"): rebuilt on every save, like ExpiryWatches.</summary>
public sealed class DashboardRowsTests : RecordTestBase
{
    private const string Contacts = """
        {"vendorName":"Northwind","supportContacts":[
          {"name":"Dana Whitfield","email":"Dana.Whitfield@Riverton.example","isInternal":true},
          {"name":"Northwind Support Desk","directoryUrl":"https://support.northwind.example","isInternal":false},
          {"name":"HRIS Team","email":"hris@riverton.example","isInternal":true}
        ]}
        """;

    [Fact]
    public async Task A_save_records_the_owner_and_the_support_contacts_in_order()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: Contacts) with { OwnerName = "Dana Whitfield", OwnerEmail = "Dana.Whitfield@Riverton.example" });

        Assert.Equal(
            [
                (system.Id, RecordContactRole.Owner, "Dana Whitfield", "dana.whitfield@riverton.example", 0),
                (system.Id, RecordContactRole.Internal, "Dana Whitfield", "dana.whitfield@riverton.example", 1),
                (system.Id, RecordContactRole.External, "Northwind Support Desk", null, 2),
                (system.Id, RecordContactRole.Internal, "HRIS Team", "hris@riverton.example", 3),
            ],
            (await ContactsAsync(system.Id)).Select(c => (c.SystemId, c.Role, c.Name, c.Email, c.Position)));
    }

    [Fact]
    public async Task Saving_again_replaces_them()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: Contacts) with { OwnerName = "Dana Whitfield", OwnerEmail = "dana.whitfield@riverton.example" });
        await using var db = Context();

        var result = await Records(db).UpdateAsync(system.Id, Edit(system) with
        {
            OwnerName = null,
            OwnerEmail = null,
            Document = Doc("""{"vendorName":"Northwind","supportContacts":[{"name":"Priya Raman","email":"PRIYA.RAMAN@riverton.example","isInternal":true}]}"""),
        });

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(
            [(RecordContactRole.Internal, "Priya Raman", "priya.raman@riverton.example", 1)],
            (await ContactsAsync(system.Id)).Select(c => (c.Role, c.Name, c.Email, c.Position)));
    }

    [Fact]
    public async Task A_components_rows_name_its_system()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput() with
        {
            OwnerEmail = "nadia.kerr@riverton.example",
            Document = Doc("""{"supportContacts":[{"name":"DBA Team","email":"dba@riverton.example","isInternal":true}]}"""),
        });

        Assert.Equal(
            [(feed.Id, system.Id, RecordContactRole.Owner, "nadia.kerr@riverton.example"), (feed.Id, system.Id, RecordContactRole.Internal, "dba@riverton.example")],
            (await ContactsAsync(feed.Id)).Select(c => (c.RecordId, c.SystemId, c.Role, c.Email)));
    }

    [Fact]
    public async Task Required_fields_left_empty_are_recorded_with_their_labels_until_they_are_filled()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: "{}"));
        var empty = await MissingAsync(system.Id);
        await using var db = Context();

        var result = await Records(db).UpdateAsync(system.Id, Edit(system) with { Document = Doc("""{"vendorName":"Northwind"}""") });

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal([(system.Id, "vendorName", "Vendor name", 0)], empty.Select(m => (m.SystemId, m.FieldKey, m.Label, m.Position)));
        Assert.Equal(system.MissingRequired, empty.Select(m => m.FieldKey));
        Assert.Empty(await MissingAsync(system.Id));
    }

    [Fact]
    public async Task A_template_upgrade_rebuilds_them()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        await using (var db = Database.CreateContext())
        {
            var definition = Definition(SystemDefinition.Replace(
                """{ "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 }""",
                """{ "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 }, { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "required": true, "order": 50 }""",
                StringComparison.Ordinal));
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, definition)).IsOk);
        }

        await using (var db = Context())
        {
            var result = await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp);
            Assert.True(result.IsOk, Describe(result));
        }

        Assert.Equal([("contractNumber", "Contract number")], (await MissingAsync(system.Id)).Select(m => (m.FieldKey, m.Label)));
    }

    private async Task<List<RecordContactEntity>> ContactsAsync(Guid recordId)
    {
        await using var db = Database.CreateContext();
        return await db.RecordContacts.AsNoTracking().Where(c => c.RecordId == recordId).OrderBy(c => c.Position).ToListAsync();
    }

    private async Task<List<MissingFieldEntity>> MissingAsync(Guid recordId)
    {
        await using var db = Database.CreateContext();
        return await db.MissingFields.AsNoTracking().Where(m => m.RecordId == recordId).OrderBy(m => m.Position).ToListAsync();
    }
}
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
    private static readonly string[] Tables =
    [
        "AppSettings", "AttachmentChunks", "AttachmentText", "Attachments", "AuditEvents", "BulkExportChunks", "BulkExportJobs", "Counters",
        "DataProtectionKeys", "ExpiryWatches", "FieldIndex", "KnowledgeEntries", "LookupValues", "RecordLinks", "Records", "Reviews",
        "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
~~~~

with:

~~~~csharp
    private static readonly string[] Tables =
    [
        "AppSettings", "AttachmentChunks", "AttachmentText", "Attachments", "AuditEvents", "BulkExportChunks", "BulkExportJobs", "Counters",
        "DataProtectionKeys", "ExpiryWatches", "FieldIndex", "KnowledgeEntries", "LookupValues", "MissingFields", "RecordContacts", "RecordLinks", "Records", "Reviews",
        "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

~~~~

with:

~~~~csharp
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }
~~~~

with:

~~~~csharp
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }
~~~~

In `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`, replace:

~~~~csharp
    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Audit_events_are_indexed_by_time_record_user_and_entity()
    {
        await using var db = _database.CreateContext();

~~~~

with:

~~~~csharp
    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Audit_events_are_indexed_by_time_record_user_and_entity_and_a_persons_changes_by_record()
    {
        await using var db = _database.CreateContext();

~~~~

In `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`, replace:

~~~~csharp
                $"{nameof(AuditEventEntity.EntityId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.EntityId)}",
                $"{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)}",
                nameof(AuditEventEntity.UserId),
            ],
            indexes);
    }
~~~~

with:

~~~~csharp
                $"{nameof(AuditEventEntity.EntityId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.EntityId)}",
                $"{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.UserId)},{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)},{nameof(AuditEventEntity.Action)}",
            ],
            indexes);
    }
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, replace:

~~~~csharp
        [
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(AttachmentChunkEntity), typeof(BulkExportJobEntity), typeof(BulkExportChunkEntity), // file contents and the line: uploads and bulk exports are audited as themselves
            typeof(DataProtectionKey), // keys that must never be copied anywhere, the audit log included
~~~~

with:

~~~~csharp
        [
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(RecordContactEntity), typeof(MissingFieldEntity), // the dashboard's projections, rebuilt from the record's audited save
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(AttachmentChunkEntity), typeof(BulkExportJobEntity), typeof(BulkExportChunkEntity), // file contents and the line: uploads and bulk exports are audited as themselves
            typeof(DataProtectionKey), // keys that must never be copied anywhere, the audit log included
~~~~

In `tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs`, replace:

~~~~csharp
        using (var scope = slow.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            await db.Records.Where(r => r.Id == doomed).ExecuteDeleteAsync();
        }

~~~~

with:

~~~~csharp
        using (var scope = slow.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            await db.MissingFields.Where(m => m.RecordId == doomed).ExecuteDeleteAsync();
            await db.RecordContacts.Where(c => c.RecordId == doomed).ExecuteDeleteAsync();
            await db.Records.Where(r => r.Id == doomed).ExecuteDeleteAsync();
        }

~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'MissingFieldEntity' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'RecordContactEntity' could not be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'VitalsDbContext' does not contain a definition for 'MissingFields' and no accessible extension method 'MissingFields' accepting a first argument of type 'VitalsDbContext' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'VitalsDbContext' does not contain a definition for 'RecordContacts' and no accessible extension method 'RecordContacts' accepting a first argument of type 'VitalsDbContext' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The two tables, written with every save, and the audit index**

In `src/Vitals.Data/Entities/ProjectionEntities.cs`, replace:

~~~~csharp
        Value = Text.Truncate(term.Value, ColumnLengths.IndexValue),
    };
}
~~~~

with:

~~~~csharp
        Value = Text.Truncate(term.Value, ColumnLengths.IndexValue),
    };
}

/// <summary>Who a <see cref="RecordContactEntity"/> is to its record.</summary>
public enum RecordContactRole
{
    Owner,
    Internal,
    External,
}

/// <summary>
/// The owner and the support contacts of a record (sub-project 5 spec 3 "5a"), rebuilt on every save like the other
/// projections (spec 4.6), so the dashboard can match the signed-in account's email without reading inside JSON. The
/// owner is <see cref="Position"/> 0 and the contacts follow in the list's order from 1. <see cref="Email"/> is lower
/// case (invariant), so a match never depends on the database's collation.
/// </summary>
public sealed class RecordContactEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public RecordContactRole Role { get; set; }

    public string? Name { get; set; }

    public string? Email { get; set; }

    public int Position { get; set; }

    /// <summary>The rows for a record: its owner (when it has a name or an email), then its support contacts.</summary>
    public static IEnumerable<RecordContactEntity> For(RecordEntity record, Guid systemId, IEnumerable<SupportContact> contacts)
    {
        var ownerName = record.OwnerName?.Trim();
        var ownerEmail = record.OwnerEmail?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(ownerName) || !string.IsNullOrEmpty(ownerEmail))
        {
            yield return Create(record.Id, systemId, RecordContactRole.Owner, ownerName, ownerEmail, 0);
        }

        var position = 1;
        foreach (var contact in contacts)
        {
            yield return Create(record.Id, systemId, contact.IsInternal ? RecordContactRole.Internal : RecordContactRole.External, contact.Name, contact.Email, position++);
        }
    }

    private static RecordContactEntity Create(Guid recordId, Guid systemId, RecordContactRole role, string? name, string? email, int position) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        Role = role,
        Name = string.IsNullOrEmpty(name) ? null : Text.Truncate(name, ColumnLengths.Name),
        Email = string.IsNullOrEmpty(email) ? null : Text.Truncate(email, ColumnLengths.Email),
        Position = position,
    };
}

/// <summary>
/// A required field left empty on a record (sub-project 5 spec 3 "5a": the dashboard's Incomplete panel), with its
/// label, rebuilt on every save like the other projections (spec 4.6). <see cref="Position"/> is the field's place in
/// the record's layout.
/// </summary>
public sealed class MissingFieldEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public required string FieldKey { get; set; }

    public required string Label { get; set; }

    public int Position { get; set; }

    public static MissingFieldEntity Create(Guid recordId, Guid systemId, MissingField field, int position) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        FieldKey = field.FieldKey,
        Label = Text.Truncate(field.Label, ColumnLengths.Label),
        Position = position,
    };
}
~~~~

In `src/Vitals.Data/Configurations/ProjectionConfigurations.cs`, replace:

~~~~csharp
            .WithMany()
            .HasForeignKey(f => f.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
~~~~

with:

~~~~csharp
            .WithMany()
            .HasForeignKey(f => f.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RecordContactConfiguration : IEntityTypeConfiguration<RecordContactEntity>
{
    public void Configure(EntityTypeBuilder<RecordContactEntity> builder)
    {
        builder.ToTable("RecordContacts");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(c => c.Email).HasMaxLength(ColumnLengths.Email);

        // "Only mine" finds a person's records by their email.
        builder.HasIndex(c => c.Email);
        builder.HasIndex(c => c.RecordId);
        builder.HasIndex(c => c.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(c => c.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(c => c.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MissingFieldConfiguration : IEntityTypeConfiguration<MissingFieldEntity>
{
    public void Configure(EntityTypeBuilder<MissingFieldEntity> builder)
    {
        builder.ToTable("MissingFields");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(m => m.Label).HasMaxLength(ColumnLengths.Label);
        builder.HasIndex(m => m.RecordId);
        builder.HasIndex(m => m.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(m => m.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(m => m.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
~~~~

In `src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs`, replace:

~~~~csharp
        builder.HasIndex(a => new { a.RecordId, a.At });
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => new { a.EntityId, a.At });
        builder.HasIndex(a => a.UserId);
    }
}
~~~~

with:

~~~~csharp
        builder.HasIndex(a => new { a.RecordId, a.At });
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => new { a.EntityId, a.At });

        // A person's latest changes, record by record (the dashboard's "Recently updated by you", which leaves exports
        // and reveals out): the whole query is answered from this index.
        builder.HasIndex(a => new { a.UserId, a.RecordId, a.At, a.Action });
    }
}
~~~~

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp
    public DbSet<ExpiryWatchEntity> ExpiryWatches => Set<ExpiryWatchEntity>();

    public DbSet<FieldIndexEntity> FieldIndex => Set<FieldIndexEntity>();

    public DbSet<UserPreferencesEntity> UserPreferences => Set<UserPreferencesEntity>();

~~~~

with:

~~~~csharp
    public DbSet<ExpiryWatchEntity> ExpiryWatches => Set<ExpiryWatchEntity>();

    public DbSet<FieldIndexEntity> FieldIndex => Set<FieldIndexEntity>();

    public DbSet<RecordContactEntity> RecordContacts => Set<RecordContactEntity>();

    public DbSet<MissingFieldEntity> MissingFields => Set<MissingFieldEntity>();

    public DbSet<UserPreferencesEntity> UserPreferences => Set<UserPreferencesEntity>();

~~~~

Create `src/Vitals.Data/Dashboard/DashboardRows.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Dashboard;

/// <summary>
/// The projections the dashboard reads (sub-project 5 spec 3 "5a"): a record's owner and support contacts
/// (<c>RecordContacts</c>) and its required fields left empty (<c>MissingFields</c>). Replaced through the change tracker,
/// so they are written in the same SaveChanges as the record that changed them.
/// </summary>
public static class DashboardRows
{
    public static async Task ReplaceAsync(VitalsDbContext db, RecordEntity record, Guid systemId, RecordProjection projection, CancellationToken cancellationToken)
    {
        db.RecordContacts.RemoveRange(await db.RecordContacts.Where(c => c.RecordId == record.Id).ToListAsync(cancellationToken));
        db.MissingFields.RemoveRange(await db.MissingFields.Where(m => m.RecordId == record.Id).ToListAsync(cancellationToken));
        db.RecordContacts.AddRange(RecordContactEntity.For(record, systemId, projection.SupportContacts));
        db.MissingFields.AddRange(projection.MissingRequired.Select((field, i) => MissingFieldEntity.Create(record.Id, systemId, field, i)));
    }
}
~~~~

In `src/Vitals.Data/Records/RecordService.cs`, replace:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
~~~~

with:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
~~~~

In `src/Vitals.Data/Records/RecordService.cs`, replace:

~~~~csharp
/// <item>the document is normalized and validated by <see cref="DocumentProcessor"/> against a preloaded
/// <see cref="DbFieldValidationContext"/>; environments and link types inside it take the lookup's spelling;</item>
/// <item>the name must be unique among active siblings, compared trimmed and ignoring case;</item>
/// <item><c>NextReviewDue</c> is computed, and the record's <c>ExpiryWatches</c> and <c>FieldIndex</c> rows are rebuilt
/// in the same SaveChanges as the record.</item>
/// </list>
/// Malformed input is Invalid with path-keyed errors and nothing is written. Empty required fields never block a save.
/// </summary>
~~~~

with:

~~~~csharp
/// <item>the document is normalized and validated by <see cref="DocumentProcessor"/> against a preloaded
/// <see cref="DbFieldValidationContext"/>; environments and link types inside it take the lookup's spelling;</item>
/// <item>the name must be unique among active siblings, compared trimmed and ignoring case;</item>
/// <item><c>NextReviewDue</c> is computed, and the record's <c>ExpiryWatches</c>, <c>FieldIndex</c>, <c>RecordContacts</c>
/// and <c>MissingFields</c> rows are rebuilt in the same SaveChanges as the record.</item>
/// </list>
/// Malformed input is Invalid with path-keyed errors and nothing is written. Empty required fields never block a save.
/// </summary>
~~~~

In `src/Vitals.Data/Records/RecordService.cs`, replace:

~~~~csharp
        var projection = projector.Project(document, definition);
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));

        var secrets = SecretSlots.Find(document, EffectiveLayout.Build(definition, document), registry).ToHashSet();
        var values = await db.SecretValues.Where(s => s.RecordId == record.Id).ToListAsync(cancellationToken);
~~~~

with:

~~~~csharp
        var projection = projector.Project(document, definition);
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));
        await DashboardRows.ReplaceAsync(db, record, systemId, projection, cancellationToken);

        var secrets = SecretSlots.Find(document, EffectiveLayout.Build(definition, document), registry).ToHashSet();
        var values = await db.SecretValues.Where(s => s.RecordId == record.Id).ToListAsync(cancellationToken);
~~~~

Then add the migration for both providers. Run:

~~~~bash
dotnet tool restore > /dev/null
dotnet tool run dotnet-ef migrations add Dashboard --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations 2>&1 | tail -1
dotnet tool run dotnet-ef migrations add Dashboard --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations 2>&1 | tail -1
grep -c "CreateTable\|CreateIndex\|DropIndex" src/Vitals.Data.Sqlite/Migrations/*_Dashboard.cs src/Vitals.Data.SqlServer/Migrations/*_Dashboard.cs | sed -E "s/[0-9]{14}_//" | sort
~~~~

Expected (each provider gets `<timestamp>_Dashboard.cs` and `<timestamp>_Dashboard.Designer.cs`, and its `VitalsDbContextModelSnapshot.cs` gains the two entities and the new index; `Up` drops `IX_AuditEvents_UserId`, creates the two tables and six indexes, and `IX_AuditEvents_UserId_RecordId_At_Action`; `Down` puts the old index back):

~~~~text
Done. To undo this action, use 'ef migrations remove'
Done. To undo this action, use 'ef migrations remove'
src/Vitals.Data.SqlServer/Migrations/Dashboard.cs:11
src/Vitals.Data.Sqlite/Migrations/Dashboard.cs:11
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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   745, Skipped:     0, Total:   745
Passed!  - Failed:     0, Passed:   882, Skipped:     0, Total:   882
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data.SqlServer/Migrations src/Vitals.Data.Sqlite/Migrations src/Vitals.Data/Configurations/ProjectionConfigurations.cs src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs src/Vitals.Data/Dashboard/DashboardRows.cs src/Vitals.Data/Entities/ProjectionEntities.cs src/Vitals.Data/Records/RecordService.cs src/Vitals.Data/VitalsDbContext.cs
git add tests/Vitals.Api.Tests/BulkExportEndpointsTests.cs tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs tests/Vitals.Data.Tests/Dashboard/DashboardRowsTests.cs tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs
git commit -q -F - <<'EOF'
feat(data): RecordContacts and MissingFields, rebuilt on every save; the audit log indexed by person, record, time and action (Dashboard migration, both providers)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: A one-off pass fills the rows for records saved before them

Decision 85 (spec 5 section 3: "a one-off pass fills it for existing records"). `DashboardRowsPass` reads every record, a system with its components at a time, and replaces its `RecordContacts` and `MissingFields` rows in one SaveChanges; a save that lands meanwhile makes that SaveChanges fail, and the system is read again and written once more. A record that can't be read is logged and left without rows, and never stops the rest. The counter `Dashboard:Rows` records that the pass finished, so it runs once a database. Startup runs it under the startup lock, right after the migrations; a failure is logged and doesn't stop startup (it runs again at the next start).

**Files:**
- Create: `src/Vitals.Data/Dashboard/DashboardRowsPass.cs`
- Modify: `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, `tests/Vitals.Data.Tests/Dashboard/DashboardRowsPassTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Dashboard/DashboardRowsPassTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Records;
using Vitals.Data.Dashboard;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>The one-off pass that fills the dashboard's rows for records saved before they existed (sub-project 5 spec 3 "5a").</summary>
public sealed class DashboardRowsPassTests : RecordTestBase
{
    [Fact]
    public async Task Records_saved_before_the_rows_existed_get_them_once()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"supportContacts":[{"name":"HRIS Team","email":"HRIS@riverton.example","isInternal":true}]}""") with { OwnerEmail = "dana@riverton.example" });
        var feed = await CreateComponentAsync(system.Id, ComponentInput() with { OwnerEmail = "nadia@riverton.example" });
        var before = await RowsAsync();
        await ForgetRowsAsync();

        var first = await RunAsync();
        var second = await RunAsync();

        Assert.Equal((2, 0), (first, second));
        Assert.Equal(before, await RowsAsync());
        Assert.Equal(
            ["dana@riverton.example", "hris@riverton.example", "nadia@riverton.example"],
            before.Contacts.Select(c => c.Email).Order(StringComparer.Ordinal));
        Assert.Equal([(system.Id, "vendorName")], before.Missing);
        Assert.Contains(before.Contacts, c => c == (feed.Id, system.Id, "nadia@riverton.example"));
    }

    [Fact]
    public async Task A_pass_that_stopped_part_way_runs_again_without_doubling_a_row()
    {
        var system = await CreateSystemAsync(SystemInput() with { OwnerEmail = "dana@riverton.example" });
        var before = await RowsAsync();

        // Rows written, but the counter never was.
        Assert.Equal(1, await RunAsync());
        await using (var db = Database.CreateContext())
        {
            await db.Counters.Where(c => c.Name == DashboardRowsPass.CounterName).ExecuteDeleteAsync();
        }

        Assert.Equal(1, await RunAsync());
        Assert.Equal(before, await RowsAsync());
        Assert.Equal([(system.Id, system.Id, "dana@riverton.example")], before.Contacts);
    }

    [Fact]
    public async Task A_record_that_cant_be_read_is_left_without_rows_and_never_stops_the_rest()
    {
        var harbor = await CreateSystemAsync(SystemInput() with { OwnerEmail = "dana@riverton.example" });
        var broken = await CreateSystemAsync(SystemInput("Riverton ERP") with { OwnerEmail = "erp@riverton.example" });
        await ForgetRowsAsync();
        await using (var db = Database.CreateContext())
        {
            await db.Records.Where(r => r.Id == broken.Id).ExecuteUpdateAsync(set => set.SetProperty(r => r.Document, "not json"));
        }

        Assert.Equal(1, await RunAsync());
        Assert.Equal([(harbor.Id, harbor.Id, "dana@riverton.example")], (await RowsAsync()).Contacts);
        Assert.Equal(0, await RunAsync());
    }

    [Fact]
    public async Task A_save_that_lands_while_a_system_is_filled_in_wins()
    {
        var harbor = await CreateSystemAsync(SystemInput() with { OwnerEmail = "dana@riverton.example" });
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Context();
            var result = await Records(other).UpdateAsync(harbor.Id, Edit(harbor) with { OwnerEmail = "priya@riverton.example" });
            Assert.True(result.IsOk, Describe(result));
        });

        await using (var db = Context(rival))
        {
            Assert.Equal(1, await new DashboardRowsPass(db, new RecordProjector(Registry), NullLogger<DashboardRowsPass>.Instance).RunAsync());
        }

        Assert.Equal([(harbor.Id, harbor.Id, "priya@riverton.example")], (await RowsAsync()).Contacts);
    }

    private async Task<int> RunAsync()
    {
        await using var db = Context();
        return await new DashboardRowsPass(db, new RecordProjector(Registry), NullLogger<DashboardRowsPass>.Instance).RunAsync();
    }

    private async Task ForgetRowsAsync()
    {
        await using var db = Database.CreateContext();
        await db.RecordContacts.ExecuteDeleteAsync();
        await db.MissingFields.ExecuteDeleteAsync();
    }

    private async Task<Rows> RowsAsync()
    {
        await using var db = Database.CreateContext();
        var contacts = await db.RecordContacts.AsNoTracking().OrderBy(c => c.RecordId).ThenBy(c => c.Position).Select(c => new { c.RecordId, c.SystemId, c.Email }).ToListAsync();
        var missing = await db.MissingFields.AsNoTracking().OrderBy(m => m.RecordId).ThenBy(m => m.Position).Select(m => new { m.RecordId, m.FieldKey }).ToListAsync();
        return new Rows([.. contacts.Select(c => (c.RecordId, c.SystemId, c.Email))], [.. missing.Select(m => (m.RecordId, m.FieldKey))]);
    }

    private sealed record Rows(List<(Guid RecordId, Guid SystemId, string? Email)> Contacts, List<(Guid RecordId, string FieldKey)> Missing)
    {
        public bool Equals(Rows? other) => other is not null && Contacts.SequenceEqual(other.Contacts) && Missing.SequenceEqual(other.Missing);

        public override int GetHashCode() => Contacts.Count;
    }
}
~~~~

In `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, replace:

~~~~csharp
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;
~~~~

with:

~~~~csharp
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Dashboard;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;
~~~~

In `tests/Vitals.Api.Tests/SeedingStartupTests.cs`, replace:

~~~~csharp
        Assert.Equal(365, settings["defaultReviewCycleDays"]!.GetValue<int>());
        Assert.DoesNotContain(ReferenceDataSeeder.VersionKey, settings.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await ItemsAsync(admin, "/api/v1/systems"));
    }

    [Fact]
~~~~

with:

~~~~csharp
        Assert.Equal(365, settings["defaultReviewCycleDays"]!.GetValue<int>());
        Assert.DoesNotContain(ReferenceDataSeeder.VersionKey, settings.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await ItemsAsync(admin, "/api/v1/systems"));
    }

    [Fact]
    public async Task Startup_fills_the_dashboards_rows_for_records_saved_before_them_once()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
            await using (var before = factory.With(database, (StartupWork.ReferenceDataKey, "true"), (SampleDataSeeder.EnabledKey, "true"), (StartupWork.SampleDataOutsideDevelopmentKey, "true")))
            {
                // As a database from before the dashboard has it: records, but no rows and no counter.
                using var scope = before.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
                await db.RecordContacts.ExecuteDeleteAsync();
                await db.MissingFields.ExecuteDeleteAsync();
                await db.Counters.Where(c => c.Name == DashboardRowsPass.CounterName).ExecuteDeleteAsync();
            }

            await using var after = factory.With(database);
            using var check = after.Services.CreateScope();
            var filled = check.ServiceProvider.GetRequiredService<VitalsDbContext>();

            Assert.Equal(DashboardRowsPass.Version, (await filled.Counters.SingleAsync(c => c.Name == DashboardRowsPass.CounterName)).Value);
            Assert.Contains("dana.whitfield@riverton.example", await filled.RecordContacts.Select(c => c.Email).ToListAsync());
            Assert.Contains("supportContacts", await filled.MissingFields.Select(m => m.FieldKey).ToListAsync());
            Assert.Equal(0, await check.ServiceProvider.GetRequiredService<DashboardRowsPass>().RunAsync());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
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
error CS0103: The name 'DashboardRowsPass' does not exist in the current context 
error CS0246: The type or namespace name 'DashboardRowsPass' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The pass, and startup running it**

Create `src/Vitals.Data/Dashboard/DashboardRowsPass.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Templates;

namespace Vitals.Data.Dashboard;

/// <summary>
/// Fills the dashboard's projections (<see cref="DashboardRows"/>) for the records saved before they existed (sub-project
/// 5 spec 3 "5a": "a one-off pass fills it for existing records"). Startup runs it under the startup lock, after the
/// migrations; the counter <see cref="CounterName"/> records that it finished, so it runs once a database.
/// <list type="bullet">
/// <item>Each system is written with its components in one SaveChanges. A save that lands meanwhile and replaces rows
/// the pass read makes that SaveChanges fail; the system is then read again and written once more. (A record that had
/// no rows yet has nothing to collide on: a save landing then could leave its rows twice, until its next save. Saves
/// don't land while the pass runs, unless a server on the older version is still running or an earlier pass failed.)</item>
/// <item>A record that can't be read (its document or its template version) is logged and left without rows, and
/// never stops the rest, as search's indexer does. So is a system whose rows can't be written twice.</item>
/// <item>Replacing rows twice does no harm, so a pass that stops part way is simply run again at the next start.</item>
/// </list>
/// </summary>
public sealed class DashboardRowsPass(VitalsDbContext db, RecordProjector projector, ILogger<DashboardRowsPass> logger)
{
    public const string CounterName = "Dashboard:Rows";

    /// <summary>Raise it when the rows gain something every record must be read again for.</summary>
    public const long Version = 1;

    /// <summary>Fills the rows unless that was done before. Returns how many records it gave rows.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Counters.AsNoTracking().AnyAsync(c => c.Name == CounterName && c.Value >= Version, cancellationToken))
        {
            return 0;
        }

        var definitions = new Dictionary<(Guid, int), TemplateDefinition>();
        var systemIds = await db.Records.OfType<SystemRecord>().AsNoTracking().OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(cancellationToken);
        var filled = 0;
        var skipped = 0;
        foreach (var systemId in systemIds)
        {
            for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
            {
                var (written, unreadable) = await SystemAsync(systemId, definitions, cancellationToken);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    filled += written;
                    skipped += unreadable;
                    break;
                }
                catch (DbUpdateException ex) when (attempt < ServerWrites.Attempts)
                {
                    logger.LogInformation(ex, "The dashboard's rows of system {SystemId} changed while they were filled in; reading it again.", systemId);
                }
                catch (DbUpdateException ex)
                {
                    logger.LogWarning(ex, "The dashboard's rows of system {SystemId} could not be filled in; its records get them at their next save.", systemId);
                    skipped += written + unreadable;
                }
                finally
                {
                    db.ChangeTracker.Clear();
                }
            }
        }

        var counter = await db.Counters.SingleOrDefaultAsync(c => c.Name == CounterName, cancellationToken);
        if (counter is null)
        {
            db.Counters.Add(new CounterEntity { Name = CounterName, Value = Version });
        }
        else
        {
            counter.Value = Version;
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Filled in the dashboard's contacts and missing fields for {Count} records saved before them; {Skipped} could not be read.", filled, skipped);
        return filled;
    }

    /// <summary>Replaces the rows of a system and its components, through the change tracker. Returns how many records it gave rows, and how many it couldn't read.</summary>
    private async Task<(int Written, int Unreadable)> SystemAsync(Guid systemId, Dictionary<(Guid, int), TemplateDefinition> definitions, CancellationToken cancellationToken)
    {
        var records = await db.Records
            .AsNoTracking()
            .Where(r => r.Id == systemId || (r is ComponentRecord && ((ComponentRecord)r).SystemId == systemId))
            .ToListAsync(cancellationToken);
        var written = 0;
        var unreadable = 0;
        foreach (var record in records)
        {
            RecordProjection projection;
            try
            {
                projection = projector.Project(RecordDocument.FromJson(record.Document), await DefinitionAsync(record, definitions, cancellationToken));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Record {RecordId} could not be read, so the dashboard has no contacts or missing fields for it until it is saved again.", record.Id);
                unreadable++;
                continue;
            }

            await DashboardRows.ReplaceAsync(db, record, systemId, projection, cancellationToken);
            written++;
        }

        return (written, unreadable);
    }

    private async Task<TemplateDefinition> DefinitionAsync(RecordEntity record, Dictionary<(Guid, int), TemplateDefinition> definitions, CancellationToken cancellationToken)
    {
        var key = (record.TemplateId, record.TemplateVersion);
        if (!definitions.TryGetValue(key, out var definition))
        {
            definition = TemplateDefinitionJson.Deserialize(await db.TemplateVersions
                .AsNoTracking()
                .Where(v => v.TemplateId == record.TemplateId && v.Version == record.TemplateVersion)
                .Select(v => v.Definition)
                .SingleAsync(cancellationToken));
            definitions[key] = definition;
        }

        return definition;
    }
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Export;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
~~~~

with:

~~~~csharp
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Export;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<SearchFeed>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

with:

~~~~csharp
        services.TryAddScoped<SearchFeed>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Data;
using Vitals.Data.Seeding;

namespace Vitals.Api.Hosting;
~~~~

with:

~~~~csharp
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Data;
using Vitals.Data.Dashboard;
using Vitals.Data.Seeding;

namespace Vitals.Api.Hosting;
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
        app.Services.GetRequiredService<ServerReadiness>().StartupDone();
    }

    /// <summary>The work only one server may do at a time: migrations, the roles, reference data, the admin account and sample data.</summary>
    private static async Task RunUnderLockAsync(WebApplication app, IServiceProvider services, ILogger logger)
    {
        try
~~~~

with:

~~~~csharp
        app.Services.GetRequiredService<ServerReadiness>().StartupDone();
    }

    /// <summary>
    /// The work only one server may do at a time: migrations, the dashboard's rows for records saved before them, the
    /// roles, reference data, the admin account and sample data.
    /// </summary>
    private static async Task RunUnderLockAsync(WebApplication app, IServiceProvider services, ILogger logger)
    {
        try
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
            throw;
        }

        await IdentitySeeding.EnsureRolesAsync(services);
        if (app.Configuration.GetValue(ReferenceDataKey, true))
        {
~~~~

with:

~~~~csharp
            throw;
        }

        await FillDashboardRowsAsync(services, logger);
        await IdentitySeeding.EnsureRolesAsync(services);
        if (app.Configuration.GetValue(ReferenceDataKey, true))
        {
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
                    () => services.GetRequiredService<SampleDataSeeder>().SeedAsync(),
                    development ? " To start again, stop the API and delete the development database under App_Data, or set Seed:SampleData=false." : "");
            }
        }
    }

~~~~

with:

~~~~csharp
                    () => services.GetRequiredService<SampleDataSeeder>().SeedAsync(),
                    development ? " To start again, stop the API and delete the development database under App_Data, or set Seed:SampleData=false." : "");
            }
        }
    }

    /// <summary>
    /// The dashboard's contacts and missing fields for records saved before sub-project 5 (once a database). A failure
    /// doesn't stop startup: saves write their own rows, and the pass is tried again at the next start.
    /// </summary>
    private static async Task FillDashboardRowsAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            await services.GetRequiredService<DashboardRowsPass>().RunAsync();
        }
        catch (Exception ex)
        {
            services.GetRequiredService<VitalsDbContext>().ChangeTracker.Clear();
            logger.LogError(ex, "The dashboard's contacts and missing fields could not be filled in for records saved before them. They are tried again at the next start; until then Only mine and Incomplete may leave those records out.");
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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   749, Skipped:     0, Total:   749
Passed!  - Failed:     0, Passed:   883, Skipped:     0, Total:   883
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Data/Dashboard/DashboardRowsPass.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Api.Tests/SeedingStartupTests.cs tests/Vitals.Data.Tests/Dashboard/DashboardRowsPassTests.cs
git commit -q -F - <<'EOF'
feat(data): a one-off pass fills the dashboard's rows for records saved before them, at startup under the lock

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: The dashboard's four panels and Only mine

Decisions 86 to 89. `DashboardService.GetAsync` answers the four panels, each paged on its own, for the signed-in person: Expiring soon (watched dates within 90 days and every one past, soonest first, paged in the database, each with its days left, severity, record and system, owner and first internal contact other than the owner), Needs review (past the review date, most overdue first, then, with a threshold, records not reviewed in that many days, oldest first, each with its age, its cycle and when it is or was due), Incomplete (required fields left empty, systems without an owner email and systems with no knowledge entries, most gaps first) and Recently updated by you (the person's latest change to each record, from the audit log, said in a few words by `DashboardChanges`). Archived records are left out. Only mine narrows the first three through `RecordContacts`; an account without an email gets everything, and the result says so. The page and threshold are checked. A test times the whole dashboard over 500 systems with four components each.

**Files:**
- Create: `src/Vitals.Data/Dashboard/DashboardChanges.cs`, `src/Vitals.Data/Dashboard/DashboardModels.cs`, `src/Vitals.Data/Dashboard/DashboardService.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Dashboard/DashboardChangesTests.cs`, `tests/Vitals.Data.Tests/Dashboard/DashboardPerformanceTests.cs`, `tests/Vitals.Data.Tests/Dashboard/DashboardServiceTests.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Dashboard/DashboardServiceTests.cs`:

~~~~csharp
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
~~~~

Create `tests/Vitals.Data.Tests/Dashboard/DashboardChangesTests.cs`:

~~~~csharp
using Vitals.Core.Records;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>What "Recently updated by you" says a change was.</summary>
public class DashboardChangesTests
{
    private static readonly Guid EntryId = Guid.CreateVersion7();

    [Theory]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"document":{"values":{"vendorName":{"old":"A","new":"B"}}}}""", "Changed Vendor")]
    [InlineData(AuditEntityTypes.Component, AuditAction.Update, """{"name":{"old":"A","new":"B"},"ownerEmail":{"old":null,"new":"x@y.example"}}""", "Changed Identity")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"shortDescription":{"old":"A","new":"B"},"document":{"values":{"certificates":{"old":[],"new":[]},"vendorName":{"old":"A","new":"B"}}}}""", "Changed Identity, Vendor and Certificates")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"document":{"values":{"gone":{"old":"A","new":null}},"extraFields":{"old":[],"new":[]}}}""", "Changed its own fields")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"nextReviewDue":{"old":"2026-12-01","new":"2027-03-01"}}""", "Changed the review date")]
    [InlineData(AuditEntityTypes.Component, AuditAction.Update, """{"parentComponentId":{"old":null,"new":"01a11c66-5450-721c-ae88-6ece9337b814"},"sortOrder":{"old":0,"new":2}}""", "Moved")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{}""", "Changed")]
    [InlineData(AuditEntityTypes.System, AuditAction.Create, """{"name":{"new":"Harbor HR"}}""", "Created")]
    [InlineData(AuditEntityTypes.System, AuditAction.Review, """{"lastReviewedAt":{"old":null,"new":"2026-10-03T14:30:00Z"}}""", "Marked as reviewed")]
    [InlineData(AuditEntityTypes.System, AuditAction.UpgradeTemplate, """{"templateVersion":{"old":1,"new":2}}""", "Moved to its template’s new version")]
    [InlineData(AuditEntityTypes.System, AuditAction.Restore, """{"isArchived":{"old":true,"new":false}}""", "Restored")]
    [InlineData(AuditEntityTypes.KnowledgeEntry, AuditAction.Create, """{"number":{"new":31},"title":{"new":"Export fails"}}""", "Added KB-0031")]
    [InlineData(AuditEntityTypes.KnowledgeEntry, AuditAction.Update, """{"title":{"old":"A","new":"B"}}""", "Changed KB-0042")]
    [InlineData(AuditEntityTypes.KnowledgeEntry, AuditAction.Delete, """{"number":{"old":7},"title":{"old":"Old"}}""", "Deleted KB-0007")]
    [InlineData(AuditEntityTypes.Link, AuditAction.Create, """{}""", "Added a link")]
    [InlineData(AuditEntityTypes.Link, AuditAction.Delete, """{}""", "Removed a link")]
    [InlineData(AuditEntityTypes.Attachment, AuditAction.Create, """{"fileName":{"new":"runbook.pdf"}}""", "Uploaded runbook.pdf")]
    [InlineData(AuditEntityTypes.Attachment, AuditAction.Delete, """{"fileName":{"old":"diagram.png"}}""", "Deleted diagram.png")]
    [InlineData(AuditEntityTypes.SecretValue, AuditAction.Create, """{"value":{"redacted":true}}""", "Stored a secret’s value")]
    [InlineData(AuditEntityTypes.SecretValue, AuditAction.Delete, """{"value":{"redacted":true}}""", "Cleared a secret’s value")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, "not json", "Changed")]
    public void A_change_is_said_in_a_few_words(string entityType, AuditAction action, string changes, string said) =>
        Assert.Equal(said, DashboardChanges.Describe([Event(entityType, action, changes)], Layout(), new Dictionary<Guid, long> { [EntryId] = 42 }));

    [Fact]
    public void A_records_own_event_speaks_for_the_save()
    {
        var review = Event(AuditEntityTypes.Review, AuditAction.Review, """{"note":{"new":"Checked."}}""");
        var record = Event(AuditEntityTypes.System, AuditAction.Review, """{"lastReviewedAt":{"old":null,"new":"2026-10-03T14:30:00Z"}}""");
        var entry = Event(AuditEntityTypes.KnowledgeEntry, AuditAction.Create, """{"number":{"new":3}}""");
        var update = Event(AuditEntityTypes.System, AuditAction.Update, """{"name":{"old":"A","new":"B"}}""");

        Assert.Equal("Marked as reviewed", DashboardChanges.Describe([review, record], Layout(), new Dictionary<Guid, long>()));
        Assert.Equal("Changed Identity", DashboardChanges.Describe([entry, update], Layout(), new Dictionary<Guid, long>()));
        Assert.Equal("Added KB-0003", DashboardChanges.Describe([entry], null, new Dictionary<Guid, long>()));
    }

    [Fact]
    public void Without_the_records_layout_sections_cant_be_named()
    {
        Assert.Equal(
            "Changed its own fields",
            DashboardChanges.Describe([Event(AuditEntityTypes.System, AuditAction.Update, """{"document":{"values":{"vendorName":{"old":"A","new":"B"}}}}""")], null, new Dictionary<Guid, long>()));
        Assert.Equal(
            "Changed a knowledge entry",
            DashboardChanges.Describe([Event(AuditEntityTypes.KnowledgeEntry, AuditAction.Update, "{}")], null, new Dictionary<Guid, long>()));
    }

    private static AuditEventEntity Event(string entityType, AuditAction action, string changes) => new()
    {
        At = TestData.Now,
        UserName = "Michael Munnis",
        EntityType = entityType,
        EntityId = entityType == AuditEntityTypes.KnowledgeEntry && action == AuditAction.Update ? EntryId.ToString() : Guid.CreateVersion7().ToString(),
        Action = action,
        Changes = changes,
    };

    /// <summary>Vendor (vendor name) before Certificates, as the record shows them.</summary>
    private static EffectiveLayout Layout() => EffectiveLayout.Build(
        new()
        {
            Sections =
            [
                new() { Key = "vendor", Title = "Vendor", Order = 40 },
                new() { Key = "certs", Title = "Certificates", Order = 50 },
            ],
            Fields =
            [
                new() { Key = "vendorName", Section = "vendor", Label = "Vendor name", Type = "text", Order = 10 },
                new() { Key = "certificates", Section = "certs", Label = "Certificates", Type = "list", Settings = new() { ["itemType"] = "certificate" }, Order = 10 },
            ],
        },
        new RecordDocument());
}
~~~~

Create `tests/Vitals.Data.Tests/Dashboard/DashboardPerformanceTests.cs`:

~~~~csharp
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
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
~~~~

with:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewScheduleService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<TemplateService>(), first.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<TemplateService>(), second.ServiceProvider.GetRequiredService<TemplateService>());
    }

    [Fact]
~~~~

with:

~~~~csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewScheduleService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<TemplateService>(), first.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<TemplateService>(), second.ServiceProvider.GetRequiredService<TemplateService>());
    }

    [Fact]
    public void Dashboard_services_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardRowsPass>());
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
error CS0103: The name 'ExpirySeverity' does not exist in the current context 
error CS0246: The type or namespace name 'DashboardQuery' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'DashboardResult' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'DashboardService' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The panels, the change descriptions and the service's registration**

Create `src/Vitals.Data/Dashboard/DashboardModels.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Records;

namespace Vitals.Data.Dashboard;

/// <summary>One panel's page: which page (from 1) and how many rows a page has.</summary>
public sealed record DashboardPage(int Page = 1, int PageSize = DashboardQuery.DefaultPageSize);

/// <summary>
/// What the dashboard asks for (sub-project 5 spec 3 "5a"): whether to narrow every panel but "Recently updated" to the
/// signed-in person's records, the review threshold (records not reviewed in this many days or more also need review;
/// null or 0 is off), and each panel's page.
/// </summary>
public sealed record DashboardQuery
{
    public const int DefaultPageSize = 5;

    public const int MaxPageSize = 100;

    /// <summary>The longest review threshold, ten years.</summary>
    public const int MaxReviewThresholdDays = 3650;

    public bool Mine { get; init; }

    public int? ReviewThresholdDays { get; init; }

    public DashboardPage Expiring { get; init; } = new();

    public DashboardPage Review { get; init; } = new();

    public DashboardPage Incomplete { get; init; } = new();

    public DashboardPage Recent { get; init; } = new();
}

/// <summary>A panel's rows on the page asked for, and how many rows it has in all.</summary>
public sealed record DashboardPanel<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>
/// The record a row is about: a system (its own <see cref="SystemId"/>) or a component (its system's name and class
/// with it, since a component takes its system's class).
/// </summary>
public sealed record DashboardRecord(Guid Id, RecordKind Kind, string Name, Guid SystemId, string SystemName, string? ClassCode);

/// <summary>How soon a watched date comes: within 7 days or past (critical), within 30 (warning), within 90 (upcoming).</summary>
public enum ExpirySeverity
{
    Critical,
    Warning,
    Upcoming,
}

/// <summary>
/// A certificate, secret or watched date that expires within 90 days or has expired, with who to contact: the
/// record's owner and its first internal support contact other than the owner (a component without its own takes
/// its system's).
/// </summary>
public sealed record ExpiringRow(
    DashboardRecord Record,
    string FieldKey,
    Guid? ItemId,
    WatchKind Kind,
    string Name,
    DateOnly ExpiresOn,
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
    string? Owner,
    DateTime? LastReviewedAt,
    DateOnly CountedFrom,
    int AgeDays,
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays);

/// <summary>What a record is missing.</summary>
public enum GapKind
{
    /// <summary>A required field left empty (<see cref="Gap.FieldKey"/> and <see cref="Gap.Label"/> say which).</summary>
    Required,

    /// <summary>A system without an owner email, so no one is its owner for reminders.</summary>
    OwnerEmail,

    /// <summary>A system with no knowledge entries, on itself or on any of its active components.</summary>
    Knowledge,
}

public sealed record Gap(GapKind Kind, string? FieldKey = null, string? Label = null);

/// <summary>A record with something missing, and every gap: required fields in layout order, then the owner, then knowledge.</summary>
public sealed record IncompleteRow(DashboardRecord Record, IReadOnlyList<Gap> Gaps);

/// <summary>A record the signed-in person changed, when they last did, and what that change was ("Changed Environments").</summary>
public sealed record RecentRow(DashboardRecord Record, DateTime At, string Change);

/// <summary>
/// The dashboard (sub-project 5 spec 3 "5a"). <see cref="Today"/> is the UTC day every count of days is from.
/// <see cref="Email"/> is the signed-in account's email address, lower case, or null when it has none (Only mine can't
/// be used then); <see cref="Mine"/> says whether the panels were narrowed to it. <see cref="Systems"/> counts the active
/// systems in view (with Mine, those the person owns or is an internal contact of).
/// </summary>
public sealed record DashboardResult(
    DateOnly Today,
    bool Mine,
    string? Email,
    int Systems,
    DashboardPanel<ExpiringRow> Expiring,
    DashboardPanel<ReviewRow> Review,
    DashboardPanel<IncompleteRow> Incomplete,
    DashboardPanel<RecentRow> Recent);
~~~~

Create `src/Vitals.Data/Dashboard/DashboardService.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;

namespace Vitals.Data.Dashboard;

/// <summary>
/// The dashboard's four panels (sub-project 5 spec 3 "5a"), each paged on its own, for everyone who can read. Archived
/// records are left out of every panel. Days are counted from today's UTC date, as review dates are.
/// <list type="bullet">
/// <item><b>Expiring soon:</b> <c>ExpiryWatches</c> that expire within 90 days or have expired, soonest first, read and
/// paged in the database.</item>
/// <item><b>Needs review:</b> records past their review date (<c>NextReviewDue</c> before today), most overdue first,
/// then, with a threshold, records not reviewed (or, never reviewed, added) that many days ago or more, oldest first.</item>
/// <item><b>Incomplete:</b> records with required fields left empty (<c>MissingFields</c>), systems without an owner
/// email, and systems with no knowledge entries on themselves or their active components, most gaps first.</item>
/// <item><b>Recently updated by you:</b> the records the signed-in person changed (the audit log; exports and reveals
/// aren't changes), the latest first, each with what that change was.</item>
/// </list>
/// <b>Only mine</b> narrows the first three to records whose owner or internal support contact has the account's email
/// (ignoring case, through <c>RecordContacts</c>); a component counts its system's people too. An account without an
/// email gets everything, and the result says so.
/// </summary>
public sealed class DashboardService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
{
    public const int ExpiringWithinDays = 90;
    public const int CriticalWithinDays = 7;
    public const int WarningWithinDays = 30;

    public async Task<OperationResult<DashboardResult>> GetAsync(DashboardQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        CheckPage("expiring", query.Expiring, errors);
        CheckPage("review", query.Review, errors);
        CheckPage("incomplete", query.Incomplete, errors);
        CheckPage("recent", query.Recent, errors);
        if (query.ReviewThresholdDays is < 0 or > DashboardQuery.MaxReviewThresholdDays)
        {
            errors.Add(new FieldError("reviewThresholdDays", $"Use a number of days from 0 (off) to {DashboardQuery.MaxReviewThresholdDays:N0}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<DashboardResult>.Invalid(errors);
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var email = await EmailAsync(cancellationToken);
        var mine = query.Mine && email is not null ? await MineAsync(email, cancellationToken) : null;
        var records = new RecordCache(db);

        return OperationResult<DashboardResult>.Ok(new DashboardResult(
            today,
            mine is not null,
            email,
            await SystemsAsync(mine, cancellationToken),
            await ExpiringAsync(today, mine, query.Expiring, records, cancellationToken),
            await ReviewAsync(today, query.ReviewThresholdDays ?? 0, mine, query.Review, records, cancellationToken),
            await IncompleteAsync(mine, query.Incomplete, records, cancellationToken),
            await RecentAsync(query.Recent, records, cancellationToken)));
    }

    /// <summary>How soon a date that is <paramref name="daysLeft"/> days away is (negative: past).</summary>
    public static ExpirySeverity SeverityOf(int daysLeft) => daysLeft switch
    {
        <= CriticalWithinDays => ExpirySeverity.Critical,
        <= WarningWithinDays => ExpirySeverity.Warning,
        _ => ExpirySeverity.Upcoming,
    };

    private static void CheckPage(string panel, DashboardPage page, List<FieldError> errors)
    {
        if (page.Page < 1)
        {
            errors.Add(new FieldError($"{panel}Page", "Use a page number of 1 or more."));
        }

        if (page.PageSize is < 1 or > DashboardQuery.MaxPageSize)
        {
            errors.Add(new FieldError($"{panel}PageSize", $"Use a page size from 1 to {DashboardQuery.MaxPageSize}."));
        }
    }

    private static int Skip(DashboardPage page) => (int)Math.Min((long)(page.Page - 1) * page.PageSize, int.MaxValue);

    /// <summary>The signed-in account's email, trimmed and in lower case, or null.</summary>
    private async Task<string?> EmailAsync(CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
        {
            return null;
        }

        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
    }

    /// <summary>The active records whose owner or internal support contact has <paramref name="email"/>, and their systems.</summary>
    private async Task<Mine> MineAsync(string email, CancellationToken cancellationToken)
    {
        var rows = await (
                from c in db.RecordContacts.AsNoTracking()
                join r in db.Records on c.RecordId equals r.Id
                where !r.IsArchived && c.Email == email && c.Role != RecordContactRole.External
                select new { c.RecordId, c.SystemId })
            .Distinct()
            .ToListAsync(cancellationToken);
        return new Mine([.. rows.Select(r => r.RecordId).Distinct()], [.. rows.Select(r => r.SystemId).Distinct()]);
    }

    /// <summary>The active systems in view: with Only mine, those the person owns or supports, or one of whose components.</summary>
    private async Task<int> SystemsAsync(Mine? mine, CancellationToken cancellationToken)
    {
        var systems = db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => !s.IsArchived);
        if (mine is not null)
        {
            var ids = mine.SystemIds;
            systems = systems.Where(s => ids.Contains(s.Id));
        }

        return await systems.CountAsync(cancellationToken);
    }

    private async Task<DashboardPanel<ExpiringRow>> ExpiringAsync(DateOnly today, Mine? mine, DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        var horizon = today.AddDays(ExpiringWithinDays);
        var watches =
            from w in db.ExpiryWatches.AsNoTracking()
            join r in db.Records on w.RecordId equals r.Id
            where !r.IsArchived && w.ExpiresOn <= horizon
            select w;
        if (mine is not null)
        {
            var ids = mine.RecordIds;
            watches = watches.Where(w => ids.Contains(w.RecordId) || ids.Contains(w.SystemId));
        }

        var total = await watches.CountAsync(cancellationToken);
        var rows = await watches
            .OrderBy(w => w.ExpiresOn)
            .ThenBy(w => w.Name)
            .ThenBy(w => w.Id)
            .Skip(Skip(page))
            .Take(page.PageSize)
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

    private async Task<DashboardPanel<ReviewRow>> ReviewAsync(DateOnly today, int threshold, Mine? mine, DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        var active = db.Records.AsNoTracking().Where(r => !r.IsArchived);
        if (mine is not null)
        {
            var ids = mine.RecordIds;
            active = active.Where(r => ids.Contains(r.Id) || (r is ComponentRecord && ids.Contains(((ComponentRecord)r).SystemId)));
        }

        // Not reviewed in `threshold` days or more: the day it counts from is on or before today - threshold.
        var candidates = threshold > 0
            ? active.Where(r => r.NextReviewDue < today || (r.LastReviewedAt ?? r.CreatedAt) < today.AddDays(1 - threshold).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
            : active.Where(r => r.NextReviewDue < today);
        var rows = await candidates
            .Select(r => new
            {
                r.Id,
                SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                r.Name,
                r.NextReviewDue,
                r.LastReviewedAt,
                r.CreatedAt,
            })
            .ToListAsync(cancellationToken);
        var ordered = rows
            .OrderBy(r => r.NextReviewDue < today ? 0 : 1)
            .ThenBy(r => r.NextReviewDue < today ? r.NextReviewDue.DayNumber : 0)
            .ThenBy(r => DateOnly.FromDateTime(r.LastReviewedAt ?? r.CreatedAt))
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id)
            .ToList();
        var shown = ordered.Skip(Skip(page)).Take(page.PageSize).ToList();
        await records.LoadAsync(shown.Select(r => r.Id), cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);

        var items = shown.Select(r =>
        {
            var record = records.Describe(r.Id);
            var from = DateOnly.FromDateTime(r.LastReviewedAt ?? r.CreatedAt);
            var overdue = r.NextReviewDue < today;
            return new ReviewRow(
                record,
                People(records.Get(r.Id), records.Get(r.SystemId), null).Owner,
                r.LastReviewedAt,
                from,
                today.DayNumber - from.DayNumber,
                cycles.ForClass(record.ClassCode) ?? cycles.DefaultCycleDays,
                r.NextReviewDue,
                overdue ? today.DayNumber - r.NextReviewDue.DayNumber : null,
                overdue ? null : r.NextReviewDue.DayNumber - today.DayNumber);
        });
        return new DashboardPanel<ReviewRow>([.. items], ordered.Count, page.Page, page.PageSize);
    }

    private async Task<DashboardPanel<IncompleteRow>> IncompleteAsync(Mine? mine, DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        var active = await db.Records
            .AsNoTracking()
            .Where(r => !r.IsArchived)
            .Select(r => new
            {
                r.Id,
                IsSystem = r is SystemRecord,
                SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                r.Name,
                r.OwnerEmail,
            })
            .ToListAsync(cancellationToken);
        var missing = await (
                from m in db.MissingFields.AsNoTracking()
                join r in db.Records on m.RecordId equals r.Id
                where !r.IsArchived
                group m by m.RecordId into g
                select new { RecordId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(m => m.RecordId, m => m.Count, cancellationToken);
        var withEntries = (await (
                from k in db.KnowledgeEntries.AsNoTracking()
                join r in db.Records on k.RecordId equals r.Id
                where !r.IsArchived
                select r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

        var ordered = active
            .Where(r => mine is null || mine.Includes(r.Id, r.SystemId))
            .Select(r => new
            {
                r.Id,
                r.Name,
                Required = missing.GetValueOrDefault(r.Id),
                OwnerEmail = r.IsSystem && string.IsNullOrWhiteSpace(r.OwnerEmail),
                Knowledge = r.IsSystem && !withEntries.Contains(r.Id),
            })
            .Select(r => new { r.Id, r.Name, r.Required, r.OwnerEmail, r.Knowledge, Gaps = r.Required + (r.OwnerEmail ? 1 : 0) + (r.Knowledge ? 1 : 0) })
            .Where(r => r.Gaps > 0)
            .OrderByDescending(r => r.Gaps)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id)
            .ToList();
        var shown = ordered.Skip(Skip(page)).Take(page.PageSize).ToList();
        var shownIds = shown.Select(r => r.Id).ToList();
        await records.LoadAsync(shownIds, cancellationToken);
        var fields = (await db.MissingFields
                .AsNoTracking()
                .Where(m => shownIds.Contains(m.RecordId))
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.RecordId);

        var items = shown.Select(r => new IncompleteRow(
            records.Describe(r.Id),
            [
                .. fields[r.Id].OrderBy(m => m.Position).Select(m => new Gap(GapKind.Required, m.FieldKey, m.Label)),
                .. r.OwnerEmail ? [new Gap(GapKind.OwnerEmail)] : Array.Empty<Gap>(),
                .. r.Knowledge ? [new Gap(GapKind.Knowledge)] : Array.Empty<Gap>(),
            ]));
        return new DashboardPanel<IncompleteRow>([.. items], ordered.Count, page.Page, page.PageSize);
    }

    private async Task<DashboardPanel<RecentRow>> RecentAsync(DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
        {
            return new DashboardPanel<RecentRow>([], 0, page.Page, page.PageSize);
        }

        var latest =
            from e in db.AuditEvents.AsNoTracking()
            where e.UserId == userId && e.RecordId != null && e.Action != AuditAction.Export && e.Action != AuditAction.Reveal
            group e by e.RecordId into g
            select new { RecordId = g.Key, At = g.Max(e => e.At) };
        var changed =
            from l in latest
            join r in db.Records on l.RecordId equals (Guid?)r.Id
            where !r.IsArchived
            select new { RecordId = r.Id, l.At };
        var total = await changed.CountAsync(cancellationToken);
        var shown = await changed
            .OrderByDescending(c => c.At)
            .ThenBy(c => c.RecordId)
            .Skip(Skip(page))
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);
        if (shown.Count == 0)
        {
            return new DashboardPanel<RecentRow>([], total, page.Page, page.PageSize);
        }

        var ids = shown.Select(c => (Guid?)c.RecordId).ToList();
        var oldest = shown.Min(c => c.At);
        var events = (await db.AuditEvents
                .AsNoTracking()
                .Where(e => e.UserId == userId && ids.Contains(e.RecordId) && e.At >= oldest)
                .ToListAsync(cancellationToken))
            .ToLookup(e => (e.RecordId!.Value, e.At));
        await records.LoadAsync(shown.Select(c => c.RecordId), cancellationToken);
        var layouts = await LayoutsAsync(shown.Select(c => c.RecordId), cancellationToken);
        var entryIds = events.SelectMany(g => g).Where(e => e.EntityType == Audit.AuditEntityTypes.KnowledgeEntry && Guid.TryParse(e.EntityId, out _)).Select(e => Guid.Parse(e.EntityId)).ToList();
        var numbers = await db.KnowledgeEntries.AsNoTracking().Where(k => entryIds.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => k.Number, cancellationToken);

        var items = shown.Select(c => new RecentRow(
            records.Describe(c.RecordId),
            c.At,
            DashboardChanges.Describe([.. events[(c.RecordId, c.At)]], layouts.GetValueOrDefault(c.RecordId), numbers)));
        return new DashboardPanel<RecentRow>([.. items], total, page.Page, page.PageSize);
    }

    /// <summary>Each record's layout, so a change to its fields can be told by their sections' titles; none for a record that can't be read.</summary>
    private async Task<Dictionary<Guid, EffectiveLayout>> LayoutsAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        var documents = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.TemplateId, r.TemplateVersion, r.Document })
            .ToListAsync(cancellationToken);
        var definitions = new Dictionary<(Guid, int), string?>();
        foreach (var (templateId, version) in documents.Select(d => (d.TemplateId, d.TemplateVersion)).Distinct())
        {
            definitions[(templateId, version)] = await db.TemplateVersions
                .AsNoTracking()
                .Where(v => v.TemplateId == templateId && v.Version == version)
                .Select(v => v.Definition)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var layouts = new Dictionary<Guid, EffectiveLayout>();
        foreach (var d in documents)
        {
            try
            {
                if (definitions[(d.TemplateId, d.TemplateVersion)] is { } definition)
                {
                    layouts[d.Id] = EffectiveLayout.Build(TemplateDefinitionJson.Deserialize(definition), RecordDocument.FromJson(d.Document));
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Said without its sections' titles.
            }
        }

        return layouts;
    }

    /// <summary>The internal support contacts of these records, in each list's order.</summary>
    private async Task<ILookup<Guid, RecordContactEntity>> InternalContactsAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        return (await db.RecordContacts
                .AsNoTracking()
                .Where(c => ids.Contains(c.RecordId) && c.Role == RecordContactRole.Internal)
                .ToListAsync(cancellationToken))
            .OrderBy(c => c.Position)
            .ToLookup(c => c.RecordId);
    }

    /// <summary>
    /// Who to contact about a record: its owner (name, or email when it has no name) and its first internal support
    /// contact who isn't the owner. A component without its own takes its system's.
    /// </summary>
    private static (string? Owner, string? Contact) People(RecordCache.Row record, RecordCache.Row system, ILookup<Guid, RecordContactEntity>? contacts)
    {
        var owner = OwnerOf(record) is { } own ? (own, record) : OwnerOf(system) is { } inherited ? (inherited, system) : (null, record);
        if (contacts is null)
        {
            return (owner.Item1, null);
        }

        var list = contacts[record.Id].Any() ? contacts[record.Id] : contacts[system.Id];
        var contact = list.FirstOrDefault(c => !IsOwner(c, owner.Item2));
        return (owner.Item1, contact?.Name ?? contact?.Email);
    }

    private static string? OwnerOf(RecordCache.Row record) =>
        !string.IsNullOrWhiteSpace(record.OwnerName) ? record.OwnerName.Trim() : !string.IsNullOrWhiteSpace(record.OwnerEmail) ? record.OwnerEmail.Trim() : null;

    private static bool IsOwner(RecordContactEntity contact, RecordCache.Row owner) =>
        (contact.Email is not null && string.Equals(contact.Email, owner.OwnerEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
        || (contact.Name is not null && string.Equals(contact.Name, owner.OwnerName?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The records the person owns or supports (<see cref="RecordIds"/>) and those records' systems (<see cref="SystemIds"/>).
    /// A record is theirs when it is one of them, or a component of one.
    /// </summary>
    private sealed class Mine(List<Guid> recordIds, List<Guid> systemIds)
    {
        private readonly HashSet<Guid> _records = [.. recordIds];

        public List<Guid> RecordIds { get; } = recordIds;

        public List<Guid> SystemIds { get; } = systemIds;

        public bool Includes(Guid recordId, Guid systemId) => _records.Contains(recordId) || _records.Contains(systemId);
    }

    /// <summary>The records the rows of one dashboard name, with their systems, read once.</summary>
    private sealed class RecordCache(VitalsDbContext db)
    {
        private readonly Dictionary<Guid, Row> _rows = [];

        public async Task LoadAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
        {
            await ReadAsync(recordIds, cancellationToken);
            await ReadAsync(_rows.Values.Select(r => r.SystemId), cancellationToken);
        }

        public Row Get(Guid id) => _rows[id];

        public DashboardRecord Describe(Guid id)
        {
            var row = _rows[id];
            var system = _rows[row.SystemId];
            return new DashboardRecord(row.Id, row.IsSystem ? RecordKind.System : RecordKind.Component, row.Name, system.Id, system.Name, system.ClassCode);
        }

        private async Task ReadAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
        {
            var wanted = recordIds.Where(id => !_rows.ContainsKey(id)).Distinct().ToList();
            if (wanted.Count == 0)
            {
                return;
            }

            var rows = await db.Records
                .AsNoTracking()
                .Where(r => wanted.Contains(r.Id))
                .Select(r => new Row(
                    r.Id,
                    r is SystemRecord,
                    r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                    r.Name,
                    r is SystemRecord ? ((SystemRecord)r).ClassCode : null,
                    r.OwnerName,
                    r.OwnerEmail))
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                _rows[row.Id] = row;
            }
        }

        public sealed record Row(Guid Id, bool IsSystem, Guid SystemId, string Name, string? ClassCode, string? OwnerName, string? OwnerEmail);
    }
}
~~~~

Create `src/Vitals.Data/Dashboard/DashboardChanges.cs`:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitals.Core.Records;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;

namespace Vitals.Data.Dashboard;

/// <summary>
/// What a person's change to a record was, in a few words, from the audit events one save wrote ("Recently updated by
/// you"): "Created", "Changed Identity and Certificates and secrets", "Marked as reviewed", "Added KB-0031",
/// "Uploaded runbook.pdf". A record's own event speaks for the save; a change to its fields is told by their sections'
/// titles, its columns as Identity (as the edit page groups them).
/// </summary>
public static class DashboardChanges
{
    /// <summary>The columns of a record the edit page shows in its Identity section.</summary>
    private static readonly HashSet<string> Identity = new(StringComparer.Ordinal)
    {
        "name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail",
    };

    private static readonly HashSet<string> Place = new(StringComparer.Ordinal) { "parentComponentId", "sortOrder" };

    /// <param name="events">The events of one save of one record by one person.</param>
    /// <param name="layout">The record's layout now, for its sections' titles (null when it can't be read).</param>
    /// <param name="entryNumbers">Knowledge entries' numbers by id, for those still there.</param>
    public static string Describe(IReadOnlyList<AuditEventEntity> events, EffectiveLayout? layout, IReadOnlyDictionary<Guid, long> entryNumbers)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(entryNumbers);
        var change = events
            .OrderBy(e => e.EntityType is AuditEntityTypes.System or AuditEntityTypes.Component ? 0 : 1)
            .ThenBy(e => e.Id)
            .FirstOrDefault();
        if (change is null)
        {
            return "Changed";
        }

        var changes = Parse(change.Changes);
        return (change.EntityType, change.Action) switch
        {
            (_, AuditAction.Review) => "Marked as reviewed",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.Create) => "Created",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.UpgradeTemplate) => "Moved to its template’s new version",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.Restore) => "Restored",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.Archive) => "Archived",
            (AuditEntityTypes.System or AuditEntityTypes.Component, _) => RecordChange(changes, layout),
            (AuditEntityTypes.KnowledgeEntry, var action) => $"{Verb(action, "Added", "Deleted", "Changed")} {EntryNumber(change, changes, entryNumbers)}".TrimEnd(),
            (AuditEntityTypes.Link, var action) => $"{Verb(action, "Added", "Removed", "Changed")} a link",
            (AuditEntityTypes.Attachment, var action) => $"{Verb(action, "Uploaded", "Deleted", "Changed")} {Text(changes, "fileName") ?? "a file"}",
            (AuditEntityTypes.SecretValue, AuditAction.Delete) => "Cleared a secret’s value",
            (AuditEntityTypes.SecretValue, _) => "Stored a secret’s value",
            _ => "Changed",
        };
    }

    private static string Verb(AuditAction action, string created, string deleted, string updated) => action switch
    {
        AuditAction.Create => created,
        AuditAction.Delete => deleted,
        _ => updated,
    };

    /// <summary>"Changed Identity, Vendor and Certificates and secrets", the sections in the record's order.</summary>
    private static string RecordChange(JsonObject changes, EffectiveLayout? layout)
    {
        var parts = new List<string>();
        if (changes.Any(c => Identity.Contains(c.Key)))
        {
            parts.Add("Identity");
        }

        if (changes["document"] is JsonObject document)
        {
            var keys = (document["values"] as JsonObject)?.Select(v => v.Key).ToHashSet(StringComparer.Ordinal) ?? [];
            var sections = layout?.Sections
                .Where(s => s.Fields.Any(f => keys.Contains(f.Definition.Key)))
                .Select(s => s.Section.Title)
                .ToList() ?? [];
            var known = layout?.AllFields.Select(f => f.Definition.Key).ToHashSet(StringComparer.Ordinal) ?? [];
            parts.AddRange(sections.Where(title => !parts.Contains(title)));
            if (keys.Any(k => !known.Contains(k)) || document.ContainsKey("extraSections") || document.ContainsKey("extraFields"))
            {
                parts.Add("its own fields");
            }
        }

        if (changes.ContainsKey("nextReviewDue") || changes.ContainsKey("lastReviewedAt"))
        {
            parts.Add("the review date");
        }

        if (parts.Count > 0)
        {
            return $"Changed {Join(parts)}";
        }

        return changes.Any(c => Place.Contains(c.Key)) ? "Moved" : "Changed";
    }

    private static string Join(List<string> parts) => parts.Count == 1
        ? parts[0]
        : $"{string.Join(", ", parts.SkipLast(1))} and {parts[^1]}";

    private static string EntryNumber(AuditEventEntity change, JsonObject changes, IReadOnlyDictionary<Guid, long> numbers)
    {
        var number = changes["number"] is JsonObject pair ? Long(pair["new"]) ?? Long(pair["old"]) : null;
        if (number is null && Guid.TryParse(change.EntityId, out var id) && numbers.TryGetValue(id, out var stored))
        {
            number = stored;
        }

        return number is { } n ? KnowledgeEntryService.FormatNumber(n) : "a knowledge entry";
    }

    private static long? Long(JsonNode? node) => node is JsonValue value && value.TryGetValue<long>(out var number) ? number : null;

    private static string? Text(JsonObject changes, string property) =>
        changes[property] is JsonObject pair && (pair["new"] ?? pair["old"]) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonObject Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<SearchFeed>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<SearchFeed>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<DashboardService>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   797, Skipped:     0, Total:   797
Passed!  - Failed:     0, Passed:   883, Skipped:     0, Total:   883
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Dashboard/DashboardChanges.cs src/Vitals.Data/Dashboard/DashboardModels.cs src/Vitals.Data/Dashboard/DashboardService.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Data.Tests/Dashboard/DashboardChangesTests.cs tests/Vitals.Data.Tests/Dashboard/DashboardPerformanceTests.cs tests/Vitals.Data.Tests/Dashboard/DashboardServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -q -F - <<'EOF'
feat(data): the dashboard's four panels (expiring soon, needs review, incomplete, recently updated by you) and Only mine

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: `GET dashboard`

Decision 90. The endpoint, for everyone who can read (`Policies.CanRead`, the group's), with `mine`, `reviewThresholdDays` and each panel's `…Page` and `…PageSize`; problems are a 400 keyed by the parameter. The contracts (`DashboardResponse`, one panel type and one item type a panel, `DashboardRecordSummary`, `DashboardGap`) are declared in OpenAPI and the client's types are regenerated. `EndpointProtectionTests` lists it.

**Files:**
- Create: `src/Vitals.Api/Contracts/DashboardContracts.cs`, `src/Vitals.Api/Endpoints/DashboardEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Generated: `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/DashboardEndpointsTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/DashboardEndpointsTests.cs`:

~~~~csharp
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary><c>GET dashboard</c> (sub-project 5 spec 3 "5a"). Each test has a database of its own, so the counts are its own.</summary>
public class DashboardEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_reader_gets_the_four_panels_with_their_counts()
    {
        var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var reader = await ApiSession.WithRoleAsync(host, Roles.Reader);
        var harbor = await CreateAsync(editor, templates.System, "Harbor HR", Day(12), owner: "dana.whitfield@riverton.example");
        await CreateAsync(editor, templates.System, "Permit Portal", Day(-3));

        var dashboard = await DashboardAsync(reader, "");
        var editors = await DashboardAsync(editor, "?recentPageSize=1");

        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.Parse(dashboard["today"]!.GetValue<string>(), CultureInfo.InvariantCulture));
        Assert.Equal((false, 2), (dashboard["mine"]!.GetValue<bool>(), dashboard["systems"]!.GetValue<int>()));
        var expiring = dashboard["expiring"]!;
        Assert.Equal((2, 1, 5), (expiring["total"]!.GetValue<int>(), expiring["page"]!.GetValue<int>(), expiring["pageSize"]!.GetValue<int>()));
        var first = expiring["items"]![0]!;
        Assert.Equal(
            ("Permit Portal", "system", "date", "Renewal date", -3, "critical"),
            (first["record"]!["name"]!.GetValue<string>(), first["record"]!["kind"]!.GetValue<string>(), first["kind"]!.GetValue<string>(), first["name"]!.GetValue<string>(), first["daysLeft"]!.GetValue<int>(), first["severity"]!.GetValue<string>()));
        Assert.Equal(("warning", "dana.whitfield@riverton.example"), (expiring["items"]![1]!["severity"]!.GetValue<string>(), expiring["items"]![1]!["owner"]!.GetValue<string>()));
        Assert.Equal(harbor, expiring["items"]![1]!["record"]!["id"]!.GetValue<Guid>());
        Assert.Equal(0, dashboard["review"]!["total"]!.GetValue<int>());

        // Harbor HR has its vendor's name and an owner email: no knowledge entries is all it lacks.
        var incomplete = dashboard["incomplete"]!["items"]!.AsArray();
        Assert.Equal(
            ["Permit Portal: required vendorName Vendor name, ownerEmail, knowledge", "Harbor HR: knowledge"],
            incomplete.Select(i => $"{i!["record"]!["name"]}: {string.Join(", ", i["gaps"]!.AsArray().Select(g => $"{g!["kind"]} {g["fieldKey"]} {g["label"]}".Trim()))}"));
        Assert.Equal(0, dashboard["recent"]!["total"]!.GetValue<int>());
        Assert.Equal((2, "Created"), (editors["recent"]!["total"]!.GetValue<int>(), editors["recent"]!["items"]![0]!["change"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Only_mine_uses_the_accounts_email()
    {
        var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(host);
        var dana = await host.CreateUserAsync(FactoryExtensions.NewUserName("dana"), Roles.Reader);
        var session = await ApiSession.SignInAsync(host, dana.UserName!, VitalsApiFactory.UserPassword);
        await CreateAsync(admin, templates.System, "Harbor HR", Day(12), owner: "dana.whitfield@riverton.example");
        await CreateAsync(admin, templates.System, "Permit Portal", Day(20));

        var withoutEmail = await DashboardAsync(session, "?mine=true");
        var set = await admin.Client.PutAsJsonAsync($"/api/v1/users/{dana.Id}", new { displayName = "Dana Whitfield", email = "Dana.Whitfield@Riverton.example", roles = new[] { "Reader" }, isActive = true });
        var mine = await DashboardAsync(session, "?mine=true");

        Assert.Equal((false, null, 2), (withoutEmail["mine"]!.GetValue<bool>(), withoutEmail["email"]?.GetValue<string>(), withoutEmail["expiring"]!["total"]!.GetValue<int>()));
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal((true, "dana.whitfield@riverton.example", 1), (mine["mine"]!.GetValue<bool>(), mine["email"]!.GetValue<string>(), mine["systems"]!.GetValue<int>()));
        Assert.Equal(["Harbor HR"], mine["expiring"]!["items"]!.AsArray().Select(i => i!["record"]!["name"]!.GetValue<string>()));
    }

    [Fact]
    public async Task The_threshold_and_paging_are_parameters()
    {
        var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        for (var i = 0; i < 3; i++)
        {
            await CreateAsync(editor, templates.System, $"System {i}", Day(i));
        }

        var page = await DashboardAsync(editor, "?expiringPage=2&expiringPageSize=2&reviewThresholdDays=0");

        Assert.Equal((3, 2, 2, 1), (page["expiring"]!["total"]!.GetValue<int>(), page["expiring"]!["page"]!.GetValue<int>(), page["expiring"]!["pageSize"]!.GetValue<int>(), page["expiring"]!["items"]!.AsArray().Count));
        Assert.Equal("System 2", page["expiring"]!["items"]![0]!["record"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Pages_and_the_threshold_outside_their_limits_are_refused()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.GetAsync("/api/v1/dashboard?expiringPage=0&reviewPageSize=101&incompletePageSize=0&recentPage=0&reviewThresholdDays=-1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ["expiringPage", "incompletePageSize", "recentPage", "reviewPageSize", "reviewThresholdDays"],
            (await response.ErrorsAsync()).Keys.Order(StringComparer.Ordinal));
    }

    private static string Day(int days) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A system on the test template with its vendor's name (unless left out) and a renewal date.</summary>
    private static async Task<Guid> CreateAsync(ApiSession session, Guid template, string name, string renewal, string? owner = null)
    {
        var body = RecordApi.NewSystem(template, name);
        body["ownerEmail"] = owner;
        body["values"] = owner is null ? new JsonObject { ["renewalDate"] = renewal } : new JsonObject { ["renewalDate"] = renewal, ["vendorName"] = "Northwind" };
        var response = await session.Client.PostAsJsonAsync("/api/v1/systems", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).Id();
    }

    private static async Task<JsonObject> DashboardAsync(ApiSession session, string query)
    {
        var response = await session.Client.GetAsync($"/api/v1/dashboard{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }
}
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/search", Policies.CanRead },
        { "GET api/v1/search/quick", Policies.CanRead },
        { "POST api/v1/search/rebuild", Policies.CanAdminister },
    };

    [Fact]
~~~~

with:

~~~~csharp
        { "GET api/v1/search", Policies.CanRead },
        { "GET api/v1/search/quick", Policies.CanRead },
        { "POST api/v1/search/rebuild", Policies.CanAdminister },
        { "GET api/v1/dashboard", Policies.CanRead },
    };

    [Fact]
~~~~

- [ ] **Step 2: Run them and see them fail**

The tests compile (they speak HTTP), and the dashboard's fail: there is no such endpoint yet.

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~DashboardEndpointsTests|FullyQualifiedName~EndpointProtectionTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Failed!  - Failed:     5, Passed:    72, Skipped:     0, Total:    77
~~~~

- [ ] **Step 3: The contracts and the endpoint**

Create `src/Vitals.Api/Contracts/DashboardContracts.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Data.Dashboard;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>
/// The dashboard (sub-project 5 spec 3 "5a"): four panels, each a page of its rows with how many there are in all.
/// <see cref="Today"/> is the UTC day every count of days is from. <see cref="Email"/> is the signed-in account's email
/// address (lower case), or null when the account has none, so Only mine can't be used; <see cref="Mine"/> says whether
/// the panels were narrowed to it. <see cref="Systems"/> counts the active systems in view.
/// </summary>
public sealed record DashboardResponse(
    DateOnly Today,
    bool Mine,
    string? Email,
    int Systems,
    DashboardExpiringPanel Expiring,
    DashboardReviewPanel Review,
    DashboardIncompletePanel Incomplete,
    DashboardRecentPanel Recent)
{
    public static DashboardResponse From(DashboardResult result) => new(
        result.Today,
        result.Mine,
        result.Email,
        result.Systems,
        new([.. result.Expiring.Items.Select(DashboardExpiringItem.From)], result.Expiring.Total, result.Expiring.Page, result.Expiring.PageSize),
        new([.. result.Review.Items.Select(DashboardReviewItem.From)], result.Review.Total, result.Review.Page, result.Review.PageSize),
        new([.. result.Incomplete.Items.Select(DashboardIncompleteItem.From)], result.Incomplete.Total, result.Incomplete.Page, result.Incomplete.PageSize),
        new([.. result.Recent.Items.Select(DashboardRecentItem.From)], result.Recent.Total, result.Recent.Page, result.Recent.PageSize));
}

/// <summary>Certificates, secrets and watched dates that expire within 90 days or have expired, soonest first.</summary>
public sealed record DashboardExpiringPanel(IReadOnlyList<DashboardExpiringItem> Items, int Total, int Page, int PageSize);

/// <summary>Records past their review date (most overdue first), then any not reviewed within the threshold (oldest first).</summary>
public sealed record DashboardReviewPanel(IReadOnlyList<DashboardReviewItem> Items, int Total, int Page, int PageSize);

/// <summary>Records with something missing, most gaps first.</summary>
public sealed record DashboardIncompletePanel(IReadOnlyList<DashboardIncompleteItem> Items, int Total, int Page, int PageSize);

/// <summary>The records the signed-in person changed, latest first.</summary>
public sealed record DashboardRecentPanel(IReadOnlyList<DashboardRecentItem> Items, int Total, int Page, int PageSize);

/// <summary>The record a row is about. A component carries its system's id, name and class; a system carries its own.</summary>
public sealed record DashboardRecordSummary(Guid Id, RecordKind Kind, string Name, Guid SystemId, string SystemName, string? ClassCode)
{
    public static DashboardRecordSummary From(DashboardRecord record) =>
        new(record.Id, record.Kind, record.Name, record.SystemId, record.SystemName, record.ClassCode);
}

/// <param name="ItemId">The certificate's or secret's id (or a table row's), for a list item.</param>
/// <param name="Name">A certificate's subject, a secret's name, or a watched date's label.</param>
/// <param name="DaysLeft">Days from today to the date; negative once it has passed.</param>
/// <param name="Severity">Critical within 7 days or past, warning within 30, upcoming within 90.</param>
/// <param name="Owner">The record's owner (a component without one: its system's), by name or else email.</param>
/// <param name="Contact">The first internal support contact who isn't the owner (a component without any: its system's).</param>
public sealed record DashboardExpiringItem(
    DashboardRecordSummary Record,
    string FieldKey,
    Guid? ItemId,
    WatchKind Kind,
    string Name,
    DateOnly ExpiresOn,
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact)
{
    public static DashboardExpiringItem From(ExpiringRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.FieldKey, row.ItemId, row.Kind, row.Name, row.ExpiresOn, row.DaysLeft, row.Severity, row.Owner, row.Contact);
}

/// <param name="CountedFrom">The day the age counts from: the last review's, or the day the record was added.</param>
/// <param name="AgeDays">Days since <paramref name="CountedFrom"/>.</param>
/// <param name="CycleDays">The record's review cycle: its class's (a component's system's), or the default.</param>
/// <param name="OverdueDays">Days past <paramref name="NextReviewDue"/>, when it has passed.</param>
/// <param name="DueInDays">Days until <paramref name="NextReviewDue"/> (0: today), when it hasn't passed.</param>
public sealed record DashboardReviewItem(
    DashboardRecordSummary Record,
    string? Owner,
    DateTime? LastReviewedAt,
    DateOnly CountedFrom,
    int AgeDays,
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays)
{
    public static DashboardReviewItem From(ReviewRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.Owner, row.LastReviewedAt, row.CountedFrom, row.AgeDays, row.CycleDays, row.NextReviewDue, row.OverdueDays, row.DueInDays);
}

/// <param name="Gaps">Required fields left empty (in the record's order), then a system's missing owner email, then its missing knowledge entries.</param>
public sealed record DashboardIncompleteItem(DashboardRecordSummary Record, IReadOnlyList<DashboardGap> Gaps)
{
    public static DashboardIncompleteItem From(IncompleteRow row) =>
        new(DashboardRecordSummary.From(row.Record), [.. row.Gaps.Select(g => new DashboardGap(g.Kind, g.FieldKey, g.Label))]);
}

/// <param name="Kind">required: a required field left empty; ownerEmail: a system without an owner email; knowledge: a system with no knowledge entries.</param>
/// <param name="FieldKey">The required field's key.</param>
/// <param name="Label">The required field's label.</param>
public sealed record DashboardGap(GapKind Kind, string? FieldKey, string? Label);

/// <param name="At">When the person last changed the record (UTC).</param>
/// <param name="Change">What that change was: "Created", "Changed Identity and Environments", "Added KB-0031".</param>
public sealed record DashboardRecentItem(DashboardRecordSummary Record, DateTime At, string Change)
{
    public static DashboardRecentItem From(RecentRow row) => new(DashboardRecordSummary.From(row.Record), row.At, row.Change);
}
~~~~

Create `src/Vitals.Api/Endpoints/DashboardEndpoints.cs`:

~~~~csharp
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Dashboard;

namespace Vitals.Api.Endpoints;

/// <summary>The dashboard (sub-project 5 spec 3 "5a"): <c>GET dashboard</c>, for everyone who can read.</summary>
public static class DashboardEndpoints
{
    public const string GetDashboardName = "GetDashboard";

    public static RouteGroupBuilder MapDashboardEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (
                    DashboardService dashboard,
                    CancellationToken cancellationToken,
                    bool mine = false,
                    int? reviewThresholdDays = null,
                    int expiringPage = 1,
                    int expiringPageSize = DashboardQuery.DefaultPageSize,
                    int reviewPage = 1,
                    int reviewPageSize = DashboardQuery.DefaultPageSize,
                    int incompletePage = 1,
                    int incompletePageSize = DashboardQuery.DefaultPageSize,
                    int recentPage = 1,
                    int recentPageSize = DashboardQuery.DefaultPageSize) =>
                ApiResults.Ok(
                    await dashboard.GetAsync(
                        new DashboardQuery
                        {
                            Mine = mine,
                            ReviewThresholdDays = reviewThresholdDays,
                            Expiring = new(expiringPage, expiringPageSize),
                            Review = new(reviewPage, reviewPageSize),
                            Incomplete = new(incompletePage, incompletePageSize),
                            Recent = new(recentPage, recentPageSize),
                        },
                        cancellationToken),
                    DashboardResponse.From))
            .WithTags("Dashboard")
            .Produces<DashboardResponse>()
            .ProducesValidationProblem()
            .WithName(GetDashboardName)
            .WithSummary("The dashboard's four panels, each paged on its own (page from 1, pageSize from 1 to 100, 5 unless set), archived records left out, days counted from today's UTC date. "
                + "Expiring soon: certificates, secrets and watched dates that expire within 90 days or have expired, soonest first. "
                + "Needs review: records past their review date, most overdue first, then, with reviewThresholdDays (1 to 3,650; 0 or none is off), records not reviewed in that many days or more, oldest first. "
                + "Incomplete: records with required fields left empty, systems without an owner email and systems with no knowledge entries, most gaps first. "
                + "Recently updated: the records you changed, latest first, with what changed. "
                + "mine=true narrows the first three to records whose owner or internal support contact has your account's email (a component counts its system's people too); an account without an email gets everything, and email is null.");

        return api;
    }
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
api.MapExportThemeEndpoints();
api.MapBulkExportEndpoints();
api.MapSearchEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

with:

~~~~csharp
api.MapExportThemeEndpoints();
api.MapBulkExportEndpoints();
api.MapSearchEndpoints();
api.MapDashboardEndpoints();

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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   797, Skipped:     0, Total:   797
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
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/DashboardContracts.cs src/Vitals.Api/Endpoints/DashboardEndpoints.cs src/Vitals.Api/Program.cs
git add tests/Vitals.Api.Tests/DashboardEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -q -F - <<'EOF'
feat(api): GET dashboard, for Readers: the four panels, each paged, with Only mine and the review threshold; client types regenerated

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
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   797, Skipped:     0, Total:   797
Passed!  - Failed:     0, Passed:   888, Skipped:     0, Total:   888
      Tests  738 passed (738)
src/app/api/schema.d.ts matches the API.
~~~~

- The five .NET test projects pass with these counts and 0 warnings; the client's types match the API and its tests still pass (the regenerated types add only new names, and `UserSummary.email`).
- Then plan 2, on the same branch.

## Next: plan 2 (the screens)

`2026-10-08-sub-project-5a-2-dashboard-screens.md`: the dashboard page as the start page, its panels and Only mine, the review threshold and each panel's paging, end-to-end tests, and the README and design log for both plans. It ends with sub-project 5a's exit criteria and "Status at merge".
