# VITALS Foundation, Phase 5a: seeding. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Every VITALS database starts with the reference data it needs, and a developer's database also gets the sample systems the design samples show:
- **Reference data** (all environments, spec 7): the lookups of spec 4.5 (with "Required by" as the inverse of "Depends on"), the default settings, the knowledge-entry counter, and the five templates of spec 4.2 with fixed ids. `AppSettings["Seed:ReferenceDataVersion"]` records the version applied; each version's items are inserted once, so items an administrator deletes or renames never come back, and a later release adds only its new items.
- **Sample data** (`Seed:SampleData`, true only in `appsettings.Development.json`; only when the `Records` table is empty): Harbor HR with its three components, six knowledge entries, certificates, secrets (one with a fake stored value), a record-only field and an architecture diagram; Permit Portal with a stale review; Keystone Access whose management console's certificate expires within a week; and the stub systems its links point at. Dates are counted from today, so the states stay true.
- Records, links, secret values and the attachment go through the existing services, so they are validated, projected and audited. Startup seeds in the order of spec 3: migrations, roles, reference data, admin, sample data.

**Architecture:**
- **Data.** `Vitals.Data.Seeding` holds the content and the two seeders. `ReferenceData` lists the reference-data versions (version 1 is everything in the spec) and `SeededTemplates` the five template definitions with their fixed ids (Tasks 1–2). `ReferenceDataSeeder` applies each version the database has not seen, in one transaction, adding only what is missing (Task 2). `SampleData` is the content brief turned into record inputs, knowledge entries, reviews and links, with `SampleDates` shifting the brief's dates to today; the diagram is an embedded PNG (Task 3). `SampleDataSeeder` adds it all to an empty database in one transaction (Task 4). Both are scoped services registered by `AddVitalsData`.
- **API.** `StartupWork.InitializeVitalsAsync` runs the reference data after the roles and the sample data after the admin account; a failure is logged as Critical and stops startup (Task 5). The build-time OpenAPI run skips all of it, as before (Task 6).
- **Tests.** Data tests drive the seeders through the real service registrations (`SeedingHost`) over an in-memory database with a fixed clock. The API test factory turns both kinds of seeding off, so the existing tests keep adding their own reference data and never depend on seed content; seeding tests turn them on.

**Tech Stack:** unchanged from Phase 4b:
- .NET 10 (SDK 10.0.401 at `~/.dotnet`), EF Core 10.0.12, `Microsoft.AspNetCore.OpenApi` 10.0.12
- xUnit 2.9.3, `Microsoft.AspNetCore.Mvc.Testing` 10.0.12, `Microsoft.Extensions.TimeProvider.Testing` 10.10.0. No new packages.
- The smoke test uses `curl`, `jq`, `openssl` and `base64` (all ship with macOS).

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 3 (startup order, environments), 4.2 (templates), 4.5 (lookups, settings, counters), 7 (seed data) and 11. **Content:** `docs/design-samples/content-brief.md` (the sample content, followed closely). **Design log:** `docs/design-log.md`. **Previous plans (binding notes, mapped to tasks below):**
- `docs/superpowers/plans/2026-10-03-foundation-phase-1-core.md`: "Carry-forward notes for Phases 2–5"
- `docs/superpowers/plans/2026-10-03-foundation-phase-2a-schema.md`: "Notes for Phase 3" and "More notes" (the `KnowledgeEntry` counter, "Required by")
- `docs/superpowers/plans/2026-10-03-foundation-phase-2b-services.md`: "Notes for later phases" (Phase 5)
- `docs/superpowers/plans/2026-10-04-foundation-phase-3a-host-auth.md`: "Later phases" (Phase 5)
- `docs/superpowers/plans/2026-10-04-foundation-phase-3b-endpoints.md`: "Next: Phase 4" (Phase 5) and "Notes for Phase 4 and Phase 5"
- `docs/superpowers/plans/2026-10-04-foundation-phase-4a-audit-and-secrets.md`: "Next: Phase 5"
- `docs/superpowers/plans/2026-10-04-foundation-phase-4b-attachments.md`: "Next: Phase 5"

**Out of scope:**
- Phase 5b: the Angular scaffold, its generated client, the SpaProxy one-command start, publishing the client and security headers (`docs/superpowers/plans/2026-10-04-foundation-phase-5b-client.md`, executed on its own branch after this phase is merged)
- Any UI, exports, search, dashboard, reminders, SSO

---

## Binding notes handled here

| Note (source) | Where |
|---|---|
| Reference data: lookups, settings defaults, `Counters` rows, the five templates; all environments (spec 7) | Task 2 (`ReferenceData.Version1`, `ReferenceDataSeeder`), Task 5 (startup) |
| Gate by reference-data version in `AppSettings["Seed:ReferenceDataVersion"]`; each version's items inserted once; fixed template Guids; items an administrator deletes or renames never re-created; a later version inserts only its new items (spec 7; design log "Reference data is seeded once per reference-data version") | Task 1 (fixed ids), Task 2 (`Items_an_administrator_deleted_or_renamed_are_not_created_again`, `A_new_version_adds_only_its_own_items`, `Seeding_again_changes_nothing`), Decisions 2–3 |
| The five templates and their fields; a Certificates and secrets section with `certificates` and `secrets` on each; ServiceNow CI optional and pinned (spec 4.2) | Task 2 (`SeededTemplates`; `Every_seeded_template_has_certificates_and_secrets_and_keeps_its_core_fields`, `System_templates_make_support_contacts_required_and_pin_the_servicenow_ci`), Decision 4 |
| A seeded template may relabel a core field without restating its settings, but must keep the core type and section (Phase 1) | Task 2: the system templates re-declare `supportContacts` (required, no settings); the template service validates it and the test checks type and section |
| Lookups: SystemType Vended, Developed; SystemClass A 90, B 180, C 365, D 365; Environment Development, Integration, Production; LinkType depends-on, integrates-with, replaced-by with inverse labels (spec 4.5); "Required by" is the inverse of "Depends on" (2a) | Task 2, Decision 5 |
| Settings defaults: review cycle 365 days, reminder windows 90, 30, 7 (spec 4.5) | Task 2 |
| `Seed:` settings are internal: never returned or written by the API (spec 5; 2a; 3b) | Unchanged in `SettingsService`; Task 5 checks `GET settings` after seeding |
| The `KnowledgeEntry` counter is seeded; after sample data it is set to the highest seeded number; numbers are never reused (spec 4.5, 7; 2a; 2b) | Task 2 (the counter starts at the highest stored number), Task 4 (`The_next_knowledge_entry_continues_after_the_seeded_ones`) |
| Seeding runs in `StartupWork.InitializeVitalsAsync` after migrations, roles (and the admin account for sample data) (3a; 3b; 4b); startup order of spec 3 | Task 5 |
| Sample records through `RecordService` acting as `SystemUser`, so projections, lookup spelling and review dates are right (2b; 3b) | Task 4 |
| Sample knowledge entries have fixed numbers, dates and authors: inserted directly, then the counter set (2b; 3b) | Task 4, Decision 7 |
| Backdated sample reviews inserted directly, the record's `LastReviewed*` set to match, review date computed (2b; 3b) | Task 4 (computed with the review cycles as `ReviewService` does, in the same save), Decision 7 |
| Sample secret values: obviously fake, set through `SecretValueService.SetAsync` as `SystemUser` once the records exist (spec 7; 4a; 4b) | Task 4 (`The_sample_secret_value_is_encrypted_and_can_be_revealed`) |
| Sample attachments through `AttachmentService.UploadAsync`; a sample diagram must be a real PNG (4b) | Task 3 (the PNG, `The_architecture_diagram_is_a_real_png`), Task 4 |
| Seeding writes audit events like any other change; `Seed:` settings appear in the administrators' log (4a; 4b) | Task 2 (`Seeding_is_audited_as_the_application`), Task 4 (`Sample_data_is_audited_as_the_application`) |
| Sample data only where `Seed:SampleData = true` (only `appsettings.Development.json`) and only when `Records` is empty (spec 7) | Task 4 (`Nothing_is_added_when_records_exist`), Task 5 (`Only_development_turns_on_the_sample_data`, `Sample_data_outside_development_is_logged_as_a_warning`), Decision 11 |
| The sample systems, components, knowledge-entry placement, stub link targets (Vended, class C, short description only), relative dates (spec 7; content brief) | Tasks 3–4, Decisions 8–9 |
| Testing: `Seed:SampleData=false` unless a test opts in (spec 3); keep the tests' `ReferenceData` helper so tests never depend on seed content (3b) | Task 5 (`VitalsApiFactory`), Decision 6 |
| Startup work is skipped under `GetDocument.Insider`; the build never touches a database (spec 3; 3a) | Unchanged guard in `Program.cs`; Task 6 checks that a build creates no `App_Data` and leaves the OpenAPI document unchanged |
| The client, SpaProxy, publishing and security headers (spec 3; 3a; 3b; 4b) | Phase 5b |
| The first SQL Server run on a Windows machine (2a; 3a; 3b; 4a; 4b) | Still open; carried in the exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

1. **Where seeding lives.** `Vitals.Data.Seeding`: the content (`ReferenceData`, `SeededTemplates`, `SampleData`) and two scoped services (`ReferenceDataSeeder`, `SampleDataSeeder`) registered by `AddVitalsData`, so the Data tests can drive them with the real registrations. The API only decides when they run.
2. **How a reference-data version is applied.** Versions are code: `ReferenceData.Versions`, oldest first, each listing only the items it adds; a release that adds reference data appends a version and never edits an earlier one. Each version the database has not recorded is applied in one transaction, and inside it every item is added only when it is missing: a lookup code (compared ignoring case) through `LookupService`, appended to the category as it stands so its version moves on; a setting or counter by its key; a template by its fixed id, through `TemplateService` (validated and audited), skipped with a warning when an active template already has its name. Then the version is recorded. A stored version that is not a number stops startup rather than re-adding deleted items. Another instance applying the same version at the same moment is not a failure (as for the admin account); if the check for that fails too, both errors are reported together, so the original is never hidden. The knowledge-entry counter starts at the highest stored number.
3. **Fixed ids.** The seeded templates are `5eed0000-0000-7000-8000-00000000000N` (1 Vended System, 2 Developed System, 3 Interface, 4 Integration, 5 Scheduled Job); the one sample secret is `…0000000000a1`. `TemplateService.CreateWithIdAsync` (internal) creates a template with a given id after the usual checks.
4. **Template content.** Spec 4.2's fields, each in its own section at order 40, and "Certificates and secrets" (`certificatesAndSecrets`) at 60. Notes that are free text in the spec are multi-line text (escalation, license notes); those the spec calls rich text are rich text. The two system templates have the pinned, optional ServiceNow CI in Overview and make `supportContacts` required, because the content brief's incomplete list reports "required field Support contacts is empty". Component templates leave `supportContacts` optional. A consequence for the product owner to confirm: the stub systems, and any system created without contacts, count as incomplete (`missingRequired`) from the start.
5. **Lookup wording.** Class labels are the codes (A–D). The inverse labels are "Required by" (2a; spec 4.5 still says "depended on by" and should be changed to match when this phase is logged), "Integrated with" (spec 4.5) and "Replaces".
6. **Seeding and the tests.** Reference data is seeded unless `Seed:ReferenceData` is `false` (it defaults to `true` everywhere). The API test factory sets both `Seed:ReferenceData` and `Seed:SampleData` to `false`, even when a test switches to the Development environment, so the existing tests keep adding their own lookups and templates (`ReferenceData`) with version 0 and their own names; seeding tests opt in. The Data tests' `RecordTestBase` is unchanged.
7. **Sample data, one transaction.** Records, links, the archive of PeopleTrack, the secret value and the attachment go through their services. Knowledge entries and reviews are inserted directly with their own numbers, dates and authors (2b); a review sets the record's `LastReviewed*` and its `NextReviewDue` from the review cycles exactly as `ReviewService` does, in the same save, labelled Review in the audit log (instead of a separate `RecomputeSystemAsync`, which gives the same date). The attachment is uploaded last, because a file written to disk is not rolled back with the transaction. A failure throws with the service's errors, is logged as Critical and stops startup; the empty `Records` table means the next start tries again. Another instance that adds the sample data first is not a failure: its Harbor HR makes ours a name conflict, or a unique index (knowledge-entry numbers, secret values) refuses a duplicate, and the records found afterwards settle it. Accepted: if the commit fails after the diagram was stored, its file stays in the attachments folder without a row (Development only, and unreachable through the app).
8. **Relative dates.** The content brief is written as if today were 2026-10-03. `SampleDates` keeps every brief date at the same distance from the real today (the UTC date of the `TimeProvider` when the sample data is added): the Keystone certificate expires in 6 days, Harbor HR's TLS certificate in 12, svc_harbor_sftp in 28; Harbor HR was reviewed 41 days ago and Permit Portal 212 days ago (122 days overdue for class A).
9. **Sample content beyond the brief.** Where the brief is silent, the sample data invents plausible detail in its voice: owners' emails, Permit Portal's and Keystone's servers and contacts, component descriptions, knowledge-entry symptoms and tags, review notes. PeopleTrack ("retired 2022") is archived after its link to Harbor HR is in place. Only svc_harbor_sftp has a stored value, `not-a-real-password (VITALS sample data)`; the Northwind API secret has none, as in the brief. Harbor HR's maintenance window lives in a record-only "Operations" section.
10. **The sample diagram** is a 720 × 300 palette PNG of 2,039 bytes (browser → F5 → Northwind cloud; ERP → roster sync; export feed → bank SFTP), embedded in `Vitals.Data`. It was drawn once by a small script and is carried here as base64.
11. **Sample data outside Development** is allowed (a demonstration server may want it) but logged as a warning at startup, because it adds a known secret value. Phase 5b keeps `appsettings.Development.json` out of the published output, so a server can't pick up the development password or the sample-data switch by being started in the wrong environment.

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-5`, made from `main` after Phase 4b was merged (PR #7, `875298e`).
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- No migrations in this phase: every table exists. Never edit an existing migration.
- `src/Vitals.Api/appsettings*.json` use CRLF line endings; keep them.
- Namespaces: `Vitals.Data.Seeding`; tests in `Vitals.Data.Tests.Seeding` and `Vitals.Api.Tests`.
- Expected test counts per project. At the start: `Vitals.Core.Tests` 429, `Vitals.Data.Tests` 514, `Vitals.Api.Tests` 557 (Phase 4b's counts at merge). Core does not change in this phase.
- When a step says "replace", the text to find occurs exactly once in the file.

## File map (created or changed in this phase)

```
README.md                                                     reference data and sample data; the script that creates a system
src/Vitals.Data/Templates/TemplateService.cs                  + CreateWithIdAsync (internal)
src/Vitals.Data/Seeding/ReferenceData.cs                      the reference-data versions and their item records
src/Vitals.Data/Seeding/SeededTemplates.cs                    the five templates with fixed ids
src/Vitals.Data/Seeding/ReferenceDataSeeder.cs                applies the versions the database has not seen
src/Vitals.Data/Seeding/SampleData.cs                         SampleDates and the content brief's systems, entries, reviews, links
src/Vitals.Data/Seeding/harbor-architecture.png               the sample diagram (embedded resource)
src/Vitals.Data/Seeding/SampleDataSeeder.cs                   adds the sample data to an empty database
src/Vitals.Data/Vitals.Data.csproj                            + the embedded PNG
src/Vitals.Data/ServiceCollectionExtensions.cs                + the two seeders
src/Vitals.Api/Hosting/StartupWork.cs                         + reference data after the roles, sample data after the admin
src/Vitals.Api/appsettings.Development.json                   + Seed:SampleData
tests/Vitals.Data.Tests/Support/SeedingHost.cs                the real registrations over an in-memory database
tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs     + a template with a fixed id
tests/Vitals.Data.Tests/Seeding/{ReferenceDataSeederTests,SampleContentTests,SampleDataSeederTests}.cs
tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs            seeding off by default
tests/Vitals.Api.Tests/SeedingStartupTests.cs                 startup seeds, the API shows it, a restart adds nothing
```

---

### Task 1: Templates with fixed ids

Seeded templates keep fixed ids (spec 7), so a seeded template is recognised whatever an administrator later does to it. `TemplateService.CreateAsync` gives every template a new id; the internal `CreateWithIdAsync` takes one, with the same validation and name rule, and refuses an id that is taken.

**Files:**
- Modify: `src/Vitals.Data/Templates/TemplateService.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs`

- [ ] **Step 1: Write the failing test**

In `tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs`, replace:

```csharp
    [Fact]
    public async Task Create_stores_version_1_with_the_acting_user_and_time()
```

with:

```csharp
    [Fact]
    public async Task A_template_can_be_created_with_a_fixed_id_once()
    {
        var id = Guid.Parse("5eed0000-0000-7000-8000-0000000000f1");
        await using var db = _database.CreateContext();

        var created = await Service(db).CreateWithIdAsync(Vended(), id);
        var again = await Service(db).CreateWithIdAsync(Vended("Another name"), id);
        var invalid = await Service(db).CreateWithIdAsync(Vended(" "), Guid.Parse("5eed0000-0000-7000-8000-0000000000f2"));

        Assert.Equal((id, 1), (created.Value!.Id, created.Value.CurrentVersion));
        Assert.Equal((OperationStatus.Conflict, "A template with this id already exists."), (again.Status, again.Message));
        Assert.Equal(OperationStatus.Invalid, invalid.Status);
        Assert.Equal(id, (await db.TemplateVersions.SingleAsync()).TemplateId);
    }

    [Fact]
    public async Task Create_stores_version_1_with_the_acting_user_and_time()
```

- [ ] **Step 2: Run it to see it fail**

```bash
dotnet build tests/Vitals.Data.Tests 2>&1 | grep -E "error" | sort -u | head -3
```

Expected: `error CS1061: 'TemplateService' does not contain a definition for 'CreateWithIdAsync'`.

- [ ] **Step 3: Implement**

In `src/Vitals.Data/Templates/TemplateService.cs`, replace:

```csharp
    /// <summary>Creates a template and its version 1.</summary>
    public async Task<OperationResult<TemplateDetails>> CreateAsync(NewTemplate input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
```

with:

```csharp
    /// <summary>Creates a template and its version 1.</summary>
    public Task<OperationResult<TemplateDetails>> CreateAsync(NewTemplate input, CancellationToken cancellationToken = default) =>
        CreateWithIdAsync(input, Guid.CreateVersion7(), cancellationToken);

    /// <summary>
    /// Creates a template with the id <paramref name="id"/>, and its version 1, with the same checks as
    /// <see cref="CreateAsync"/>. Seeded templates have fixed ids (spec 7). An id that is taken is a Conflict.
    /// </summary>
    internal async Task<OperationResult<TemplateDetails>> CreateWithIdAsync(NewTemplate input, Guid id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
```

In `src/Vitals.Data/Templates/TemplateService.cs`, replace:

```csharp
        if (await FindActiveNameAsync(name, cancellationToken) is { } taken)
        {
            return OperationResult<TemplateDetails>.Conflict($"A template named {taken} already exists.");
        }
```

with:

```csharp
        if (await FindActiveNameAsync(name, cancellationToken) is { } taken)
        {
            return OperationResult<TemplateDetails>.Conflict($"A template named {taken} already exists.");
        }

        if (await db.Templates.AnyAsync(t => t.Id == id, cancellationToken))
        {
            return OperationResult<TemplateDetails>.Conflict("A template with this id already exists.");
        }
```

In `src/Vitals.Data/Templates/TemplateService.cs`, replace:

```csharp
        var template = new TemplateEntity
        {
            Name = name,
```

with:

```csharp
        var template = new TemplateEntity
        {
            Id = id,
            Name = name,
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test tests/Vitals.Data.Tests --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Passed!  - Failed:     0, Passed:   515, Skipped:     0, Total:   515`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Templates/TemplateService.cs tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs
git commit -m "feat(data): templates can be created with a fixed id

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Reference data, versioned

`ReferenceData.Version1` is everything spec 4.2 and 4.5 seed; `SeededTemplates` holds the five definitions as JSON, exactly as an administrator would send them. `ReferenceDataSeeder` reads `Seed:ReferenceDataVersion`, applies each newer version in one transaction (adding only what is missing, Decision 2) and records it. The tests drive it through the real registrations: `SeedingHost` builds `AddVitalsData` over a named in-memory SQLite database with a fixed clock, a secret key and a temporary attachments folder, acting as `SystemUser` as startup does.

**Files:**
- Create: `src/Vitals.Data/Seeding/ReferenceData.cs`, `src/Vitals.Data/Seeding/SeededTemplates.cs`, `src/Vitals.Data/Seeding/ReferenceDataSeeder.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Create (tests): `tests/Vitals.Data.Tests/Support/SeedingHost.cs`, `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Support/SeedingHost.cs`:

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Data.Attachments;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// The domain services as the API registers them (<see cref="ServiceCollectionExtensions.AddVitalsData"/>), over a
/// migrated in-memory SQLite database of their own, with a fixed clock, a secret key and a temporary attachments folder.
/// The acting user is <see cref="SystemUser"/>, as at startup. Seeding tests resolve the seeders from it.
/// </summary>
internal sealed class SeedingHost : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly ServiceProvider _provider;

    public SeedingHost(DateTimeOffset? now = null)
    {
        var connectionString = $"Data Source=vitals-seed-{Guid.CreateVersion7():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();
        Clock = new FakeTimeProvider(now ?? new DateTimeOffset(TestData.Now));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Vitals"] = connectionString,
                [SecretKeyRing.ActiveKeyIdKey] = "test",
                [$"{SecretKeyRing.KeysSection}:test"] = SecretKeyRing.NewKey(),
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(Clock);
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.Migrate();
    }

    public FakeTimeProvider Clock { get; }

    public string AttachmentsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public DateOnly Today => DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime);

    /// <summary>Runs <paramref name="work"/> with a service of a new scope, as one request or one startup step would.</summary>
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> work)
        where TService : notnull
    {
        await using var scope = _provider.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>A context of its own, for reading what the services stored.</summary>
    public async Task<TResult> ReadAsync<TResult>(Func<VitalsDbContext, Task<TResult>> read)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    public void Dispose()
    {
        _provider.Dispose();
        SqliteConnection.ClearPool(_keepAlive);
        _keepAlive.Dispose();
        if (Directory.Exists(AttachmentsPath))
        {
            Directory.Delete(AttachmentsPath, recursive: true);
        }
    }
}
```

Create `tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs`:

```csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Seeding;

public sealed class ReferenceDataSeederTests : IDisposable
{
    private readonly SeedingHost _host = new();

    public void Dispose() => _host.Dispose();

    private Task<ReferenceDataResult> SeedAsync(params ReferenceDataVersion[] versions) =>
        _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => versions.Length == 0 ? seeder.SeedAsync() : seeder.SeedAsync(versions));

    /// <summary>The counts of a result, which compare by value (the skipped list does not).</summary>
    private static (int From, int To, int Lookups, int Settings, int Counters, int Templates) Counts(ReferenceDataResult result) =>
        (result.FromVersion, result.ToVersion, result.LookupsAdded, result.SettingsAdded, result.CountersAdded, result.TemplatesAdded);

    private Task<LookupList> LookupsAsync(string category) =>
        _host.RunAsync<LookupService, LookupList>(async lookups => (await lookups.ListAsync(category, includeInactive: true)).Value!);

    private Task<IReadOnlyList<TemplateSummary>> TemplatesAsync() =>
        _host.RunAsync<TemplateService, IReadOnlyList<TemplateSummary>>(templates => templates.ListAsync(includeArchived: true));

    /// <summary>A later release: one new environment and one new template.</summary>
    private static readonly ReferenceDataVersion Version2 = new(
        2,
        [new SeedLookup(LookupCategories.Environment, new LookupValue("Staging", "Staging", 40))],
        [],
        [],
        [new SeedTemplate(Guid.Parse("5eed0000-0000-7000-8000-0000000000f2"), "Database", TemplateAppliesTo.Component, "A database.", """{ "sections": [], "fields": [] }""")]);

    [Fact]
    public async Task A_new_database_gets_the_lookups_settings_counter_and_templates_of_version_1()
    {
        var result = await SeedAsync();

        Assert.Equal((0, 1, 12, 2, 1, 5), Counts(result));
        Assert.Empty(result.TemplatesSkipped);
        Assert.Equal(["Vended", "Developed"], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => v.Code));
        Assert.Equal(
            [("A", 90), ("B", 180), ("C", 365), ("D", 365)],
            (await LookupsAsync(LookupCategories.SystemClass)).Values.Select(v => (v.Code, v.ReviewCycleDays!.Value)));
        Assert.Equal(["Development", "Integration", "Production"], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => v.Code));
        Assert.Equal(
            [("depends-on", "Depends on", "Required by"), ("integrates-with", "Integrates with", "Integrated with"), ("replaced-by", "Replaced by", "Replaces")],
            (await LookupsAsync(LookupCategories.LinkType)).Values.Select(v => (v.Code, v.Label, v.InverseLabel!)));
        Assert.Equal(1, (await LookupsAsync(LookupCategories.SystemType)).Version);

        var settings = await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync());
        Assert.Equal((365, 1L), (settings.Values.DefaultReviewCycleDays, settings.Version));
        Assert.Equal([90, 30, 7], settings.Values.ExpiryReminderWindows);
        Assert.Equal(
            ("1", 0L),
            await _host.ReadAsync(async db => (
                (await db.AppSettings.SingleAsync(s => s.Key == ReferenceDataSeeder.VersionKey)).Value,
                (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value)));

        Assert.Equal(
            [
                (SeededTemplates.DevelopedSystemId, "Developed System", TemplateAppliesTo.System),
                (SeededTemplates.IntegrationId, "Integration", TemplateAppliesTo.Component),
                (SeededTemplates.InterfaceId, "Interface", TemplateAppliesTo.Component),
                (SeededTemplates.ScheduledJobId, "Scheduled Job", TemplateAppliesTo.Component),
                (SeededTemplates.VendedSystemId, "Vended System", TemplateAppliesTo.System),
            ],
            (await TemplatesAsync()).Select(t => (t.Id, t.Name, t.AppliesTo)));
    }

    [Fact]
    public async Task Every_seeded_template_has_certificates_and_secrets_and_keeps_its_core_fields()
    {
        await SeedAsync();

        foreach (var id in new[] { SeededTemplates.VendedSystemId, SeededTemplates.DevelopedSystemId, SeededTemplates.InterfaceId, SeededTemplates.IntegrationId, SeededTemplates.ScheduledJobId })
        {
            var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(id)).Value!);
            var layout = EffectiveLayout.Build(template.Definition, new RecordDocument());
            var fields = layout.Sections.SelectMany(s => s.Fields.Select(f => (Section: s.Section.Key, f.Definition))).ToDictionary(f => f.Definition.Key);

            Assert.Equal("Certificates and secrets", layout.Sections.Single(s => s.Section.Key == "certificatesAndSecrets").Section.Title);
            Assert.Equal(("certificatesAndSecrets", "list", "certificate"), (fields["certificates"].Section, fields["certificates"].Definition.Type, fields["certificates"].Definition.Settings!["itemType"]!.GetValue<string>()));
            Assert.Equal(("certificatesAndSecrets", "list", "secret"), (fields["secrets"].Section, fields["secrets"].Definition.Type, fields["secrets"].Definition.Settings!["itemType"]!.GetValue<string>()));
            Assert.Equal(("overview", "richText"), (fields[CoreFields.LongDescription].Section, fields[CoreFields.LongDescription].Definition.Type));
            Assert.Equal(("environments", "server"), (fields[CoreFields.Environments].Section, fields[CoreFields.Environments].Definition.Settings!["itemType"]!.GetValue<string>()));
            Assert.Equal(("supportContacts", "contact"), (fields[CoreFields.SupportContacts].Section, fields[CoreFields.SupportContacts].Definition.Settings!["itemType"]!.GetValue<string>()));
        }
    }

    [Fact]
    public async Task System_templates_make_support_contacts_required_and_pin_the_servicenow_ci()
    {
        await SeedAsync();

        foreach (var id in new[] { SeededTemplates.VendedSystemId, SeededTemplates.DevelopedSystemId })
        {
            var template = await _host.RunAsync<TemplateService, TemplateDetails>(async t => (await t.GetAsync(id)).Value!);
            var fields = EffectiveLayout.Build(template.Definition, new RecordDocument()).Sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, f => f.Definition);

            Assert.True(fields[CoreFields.SupportContacts].Required);
            Assert.Equal(("externalReference", true, false), (fields["serviceNowCi"].Type, fields["serviceNowCi"].Pinned, fields["serviceNowCi"].Required));
        }
    }

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
        await SeedAsync();
        var events = await _host.ReadAsync(db => db.AuditEvents.CountAsync());

        var again = await SeedAsync();

        Assert.Equal((1, 1, 0, 0, 0, 0), Counts(again));
        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
        Assert.Equal(1, (await LookupsAsync(LookupCategories.Environment)).Version);
    }

    [Fact]
    public async Task Seeding_is_audited_as_the_application()
    {
        await SeedAsync();

        var events = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().ToListAsync());

        Assert.All(events, e => Assert.Equal(("System", null, AuditAction.Create), (e.UserName, e.UserId, e.Action)));
        Assert.Equal(12, events.Count(e => e.EntityType == AuditEntityTypes.LookupValue));
        Assert.Equal(5, events.Count(e => e.EntityType == AuditEntityTypes.Template));
        Assert.Contains(events, e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == ReferenceDataSeeder.VersionKey);
    }

    [Fact]
    public async Task Items_an_administrator_deleted_or_renamed_are_not_created_again()
    {
        await SeedAsync();
        var environments = await LookupsAsync(LookupCategories.Environment);
        var kept = environments.Values.Where(v => v.Code != "Integration").Select(v => v.Code == "Production" ? v with { Label = "Live" } : v).ToList();
        var replaced = await _host.RunAsync<LookupService, OperationResult<LookupList>>(l => l.ReplaceCategoryAsync(LookupCategories.Environment, kept, environments.Version));
        Assert.True(replaced.IsOk);
        var archived = await _host.RunAsync<TemplateService, OperationResult<TemplateSummary>>(t => t.ArchiveAsync(SeededTemplates.ScheduledJobId));
        Assert.True(archived.IsOk);

        await SeedAsync();

        Assert.Equal([("Development", "Development"), ("Production", "Live")], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => (v.Code, v.Label)));
        Assert.True((await TemplatesAsync()).Single(t => t.Id == SeededTemplates.ScheduledJobId).IsArchived);
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task A_new_version_adds_only_its_own_items()
    {
        await SeedAsync(ReferenceData.Version1);
        var environments = await LookupsAsync(LookupCategories.Environment);
        await _host.RunAsync<LookupService, OperationResult<LookupList>>(l => l.ReplaceCategoryAsync(
            LookupCategories.Environment,
            environments.Values.Where(v => v.Code != "Integration").ToList(),
            environments.Version));

        var result = await SeedAsync(ReferenceData.Version1, Version2);

        Assert.Equal((1, 2, 1, 0, 0, 1), Counts(result));
        Assert.Equal(["Development", "Production", "Staging"], (await LookupsAsync(LookupCategories.Environment)).Values.Select(v => v.Code));
        Assert.Equal(6, (await TemplatesAsync()).Count);
        Assert.Equal("2", await _host.ReadAsync(async db => (await db.AppSettings.SingleAsync(s => s.Key == ReferenceDataSeeder.VersionKey)).Value));
    }

    [Fact]
    public async Task What_a_database_already_has_is_kept()
    {
        await _host.RunAsync<LookupService, OperationResult<LookupList>>(l => l.ReplaceCategoryAsync(
            LookupCategories.SystemType,
            [new LookupValue("vended", "Bought in", 5)],
            expectedVersion: 0));
        await _host.RunAsync<TemplateService, OperationResult<TemplateDetails>>(t => t.CreateAsync(
            new NewTemplate("Interface", TemplateAppliesTo.Component, "Our own.", new TemplateDefinition())));
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = SettingsService.DefaultReviewCycleDaysKey, Value = "180" });
            return await db.SaveChangesAsync();
        });

        var result = await SeedAsync();

        Assert.Equal((0, 1, 11, 1, 1, 4), Counts(result));
        Assert.Equal(["Interface"], result.TemplatesSkipped);
        Assert.Equal([("vended", "Bought in"), ("Developed", "Developed")], (await LookupsAsync(LookupCategories.SystemType)).Values.Select(v => (v.Code, v.Label)));
        Assert.Equal("Our own.", (await TemplatesAsync()).Single(t => t.Name == "Interface").Description);
        Assert.Equal(180, (await _host.RunAsync<SettingsService, SettingsSnapshot>(s => s.GetAsync())).Values.DefaultReviewCycleDays);
    }

    [Fact]
    public async Task The_counter_starts_after_the_highest_knowledge_entry_number()
    {
        await _host.ReadAsync(async db =>
        {
            var system = await TestData.AddSystemAsync(db);
            db.KnowledgeEntries.Add(new KnowledgeEntryEntity { RecordId = system.Id, Number = 42, Title = "Old", Solution = "<p>Old.</p>", CreatedBy = "Test", UpdatedBy = "Test" });
            return await db.SaveChangesAsync();
        });

        await SeedAsync();

        Assert.Equal(42, await _host.ReadAsync(async db => (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value));
    }

    [Fact]
    public async Task A_version_that_is_not_a_number_stops_seeding()
    {
        await _host.ReadAsync(async db =>
        {
            db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = "\"one\"" });
            return await db.SaveChangesAsync();
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync());

        Assert.StartsWith("The setting Seed:ReferenceDataVersion holds '\"one\"', which is not a version number.", error.Message, StringComparison.Ordinal);
        Assert.Empty(await LookupsAsync(LookupCategories.SystemType).ContinueWith(t => t.Result.Values));
    }

    [Fact]
    public async Task A_version_another_instance_applied_first_adds_nothing_twice()
    {
        var result = await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = () => SeedAsync();
            return seeder.SeedAsync();
        });

        Assert.Equal((0, 1, 0, 0, 0, 0), Counts(result));
        Assert.Equal(12, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task A_save_that_fails_because_another_instance_applied_the_version_is_not_a_failure()
    {
        var result = await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = async () =>
            {
                seeder.BeforeApplying = null;
                await SeedAsync();
                throw new DbUpdateException("The rival's rows are already there.");
            };
            return seeder.SeedAsync();
        });

        Assert.Equal((0, 1, 0, 0, 0, 0), Counts(result));
        Assert.Equal(5, (await TemplatesAsync()).Count);
    }

    [Fact]
    public async Task When_the_check_after_a_failure_fails_too_both_errors_are_reported()
    {
        var error = await Assert.ThrowsAsync<AggregateException>(() => _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = async () =>
            {
                await _host.ReadAsync(async db =>
                {
                    db.AppSettings.Add(new AppSettingEntity { Key = ReferenceDataSeeder.VersionKey, Value = "\"broken\"" });
                    return await db.SaveChangesAsync();
                });
                throw new DbUpdateException("The disk is full.");
            };
            return seeder.SeedAsync();
        }));

        Assert.Equal(["The disk is full.", "The setting Seed:ReferenceDataVersion holds '\"broken\"', which is not a version number. Set it to the reference data version this database has (1 or more)."], error.InnerExceptions.Select(e => e.Message));
    }

    [Fact]
    public async Task A_save_that_fails_for_any_other_reason_stops_seeding()
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder =>
        {
            seeder.BeforeApplying = () => throw new DbUpdateException("The disk is full.");
            return seeder.SeedAsync();
        }));

        Assert.Equal("The disk is full.", error.Message);
        Assert.Equal(0, await _host.ReadAsync(db => db.LookupValues.CountAsync()));
    }

    [Fact]
    public void Seeded_template_definitions_read_back_as_written()
    {
        foreach (var template in ReferenceData.Version1.Templates)
        {
            var definition = JsonSerializer.Deserialize<TemplateDefinition>(template.DefinitionJson, VitalsJson.Options)!;

            Assert.Equal(definition.Fields.Count, JsonDocument.Parse(template.DefinitionJson).RootElement.GetProperty("fields").GetArrayLength());
        }
    }
}
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
```

with:

```csharp
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
    [Fact]
    public void Every_context_writes_audit_events()
```

with:

```csharp
    [Fact]
    public void Seeders_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>());
    }

    [Fact]
    public void Every_context_writes_audit_events()
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build tests/Vitals.Data.Tests 2>&1 | grep -E "error" | sort -u | head -3
```

Expected: `error CS0234: The type or namespace name 'Seeding' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Write the reference data**

Create `src/Vitals.Data/Seeding/ReferenceData.cs`:

```csharp
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Data.Seeding;

/// <summary>A lookup code a reference-data version adds to its category.</summary>
public sealed record SeedLookup(string Category, LookupValue Value);

/// <summary>A setting a reference-data version adds, with its value as JSON text.</summary>
public sealed record SeedSetting(string Key, string Json);

/// <summary>A template a reference-data version adds, with its fixed id and its definition as JSON text.</summary>
public sealed record SeedTemplate(Guid Id, string Name, TemplateAppliesTo AppliesTo, string Description, string DefinitionJson);

/// <summary>
/// The items one reference-data version adds (spec 7). A version is applied once, when the database first sees it, and
/// only its own items are inserted. A later release that adds reference data appends a version with only the new items;
/// it never edits an earlier one.
/// </summary>
public sealed record ReferenceDataVersion(
    int Number,
    IReadOnlyList<SeedLookup> Lookups,
    IReadOnlyList<SeedSetting> Settings,
    IReadOnlyList<string> Counters,
    IReadOnlyList<SeedTemplate> Templates);

/// <summary>The reference data every VITALS database starts with (spec 4.2, 4.5 and 7).</summary>
public static class ReferenceData
{
    /// <summary>Version 1: the lookups of spec 4.5, the default settings, the knowledge-entry counter and the five templates.</summary>
    public static ReferenceDataVersion Version1 { get; } = new(
        1,
        [
            new(LookupCategories.SystemType, new LookupValue("Vended", "Vended", 10)),
            new(LookupCategories.SystemType, new LookupValue("Developed", "Developed", 20)),
            new(LookupCategories.SystemClass, new LookupValue("A", "A", 10, ReviewCycleDays: 90)),
            new(LookupCategories.SystemClass, new LookupValue("B", "B", 20, ReviewCycleDays: 180)),
            new(LookupCategories.SystemClass, new LookupValue("C", "C", 30, ReviewCycleDays: 365)),
            new(LookupCategories.SystemClass, new LookupValue("D", "D", 40, ReviewCycleDays: 365)),
            new(LookupCategories.Environment, new LookupValue("Development", "Development", 10)),
            new(LookupCategories.Environment, new LookupValue("Integration", "Integration", 20)),
            new(LookupCategories.Environment, new LookupValue("Production", "Production", 30)),
            new(LookupCategories.LinkType, new LookupValue("depends-on", "Depends on", 10, InverseLabel: "Required by")),
            new(LookupCategories.LinkType, new LookupValue("integrates-with", "Integrates with", 20, InverseLabel: "Integrated with")),
            new(LookupCategories.LinkType, new LookupValue("replaced-by", "Replaced by", 30, InverseLabel: "Replaces")),
        ],
        [
            new(SettingsService.DefaultReviewCycleDaysKey, "365"),
            new(SettingsService.ExpiryReminderWindowsKey, "[90,30,7]"),
        ],
        [KnowledgeEntryService.CounterName],
        [SeededTemplates.VendedSystem, SeededTemplates.DevelopedSystem, SeededTemplates.Interface, SeededTemplates.Integration, SeededTemplates.ScheduledJob]);

    /// <summary>Every version, oldest first. The last one's number is the version a fully seeded database records.</summary>
    public static IReadOnlyList<ReferenceDataVersion> Versions { get; } = [Version1];
}
```

Create `src/Vitals.Data/Seeding/SeededTemplates.cs`:

```csharp
using Vitals.Data.Entities;

namespace Vitals.Data.Seeding;

/// <summary>
/// The five templates of spec 4.2, with fixed ids so a seeded template is recognised whatever an administrator does
/// to it. Each has a Certificates and secrets section. The two system templates re-declare the core field
/// <c>supportContacts</c> to make it required; a re-declared core field keeps its core type and section (Phase 1).
/// </summary>
public static class SeededTemplates
{
    public static readonly Guid VendedSystemId = Guid.Parse("5eed0000-0000-7000-8000-000000000001");
    public static readonly Guid DevelopedSystemId = Guid.Parse("5eed0000-0000-7000-8000-000000000002");
    public static readonly Guid InterfaceId = Guid.Parse("5eed0000-0000-7000-8000-000000000003");
    public static readonly Guid IntegrationId = Guid.Parse("5eed0000-0000-7000-8000-000000000004");
    public static readonly Guid ScheduledJobId = Guid.Parse("5eed0000-0000-7000-8000-000000000005");

    public static SeedTemplate VendedSystem { get; } = new(
        VendedSystemId,
        "Vended System",
        TemplateAppliesTo.System,
        "A system a vendor builds and supports: vendor, contract and license details.",
        """
        {
          "sections": [
            { "key": "vendor", "title": "Vendor", "order": 40 },
            { "key": "license", "title": "License and contract", "order": 50 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI", "type": "externalReference", "settings": { "source": "ServiceNow CI" }, "help": "Configuration item ID and name, entered by hand.", "order": 5, "pinned": true },
            { "key": "supportContacts", "section": "supportContacts", "label": "Support contacts", "type": "list", "help": "Who to call, inside and outside the county.", "required": true, "order": 10 },
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "order": 10 },
            { "key": "supportPortal", "section": "vendor", "label": "Support portal", "type": "url", "order": 20 },
            { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "order": 30 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "help": "Shown on the dashboard and in reminders as it gets close.", "order": 40 },
            { "key": "escalationNotes", "section": "vendor", "label": "Escalation notes", "type": "text", "settings": { "multiline": true }, "order": 50 },
            { "key": "licenseCount", "section": "license", "label": "License count", "type": "number", "settings": { "min": 0 }, "order": 10 },
            { "key": "licenseModel", "section": "license", "label": "License model", "type": "text", "help": "For example named users, concurrent users or an annual subscription.", "order": 20 },
            { "key": "licenseNotes", "section": "license", "label": "Notes", "type": "text", "settings": { "multiline": true }, "order": 30 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate DevelopedSystem { get; } = new(
        DevelopedSystemId,
        "Developed System",
        TemplateAppliesTo.System,
        "A system the county builds and runs: repositories, build and deployment.",
        """
        {
          "sections": [
            { "key": "development", "title": "Development", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI", "type": "externalReference", "settings": { "source": "ServiceNow CI" }, "help": "Configuration item ID and name, entered by hand.", "order": 5, "pinned": true },
            { "key": "supportContacts", "section": "supportContacts", "label": "Support contacts", "type": "list", "help": "Who to call, inside and outside the county.", "required": true, "order": 10 },
            { "key": "repositories", "section": "development", "label": "Repositories", "type": "list", "settings": { "itemType": "url" }, "order": 10 },
            { "key": "buildAndDeploy", "section": "development", "label": "Build and deploy", "type": "richText", "help": "How a change gets from a commit to production.", "order": 20 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate Interface { get; } = new(
        InterfaceId,
        "Interface",
        TemplateAppliesTo.Component,
        "A feed or file transfer between two systems.",
        """
        {
          "sections": [
            { "key": "interface", "title": "Interface", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "direction", "section": "interface", "label": "Direction", "type": "text", "help": "Inbound, outbound or both.", "order": 10 },
            { "key": "protocol", "section": "interface", "label": "Protocol", "type": "text", "help": "For example SFTP, HTTPS or a message queue.", "order": 20 },
            { "key": "endpointHost", "section": "interface", "label": "Endpoint host", "type": "hostName", "order": 30 },
            { "key": "schedule", "section": "interface", "label": "Schedule", "type": "text", "order": 40 },
            { "key": "transferSettings", "section": "interface", "label": "Transfer settings", "type": "richText", "order": 50 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate Integration { get; } = new(
        IntegrationId,
        "Integration",
        TemplateAppliesTo.Component,
        "A connection to another product, such as single sign-on or an API.",
        """
        {
          "sections": [
            { "key": "integration", "title": "Integration", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "integratedProduct", "section": "integration", "label": "Integrated product", "type": "text", "order": 10 },
            { "key": "protocol", "section": "integration", "label": "Protocol", "type": "text", "help": "For example SAML, OIDC or REST.", "order": 20 },
            { "key": "endpointUrl", "section": "integration", "label": "Endpoint URL", "type": "url", "order": 30 },
            { "key": "configurationNotes", "section": "integration", "label": "Configuration notes", "type": "richText", "order": 40 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);

    public static SeedTemplate ScheduledJob { get; } = new(
        ScheduledJobId,
        "Scheduled Job",
        TemplateAppliesTo.Component,
        "A job that runs on a schedule: where, when, as whom, and what to do when it fails.",
        """
        {
          "sections": [
            { "key": "job", "title": "Job", "order": 40 },
            { "key": "certificatesAndSecrets", "title": "Certificates and secrets", "order": 60 }
          ],
          "fields": [
            { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "order": 10 },
            { "key": "host", "section": "job", "label": "Host", "type": "hostName", "order": 20 },
            { "key": "runAccount", "section": "job", "label": "Run account", "type": "text", "order": 30 },
            { "key": "failureHandling", "section": "job", "label": "Failure handling", "type": "richText", "order": 40 },
            { "key": "certificates", "section": "certificatesAndSecrets", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 10 },
            { "key": "secrets", "section": "certificatesAndSecrets", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """);
}
```

- [ ] **Step 4: Write the seeder and register it**

Create `src/Vitals.Data/Seeding/ReferenceDataSeeder.cs`:

```csharp
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Templates;

namespace Vitals.Data.Seeding;

/// <summary>What one run of <see cref="ReferenceDataSeeder"/> did. Versions it applied are <c>FromVersion</c> + 1 to <c>ToVersion</c>.</summary>
public sealed record ReferenceDataResult(
    int FromVersion,
    int ToVersion,
    int LookupsAdded,
    int SettingsAdded,
    int CountersAdded,
    int TemplatesAdded,
    IReadOnlyList<string> TemplatesSkipped);

/// <summary>
/// Seeds the reference data (spec 7) in every environment. <c>AppSettings["Seed:ReferenceDataVersion"]</c> records the
/// last version applied. Each newer version is applied once, in one transaction, and inserts only its own items:
/// <list type="bullet">
/// <item>Lookup codes go through <see cref="LookupService"/>, appended to the category as it is now, so the category's
/// version moves on; a code the category already has (in any spelling) is kept as it is.</item>
/// <item>Settings and counters are added when their row is missing; a value an administrator set is kept.</item>
/// <item>Templates go through <see cref="TemplateService"/> with their fixed ids. One whose id exists is kept, and one
/// whose name an active template already has is skipped with a warning.</item>
/// </list>
/// Items of a version already applied are never inserted again, so an item an administrator deletes or renames does
/// not come back. Another instance applying the same version at the same moment is not a failure.
/// </summary>
public sealed class ReferenceDataSeeder(VitalsDbContext db, LookupService lookups, TemplateService templates, ILogger<ReferenceDataSeeder> logger)
{
    public const string VersionKey = "Seed:ReferenceDataVersion";

    /// <summary>
    /// For tests: runs after the recorded version was read and before a version's transaction begins, where another
    /// instance can get in.
    /// </summary>
    internal Func<Task>? BeforeApplying { get; set; }

    /// <summary>Applies every version of <see cref="ReferenceData.Versions"/> the database has not seen.</summary>
    public Task<ReferenceDataResult> SeedAsync(CancellationToken cancellationToken = default) => SeedAsync(ReferenceData.Versions, cancellationToken);

    /// <summary>Applies every version of <paramref name="versions"/> newer than the recorded one, oldest first.</summary>
    public async Task<ReferenceDataResult> SeedAsync(IReadOnlyList<ReferenceDataVersion> versions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(versions);
        var from = await ReadVersionAsync(cancellationToken);
        var tally = new Tally();
        var to = from;
        foreach (var version in versions.Where(v => v.Number > from).OrderBy(v => v.Number))
        {
            var before = tally.Copy();
            try
            {
                await ApplyAsync(version, tally, cancellationToken);
            }
            catch (Exception ex) when (ex is DbUpdateException or DbException or InvalidOperationException)
            {
                // Another instance starting at the same moment may have applied this version first: that is success.
                // Anything else is rethrown.
                db.ChangeTracker.Clear();
                if (!await AppliedMeanwhileAsync(version.Number, ex, cancellationToken))
                {
                    throw;
                }

                tally = before;
                logger.LogInformation("Another instance applied reference data version {Version} while this one was starting.", version.Number);
            }

            to = version.Number;
        }

        if (to > from)
        {
            logger.LogInformation(
                "Reference data is at version {Version}. Added lookup values: {Lookups}, settings: {Settings}, counters: {Counters}, templates: {Templates}.",
                to,
                tally.Lookups,
                tally.Settings,
                tally.Counters,
                tally.Templates);
        }

        return new ReferenceDataResult(from, to, tally.Lookups, tally.Settings, tally.Counters, tally.Templates, tally.Skipped);
    }

    /// <summary>The version recorded in AppSettings; 0 when there is none.</summary>
    public async Task<int> ReadVersionAsync(CancellationToken cancellationToken = default)
    {
        var stored = await db.AppSettings.AsNoTracking().Where(s => s.Key == VersionKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        if (stored is null)
        {
            return 0;
        }

        try
        {
            return JsonSerializer.Deserialize<int>(stored);
        }
        catch (JsonException ex)
        {
            // Treating it as 0 would bring back every item an administrator deleted, so stop instead.
            throw new InvalidOperationException(
                $"The setting {VersionKey} holds '{stored}', which is not a version number. Set it to the reference data version this database has (1 or more).",
                ex);
        }
    }

    /// <summary>
    /// True when the version is recorded now, so another instance applied it. If the check itself fails, both errors are
    /// thrown together: the original must not be hidden behind the check's.
    /// </summary>
    private async Task<bool> AppliedMeanwhileAsync(int version, Exception original, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadVersionAsync(cancellationToken) >= version;
        }
        catch (Exception check)
        {
            throw new AggregateException($"Reference data version {version} could not be applied, and checking whether another instance applied it failed too.", original, check);
        }
    }

    private async Task ApplyAsync(ReferenceDataVersion version, Tally tally, CancellationToken cancellationToken)
    {
        if (BeforeApplying is { } beforeApplying)
        {
            await beforeApplying();
        }

        // Inside the transaction every item is added only when it is missing, so an instance that applied this version
        // between our read of the version and now leaves us nothing to add.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var category in version.Lookups.GroupBy(l => l.Category, StringComparer.Ordinal))
        {
            tally.Lookups += await AddLookupsAsync(category.Key, category.Select(l => l.Value).ToList(), cancellationToken);
        }

        tally.Settings += await AddSettingsAsync(version.Settings, cancellationToken);
        tally.Counters += await AddCountersAsync(version.Counters, cancellationToken);
        foreach (var template in version.Templates)
        {
            switch (await AddTemplateAsync(template, cancellationToken))
            {
                case TemplateOutcome.Added:
                    tally.Templates++;
                    break;
                case TemplateOutcome.NameTaken:
                    tally.Skipped.Add(template.Name);
                    break;
            }
        }

        await WriteVersionAsync(version.Number, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Appends the codes the category does not have yet, through the lookup service (validated, versioned, audited).</summary>
    private async Task<int> AddLookupsAsync(string category, IReadOnlyList<LookupValue> values, CancellationToken cancellationToken)
    {
        var current = await lookups.ListAsync(category, includeInactive: true, cancellationToken);
        if (!current.IsOk)
        {
            throw new InvalidOperationException($"Reference data names the lookup category '{category}', which does not exist.");
        }

        var missing = values
            .Where(v => !current.Value.Values.Any(existing => string.Equals(existing.Code, v.Code, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (missing.Count == 0)
        {
            return 0;
        }

        var saved = await lookups.ReplaceCategoryAsync(category, [.. current.Value.Values, .. missing], current.Value.Version, cancellationToken);
        if (!saved.IsOk)
        {
            throw new InvalidOperationException(
                $"The {category} reference data could not be saved: {saved.Message} {string.Join(" ", saved.Errors.Select(e => $"{e.Path}: {e.Message}"))}");
        }

        return missing.Count;
    }

    /// <summary>Adds the settings that have no row yet. The settings' version moves on, so an earlier read can't overwrite them.</summary>
    private async Task<int> AddSettingsAsync(IReadOnlyList<SeedSetting> settings, CancellationToken cancellationToken)
    {
        var keys = settings.Select(s => s.Key).ToList();
        var existing = await db.AppSettings.AsNoTracking().Where(s => keys.Contains(s.Key)).Select(s => s.Key).ToListAsync(cancellationToken);
        var missing = settings.Where(s => !existing.Contains(s.Key, StringComparer.OrdinalIgnoreCase)).ToList();
        if (missing.Count == 0)
        {
            return 0;
        }

        db.AppSettings.AddRange(missing.Select(s => new AppSettingEntity { Key = s.Key, Value = s.Json }));
        var version = await db.Counters.SingleOrDefaultAsync(c => c.Name == Versions.Settings, cancellationToken) ?? new CounterEntity { Name = Versions.Settings };
        Versions.Bump(db, version);
        await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }

    /// <summary>Adds the counters that have no row yet. The knowledge-entry counter starts after the highest stored number.</summary>
    private async Task<int> AddCountersAsync(IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var added = 0;
        foreach (var name in names)
        {
            if (await db.Counters.AnyAsync(c => c.Name == name, cancellationToken))
            {
                continue;
            }

            var start = name == KnowledgeEntryService.CounterName
                ? await db.KnowledgeEntries.MaxAsync(k => (long?)k.Number, cancellationToken) ?? 0
                : 0;
            db.Counters.Add(new CounterEntity { Name = name, Value = start });
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    /// <summary>
    /// Creates a template with its fixed id through the template service (validated and audited), unless its id exists
    /// or an active template already has its name (logged as a warning).
    /// </summary>
    private async Task<TemplateOutcome> AddTemplateAsync(SeedTemplate template, CancellationToken cancellationToken)
    {
        if (await db.Templates.AnyAsync(t => t.Id == template.Id, cancellationToken))
        {
            return TemplateOutcome.Exists;
        }

        var definition = JsonSerializer.Deserialize<TemplateDefinition>(template.DefinitionJson, VitalsJson.Options)!;
        var created = await templates.CreateWithIdAsync(new NewTemplate(template.Name, template.AppliesTo, template.Description, definition), template.Id, cancellationToken);
        if (created.Status == OperationStatus.Conflict)
        {
            if (await db.Templates.AnyAsync(t => t.Id == template.Id, cancellationToken))
            {
                return TemplateOutcome.Exists;
            }

            logger.LogWarning("The template {Name} was not added: a template with that name already exists.", template.Name);
            return TemplateOutcome.NameTaken;
        }

        if (!created.IsOk)
        {
            throw new InvalidOperationException(
                $"The template {template.Name} could not be added: {created.Message} {string.Join(" ", created.Errors.Select(e => $"{e.Path}: {e.Message}"))}");
        }

        return TemplateOutcome.Added;
    }

    private async Task WriteVersionAsync(int version, CancellationToken cancellationToken)
    {
        var json = version.ToString(CultureInfo.InvariantCulture);
        var row = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == VersionKey, cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = VersionKey, Value = json });
        }
        else
        {
            row.Value = json;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private enum TemplateOutcome
    {
        Added,
        Exists,
        NameTaken,
    }

    private sealed class Tally
    {
        public int Lookups { get; set; }

        public int Settings { get; set; }

        public int Counters { get; set; }

        public int Templates { get; set; }

        public List<string> Skipped { get; private init; } = [];

        public Tally Copy() => new() { Lookups = Lookups, Settings = Settings, Counters = Counters, Templates = Templates, Skipped = [.. Skipped] };
    }
}
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
```

with:

```csharp
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddScoped<AttachmentService>();
        return services;
```

with:

```csharp
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<ReferenceDataSeeder>();
        return services;
```

- [ ] **Step 5: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test tests/Vitals.Data.Tests --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Passed!  - Failed:     0, Passed:   531, Skipped:     0, Total:   531` (15 seeder tests and the registration test).

The race tests rely on the hook running before the version's transaction begins: Microsoft.Data.Sqlite begins transactions with `BEGIN IMMEDIATE`, so a rival writing inside our open transaction would wait for it and time out after 30 seconds instead of competing.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Data/Seeding/ReferenceData.cs src/Vitals.Data/Seeding/SeededTemplates.cs src/Vitals.Data/Seeding/ReferenceDataSeeder.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Support/SeedingHost.cs tests/Vitals.Data.Tests/Seeding/ReferenceDataSeederTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): versioned reference data with the five seeded templates

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: The sample content

The content brief as data: `SampleDates` shifts its dates to today (Decision 8); `SampleData` builds the record inputs (values as JSON, the way the API receives them), the six knowledge entries with their numbers, authors and dates, the two reviews and the three links. The knowledge entries' rich text is written in the form the sanitizer produces, so inserting it directly (Task 4) stores exactly what a save through the API would. The diagram is a real PNG, embedded in `Vitals.Data`.

**Files:**
- Create: `src/Vitals.Data/Seeding/SampleData.cs`, `src/Vitals.Data/Seeding/harbor-architecture.png`
- Modify: `src/Vitals.Data/Vitals.Data.csproj`
- Create (tests): `tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Seeding;

namespace Vitals.Data.Tests.Seeding;

public class SampleContentTests
{
    [Theory]
    [InlineData("2026-10-03", "2027-03-01")]
    [InlineData("2026-10-09", "2027-03-07")]
    [InlineData("2026-03-05", "2026-08-01")]
    [InlineData("2027-02-14", "2027-07-13")]
    public void Dates_keep_their_distance_from_the_briefs_today(string briefDate, string expected)
    {
        var dates = new SampleDates(new DateOnly(2027, 3, 1));

        Assert.Equal(DateOnly.Parse(expected), dates.Shift(DateOnly.Parse(briefDate)));
    }

    [Fact]
    public void Times_are_utc_on_the_shifted_day()
    {
        var at = new SampleDates(new DateOnly(2027, 3, 1)).At(2026, 9, 12, 15);

        Assert.Equal((new DateTime(2027, 2, 8, 15, 0, 0), DateTimeKind.Utc), (at, at.Kind));
    }

    [Fact]
    public void Knowledge_entry_rich_text_is_already_in_its_sanitized_form()
    {
        var richText = FieldTypeRegistry.CreateDefault().Get("richText");
        var definition = new FieldDefinition { Key = "solution", Section = "overview", Label = "Solution", Type = "richText" };

        foreach (var (_, entry) in SampleData.KnowledgeEntries(new SampleDates(SampleDates.BriefToday)))
        {
            foreach (var html in new[] { entry.Symptoms, entry.Cause, entry.Solution }.OfType<string>())
            {
                Assert.Equal(html, richText.Normalize(JsonValue.Create(html), definition)!.GetValue<string>());
            }
        }
    }

    [Fact]
    public void The_knowledge_entries_are_the_briefs_six()
    {
        var entries = SampleData.KnowledgeEntries(new SampleDates(SampleDates.BriefToday));

        Assert.Equal(
            [
                (31L, "Payroll export feed", "Marcus Lee", new DateTime(2026, 9, 12, 15, 0, 0)),
                (27L, "SAML sign-in connector", "Dana Whitfield", new DateTime(2026, 8, 2, 15, 0, 0)),
                (24L, "Nightly roster sync", "Dana Whitfield", new DateTime(2026, 6, 20, 15, 0, 0)),
                (19L, "Harbor HR", "Marcus Lee", new DateTime(2026, 4, 8, 15, 0, 0)),
                (12L, "Harbor HR", "Dana Whitfield", new DateTime(2026, 1, 15, 15, 0, 0)),
                (8L, "Harbor HR", "Dana Whitfield", new DateTime(2025, 11, 3, 15, 0, 0)),
            ],
            entries.Select(e => (e.Entry.Number, e.RecordName, e.Entry.Author, e.Entry.CreatedAt)));
    }

    [Fact]
    public void The_architecture_diagram_is_a_real_png()
    {
        using var diagram = SampleData.OpenArchitectureDiagram();

        Assert.True(FileTypes.Find("png")!.Matches(diagram));
        Assert.Equal(2039, diagram.Length);
    }
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build tests/Vitals.Data.Tests 2>&1 | grep -E "error" | sort -u | head -3
```

Expected: `error CS0246: The type or namespace name 'SampleDates' could not be found`.

- [ ] **Step 3: Add the diagram**

Create the PNG from its base64 text, then check it:

```bash
base64 -d > src/Vitals.Data/Seeding/harbor-architecture.png <<'EOF'
iVBORw0KGgoAAAANSUhEUgAAAtAAAAEsCAMAAADdMXRRAAAAD1BMVEX09fYbHySKk5zZjh7///8t3KYJAAAHo0lEQVR42u3di3qi
OACA0WmW93/mmWpZgrkAVjEJ5/+2HdZSR/RUk2jHP38kSZIkSZIkSZIkSZIkSZIkSZKkU/r6iv/8urVspdulfUrnWdqndolqf+/9
PNPzr22vv7d+PvHeRy61gAZa7wX9m+095/mKy5P+ENa/tnX5tv4uAQ20gAZaQAOt/BSsPKlKJ4jbE77S+ZT22fO9a6CP08Uc1vz3
lkFvT3YFNNBqZ8ix56E5d7Pv2Wfv5dkzrHjVkOPo8EhAA61PTgpzw4z8PvXz3E9k6zK8d1J49NIKaKD1+WW70lPf5y3b7XnqOzcp
zD+Jvp5eliaIYAMNtCRJkiRJkiRJGrf/pIYDWtcGLUmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSdvR1av1d4k9e
C957AmiggZ5O61Wgp647AnoaJqCBBhpooIEGGmiggQYaaKCBBhpooH/BY14pfdye/+++NZ+y3mtZZ3383h5A5y79u/6m50DnrvfS
bXY/imX/9XZpn9Ixp/vXTOTPB2iggX4F6NKVUN+Ovze98vsAnd9uCfSCp3R7lP4sfy1/nnuumT0+gAYaaKBfD/p9A47fDTnij9eA
zp8n0EAD3Sbo0mSjdAXUJyf9TQpLN2Urk8Ltydx6Gr/sX4adnifQQAPdw5Bjz0NUafiRcuhlyNEy6Dyg2nBvG/SFxtBAAz3YpHBr
yFGbIPY15Nia0rYMOr6sQHcAOoSrgI6PFOgXTwrzT7WmU8L6066vAb3c0GcMOT63bBcf6d6nvreX7XK32XNPfae3ePo0eLOv5WgL
9HxDjw96PlKgu3j5aPhF47x8dM+Revko0EADffZN+fyQYyTQe44U6MFBX+E3VspjaKAHA32NX8Eqr3IAPRToq/xOYXkdGmi/JNsh
aL8kexqP7wfD26dw255+tn9OaR90uH0sF3p9+nJI8+f4lNWZzLuHrkDvP8zlihoadFhfMd+HvDq9E9Drj2l1MOXPyw/18vnQobcC
es9h5g4c6CFBh9WRA939kOP/w40etw88NDUEOhkzpYcUP/L+fHVa/pu6G3LsOMzHPYefFIaR7qHzd10he0pqovN76OphJqcA3eQq
x88lroOeQu6UdFLY+5CjcpjZAx9wDB0POboEHY+W6oPLePq/PsTeVzn2HOZVxtDWoa1DAw000EADDTTQQAMNNNBAAw000EADDTTQ
QAMN9OVBe/N6b14/1JvXAw30QKAlSZIkSdJlC/G/bSMBLTXlmWgBLTXrmWgBLTXrmWgBLbVp2nUgoCWgJaAloAW0BLQEtAS0BLSA
loCWgJaAloAW0BLQEtAS0BLQAloCWgJaAloCWkBLQEtAS0BLQAtoCWgJaAloCWgBLQEtAS0B3X1fTQe0gAb62qCnZgNaQAMNNNBA
Aw000EADbQ3gzesBQAMNNND9gp666FWg5x+P+P8ev7L8EOW3c5du2Wc+Zb2d/26ggQYaaKDj88mDe7we1hjLp9X2mfnmzh9ooIEG
GuizQcfnNm8BDTTQQAN9dFKYm7SleOP965PCPPz1ZBHoU0Hnbr70viw/749Pj2/i8v1a/XyABhroXUOOx0tUG1Y8fq32iFb6XqA/
CPrYTbNv/zXs7bWB/MgUaKCBLhxh+bFjG3uZNNAXAV1fR3gH6PhmABroAUAvN0TtCMsj98dJYfmS1b7XU98NTQprQ4htBumabI3B
qyeFISykgQa6WdDhYK2vtD93VOfW/ZBja0hRm/fX9t8acpT2AxroYUEfG3L0AlpvnhSmQ4jHVyhs7f8M6PoqwqvG0EAD3Sno/BEC
fUHQ6VPce+f9Me1jT32/dsW2vA4NNNAdgi4fIdCXAj3+y0cPFW4ft/H4dPtjdUqI9gEa6B5AhwXsmm96CtBAd3APHTZBT+F5z0AD
ffaQI4R46DEPP1b3y2ECGuiOxtDxR+YeGmiggQYa6IZWOX4+ouEH0EB3ANo6NNBAA/1h0P45XaCBBhpoGVQBLaAloAU00AIaaFnH
6ejN6wU00JIkSZIkSZIkSZIkSZIkSZ/My0cFNNBqF7RfwRLQQAtooAW0BLSAviBoKzlAAw10T6DL71+7ftfc5X1w0+36e+LWt88G
bVgFNNBA9wQ63S6923j93czr51n7u4AW0EBrC3RMFmiggQYa6FYmhSm0ePJXmiyWQNcnkUAL6Lcfe+l4S8fZ6kqOIUd1yJG7gUvD
iN6GHEADPRjo0jxhuQ7Sa6N+XLljO/cYga7ewPnTt4YcQAMN9Jtu7BCOg04/gO5sUlhanquNL/eB/vT4MoSFNNBADwF6Jl2eFKbX
w3I5S8tvudWb0koR0EOvxdbXaMNbAhro4UHve+1K7RrLfb326AX0BUG/Y8gBNNBDgT46KdxatgMa6A+CPr7KATTQzYLeWuE58urC
2vcCDfTpvyQLNNBL34/e9z/+ffreSE6ZP3cB2stHLw/6jrjyGWigOwV93wAa6O6HHGEeZyynAA10r/fQM9+H+2uggR4D9OQeGuih
QE9hXuW4jT/mAQnQQFuHBlpAAw30dUH753SBBhpooD0cC2igBbSABlpAA61GQXvzegENtCRJkiRJkiRJkiRJkiRJ6rm/wdm9PXvT
Fj4AAAAASUVORK5CYII=
EOF
shasum -a 256 src/Vitals.Data/Seeding/harbor-architecture.png
```

Expected: `e0484af35f1581848542fc612d2ed156f4fedf66c7e0da9e4c321378b470748a`.

In `src/Vitals.Data/Vitals.Data.csproj`, replace:

```xml
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Data.Tests" />
  </ItemGroup>
```

with:

```xml
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Data.Tests" />
  </ItemGroup>
  <ItemGroup>
    <!-- The sample architecture diagram attached to Harbor HR (spec 7). -->
    <EmbeddedResource Include="Seeding\harbor-architecture.png" LogicalName="Vitals.Data.Seeding.harbor-architecture.png" />
  </ItemGroup>
```

- [ ] **Step 4: Write the content**

Create `src/Vitals.Data/Seeding/SampleData.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Records;

namespace Vitals.Data.Seeding;

/// <summary>
/// The sample content's dates. The content brief (<c>docs/design-samples/content-brief.md</c>) is written as if today
/// were Saturday, October 3, 2026; every sample date keeps its distance from that day, counted from the real today, so
/// "expires in 6 days" and "122 days overdue" stay true whenever the sample data is added (spec 7).
/// </summary>
public sealed class SampleDates(DateOnly today)
{
    public static readonly DateOnly BriefToday = new(2026, 10, 3);

    public DateOnly Today { get; } = today;

    /// <summary>The date that is as far from today as <paramref name="briefDate"/> is from the brief's today.</summary>
    public DateOnly Shift(DateOnly briefDate) => Today.AddDays(briefDate.DayNumber - BriefToday.DayNumber);

    public DateOnly Shift(int year, int month, int day) => Shift(new DateOnly(year, month, day));

    /// <summary>A moment on a shifted date, in UTC.</summary>
    public DateTime At(int year, int month, int day, int hour) => Shift(year, month, day).ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Utc);

    public string Iso(int year, int month, int day) => Shift(year, month, day).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A sample knowledge entry with the number, author and date the brief gives it.</summary>
public sealed record SampleKnowledgeEntry(
    long Number,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    string Author,
    DateTime CreatedAt);

/// <summary>
/// The sample systems of spec 7, from the content brief: Harbor HR with its three components, six knowledge entries,
/// certificates, secrets and a field added to it only; Permit Portal with a stale review; Keystone Access with a
/// certificate about to expire; and the stub systems the links point at.
/// </summary>
public static class SampleData
{
    /// <summary>svc_harbor_sftp on the Payroll export feed: the one sample secret with a stored value.</summary>
    public static readonly Guid SftpSecretId = Guid.Parse("5eed0000-0000-7000-8000-0000000000a1");

    /// <summary>Obviously fake (spec 7).</summary>
    public const string SftpSecretValue = "not-a-real-password (VITALS sample data)";

    public const string ArchitectureFileName = "harbor-architecture.png";

    public const string HarborHr = "Harbor HR";
    public const string PermitPortal = "Permit Portal";
    public const string KeystoneAccess = "Keystone Access";
    public const string RivertonErp = "Riverton ERP";
    public const string ActiveDirectory = "Active Directory";
    public const string PeopleTrack = "PeopleTrack";
    public const string PayrollExportFeed = "Payroll export feed";
    public const string NightlyRosterSync = "Nightly roster sync";
    public const string SamlSignInConnector = "SAML sign-in connector";
    public const string ManagementConsole = "Management console";

    /// <summary>The PNG attached to Harbor HR, embedded in this assembly.</summary>
    public static Stream OpenArchitectureDiagram() =>
        typeof(SampleData).Assembly.GetManifestResourceStream("Vitals.Data.Seeding.harbor-architecture.png")
        ?? throw new InvalidOperationException("The sample architecture diagram is missing from the Vitals.Data assembly.");

    public static RecordInput HarborHrInput(SampleDates dates) => System(
        HarborHr,
        "Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.",
        SeededTemplates.VendedSystemId,
        "Vended",
        "A",
        ("Dana Whitfield", "dana.whitfield@riverton.gov"),
        ["HRIS", "Harbor", "the HR system"],
        $$"""
        {
          "serviceNowCi": { "externalId": "CI0004127", "name": "Harbor HR Production" },
          "longDescription": "<p>Northwind hosts the application. Riverton runs the SAML sign-in connector, the nightly roster sync from the ERP, and the payroll export feed to the bank.</p><p>Most outages that are “ours” involve one of these three components. Vendor-side outages are posted at status.northwind.example.</p>",
          "environments": [
            { "host": "hrapp-p01.corp.riverton.gov", "ips": ["10.20.4.11"], "role": "App / SAML connector", "environment": "Production", "url": "https://harbor.riverton.gov" },
            { "host": "hrapp-p02.corp.riverton.gov", "ips": ["10.20.4.12"], "role": "App / roster sync", "environment": "Production" },
            { "host": "hrsql-p01.corp.riverton.gov", "ips": ["10.20.6.30"], "role": "Database (export staging)", "environment": "Production" },
            { "host": "hrapp-i01.corp.riverton.gov", "ips": ["10.30.4.11"], "role": "All roles", "environment": "Integration", "url": "https://harbor-int.riverton.gov" },
            { "host": "hrapp-d01.corp.riverton.gov", "ips": ["10.40.4.11"], "role": "All roles", "environment": "Development" }
          ],
          "supportContacts": [
            { "name": "Dana Whitfield", "role": "System owner", "phone": "x4412", "email": "dana.whitfield@riverton.gov", "isInternal": true },
            { "name": "HRIS Team", "role": "Primary support (team)", "phone": "x4400", "email": "hris@riverton.gov", "isInternal": true },
            { "name": "Priya Raman", "role": "Payroll lead (business)", "phone": "x4471", "email": "priya.raman@riverton.gov", "isInternal": true },
            { "name": "Northwind Support Desk", "role": "Vendor support", "phone": "1-800-555-0142", "directoryUrl": "https://support.northwind.example", "isInternal": false }
          ],
          "vendorName": "Northwind Cloud Systems",
          "supportPortal": { "url": "https://support.northwind.example", "label": "support.northwind.example" },
          "contractNumber": "NW-22-0193",
          "renewalDate": "{{dates.Iso(2027, 6, 30)}}",
          "escalationNotes": "Tier 2 through the support portal, then the account manager, Chris Delgado.",
          "licenseCount": 2100,
          "licenseModel": "Named users, annual subscription",
          "certificates": [
            {
              "subject": "harbor.riverton.gov",
              "issuer": "Sectigo RSA OV",
              "thumbprint": "9F:3A:61:0B:7E:44:D2:19:8C:5A:E3:27:B0:6F:91:D4:3E:88:2A:C1",
              "expiresOn": "{{dates.Iso(2026, 10, 15)}}",
              "installedOn": "vip-harbor-443",
              "renewalNotes": "Request through the PKI form. The F5 team installs it on the virtual server vip-harbor-443."
            }
          ],
          "secrets": [
            { "name": "Northwind API client secret", "usedBy": "Nightly roster sync", "location": "kv/apps/harbor/northwind-api", "owner": "Dana Whitfield", "expiresOn": "{{dates.Iso(2027, 2, 14)}}" }
          ],
          "maintenanceWindow": "Sundays 02:00–04:00 Central (vendor-managed)"
        }
        """,
        extraSections: [new SectionDefinition { Key = "operations", Title = "Operations", Order = 90 }],
        extraFields: [new FieldDefinition { Key = "maintenanceWindow", Section = "operations", Label = "Maintenance window", Type = "text", Order = 10 }]);

    public static RecordInput PayrollExportFeedInput(SampleDates dates) => Component(
        PayrollExportFeed,
        "Sends the payroll file from Harbor HR to the bank every night.",
        SeededTemplates.InterfaceId,
        "Developed",
        $$"""
        {
          "longDescription": "<p>Exports the closed payroll from the staging database and sends it to the bank over SFTP. The bank expects the file by 03:00.</p>",
          "environments": [
            { "host": "hrsql-p01.corp.riverton.gov", "ips": ["10.20.6.30"], "role": "Export staging", "environment": "Production" }
          ],
          "direction": "Outbound",
          "protocol": "SFTP",
          "endpointHost": "sftp.northwind.example",
          "schedule": "Nightly at 01:30",
          "transferSettings": "<p>Transfer method: SFTP to sftp.northwind.example, 30 s timeout.</p><p>The outbound firewall rule RIV-HR-SFTP on fw-edge-02 allows port 22.</p>",
          "secrets": [
            { "id": "{{SftpSecretId}}", "name": "svc_harbor_sftp", "usedBy": "Payroll export feed", "location": "kv/apps/harbor/sftp", "owner": "Dana Whitfield", "expiresOn": "{{dates.Iso(2026, 10, 31)}}" }
          ]
        }
        """);

    public static RecordInput NightlyRosterSyncInput() => Component(
        NightlyRosterSync,
        "Copies new hires, transfers and leavers from the ERP into Harbor HR every night.",
        SeededTemplates.ScheduledJobId,
        "Developed",
        """
        {
          "longDescription": "<p>Reads employee records from Riverton ERP and sends the changes to Harbor HR through the Northwind API.</p>",
          "schedule": "Nightly at 23:00",
          "host": "hrapp-p02.corp.riverton.gov",
          "runAccount": "svc_harbor_roster",
          "failureHandling": "<p>The job emails the HRIS Team when it fails. Re-run it from the job console once the ERP is reachable; it picks up every change since the last good run.</p>"
        }
        """);

    public static RecordInput SamlSignInConnectorInput() => Component(
        SamlSignInConnector,
        "Signs county staff in to Harbor HR with their network accounts.",
        SeededTemplates.IntegrationId,
        "Vended",
        """
        {
          "longDescription": "<p>Northwind's SAML connector, installed on hrapp-p01. It trusts the county's sign-in service and passes the user on to Harbor HR.</p>",
          "integratedProduct": "Riverton sign-in (Active Directory)",
          "protocol": "SAML",
          "endpointUrl": { "url": "https://harbor.riverton.gov/saml/acs", "label": "Assertion consumer service" },
          "configurationNotes": "<p>The connector rejects sign-ins when the server clock is more than 2 seconds off. See KB-0027.</p>"
        }
        """);

    public static RecordInput PermitPortalInput() => System(
        PermitPortal,
        "Online building permits, fees and inspection scheduling for residents and contractors.",
        SeededTemplates.DevelopedSystemId,
        "Developed",
        "A",
        ("Jordan Castillo", "jordan.castillo@riverton.gov"),
        ["Permits", "ePermits"],
        """
        {
          "longDescription": "<p>Riverton's own application for permit applications, fees and inspections.</p><p>Uploaded plans and photos go to an SFTP drop for permit attachments, which the imaging system collects every hour.</p>",
          "environments": [
            { "host": "permit-p01.corp.riverton.gov", "ips": ["10.20.8.21"], "role": "App", "environment": "Production", "url": "https://permits.riverton.gov" },
            { "host": "permit-d01.corp.riverton.gov", "ips": ["10.40.8.21"], "role": "All roles", "environment": "Development" }
          ],
          "supportContacts": [
            { "name": "Jordan Castillo", "role": "System owner", "phone": "x4518", "email": "jordan.castillo@riverton.gov", "isInternal": true },
            { "name": "Applications Team", "role": "Primary support (team)", "phone": "x4500", "email": "apps@riverton.gov", "isInternal": true }
          ],
          "repositories": [
            { "url": "https://git.riverton.gov/apps/permit-portal", "label": "permit-portal" }
          ],
          "buildAndDeploy": "<p>Every merge to main builds and deploys to Development. A release tag deploys to Production once its change ticket is approved.</p>"
        }
        """);

    public static RecordInput KeystoneAccessInput() => System(
        KeystoneAccess,
        "Badge and door access control for county buildings.",
        SeededTemplates.VendedSystemId,
        "Vended",
        "A",
        ("Ana Okafor", "ana.okafor@riverton.gov"),
        ["Badges", "Door access"],
        """
        {
          "longDescription": "<p>Controls badge readers and door locks in every county building. Badge changes made in the console reach the doors within a minute.</p>",
          "environments": [
            { "host": "keystone-app-p01.corp.riverton.gov", "ips": ["10.20.12.5"], "role": "App and database", "environment": "Production" }
          ],
          "supportContacts": [
            { "name": "Ana Okafor", "role": "System owner", "phone": "x4630", "email": "ana.okafor@riverton.gov", "isInternal": true }
          ],
          "vendorName": "Keystone Security"
        }
        """);

    public static RecordInput ManagementConsoleInput(SampleDates dates) => Component(
        ManagementConsole,
        "The web console security staff use to manage badges and doors.",
        SeededTemplates.IntegrationId,
        "Vended",
        $$"""
        {
          "integratedProduct": "Keystone management console",
          "protocol": "HTTPS",
          "endpointUrl": { "url": "https://keystone-mgmt.corp.riverton.gov", "label": "Management console" },
          "supportContacts": [
            { "name": "Ana Okafor", "role": "System owner", "phone": "x4630", "email": "ana.okafor@riverton.gov", "isInternal": true }
          ],
          "certificates": [
            {
              "subject": "keystone-mgmt.corp.riverton.gov",
              "issuer": "Riverton Internal CA",
              "expiresOn": "{{dates.Iso(2026, 10, 9)}}",
              "installedOn": "keystone-mgmt.corp.riverton.gov",
              "renewalNotes": "Issued by the internal CA. Ana Okafor installs it from the console's settings page."
            }
          ]
        }
        """);

    /// <summary>The systems the sample links point at (spec 7): Vended, class C, a short description only.</summary>
    public static RecordInput StubInput(string name, string shortDescription) =>
        System(name, shortDescription, SeededTemplates.VendedSystemId, "Vended", "C", null, [], "{}");

    public static IReadOnlyList<(string Name, string ShortDescription)> Stubs { get; } =
    [
        (RivertonErp, "The county's finance and HR system of record."),
        (ActiveDirectory, "Directory and sign-in for county staff accounts."),
        (PeopleTrack, "The HR system before Harbor HR. Retired in 2022."),
    ];

    /// <summary>The six knowledge entries of the brief, newest first, with the record each belongs to.</summary>
    public static IReadOnlyList<(string RecordName, SampleKnowledgeEntry Entry)> KnowledgeEntries(SampleDates dates) =>
    [
        (PayrollExportFeed, new SampleKnowledgeEntry(
            31,
            "Payroll export fails with SFTP timeout",
            "<p>The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file.</p>",
            "<p>A firmware update on fw-edge-02 reset the outbound rule RIV-HR-SFTP.</p>",
            "<p>Re-apply rule RIV-HR-SFTP, then run <code>Test-NetConnection sftp.northwind.example -Port 22</code> and re-run the export from the job console.</p>",
            ["sftp", "firewall"],
            "Marcus Lee",
            dates.At(2026, 9, 12, 15))),
        (SamlSignInConnector, new SampleKnowledgeEntry(
            27,
            "Users stuck in a “Session expired” loop after sign-in",
            "<p>Users sign in, see Harbor HR for a moment, and land back on the sign-in page with “Session expired”.</p>",
            "<p>Clock drift on hrapp-p01.</p>",
            "<p>Run <code>w32tm /resync</code> on hrapp-p01 and confirm the offset is under 2 seconds.</p>",
            ["saml", "sign-in"],
            "Dana Whitfield",
            dates.At(2026, 8, 2, 15))),
        (NightlyRosterSync, new SampleKnowledgeEntry(
            24,
            "Timecards missing for new hires",
            "<p>A new hire can sign in but has no timecard.</p>",
            "<p>The ERP record has a blank cost center, so the sync skips it.</p>",
            "<p>Ask Payroll to fill the cost center; the next sync picks it up.</p>",
            ["roster", "payroll"],
            "Dana Whitfield",
            dates.At(2026, 6, 20, 15))),
        (HarborHr, new SampleKnowledgeEntry(
            19,
            "Benefits page loads blank in Edge",
            "<p>The Benefits page shows an empty frame in Microsoft Edge.</p>",
            "<p>Stale site data after a vendor release.</p>",
            "<p>Clear site data for harbor.riverton.gov.</p>",
            ["browser"],
            "Marcus Lee",
            dates.At(2026, 4, 8, 15))),
        (HarborHr, new SampleKnowledgeEntry(
            12,
            "Pay stubs show the prior period",
            null,
            "<p>A vendor cache.</p>",
            "<p>Open a Northwind ticket and reference “cache flush”.</p>",
            ["vendor"],
            "Dana Whitfield",
            dates.At(2026, 1, 15, 15))),
        (HarborHr, new SampleKnowledgeEntry(
            8,
            "Open enrollment cutover checklist",
            null,
            null,
            "<ol><li>Confirm the new plan year with Benefits.</li><li>Freeze benefit changes in Harbor HR at 17:00 on the last day.</li><li>Ask Northwind to run the cutover job.</li><li>Check five employees' elections the next morning.</li></ol>",
            ["checklist"],
            "Dana Whitfield",
            dates.At(2025, 11, 3, 15))),
    ];

    /// <summary>The reviews of the brief: Harbor HR 41 days ago, and Permit Portal 212 days ago (overdue).</summary>
    public static IReadOnlyList<(string RecordName, string ReviewedBy, DateTime ReviewedAt, string Note)> Reviews(SampleDates dates) =>
    [
        (HarborHr, "Dana Whitfield", dates.At(2026, 8, 23, 15), "Annual review with Northwind."),
        (PermitPortal, "Jordan Castillo", dates.At(2026, 3, 5, 15), "Reviewed after the spring release."),
    ];

    /// <summary>From, to, link type and note: Harbor HR depends on Riverton ERP, integrates with Active Directory, and replaced PeopleTrack.</summary>
    public static IReadOnlyList<(string From, string To, string LinkType, string Note)> Links { get; } =
    [
        (HarborHr, RivertonErp, "depends-on", "The nightly roster sync reads employee records from the ERP."),
        (HarborHr, ActiveDirectory, "integrates-with", "Staff sign in through the SAML sign-in connector."),
        (PeopleTrack, HarborHr, "replaced-by", "Retired 2022."),
    ];

    private static RecordInput System(
        string name,
        string shortDescription,
        Guid templateId,
        string typeCode,
        string classCode,
        (string Name, string Email)? owner,
        IReadOnlyList<string> aliases,
        string valuesJson,
        List<SectionDefinition>? extraSections = null,
        List<FieldDefinition>? extraFields = null) => new()
    {
        Name = name,
        ShortDescription = shortDescription,
        Aliases = [.. aliases],
        TypeCode = typeCode,
        ClassCode = classCode,
        OwnerName = owner?.Name,
        OwnerEmail = owner?.Email,
        TemplateId = templateId,
        Document = new RecordDocument
        {
            Values = JsonNode.Parse(valuesJson)!.AsObject(),
            ExtraSections = extraSections ?? [],
            ExtraFields = extraFields ?? [],
        },
    };

    private static RecordInput Component(string name, string shortDescription, Guid templateId, string typeCode, string valuesJson) => new()
    {
        Name = name,
        ShortDescription = shortDescription,
        TypeCode = typeCode,
        TemplateId = templateId,
        Document = new RecordDocument { Values = JsonNode.Parse(valuesJson)!.AsObject() },
    };
}
```

- [ ] **Step 5: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test tests/Vitals.Data.Tests --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Passed!  - Failed:     0, Passed:   539, Skipped:     0, Total:   539`.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Data/Seeding/SampleData.cs src/Vitals.Data/Seeding/harbor-architecture.png src/Vitals.Data/Vitals.Data.csproj tests/Vitals.Data.Tests/Seeding/SampleContentTests.cs
git commit -m "feat(data): the content brief's sample systems as seed content

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Adding the sample data

`SampleDataSeeder` adds the sample data to a database with no records, in one transaction (Decision 7): the systems and components through `RecordService`, the knowledge entries and reviews directly, the links through `LinkService`, PeopleTrack's archive through `RecordService`, the secret value through `SecretValueService` and the diagram through `AttachmentService`, last. The tests run it at 2027-03-01, far from the brief's date, so a date that was not shifted shows.

**Files:**
- Create: `src/Vitals.Data/Seeding/SampleDataSeeder.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Create (tests): `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Records;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Seeding;

public sealed class SampleDataSeederTests : IDisposable
{
    /// <summary>A day far from the brief's October 3, 2026, so a date that is not shifted shows up.</summary>
    private readonly SeedingHost _host = new(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));

    public void Dispose() => _host.Dispose();

    private DateOnly Today => _host.Today;

    private async Task<bool> SeedAsync()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        return await _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync());
    }

    private Task<RecordEntity> RecordAsync(string name) =>
        _host.ReadAsync(db => db.Records.AsNoTracking().SingleAsync(r => r.Name == name));

    private Task<RecordDetails> DetailsAsync(string name) =>
        _host.RunAsync<RecordService, RecordDetails>(async records => (await records.GetAsync((await RecordAsync(name)).Id)).Value!);

    [Fact]
    public async Task An_empty_database_gets_the_sample_systems_and_components()
    {
        Assert.True(await SeedAsync());

        var records = await _host.ReadAsync(db => db.Records.AsNoTracking().ToListAsync());
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "PeopleTrack", "Permit Portal", "Riverton ERP"],
            records.OfType<SystemRecord>().Select(r => r.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            [("Harbor HR", "Nightly roster sync"), ("Harbor HR", "Payroll export feed"), ("Harbor HR", "SAML sign-in connector"), ("Keystone Access", "Management console")],
            records.OfType<ComponentRecord>().Select(c => (records.Single(r => r.Id == c.SystemId).Name, c.Name)).Order());
        var harbor = records.OfType<SystemRecord>().Single(r => r.Name == SampleData.HarborHr);
        Assert.Equal(("Vended", "A", "Dana Whitfield", "dana.whitfield@riverton.gov", SeededTemplates.VendedSystemId), (harbor.TypeCode, harbor.ClassCode, harbor.OwnerName, harbor.OwnerEmail, harbor.TemplateId));
        Assert.Equal(["HRIS", "Harbor", "the HR system"], harbor.Aliases);
        Assert.Equal(
            [("Payroll export feed", SeededTemplates.InterfaceId, "Developed"), ("Nightly roster sync", SeededTemplates.ScheduledJobId, "Developed"), ("SAML sign-in connector", SeededTemplates.IntegrationId, "Vended"), ("Management console", SeededTemplates.IntegrationId, "Vended")],
            records.OfType<ComponentRecord>().OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Select(c => (c.Name, c.TemplateId, c.TypeCode!)));
        Assert.Equal(("Developed", "A", "Jordan Castillo"), records.Where(r => r.Name == SampleData.PermitPortal).Select(r => (r.TypeCode!, ((SystemRecord)r).ClassCode!, r.OwnerName!)).Single());
        Assert.All(
            records.Where(r => r.Name is SampleData.RivertonErp or SampleData.ActiveDirectory or SampleData.PeopleTrack).Cast<SystemRecord>(),
            stub => Assert.Equal(("Vended", "C", true, "{}"), (stub.TypeCode!, stub.ClassCode!, stub.ShortDescription is { Length: > 0 }, RecordValues(stub))));
        Assert.True(records.Single(r => r.Name == SampleData.PeopleTrack).IsArchived);
        Assert.Equal(1, records.Count(r => r.IsArchived));
    }

    [Fact]
    public async Task Nothing_is_added_when_records_exist()
    {
        await _host.ReadAsync(db => TestData.AddSystemAsync(db, "Our own system"));

        Assert.False(await SeedAsync());
        Assert.Equal(1, await _host.ReadAsync(db => db.Records.CountAsync()));
    }

    [Fact]
    public async Task Seeding_again_adds_nothing()
    {
        await SeedAsync();
        var events = await _host.ReadAsync(db => db.AuditEvents.CountAsync());

        Assert.False(await SeedAsync());

        Assert.Equal(events, await _host.ReadAsync(db => db.AuditEvents.CountAsync()));
    }

    [Fact]
    public async Task Knowledge_entries_keep_their_numbers_authors_and_places()
    {
        await SeedAsync();

        var entries = await _host.ReadAsync(db => db.KnowledgeEntries.AsNoTracking().Join(db.Records, k => k.RecordId, r => r.Id, (k, r) => new { k.Number, Record = r.Name, k.CreatedBy, k.CreatedAt }).ToListAsync());
        Assert.Equal(
            [
                (8, "Harbor HR", "Dana Whitfield", Today.AddDays(-334)),
                (12, "Harbor HR", "Dana Whitfield", Today.AddDays(-261)),
                (19, "Harbor HR", "Marcus Lee", Today.AddDays(-178)),
                (24, "Nightly roster sync", "Dana Whitfield", Today.AddDays(-105)),
                (27, "SAML sign-in connector", "Dana Whitfield", Today.AddDays(-62)),
                (31, "Payroll export feed", "Marcus Lee", Today.AddDays(-21)),
            ],
            entries.OrderBy(e => e.Number).Select(e => ((int)e.Number, e.Record, e.CreatedBy, DateOnly.FromDateTime(e.CreatedAt))));
        Assert.Equal(31, await _host.ReadAsync(async db => (await db.Counters.SingleAsync(c => c.Name == KnowledgeEntryService.CounterName)).Value));

        var harbor = await RecordAsync(SampleData.HarborHr);
        var listed = await _host.RunAsync<KnowledgeEntryService, IReadOnlyList<KnowledgeEntryDetails>>(async k => (await k.ListForRecordAsync(harbor.Id, includeComponents: true)).Value!);
        Assert.Equal(["KB-0031", "KB-0027", "KB-0024", "KB-0019", "KB-0012", "KB-0008"], listed.Select(k => k.DisplayNumber));
    }

    [Fact]
    public async Task The_next_knowledge_entry_continues_after_the_seeded_ones()
    {
        await SeedAsync();
        var harbor = await RecordAsync(SampleData.HarborHr);

        var created = await _host.RunAsync<KnowledgeEntryService, OperationResult<KnowledgeEntryDetails>>(k =>
            k.CreateAsync(harbor.Id, new KnowledgeEntryInput { Title = "A new entry", Solution = "<p>Fixed.</p>" }));

        Assert.Equal("KB-0032", created.Value!.DisplayNumber);
    }

    [Fact]
    public async Task Dates_keep_their_distance_from_today()
    {
        await SeedAsync();

        var watches = await _host.ReadAsync(db => db.ExpiryWatches.AsNoTracking().ToListAsync());
        Assert.Equal(Today.AddDays(6), watches.Single(w => w.Name == "keystone-mgmt.corp.riverton.gov").ExpiresOn);
        Assert.Equal(Today.AddDays(12), watches.Single(w => w.Name == "harbor.riverton.gov").ExpiresOn);
        Assert.Equal(Today.AddDays(28), watches.Single(w => w.Name == "svc_harbor_sftp").ExpiresOn);
        Assert.Equal(Today.AddDays(134), watches.Single(w => w.Name == "Northwind API client secret").ExpiresOn);
        Assert.Equal(Today.AddDays(270), watches.Single(w => w.FieldKey == "renewalDate").ExpiresOn);

        var harbor = await RecordAsync(SampleData.HarborHr);
        Assert.Equal((Today.AddDays(-41), "Dana Whitfield", Today.AddDays(49)), (DateOnly.FromDateTime(harbor.LastReviewedAt!.Value), harbor.LastReviewedBy, harbor.NextReviewDue));
        var permit = await RecordAsync(SampleData.PermitPortal);
        Assert.Equal((Today.AddDays(-212), Today.AddDays(-122)), (DateOnly.FromDateTime(permit.LastReviewedAt!.Value), permit.NextReviewDue));
        Assert.True(permit.NextReviewDue < Today, "Permit Portal's review is overdue.");
        Assert.Equal(Today.AddDays(90), (await RecordAsync(SampleData.KeystoneAccess)).NextReviewDue);
        Assert.Equal(2, await _host.ReadAsync(db => db.Reviews.CountAsync()));
    }

    [Fact]
    public async Task The_sample_secret_value_is_encrypted_and_can_be_revealed()
    {
        await SeedAsync();
        var feed = await RecordAsync(SampleData.PayrollExportFeed);

        var stored = await _host.ReadAsync(db => db.SecretValues.AsNoTracking().SingleAsync());
        var revealed = await _host.RunAsync<SecretValueService, OperationResult<RevealedSecret>>(s => s.RevealAsync(feed.Id, "secrets", SampleData.SftpSecretId));

        Assert.Equal((feed.Id, "secrets", SampleData.SftpSecretId, "test"), (stored.RecordId, stored.FieldKey, stored.ItemId, stored.KeyId));
        Assert.DoesNotContain("not-a-real-password", System.Text.Encoding.UTF8.GetString(stored.Ciphertext), StringComparison.Ordinal);
        Assert.Equal(SampleData.SftpSecretValue, revealed.Value!.Value);
        var harborSecrets = (await DetailsAsync(SampleData.HarborHr)).ReadValues["secrets"]!.AsArray();
        Assert.False(harborSecrets.Single()!["hasStoredValue"]!.GetValue<bool>());
        Assert.True((await DetailsAsync(SampleData.PayrollExportFeed)).ReadValues["secrets"]!.AsArray().Single()!["hasStoredValue"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Harbor_hr_has_its_record_only_field_links_and_diagram()
    {
        await SeedAsync();
        var harbor = await DetailsAsync(SampleData.HarborHr);

        var field = harbor.Layout.Sections.SelectMany(s => s.Fields).Single(f => f.Definition.Key == "maintenanceWindow");
        Assert.Equal((FieldSource.Record, "Operations"), (field.Source, harbor.Layout.Sections.Single(s => s.Fields.Contains(field)).Section.Title));
        Assert.Equal("Sundays 02:00–04:00 Central (vendor-managed)", harbor.Document.Values["maintenanceWindow"]!.GetValue<string>());
        Assert.Empty(harbor.MissingRequired);

        var links = await _host.RunAsync<LinkService, IReadOnlyList<RecordLinkView>>(async l => (await l.ListForRecordAsync(harbor.Id)).Value!);
        Assert.Equal(
            [("Depends on", "Riverton ERP", false), ("Integrates with", "Active Directory", false), ("Replaces", "PeopleTrack", true)],
            links.Select(l => (l.Label, l.OtherRecordName, l.OtherRecordIsArchived)));

        var attachment = Assert.Single(await _host.RunAsync<AttachmentService, IReadOnlyList<AttachmentDetails>>(async a => (await a.ListAsync(harbor.Id)).Value!));
        Assert.Equal((SampleData.ArchitectureFileName, "image/png", true), (attachment.FileName, attachment.ContentType, attachment.Inline));
        await using var stored = File.OpenRead(Assert.Single(Directory.GetFiles(_host.AttachmentsPath)));
        Assert.True(FileTypes.Find("png")!.Matches(stored));
    }

    [Fact]
    public async Task Sample_data_is_audited_as_the_application()
    {
        await SeedAsync();

        var events = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().Where(e => e.EntityType != AuditEntityTypes.LookupValue && e.EntityType != AuditEntityTypes.Template && e.EntityType != AuditEntityTypes.TemplateVersion && e.EntityType != AuditEntityTypes.Setting).ToListAsync());

        Assert.All(events, e => Assert.Equal("System", e.UserName));
        Assert.Equal(6, events.Count(e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Create));
        Assert.Equal(4, events.Count(e => e.EntityType == AuditEntityTypes.Component && e.Action == AuditAction.Create));
        Assert.Equal(6, events.Count(e => e.EntityType == AuditEntityTypes.KnowledgeEntry));
        Assert.Equal(2, events.Count(e => e.EntityType == AuditEntityTypes.Review && e.Action == AuditAction.Review));
        Assert.Equal(3, events.Count(e => e.EntityType == AuditEntityTypes.Link));
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.System && e.Action == AuditAction.Archive);
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.SecretValue && e.Action == AuditAction.Create);
        Assert.Single(events, e => e.EntityType == AuditEntityTypes.Attachment && e.Action == AuditAction.Create);
        Assert.DoesNotContain(events, e => e.Changes.Contains("not-a-real-password", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sample_data_another_instance_added_meanwhile_is_not_a_failure()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());

        var added = await _host.RunAsync<SampleDataSeeder, bool>(seeder =>
        {
            seeder.BeforeAdding = () => _host.RunAsync<SampleDataSeeder, bool>(rival => rival.SeedAsync());
            return seeder.SeedAsync();
        });

        Assert.False(added);
        Assert.Equal(1, await _host.ReadAsync(db => db.Records.CountAsync(r => r.Name == SampleData.HarborHr)));
        Assert.Equal(6, await _host.ReadAsync(db => db.KnowledgeEntries.CountAsync()));
    }

    [Fact]
    public async Task Without_the_seeded_templates_sample_data_stops_with_the_reason()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync()));

        Assert.StartsWith("The sample Harbor HR could not be added:", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, await _host.ReadAsync(db => db.Records.CountAsync()));
    }

    private static string RecordValues(RecordEntity record) => RecordDocument.FromJson(record.Document).Values.ToJsonString();
}
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
    [Fact]
    public void Seeders_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>());
    }
```

with:

```csharp
    [Fact]
    public void Seeders_resolve_per_scope()
    {
        using var provider = BuildProvider(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", SecretKeyRing.NewKey()));
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SampleDataSeeder>());
    }
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build tests/Vitals.Data.Tests 2>&1 | grep -E "error" | sort -u | head -3
```

Expected: `error CS0246: The type or namespace name 'SampleDataSeeder' could not be found`.

- [ ] **Step 3: Write the seeder and register it**

Create `src/Vitals.Data/Seeding/SampleDataSeeder.cs`:

```csharp
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;

namespace Vitals.Data.Seeding;

/// <summary>
/// Adds the sample systems of spec 7 (<see cref="SampleData"/>) to an empty database: only when the Records table is
/// empty, in one transaction, acting as the application (<see cref="SystemUser"/> outside a request). Records, links,
/// secret values and the attachment go through their services, so they are validated, projected and audited like any
/// other change. The knowledge entries and the backdated reviews have fixed numbers, dates and authors, so they are
/// inserted directly (still audited), and the knowledge-entry counter is then moved up to the highest seeded number.
/// Needs the reference data (the seeded templates and lookups) and the secret key.
/// </summary>
public sealed class SampleDataSeeder(
    VitalsDbContext db,
    RecordService records,
    LinkService links,
    SecretValueService secrets,
    AttachmentService attachments,
    ReviewScheduleService reviewSchedule,
    TimeProvider clock,
    ILogger<SampleDataSeeder> logger)
{
    /// <summary>The configuration switch (spec 7): true only in appsettings.Development.json.</summary>
    public const string EnabledKey = "Seed:SampleData";

    /// <summary>For tests: runs after the Records table was found empty and before the transaction begins, where another instance can get in.</summary>
    internal Func<Task>? BeforeAdding { get; set; }

    /// <summary>Adds the sample data when the Records table is empty. True when it was added.</summary>
    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Records.AnyAsync(cancellationToken))
        {
            return false;
        }

        var dates = new SampleDates(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        int added;
        try
        {
            if (BeforeAdding is { } beforeAdding)
            {
                await beforeAdding();
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            added = await AddAsync(dates, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateException or DbException or InvalidOperationException)
        {
            // Another instance starting at the same moment may have added it first: that is success. Its Harbor HR makes
            // ours a name conflict (InvalidOperationException from Expect), or a unique index (knowledge-entry numbers,
            // secret values) refuses a duplicate row. Anything else is rethrown.
            db.ChangeTracker.Clear();
            if (!await AddedMeanwhileAsync(ex, cancellationToken))
            {
                throw;
            }

            logger.LogInformation("Another instance added the sample data while this one was starting.");
            return false;
        }

        logger.LogInformation("Added the sample data: {Records} systems and components, led by {System}.", added, SampleData.HarborHr);
        return true;
    }

    /// <summary>
    /// True when records exist now, so another instance added the sample data. If the check itself fails, both errors are
    /// thrown together: the original must not be hidden behind the check's.
    /// </summary>
    private async Task<bool> AddedMeanwhileAsync(Exception original, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Records.AnyAsync(cancellationToken);
        }
        catch (Exception check)
        {
            throw new AggregateException("The sample data could not be added, and checking whether another instance added it failed too.", original, check);
        }
    }

    /// <summary>Adds everything and returns the number of systems and components added.</summary>
    private async Task<int> AddAsync(SampleDates dates, CancellationToken cancellationToken)
    {
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);

        var harbor = await SystemAsync(SampleData.HarborHrInput(dates), ids, cancellationToken);
        var feed = await ComponentAsync(harbor, SampleData.PayrollExportFeedInput(dates), ids, cancellationToken);
        await ComponentAsync(harbor, SampleData.NightlyRosterSyncInput(), ids, cancellationToken);
        await ComponentAsync(harbor, SampleData.SamlSignInConnectorInput(), ids, cancellationToken);
        await SystemAsync(SampleData.PermitPortalInput(), ids, cancellationToken);
        var keystone = await SystemAsync(SampleData.KeystoneAccessInput(), ids, cancellationToken);
        await ComponentAsync(keystone, SampleData.ManagementConsoleInput(dates), ids, cancellationToken);
        foreach (var (name, shortDescription) in SampleData.Stubs)
        {
            await SystemAsync(SampleData.StubInput(name, shortDescription), ids, cancellationToken);
        }

        await AddKnowledgeEntriesAsync(dates, ids, cancellationToken);
        await AddReviewsAsync(dates, ids, cancellationToken);
        foreach (var (from, to, linkType, note) in SampleData.Links)
        {
            Expect(await links.CreateAsync(ids[from], new LinkInput(ids[to], linkType, note), cancellationToken), $"link from {from} to {to}");
        }

        // Retired in 2022: archived after its link to Harbor HR is in place (links to an archived record stay allowed).
        Expect(await records.ArchiveAsync(ids[SampleData.PeopleTrack], RecordKind.System, cancellationToken), SampleData.PeopleTrack);

        Expect(await secrets.SetAsync(feed, "secrets", SampleData.SftpSecretId, SampleData.SftpSecretValue, cancellationToken), "value of svc_harbor_sftp");

        // Last: a file written to disk is not rolled back with the transaction.
        await using var diagram = SampleData.OpenArchitectureDiagram();
        Expect(await attachments.UploadAsync(harbor, SampleData.ArchitectureFileName, diagram, cancellationToken), SampleData.ArchitectureFileName);
        return ids.Count;
    }

    private async Task<Guid> SystemAsync(RecordInput input, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var created = Expect(await records.CreateSystemAsync(input, cancellationToken), input.Name!);
        ids[created.Name] = created.Id;
        return created.Id;
    }

    private async Task<Guid> ComponentAsync(Guid systemId, RecordInput input, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var created = Expect(await records.CreateComponentAsync(systemId, input, cancellationToken), input.Name!);
        ids[created.Name] = created.Id;
        return created.Id;
    }

    /// <summary>Inserted with their own numbers, authors and dates; then the counter continues after the highest one.</summary>
    private async Task AddKnowledgeEntriesAsync(SampleDates dates, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var entries = SampleData.KnowledgeEntries(dates);
        foreach (var (recordName, entry) in entries)
        {
            db.KnowledgeEntries.Add(new KnowledgeEntryEntity
            {
                Number = entry.Number,
                RecordId = ids[recordName],
                Title = entry.Title,
                Symptoms = entry.Symptoms,
                Cause = entry.Cause,
                Solution = entry.Solution,
                Tags = [.. entry.Tags],
                CreatedAt = entry.CreatedAt,
                CreatedBy = entry.Author,
                UpdatedAt = entry.CreatedAt,
                UpdatedBy = entry.Author,
            });
        }

        var highest = entries.Max(e => e.Entry.Number);
        var counter = await db.Counters.SingleOrDefaultAsync(c => c.Name == KnowledgeEntryService.CounterName, cancellationToken);
        if (counter is null)
        {
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = highest });
        }
        else if (counter.Value < highest)
        {
            counter.Value = highest;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Backdated reviews, inserted directly (2b note): the record's LastReviewed* take the review's values and its
    /// NextReviewDue is computed from them, as a review through the API would do.
    /// </summary>
    private async Task AddReviewsAsync(SampleDates dates, Dictionary<string, Guid> ids, CancellationToken cancellationToken)
    {
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        foreach (var (recordName, reviewedBy, reviewedAt, note) in SampleData.Reviews(dates))
        {
            var record = await db.Records.SingleAsync(r => r.Id == ids[recordName], cancellationToken);
            var review = new ReviewEntity { RecordId = record.Id, ReviewedAt = reviewedAt, ReviewedBy = reviewedBy, Note = note };
            record.LastReviewedAt = reviewedAt;
            record.LastReviewedBy = reviewedBy;
            record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
            db.Reviews.Add(review);
            db.Audit.Label(review, AuditAction.Review);
            db.Audit.Label(record, AuditAction.Review);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static T Expect<T>(OperationResult<T> result, string what)
        where T : notnull =>
        result.IsOk
            ? result.Value
            : throw new InvalidOperationException(
                $"The sample {what} could not be added: {result.Message} {string.Join(" ", result.Errors.Select(e => $"{e.Path}: {e.Message}"))}".TrimEnd());
}
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddScoped<ReferenceDataSeeder>();
        return services;
```

with:

```csharp
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test tests/Vitals.Data.Tests --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and `Passed!  - Failed:     0, Passed:   550, Skipped:     0, Total:   550`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Seeding/SampleDataSeeder.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Seeding/SampleDataSeederTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): sample data for an empty development database

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Seeding at startup

Startup runs the reference data after the roles and the sample data after the admin account (spec 3). `Seed:SampleData` is turned on in `appsettings.Development.json` only; turned on anywhere else it still works, with a warning (Decision 11). The API test factory turns both off, so the existing tests are unchanged (Decision 6): without that, every test that switches to the Development environment would add the sample data to a database without templates and fail to start.

**Files:**
- Modify: `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/appsettings.Development.json`
- Modify (tests): `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`
- Create (tests): `tests/Vitals.Api.Tests/SeedingStartupTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/SeedingStartupTests.cs`:

```csharp
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;

public class SeedingStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private WebApplicationFactory<Program> Seeded(bool sampleData) =>
        factory.With((StartupWork.ReferenceDataKey, "true"), (SampleDataSeeder.EnabledKey, sampleData ? "true" : "false"));

    private static async Task<JsonArray> ItemsAsync(ApiSession session, string path) =>
        (await (await session.Client.GetAsync(path)).JsonAsync())["items"]!.AsArray();

    [Fact]
    public async Task Startup_seeds_the_reference_data()
    {
        var admin = await ApiSession.AdminAsync(Seeded(sampleData: false));

        var templates = await (await admin.Client.GetAsync("/api/v1/templates")).JsonArrayAsync();
        var linkTypes = await (await admin.Client.GetAsync("/api/v1/lookups/LinkType")).JsonAsync();
        var settings = await (await admin.Client.GetAsync("/api/v1/settings")).JsonAsync();

        Assert.Equal(
            ["Developed System", "Integration", "Interface", "Scheduled Job", "Vended System"],
            templates.Select(t => t!["name"]!.GetValue<string>()));
        Assert.Equal(Vitals.Data.Seeding.SeededTemplates.VendedSystemId, templates.Single(t => t!["name"]!.GetValue<string>() == "Vended System")!.Id());
        Assert.Equal(
            ["Required by", "Integrated with", "Replaces"],
            linkTypes["values"]!.AsArray().Select(v => v!["inverseLabel"]!.GetValue<string>()));
        Assert.Equal(365, settings["defaultReviewCycleDays"]!.GetValue<int>());
        Assert.DoesNotContain(ReferenceDataSeeder.VersionKey, settings.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await ItemsAsync(admin, "/api/v1/systems"));
    }

    [Fact]
    public async Task Without_the_switch_no_sample_data_is_added()
    {
        using var scope = Seeded(sampleData: false).Services.CreateScope();

        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.CountAsync());
    }

    [Fact]
    public async Task The_sample_systems_can_be_read_through_the_api()
    {
        var admin = await ApiSession.AdminAsync(Seeded(sampleData: true));

        var systems = await ItemsAsync(admin, "/api/v1/systems");
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "Permit Portal", "Riverton ERP"],
            systems.Select(s => s!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));

        var harborId = systems.Single(s => s!["name"]!.GetValue<string>() == SampleData.HarborHr)!.Id();
        var harbor = await (await admin.Client.GetAsync($"/api/v1/systems/{harborId}")).JsonAsync();
        Assert.Equal(["serviceNowCi"], harbor["pinnedFields"]!.AsArray().Select(f => f!.GetValue<string>()));
        Assert.Equal("CI0004127", harbor["values"]!["serviceNowCi"]!["externalId"]!.GetValue<string>());
        Assert.Equal(
            ["Nightly roster sync", "Payroll export feed", "SAML sign-in connector"],
            harbor["components"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));

        var entries = await (await admin.Client.GetAsync($"/api/v1/records/{harborId}/knowledge-entries?includeComponents=true")).JsonArrayAsync();
        Assert.Equal(["KB-0031", "KB-0027", "KB-0024", "KB-0019", "KB-0012", "KB-0008"], entries.Select(e => e!["displayNumber"]!.GetValue<string>()));

        var feedId = harbor["components"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == SampleData.PayrollExportFeed)!.Id();
        var reveal = await admin.Client.PostAsync($"/api/v1/records/{feedId}/secrets/secrets/{SampleData.SftpSecretId}/reveal", null);
        Assert.Equal(HttpStatusCode.OK, reveal.StatusCode);
        Assert.Equal(SampleData.SftpSecretValue, (await reveal.JsonAsync())["value"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_restart_adds_nothing()
    {
        var connectionString = DatabaseSetup.InMemoryConnectionString();
        var first = Seeded(sampleData: true).With(("ConnectionStrings:Vitals", connectionString));
        using var firstScope = first.Services.CreateScope();
        var db = firstScope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        var counts = (await db.Records.CountAsync(), await db.LookupValues.CountAsync(), await db.AuditEvents.CountAsync());

        var second = Seeded(sampleData: true).With(("ConnectionStrings:Vitals", connectionString));
        using var secondScope = second.Services.CreateScope();
        var again = secondScope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal(counts, (await again.Records.CountAsync(), await again.LookupValues.CountAsync(), await again.AuditEvents.CountAsync()));
    }

    [Fact]
    public void Sample_data_outside_development_is_logged_as_a_warning()
    {
        var logs = new LogCollector();

        _ = Seeded(sampleData: true).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs))).Services;

        Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning
            && e.Category == StartupWork.LoggerName
            && e.Message.StartsWith("Seed:SampleData is on outside Development.", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_development_turns_on_the_sample_data()
    {
        var contentRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        IConfiguration Read(params string[] files) =>
            files.Aggregate((IConfigurationBuilder)new ConfigurationBuilder(), (builder, file) => builder.AddJsonFile(Path.Combine(contentRoot, file), optional: false)).Build();

        Assert.False(Read("appsettings.json").GetValue<bool>(SampleDataSeeder.EnabledKey));
        Assert.True(Read("appsettings.json", "appsettings.Development.json").GetValue<bool>(SampleDataSeeder.EnabledKey));
        Assert.True(Read("appsettings.json", "appsettings.Development.json").GetValue(StartupWork.ReferenceDataKey, true));
    }
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build tests/Vitals.Api.Tests 2>&1 | grep -E "error" | sort -u | head -3
```

Expected: `error CS0117: 'StartupWork' does not contain a definition for 'ReferenceDataKey'`.

- [ ] **Step 3: Seed at startup**

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
using Vitals.Data;

namespace Vitals.Api.Hosting;
```

with:

```csharp
using Vitals.Data;
using Vitals.Data.Seeding;

namespace Vitals.Api.Hosting;
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the secret key (created in Development when there is
    /// none), the attachments folder (created and checked), the database (kept alive when in memory, its folder created
    /// when it is a SQLite file), migrations, the roles, the admin account, then a warning about stored secret values
    /// whose key is gone. Reference and sample data (Phase 5) join here later.
    /// </summary>
```

with:

```csharp
    /// <summary>Reference data is seeded unless this is false (the API tests turn it off and add their own).</summary>
    public const string ReferenceDataKey = "Seed:ReferenceData";

    /// <summary>
    /// The startup order of spec 3: the secret key (created in Development when there is none), the attachments folder
    /// (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
    /// secret value, so the key comes first), then a warning about stored secret values whose key is gone.
    /// </summary>
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
        await IdentitySeeding.EnsureRolesAsync(services);
        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }
```

with:

```csharp
        await IdentitySeeding.EnsureRolesAsync(services);
        if (app.Configuration.GetValue(ReferenceDataKey, true))
        {
            await SeedAsync(logger, "reference data", () => services.GetRequiredService<ReferenceDataSeeder>().SeedAsync());
        }

        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
        if (app.Configuration.GetValue<bool>(SampleDataSeeder.EnabledKey))
        {
            if (!app.Environment.IsDevelopment())
            {
                logger.LogWarning(
                    "{Setting} is on outside Development. An empty database gets the sample systems, with a known secret value; turn it off on any server with real data.",
                    SampleDataSeeder.EnabledKey);
            }

            await SeedAsync(logger, "sample data", () => services.GetRequiredService<SampleDataSeeder>().SeedAsync());
        }

        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }

    /// <summary>A seeding step that fails stops startup, logged as Critical: the app must not run on half its reference data.</summary>
    private static async Task SeedAsync<T>(ILogger logger, string what, Func<Task<T>> seed)
    {
        try
        {
            await seed();
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "The {What} could not be seeded, so VITALS cannot start.", what);
            throw;
        }
    }
```

In `src/Vitals.Api/appsettings.Development.json`, replace:

```json
  "Seed": {
    "AdminPassword": "Vitals-Admin-1"
  },
```

with:

```json
  "Seed": {
    "AdminPassword": "Vitals-Admin-1",
    "SampleData": true
  },
```

- [ ] **Step 4: Keep the tests' own reference data**

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
/// deleted with the factory, and a rate limit high enough never to get in a test's way.
/// </summary>
```

with:

```csharp
/// deleted with the factory, and a rate limit high enough never to get in a test's way. Neither reference data nor
/// sample data is seeded, even when a test switches to the Development environment, so tests never depend on their
/// content: they add what they need (<see cref="ReferenceData"/>), and seeding tests turn them on
/// (<c>Seed:ReferenceData</c>, <c>Seed:SampleData</c>).
/// </summary>
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
```

with:

```csharp
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:ReferenceData", "false");
        builder.UseSetting("Seed:SampleData", "false");
```

- [ ] **Step 5: Run the whole suite**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" ; dotnet test Vitals.slnx --no-build 2>&1 | grep -E "Passed!|Failed!"
```

Expected: `0 Warning(s)`, `0 Error(s)`, and all green: Core 429, Data 550, Api 563.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/appsettings.Development.json tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Api.Tests/SeedingStartupTests.cs
git commit -m "feat(api): seed reference data and development sample data at startup

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: README, the build-time check and a live run

The README describes the seeded data and its settings, and its "create a system" script now uses a seeded template: the old script set lookups at version 0 (now a 409) and created "Harbor HR" (now taken in Development). Then two checks the tests can't make: the build that writes the OpenAPI document still runs no startup work (so no seeding and no database), and a real `dotnet run` shows the sample data.

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Update the README**

In `README.md`, replace:

````markdown
The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with an empty database, stop the API and delete the `App_Data` folder.
````

with:

````markdown
The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations, adds the reference data and the sample data (below) and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with a fresh database, stop the API and delete the `App_Data` folder.
````

In `README.md`, replace:

````markdown
## Sign in from a script
````

with:

````markdown
## Reference data and sample data

Every database gets the reference data when the API starts, in every environment: the system types (Vended, Developed), the system classes A to D with their review cycles (90, 180, 365 and 365 days), the environments (Development, Integration, Production), the link types (depends on, integrates with, replaced by), the default settings, and five templates: Vended System, Developed System, Interface, Integration and Scheduled Job. The setting `Seed:ReferenceDataVersion` in the `AppSettings` table records which version of the reference data the database has, and each version is added only once. Lookup values, settings and templates that an administrator deletes, renames or changes afterwards stay that way; a later release that adds reference data adds only its new items.

In Development (`Seed:SampleData` is `true` in `appsettings.Development.json`, and nowhere else), an empty database also gets the sample systems of the design samples: Harbor HR with its three components, six knowledge entries, certificates and secrets, a field added to it only and an architecture diagram; Permit Portal, whose review is overdue; Keystone Access, whose management console's certificate expires within a week; and Riverton ERP, Active Directory and PeopleTrack (archived), which Harbor HR's links point at. Dates are counted from the day the sample data is added, so on that day the certificate is about to expire and the review is overdue. The secret svc_harbor_sftp on the Payroll export feed has a stored value, `not-a-real-password (VITALS sample data)`. Sample data is added only when there are no systems at all, so it never mixes with your own. To see it on a development database you already have, stop the API and delete the `App_Data` folder.

## Sign in from a script
````

In `README.md`, replace:

````markdown
## Create a system from a script

The lookups and templates a system needs are not seeded yet (that arrives with the sample data), so on an empty database an administrator adds them first. After signing in as above (`token` reads the antiforgery token from the cookie jar, and the script uses `jq`; install it if it isn't available: macOS 15 and later include it, and on Windows use `winget install jqlang.jq` or `choco install jq`):

```bash
B=https://localhost:7180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

send -X PUT $B/lookups/SystemType -d '{"expectedVersion":0,"values":[{"code":"Vended","label":"Vended","sortOrder":10,"isActive":true,"reviewCycleDays":null,"inverseLabel":null}]}'
send -X PUT $B/lookups/SystemClass -d '{"expectedVersion":0,"values":[{"code":"A","label":"A","sortOrder":10,"isActive":true,"reviewCycleDays":90,"inverseLabel":null}]}'
TEMPLATE=$(send $B/templates -d '{"name":"Vended System","appliesTo":"system","sections":[],"fields":[]}' | jq -r .id)
send $B/systems -d "{\"name\":\"Harbor HR\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\"}"
```
````

with:

````markdown
## Create a system from a script

After signing in as above, create a system with one of the seeded templates (`token` reads the antiforgery token from the cookie jar, and the script uses `jq`; install it if it isn't available: macOS 15 and later include it, and on Windows use `winget install jqlang.jq` or `choco install jq`):

```bash
B=https://localhost:7180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

TEMPLATE=$(curl -sk -b jar $B/templates | jq -r '.[] | select(.name=="Vended System") | .id')
send $B/systems -d "{\"name\":\"Fleetwise Maintenance\",\"typeCode\":\"Vended\",\"classCode\":\"C\",\"templateId\":\"$TEMPLATE\"}"
```
````

In `README.md`, replace:

````markdown
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
````

with:

````markdown
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
| `Seed:ReferenceData` | `true` | Adds the reference data versions the database does not have yet. Only the API tests turn it off. |
| `Seed:SampleData` | `false` (Development: `true`) | Adds the sample systems when the database has no systems. Never turn it on in production. |
````

- [ ] **Step 2: The build still does no startup work**

The build runs `Program.cs` to write the OpenAPI document. Seeding lives inside `InitializeVitalsAsync`, which that run skips; a run that did not skip it would create `src/Vitals.Api/App_Data` (the database and the attachments folder). Your development database is moved aside for the check and put back afterwards. This phase adds no endpoint, so the document must equal `main`'s, built in a temporary worktree:

```bash
mv src/Vitals.Api/App_Data /tmp/vitals-app-data-aside 2>/dev/null
dotnet build src/Vitals.Api --no-incremental 2>&1 | grep -E "Warn|Error\("
test -e src/Vitals.Api/App_Data && echo "startup work ran during the build" || echo "no App_Data: the build did no startup work"
test -e /tmp/vitals-app-data-aside && mv /tmp/vitals-app-data-aside src/Vitals.Api/App_Data
git worktree add --detach /tmp/vitals-main main > /dev/null 2>&1
(cd /tmp/vitals-main && dotnet build src/Vitals.Api 2>&1 | grep -E "Error\(")
cmp artifacts/openapi/Vitals.Api.json /tmp/vitals-main/artifacts/openapi/Vitals.Api.json && echo "OpenAPI document unchanged"
git worktree remove --force /tmp/vitals-main
```

Expected: `0 Warning(s)`, `0 Error(s)`, `no App_Data: the build did no startup work`, `0 Error(s)` for `main`, and `OpenAPI document unchanged`.

- [ ] **Step 3: A live run with the sample data**

Start the API in Development on a fresh scratch database and attachments folder in `/tmp`, so your own development database is left alone. The secret key comes from environment variables, so the run neither reads nor writes your user-secrets; the http profile needs no certificate. (Like any `dotnet run` of the API, it uses the data-protection keys in `~/.aspnet`.) Nothing else may be listening on port 5180:

```bash
lsof -nP -iTCP:5180 -sTCP:LISTEN && echo "something is already on port 5180: stop it first"
rm -f /tmp/vitals-smoke.db*; rm -rf /tmp/vitals-smoke-files
export ConnectionStrings__Vitals="Data Source=/tmp/vitals-smoke.db" Storage__AttachmentsPath=/tmp/vitals-smoke-files
export Secrets__ActiveKeyId=smoke Secrets__Keys__smoke=$(openssl rand -base64 32)
dotnet run --project src/Vitals.Api --launch-profile http > /tmp/vitals-api.log 2>&1 &
echo $! > /tmp/vitals-api.pid
for i in $(seq 1 90); do curl -s -o /dev/null http://localhost:5180/api/v1/health && break; sleep 1; done

B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals.jar; }
send() { curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar $B/auth/antiforgery
send $B/auth/login -d '{"userName":"admin","password":"Vitals-Admin-1"}' | jq -c '{userName, roles}'
curl -s -b /tmp/vitals.jar "$B/systems" | jq -r '.items[] | "\(.name) | \(.typeCode) | \(.classCode) | next review \(.nextReviewDue)"'
HARBOR=$(curl -s -b /tmp/vitals.jar "$B/systems" | jq -r '.items[] | select(.name=="Harbor HR") | .id')
curl -s -b /tmp/vitals.jar "$B/systems/$HARBOR" | jq -c '{name, templateName, pinnedFields, components: [.components[].name], expiring: [.expiring[] | "\(.name) \(.expiresOn)"], maintenanceWindow: .values.maintenanceWindow}'
curl -s -b /tmp/vitals.jar "$B/records/$HARBOR/knowledge-entries?includeComponents=true" | jq -r '.[] | "\(.displayNumber) \(.title) (\(.recordName))"'
FEED=$(curl -s -b /tmp/vitals.jar "$B/systems/$HARBOR" | jq -r '.components[] | select(.name=="Payroll export feed") | .id')
SECRET=$(curl -s -b /tmp/vitals.jar "$B/components/$FEED" | jq -r '.values.secrets[0].id')
curl -s -b /tmp/vitals.jar "$B/components/$FEED" | jq -c '.values.secrets[0] | {name, hasStoredValue}'
send -X POST "$B/records/$FEED/secrets/secrets/$SECRET/reveal" | jq -c .
curl -s -b /tmp/vitals.jar "$B/records/$HARBOR/attachments" | jq -c '.[] | {fileName, contentType, sizeBytes}'
grep -E "Reference data|sample data|administrator account" /tmp/vitals-api.log
```

Expected (verified on 2026-10-04; the dates move with the day you run it, keeping their distance from today):

```
{"userName":"admin","roles":["Reader","Editor","Administrator"]}
Active Directory | Vended | C | next review 2027-10-04
Harbor HR | Vended | A | next review 2026-11-22
Keystone Access | Vended | A | next review 2027-01-02
Permit Portal | Developed | A | next review 2026-06-04
Riverton ERP | Vended | C | next review 2027-10-04
{"name":"Harbor HR","templateName":"Vended System","pinnedFields":["serviceNowCi"],"components":["Nightly roster sync","Payroll export feed","SAML sign-in connector"],"expiring":["harbor.riverton.gov 2026-10-16","svc_harbor_sftp 2026-11-01","Northwind API client secret 2027-02-15","Renewal date 2027-07-01"],"maintenanceWindow":"Sundays 02:00–04:00 Central (vendor-managed)"}
KB-0031 Payroll export fails with SFTP timeout (Payroll export feed)
KB-0027 Users stuck in a “Session expired” loop after sign-in (SAML sign-in connector)
KB-0024 Timecards missing for new hires (Nightly roster sync)
KB-0019 Benefits page loads blank in Edge (Harbor HR)
KB-0012 Pay stubs show the prior period (Harbor HR)
KB-0008 Open enrollment cutover checklist (Harbor HR)
{"name":"svc_harbor_sftp","hasStoredValue":true}
{"value":"not-a-real-password (VITALS sample data)"}
{"fileName":"harbor-architecture.png","contentType":"image/png","sizeBytes":2039}
      Reference data is at version 1. Added lookup values: 12, settings: 2, counters: 1, templates: 5.
      Created the administrator account 'admin'.
      Added the sample data: 10 systems and components, led by Harbor HR.
```

Permit Portal's next review is 122 days ago (overdue); Keystone Access, never reviewed, is due 90 days after the sample data was added. Then run the README's "Sign in from a script", "Create a system from a script" and "Secrets and the audit log" scripts against this API (with `http://localhost:5180` in place of `https://localhost:7180` and `curl -s` in place of `curl -sk`): Fleetwise Maintenance is created with the Vended System template, and the secret is stored and revealed.

Stop the API (only the processes this run started) and remove the run's files:

```bash
kill $(pgrep -P $(cat /tmp/vitals-api.pid)) $(cat /tmp/vitals-api.pid)
unset ConnectionStrings__Vitals Storage__AttachmentsPath Secrets__ActiveKeyId Secrets__Keys__smoke
rm -rf /tmp/vitals-smoke.db* /tmp/vitals-smoke-files /tmp/vitals.jar /tmp/vitals-api.log /tmp/vitals-api.pid jar
```

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: README covers reference data and sample data

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 5a exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 429 Core, 550 Data and 563 Api tests.
- No schema change in this phase: no new migration, and the OpenAPI document is unchanged.
- **Reference data:** every start applies the reference-data versions the database has not recorded in `Seed:ReferenceDataVersion`, in one transaction each, adding only missing items: 12 lookup values (with "Required by", "Integrated with" and "Replaces"), the two default settings, the `KnowledgeEntry` counter and the five templates with fixed ids, each with a Certificates and secrets section. Deleted or renamed items never come back; a new version adds only its own; an unreadable version stops startup; a rival instance is not a failure; everything is audited as System. `Seed:ReferenceData=false` turns it off (the API tests only).
- **Sample data:** with `Seed:SampleData=true` (Development only) and no records, one transaction adds Harbor HR (three components, six knowledge entries placed as in spec 7, the TLS certificate and Northwind API secret, svc_harbor_sftp with a fake stored value, the record-only maintenance window, the architecture PNG), Permit Portal (122 days overdue), Keystone Access with its Management console (certificate expiring in 6 days), and Riverton ERP, Active Directory and PeopleTrack (archived) with the three links. Dates keep their distance from today; the counter continues at KB-0032.
- **Startup:** reference data after the roles, sample data after the admin account; a seeding failure is logged as Critical and stops startup; the build-time document run seeds nothing.
- A real `dotnet run` on a fresh development database lists the sample systems, reads Harbor HR with its six knowledge entries, and reveals the sample secret (Task 6).
- [ ] **Still open from Phase 3a:** the first run on a Windows development machine against a real SQL Server, as described in the Phase 3a exit criteria. It now also seeds the reference data on SQL Server for the first time.

## Next: Phase 5b (the Angular scaffold)

Phase 5b (`docs/superpowers/plans/2026-10-04-foundation-phase-5b-client.md`) should know the following.

- **Startup:** `StartupWork.InitializeVitalsAsync` is complete in spec 3's order. SpaProxy is not startup work: it is a hosting startup turned on by the launch profile, and it must be kept out of the build-time document run and the tests.
- **Test factory:** `VitalsApiFactory` already turns seeding off with `UseSetting`; add further host-level switches the same way (they reach the host as command-line arguments, before `WebApplication.CreateBuilder` runs).
- **Development data:** a fresh `dotnet run` has the sample systems and the `admin` account, so the client's sign-in and shell can be tried at once; `dotnet run` in the smoke tests should keep supplying the secret key through environment variables.
- **README:** its scripts and URLs still assume `https://localhost:7180` as the default; Phase 5b changes the default launch profile.
- **Publishing:** keep `appsettings.Development.json` (the development admin password, `Seed:SampleData`) out of the published output (Decision 11).

**Left open by this phase:** none beyond the earlier phases' lists (Phase 4b "Next").

## Status at merge (recorded after execution)

- **Delivery:** Tasks 1–3 were merged early as PR #8. Tasks 4–6 and the review fixes are on `feature/foundation-phase-5a-startup`.
- **Final counts:** Core 429, Data 565, Api 566, with 0 warnings.
- **Divergence in Task 6:** the build check could not move `App_Data` aside, because the developer's real database lives there. Instead, every file's time and size was compared before and after the build and the live run, and none changed.
- **Changes after review:**
  - **Rollback tests:** a failure part-way through either seeder now has a test that it leaves nothing behind. Both tests fail without the transactions.
  - **Seeded templates** are read back with unknown properties refused, so a misspelt flag fails a test.
  - **Second attempt:** either seeder retries once, in a new transaction, when its failure wasn't caused by another instance. This covers a SQL Server deadlock victim and an administrator's lookup edit during a rolling deploy.
  - **Stored version:** a negative stored version stops startup, and the echoed value is shortened and cleaned. A version newer than the code logs a warning, and a test checks the versions are numbered 1..n.
  - **Sample data outside Development** needs `Seed:SampleDataOutsideDevelopment=true` as well (this replaces Decision 11's warning alone).
  - **Startup failure in Development** says how to start again, and a skipped sample seed logs a Debug line.
  - **Setting keys** are matched with ordinal comparison.
  - **Sample domains** are `riverton.example`, never `riverton.gov`, and a test scans the sample data for real top-level domains.
- **Michael confirmed Decision 4:** the system templates keep support contacts required.
- **Still open:**
  - **First run on Windows:** the first SQL Server run.
  - **Phase 5b Task 9:** keeps `appsettings.Development.json` out of published output. It must land before any server install. A server must never run in the Development environment.
