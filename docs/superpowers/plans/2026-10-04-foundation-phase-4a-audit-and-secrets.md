# VITALS Foundation, Phase 4a: the audit log and secret values. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Record every change in an audit log, and store the values of secrets encrypted, so that:
- every change to records, templates, knowledge entries, reviews, links, attachments, secret values, lookups, settings, users and role assignments writes an audit event in the same transaction as the change, with the old and new value of each property (for a record's document, the field keys that changed), never a password hash or a secret
- archiving, restoring, reviewing, upgrading a template and resetting a password are recorded as themselves, and every reveal of a secret value is recorded with who, when, the record and the secret
- `GET records/{id}/audit` shows a record's history to every reader, and `GET audit` shows the whole log, filtered, to administrators
- secret values are encrypted with AES-256-GCM under a key id from configuration, so keys can be rotated
- editors and administrators set, clear and reveal them through `PUT/DELETE records/{id}/secrets/{fieldKey}/{valueId}` and `POST …/reveal`; record reads only say `hasStoredValue`
- a value goes when its secret leaves the record, follows its secret when a template upgrade renames the field, and never appears in record reads, the index tables, logs or the audit log
- the API refuses to start without a valid secret key outside Development, and Development creates one in user-secrets on its first run

**Architecture:**
- **Schema.** Two new tables, `SecretValues` and `AuditEvents`, in one new migration `SecretsAndAudit` for each provider (Task 1). `AuditEvents.EntityId` is a sized string, because settings have string keys and template versions composite ones. The audit table has no foreign keys: history outlives what it describes.
- **Audit.** An EF Core `SaveChangesInterceptor` (`AuditInterceptor`, added to every context by `AddVitalsData`) turns the change tracker's entries into `AuditEventEntity` rows just before they are saved, so a change and its event commit together (Task 2). A service that performs a domain action labels the entities it changes (`db.Audit.Label(entity, AuditAction.Archive)`), and the interceptor records their changes under that action (Task 3). A reveal changes no entity, so the secret service adds its event itself.
- **Secrets.** Core finds where a document holds secrets (`SecretSlots`: secret fields and lists of secrets, template or record-only; Task 4). `SecretKeyRing` reads and checks the keys and `SecretProtector` encrypts with them (Task 5). `SecretValueService` sets, clears and reveals values of secrets that are in the saved document (Task 6). `RecordService` computes `hasStoredValue` for the read model, deletes values whose secrets leave the document, and moves values when an upgrade renames a field (Task 7). The API resolves the key at startup, before migrations (Task 8), and maps the endpoints (Task 9).
- **Reading the log.** `AuditService` pages and filters events, newest first, and two endpoints expose it (Task 10). User administration labels password resets (Task 11).

**Tech Stack:** unchanged from Phase 3b:
- .NET 10 (SDK 10.0.401 at `~/.dotnet`), ASP.NET Core minimal APIs, `Microsoft.AspNetCore.OpenApi` 10.0.12
- EF Core 10.0.12 (SQLite in tests), `dotnet-ef` 10.0.12 as the local tool
- `System.Security.Cryptography.AesGcm` for encryption, `Microsoft.Extensions.Configuration.UserSecrets` (part of ASP.NET Core) for the development key
- xUnit 2.9.3, `Microsoft.AspNetCore.Mvc.Testing` 10.0.12. `Vitals.Api.Tests` gains a reference to `Microsoft.Extensions.TimeProvider.Testing` (already in `Directory.Packages.props`). No new packages.
- The smoke test uses `curl`, `jq` and `openssl` (all ship with macOS).

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 3, 4.4 (secret notes), 4.7, 4.8, 5, 8, 10 and 11. **Design log:** `docs/design-log.md`. **Previous plans (binding notes, mapped to tasks below):**
- `docs/superpowers/plans/2026-10-03-foundation-phase-2a-schema.md`: "Added after the schema review"
- `docs/superpowers/plans/2026-10-03-foundation-phase-2b-services.md`: "Notes for later phases"
- `docs/superpowers/plans/2026-10-04-foundation-phase-3a-host-auth.md`: "Later phases", "More notes for Phase 3b"
- `docs/superpowers/plans/2026-10-04-foundation-phase-3b-endpoints.md`: "Next: Phase 4", "Notes for Phase 4 and Phase 5"

**Out of scope:**
- Phase 4b (`docs/superpowers/plans/2026-10-04-foundation-phase-4b-attachments.md`): attachment upload, storage, download and delete, and the attachment body limit. This phase already audits the `Attachments` table, so uploads and deletes are recorded as soon as 4b writes them.
- Phase 5: reference-data and sample-data seeding (sample secret values included), the Angular scaffold and its generated client
- Later sub-projects: the audit history view (6), search, exports, the dashboard and reminders

---

## Binding notes handled here

| Note (source) | Where |
|---|---|
| `AuditEvents.EntityId` is a sized string, not a Guid: `AppSettings` has a string key and `TemplateVersions` a composite one (2a; 3b "Next") | Task 1: `ColumnLengths.AuditEntityId` (200, the longest setting key); composite keys are joined with `/` (Decision 3) |
| Recomputes load and save entities (no `ExecuteUpdate`), so the interceptor sees them (2b; spec 4.8) | Task 3: `Review_dates_moved_by_a_class_change_are_audited_on_each_component` |
| Write the explicit events `Review`, `Archive`, `Restore` and `UpgradeTemplate` in `ReviewService.AddAsync`, `ArchiveAsync`, `RestoreAsync` and `UpgradeTemplateAsync`; the endpoints need no change (2b; 3b) | Task 3, as labels on the changes those methods make (Decision 1) |
| Re-key `SecretValues` at the marked hook in `RecordService.UpgradeTemplateAsync` with `UpgradeResult.RenamedKeys` (2b; spec 4.3) | Task 7: `RekeySecretsAsync` replaces the hook comment, in the same `SaveChanges` |
| Delete the `SecretValues` rows of secrets that disappear from a document in `StoreDocumentAsync`, audited as Delete (2b; spec 4.4) | Task 7 |
| The secret endpoints refuse archived records and touch neither `Records.UpdatedAt`, `ArchiveBatchId` nor the stamp (2b; 3b) | Tasks 6 and 9: set and clear answer 409 on an archived record; `Values_never_touch_the_record`, and the API test that reads the stamp back |
| `hasStoredValue` in the read model, never in a saved document; a client's copy is ignored (2b; 3b; spec 4.4) | Task 4 (`SecretSlots.WithStoredState`; the secret type already drops it on save), Task 7 (`RecordDetails.ReadValues`), Task 9 (`RecordResponse.Values`) |
| The secret key is resolved at startup before migrations, inside the `BuildTimeDocument` guard (3a; 3b) | Task 8: `SecretKeySetup.Resolve` is the first thing `InitializeVitalsAsync` does, and Program.cs only calls that when the build is not generating the OpenAPI document |
| Development generates a key into user-secrets and logs that it did; Testing uses an in-memory key and never touches user-secrets; a missing key outside Development fails startup with a clear message (spec 3, 4.7, 10) | Task 8 (Decision 14); `VitalsApiFactory` supplies a fixed in-memory key |
| Audit `Create`/`Update` of users and role assignments, never password hashes (3a; 3b) | Task 2 (the `User` and `UserRole` rules), Task 11 |
| An administrator can take over an account by resetting its password: audit must record every reset (design log, Phase 3a) | Task 11: every reset is an event with the action `PasswordReset` (Decision 2) |
| Edits to users are last-write-wins (design log, Phase 3a) | Unchanged, but each update is now an audit event with its old and new values (Task 11) |
| An attacker can keep a single administrator locked out (design log, Phase 3a) | Still accepted (keep two active administrators), but every lockout is now an event by "System" with the new `lockoutEnd` (Task 11) |
| Audit lookups and settings (their versions are in `Counters`) and template versions (3b) | Task 2: `LookupValue`, `Setting` and `TemplateVersion` events; `Counters` are not audited |
| Secret endpoints in their own file; `CanEdit` for all three, so Readers cannot reveal (3a table; 3b) | Task 9: `SecretEndpoints.cs` |
| `GET records/{id}/audit` is `CanRead`; `GET audit` is `CanAdminister` (3a table; 3b) | Task 10 |
| OpenAPI convention: success type and status, `ProducesValidationProblem`, `ProducesProblem(404/409)`, `DocumentProblems`, `ConflictProblem`; extend `BuildTimeDocumentTests` (3a; 3b) | Tasks 9 and 10 |
| Keep the `EndpointProtectionTests` policy table current: it fails for any unlisted endpoint (3b "Notes for Phase 4") | Tasks 9 and 10 add their rows |
| Map service results with `ApiResults` (3b) | Tasks 9 and 10 |
| Antiforgery is checked before the body is read (3b) | Task 9 tests the token on reveal; set and clear go through the same middleware |
| A secret value for an id not in the saved document is 404 (spec 4.7, 10) | Tasks 6 and 9 |
| Values are never returned by record endpoints, never indexed, never written to logs (spec 4.7) | Task 9: `The_value_never_appears_in_record_reads_or_in_the_logs` reads every log category at Trace |
| The attachment endpoints, their body limit and storage (2b; 3a; 3b) | Phase 4b |
| Persist data protection keys, forwarded headers, security headers (2a; 3a; 3b deployment notes) | Not in this phase; carried forward in "Next" |
| The first SQL Server run on a Windows machine (2a; 3a; 3b) | Still open; carried in the exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

**Audit**
1. **One interceptor, and labels for domain actions.** Every audited change is captured by `AuditInterceptor`, one event per changed entity per save. A domain action does not write a second event: the service labels the entities it changes (`db.Audit.Label(entity, action)`), and their events carry that action instead of Create, Update or Delete. Archive and restore label every record they change (the components of a system too); a review labels the new review and the record's new review dates; an upgrade labels the record and any secret value it moves; archiving a template labels the template. Only a reveal, which changes nothing, adds its event itself.
2. **A `PasswordReset` action**, beyond the spec's list. A reset is the step that lets an administrator take over an account, so it must be easy to find (`GET audit?action=passwordReset`) rather than hidden among updates.
3. **Event fields.** `EntityType` is one of System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User and UserRole (`AuditEntityTypes`). `EntityId` is the key as text: a Guid in its lower-case form, a setting's key, or a composite key joined with `/` (`{templateId}/{version}`, `{userId}/{roleId}`). `RecordId` is the record a child belongs to (a link's From record), and null for templates, lookups, settings and users. `UserId` is null when VITALS acts on its own (startup, sign-in lockouts), with `UserName` "System".
4. **`Changes` holds old and new values per property.**
   - Something created has only `new` values (nulls left out); something deleted has only `old` ones; an update lists only the properties that changed.
   - Left out: bookkeeping the event already says (`CreatedAt/By`, `UpdatedAt/By`) or that changes on every save (`ConcurrencyStamp`), and storage details (a secret's key id, nonce and tag; Identity's normalized names, security stamp and failed-sign-in count).
   - Redacted: a password hash or a secret's ciphertext appears only as `{ "redacted": true }`, under `password` or `value`.
   - A record's `Document` becomes the field keys whose values changed, each with its old and new value, plus `extraSections` and `extraFields` when they changed.
   - An update that changes only left-out properties writes no event. Signing out and failed sign-ins write nothing; a lockout does.
   - A test lists, for every audited entity, the properties that are recorded. A new property fails it until someone decides whether its value may be recorded, must be redacted, or is left out.
5. **What is not audited:** the projections (`ExpiryWatches`, `FieldIndex`), `Counters`, `UserPreferences`, `AuditEvents` themselves, and Identity's roles, claims, logins and tokens (local accounts use none of the last three). A test fails when an entity type is added that is neither audited nor on that list.
6. **No retention, no foreign keys.** Events are kept for good for now, and the table has no foreign keys, so a deleted knowledge entry or link keeps its history. The log is read newest first by `At`. `Id` breaks ties between events of one save, so their order is stable but arbitrary (and differs between SQLite and SQL Server); no test depends on it.
7. **A failed save that is retried is audited once.** The interceptor drops the events it added for the failed attempt before it captures again (the knowledge-entry numbering retries in the same context).
8. **A link is in its From record's history only.** `RecordId` is one column; the To record's history does not show the link. Known gap, for the history view (sub-project 6) to decide.
9. **Who reads what.** A record's history is open to every reader and includes user names and secret names, never values. A system's history holds the system's own events, not its components': each component has its own. The whole log is for administrators. Filters on names (`entityType`, `action`) ignore case and refuse unknown names with a 400; paging is the usual `page` and `pageSize` (1 to 200, default 25).

**Secrets**
10. **Where secrets are.** `SecretSlots` (Core) finds secret values: fields of type `secret` and items of lists of `secret`, whether the field comes from the template or is the record's own. A slot is the field key and the value's `id`. Field keys are compared exactly.
11. **`hasStoredValue` lives in `RecordDetails.ReadValues`**, a copy of the document's values in which every secret value carries `hasStoredValue` (true or false). `RecordDetails.Document` stays the stored document, so a client that saves what it read changes nothing, and the secret type drops a client's `hasStoredValue` anyway.
12. **Encryption.** AES-256-GCM with a new random 12-byte nonce per value and a 16-byte tag, kept in their own columns with the key id. The record id and the secret's id are authenticated with the value (the associated data), so a value only decrypts for the secret it was written for. The field key is not, because an upgrade can rename the field.
13. **Keys.** `Secrets:Keys:{keyId}` (32 bytes, base64) and `Secrets:ActiveKeyId`. A key id is up to 64 letters, digits, dots, dashes and underscores; ids ignore case, as configuration keys do. A blank key is ignored, so an environment variable can switch an old key off. Rotation: add a key and make it the active one; values written with other configured keys stay readable. Startup warns about stored values whose key is no longer configured, and revealing such a value is a 409 that tells the user to ask an administrator (the reason, naming the key id, goes to the log). Re-encrypting old values with the new key is left open.
14. **The key at startup**, before migrations.
    - In Development, when no secret key setting exists at all, a key `dev-yyyyMMdd` is created in this project's user-secrets (`UserSecretsId` added to `Vitals.Api.csproj`) and used at once. The log names the key id and the file, never the key.
    - The file is replaced in one step. It is the owner's only from the moment it exists (0600 on Linux and macOS; a folder created for it is 0700). A second VITALS process starting at the same moment waits for the first and takes its key.
    - A partly configured key is never completed by generating one.
    - Everywhere else, Testing included, a missing or malformed key is logged as Critical and stops startup with a message that names the setting to fix. The API tests set a fixed key in `VitalsApiFactory`.
15. **Values** are 1 to 10,000 characters, stored exactly as sent (not trimmed). An empty value is a 400: clearing is a DELETE.
16. **Endpoints.** `PUT records/{recordId}/secrets/{fieldKey}/{valueId}` with `{ "value": … }` answers 204; `DELETE` answers 204 whether or not a value was stored; `POST …/reveal` answers 200 with `{ "value": … }` and `Cache-Control: no-store`. All three need `CanEdit`. Set and clear refuse archived records (409); reveal works on them, because reading a retired system's credentials can matter. An unknown record, a secret not in the saved document, and a reveal with no stored value are 404s with their own titles.
17. **A reveal is audited before it answers.** Its event is saved first; if that save fails, no value is returned. Setting and clearing are Create, Update and Delete events of the `SecretValue`, without the value.
18. **A value never outlives its secret.** If a record is saved without the secret (or upgraded, renaming its field) while a value is being set, the set notices after it saves, deletes the value again and answers 404. Any value whose secret is not in the document is also deleted by the record's next save.
19. **Concurrent sets.** Two sets of the same secret at the same moment: the second retries once and replaces the first. A set that collides with a clear stores its value.

**Tests**
20. Data tests that check audit events use `RecordTestBase.Context()`, a context with the interceptor, acting as the test user at the fake clock's time. API tests read the audit log through the API.

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-4`.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- One schema change, the new migration `SecretsAndAudit` (Task 1), made with `dotnet tool run dotnet-ef`. Never edit `Initial`, `ArchiveBatch` or `Identity`.
- Namespaces: `Vitals.Data.Audit`, `Vitals.Data.Secrets`, `Vitals.Core.Records`; API code in `Vitals.Api.Endpoints`, `Vitals.Api.Contracts`, `Vitals.Api.Hosting`; tests in `Vitals.Data.Tests.Audit`, `Vitals.Data.Tests.Secrets`, `Vitals.Api.Tests`.
- Expected test counts per project. At the start: `Vitals.Core.Tests` 423, `Vitals.Data.Tests` 299, `Vitals.Api.Tests` 455.
- When a step says "replace", the text to find occurs exactly once in the file.

## File map (created or changed in this phase)

```
README.md                                                         secret keys, secret values and the audit log
src/Vitals.Core/Records/SecretSlots.cs                            where a document holds secrets; hasStoredValue for reads
src/Vitals.Core/Fields/Types/ListFieldType.cs                     + ItemTypeOf
src/Vitals.Data/Entities/SecretAndAuditEntities.cs                SecretValueEntity, AuditAction, AuditEventEntity
src/Vitals.Data/Entities/ColumnLengths.cs                         + SecretKeyId, AuditEntityType, AuditEntityId
src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs    the two tables
src/Vitals.Data/VitalsDbContext.cs                                + SecretValues, AuditEvents, Audit (labels)
src/Vitals.Data/ServiceCollectionExtensions.cs                    + the interceptor, the key ring, the new services
src/Vitals.Data/Audit/AuditInterceptor.cs                         SaveChanges interceptor
src/Vitals.Data/Audit/AuditCapture.cs                             change tracker entries to events (rules per entity)
src/Vitals.Data/Audit/AuditLabels.cs                              domain-action labels for the next save
src/Vitals.Data/Audit/AuditEntityTypes.cs                         entity type names
src/Vitals.Data/Audit/DocumentDiff.cs                             changed field keys of a record document
src/Vitals.Data/Audit/AuditService.cs                             a record's history and the filtered log
src/Vitals.Data/Secrets/SecretKeyRing.cs                          keys from configuration
src/Vitals.Data/Secrets/SecretProtector.cs                        AES-256-GCM
src/Vitals.Data/Secrets/SecretValueService.cs                     set, clear, reveal; keys in use that are gone
src/Vitals.Data/Records/RecordModels.cs                           + RecordDetails.ReadValues
src/Vitals.Data/Records/RecordService.cs, .Details.cs, .Upgrade.cs, .Archive.cs   values follow secrets; labels
src/Vitals.Data/Reviews/ReviewService.cs, Templates/TemplateService.cs            labels
src/Vitals.Data.Sqlite/Migrations/*_SecretsAndAudit.*, src/Vitals.Data.SqlServer/Migrations/*_SecretsAndAudit.*   (generated)
src/Vitals.Api/Vitals.Api.csproj                                  + UserSecretsId
src/Vitals.Api/Hosting/SecretKeySetup.cs                          the key at startup; Development's key in user-secrets
src/Vitals.Api/Hosting/StartupWork.cs                             key first, warning after migrations
src/Vitals.Api/Contracts/SecretContracts.cs, AuditContracts.cs    request and response shapes
src/Vitals.Api/Contracts/RecordContracts.cs                       values with hasStoredValue
src/Vitals.Api/Endpoints/SecretEndpoints.cs, AuditEndpoints.cs    the endpoints
src/Vitals.Api/Program.cs                                         + MapSecretEndpoints, MapAuditEndpoints
src/Vitals.Api/Users/UserAdministration.cs                        password resets labelled
tests/Vitals.Core.Tests/Records/SecretSlotsTests.cs
tests/Vitals.Data.Tests/Support/RecordTestBase.cs                 + Context(), AuditEventsAsync()
tests/Vitals.Data.Tests/{Model/SecretAndAuditModelTests,Audit/AuditInterceptorTests,Audit/DomainActionAuditTests,Audit/AuditServiceTests}.cs
tests/Vitals.Data.Tests/{Secrets/SecretKeyRingTests,Secrets/SecretProtectorTests,Secrets/SecretValueServiceTests,Records/RecordServiceSecretTests}.cs
tests/Vitals.Data.Tests/Migrations/MigrationTests.cs, Wiring/DomainServiceRegistrationTests.cs
tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs                + the in-memory secret key
tests/Vitals.Api.Tests/{SecretKeyStartupTests,SecretEndpointsTests,AuditEndpointsTests,UserAuditTests}.cs
tests/Vitals.Api.Tests/EndpointProtectionTests.cs, BuildTimeDocumentTests.cs, Vitals.Api.Tests.csproj
```

---


### Task 1: The `SecretValues` and `AuditEvents` tables

The phase's only schema change, in a new migration `SecretsAndAudit` for each provider. `SecretValues` holds one encrypted value per secret (record, field key, item id: unique), with its nonce, tag and key id in their own columns (spec 4.7), and a Restrict foreign key to `Records`. `AuditEvents` has the fields of spec 4.8. Its `EntityId` is a sized string (200, the longest setting key), and it has no foreign keys, so the history of a deleted knowledge entry or link stays (Decision 6). Its indexes serve Task 10's reads: a record's history (`RecordId`, `At`), the whole log by time, an entity's history (`EntityType`, `EntityId`) and a user's actions (`UserId`).

**Files:**
- Create: `src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs`, `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`
- Modify: `src/Vitals.Data/Entities/ColumnLengths.cs`, `src/Vitals.Data/VitalsDbContext.cs`
- Generate: `src/Vitals.Data.Sqlite/Migrations/<timestamp>_SecretsAndAudit.cs` and `.Designer.cs`, the same in `src/Vitals.Data.SqlServer/Migrations/`; both `VitalsDbContextModelSnapshot.cs` files change
- Create (tests): `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
    private static readonly string[] Tables =
    [
        "AppSettings", "Attachments", "Counters", "ExpiryWatches", "FieldIndex", "KnowledgeEntries",
        "LookupValues", "RecordLinks", "Records", "Reviews", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "UserPreferences",
    ];
```

with:

```csharp
    private static readonly string[] Tables =
    [
        "AppSettings", "Attachments", "AuditEvents", "Counters", "ExpiryWatches", "FieldIndex", "KnowledgeEntries",
        "LookupValues", "RecordLinks", "Records", "Reviews", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
    ];
```

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }
```

with:

```csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }
```

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
```

with:

```csharp
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
```

Create `tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

public sealed class SecretAndAuditModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_record_holds_one_stored_value_per_field_and_item()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        var itemId = Guid.NewGuid();
        db.AddRange(Value(system.Id, "secrets", itemId), Value(system.Id, "apiKeys", itemId));
        await db.SaveChangesAsync();

        db.Add(Value(system.Id, "secrets", itemId));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_stored_value_needs_an_existing_record()
    {
        await using var db = _database.CreateContext();
        db.Add(Value(Guid.NewGuid(), "secrets", Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Stored_values_keep_their_bytes()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            db.Add(Value(system.Id, "secrets", Guid.NewGuid()));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.SecretValues.SingleAsync();
        Assert.Equal(new byte[] { 1, 2, 3 }, stored.Ciphertext);
        Assert.Equal(12, stored.Nonce.Length);
        Assert.Equal(16, stored.Tag.Length);
        Assert.Equal("k1", stored.KeyId);
    }

    [Fact]
    public async Task Audit_events_outlive_what_they_describe_and_store_the_action_as_text()
    {
        await using (var db = _database.CreateContext())
        {
            db.Add(new AuditEventEntity
            {
                At = TestData.Now,
                UserName = "Test",
                EntityType = "KnowledgeEntry",
                EntityId = Guid.NewGuid().ToString(),
                RecordId = Guid.NewGuid(),
                Action = AuditAction.UpgradeTemplate,
                Changes = "{}",
            });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal("UpgradeTemplate", await read.Database.SqlQueryRaw<string>("""SELECT "Action" AS "Value" FROM "AuditEvents" """).SingleAsync());
        Assert.Empty(read.Model.FindEntityType(typeof(AuditEventEntity))!.GetForeignKeys());
    }

    private static SecretValueEntity Value(Guid recordId, string fieldKey, Guid itemId) => new()
    {
        RecordId = recordId,
        FieldKey = fieldKey,
        ItemId = itemId,
        Ciphertext = [1, 2, 3],
        Nonce = new byte[12],
        Tag = new byte[16],
        KeyId = "k1",
        UpdatedAt = TestData.Now,
        UpdatedBy = "Test",
    };
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0246: The type or namespace name 'SecretValueEntity' could not be found`.

- [ ] **Step 3: Add the entities and their configuration**

Create `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`:

```csharp
namespace Vitals.Data.Entities;

/// <summary>
/// The stored value of a secret (spec 4.7), encrypted with AES-256-GCM. The record document holds only the secret's
/// description (name, used by, location, owner, expiry); the value lives here, keyed by the record, the field and the
/// secret's own id (<see cref="ItemId"/>, the value id of spec 4.3). Never returned by record reads, never indexed,
/// never logged, never audited.
/// </summary>
public sealed class SecretValueEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public required string FieldKey { get; set; }

    /// <summary>The secret value's <c>id</c> in the document, whether it is a single field or a list item.</summary>
    public Guid ItemId { get; set; }

    public required byte[] Ciphertext { get; set; }

    /// <summary>12 random bytes, new for every encryption.</summary>
    public required byte[] Nonce { get; set; }

    /// <summary>The 16-byte GCM authentication tag.</summary>
    public required byte[] Tag { get; set; }

    /// <summary>The configured key (Secrets:Keys:{KeyId}) the value was encrypted with, so keys can be rotated.</summary>
    public required string KeyId { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }
}

/// <summary>What an audit event records (spec 4.8).</summary>
public enum AuditAction
{
    Create,
    Update,
    Delete,
    Reveal,
    Review,
    UpgradeTemplate,
    Archive,
    Restore,
    PasswordReset,
}

/// <summary>
/// One change to an audited entity, or one domain action (spec 4.8). Written in the same SaveChanges as the change
/// itself, so a change and its event commit or fail together. Has no foreign keys: history outlives what it describes.
/// </summary>
public sealed class AuditEventEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTime At { get; set; }

    /// <summary>The acting user, or null when the application acted on its own behalf (startup, seeding, sign-in).</summary>
    public Guid? UserId { get; set; }

    public required string UserName { get; set; }

    /// <summary>System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User or UserRole.</summary>
    public required string EntityType { get; set; }

    /// <summary>The entity's key as text: a Guid, a setting's key, or a composite key joined with '/' ("{templateId}/{version}").</summary>
    public required string EntityId { get; set; }

    /// <summary>The system or component the entity belongs to, so a record's history is one query. Null for templates, lookups, settings and users.</summary>
    public Guid? RecordId { get; set; }

    public AuditAction Action { get; set; }

    /// <summary>
    /// A JSON object. For changes: each audited property with its <c>old</c> and <c>new</c> value (only <c>new</c> on
    /// Create, only <c>old</c> on Delete, only the changed properties on Update), <c>{ "redacted": true }</c> for a
    /// property whose value is never recorded (a password, a secret value), and for a record's document the changed
    /// field keys with their old and new values. For Reveal: the secret's field key, item id and name.
    /// </summary>
    public required string Changes { get; set; }
}
```

In `src/Vitals.Data/Entities/ColumnLengths.cs`, replace:

```csharp
    public const int Discriminator = 20;
    public const int Enum = 32;

    /// <summary>Identity's login-provider and token-name key columns (IdentityOptions.Stores.MaxLengthForKeys).</summary>
```

with:

```csharp
    public const int Discriminator = 20;
    public const int Enum = 32;
    public const int SecretKeyId = 64;
    public const int AuditEntityType = 50;

    /// <summary>A Guid, a setting key (up to <see cref="SettingKey"/>) or a composite key joined with '/'.</summary>
    public const int AuditEntityId = 200;

    /// <summary>Identity's login-provider and token-name key columns (IdentityOptions.Stores.MaxLengthForKeys).</summary>
```

Create `src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class SecretValueConfiguration : IEntityTypeConfiguration<SecretValueEntity>
{
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    public void Configure(EntityTypeBuilder<SecretValueEntity> builder)
    {
        builder.ToTable("SecretValues");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(s => s.Nonce).HasMaxLength(NonceBytes);
        builder.Property(s => s.Tag).HasMaxLength(TagBytes);
        builder.Property(s => s.KeyId).HasMaxLength(ColumnLengths.SecretKeyId);
        builder.Property(s => s.UpdatedBy).HasMaxLength(ColumnLengths.UserName);

        // One stored value per secret. Item ids are unique within a field, not across fields.
        builder.HasIndex(s => new { s.RecordId, s.FieldKey, s.ItemId }).IsUnique();
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(s => s.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEventEntity>
{
    public void Configure(EntityTypeBuilder<AuditEventEntity> builder)
    {
        builder.ToTable("AuditEvents");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.UserName).HasMaxLength(ColumnLengths.UserName);
        builder.Property(a => a.EntityType).HasMaxLength(ColumnLengths.AuditEntityType);
        builder.Property(a => a.EntityId).HasMaxLength(ColumnLengths.AuditEntityId);

        // No foreign keys: an event must outlive the row it describes (a deleted knowledge entry, a deleted link).
        builder.HasIndex(a => a.At);
        builder.HasIndex(a => new { a.RecordId, a.At });
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => a.UserId);
    }
}
```

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

```csharp
    public DbSet<UserPreferencesEntity> UserPreferences => Set<UserPreferencesEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
```

with:

```csharp
    public DbSet<UserPreferencesEntity> UserPreferences => Set<UserPreferencesEntity>();

    public DbSet<SecretValueEntity> SecretValues => Set<SecretValueEntity>();

    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
```

- [ ] **Step 4: See the model run ahead of its migrations**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Failed: 273, Passed: 30, Skipped: 0, Total: 303`. Every test that builds a database fails with `PendingModelChangesWarning` (the model has changes no migration covers), and `Sqlite_model_matches_its_migrations` fails on the missing `SecretsAndAudit`.

- [ ] **Step 5: Generate the `SecretsAndAudit` migration for both providers**

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add SecretsAndAudit --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet tool run dotnet-ef migrations add SecretsAndAudit --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Neither command needs a database. Each ends with `Done. To undo this action, use 'ef migrations remove'`. Each provider gets `<timestamp>_SecretsAndAudit.cs` and `<timestamp>_SecretsAndAudit.Designer.cs`, and its `VitalsDbContextModelSnapshot.cs` gains the two entities. Check `Up` in both: two `CreateTable` calls (`AuditEvents` with no foreign key; `SecretValues` with `FK_SecretValues_Records_RecordId` and `ReferentialAction.Restrict`) and five `CreateIndex` calls, the last one `IX_SecretValues_RecordId_FieldKey_ItemId` with `unique: true`. In SQL Server, `Changes` and `Ciphertext` are `nvarchar(max)` and `varbinary(max)`, `Nonce` and `Tag` are `varbinary(12)` and `varbinary(16)`, and `EntityId` is `nvarchar(200)`. `Down` drops the two tables.

Run: `grep -c "CreateIndex" src/Vitals.Data.Sqlite/Migrations/*_SecretsAndAudit.cs src/Vitals.Data.SqlServer/Migrations/*_SecretsAndAudit.cs`
Expected: `5` for each file.

- [ ] **Step 6: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 303, Skipped: 0, Total: 303`.

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Data/Configurations/SecretAndAuditConfigurations.cs src/Vitals.Data/Entities/ColumnLengths.cs src/Vitals.Data/Entities/SecretAndAuditEntities.cs src/Vitals.Data/VitalsDbContext.cs tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Model/SecretAndAuditModelTests.cs src/Vitals.Data.Sqlite/Migrations src/Vitals.Data.SqlServer/Migrations
git commit -m "feat(data): SecretValues and AuditEvents tables (SecretsAndAudit migration)

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Every audited change writes an audit event, in the same save

`AuditInterceptor` runs just before EF writes a `SaveChanges`. It asks the change tracker for every added, modified and deleted entity, turns each audited one into an `AuditEventEntity` (`AuditCapture`) and adds it to the same save, so a change and its event commit or fail together. The rules per entity are in one table in `AuditCapture`: the type name, how to write the entity id, which record it belongs to, which properties are left out and which are redacted (Decisions 3 to 5). A record's `Document` is reduced to the field keys whose values changed (`DocumentDiff`). The acting user and the time come from `ICurrentUser` and `TimeProvider`, as for every other write.

`VitalsDbContext.Audit` holds the labels of Task 3 and the events the interceptor has added but not yet saved: if a save fails and the same context tries again (the knowledge-entry numbering does), those events are dropped and captured afresh (Decision 7). `AddVitalsData` adds the interceptor to every context. The Data tests' `RecordTestBase` gets `Context()`, a context with the interceptor, and its own helpers use it, so the records the tests create are audited as the app's are. Two tests guard the rules: every entity type is audited or deliberately left out, and every property of an audited entity is recorded, redacted or left out on purpose (Decision 4).

**Files:**
- Create: `src/Vitals.Data/Audit/AuditCapture.cs`, `src/Vitals.Data/Audit/AuditEntityTypes.cs`, `src/Vitals.Data/Audit/AuditInterceptor.cs`, `src/Vitals.Data/Audit/AuditLabels.cs`, `src/Vitals.Data/Audit/DocumentDiff.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data/VitalsDbContext.cs`
- Create (tests): `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core;
```

with:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core;
```

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Records;
```

with:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
```

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

```csharp
    public async Task InitializeAsync()
    {
        await using var db = Database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
        SystemTemplateId = await AddTemplateAsync(db, "Vended System", TemplateAppliesTo.System, SystemDefinition);
```

with:

```csharp
    public async Task InitializeAsync()
    {
        await using var db = Context();
        await TestData.AddDefaultLookupsAsync(db);
        SystemTemplateId = await AddTemplateAsync(db, "Vended System", TemplateAppliesTo.System, SystemDefinition);
```

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

```csharp
    }

    protected static TemplateDefinition Definition(string json) => JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options)!;
```

with:

```csharp
    }

    /// <summary>A context that writes audit events as the app's do: the acting user is <see cref="User"/> and the time is <see cref="Clock"/>'s.</summary>
    protected VitalsDbContext Context() => Database.CreateContext(new AuditInterceptor(User, Clock));

    /// <summary>Every audit event stored so far.</summary>
    protected async Task<List<AuditEventEntity>> AuditEventsAsync()
    {
        await using var db = Database.CreateContext();
        return await db.AuditEvents.AsNoTracking().ToListAsync();
    }

    protected static TemplateDefinition Definition(string json) => JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options)!;
```

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

```csharp
    protected async Task<RecordDetails> CreateSystemAsync(RecordInput? input = null)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).CreateSystemAsync(input ?? SystemInput());
        Assert.True(result.IsOk, Describe(result));
```

with:

```csharp
    protected async Task<RecordDetails> CreateSystemAsync(RecordInput? input = null)
    {
        await using var db = Context();
        var result = await Records(db).CreateSystemAsync(input ?? SystemInput());
        Assert.True(result.IsOk, Describe(result));
```

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

```csharp
    protected async Task<RecordDetails> CreateComponentAsync(Guid systemId, RecordInput? input = null)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).CreateComponentAsync(systemId, input ?? ComponentInput());
        Assert.True(result.IsOk, Describe(result));
```

with:

```csharp
    protected async Task<RecordDetails> CreateComponentAsync(Guid systemId, RecordInput? input = null)
    {
        await using var db = Context();
        var result = await Records(db).CreateComponentAsync(systemId, input ?? ComponentInput());
        Assert.True(result.IsOk, Describe(result));
```

Create `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`:

```csharp
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

public sealed class AuditInterceptorTests : RecordTestBase
{
    [Fact]
    public async Task Creating_a_system_records_its_columns_and_the_values_it_starts_with()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));

        var created = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "System");
        Assert.Equal((AuditAction.Create, system.Id.ToString(), system.Id), (created.Action, created.EntityId, created.RecordId));
        Assert.Equal((User.UserId, "Michael Munnis", TestData.Now), (created.UserId, created.UserName, created.At));
        var changes = Changes(created);
        Assert.Equal("Harbor HR", changes["name"]!["new"]!.GetValue<string>());
        Assert.Null(changes["name"]!["old"]);
        Assert.Equal("System", changes["kind"]!["new"]!.GetValue<string>());
        Assert.Equal("Northwind", changes["document"]!["values"]!["vendorName"]!["new"]!.GetValue<string>());
        Assert.All(new[] { "concurrencyStamp", "createdAt", "createdBy", "updatedAt", "updatedBy", "shortDescription" }, name => Assert.False(changes.ContainsKey(name), name));
    }

    [Fact]
    public async Task A_save_records_only_the_columns_and_field_keys_that_changed()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind","renewalDate":"2027-01-31"}"""));
        await using (var db = Context())
        {
            var edit = Edit(system) with { Name = "Harbor HR Cloud", Document = Doc("""{"vendorName":"Northwind Payroll","renewalDate":"2027-01-31"}""") };
            Assert.True((await Records(db).UpdateAsync(system.Id, edit)).IsOk);
        }

        var updated = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "System" && e.Action == AuditAction.Update);
        var changes = Changes(updated);
        Assert.Equal(["name", "document"], changes.Select(p => p.Key).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(("Harbor HR", "Harbor HR Cloud"), (changes["name"]!["old"]!.GetValue<string>(), changes["name"]!["new"]!.GetValue<string>()));
        var values = changes["document"]!["values"]!.AsObject();
        Assert.Equal(["vendorName"], values.Select(p => p.Key));
        Assert.Equal(("Northwind", "Northwind Payroll"), (values["vendorName"]!["old"]!.GetValue<string>(), values["vendorName"]!["new"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_save_that_changes_nothing_audited_writes_no_event()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, Edit(system))).IsOk);
        }

        Assert.DoesNotContain(await AuditEventsAsync(), e => e.EntityType == "System" && e.Action == AuditAction.Update);
    }

    [Fact]
    public async Task Removing_a_value_and_adding_a_record_only_field_show_in_the_document_changes()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        await using (var db = Context())
        {
            var edit = Edit(system) with
            {
                Document = new()
                {
                    Values = JsonNode.Parse("""{"maintenanceWindow":"Sundays"}""")!.AsObject(),
                    ExtraFields = [new() { Key = "maintenanceWindow", Section = "overview", Label = "Maintenance window", Type = "text" }],
                },
            };
            Assert.True((await Records(db).UpdateAsync(system.Id, edit)).IsOk);
        }

        var document = Changes(Assert.Single(await AuditEventsAsync(), e => e.EntityType == "System" && e.Action == AuditAction.Update))["document"]!;
        Assert.Equal("Northwind", document["values"]!["vendorName"]!["old"]!.GetValue<string>());
        Assert.Null(document["values"]!["vendorName"]!["new"]);
        Assert.True(document["values"]!["vendorName"]!.AsObject().ContainsKey("new"));
        Assert.Equal("Sundays", document["values"]!["maintenanceWindow"]!["new"]!.GetValue<string>());
        Assert.Equal("maintenanceWindow", document["extraFields"]!["new"]![0]!["key"]!.GetValue<string>());
        Assert.Null(document["extraSections"]);
    }

    [Fact]
    public async Task Deleting_a_knowledge_entry_keeps_what_it_said()
    {
        var system = await CreateSystemAsync();
        Guid entryId;
        await using (var db = Context())
        {
            var created = await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" });
            entryId = created.Value!.Id;
        }

        await using (var db = Context())
        {
            Assert.True((await new KnowledgeEntryService(db, Registry, Clock, User).DeleteAsync(entryId)).IsOk);
        }

        var deleted = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "KnowledgeEntry" && e.Action == AuditAction.Delete);
        Assert.Equal((entryId.ToString(), system.Id), (deleted.EntityId, deleted.RecordId));
        Assert.Equal("Export fails", Changes(deleted)["title"]!["old"]!.GetValue<string>());
        Assert.False(Changes(deleted)["title"]!.AsObject().ContainsKey("new"));
    }

    [Fact]
    public async Task Templates_versions_lookups_and_settings_are_audited_by_their_keys()
    {
        await using (var db = Context())
        {
            await new LookupService(db, TestServices.ReviewSchedule(db)).ReplaceCategoryAsync(LookupCategories.LinkType, [new LookupValue("depends-on", "Depends on", 10, InverseLabel: "Required by")], expectedVersion: 0);
            await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60, 14]), 0);
        }

        var events = await AuditEventsAsync();
        Assert.Contains(events, e => e.EntityType == "Template" && e.EntityId == SystemTemplateId.ToString() && e.Action == AuditAction.Create && e.RecordId is null);
        Assert.Contains(events, e => e.EntityType == "TemplateVersion" && e.EntityId == $"{SystemTemplateId}/1" && e.Action == AuditAction.Create);
        var setting = Assert.Single(events, e => e.EntityType == "Setting" && e.EntityId == "DefaultReviewCycleDays");
        Assert.Equal("180", Changes(setting)["value"]!["new"]!.GetValue<string>());
        var removed = events.Where(e => e.EntityType == "LookupValue" && e.Action == AuditAction.Delete).Select(e => Changes(e)["code"]!["old"]!.GetValue<string>());
        Assert.Equal(["integrates-with", "replaced-by"], removed.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(events, e => e.EntityType == "LookupValue" && e.Action == AuditAction.Update);
    }

    [Fact]
    public async Task Projections_counters_and_preferences_are_not_audited()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"renewalDate":"2027-01-31"}"""));
        await using (var db = Context())
        {
            await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" });
        }

        Assert.Equal(
            ["KnowledgeEntry", "LookupValue", "System", "Template", "TemplateVersion"],
            (await AuditEventsAsync()).Select(e => e.EntityType).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Passwords_are_redacted_and_identity_bookkeeping_is_left_out()
    {
        await using (var db = Context())
        {
            var editor = new IdentityRole<Guid>("Editor") { Id = Guid.CreateVersion7(), NormalizedName = "EDITOR" };
            var user = new VitalsUser("jordan") { DisplayName = "Jordan Lee", NormalizedUserName = "JORDAN", PasswordHash = "AQAAAAIAAYagAAAAE-hash" };
            db.AddRange(editor, user, new IdentityUserRole<Guid> { UserId = user.Id, RoleId = editor.Id });
            await db.SaveChangesAsync();
        }

        var events = await AuditEventsAsync();
        var created = Changes(Assert.Single(events, e => e.EntityType == "User"));
        Assert.Equal("jordan", created["userName"]!["new"]!.GetValue<string>());
        Assert.True(created["password"]!["redacted"]!.GetValue<bool>());
        Assert.All(new[] { "passwordHash", "securityStamp", "normalizedUserName", "concurrencyStamp", "accessFailedCount" }, name => Assert.False(created.ContainsKey(name), name));
        Assert.DoesNotContain("AQAAAAIAAYagAAAAE-hash", string.Join(" ", events.Select(e => e.Changes)), StringComparison.Ordinal);
        var role = Assert.Single(events, e => e.EntityType == "UserRole");
        Assert.Equal("Editor", Changes(role)["role"]!["new"]!.GetValue<string>());
        Assert.StartsWith(created["id"]!["new"]!.GetValue<string>() + "/", role.EntityId, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_labelled_change_is_recorded_as_its_domain_action()
    {
        var system = await CreateSystemAsync();
        await using (var db = Context())
        {
            var record = await db.Records.SingleAsync(r => r.Id == system.Id);
            record.ShortDescription = "Payroll and HR";
            db.Audit.Label(record, AuditAction.Restore);
            await db.SaveChangesAsync();
            record.ShortDescription = "HR";
            await db.SaveChangesAsync();
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "System" && e.Action != AuditAction.Create).ToList();
        Assert.Equal([AuditAction.Update, AuditAction.Restore], events.Select(e => e.Action).Order());
    }

    [Fact]
    public async Task A_failed_save_that_is_retried_writes_each_event_once()
    {
        await using (var db = Context())
        {
            var duplicate = TestData.Lookup(LookupCategories.SystemType, "Vended", 30);
            var fresh = TestData.Lookup(LookupCategories.SystemType, "SaaS", 40);
            db.LookupValues.AddRange(duplicate, fresh);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

            db.Entry(duplicate).State = EntityState.Detached;
            await db.SaveChangesAsync();
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "LookupValue" && e.Action == AuditAction.Create).Select(Changes).ToList();
        Assert.Single(events, c => c["code"]!["new"]!.GetValue<string>() == "SaaS");
        Assert.Equal(10, Assert.Single(events, c => c["code"]!["new"]!.GetValue<string>() == "Vended")["sortOrder"]!["new"]!.GetValue<int>());
    }

    [Fact]
    public async Task Work_the_application_does_itself_is_recorded_as_the_system()
    {
        await using (var db = Database.CreateContext(new AuditInterceptor(SystemUser.Instance, Clock)))
        {
            db.LookupValues.Add(TestData.Lookup(LookupCategories.Environment, "Staging", 40));
            await db.SaveChangesAsync();
        }

        var created = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "LookupValue" && Changes(e)["code"]!["new"]!.GetValue<string>() == "Staging");
        Assert.Equal((null, "System"), (created.UserId, created.UserName));
    }

    [Fact]
    public void Every_entity_type_is_audited_or_left_out_on_purpose()
    {
        Type[] leftOut =
        [
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(IdentityRole<Guid>), typeof(IdentityRoleClaim<Guid>), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>), typeof(IdentityUserToken<Guid>),
        ];
        using var db = Database.CreateContext();

        var unaccounted = db.Model.GetEntityTypes().Select(t => t.ClrType).Where(t => !AuditCapture.AuditedTypes.Contains(t) && !leftOut.Contains(t));

        Assert.Empty(unaccounted.Select(t => t.Name));
    }

    [Fact]
    public void Every_property_of_an_audited_entity_is_recorded_redacted_or_left_out_on_purpose()
    {
        using var db = Database.CreateContext();

        var recorded = AuditCapture.AuditedTypes
            .Select(type => db.Model.FindEntityType(type)!)
            .ToDictionary(type => type.ClrType.Name, type => string.Join(" ", AuditCapture.RecordedNames(type).Order(StringComparer.Ordinal)));

        // A new property shows up here first: decide whether its value may be recorded, must be redacted, or is left out.
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["SystemRecord"] = "aliases archiveBatchId classCode document id isArchived kind lastReviewedAt lastReviewedBy name nextReviewDue ownerEmail ownerName shortDescription templateId templateVersion typeCode",
                ["ComponentRecord"] = "aliases archiveBatchId document id isArchived kind lastReviewedAt lastReviewedBy name nextReviewDue ownerEmail ownerName parentComponentId shortDescription sortOrder systemId templateId templateVersion typeCode",
                ["TemplateEntity"] = "appliesTo currentVersion description id isArchived name",
                ["TemplateVersionEntity"] = "definition templateId version",
                ["KnowledgeEntryEntity"] = "cause id number recordId solution symptoms tags title",
                ["ReviewEntity"] = "id note recordId reviewedAt reviewedBy",
                ["RecordLinkEntity"] = "fromRecordId id linkTypeCode note toRecordId",
                ["AttachmentEntity"] = "contentType fileName id recordId sha256 sizeBytes uploadedAt uploadedBy",
                ["SecretValueEntity"] = "fieldKey id itemId recordId value",
                ["LookupValueEntity"] = "category code id inverseLabel isActive label reviewCycleDays sortOrder",
                ["AppSettingEntity"] = "key value",
                ["VitalsUser"] = "displayName email emailConfirmed id isActive lockoutEnabled lockoutEnd password phoneNumber phoneNumberConfirmed twoFactorEnabled userName",
                ["IdentityUserRole`1"] = "roleId userId",
            },
            recorded);
    }

    private static JsonObject Changes(AuditEventEntity audit) => JsonNode.Parse(audit.Changes)!.AsObject();
}
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
```

with:

```csharp
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
    }
}
```

with:

```csharp
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
    }

    [Fact]
    public void Every_context_writes_audit_events()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var options = scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>();

        var interceptors = options.FindExtension<CoreOptionsExtension>()!.Interceptors!;
        Assert.Same(provider.GetRequiredService<AuditInterceptor>(), Assert.Single(interceptors.OfType<AuditInterceptor>()));
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0234: The type or namespace name 'Audit' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Add the interceptor**

Create `src/Vitals.Data/Audit/AuditEntityTypes.cs`:

```csharp
namespace Vitals.Data.Audit;

/// <summary>The <c>EntityType</c> names audit events use.</summary>
public static class AuditEntityTypes
{
    public const string System = "System";
    public const string Component = "Component";
    public const string Template = "Template";
    public const string TemplateVersion = "TemplateVersion";
    public const string KnowledgeEntry = "KnowledgeEntry";
    public const string Review = "Review";
    public const string Link = "Link";
    public const string Attachment = "Attachment";
    public const string SecretValue = "SecretValue";
    public const string LookupValue = "LookupValue";
    public const string Setting = "Setting";
    public const string User = "User";
    public const string UserRole = "UserRole";
}
```

Create `src/Vitals.Data/Audit/AuditLabels.cs`:

```csharp
using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>
/// The domain actions of the next SaveChanges (spec 4.8). A service that archives, restores, reviews or upgrades labels
/// the entities it changes, and <see cref="AuditInterceptor"/> records their changes under that action instead of
/// Create, Update or Delete. Labels belong to one <see cref="VitalsDbContext"/> and are cleared when it saves.
/// </summary>
public sealed class AuditLabels
{
    private readonly Dictionary<object, AuditAction> _labels = new(ReferenceEqualityComparer.Instance);

    /// <summary>Events the interceptor added to the context that have not been saved yet (a failed save is retried).</summary>
    internal List<AuditEventEntity> Captured { get; } = [];

    /// <summary>Records the next saved change of <paramref name="entity"/> as <paramref name="action"/>.</summary>
    public void Label(object entity, AuditAction action)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _labels[entity] = action;
    }

    internal AuditAction? For(object entity) => _labels.TryGetValue(entity, out var action) ? action : null;

    internal void Clear()
    {
        _labels.Clear();
        Captured.Clear();
    }
}
```

Create `src/Vitals.Data/Audit/DocumentDiff.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitals.Data.Audit;

/// <summary>
/// What changed in a record document (spec 4.8): each field key whose value changed, with its old and new value, and
/// the record-only sections and fields when they changed. Values are compared as JSON, so a save that rewrites the same
/// content changes nothing.
/// </summary>
internal static class DocumentDiff
{
    private static readonly string[] Definitions = ["extraSections", "extraFields"];

    /// <summary>The changes, or null when there are none. <paramref name="before"/> is null for a new record.</summary>
    public static JsonObject? Of(string? before, string? after)
    {
        var old = Parse(before);
        var current = Parse(after);
        var result = new JsonObject();

        var oldValues = old?["values"] as JsonObject;
        var newValues = current?["values"] as JsonObject;
        var values = new JsonObject();
        var keys = (newValues?.Select(p => p.Key) ?? []).Concat(oldValues?.Select(p => p.Key) ?? []).Distinct(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            var was = oldValues?[key];
            var now = newValues?[key];
            if (!JsonNode.DeepEquals(was, now))
            {
                values[key] = AuditCapture.Pair(old is not null, was, current is not null, now);
            }
        }

        if (values.Count > 0)
        {
            result["values"] = values;
        }

        foreach (var part in Definitions)
        {
            var was = old?[part];
            var now = current?[part];
            if (!JsonNode.DeepEquals(Empty(was), Empty(now)))
            {
                result[part] = AuditCapture.Pair(old is not null, was, current is not null, now);
            }
        }

        return result.Count == 0 ? null : result;
    }

    private static JsonObject? Parse(string? json)
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>A missing list and an empty one are the same thing.</summary>
    private static JsonNode? Empty(JsonNode? node) => node is JsonArray { Count: 0 } ? null : node;
}
```

Create `src/Vitals.Data/Audit/AuditCapture.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Vitals.Core;
using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>
/// Turns the changes a SaveChanges is about to write into <see cref="AuditEventEntity"/> rows (spec 4.8). Only the
/// entities in <see cref="Rules"/> are audited; projections, counters, preferences and Identity's other tables are not.
/// Every audited property is recorded with its old and new value, except:
/// <list type="bullet">
/// <item>bookkeeping that the event itself already says (who and when) or that changes on every save (stamps), and
/// storage details (a secret's key id, nonce and tag, an attachment's file name on disk), which are left out;</item>
/// <item>values that must never be stored twice (a password hash, a secret's ciphertext), which appear only as
/// <c>{ "redacted": true }</c> under a plain name;</item>
/// <item>a record's document, which is reduced to the field keys whose values changed (<see cref="DocumentDiff"/>).</item>
/// </list>
/// An update that changes only left-out properties writes no event.
/// </summary>
internal static class AuditCapture
{
    private static readonly HashSet<string> Bookkeeping = new(StringComparer.Ordinal)
    {
        "ConcurrencyStamp", "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy",
    };

    private static readonly Dictionary<Type, AuditRule> Rules = new()
    {
        [typeof(SystemRecord)] = new(AuditEntityTypes.System, e => Id(e), e => RecordIdOf(e, nameof(RecordEntity.Id))),
        [typeof(ComponentRecord)] = new(AuditEntityTypes.Component, e => Id(e), e => RecordIdOf(e, nameof(RecordEntity.Id))),
        [typeof(TemplateEntity)] = new(AuditEntityTypes.Template, e => Id(e), _ => null),
        [typeof(TemplateVersionEntity)] = new(
            AuditEntityTypes.TemplateVersion,
            e => $"{e.Property(nameof(TemplateVersionEntity.TemplateId)).CurrentValue}/{e.Property(nameof(TemplateVersionEntity.Version)).CurrentValue}",
            _ => null),
        [typeof(KnowledgeEntryEntity)] = new(AuditEntityTypes.KnowledgeEntry, e => Id(e), e => RecordIdOf(e, nameof(KnowledgeEntryEntity.RecordId))),
        [typeof(ReviewEntity)] = new(AuditEntityTypes.Review, e => Id(e), e => RecordIdOf(e, nameof(ReviewEntity.RecordId))),
        [typeof(RecordLinkEntity)] = new(AuditEntityTypes.Link, e => Id(e), e => RecordIdOf(e, nameof(RecordLinkEntity.FromRecordId))),
        [typeof(AttachmentEntity)] = new(
            AuditEntityTypes.Attachment,
            e => Id(e),
            e => RecordIdOf(e, nameof(AttachmentEntity.RecordId)),
            Ignored: [nameof(AttachmentEntity.StoragePath)]),
        [typeof(SecretValueEntity)] = new(
            AuditEntityTypes.SecretValue,
            e => Id(e),
            e => RecordIdOf(e, nameof(SecretValueEntity.RecordId)),
            Ignored: [nameof(SecretValueEntity.Nonce), nameof(SecretValueEntity.Tag), nameof(SecretValueEntity.KeyId)],
            Redacted: new Dictionary<string, string> { [nameof(SecretValueEntity.Ciphertext)] = "value" }),
        [typeof(LookupValueEntity)] = new(AuditEntityTypes.LookupValue, e => Id(e), _ => null),
        [typeof(AppSettingEntity)] = new(AuditEntityTypes.Setting, e => (string)e.Property(nameof(AppSettingEntity.Key)).CurrentValue!, _ => null),
        [typeof(VitalsUser)] = new(
            AuditEntityTypes.User,
            e => Id(e),
            _ => null,
            Ignored: [nameof(VitalsUser.NormalizedUserName), nameof(VitalsUser.NormalizedEmail), nameof(VitalsUser.SecurityStamp), nameof(VitalsUser.AccessFailedCount)],
            Redacted: new Dictionary<string, string> { [nameof(VitalsUser.PasswordHash)] = "password" }),
        [typeof(IdentityUserRole<Guid>)] = new(
            AuditEntityTypes.UserRole,
            e => $"{e.Property(nameof(IdentityUserRole<Guid>.UserId)).CurrentValue}/{e.Property(nameof(IdentityUserRole<Guid>.RoleId)).CurrentValue}",
            _ => null),
    };

    /// <summary>The entity types whose changes are audited.</summary>
    public static IReadOnlyCollection<Type> AuditedTypes => Rules.Keys;

    /// <summary>
    /// The names under which an audited entity's properties appear in events, in model order: recorded properties by
    /// their camelCase name, redacted ones by their plain name. Bookkeeping and ignored properties are not listed.
    /// </summary>
    public static IReadOnlyList<string> RecordedNames(IEntityType entityType)
    {
        var rule = Rules[entityType.ClrType];
        return entityType.GetProperties()
            .Select(p => p.Name)
            .Where(name => !Bookkeeping.Contains(name) && !rule.Ignored.Contains(name))
            .Select(name => rule.Redacted.TryGetValue(name, out var redacted) ? redacted : JsonNamingPolicy.CamelCase.ConvertName(name))
            .ToList();
    }

    /// <summary>Adds an event for every audited change in <paramref name="db"/>'s change tracker.</summary>
    public static void Capture(VitalsDbContext db, ICurrentUser user, DateTime at)
    {
        // A save that failed and is being retried still holds the events captured for it: drop them and start again.
        foreach (var stale in db.Audit.Captured)
        {
            var entry = db.Entry(stale);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }

        db.Audit.Captured.Clear();
        db.ChangeTracker.DetectChanges();

        var userName = UserStamp.Name(user);
        var entries = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        foreach (var entry in entries)
        {
            if (!Rules.TryGetValue(entry.Metadata.ClrType, out var rule))
            {
                continue;
            }

            var label = db.Audit.For(entry.Entity);
            var changes = Changes(db, entry, rule);
            if (changes.Count == 0 && label is null)
            {
                continue;
            }

            var audit = new AuditEventEntity
            {
                At = at,
                UserId = user.UserId,
                UserName = userName,
                EntityType = rule.EntityType,
                EntityId = Text.Truncate(rule.EntityId(entry), ColumnLengths.AuditEntityId),
                RecordId = rule.RecordId(entry),
                Action = label ?? entry.State switch
                {
                    EntityState.Added => AuditAction.Create,
                    EntityState.Deleted => AuditAction.Delete,
                    _ => AuditAction.Update,
                },
                Changes = changes.ToJsonString(VitalsJson.Options),
            };
            db.AuditEvents.Add(audit);
            db.Audit.Captured.Add(audit);
        }
    }

    /// <summary>An old/new pair: only <c>new</c> for something created, only <c>old</c> for something deleted.</summary>
    public static JsonObject Pair(bool hasOld, JsonNode? old, bool hasNew, JsonNode? current)
    {
        var pair = new JsonObject();
        if (hasOld)
        {
            pair["old"] = old?.DeepClone();
        }

        if (hasNew)
        {
            pair["new"] = current?.DeepClone();
        }

        return pair;
    }

    private static JsonObject Changes(VitalsDbContext db, EntityEntry entry, AuditRule rule)
    {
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

            var old = added ? null : property.OriginalValue;
            var current = deleted ? null : property.CurrentValue;
            var changed = added || deleted || !property.Metadata.GetValueComparer().Equals(old, current);
            if (!changed || (added && current is null) || (deleted && old is null))
            {
                continue;
            }

            if (rule.Redacted.TryGetValue(name, out var redactedName))
            {
                changes[redactedName] = new JsonObject { ["redacted"] = true };
            }
            else if (entry.Entity is RecordEntity && name == nameof(RecordEntity.Document))
            {
                if (DocumentDiff.Of(old as string, current as string) is { } diff)
                {
                    changes["document"] = diff;
                }
            }
            else
            {
                changes[JsonNamingPolicy.CamelCase.ConvertName(name)] = Pair(!added, ToJson(old), !deleted, ToJson(current));
            }
        }

        if (entry.Entity is IdentityUserRole<Guid> userRole && RoleName(db, userRole.RoleId) is { } role)
        {
            changes["role"] = Pair(deleted, JsonValue.Create(role), added, JsonValue.Create(role));
        }

        return changes;
    }

    /// <summary>The role's name, when the role is tracked (Identity loads it to add or remove a user's role).</summary>
    private static string? RoleName(VitalsDbContext db, Guid roleId) =>
        db.ChangeTracker.Entries<IdentityRole<Guid>>().FirstOrDefault(r => r.Entity.Id == roleId)?.Entity.Name;

    private static JsonNode? ToJson(object? value) =>
        value is null ? null : JsonSerializer.SerializeToNode(value, value.GetType(), VitalsJson.Options);

    private static string Id(EntityEntry entry) => entry.Property("Id").CurrentValue?.ToString() ?? string.Empty;

    private static Guid? RecordIdOf(EntityEntry entry, string property) => (Guid?)entry.Property(property).CurrentValue;

    /// <param name="Ignored">Properties never recorded.</param>
    /// <param name="Redacted">Properties recorded only as changed, under the given name, never with their values.</param>
    private sealed record AuditRule(
        string EntityType,
        Func<EntityEntry, string> EntityId,
        Func<EntityEntry, Guid?> RecordId,
        string[]? Ignored = null,
        IReadOnlyDictionary<string, string>? Redacted = null)
    {
        public string[] Ignored { get; } = Ignored ?? [];

        public IReadOnlyDictionary<string, string> Redacted { get; } = Redacted ?? new Dictionary<string, string>();
    }
}
```

Create `src/Vitals.Data/Audit/AuditInterceptor.cs`:

```csharp
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Audit;

/// <summary>
/// Writes an <see cref="Entities.AuditEventEntity"/> for every audited change, in the same SaveChanges (one
/// transaction) as the change itself (spec 4.8). <see cref="ServiceCollectionExtensions.AddVitalsData"/> adds it to
/// every <see cref="VitalsDbContext"/> the app creates. Domain actions label their changes with
/// <see cref="AuditLabels.Label"/>; the events of a reveal are added by the secret service itself.
/// </summary>
public sealed class AuditInterceptor(ICurrentUser user, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Saved(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Capture(Microsoft.EntityFrameworkCore.DbContext? context)
    {
        if (context is VitalsDbContext db)
        {
            AuditCapture.Capture(db, user, clock.GetUtcNow().UtcDateTime);
        }
    }

    private static void Saved(Microsoft.EntityFrameworkCore.DbContext? context)
    {
        if (context is VitalsDbContext db)
        {
            db.Audit.Clear();
        }
    }
}
```

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

```csharp
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Conversions;
using Vitals.Data.Entities;
```

with:

```csharp
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Audit;
using Vitals.Data.Conversions;
using Vitals.Data.Entities;
```

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

```csharp
    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
```

with:

```csharp
    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
```

with:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
```

with:

```csharp
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
    public static IServiceCollection AddVitalsData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VitalsDbContext>(options => VitalsDbOptions.Configure(
            options,
            VitalsDbOptions.ReadProvider(configuration),
            VitalsDbOptions.ReadConnectionString(configuration)));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
```

with:

```csharp
    public static IServiceCollection AddVitalsData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VitalsDbContext>((provider, options) => VitalsDbOptions.Configure(
                options,
                VitalsDbOptions.ReadProvider(configuration),
                VitalsDbOptions.ReadConnectionString(configuration))
            .AddInterceptors(provider.GetRequiredService<AuditInterceptor>()));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.AddLogging();
```

with:

```csharp
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.TryAddSingleton<AuditInterceptor>();
        services.AddLogging();
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 317, Skipped: 0, Total: 317`.

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 455, Skipped: 0, Total: 455` (unchanged: Identity's own saves now write events too, and nothing breaks).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Audit/AuditCapture.cs src/Vitals.Data/Audit/AuditEntityTypes.cs src/Vitals.Data/Audit/AuditInterceptor.cs src/Vitals.Data/Audit/AuditLabels.cs src/Vitals.Data/Audit/DocumentDiff.cs src/Vitals.Data/ServiceCollectionExtensions.cs src/Vitals.Data/VitalsDbContext.cs tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs tests/Vitals.Data.Tests/Support/RecordTestBase.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): audit events for every audited change, in the same save

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Archive, restore, review and upgrade are recorded as themselves

The four domain actions of spec 4.8 that change entities label what they change, so their events carry the action instead of `Update` (Decision 1). Archiving a template is labelled `Archive` too. The binding note "write the explicit events in `ReviewService.AddAsync`, `ArchiveAsync`, `RestoreAsync` and `UpgradeTemplateAsync`" is met here, with one event per changed entity rather than a second, separate event. The fifth test pins spec 4.8's promise that review-date recomputes stay audited: they load and save entities, so the interceptor sees each component's new date. It passes before the change.

**Files:**
- Modify: `src/Vitals.Data/Records/RecordService.Archive.cs`, `src/Vitals.Data/Records/RecordService.Upgrade.cs`, `src/Vitals.Data/Reviews/ReviewService.cs`, `src/Vitals.Data/Templates/TemplateService.cs`
- Create (tests): `tests/Vitals.Data.Tests/Audit/DomainActionAuditTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Audit/DomainActionAuditTests.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

public sealed class DomainActionAuditTests : RecordTestBase
{
    private const string Version2 = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "order": 50 }
          ]
        }
        """;

    [Fact]
    public async Task Archiving_a_system_records_archive_for_it_and_each_component_and_restoring_records_restore()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).RestoreAsync(system.Id)).IsOk);
        }

        var events = await AuditEventsAsync();
        var archived = events.Where(e => e.Action == AuditAction.Archive).ToList();
        Assert.Equal(new[] { system.Id, feed.Id }.Order(), archived.Select(e => e.RecordId!.Value).Order());
        Assert.All(archived, e => Assert.True(Changes(e)["isArchived"]!["new"]!.GetValue<bool>()));
        Assert.Equal(new[] { system.Id, feed.Id }.Order(), events.Where(e => e.Action == AuditAction.Restore).Select(e => e.RecordId!.Value).Order());
        Assert.DoesNotContain(events, e => e.Action == AuditAction.Update && e.EntityType is "System" or "Component");
    }

    [Fact]
    public async Task An_upgrade_records_upgrade_template_with_the_version_and_the_values_it_moved()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind","renewalDate":"2027-01-31"}"""));
        await using (var db = Context())
        {
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, Definition(Version2))).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp)).IsOk);
        }

        var upgraded = Assert.Single(await AuditEventsAsync(), e => e.Action == AuditAction.UpgradeTemplate);
        var changes = Changes(upgraded);
        Assert.Equal((1, 2), (changes["templateVersion"]!["old"]!.GetValue<int>(), changes["templateVersion"]!["new"]!.GetValue<int>()));
        Assert.Equal("renewalDate", changes["document"]!["extraFields"]!["new"]![0]!["key"]!.GetValue<string>());
        Assert.Null(changes["document"]!["values"]);
    }

    [Fact]
    public async Task A_review_records_review_for_the_review_and_for_the_records_dates()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));
        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(system.Id, "Checked contacts.")).IsOk);
        }

        var reviews = (await AuditEventsAsync()).Where(e => e.Action == AuditAction.Review).ToList();
        Assert.Equal(["Review", "System"], reviews.Select(e => e.EntityType).Order(StringComparer.Ordinal));
        Assert.All(reviews, e => Assert.Equal(system.Id, e.RecordId));
        Assert.Equal("Checked contacts.", Changes(reviews.Single(e => e.EntityType == "Review"))["note"]!["new"]!.GetValue<string>());
        Assert.NotNull(Changes(reviews.Single(e => e.EntityType == "System"))["nextReviewDue"]!["new"]);
    }

    [Fact]
    public async Task Archiving_a_template_records_archive()
    {
        Guid templateId;
        await using (var db = Context())
        {
            templateId = await AddTemplateAsync(db, "Scheduled Job", TemplateAppliesTo.Component, ComponentDefinition);
        }

        await using (var db = Context())
        {
            Assert.True((await Templates(db).ArchiveAsync(templateId)).IsOk);
        }

        Assert.Single(await AuditEventsAsync(), e => e.EntityType == "Template" && e.EntityId == templateId.ToString() && e.Action == AuditAction.Archive);
    }

    [Fact]
    public async Task Review_dates_moved_by_a_class_change_are_audited_on_each_component()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, Edit(system) with { ClassCode = "B" })).IsOk);
        }

        var component = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "Component" && e.Action == AuditAction.Update);
        Assert.Equal(feed.Id, component.RecordId);
        Assert.Equal(["nextReviewDue"], Changes(component).Select(p => p.Key));
    }

    private static JsonObject Changes(AuditEventEntity audit) => JsonNode.Parse(audit.Changes)!.AsObject();
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Failed: 4, Passed: 318, Skipped: 0, Total: 322`. The archive and restore, upgrade, review and template tests fail (their events say `Update` or `Create`); `Review_dates_moved_by_a_class_change_are_audited_on_each_component` already passes.

- [ ] **Step 3: Label the domain actions**

In `src/Vitals.Data/Records/RecordService.Archive.cs`, replace:

```csharp
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is how <see cref="RestoreAsync"/> knows they were archived
    /// together. Records archived earlier keep their own batch. Projection rows are kept; readers leave archived records
    /// out. Archiving an archived record changes nothing. A collision with an editor's save is retried once.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> ArchiveAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
```

with:

```csharp
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is how <see cref="RestoreAsync"/> knows they were archived
    /// together. Records archived earlier keep their own batch. Projection rows are kept; readers leave archived records
    /// out. Archiving an archived record changes nothing. A collision with an editor's save is retried once. Each record's
    /// change is audited as Archive.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> ArchiveAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
```

In `src/Vitals.Data/Records/RecordService.Archive.cs`, replace:

```csharp
                target.ArchiveBatchId = batch;
                Touch(target, now, by);
            }
```

with:

```csharp
                target.ArchiveBatchId = batch;
                Touch(target, now, by);
                db.Audit.Label(target, AuditAction.Archive);
            }
```

In `src/Vitals.Data/Records/RecordService.Archive.cs`, replace:

```csharp
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is then cleared); components archived on their own before stay
    /// archived. The name rule is checked again (Conflict, nothing restored). A component comes back only under an
    /// active system and parent. Restoring an active record changes nothing.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
```

with:

```csharp
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is then cleared); components archived on their own before stay
    /// archived. The name rule is checked again (Conflict, nothing restored). A component comes back only under an
    /// active system and parent. Restoring an active record changes nothing. Each record's change is audited as Restore.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
```

In `src/Vitals.Data/Records/RecordService.Archive.cs`, replace:

```csharp
                target.ArchiveBatchId = null;
                Touch(target, now, by);
            }
```

with:

```csharp
                target.ArchiveBatchId = null;
                Touch(target, now, by);
                db.Audit.Label(target, AuditAction.Restore);
            }
```

In `src/Vitals.Data/Records/RecordService.Upgrade.cs`, replace:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;

namespace Vitals.Data.Records;
```

with:

```csharp
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;
```

In `src/Vitals.Data/Records/RecordService.Upgrade.cs`, replace:

```csharp
    /// archived since: a record that follows it may still move to its newest version (only new records are refused).
    /// Errors in values are returned with the saved record; an error anywhere else in the document (a broken
    /// record-only section or field) makes the result Invalid and nothing is saved.
    /// </summary>
    public async Task<OperationResult<UpgradeOutcome>> UpgradeTemplateAsync(Guid id, Guid concurrencyStamp, CancellationToken cancellationToken = default)
```

with:

```csharp
    /// archived since: a record that follows it may still move to its newest version (only new records are refused).
    /// Errors in values are returned with the saved record; an error anywhere else in the document (a broken
    /// record-only section or field) makes the result Invalid and nothing is saved. The change is audited as UpgradeTemplate.
    /// </summary>
    public async Task<OperationResult<UpgradeOutcome>> UpgradeTemplateAsync(Guid id, Guid concurrencyStamp, CancellationToken cancellationToken = default)
```

In `src/Vitals.Data/Records/RecordService.Upgrade.cs`, replace:

```csharp
        record.UpdatedBy = UserStamp.Name(user);
        record.ConcurrencyStamp = Guid.NewGuid();
        if (await SaveEditAsync(id, concurrencyStamp, cancellationToken) is { } current)
        {
```

with:

```csharp
        record.UpdatedBy = UserStamp.Name(user);
        record.ConcurrencyStamp = Guid.NewGuid();
        db.Audit.Label(record, AuditAction.UpgradeTemplate);
        if (await SaveEditAsync(id, concurrencyStamp, cancellationToken) is { } current)
        {
```

In `src/Vitals.Data/Reviews/ReviewService.cs`, replace:

```csharp
/// "Mark as reviewed" (spec 4.5). A review sets the record's <c>LastReviewed*</c> and <c>NextReviewDue</c>, which are
/// server-owned: the stamp is left alone, so a review never makes someone's open edit fail. A collision with an
/// editor's save is reloaded and retried once. Archived records cannot be reviewed.
/// </summary>
public sealed class ReviewService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
```

with:

```csharp
/// "Mark as reviewed" (spec 4.5). A review sets the record's <c>LastReviewed*</c> and <c>NextReviewDue</c>, which are
/// server-owned: the stamp is left alone, so a review never makes someone's open edit fail. A collision with an
/// editor's save is reloaded and retried once. Archived records cannot be reviewed. The new review and the record's
/// new dates are audited as Review.
/// </summary>
public sealed class ReviewService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
```

In `src/Vitals.Data/Reviews/ReviewService.cs`, replace:

```csharp
            var review = new ReviewEntity { RecordId = recordId, ReviewedAt = now, ReviewedBy = by, Note = trimmed };
            db.Reviews.Add(review);
            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
```

with:

```csharp
            var review = new ReviewEntity { RecordId = recordId, ReviewedAt = now, ReviewedBy = by, Note = trimmed };
            db.Reviews.Add(review);
            db.Audit.Label(review, AuditAction.Review);
            db.Audit.Label(record, AuditAction.Review);
            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
```

In `src/Vitals.Data/Templates/TemplateService.cs`, replace:

```csharp
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            template.UpdatedBy = UserStamp.Name(user);
            try
            {
```

with:

```csharp
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            template.UpdatedBy = UserStamp.Name(user);
            db.Audit.Label(template, AuditAction.Archive);
            try
            {
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 322, Skipped: 0, Total: 322`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Records/RecordService.Archive.cs src/Vitals.Data/Records/RecordService.Upgrade.cs src/Vitals.Data/Reviews/ReviewService.cs src/Vitals.Data/Templates/TemplateService.cs tests/Vitals.Data.Tests/Audit/DomainActionAuditTests.cs
git commit -m "feat(data): archive, restore, review and upgrade are audited as themselves

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Core finds the secrets in a record document

Secret values belong to slots: a field of type `secret`, or an item of a list whose item type is `secret`, in the record's effective layout (template and record-only fields alike). A slot is the field key and the value's `id` (spec 4.3, 4.7). `SecretSlots.Find` lists them (Tasks 6 and 7 use it to check that a secret exists and to delete values whose secret has gone), `Locate` returns the secret's value (its name goes into the reveal's audit event), and `WithStoredState` makes the read copy of the values in which every secret carries `hasStoredValue` (Decision 11). `ListFieldType.ItemTypeOf` exposes the list's item type, resolved the way the list itself resolves it. The last test pins that the secret type drops `hasStoredValue` when a client sends it back.

**Files:**
- Create: `src/Vitals.Core/Records/SecretSlots.cs`
- Modify: `src/Vitals.Core/Fields/Types/ListFieldType.cs`
- Create (tests): `tests/Vitals.Core.Tests/Records/SecretSlotsTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Records/SecretSlotsTests.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class SecretSlotsTests
{
    private static readonly Guid ApiKey = Guid.Parse("0199b1a0-0000-7000-8000-000000000001");
    private static readonly Guid Sftp = Guid.Parse("0199b1a0-0000-7000-8000-000000000002");
    private static readonly Guid Northwind = Guid.Parse("0199b1a0-0000-7000-8000-000000000003");
    private static readonly Guid Certificate = Guid.Parse("0199b1a0-0000-7000-8000-000000000004");

    private static readonly TemplateDefinition Template = SampleTemplates.WithVendorSection(
        SampleTemplates.Field("apiKey", "secret"),
        SampleTemplates.Field("secrets", "list", settingsJson: """{"itemType":"secret"}"""),
        SampleTemplates.Field("certificates", "list", settingsJson: """{"itemType":"certificate"}"""),
        SampleTemplates.Field("legacy", "list", settingsJson: """{"itemType":"vault"}"""));

    private static RecordDocument Document() => new()
    {
        Values = F.Obj($$"""
            {
              "apiKey": { "id": "{{ApiKey}}", "name": "Northwind API key" },
              "secrets": [ { "id": "{{Sftp}}", "name": "svc_harbor_sftp" }, { "name": "no id yet" } ],
              "certificates": [ { "id": "{{Certificate}}", "subject": "harbor.riverton.gov", "expiresOn": "2027-01-31" } ],
              "legacy": [ { "id": "{{Guid.NewGuid()}}", "name": "kept read-only" } ],
              "vaultKey": { "id": "{{Northwind}}", "name": "record-only secret" }
            }
            """),
        ExtraFields = [SampleTemplates.Field("vaultKey", "secret")],
    };

    [Fact]
    public void Finds_secret_fields_and_list_items_of_template_and_record_only_fields()
    {
        var document = Document();

        var slots = SecretSlots.Find(document, EffectiveLayout.Build(Template, document), F.Registry);

        Assert.Equal(
            [new SecretSlot("apiKey", ApiKey), new SecretSlot("secrets", Sftp), new SecretSlot("vaultKey", Northwind)],
            slots.OrderBy(s => s.FieldKey, StringComparer.Ordinal));
    }

    [Fact]
    public void A_slot_leads_to_its_secret_and_only_a_real_slot_does()
    {
        var document = Document();
        var layout = EffectiveLayout.Build(Template, document);

        Assert.Equal("svc_harbor_sftp", SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("secrets", Sftp))!["name"]!.GetValue<string>());
        Assert.Equal("Northwind API key", SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("apiKey", ApiKey))!["name"]!.GetValue<string>());
        Assert.Null(SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("apiKey", Sftp)));
        Assert.Null(SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("certificates", Certificate)));
        Assert.Null(SecretSlots.Locate(document, layout, F.Registry, new SecretSlot("ApiKey", ApiKey)));
    }

    [Fact]
    public void A_document_without_secrets_has_no_slots()
    {
        var document = new RecordDocument { Values = F.Obj("""{"vendorName":"Northwind"}""") };

        Assert.Empty(SecretSlots.Find(document, EffectiveLayout.Build(SampleTemplates.Vended(), document), F.Registry));
    }

    [Fact]
    public void The_read_copy_marks_each_secret_with_whether_a_value_is_stored()
    {
        var document = Document();
        var layout = EffectiveLayout.Build(Template, document);

        var values = SecretSlots.WithStoredState(document.Values, layout, F.Registry, new HashSet<SecretSlot> { new("secrets", Sftp) });

        Assert.True(values["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(values["secrets"]![1]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(values["apiKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(values["vaultKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Null(values["certificates"]![0]!["hasStoredValue"]);
        Assert.Null(values["legacy"]![0]!["hasStoredValue"]);
        Assert.Null(document.Values["secrets"]![0]!["hasStoredValue"]);
    }

    [Fact]
    public void The_flag_is_dropped_when_a_client_sends_it_back()
    {
        var secret = F.Registry.Get("secret");

        var normalized = secret.Normalize(F.J($$"""{"id":"{{Sftp}}","name":"svc_harbor_sftp","hasStoredValue":true}"""), F.Def("secret"))!.AsObject();

        Assert.False(normalized.ContainsKey(SecretSlots.HasStoredValueProperty));
    }

    [Fact]
    public void A_list_knows_its_item_type()
    {
        var list = Assert.IsType<ListFieldType>(F.Registry.Get("list"));

        Assert.IsType<SecretFieldType>(list.ItemTypeOf(F.Def("list", """{"itemType":"secret"}""")));
        Assert.Null(list.ItemTypeOf(F.Def("list", """{"itemType":"vault"}""")));
        Assert.Null(list.ItemTypeOf(F.Def("list")));
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: the build fails with `error CS0103: The name 'SecretSlots' does not exist in the current context` (and `CS1061` for `ItemTypeOf`).

- [ ] **Step 3: Add `SecretSlots` and `ItemTypeOf`**

In `src/Vitals.Core/Fields/Types/ListFieldType.cs`, replace:

```csharp
    public override bool HasValue(JsonNode? value, FieldDefinition definition) => value is JsonArray { Count: > 0 };

    /// <summary>An unregistered item type makes the list read-only; a missing, list or table item type is a configuration error instead.</summary>
    public override bool Understands(FieldDefinition definition) => !HasUnknownItemType(definition);
```

with:

```csharp
    public override bool HasValue(JsonNode? value, FieldDefinition definition) => value is JsonArray { Count: > 0 };

    /// <summary>The type of the list's items, or null when it is missing, unknown to this build, or not allowed in a list.</summary>
    public IFieldType? ItemTypeOf(FieldDefinition definition) => Item(definition)?.Type;

    /// <summary>An unregistered item type makes the list read-only; a missing, list or table item type is a configuration error instead.</summary>
    public override bool Understands(FieldDefinition definition) => !HasUnknownItemType(definition);
```

Create `src/Vitals.Core/Records/SecretSlots.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Records;

/// <summary>A secret value in a record document: the field it is in and its own id (spec 4.3, 4.7).</summary>
public readonly record struct SecretSlot(string FieldKey, Guid ValueId);

/// <summary>
/// Where a record document holds secrets: fields of type <c>secret</c> and items of lists of secrets, in the record's
/// effective layout (template and record-only fields alike). Stored values (the <c>SecretValues</c> table) belong to
/// these slots; a value whose slot disappears from the document is deleted with the save.
/// </summary>
public static class SecretSlots
{
    /// <summary>Added to each secret value in read models only; never stored, and dropped when a client sends it back.</summary>
    public const string HasStoredValueProperty = "hasStoredValue";

    /// <summary>The secret values in <paramref name="document"/>, in layout order. Values without a usable id are skipped.</summary>
    public static IReadOnlyList<SecretSlot> Find(RecordDocument document, EffectiveLayout layout, FieldTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Secrets(document.Values, layout, registry)
            .Select(s => ObjectValue.IdOf(s.Value) is { } id ? new SecretSlot(s.FieldKey, id) : (SecretSlot?)null)
            .OfType<SecretSlot>()
            .ToList();
    }

    /// <summary>The secret value at <paramref name="slot"/> (its name, used by, location…), or null when the document has no such secret.</summary>
    public static JsonObject? Locate(RecordDocument document, EffectiveLayout layout, FieldTypeRegistry registry, SecretSlot slot)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Secrets(document.Values, layout, registry)
            .FirstOrDefault(s => s.FieldKey == slot.FieldKey && ObjectValue.IdOf(s.Value) == slot.ValueId)
            .Value;
    }

    /// <summary>
    /// A copy of <paramref name="values"/> in which every secret value carries <c>hasStoredValue</c>: true when its slot
    /// is in <paramref name="stored"/>. The input is not changed.
    /// </summary>
    public static JsonObject WithStoredState(JsonObject values, EffectiveLayout layout, FieldTypeRegistry registry, IReadOnlySet<SecretSlot> stored)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(stored);
        var copy = (JsonObject)values.DeepClone();
        foreach (var (fieldKey, secret) in Secrets(copy, layout, registry))
        {
            secret[HasStoredValueProperty] = ObjectValue.IdOf(secret) is { } id && stored.Contains(new SecretSlot(fieldKey, id));
        }

        return copy;
    }

    private static IEnumerable<(string FieldKey, JsonObject Value)> Secrets(JsonObject values, EffectiveLayout layout, FieldTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(registry);
        foreach (var field in layout.AllFields)
        {
            var definition = field.Definition;
            if (!registry.TryGet(definition.Type, out var type))
            {
                continue;
            }

            switch (type, values[definition.Key])
            {
                case (SecretFieldType, JsonObject secret):
                    yield return (definition.Key, secret);
                    break;
                case (ListFieldType list, JsonArray items) when list.ItemTypeOf(definition) is SecretFieldType:
                    foreach (var item in items.OfType<JsonObject>())
                    {
                        yield return (definition.Key, item);
                    }

                    break;
            }
        }
    }
}
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: `Passed: 429, Skipped: 0, Total: 429`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Core/Fields/Types/ListFieldType.cs src/Vitals.Core/Records/SecretSlots.cs tests/Vitals.Core.Tests/Records/SecretSlotsTests.cs
git commit -m "feat(core): find the secret values in a record document

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Keys from configuration, and AES-256-GCM

`SecretKeyRing` reads `Secrets:ActiveKeyId` and every `Secrets:Keys:{keyId}`, and checks them: each key 32 bytes of base64, key ids of up to 64 safe characters, and the active key present. Its messages name the setting to fix and never the key itself (Decision 13). `SecretProtector` encrypts with the active key, a new random nonce each time, and the record and item ids as associated data (Decision 12). It decrypts with the key the value names, so values written before a rotation stay readable while their key is configured.

**Files:**
- Create: `src/Vitals.Data/Secrets/SecretKeyRing.cs`, `src/Vitals.Data/Secrets/SecretProtector.cs`
- Create (tests): `tests/Vitals.Data.Tests/Secrets/SecretKeyRingTests.cs`, `tests/Vitals.Data.Tests/Secrets/SecretProtectorTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Secrets/SecretKeyRingTests.cs`:

```csharp
using Microsoft.Extensions.Configuration;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Secrets;

public class SecretKeyRingTests
{
    private static readonly string K1 = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private static readonly string K2 = Convert.ToBase64String(Enumerable.Range(101, 32).Select(i => (byte)i).ToArray());

    private static IConfiguration Settings(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value))).Build();

    [Fact]
    public void Reads_the_active_key_and_every_configured_key()
    {
        var ring = SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k2"), ("Secrets:Keys:k1", K1), ("Secrets:Keys:k2", K2)));

        Assert.Equal("k2", ring.ActiveKeyId);
        Assert.Equal(["k1", "k2"], ring.KeyIds.Order(StringComparer.Ordinal));
        Assert.True(ring.Has("K1"));
    }

    [Fact]
    public void Nothing_configured_names_the_settings_to_set()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings()));

        Assert.Equal(SecretKeyRing.NotConfiguredMessage, error.Message);
        Assert.Contains("Secrets__ActiveKeyId", error.Message, StringComparison.Ordinal);
        Assert.False(SecretKeyRing.IsConfigured(Settings()));
    }

    [Fact]
    public void An_active_key_id_without_its_key_is_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k2"), ("Secrets:Keys:k1", K1))));

        Assert.Equal("Secrets:ActiveKeyId is 'k2', but Secrets:Keys:k2 is not set.", error.Message);
    }

    [Fact]
    public void Keys_without_an_active_key_id_are_refused()
    {
        var settings = Settings(("Secrets:Keys:k1", K1));

        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(settings));

        Assert.Equal("Secrets:ActiveKeyId is not set. Set it to the id of one of the keys under Secrets:Keys.", error.Message);
        Assert.True(SecretKeyRing.IsConfigured(settings));
    }

    [Theory]
    [InlineData("c2hvcnQ=")]
    [InlineData("AAECAwQFBgcICQoLDA0ODw==")]
    [InlineData("not base64 at all!")]
    public void A_key_that_is_not_32_bytes_of_base64_is_refused_without_echoing_it(string key)
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", key))));

        Assert.Equal("Secrets:Keys:k1 must be a base64-encoded 32-byte (256-bit) key.", error.Message);
        Assert.DoesNotContain(key, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_id_with_other_characters_is_refused()
    {
        var error = Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create("k 1", [("k 1", K1)]));

        Assert.Equal("'k 1' is not a valid secret key id. Use up to 64 letters, digits, dots, dashes or underscores.", error.Message);
        Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create("k1\n", [("k1\n", K1)]));
        Assert.Throws<InvalidOperationException>(() => SecretKeyRing.Create(new string('k', 65), [(new string('k', 65), K1)]));
    }

    [Fact]
    public void A_blank_key_is_ignored_so_an_old_key_can_be_switched_off()
    {
        var ring = SecretKeyRing.FromConfiguration(Settings(("Secrets:ActiveKeyId", "k2"), ("Secrets:Keys:k1", ""), ("Secrets:Keys:k2", K2)));

        Assert.Equal(["k2"], ring.KeyIds);
        Assert.False(SecretKeyRing.IsConfigured(Settings(("Secrets:Keys:k1", " "))));
    }

    [Fact]
    public void New_keys_are_random_32_byte_keys()
    {
        var first = SecretKeyRing.NewKey();

        Assert.Equal(32, Convert.FromBase64String(first).Length);
        Assert.NotEqual(first, SecretKeyRing.NewKey());
        Assert.Equal("dev", SecretKeyRing.Create("dev", [("dev", first)]).ActiveKeyId);
    }
}
```

Create `tests/Vitals.Data.Tests/Secrets/SecretProtectorTests.cs`:

```csharp
using System.Security.Cryptography;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Secrets;

public class SecretProtectorTests
{
    private static readonly string K1 = SecretKeyRing.NewKey();
    private static readonly string K2 = SecretKeyRing.NewKey();
    private static readonly Guid RecordId = Guid.CreateVersion7();
    private static readonly Guid ItemId = Guid.CreateVersion7();

    private static SecretProtector Protector(string active, params (string, string?)[] keys) => new(SecretKeyRing.Create(active, keys));

    [Theory]
    [InlineData("Northwind-API-2026!")]
    [InlineData("pässwörd mit Ümlaut ✓")]
    [InlineData("")]
    public void A_value_round_trips(string plaintext)
    {
        var protector = Protector("k1", ("k1", K1));

        var encrypted = protector.Encrypt(plaintext, RecordId, ItemId);

        Assert.Equal(plaintext, protector.Decrypt(encrypted, RecordId, ItemId));
        Assert.Equal(("k1", 12, 16), (encrypted.KeyId, encrypted.Nonce.Length, encrypted.Tag.Length));
    }

    [Fact]
    public void Each_encryption_uses_a_new_nonce()
    {
        var protector = Protector("k1", ("k1", K1));

        var first = protector.Encrypt("same value", RecordId, ItemId);
        var second = protector.Encrypt("same value", RecordId, ItemId);

        Assert.NotEqual(first.Nonce, second.Nonce);
        Assert.NotEqual(first.Ciphertext, second.Ciphertext);
    }

    [Fact]
    public void A_value_only_decrypts_for_the_secret_it_was_written_for()
    {
        var protector = Protector("k1", ("k1", K1));
        var encrypted = protector.Encrypt("svc_harbor_sftp password", RecordId, ItemId);

        Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, Guid.CreateVersion7(), ItemId));
        Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, RecordId, Guid.CreateVersion7()));
    }

    [Fact]
    public void A_changed_ciphertext_is_detected()
    {
        var protector = Protector("k1", ("k1", K1));
        var encrypted = protector.Encrypt("svc_harbor_sftp password", RecordId, ItemId);
        encrypted.Ciphertext[0] ^= 0xFF;

        var error = Assert.Throws<CryptographicException>(() => protector.Decrypt(encrypted, RecordId, ItemId));

        Assert.Equal("A stored secret value failed its integrity check, so it cannot be read.", error.Message);
    }

    [Fact]
    public void Values_written_with_an_older_key_stay_readable_after_rotation()
    {
        var before = Protector("k1", ("k1", K1)).Encrypt("written before rotation", RecordId, ItemId);
        var rotated = Protector("k2", ("k1", K1), ("k2", K2));

        Assert.Equal("written before rotation", rotated.Decrypt(before, RecordId, ItemId));
        Assert.Equal("k2", rotated.Encrypt("written after", RecordId, ItemId).KeyId);
    }

    [Fact]
    public void A_value_whose_key_is_gone_cannot_be_read_and_the_message_names_the_key()
    {
        var before = Protector("k1", ("k1", K1)).Encrypt("written before rotation", RecordId, ItemId);

        var error = Assert.Throws<InvalidOperationException>(() => Protector("k2", ("k2", K2)).Decrypt(before, RecordId, ItemId));

        Assert.Equal("A secret value was encrypted with the key 'k1', which is not configured (Secrets:Keys:k1).", error.Message);
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0234: The type or namespace name 'Secrets' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Add the key ring and the protector**

Create `src/Vitals.Data/Secrets/SecretKeyRing.cs`:

```csharp
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Vitals.Data.Entities;

namespace Vitals.Data.Secrets;

/// <summary>
/// The AES-256 keys that secret values are encrypted with (spec 4.7), from configuration:
/// <c>Secrets:Keys:{keyId}</c> holds each key (32 bytes, base64) and <c>Secrets:ActiveKeyId</c> names the one new
/// values are encrypted with. Keys come from environment variables or user-secrets and are never committed. Every
/// stored value records its key id, so a key is rotated by adding a new key and making it the active one: values
/// written before stay readable as long as their key is configured. A blank key is ignored, so an environment variable
/// can switch an old key off. Messages name settings, never key material.
/// </summary>
public sealed partial class SecretKeyRing
{
    public const string ActiveKeyIdKey = "Secrets:ActiveKeyId";
    public const string KeysSection = "Secrets:Keys";
    public const int KeyBytes = 32;

    public const string NotConfiguredMessage =
        "No secret key is configured. Set Secrets:ActiveKeyId and Secrets:Keys:<keyId> (a base64-encoded 32-byte key) in "
        + "environment variables or user-secrets, for example Secrets__ActiveKeyId=k1 and Secrets__Keys__k1=<key>. "
        + "Development creates one on its first run.";

    private readonly Dictionary<string, byte[]> _keys;

    private SecretKeyRing(string activeKeyId, Dictionary<string, byte[]> keys)
    {
        ActiveKeyId = activeKeyId;
        _keys = keys;
    }

    /// <summary>The key new values are encrypted with.</summary>
    public string ActiveKeyId { get; }

    public IReadOnlyCollection<string> KeyIds => _keys.Keys;

    /// <summary>True when any secret key setting is present (Development creates a key only when none is).</summary>
    public static bool IsConfigured(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return !string.IsNullOrWhiteSpace(configuration[ActiveKeyIdKey])
            || configuration.GetSection(KeysSection).GetChildren().Any(key => !string.IsNullOrWhiteSpace(key.Value));
    }

    /// <summary>Reads and checks the keys. Throws <see cref="InvalidOperationException"/> with a message that says what to fix.</summary>
    public static SecretKeyRing FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return Create(
            configuration[ActiveKeyIdKey],
            configuration.GetSection(KeysSection).GetChildren().Select(key => (key.Key, key.Value)));
    }

    /// <summary>Checks the keys given as base64 text, as <see cref="FromConfiguration"/> does.</summary>
    public static SecretKeyRing Create(string? activeKeyId, IEnumerable<(string KeyId, string? Base64Key)> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var ring = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (keyId, base64) in keys)
        {
            if (string.IsNullOrWhiteSpace(base64))
            {
                continue;
            }

            if (!KeyIdPattern().IsMatch(keyId))
            {
                throw new InvalidOperationException(
                    $"'{keyId}' is not a valid secret key id. Use up to {ColumnLengths.SecretKeyId} letters, digits, dots, dashes or underscores.");
            }

            ring[keyId] = Decode(keyId, base64.Trim());
        }

        var active = activeKeyId?.Trim();
        if (string.IsNullOrEmpty(active))
        {
            throw new InvalidOperationException(ring.Count == 0
                ? NotConfiguredMessage
                : $"{ActiveKeyIdKey} is not set. Set it to the id of one of the keys under {KeysSection}.");
        }

        if (!ring.ContainsKey(active))
        {
            throw new InvalidOperationException($"{ActiveKeyIdKey} is '{active}', but {KeysSection}:{active} is not set.");
        }

        return new SecretKeyRing(active, ring);
    }

    /// <summary>A new random key, as base64 text.</summary>
    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));

    public bool Has(string keyId) => _keys.ContainsKey(keyId);

    /// <summary>The key with id <paramref name="keyId"/>. A value whose key is not configured cannot be read.</summary>
    internal byte[] Key(string keyId) => _keys.TryGetValue(keyId, out var key)
        ? key
        : throw new InvalidOperationException($"A secret value was encrypted with the key '{keyId}', which is not configured ({KeysSection}:{keyId}).");

    private static byte[] Decode(string keyId, string base64)
    {
        var buffer = new byte[KeyBytes + 1];
        if (!Convert.TryFromBase64String(base64, buffer, out var length) || length != KeyBytes)
        {
            throw new InvalidOperationException($"{KeysSection}:{keyId} must be a base64-encoded {KeyBytes}-byte (256-bit) key.");
        }

        return buffer[..KeyBytes];
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,64}\z")]
    private static partial Regex KeyIdPattern();
}
```

Create `src/Vitals.Data/Secrets/SecretProtector.cs`:

```csharp
using System.Security.Cryptography;
using System.Text;

namespace Vitals.Data.Secrets;

/// <summary>An encrypted secret value, as stored in <c>SecretValues</c>.</summary>
public sealed record EncryptedSecret(byte[] Ciphertext, byte[] Nonce, byte[] Tag, string KeyId);

/// <summary>
/// AES-256-GCM for secret values (spec 4.7). Every encryption uses a new random 12-byte nonce and the active key.
/// The record id and the secret's item id are authenticated with the value, so a stored value only decrypts for the
/// secret it was written for (its field key may change: an upgrade can move a secret to a renamed field).
/// </summary>
public sealed class SecretProtector(SecretKeyRing keys)
{
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    public EncryptedSecret Encrypt(string plaintext, Guid recordId, Guid itemId)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plain.Length];
        var tag = new byte[TagBytes];
        try
        {
            using var aes = new AesGcm(keys.Key(keys.ActiveKeyId), TagBytes);
            aes.Encrypt(nonce, plain, ciphertext, tag, AssociatedData(recordId, itemId));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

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
        var plain = new byte[secret.Ciphertext.Length];
        try
        {
            using var aes = new AesGcm(keys.Key(secret.KeyId), TagBytes);
            aes.Decrypt(secret.Nonce, secret.Ciphertext, secret.Tag, plain, AssociatedData(recordId, itemId));
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new CryptographicException("A stored secret value failed its integrity check, so it cannot be read.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static byte[] AssociatedData(Guid recordId, Guid itemId) => Encoding.ASCII.GetBytes($"vitals-secret-v1:{recordId:N}:{itemId:N}");
}
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 340, Skipped: 0, Total: 340`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Secrets/SecretKeyRing.cs src/Vitals.Data/Secrets/SecretProtector.cs tests/Vitals.Data.Tests/Secrets/SecretKeyRingTests.cs tests/Vitals.Data.Tests/Secrets/SecretProtectorTests.cs
git commit -m "feat(data): AES-256-GCM secret values with rotatable keys from configuration

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: Set, clear and reveal a secret's value

`SecretValueService` works on secrets that are in the record's saved document (the stored document, never the client's), so the editor saves the record first and then stores the value (spec 4.7). Set encrypts and inserts or replaces the row, retrying once when another set or a clear lands at the same moment (Decision 19), then checks again that the secret is still in the document (Decision 18). Clear deletes the row. Reveal decrypts and saves its `Reveal` event before it answers (Decision 17); a value it cannot decrypt is a 409 and the reason goes to the log. None of them loads the record for writing, so its stamp, `UpdatedAt` and archive batch never change. Set and clear refuse archived records; reveal does not (Decision 16). `UnreadableKeysAsync` lists key ids that stored values use but that are not configured; Task 8 warns about them at startup.

`AddVitalsData` registers the key ring (read from configuration when it is first needed), the protector and the service.

**Files:**
- Create: `src/Vitals.Data/Secrets/SecretValueService.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Create (tests): `tests/Vitals.Data.Tests/Secrets/SecretValueServiceTests.cs`
- Modify (tests): `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Secrets/SecretValueServiceTests.cs`:

```csharp
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Secrets;

public sealed class SecretValueServiceTests : RecordTestBase
{
    private const string Password = "Harbor-SFTP-2026!";
    private static readonly Guid SftpId = Guid.Parse("0199b1a0-0000-7000-8000-00000000000a");

    private readonly SecretKeyRing _keys = SecretKeyRing.Create("test", [("test", SecretKeyRing.NewKey())]);

    private SecretValueService Secrets(VitalsDbContext db, SecretKeyRing? keys = null) =>
        new(db, Registry, new SecretProtector(keys ?? _keys), keys ?? _keys, Clock, User, NullLogger<SecretValueService>.Instance);

    /// <summary>A system with a Payroll export feed component whose list of secrets holds svc_harbor_sftp.</summary>
    private async Task<RecordDetails> FeedAsync()
    {
        var system = await CreateSystemAsync();
        return await CreateComponentAsync(system.Id, ComponentInput(valuesJson: $$"""{"secrets":[{"id":"{{SftpId}}","name":"svc_harbor_sftp"}]}"""));
    }

    private async Task<OperationResult<SecretSlot>> SetAsync(Guid recordId, string value = Password, string fieldKey = "secrets", Guid? valueId = null, params IInterceptor[] interceptors)
    {
        await using var db = interceptors.Length == 0 ? Context() : Database.CreateContext(interceptors);
        return await Secrets(db).SetAsync(recordId, fieldKey, valueId ?? SftpId, value);
    }

    private async Task<OperationResult<RevealedSecret>> RevealAsync(Guid recordId, string fieldKey = "secrets", Guid? valueId = null)
    {
        await using var db = Context();
        return await Secrets(db).RevealAsync(recordId, fieldKey, valueId ?? SftpId);
    }

    [Fact]
    public async Task A_value_is_stored_encrypted_and_revealed()
    {
        var feed = await FeedAsync();

        var set = await SetAsync(feed.Id);
        var revealed = await RevealAsync(feed.Id);

        Assert.True(set.IsOk, Describe(set));
        Assert.Equal(new SecretSlot("secrets", SftpId), set.Value);
        Assert.Equal(Password, revealed.Value!.Value);
        await using var db = Database.CreateContext();
        var stored = await db.SecretValues.SingleAsync();
        Assert.Equal((feed.Id, "secrets", SftpId, "test", "Michael Munnis"), (stored.RecordId, stored.FieldKey, stored.ItemId, stored.KeyId, stored.UpdatedBy));
        Assert.NotEqual(Encoding.UTF8.GetBytes(Password), stored.Ciphertext);
    }

    [Fact]
    public async Task Setting_again_replaces_the_value()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);

        await SetAsync(feed.Id, "Rotated-2027!");

        Assert.Equal("Rotated-2027!", (await RevealAsync(feed.Id)).Value!.Value);
        await using var db = Database.CreateContext();
        Assert.Single(await db.SecretValues.ToListAsync());
    }

    [Fact]
    public async Task Clearing_deletes_the_value_and_clearing_again_is_fine()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);

        await using (var db = Context())
        {
            Assert.True((await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId)).IsOk);
            Assert.True((await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId)).IsOk);
        }

        var revealed = await RevealAsync(feed.Id);
        Assert.Equal((OperationStatus.NotFound, SecretValueService.NoValueMessage), (revealed.Status, revealed.Message));
    }

    [Fact]
    public async Task The_secret_must_be_in_the_saved_document()
    {
        var feed = await FeedAsync();

        var unknownItem = await SetAsync(feed.Id, valueId: Guid.NewGuid());
        var notASecret = await SetAsync(feed.Id, fieldKey: "schedule");
        var otherCase = await SetAsync(feed.Id, fieldKey: "Secrets");
        var unknownRecord = await SetAsync(Guid.NewGuid());

        Assert.All([unknownItem, notASecret, otherCase], r => Assert.Equal((OperationStatus.NotFound, SecretValueService.SecretMissingMessage), (r.Status, r.Message)));
        Assert.Equal((OperationStatus.NotFound, SecretValueService.RecordMissingMessage), (unknownRecord.Status, unknownRecord.Message));
        Assert.Equal(SecretValueService.SecretMissingMessage, (await RevealAsync(feed.Id, valueId: Guid.NewGuid())).Message);
    }

    [Fact]
    public async Task A_secret_field_added_to_the_record_only_holds_a_value_too()
    {
        var apiKeyId = Guid.NewGuid();
        var system = await CreateSystemAsync(SystemInput() with
        {
            Document = new()
            {
                Values = Doc($$$"""{"apiKey":{"id":"{{{apiKeyId}}}","name":"Northwind API key"}}""").Values,
                ExtraFields = [new FieldDefinition { Key = "apiKey", Section = "vendor", Label = "API key", Type = "secret" }],
            },
        });

        Assert.True((await SetAsync(system.Id, "nw-live-0042", "apiKey", apiKeyId)).IsOk);
        Assert.Equal("nw-live-0042", (await RevealAsync(system.Id, "apiKey", apiKeyId)).Value!.Value);
    }

    [Theory]
    [InlineData("", "Enter the secret's value. To remove it, clear it instead.")]
    [InlineData(null, "Enter the secret's value. To remove it, clear it instead.")]
    public async Task A_missing_value_is_refused_at_value(string? value, string message)
    {
        var feed = await FeedAsync();
        await using var db = Context();

        var result = await Secrets(db).SetAsync(feed.Id, "secrets", SftpId, value);

        Assert.Equal(new FieldError("value", message), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_value_may_hold_10000_characters_and_no_more()
    {
        var feed = await FeedAsync();

        Assert.True((await SetAsync(feed.Id, new string('k', 10_000))).IsOk);
        Assert.Equal(new FieldError("value", "Use at most 10000 characters."), Assert.Single((await SetAsync(feed.Id, new string('k', 10_001))).Errors));
    }

    [Fact]
    public async Task Archived_records_refuse_changes_but_still_reveal()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
        }

        var set = await SetAsync(feed.Id, "Changed");
        await using var other = Context();
        var cleared = await Secrets(other).ClearAsync(feed.Id, "secrets", SftpId);

        Assert.All([set, cleared], r => Assert.Equal((OperationStatus.Conflict, SecretValueService.ArchivedMessage), (r.Status, r.Message)));
        Assert.Equal(Password, (await RevealAsync(feed.Id)).Value!.Value);
    }

    [Fact]
    public async Task Values_never_touch_the_record()
    {
        var feed = await FeedAsync();
        Clock.Advance(TimeSpan.FromHours(1));

        await SetAsync(feed.Id);
        await using (var db = Context())
        {
            await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId);
        }

        await using var read = Database.CreateContext();
        var stored = await read.Records.SingleAsync(r => r.Id == feed.Id);
        Assert.Equal((feed.ConcurrencyStamp, feed.UpdatedAt, feed.UpdatedBy), (stored.ConcurrencyStamp, stored.UpdatedAt, stored.UpdatedBy));
    }

    [Fact]
    public async Task Set_clear_and_reveal_are_audited_without_the_value()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        await SetAsync(feed.Id, "Rotated-2027!");
        await RevealAsync(feed.Id);
        await using (var db = Context())
        {
            await Secrets(db).ClearAsync(feed.Id, "secrets", SftpId);
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "SecretValue").ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Update, AuditAction.Delete, AuditAction.Reveal], events.Select(e => e.Action).Order());
        Assert.All(events, e => Assert.Equal((feed.Id, User.UserId), (e.RecordId, e.UserId)));
        var reveal = events.Single(e => e.Action == AuditAction.Reveal);
        Assert.Equal($$"""{"fieldKey":"secrets","itemId":"{{SftpId}}","name":"svc_harbor_sftp"}""", reveal.Changes);
        Assert.Contains("\"value\":{\"redacted\":true}", events.Single(e => e.Action == AuditAction.Update).Changes, StringComparison.Ordinal);
        var everything = string.Join(" ", events.Select(e => e.Changes));
        Assert.DoesNotContain(Password, everything, StringComparison.Ordinal);
        Assert.DoesNotContain("Rotated-2027!", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("ciphertext", everything, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nonce", everything, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("keyId", everything, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_value_stored_by_someone_else_at_the_same_moment_is_replaced()
    {
        var feed = await FeedAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Secrets(other).SetAsync(feed.Id, "secrets", SftpId, "Theirs")).IsOk);
        });

        var result = await SetAsync(feed.Id, "Ours", interceptors: rival);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal("Ours", (await RevealAsync(feed.Id)).Value!.Value);
    }

    [Fact]
    public async Task A_value_cleared_by_someone_else_at_the_same_moment_is_stored_again()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "Theirs");
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Secrets(other).ClearAsync(feed.Id, "secrets", SftpId)).IsOk);
        });

        var result = await SetAsync(feed.Id, "Ours", interceptors: rival);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal("Ours", (await RevealAsync(feed.Id)).Value!.Value);
    }

    [Fact]
    public async Task A_value_set_while_the_record_is_saved_without_its_secret_is_not_kept()
    {
        var feed = await FeedAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            var removed = await Records(other).UpdateAsync(feed.Id, Edit(feed) with { Document = Doc("{}") });
            Assert.True(removed.IsOk, Describe(removed));
        });

        var result = await SetAsync(feed.Id, interceptors: rival);

        Assert.Equal((OperationStatus.NotFound, SecretValueService.SecretMissingMessage), (result.Status, result.Message));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.SecretValues.ToListAsync());
    }

    [Fact]
    public async Task A_value_that_cannot_be_read_is_a_conflict_and_nothing_is_revealed()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        var rotated = SecretKeyRing.Create("next", [("next", SecretKeyRing.NewKey())]);

        await using var db = Context();
        var revealed = await Secrets(db, rotated).RevealAsync(feed.Id, "secrets", SftpId);

        Assert.Equal((OperationStatus.Conflict, SecretValueService.UnreadableMessage), (revealed.Status, revealed.Message));
        Assert.DoesNotContain(await AuditEventsAsync(), e => e.Action == AuditAction.Reveal);
    }

    [Fact]
    public async Task Values_whose_key_is_no_longer_configured_are_reported()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id);
        var rotated = SecretKeyRing.Create("next", [("next", SecretKeyRing.NewKey())]);

        await using var db = Database.CreateContext();
        Assert.Empty(await Secrets(db).UnreadableKeysAsync());
        Assert.Equal(new Dictionary<string, int> { ["test"] = 1 }, await Secrets(db, rotated).UnreadableKeysAsync());
    }
}
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
```

with:

```csharp
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
public class DomainServiceRegistrationTests
{
    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .Build();
        return new ServiceCollection()
```

with:

```csharp
public class DomainServiceRegistrationTests
{
    private static ServiceProvider BuildProvider(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        return new ServiceCollection()
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
        Assert.Same(provider.GetRequiredService<AuditInterceptor>(), Assert.Single(interceptors.OfType<AuditInterceptor>()));
    }
}
```

with:

```csharp
        Assert.Same(provider.GetRequiredService<AuditInterceptor>(), Assert.Single(interceptors.OfType<AuditInterceptor>()));
    }

    [Fact]
    public void Secret_values_use_the_configured_keys()
    {
        using var provider = BuildProvider(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", SecretKeyRing.NewKey()));
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SecretValueService>());
        Assert.Equal("k1", provider.GetRequiredService<SecretKeyRing>().ActiveKeyId);
    }

    [Fact]
    public void Without_a_key_the_secret_services_cannot_be_made()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<SecretValueService>());

        Assert.Equal(SecretKeyRing.NotConfiguredMessage, error.Message);
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0246: The type or namespace name 'SecretValueService' could not be found`.

- [ ] **Step 3: Add the service and register it**

Create `src/Vitals.Data/Secrets/SecretValueService.cs`:

```csharp
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Templates;

namespace Vitals.Data.Secrets;

/// <summary>A secret's value, shown to an editor who asked to see it.</summary>
public sealed record RevealedSecret(string Value);

/// <summary>
/// Stored secret values (spec 4.7): set, clear and reveal the value of a secret that is in the record's saved document,
/// as a single secret field or an item of a list of secrets. Values are encrypted by <see cref="SecretProtector"/> and
/// never returned anywhere but <see cref="RevealAsync"/>, which writes a Reveal audit event before it answers. Setting
/// and clearing are audited by the interceptor without the value. None of this touches the record itself: its stamp,
/// UpdatedAt and archive batch stay as they are. Archived records are read-only, but their values can still be revealed.
/// A value set while the record is saved without its secret is removed again, so no value outlives its secret.
/// </summary>
public sealed class SecretValueService(
    VitalsDbContext db,
    FieldTypeRegistry registry,
    SecretProtector protector,
    SecretKeyRing keys,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<SecretValueService> logger)
{
    public const int MaxValueLength = 10_000;
    public const string RecordMissingMessage = "This system or component does not exist.";
    public const string SecretMissingMessage = "This secret is not in the saved record. Save the record first, then set its value.";
    public const string NoValueMessage = "No value is stored for this secret.";
    public const string ArchivedMessage = "This record is archived. Restore it before changing its secrets.";
    public const string UnreadableMessage = "This value cannot be read with the keys the server has. An administrator can find the reason in the server's log.";

    /// <summary>Encrypts and stores the value of the secret <paramref name="valueId"/> in field <paramref name="fieldKey"/>, replacing any value it had.</summary>
    public async Task<OperationResult<SecretSlot>> SetAsync(Guid recordId, string fieldKey, Guid valueId, string? value, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(value))
        {
            return OperationResult<SecretSlot>.Invalid("value", "Enter the secret's value. To remove it, clear it instead.");
        }

        if (value.Length > MaxValueLength)
        {
            return OperationResult<SecretSlot>.Invalid("value", $"Use at most {MaxValueLength} characters.");
        }

        var slot = new SecretSlot(fieldKey, valueId);
        if (await LocateAsync(recordId, slot, changing: true, cancellationToken) is { Refusal: { } refusal })
        {
            return refusal.As<SecretSlot>();
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        for (var attempt = 1; ; attempt++)
        {
            var encrypted = protector.Encrypt(value, recordId, valueId);
            if (await StoredAsync(recordId, slot, cancellationToken) is { } row)
            {
                row.Ciphertext = encrypted.Ciphertext;
                row.Nonce = encrypted.Nonce;
                row.Tag = encrypted.Tag;
                row.KeyId = encrypted.KeyId;
                row.UpdatedAt = now;
                row.UpdatedBy = by;
            }
            else
            {
                db.SecretValues.Add(new SecretValueEntity
                {
                    RecordId = recordId,
                    FieldKey = fieldKey,
                    ItemId = valueId,
                    Ciphertext = encrypted.Ciphertext,
                    Nonce = encrypted.Nonce,
                    Tag = encrypted.Tag,
                    KeyId = encrypted.KeyId,
                    UpdatedAt = now,
                    UpdatedBy = by,
                });
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException) when (attempt == 1)
            {
                // Someone stored a value for this secret at the same moment (the unique index refused this insert), or
                // cleared it (the update found no row): start again from what is stored now, once. A second failure is
                // rethrown.
                db.ChangeTracker.Clear();
            }
        }

        // The record may have been saved without this secret (or upgraded, renaming its field) since it was located:
        // then the value must not outlive it.
        if (await LocateAsync(recordId, slot, changing: false, cancellationToken) is { Refusal: { } gone })
        {
            await DeleteStoredAsync(recordId, slot, cancellationToken);
            return gone.As<SecretSlot>();
        }

        return OperationResult<SecretSlot>.Ok(slot);
    }

    /// <summary>Deletes the stored value, if there is one. The secret itself stays in the document.</summary>
    public async Task<OperationResult<SecretSlot>> ClearAsync(Guid recordId, string fieldKey, Guid valueId, CancellationToken cancellationToken = default)
    {
        var slot = new SecretSlot(fieldKey, valueId);
        if (await LocateAsync(recordId, slot, changing: true, cancellationToken) is { Refusal: { } refusal })
        {
            return refusal.As<SecretSlot>();
        }

        await DeleteStoredAsync(recordId, slot, cancellationToken);
        return OperationResult<SecretSlot>.Ok(slot);
    }

    /// <summary>Decrypts the stored value. A Reveal audit event (who, when, which record and secret) is saved first.</summary>
    public async Task<OperationResult<RevealedSecret>> RevealAsync(Guid recordId, string fieldKey, Guid valueId, CancellationToken cancellationToken = default)
    {
        var slot = new SecretSlot(fieldKey, valueId);
        var located = await LocateAsync(recordId, slot, changing: false, cancellationToken);
        if (located.Refusal is { } refusal)
        {
            return refusal.As<RevealedSecret>();
        }

        if (await StoredAsync(recordId, slot, cancellationToken) is not { } row)
        {
            return OperationResult<RevealedSecret>.NotFound(NoValueMessage);
        }

        string value;
        try
        {
            value = protector.Decrypt(new EncryptedSecret(row.Ciphertext, row.Nonce, row.Tag, row.KeyId), recordId, valueId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or CryptographicException)
        {
            // A key that is no longer configured, or bytes changed in the database. The messages name key ids, never keys.
            logger.LogError(ex, "The value of secret {ItemId} in field {FieldKey} of record {RecordId} could not be read.", valueId, fieldKey, recordId);
            return OperationResult<RevealedSecret>.Conflict(UnreadableMessage);
        }

        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = AuditEntityTypes.SecretValue,
            EntityId = row.Id.ToString(),
            RecordId = recordId,
            Action = AuditAction.Reveal,
            Changes = new JsonObject
            {
                ["fieldKey"] = fieldKey,
                ["itemId"] = valueId.ToString(),
                ["name"] = located.Secret?["name"]?.DeepClone(),
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<RevealedSecret>.Ok(new RevealedSecret(value));
    }

    /// <summary>
    /// Key ids that stored values were encrypted with but that are not configured, with how many values use each. Those
    /// values cannot be revealed until the key is configured again.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, int>> UnreadableKeysAsync(CancellationToken cancellationToken = default)
    {
        var used = await db.SecretValues
            .AsNoTracking()
            .GroupBy(s => s.KeyId)
            .Select(g => new { KeyId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return used.Where(u => !keys.Has(u.KeyId)).ToDictionary(u => u.KeyId, u => u.Count, StringComparer.Ordinal);
    }

    /// <summary>
    /// The record must exist (and, for a change, be active), and the secret must be in its saved document. Reads the
    /// stored document, never the client's.
    /// </summary>
    private async Task<Located> LocateAsync(Guid recordId, SecretSlot slot, bool changing, CancellationToken cancellationToken)
    {
        var record = await db.Records
            .AsNoTracking()
            .Where(r => r.Id == recordId)
            .Select(r => new { r.TemplateId, r.TemplateVersion, r.Document, r.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return new Located(null, new Refusal(OperationStatus.NotFound, RecordMissingMessage));
        }

        if (changing && record.IsArchived)
        {
            return new Located(null, new Refusal(OperationStatus.Conflict, ArchivedMessage));
        }

        var definition = TemplateDefinitionJson.Deserialize(await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == record.TemplateId && v.Version == record.TemplateVersion)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken));
        var document = RecordDocument.FromJson(record.Document);
        return SecretSlots.Locate(document, EffectiveLayout.Build(definition, document), registry, slot) is { } secret
            ? new Located(secret, null)
            : new Located(null, new Refusal(OperationStatus.NotFound, SecretMissingMessage));
    }

    /// <summary>Deletes the stored value of <paramref name="slot"/>, if there is one.</summary>
    private async Task DeleteStoredAsync(Guid recordId, SecretSlot slot, CancellationToken cancellationToken)
    {
        if (await StoredAsync(recordId, slot, cancellationToken) is not { } row)
        {
            return;
        }

        db.SecretValues.Remove(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else deleted it first (a clear, or a save that removed the secret): it is gone either way.
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>The stored row. Field keys are compared exactly in memory: SQL Server would ignore their case.</summary>
    private async Task<SecretValueEntity?> StoredAsync(Guid recordId, SecretSlot slot, CancellationToken cancellationToken) =>
        (await db.SecretValues.Where(s => s.RecordId == recordId && s.ItemId == slot.ValueId).ToListAsync(cancellationToken))
            .SingleOrDefault(s => s.FieldKey == slot.FieldKey);

    private sealed record Located(JsonObject? Secret, Refusal? Refusal);

    private sealed record Refusal(OperationStatus Status, string Message)
    {
        public OperationResult<T> As<T>()
            where T : notnull =>
            Status == OperationStatus.NotFound ? OperationResult<T>.NotFound(Message) : OperationResult<T>.Conflict(Message);
    }
}
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
```

with:

```csharp
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
```

with:

```csharp
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event. The secret
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.TryAddSingleton<AuditInterceptor>();
        services.AddLogging();
```

with:

```csharp
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.TryAddSingleton<AuditInterceptor>();
        services.TryAddSingleton(_ => SecretKeyRing.FromConfiguration(configuration));
        services.TryAddSingleton<SecretProtector>();
        services.AddLogging();
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddScoped<LinkService>();
        services.TryAddScoped<UserPreferencesService>();
        return services;
    }
```

with:

```csharp
        services.TryAddScoped<LinkService>();
        services.TryAddScoped<UserPreferencesService>();
        services.TryAddScoped<SecretValueService>();
        return services;
    }
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 358, Skipped: 0, Total: 358`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Secrets/SecretValueService.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Secrets/SecretValueServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): set, clear and reveal secret values, with the reveal audited

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: Values follow their secrets: read state, removal and renamed fields

Three changes in `RecordService`, all inside the existing save pipeline:
- **Read state.** `DetailsAsync` reads the record's stored slots and builds `RecordDetails.ReadValues`, the values with `hasStoredValue` on every secret (Decision 11). `Document` is unchanged, so saving what was read changes nothing.
- **Removal.** `StoreDocumentAsync` deletes the values whose slots are not in the document it stores, in the same `SaveChanges` as the record (spec 4.4). The interceptor records each as `Delete`.
- **Renamed fields.** `UpgradeTemplateAsync` replaces the Phase 2b hook comment with `RekeySecretsAsync`: values in a field that `TemplateUpgrader` renamed (`RenamedKeys`, old key to new key) move to the new key, labelled `UpgradeTemplate`, before the document is stored, so they are not taken for values whose secrets disappeared (spec 4.3). It runs after the structural check, so a refused upgrade changes nothing.

**Files:**
- Modify: `src/Vitals.Data/Records/RecordModels.cs`, `src/Vitals.Data/Records/RecordService.Details.cs`, `src/Vitals.Data/Records/RecordService.Upgrade.cs`, `src/Vitals.Data/Records/RecordService.cs`
- Create (tests): `tests/Vitals.Data.Tests/Records/RecordServiceSecretTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Records/RecordServiceSecretTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceSecretTests : RecordTestBase
{
    private static readonly Guid SftpId = Guid.Parse("0199b1a0-0000-7000-8000-0000000000a1");
    private static readonly Guid ExportId = Guid.Parse("0199b1a0-0000-7000-8000-0000000000a2");

    /// <summary>Version 2 of the system template adds a text field named like the record's own secret field.</summary>
    private const string VersionWithApiKeyText = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 },
            { "key": "certificates", "section": "vendor", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 30 },
            { "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 },
            { "key": "apiKey", "section": "vendor", "label": "API key reference", "type": "text", "order": 50 }
          ]
        }
        """;

    private readonly SecretKeyRing _keys = SecretKeyRing.Create("test", [("test", SecretKeyRing.NewKey())]);

    private SecretValueService Secrets(VitalsDbContext db) => new(db, Registry, new SecretProtector(_keys), _keys, Clock, User, NullLogger<SecretValueService>.Instance);

    private static string TwoSecrets => $$"""{"secrets":[{"id":"{{SftpId}}","name":"svc_harbor_sftp"},{"id":"{{ExportId}}","name":"svc_payroll_export"}]}""";

    private async Task<RecordDetails> FeedAsync()
    {
        var system = await CreateSystemAsync();
        return await CreateComponentAsync(system.Id, ComponentInput(valuesJson: TwoSecrets));
    }

    private async Task SetAsync(Guid recordId, string fieldKey, Guid valueId, string value)
    {
        await using var db = Context();
        var result = await Secrets(db).SetAsync(recordId, fieldKey, valueId, value);
        Assert.True(result.IsOk, Describe(result));
    }

    private async Task<RecordDetails> GetAsync(Guid id)
    {
        await using var db = Context();
        return (await Records(db).GetAsync(id)).Value!;
    }

    private async Task<RecordDetails> SaveAsync(RecordInput input, Guid id)
    {
        await using var db = Context();
        var result = await Records(db).UpdateAsync(id, input);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    [Fact]
    public async Task The_read_model_says_which_secrets_have_a_stored_value_and_the_document_does_not()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");

        var read = await GetAsync(feed.Id);

        Assert.True(read.ReadValues["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(read.ReadValues["secrets"]![1]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Null(read.Document.Values["secrets"]![0]!["hasStoredValue"]);
    }

    [Fact]
    public async Task A_client_cannot_claim_a_stored_value()
    {
        var feed = await FeedAsync();
        var edit = Edit(feed) with { Document = Doc(TwoSecrets.Replace("\"name\":\"svc_harbor_sftp\"", "\"name\":\"svc_harbor_sftp\",\"hasStoredValue\":true", StringComparison.Ordinal)) };

        var saved = await SaveAsync(edit, feed.Id);

        Assert.False(saved.ReadValues["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        await using var db = Database.CreateContext();
        Assert.DoesNotContain("hasStoredValue", (await db.Records.SingleAsync(r => r.Id == feed.Id)).Document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_secret_removed_from_the_document_loses_its_value_in_the_same_save()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");
        await SetAsync(feed.Id, "secrets", ExportId, "Export-2026!");
        var withValues = await GetAsync(feed.Id);

        await SaveAsync(Edit(withValues) with { Document = Doc($$"""{"secrets":[{"id":"{{ExportId}}","name":"svc_payroll_export"}]}""") }, feed.Id);

        await using var db = Database.CreateContext();
        Assert.Equal([ExportId], await db.SecretValues.Select(s => s.ItemId).ToListAsync());
        var deleted = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "SecretValue" && e.Action == AuditAction.Delete);
        Assert.Equal(feed.Id, deleted.RecordId);
    }

    [Fact]
    public async Task Reordering_secrets_keeps_their_values()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");

        await SaveAsync(Edit(feed) with { Document = Doc($$"""{"secrets":[{"id":"{{ExportId}}","name":"svc_payroll_export"},{"id":"{{SftpId}}","name":"svc_harbor_sftp"}]}""") }, feed.Id);

        await using var db = Database.CreateContext();
        Assert.Equal([SftpId], await db.SecretValues.Select(s => s.ItemId).ToListAsync());
    }

    [Fact]
    public async Task An_upgrade_that_renames_a_record_only_secret_field_moves_its_value()
    {
        var apiKeyId = Guid.NewGuid();
        var system = await CreateSystemAsync(SystemInput() with
        {
            Document = new()
            {
                Values = Doc($$$"""{"apiKey":{"id":"{{{apiKeyId}}}","name":"Northwind API key"}}""").Values,
                ExtraFields = [new FieldDefinition { Key = "apiKey", Section = "vendor", Label = "API key", Type = "secret" }],
            },
        });
        await SetAsync(system.Id, "apiKey", apiKeyId, "nw-live-0042");
        await using (var db = Context())
        {
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, Definition(VersionWithApiKeyText))).IsOk);
        }

        await using (var db = Context())
        {
            var upgraded = await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp);
            Assert.True(upgraded.IsOk, Describe(upgraded));
            Assert.True(upgraded.Value.Record.ReadValues["apiKeyRecord"]!["hasStoredValue"]!.GetValue<bool>());
        }

        await using (var db = Context())
        {
            Assert.Equal("nw-live-0042", (await Secrets(db).RevealAsync(system.Id, "apiKeyRecord", apiKeyId)).Value!.Value);
        }

        var moved = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "SecretValue" && e.Action == AuditAction.UpgradeTemplate);
        Assert.Contains("\"fieldKey\":{\"old\":\"apiKey\",\"new\":\"apiKeyRecord\"}", moved.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Archiving_and_restoring_keep_stored_values()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");

        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
            Assert.True((await Records(db).RestoreAsync(feed.Id)).IsOk);
        }

        Assert.True((await GetAsync(feed.Id)).ReadValues["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS1061: 'RecordDetails' does not contain a definition for 'ReadValues'`.

- [ ] **Step 3: Make values follow their secrets**

In `src/Vitals.Data/Records/RecordModels.cs`, replace:

```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;
```

with:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
```

In `src/Vitals.Data/Records/RecordModels.cs`, replace:

```csharp
    public required int TemplateCurrentVersion { get; init; }

    public required RecordDocument Document { get; init; }

    public required EffectiveLayout Layout { get; init; }
```

with:

```csharp
    public required int TemplateCurrentVersion { get; init; }

    /// <summary>The stored document. Save it back as it is: it never holds <c>hasStoredValue</c>.</summary>
    public required RecordDocument Document { get; init; }

    /// <summary>
    /// <see cref="RecordDocument.Values"/> as readers see them: every secret value carries <c>hasStoredValue</c>, true
    /// when a value is stored for it (spec 4.4). For read models only.
    /// </summary>
    public required JsonObject ReadValues { get; init; }

    public required EffectiveLayout Layout { get; init; }
```

In `src/Vitals.Data/Records/RecordService.Details.cs`, replace:

```csharp
        var ids = names.Keys.ToList();
        var watches = await db.ExpiryWatches.AsNoTracking().Where(w => ids.Contains(w.RecordId)).ToListAsync(cancellationToken);
        var ownEntries = await db.KnowledgeEntries.CountAsync(k => k.RecordId == record.Id, cancellationToken);
        var componentEntries = belowIds.Count == 0 ? 0 : await db.KnowledgeEntries.CountAsync(k => belowIds.Contains(k.RecordId), cancellationToken);
```

with:

```csharp
        var ids = names.Keys.ToList();
        var watches = await db.ExpiryWatches.AsNoTracking().Where(w => ids.Contains(w.RecordId)).ToListAsync(cancellationToken);
        var stored = await db.SecretValues
            .AsNoTracking()
            .Where(s => s.RecordId == record.Id)
            .Select(s => new { s.FieldKey, s.ItemId })
            .ToListAsync(cancellationToken);
        var ownEntries = await db.KnowledgeEntries.CountAsync(k => k.RecordId == record.Id, cancellationToken);
        var componentEntries = belowIds.Count == 0 ? 0 : await db.KnowledgeEntries.CountAsync(k => belowIds.Contains(k.RecordId), cancellationToken);
```

In `src/Vitals.Data/Records/RecordService.Details.cs`, replace:

```csharp
            TemplateCurrentVersion = template.CurrentVersion,
            Document = document,
            Layout = layout,
            MissingRequired = MissingRequired(layout, document),
```

with:

```csharp
            TemplateCurrentVersion = template.CurrentVersion,
            Document = document,
            ReadValues = SecretSlots.WithStoredState(document.Values, layout, registry, stored.Select(s => new SecretSlot(s.FieldKey, s.ItemId)).ToHashSet()),
            Layout = layout,
            MissingRequired = MissingRequired(layout, document),
```

In `src/Vitals.Data/Records/RecordService.Upgrade.cs`, replace:

```csharp
        var upgraded = TemplateUpgrader.Upgrade(RecordDocument.FromJson(record.Document), from, to);

        // Phase 4: SecretValues rows of the fields in upgraded.RenamedKeys (old key → new key) are re-keyed here, in
        // this same SaveChanges (spec 4.3). Until then no secret values are stored, so nothing needs re-keying.

        // The upgraded document is also the "previous" one: values this build cannot understand are carried forward
        // from it, including any the upgrader moved to a renamed record-only field.
```

with:

```csharp
        var upgraded = TemplateUpgrader.Upgrade(RecordDocument.FromJson(record.Document), from, to);

        // The upgraded document is also the "previous" one: values this build cannot understand are carried forward
        // from it, including any the upgrader moved to a renamed record-only field.
```

In `src/Vitals.Data/Records/RecordService.Upgrade.cs`, replace:

```csharp
        }

        record.TemplateVersion = template.CurrentVersion;
        await StoreDocumentAsync(record, processed.Document, to, context, cancellationToken);
```

with:

```csharp
        }

        // Stored secret values follow their secrets to the fields the upgrade renamed (spec 4.3), before the document is
        // stored, so the values of renamed secrets are not taken for values whose secrets disappeared.
        await RekeySecretsAsync(record.Id, upgraded.RenamedKeys, cancellationToken);
        record.TemplateVersion = template.CurrentVersion;
        await StoreDocumentAsync(record, processed.Document, to, context, cancellationToken);
```

In `src/Vitals.Data/Records/RecordService.Upgrade.cs`, replace:

```csharp
        return OperationResult<UpgradeOutcome>.Ok(new UpgradeOutcome(await DetailsAsync(id, cancellationToken), processed.Errors));
    }
}
```

with:

```csharp
        return OperationResult<UpgradeOutcome>.Ok(new UpgradeOutcome(await DetailsAsync(id, cancellationToken), processed.Errors));
    }

    /// <summary>Moves the stored values of renamed fields to their new keys, in the same SaveChanges as the record.</summary>
    private async Task RekeySecretsAsync(Guid recordId, IReadOnlyDictionary<string, string> renamedKeys, CancellationToken cancellationToken)
    {
        if (renamedKeys.Count == 0)
        {
            return;
        }

        foreach (var value in await db.SecretValues.Where(s => s.RecordId == recordId).ToListAsync(cancellationToken))
        {
            if (renamedKeys.TryGetValue(value.FieldKey, out var newKey))
            {
                value.FieldKey = newKey;
                db.Audit.Label(value, AuditAction.UpgradeTemplate);
            }
        }
    }
}
```

In `src/Vitals.Data/Records/RecordService.cs`, replace:

```csharp
    /// Stores a processed document and rebuilds the record's projection rows. The old rows are deleted and the new
    /// ones added through the change tracker, so they are written in the same SaveChanges (one transaction) as the record.
    /// </summary>
    private async Task StoreDocumentAsync(
```

with:

```csharp
    /// Stores a processed document and rebuilds the record's projection rows. The old rows are deleted and the new
    /// ones added through the change tracker, so they are written in the same SaveChanges (one transaction) as the record.
    /// A stored secret value whose secret is no longer in the document is deleted with them (spec 4.4).
    /// </summary>
    private async Task StoreDocumentAsync(
```

In `src/Vitals.Data/Records/RecordService.cs`, replace:

```csharp
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));
    }
```

with:

```csharp
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));

        var secrets = SecretSlots.Find(document, EffectiveLayout.Build(definition, document), registry).ToHashSet();
        var values = await db.SecretValues.Where(s => s.RecordId == record.Id).ToListAsync(cancellationToken);
        db.SecretValues.RemoveRange(values.Where(v => !secrets.Contains(new SecretSlot(v.FieldKey, v.ItemId))));
    }
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 364, Skipped: 0, Total: 364`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Records/RecordModels.cs src/Vitals.Data/Records/RecordService.Details.cs src/Vitals.Data/Records/RecordService.Upgrade.cs src/Vitals.Data/Records/RecordService.cs tests/Vitals.Data.Tests/Records/RecordServiceSecretTests.cs
git commit -m "feat(data): secret values follow their secrets: read state, removal and renamed fields

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: The secret key at startup

`SecretKeySetup.Resolve` is the first step of `InitializeVitalsAsync`, so the key is settled before migrations (spec 3) and never while the build writes the OpenAPI document (`InitializeVitalsAsync` is skipped then). In Development with no secret key setting at all, it creates a key in this project's user-secrets (the new `UserSecretsId` in `Vitals.Api.csproj`), adds it to the running configuration and logs the key id and the file. Everywhere else a missing or malformed key stops startup, logged as Critical with the message that says what to set (Decision 14). After migrations, `WarnAboutUnreadableValuesAsync` warns about stored values whose key is no longer configured.

The test factory supplies a fixed in-memory key (`Secrets:ActiveKeyId=test`), so no test host ever writes user-secrets; the tests that need no key blank it out. The development key file is tested on a temporary path.

**Files:**
- Create: `src/Vitals.Api/Hosting/SecretKeySetup.cs`
- Modify: `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Vitals.Api.csproj`
- Create (tests): `tests/Vitals.Api.Tests/SecretKeyStartupTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`, replace:

```xml
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
```

with:

```xml
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Testing" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, and a rate limit high enough never to get in a test's way.
/// </summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
```

with:

```csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), and a rate limit high enough never to get
/// in a test's way.
/// </summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
    public const string AdminPassword = "Test-Admin-Pass1";
    public const string UserPassword = "Test-User-Pass1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
```

with:

```csharp
    public const string AdminPassword = "Test-Admin-Pass1";
    public const string UserPassword = "Test-User-Pass1";
    public const string SecretKeyId = "test";

    /// <summary>A fixed 32-byte key, so every test host can read what another one stored in a shared file database.</summary>
    public static readonly string SecretKey = Convert.ToBase64String(Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Api:Limits:UnsafeRequestsPerWindow", "100000");
    }
}
```

with:

```csharp
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Api:Limits:UnsafeRequestsPerWindow", "100000");
        builder.UseSetting("Secrets:ActiveKeyId", SecretKeyId);
        builder.UseSetting($"Secrets:Keys:{SecretKeyId}", SecretKey);
    }
}
```

Create `tests/Vitals.Api.Tests/SecretKeyStartupTests.cs`:

```csharp
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Core.Fields;
using Vitals.Data.Records;
using Vitals.Data.Secrets;

namespace Vitals.Api.Tests;

public class SecretKeyStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>The factory's test key switched off: a blank key and no active key id.</summary>
    private static readonly (string, string?)[] NoKey = [("Secrets:ActiveKeyId", ""), ($"Secrets:Keys:{VitalsApiFactory.SecretKeyId}", "")];

    private WebApplicationFactory<Program> Hosted(string environment, LogCollector logs, params (string Key, string? Value)[] settings) => factory
        .With(settings)
        .WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
        });

    [Theory]
    [InlineData("Production")]
    [InlineData("Testing")]
    public void Outside_development_a_missing_key_stops_startup_with_a_clear_message(string environment)
    {
        var logs = new LogCollector();

        var error = Assert.Throws<InvalidOperationException>(() => Hosted(environment, logs, NoKey).CreateClient());

        Assert.Equal(SecretKeyRing.NotConfiguredMessage, error.Message);
        var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
        Assert.Equal(StartupWork.LoggerName, critical.Category);
        Assert.Contains("Secrets:ActiveKeyId", critical.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_malformed_key_stops_startup_without_echoing_it()
    {
        var logs = new LogCollector();

        var error = Assert.Throws<InvalidOperationException>(() =>
            Hosted("Production", logs, ($"Secrets:Keys:{VitalsApiFactory.SecretKeyId}", "dG9vLXNob3J0")).CreateClient());

        Assert.Equal("Secrets:Keys:test must be a base64-encoded 32-byte (256-bit) key.", error.Message);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains("dG9vLXNob3J0", StringComparison.Ordinal));
    }

    [Fact]
    public void The_configured_key_is_used_and_nothing_is_written_to_user_secrets()
    {
        var logs = new LogCollector();

        var ring = Hosted("Development", logs).Services.GetRequiredService<SecretKeyRing>();

        Assert.Equal(VitalsApiFactory.SecretKeyId, ring.ActiveKeyId);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains("user-secrets", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_development_without_any_key_setting_creates_a_key()
    {
        static IConfiguration Settings(params (string, string?)[] values) =>
            new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Item1, v.Item2))).Build();

        Assert.True(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment(Environments.Development), Settings()));
        Assert.False(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment(Environments.Production), Settings()));
        Assert.False(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment("Testing"), Settings()));
        Assert.False(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment(Environments.Development), Settings(("Secrets:ActiveKeyId", "k1"))));
    }

    [Fact]
    public void The_development_key_is_written_into_the_user_secrets_file_beside_what_it_holds()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "usersecrets", "secrets.json");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, """{ "ConnectionStrings:Vitals": "Data Source=mine.db" }""");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 4, 9, 0, 0, TimeSpan.Zero));

            var (written, created) = SecretKeySetup.EnsureDevelopmentKey(file, clock);

            Assert.True(created);
            var stored = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            Assert.Equal("Data Source=mine.db", stored["ConnectionStrings:Vitals"]!.GetValue<string>());
            Assert.Equal("dev-20261004", stored["Secrets:ActiveKeyId"]!.GetValue<string>());
            Assert.Equal(written["Secrets:Keys:dev-20261004"], stored["Secrets:Keys:dev-20261004"]!.GetValue<string>());
            Assert.Equal("dev-20261004", SecretKeyRing.FromConfiguration(new ConfigurationBuilder().AddJsonFile(file).Build()).ActiveKeyId);
            Assert.Equal(["secrets.json"], Directory.GetFiles(Path.GetDirectoryName(file)!).Select(Path.GetFileName));
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_key_already_in_the_file_is_used_and_not_replaced()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "secrets.json");
        try
        {
            var (first, _) = SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System);

            var (second, created) = SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System);

            Assert.False(created);
            Assert.Equal(first, second);
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void An_unreadable_user_secrets_file_is_reported_and_left_alone()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "secrets.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, "{ not json");

            var error = Assert.Throws<InvalidOperationException>(() => SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System));

            Assert.StartsWith($"The user-secrets file {file} could not be read", error.Message, StringComparison.Ordinal);
            Assert.Equal("{ not json", File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_api_keeps_its_development_key_in_its_own_user_secrets()
    {
        var file = SecretKeySetup.UserSecretsFile();

        Assert.Equal("secrets.json", Path.GetFileName(file));
        Assert.Equal("d2930d78-3c30-4f3e-8d5e-ff201e34f9f6", Path.GetFileName(Path.GetDirectoryName(file)));
    }

    [Fact]
    public async Task Values_whose_key_is_no_longer_configured_are_reported_at_startup()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={path};Pooling=False");
        try
        {
            await using (var before = factory.With(database))
            {
                await StoreAValueAsync(before);
            }

            var logs = new LogCollector();
            await using var after = factory.With(database, ("Secrets:ActiveKeyId", "next"), ("Secrets:Keys:next", SecretKeyRing.NewKey()), ($"Secrets:Keys:{VitalsApiFactory.SecretKeyId}", ""))
                .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
            _ = after.Services;

            var warning = Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("secret values", StringComparison.Ordinal));
            Assert.Equal(StartupWork.LoggerName, warning.Category);
            Assert.Equal(
                "1 stored secret values were encrypted with keys that are not configured (test). They cannot be revealed until those keys are configured again under Secrets:Keys.",
                warning.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task StoreAValueAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        using var scope = host.Services.CreateScope();
        var valueId = Guid.CreateVersion7();
        var created = await scope.ServiceProvider.GetRequiredService<RecordService>().CreateSystemAsync(new RecordInput
        {
            Name = "Harbor HR",
            TypeCode = "Vended",
            ClassCode = "A",
            TemplateId = templates.System,
            Document = new()
            {
                Values = JsonNode.Parse($$$"""{"apiKey":{"id":"{{{valueId}}}","name":"Northwind API key"}}""")!.AsObject(),
                ExtraFields = [new FieldDefinition { Key = "apiKey", Section = "vendor", Label = "API key", Type = "secret" }],
            },
        });
        Assert.True(created.IsOk);
        Assert.True((await scope.ServiceProvider.GetRequiredService<SecretValueService>().SetAsync(created.Value.Id, "apiKey", valueId, "nw-live-0042")).IsOk);
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Vitals.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: the build fails with `error CS0103: The name 'SecretKeySetup' does not exist in the current context`.

- [ ] **Step 3: Resolve the key at startup**

In `src/Vitals.Api/Vitals.Api.csproj`, replace:

```xml
    <!-- Build-time OpenAPI document (spec 3), for client type generation without a running API. -->
    <OpenApiDocumentsDirectory>$(MSBuildThisFileDirectory)../../artifacts/openapi</OpenApiDocumentsDirectory>
  </PropertyGroup>
  <ItemGroup>
```

with:

```xml
    <!-- Build-time OpenAPI document (spec 3), for client type generation without a running API. -->
    <OpenApiDocumentsDirectory>$(MSBuildThisFileDirectory)../../artifacts/openapi</OpenApiDocumentsDirectory>
    <!-- Development keeps its secret key here (spec 4.7); it is created on the first run. -->
    <UserSecretsId>d2930d78-3c30-4f3e-8d5e-ff201e34f9f6</UserSecretsId>
  </PropertyGroup>
  <ItemGroup>
```

Create `src/Vitals.Api/Hosting/SecretKeySetup.cs`:

```csharp
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration.UserSecrets;
using Vitals.Data.Secrets;

namespace Vitals.Api.Hosting;

/// <summary>
/// The secret key at startup (spec 3 and 4.7), before migrations:
/// <list type="bullet">
/// <item>Development with no secret key settings at all: a new key is written to this project's user-secrets and used
/// at once, and the log says so (never the key itself).</item>
/// <item>Everywhere else, including Testing: the keys must be configured. A missing or malformed key stops startup
/// with a message that names the setting to fix.</item>
/// </list>
/// After migrations, stored values whose key is not configured are reported as a warning: they cannot be revealed
/// until their key is configured again.
/// </summary>
public static class SecretKeySetup
{
    /// <summary>The id of a new development key: dev-yyyyMMdd.</summary>
    public static string DevelopmentKeyId(TimeProvider clock) => $"dev-{clock.GetUtcNow():yyyyMMdd}";

    /// <summary>True only in Development, and only when no secret key setting is present.</summary>
    public static bool ShouldCreateDevelopmentKey(IHostEnvironment environment, IConfiguration configuration) =>
        environment.IsDevelopment() && !SecretKeyRing.IsConfigured(configuration);

    /// <summary>
    /// Creates the development key when <see cref="ShouldCreateDevelopmentKey"/> says so, then reads and checks the keys.
    /// A problem is logged as Critical and stops startup.
    /// </summary>
    public static SecretKeyRing Resolve(WebApplication app, ILogger logger)
    {
        try
        {
            if (ShouldCreateDevelopmentKey(app.Environment, app.Configuration))
            {
                var file = UserSecretsFile();
                var (settings, created) = EnsureDevelopmentKey(file, app.Services.GetRequiredService<TimeProvider>());
                ((IConfigurationBuilder)app.Configuration).AddInMemoryCollection(settings);
                logger.LogInformation(
                    created
                        ? "Created the development secret key '{KeyId}' in user-secrets ({File}). Secret values stored in this development database can only be read with it."
                        : "Using the development secret key '{KeyId}' that another VITALS process created in user-secrets ({File}).",
                    settings[SecretKeyRing.ActiveKeyIdKey],
                    file);
            }

            return app.Services.GetRequiredService<SecretKeyRing>();
        }
        catch (InvalidOperationException ex)
        {
            logger.LogCritical(ex, "The secret key is not configured correctly, so VITALS cannot start. {Problem}", ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Makes sure the user-secrets file at <paramref name="file"/> holds a development key, and returns the key settings
    /// it holds. A new key, made the active one, is written only when the file has none; a second VITALS process starting
    /// at the same moment waits for the first and takes its key. The file keeps whatever else it holds and is replaced in
    /// one step. On Linux and macOS it is readable by its owner only from the moment it exists, and a folder created for
    /// it is the owner's only.
    /// </summary>
    public static (Dictionary<string, string?> Settings, bool Created) EnsureDevelopmentKey(string file, TimeProvider clock)
    {
        var folder = Path.GetDirectoryName(file)!;
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        using var gate = Lock(file + ".lock");
        var secrets = Read(file);
        if (Configured(secrets) is { } existing)
        {
            return (existing, false);
        }

        var keyId = DevelopmentKeyId(clock);
        var settings = new Dictionary<string, string?>
        {
            [SecretKeyRing.ActiveKeyIdKey] = keyId,
            [$"{SecretKeyRing.KeysSection}:{keyId}"] = SecretKeyRing.NewKey(),
        };
        foreach (var (key, value) in settings)
        {
            secrets[key] = value;
        }

        var written = Path.Combine(folder, $"secrets.{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        try
        {
            using (var stream = new FileStream(written, options))
            {
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(secrets, new JsonSerializerOptions { WriteIndented = true }));
            }

            File.Move(written, file, overwrite: true);
        }
        finally
        {
            File.Delete(written);
        }

        return (settings, true);
    }

    /// <summary>This project's user-secrets file (from its UserSecretsId), where <c>dotnet user-secrets</c> keeps its settings.</summary>
    public static string UserSecretsFile()
    {
        var id = typeof(SecretKeySetup).Assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId
            ?? throw new InvalidOperationException("Vitals.Api has no UserSecretsId, so no development secret key can be created. Configure Secrets:ActiveKeyId and Secrets:Keys instead.");
        return PathHelper.GetSecretsPathFromSecretsId(id);
    }

    private static JsonObject Read(string file)
    {
        try
        {
            return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new JsonException("Not a JSON object.") : [];
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"The user-secrets file {file} could not be read, so no development secret key was created. Fix or delete it.", ex);
        }
    }

    /// <summary>The active key id and its key, when the file already holds both (flat keys, as <c>dotnet user-secrets</c> writes them).</summary>
    private static Dictionary<string, string?>? Configured(JsonObject secrets)
    {
        var keyId = secrets[SecretKeyRing.ActiveKeyIdKey]?.GetValue<string>();
        var keyName = $"{SecretKeyRing.KeysSection}:{keyId}";
        return string.IsNullOrWhiteSpace(keyId) || string.IsNullOrWhiteSpace(secrets[keyName]?.GetValue<string>())
            ? null
            : new Dictionary<string, string?> { [SecretKeyRing.ActiveKeyIdKey] = keyId, [keyName] = secrets[keyName]!.GetValue<string>() };
    }

    /// <summary>An exclusive lock on <paramref name="path"/>, waiting up to 10 seconds for another process to let go.</summary>
    private static FileStream Lock(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (IOException) when (attempt < 100)
            {
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>Warns about stored values that were encrypted with a key that is no longer configured.</summary>
    public static async Task WarnAboutUnreadableValuesAsync(IServiceProvider services, ILogger logger)
    {
        var unreadable = await services.GetRequiredService<SecretValueService>().UnreadableKeysAsync();
        if (unreadable.Count > 0)
        {
            logger.LogWarning(
                "{Count} stored secret values were encrypted with keys that are not configured ({KeyIds}). They cannot be revealed until those keys are configured again under Secrets:Keys.",
                unreadable.Values.Sum(),
                string.Join(", ", unreadable.Keys.Order(StringComparer.Ordinal)));
        }
    }
}
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the database (kept alive when in memory, its folder
    /// created when it is a SQLite file), migrations, the roles, then the admin account. The secret key (Phase 4) and
    /// reference and sample data (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
```

with:

```csharp
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the secret key (created in Development when there is
    /// none), the database (kept alive when in memory, its folder created when it is a SQLite file), migrations, the
    /// roles, the admin account, then a warning about stored secret values whose key is gone. Reference and sample data
    /// (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        WarnWhenNotServedOverHttps(app, logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
```

with:

```csharp
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        WarnWhenNotServedOverHttps(app, logger);
        SecretKeySetup.Resolve(app, logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
```

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

```csharp
        await IdentitySeeding.EnsureRolesAsync(services);
        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
    }
```

with:

```csharp
        await IdentitySeeding.EnsureRolesAsync(services);
        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 465, Skipped: 0, Total: 465`.

- [ ] **Step 5: Watch Development create its key, away from your own user-secrets**

Run the built API twice in Development with `HOME` pointing at a scratch folder, so the key lands there and not in your profile. The first run creates the key; the second reads it from user-secrets:

```bash
rm -rf /tmp/vitals-home /tmp/vitals-keycheck.db
mkdir -p /tmp/vitals-home
for run in 1 2; do
  (cd src/Vitals.Api && HOME=/tmp/vitals-home ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5199 ConnectionStrings__Vitals="Data Source=/tmp/vitals-keycheck.db" dotnet bin/Debug/net10.0/Vitals.Api.dll > /tmp/vitals-keycheck-$run.log 2>&1 &)
  for i in $(seq 1 60); do curl -s -o /dev/null http://localhost:5199/api/v1/health && break; sleep 1; done
  echo "run $run: created=$(grep -c 'Created the development secret key' /tmp/vitals-keycheck-$run.log) listening=$(grep -c 'Now listening' /tmp/vitals-keycheck-$run.log)"
  pkill -f "net10.0/Vitals.Api.dll"; sleep 2
done
ls -l /tmp/vitals-home/.microsoft/usersecrets/d2930d78-3c30-4f3e-8d5e-ff201e34f9f6/secrets.json | cut -c1-10
rm -rf /tmp/vitals-home /tmp/vitals-keycheck.db /tmp/vitals-keycheck-1.log /tmp/vitals-keycheck-2.log
```

Expected:

```
run 1: created=1 listening=1
run 2: created=0 listening=1
-rw-------
```

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Hosting/SecretKeySetup.cs src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/Vitals.Api.csproj tests/Vitals.Api.Tests/SecretKeyStartupTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj
git commit -m "feat(api): the secret key is checked at startup, and Development creates one in user-secrets

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: The secret endpoints, and `hasStoredValue` in record reads

Three endpoints in their own file, all `CanEdit`, on the `/api/v1` group, so the antiforgery token and the role checks apply as everywhere else (Decision 16). Each is one service call mapped by `ApiResults`. Reveal sets `Cache-Control: no-store`, so no browser or proxy keeps the value. `RecordResponse.Values` becomes `RecordDetails.ReadValues`, so every record read says `hasStoredValue`. The tests create systems with record-only secret fields (a single secret and a list of secrets), so the shared reference data stays as it is. The last test reads every log category at Trace level and checks that the value appears in none of them.

**Files:**
- Create: `src/Vitals.Api/Contracts/SecretContracts.cs`, `src/Vitals.Api/Endpoints/SecretEndpoints.cs`
- Modify: `src/Vitals.Api/Contracts/RecordContracts.cs`, `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/SecretEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/SecretEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SecretEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string Value = "Northwind-API-7f3a9c";

    [Fact]
    public async Task An_editor_stores_a_value_reads_that_it_is_stored_and_reveals_it()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();

        var set = await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });

        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        Assert.True(read["values"]!["apiKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(read["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Equal(system.Stamp(), read.Stamp());
        var reveal = await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null);
        Assert.Equal(HttpStatusCode.OK, reveal.StatusCode);
        Assert.Equal(Value, (await reveal.JsonAsync())["value"]!.GetValue<string>());
        Assert.True(reveal.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task A_list_item_holds_a_value_and_clearing_it_removes_the_value()
    {
        var (editor, system, _, sftp) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "secrets", sftp), new { value = Value });

        var cleared = await editor.Client.DeleteAsync(Url(system, "secrets", sftp));

        Assert.Equal(HttpStatusCode.NoContent, cleared.StatusCode);
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        Assert.False(read["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Equal(
            "No value is stored for this secret.",
            await (await editor.Client.PostAsync($"{Url(system, "secrets", sftp)}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task A_secret_that_is_not_in_the_saved_record_is_not_found()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        const string missing = "This secret is not in the saved record. Save the record first, then set its value.";

        Assert.Equal(missing, await (await editor.Client.PutAsJsonAsync(Url(system, "apiKey", Guid.NewGuid()), new { value = Value })).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(missing, await (await editor.Client.PutAsJsonAsync(Url(system, "vendorName", apiKey), new { value = Value })).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(missing, await (await editor.Client.DeleteAsync(Url(system, "apiKey", Guid.NewGuid()))).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(
            "This system or component does not exist.",
            await (await editor.Client.PostAsync($"/api/v1/records/{Guid.NewGuid()}/secrets/apiKey/{apiKey}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_empty_or_missing_value_is_a_validation_problem()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();

        var errors = await (await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = "" })).ErrorsAsync();
        var missing = await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { });

        Assert.Equal(["Enter the secret's value. To remove it, clear it instead."], errors["value"]);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task Readers_can_do_nothing_with_values_and_editors_need_the_antiforgery_token()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync(Url(system, "apiKey", apiKey))).StatusCode);
        editor.SendXsrfHeader = false;
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Administrators_can_reveal()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        var admin = await ApiSession.AdminAsync(factory);

        var reveal = await admin.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null);

        Assert.Equal(Value, (await reveal.JsonAsync())["value"]!.GetValue<string>());
    }

    [Fact]
    public async Task Archived_records_refuse_changes_but_values_can_still_be_revealed()
    {
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");
        const string archived = "This record is archived. Restore it before changing its secrets.";

        Assert.Equal(archived, await (await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = "x" })).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(archived, await (await editor.Client.DeleteAsync(Url(system, "apiKey", apiKey))).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).StatusCode);
    }

    [Fact]
    public async Task A_save_ignores_has_stored_value_and_removing_a_secret_deletes_its_value()
    {
        var (editor, system, _, sftp) = await SystemWithSecretsAsync();
        await editor.Client.PutAsJsonAsync(Url(system, "secrets", sftp), new { value = Value });
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        var update = RecordApi.UpdateOf(read);
        update["values"]!["apiKey"]!["hasStoredValue"] = true;
        update["values"]!["secrets"] = new JsonArray();

        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();

        Assert.False(saved["values"]!["apiKey"]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Null(saved["values"]!["secrets"]);
        var restored = RecordApi.UpdateOf(saved);
        restored["values"]!["secrets"] = new JsonArray(new JsonObject { ["id"] = sftp, ["name"] = "svc_harbor_sftp" });
        var again = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", restored)).JsonAsync();
        Assert.False(again["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Equal(
            "No value is stored for this secret.",
            await (await editor.Client.PostAsync($"{Url(system, "secrets", sftp)}/reveal", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task The_value_never_appears_in_record_reads_or_in_the_logs()
    {
        var logs = new LogCollector();
        // Every category at every level, so request, EF and app logging would all show a leak.
        var traced = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs).AddFilter<LogCollector>(null, LogLevel.Trace)));
        var (editor, system, apiKey, _) = await SystemWithSecretsAsync(traced);

        await editor.Client.PutAsJsonAsync(Url(system, "apiKey", apiKey), new { value = Value });
        var revealed = await (await editor.Client.PostAsync($"{Url(system, "apiKey", apiKey)}/reveal", content: null)).JsonAsync();
        var read = await editor.Client.GetStringAsync($"/api/v1/systems/{system.Id()}");

        Assert.Equal(Value, revealed["value"]!.GetValue<string>());
        Assert.DoesNotContain(Value, read, StringComparison.Ordinal);
        Assert.Contains(logs.Entries, e => e.Category.StartsWith("Microsoft.EntityFrameworkCore.Database.Command", StringComparison.Ordinal));
        Assert.Contains(logs.Entries, e => e.Category.StartsWith("Microsoft.AspNetCore.Hosting", StringComparison.Ordinal) && e.Level == LogLevel.Information);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(Value, StringComparison.Ordinal) || (e.Exception?.ToString().Contains(Value, StringComparison.Ordinal) ?? false));
    }

    private static string Url(JsonObject system, string fieldKey, Guid valueId) => $"/api/v1/records/{system.Id()}/secrets/{fieldKey}/{valueId}";

    /// <summary>A system with two record-only secret fields: a single secret (apiKey) and a list of secrets (secrets).</summary>
    private async Task<(ApiSession Editor, JsonObject System, Guid ApiKey, Guid Sftp)> SystemWithSecretsAsync(WebApplicationFactory<Program>? host = null)
    {
        host ??= factory;
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var (apiKey, sftp) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var request = RecordApi.NewSystem(templates.System);
        request["values"] = new JsonObject
        {
            ["apiKey"] = new JsonObject { ["id"] = apiKey, ["name"] = "Northwind API key" },
            ["secrets"] = new JsonArray(new JsonObject { ["id"] = sftp, ["name"] = "svc_harbor_sftp" }),
        };
        request["extraFields"] = new JsonArray(
            new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" },
            new JsonObject { ["key"] = "secrets", ["section"] = "vendor", ["label"] = "Secrets", ["type"] = "list", ["settings"] = new JsonObject { ["itemType"] = "secret" } });
        var created = await editor.Client.PostAsJsonAsync("/api/v1/systems", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (editor, await created.JsonAsync(), apiKey, sftp);
    }
}
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "GET api/v1/settings", Policies.CanRead },
        { "PUT api/v1/settings", Policies.CanAdminister },
    };
```

with:

```csharp
        { "GET api/v1/settings", Policies.CanRead },
        { "PUT api/v1/settings", Policies.CanAdminister },
        { "PUT api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}", Policies.CanEdit },
        { "DELETE api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}", Policies.CanEdit },
        { "POST api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}/reveal", Policies.CanEdit },
    };
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", "204")]
    [InlineData("/api/v1/links/{id}", "delete", "204")]
    public void Operations_without_a_body_answer_204(string path, string method, string status)
    {
```

with:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", "204")]
    [InlineData("/api/v1/links/{id}", "delete", "204")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "put", "204")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", "204")]
    public void Operations_without_a_body_answer_204(string path, string method, string status)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/settings", "get", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/settings", "put", "#/components/schemas/SettingsResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
    {
```

with:

```csharp
    [InlineData("/api/v1/settings", "get", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/settings", "put", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", "#/components/schemas/RevealedSecretResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/settings", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/settings", "put", new[] { "400", "401", "403", "409", "429" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
```

with:

```csharp
    [InlineData("/api/v1/settings", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/settings", "put", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", new[] { "400", "401", "403", "404", "429" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("LookupValueRequest", new[] { "code", "label", "sortOrder", "isActive", "reviewCycleDays", "inverseLabel" })]
    [InlineData("UpdateSettingsRequest", new[] { "defaultReviewCycleDays", "expiryReminderWindows", "expectedVersion" })]
    public void Requests_require_exactly_the_members_a_client_must_send(string schema, string[] members)
    {
```

with:

```csharp
    [InlineData("LookupValueRequest", new[] { "code", "label", "sortOrder", "isActive", "reviewCycleDays", "inverseLabel" })]
    [InlineData("UpdateSettingsRequest", new[] { "defaultReviewCycleDays", "expiryReminderWindows", "expectedVersion" })]
    [InlineData("SetSecretValueRequest", new[] { "value" })]
    public void Requests_require_exactly_the_members_a_client_must_send(string schema, string[] members)
    {
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 19, Passed: 465, Skipped: 0, Total: 484`: the nine `SecretEndpointsTests`, the three new rows of the policy table and the seven new `BuildTimeDocumentTests` rows.

- [ ] **Step 3: Add the contracts and the endpoints**

Create `src/Vitals.Api/Contracts/SecretContracts.cs`:

```csharp
using Vitals.Data.Secrets;

namespace Vitals.Api.Contracts;

/// <summary>The value to store for a secret (error key <c>value</c>). Up to 10,000 characters, kept exactly as sent.</summary>
public sealed record SetSecretValueRequest
{
    public required string Value { get; init; }
}

/// <summary>A revealed secret value. Revealing is audited; the response is never cached.</summary>
public sealed record RevealedSecretResponse(string Value)
{
    public static RevealedSecretResponse From(RevealedSecret secret) => new(secret.Value);
}
```

Create `src/Vitals.Api/Endpoints/SecretEndpoints.cs`:

```csharp
using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Secrets;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Secret values (spec 4.7). The secret must already be in the record's saved document, as a secret field or an item of
/// a list of secrets; <c>valueId</c> is its <c>id</c>. Editors and administrators set, clear and reveal; readers can do
/// none of these. None of them changes the record's stamp, so an open edit still saves.
/// </summary>
public static class SecretEndpoints
{
    public static RouteGroupBuilder MapSecretEndpoints(this RouteGroupBuilder api)
    {
        var secret = api.MapGroup("/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}")
            .WithTags("Secrets")
            .RequireAuthorization(Policies.CanEdit);

        secret.MapPut("", async (Guid recordId, string fieldKey, Guid valueId, SetSecretValueRequest request, SecretValueService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.SetAsync(recordId, fieldKey, valueId, request.Value, cancellationToken)))
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("SetSecretValue")
            .WithSummary("Encrypts and stores the secret's value, replacing any it had. Save the record first: the secret must be in its saved document.");

        secret.MapDelete("", async (Guid recordId, string fieldKey, Guid valueId, SecretValueService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.ClearAsync(recordId, fieldKey, valueId, cancellationToken)))
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ClearSecretValue")
            .WithSummary("Deletes the secret's stored value. The secret itself stays in the record.");

        secret.MapPost("/reveal", async (Guid recordId, string fieldKey, Guid valueId, SecretValueService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
                // Never kept by a browser or a proxy.
                response.Headers.CacheControl = "no-store";
                response.Headers[HeaderNames.Pragma] = "no-cache";
                return ApiResults.Ok(await service.RevealAsync(recordId, fieldKey, valueId, cancellationToken), RevealedSecretResponse.From);
            })
            .Produces<RevealedSecretResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("RevealSecretValue")
            .WithSummary("The secret's value. Every reveal is audited with who, when, the record and the secret. Archived records can still be revealed.");

        return api;
    }
}
```

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp
    public required IReadOnlyList<LayoutSectionResponse> Layout { get; init; }

    /// <summary>Values keyed by field key.</summary>
    public required JsonObject Values { get; init; }
```

with:

```csharp
    public required IReadOnlyList<LayoutSectionResponse> Layout { get; init; }

    /// <summary>
    /// Values keyed by field key. Each secret value carries <c>hasStoredValue</c> (true when a value is stored for it);
    /// the server ignores it when a save sends it back.
    /// </summary>
    public required JsonObject Values { get; init; }
```

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp
        TemplateCurrentVersion = record.TemplateCurrentVersion,
        Layout = record.Layout.Sections.Select(LayoutSectionResponse.From).ToList(),
        Values = record.Document.Values,
        ExtraSections = record.Document.ExtraSections.Select(SectionDefinitionResponse.From).ToList(),
        ExtraFields = record.Document.ExtraFields.Select(FieldDefinitionResponse.From).ToList(),
```

with:

```csharp
        TemplateCurrentVersion = record.TemplateCurrentVersion,
        Layout = record.Layout.Sections.Select(LayoutSectionResponse.From).ToList(),
        Values = record.ReadValues,
        ExtraSections = record.Document.ExtraSections.Select(SectionDefinitionResponse.From).ToList(),
        ExtraFields = record.Document.ExtraFields.Select(FieldDefinitionResponse.From).ToList(),
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapLinkEndpoints();
api.MapReferenceDataEndpoints();

app.Run();
```

with:

```csharp
api.MapLinkEndpoints();
api.MapReferenceDataEndpoints();
api.MapSecretEndpoints();

app.Run();
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 484, Skipped: 0, Total: 484`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Contracts/RecordContracts.cs src/Vitals.Api/Contracts/SecretContracts.cs src/Vitals.Api/Endpoints/SecretEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/SecretEndpointsTests.cs
git commit -m "feat(api): set, clear and reveal secret values; records show hasStoredValue

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: Reading the audit log

`AuditService` reads events newest first, one page at a time (`At` descending, `Id` only to break ties). `ListForRecordAsync` is a record's history (404 for an unknown record; archived records have history too). `SearchAsync` filters by entity type and action names (ignoring case; an unknown name is a 400 that lists the valid ones), entity id (a Guid in any case), record, acting user, and a time range (`from` inclusive, `to` exclusive, UTC). `Changes` comes back as a JSON object. The two endpoints follow the 3b conventions: `GET records/{recordId}/audit` for every reader, `GET audit` for administrators (Decision 9).

**Files:**
- Create: `src/Vitals.Api/Contracts/AuditContracts.cs`, `src/Vitals.Api/Endpoints/AuditEndpoints.cs`, `src/Vitals.Data/Audit/AuditService.cs`
- Modify: `src/Vitals.Api/Program.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Create (tests): `tests/Vitals.Api.Tests/AuditEndpointsTests.cs`, `tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs`:

```csharp
using Vitals.Core.Fields;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

public sealed class AuditServiceTests : RecordTestBase
{
    /// <summary>Harbor HR created now, renamed an hour later and reviewed an hour after that.</summary>
    private async Task<Guid> HistoryAsync()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, Edit(system) with { Name = "Harbor HR Cloud" })).IsOk);
        }

        Clock.Advance(TimeSpan.FromHours(1));
        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(system.Id, "Checked.")).IsOk);
        }

        return system.Id;
    }

    [Fact]
    public async Task A_records_history_is_newest_first_one_page_at_a_time()
    {
        var id = await HistoryAsync();
        await using var db = Database.CreateContext();

        var first = (await new AuditService(db).ListForRecordAsync(id, 1, 2)).Value!;
        var second = (await new AuditService(db).ListForRecordAsync(id, 2, 2)).Value!;

        Assert.Equal(4, first.Total);
        Assert.Equal([AuditAction.Review, AuditAction.Review], first.Items.Select(e => e.Action));
        Assert.Equal([AuditAction.Update, AuditAction.Create], second.Items.Select(e => e.Action));
        Assert.Equal("Harbor HR Cloud", second.Items[0].Changes["name"]!["new"]!.GetValue<string>());
        Assert.Equal(TestData.Now.AddHours(1), second.Items[0].At);
    }

    [Fact]
    public async Task An_unknown_record_has_no_history()
    {
        await using var db = Database.CreateContext();

        var result = await new AuditService(db).ListForRecordAsync(Guid.NewGuid(), 1, 25);

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (result.Status, result.Message));
    }

    [Fact]
    public async Task The_log_is_filtered_by_every_filter_given()
    {
        var id = await HistoryAsync();
        await using var db = Database.CreateContext();
        var audit = new AuditService(db);

        async Task<IReadOnlyList<AuditEventDetails>> Search(AuditQuery query) => (await audit.SearchAsync(query with { PageSize = 200 })).Value!.Items;

        Assert.Equal(3, (await Search(new AuditQuery(EntityType: "system", RecordId: id))).Count);
        Assert.Equal([AuditAction.Update], (await Search(new AuditQuery(EntityType: "System", Action: "update"))).Select(e => e.Action));
        Assert.Single(await Search(new AuditQuery(EntityId: id.ToString().ToUpperInvariant(), Action: "CREATE")));
        Assert.Equal([AuditAction.Update], (await Search(new AuditQuery(RecordId: id, From: TestData.Now.AddMinutes(30), To: TestData.Now.AddMinutes(90)))).Select(e => e.Action));
        Assert.All(await Search(new AuditQuery(UserId: User.UserId)), e => Assert.Equal("Michael Munnis", e.UserName));
        Assert.Empty(await Search(new AuditQuery(UserId: Guid.NewGuid())));
        Assert.Equal(2, (await Search(new AuditQuery(RecordId: id, From: TestData.Now.AddHours(2)))).Count);
    }

    [Fact]
    public async Task Bad_filters_are_reported_at_their_names()
    {
        await using var db = Database.CreateContext();

        var result = await new AuditService(db).SearchAsync(new AuditQuery(Page: 0, PageSize: 201, EntityType: "Widget", Action: "Peek", From: TestData.Now, To: TestData.Now));

        Assert.Equal(["page", "pageSize", "entityType", "action", "to"], result.Errors.Select(e => e.Path));
        Assert.Contains(new FieldError("action", "Use one of: create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset."), result.Errors);
    }
}
```

Create `tests/Vitals.Api.Tests/AuditEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class AuditEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_reader_reads_a_records_history_newest_first()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["values"] = new JsonObject { ["vendorName"] = "Northwind" };
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var history = (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/audit"))!;

        Assert.Equal(2, history["total"]!.GetValue<int>());
        var items = history["items"]!.AsArray();
        Assert.Equal(["update", "create"], items.Select(i => i!["action"]!.GetValue<string>()));
        Assert.All(items, i => Assert.Equal(("System", system.Id()), (i!["entityType"]!.GetValue<string>(), i["recordId"]!.GetValue<Guid>())));
        Assert.EndsWith("(test)", items[0]!["userName"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("Northwind", items[0]!["changes"]!["document"]!["values"]!["vendorName"]!["new"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_reveal_shows_in_the_history_without_the_value()
    {
        var (editor, system) = await SystemAsync(withSecret: true);
        var secretId = system["values"]!["apiKey"]!["id"]!.GetValue<Guid>();
        var url = $"/api/v1/records/{system.Id()}/secrets/apiKey/{secretId}";
        await editor.Client.PutAsJsonAsync(url, new { value = "Marker-Value-91c2" });
        await editor.Client.PostAsync($"{url}/reveal", content: null);

        var history = await editor.Client.GetStringAsync($"/api/v1/records/{system.Id()}/audit");

        var items = JsonNode.Parse(history)!["items"]!.AsArray();
        var reveal = Assert.Single(items, i => i!["action"]!.GetValue<string>() == "reveal")!;
        Assert.Equal(("SecretValue", "apiKey", "Northwind API key"), (reveal["entityType"]!.GetValue<string>(), reveal["changes"]!["fieldKey"]!.GetValue<string>(), reveal["changes"]!["name"]!.GetValue<string>()));
        Assert.Single(items, i => i!["action"]!.GetValue<string>() == "create" && i["entityType"]!.GetValue<string>() == "SecretValue");
        Assert.DoesNotContain("Marker-Value-91c2", history, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_administrators_read_the_whole_log_and_it_is_filtered()
    {
        var (editor, system) = await SystemAsync();
        var admin = await ApiSession.AdminAsync(factory);

        var forbidden = await editor.Client.GetAsync("/api/v1/audit");
        var found = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=system&action=CREATE&recordId={system.Id()}&from=2000-01-01T00:00:00Z"))!;

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var created = Assert.Single(found["items"]!.AsArray())!;
        Assert.Equal(("create", system.Id().ToString()), (created["action"]!.GetValue<string>(), created["entityId"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Bad_filters_and_unknown_records_are_refused()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var errors = await (await admin.Client.GetAsync("/api/v1/audit?pageSize=500&entityType=Widget&action=peek&from=2026-10-04T00:00:00Z&to=2026-10-03T00:00:00Z")).ErrorsAsync();

        Assert.Equal(["action", "entityType", "pageSize", "to"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("This system or component does not exist.", await (await admin.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/audit")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(HttpStatusCode.Unauthorized, (await new ApiSession(factory).Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/audit")).StatusCode);
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync(bool withSecret = false)
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var request = RecordApi.NewSystem(templates.System);
        if (withSecret)
        {
            request["values"] = new JsonObject { ["apiKey"] = new JsonObject { ["name"] = "Northwind API key" } };
            request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" });
        }

        var created = await editor.Client.PostAsJsonAsync("/api/v1/systems", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (editor, await created.JsonAsync());
    }
}
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "DELETE api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}", Policies.CanEdit },
        { "POST api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}/reveal", Policies.CanEdit },
    };
```

with:

```csharp
        { "DELETE api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}", Policies.CanEdit },
        { "POST api/v1/records/{recordId:guid}/secrets/{fieldKey}/{valueId:guid}/reveal", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/audit", Policies.CanRead },
        { "GET api/v1/audit", Policies.CanAdminister },
    };
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/settings", "put", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", "#/components/schemas/RevealedSecretResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
    {
```

with:

```csharp
    [InlineData("/api/v1/settings", "put", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", "#/components/schemas/RevealedSecretResponse")]
    [InlineData("/api/v1/records/{recordId}/audit", "get", "#/components/schemas/PagedResultOfAuditEventResponse")]
    [InlineData("/api/v1/audit", "get", "#/components/schemas/PagedResultOfAuditEventResponse")]
    public void Success_responses_name_their_schema(string path, string method, string schema)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", new[] { "400", "401", "403", "404", "429" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/secrets/{fieldKey}/{valueId}/reveal", "post", new[] { "400", "401", "403", "404", "429" })]
    [InlineData("/api/v1/records/{recordId}/audit", "get", new[] { "400", "401", "403", "404" })]
    [InlineData("/api/v1/audit", "get", new[] { "400", "401", "403" })]
    public void Operations_list_the_problems_they_can_answer(string path, string method, string[] statuses)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/systems")]
    public void Paging_parameters_are_plain_integers(string path)
    {
```

with:

```csharp
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/systems")]
    [InlineData("/api/v1/audit")]
    [InlineData("/api/v1/records/{recordId}/audit")]
    public void Paging_parameters_are_plain_integers(string path)
    {
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
    {
```

with:

```csharp
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    [InlineData("AuditAction", new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
    {
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the build fails with `error CS0246: The type or namespace name 'AuditService' could not be found`.

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 13, Passed: 484, Skipped: 0, Total: 497`: the four `AuditEndpointsTests`, the two new policy rows and seven new `BuildTimeDocumentTests` rows.

- [ ] **Step 3: Add the service and the endpoints**

Create `src/Vitals.Data/Audit/AuditService.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Audit;

/// <summary>
/// Filters for the audit log (<c>GET audit</c>). Every filter is optional. <see cref="EntityType"/> and
/// <see cref="Action"/> are names, matched ignoring case; <see cref="UserId"/> is the acting user; <see cref="From"/> is
/// inclusive and <see cref="To"/> exclusive, both UTC.
/// </summary>
public sealed record AuditQuery(
    int Page = 1,
    int PageSize = 25,
    string? EntityType = null,
    string? EntityId = null,
    Guid? RecordId = null,
    Guid? UserId = null,
    string? Action = null,
    DateTime? From = null,
    DateTime? To = null);

/// <summary>An audit event as readers see it: <see cref="Changes"/> is the event's JSON (see <see cref="AuditEventEntity.Changes"/>).</summary>
public sealed record AuditEventDetails(
    Guid Id,
    DateTime At,
    Guid? UserId,
    string UserName,
    string EntityType,
    string EntityId,
    Guid? RecordId,
    AuditAction Action,
    JsonObject Changes);

/// <summary>
/// Reads the audit log (spec 4.8): a record's history, and the whole log filtered, newest first and one page at a time.
/// Events are kept for good: there is no retention period yet.
/// </summary>
public sealed class AuditService(VitalsDbContext db)
{
    public const int MaxPageSize = 200;

    private static readonly string[] EntityTypes =
    [
        AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.Template, AuditEntityTypes.TemplateVersion,
        AuditEntityTypes.KnowledgeEntry, AuditEntityTypes.Review, AuditEntityTypes.Link, AuditEntityTypes.Attachment,
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole,
    ];

    /// <summary>The events of one system or component (archived or not), newest first.</summary>
    public async Task<OperationResult<PagedResult<AuditEventDetails>>> ListForRecordAsync(Guid recordId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!await db.Records.AnyAsync(r => r.Id == recordId, cancellationToken))
        {
            return OperationResult<PagedResult<AuditEventDetails>>.NotFound("This system or component does not exist.");
        }

        return await SearchAsync(new AuditQuery(page, pageSize, RecordId: recordId), cancellationToken);
    }

    /// <summary>The events that match every filter in <paramref name="query"/>, newest first.</summary>
    public async Task<OperationResult<PagedResult<AuditEventDetails>>> SearchAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        string? entityType = null;
        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            entityType = EntityTypes.FirstOrDefault(t => t.Equals(query.EntityType.Trim(), StringComparison.OrdinalIgnoreCase));
            if (entityType is null)
            {
                errors.Add(new FieldError("entityType", $"Use one of: {string.Join(", ", EntityTypes)}."));
            }
        }

        AuditAction? action = null;
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var name = Enum.GetNames<AuditAction>().FirstOrDefault(n => n.Equals(query.Action.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                errors.Add(new FieldError("action", $"Use one of: {string.Join(", ", Enum.GetNames<AuditAction>().Select(JsonNamingPolicy.CamelCase.ConvertName))}."));
            }
            else
            {
                action = Enum.Parse<AuditAction>(name);
            }
        }

        var from = Utc(query.From);
        var to = Utc(query.To);
        if (from is not null && to is not null && from >= to)
        {
            errors.Add(new FieldError("to", "Use a time after the start time."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<AuditEventDetails>>.Invalid(errors);
        }

        var events = db.AuditEvents.AsNoTracking();
        if (entityType is not null)
        {
            events = events.Where(e => e.EntityType == entityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            // Guids are stored in their lower-case form; anything else (a setting key, a composite key) exactly.
            var entityId = Guid.TryParse(query.EntityId.Trim(), out var guid) ? guid.ToString() : query.EntityId.Trim();
            events = events.Where(e => e.EntityId == entityId);
        }

        if (query.RecordId is { } recordId)
        {
            events = events.Where(e => e.RecordId == recordId);
        }

        if (query.UserId is { } userId)
        {
            events = events.Where(e => e.UserId == userId);
        }

        if (action is { } wanted)
        {
            events = events.Where(e => e.Action == wanted);
        }

        if (from is { } start)
        {
            events = events.Where(e => e.At >= start);
        }

        if (to is { } end)
        {
            events = events.Where(e => e.At < end);
        }

        var total = await events.CountAsync(cancellationToken);
        var page = await events
            .OrderByDescending(e => e.At)
            .ThenByDescending(e => e.Id)
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return OperationResult<PagedResult<AuditEventDetails>>.Ok(new PagedResult<AuditEventDetails>(page.Select(ToDetails).ToList(), total, query.Page, query.PageSize));
    }

    private static DateTime? Utc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
    };

    private static AuditEventDetails ToDetails(AuditEventEntity e) =>
        new(e.Id, e.At, e.UserId, e.UserName, e.EntityType, e.EntityId, e.RecordId, e.Action, Parse(e.Changes));

    private static JsonObject Parse(string changes)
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
}
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddScoped<UserPreferencesService>();
        services.TryAddScoped<SecretValueService>();
        return services;
    }
```

with:

```csharp
        services.TryAddScoped<UserPreferencesService>();
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        return services;
    }
```

Create `src/Vitals.Api/Contracts/AuditContracts.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>
/// One audit event (spec 4.8). <see cref="Changes"/> holds, for each changed property, its <c>old</c> and <c>new</c>
/// value (only <c>new</c> when something was created, only <c>old</c> when it was deleted); <c>{ "redacted": true }</c>
/// for a password or a secret value, whose values are never recorded; and for a record's <c>document</c>, the field
/// keys whose values changed. A reveal records the secret's <c>fieldKey</c>, <c>itemId</c> and <c>name</c>.
/// </summary>
/// <param name="UserId">The acting user, or null when VITALS acted on its own (startup, sign-in lockouts).</param>
/// <param name="EntityId">The entity's key as text; a composite key is joined with '/' (<c>{templateId}/{version}</c>).</param>
/// <param name="RecordId">The system or component the entity belongs to, if any.</param>
public sealed record AuditEventResponse(
    Guid Id,
    DateTime At,
    Guid? UserId,
    string UserName,
    string EntityType,
    string EntityId,
    Guid? RecordId,
    AuditAction Action,
    JsonObject Changes)
{
    public static AuditEventResponse From(AuditEventDetails e) =>
        new(e.Id, e.At, e.UserId, e.UserName, e.EntityType, e.EntityId, e.RecordId, e.Action, e.Changes);

    public static PagedResult<AuditEventResponse> Page(PagedResult<AuditEventDetails> page) =>
        new(page.Items.Select(From).ToList(), page.Total, page.Page, page.PageSize);
}
```

Create `src/Vitals.Api/Endpoints/AuditEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Audit;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>
/// The audit log (spec 4.8, 5), newest first: a record's history for every reader, and the whole log, filtered, for
/// administrators. The history view arrives with sub-project 6.
/// </summary>
public static class AuditEndpoints
{
    public static RouteGroupBuilder MapAuditEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/records/{recordId:guid}/audit", async (Guid recordId, AuditService audit, CancellationToken cancellationToken, int page = 1, int pageSize = 25) =>
                ApiResults.Ok(await audit.ListForRecordAsync(recordId, page, pageSize, cancellationToken), AuditEventResponse.Page))
            .WithTags("Audit")
            .Produces<PagedResult<AuditEventResponse>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListRecordAudit")
            .WithSummary("A system's or component's history, newest first: its own changes and those of its knowledge entries, reviews, outgoing links, attachments and secret values (never the values).");

        api.MapGet("/audit", async (
                    AuditService audit,
                    CancellationToken cancellationToken,
                    int page = 1,
                    int pageSize = 25,
                    string? entityType = null,
                    string? entityId = null,
                    Guid? recordId = null,
                    Guid? userId = null,
                    string? action = null,
                    DateTime? from = null,
                    DateTime? to = null) =>
                ApiResults.Ok(
                    await audit.SearchAsync(new AuditQuery(page, pageSize, entityType, entityId, recordId, userId, action, from, to), cancellationToken),
                    AuditEventResponse.Page))
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<PagedResult<AuditEventResponse>>()
            .ProducesValidationProblem()
            .WithName("SearchAudit")
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset), from (inclusive) and to (exclusive), in UTC.");

        return api;
    }
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapReferenceDataEndpoints();
api.MapSecretEndpoints();

app.Run();
```

with:

```csharp
api.MapReferenceDataEndpoints();
api.MapSecretEndpoints();
api.MapAuditEndpoints();

app.Run();
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 368, Skipped: 0, Total: 368`.

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 497, Skipped: 0, Total: 497`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Contracts/AuditContracts.cs src/Vitals.Api/Endpoints/AuditEndpoints.cs src/Vitals.Api/Program.cs src/Vitals.Data/Audit/AuditService.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Api.Tests/AuditEndpointsTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs
git commit -m "feat(api,data): read a record's history and the whole audit log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 11: Accounts, roles and password resets in the audit log

The interceptor already records accounts and role assignments (Task 2). These tests pin what an administrator sees through `GET audit`: a new account with its roles and a redacted password, role changes and deactivation, a lockout recorded as the system's own action, and nothing for failed sign-ins or sign-outs. One change makes them all pass: `UserAdministration.ResetPasswordAsync` labels the account `PasswordReset` before Identity saves the new hash, so every reset is easy to find (Decision 2). The design log's "audit must record every reset" is met here.

**Files:**
- Modify: `src/Vitals.Api/Users/UserAdministration.cs`
- Create (tests): `tests/Vitals.Api.Tests/UserAuditTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/UserAuditTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class UserAuditTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_new_account_is_recorded_with_its_roles_and_never_its_password()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var me = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!;
        var userName = FactoryExtensions.NewUserName("audit");

        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "Jordan Lee", password = VitalsApiFactory.UserPassword, roles = new[] { "Editor" } })).JsonAsync();

        var account = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={created.Id()}"))!;
        Assert.Equal(("create", me.Id()), (account["action"]!.GetValue<string>(), account["userId"]!.GetValue<Guid>()));
        var changes = account["changes"]!.AsObject();
        Assert.Equal(userName, changes["userName"]!["new"]!.GetValue<string>());
        Assert.True(changes["password"]!["redacted"]!.GetValue<bool>());
        Assert.All(new[] { "passwordHash", "securityStamp", "normalizedUserName" }, name => Assert.False(changes.ContainsKey(name), name));
        var role = Assert.Single(await EventsAsync(admin, "entityType=UserRole"), e => e!["entityId"]!.GetValue<string>().StartsWith($"{created.Id()}/", StringComparison.Ordinal))!;
        Assert.Equal(("create", "Editor"), (role["action"]!.GetValue<string>(), role["changes"]!["role"]!["new"]!.GetValue<string>()));
        Assert.DoesNotContain(await HashOfAsync(userName), await admin.Client.GetStringAsync("/api/v1/audit?pageSize=200"), StringComparison.Ordinal);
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
    }

    [Fact]
    public async Task Every_password_reset_is_recorded_as_a_password_reset()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reset"), "Reader");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "A-New-Password-42" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "Another-Password-43" })).StatusCode);

        var resets = await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=passwordReset");
        Assert.Equal(2, resets.Count);
        Assert.All(resets, e => Assert.True(e!["changes"]!["password"]!["redacted"]!.GetValue<bool>()));
        Assert.DoesNotContain(await HashOfAsync(user.UserName!), await admin.Client.GetStringAsync($"/api/v1/audit?entityId={user.Id}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_lockout_is_recorded_but_failed_sign_ins_and_sign_outs_are_not()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("lock"), "Reader");
        var signedIn = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await signedIn.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);
        var stranger = await ApiSession.StartAsync(factory);
        for (var attempt = 1; attempt < 5; attempt++)
        {
            await stranger.LoginAsync(user.UserName!, "Wrong-Password-1");
        }

        Assert.Empty(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"));
        await stranger.LoginAsync(user.UserName!, "Wrong-Password-1");

        var locked = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"))!;
        Assert.NotNull(locked["changes"]!["lockoutEnd"]!["new"]);
        Assert.Equal("System", locked["userName"]!.GetValue<string>());
        Assert.Null(locked["userId"]);
    }

    private static async Task<List<JsonNode?>> EventsAsync(ApiSession admin, string query) =>
        [.. (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?pageSize=200&{query}"))!["items"]!.AsArray()];

    private async Task<string> HashOfAsync(string userName)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByNameAsync(userName))!.PasswordHash!;
    }
}
```

- [ ] **Step 2: Run the tests and see them fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 1, Passed: 500, Skipped: 0, Total: 501`: `Every_password_reset_is_recorded_as_a_password_reset` (the reset is recorded as `update`). The other three already pass.

- [ ] **Step 3: Label password resets**

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

```csharp
/// <summary>
/// Administrators manage local accounts (spec 5, Users). Users are never deleted, only deactivated, and VITALS always
/// keeps at least one active Administrator. Each change runs in one transaction, and updates run one at a time.
/// </summary>
public sealed class UserAdministration(UserManager<VitalsUser> users, VitalsDbContext db, TimeProvider time)
```

with:

```csharp
/// <summary>
/// Administrators manage local accounts (spec 5, Users). Users are never deleted, only deactivated, and VITALS always
/// keeps at least one active Administrator. Each change runs in one transaction, and updates run one at a time. The
/// audit interceptor records every change to an account and its roles, never a password or its hash.
/// </summary>
public sealed class UserAdministration(UserManager<VitalsUser> users, VitalsDbContext db, TimeProvider time)
```

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

```csharp
    }

    /// <summary>Sets a new password, ends the user's sessions and clears any lockout.</summary>
    public async Task<OperationResult<Guid>> ResetPasswordAsync(Guid id, string? newPassword, CancellationToken cancellationToken = default)
    {
```

with:

```csharp
    }

    /// <summary>
    /// Sets a new password, ends the user's sessions and clears any lockout. An administrator can take over an account
    /// this way, so every reset is audited as PasswordReset (without the password or its hash).
    /// </summary>
    public async Task<OperationResult<Guid>> ResetPasswordAsync(Guid id, string? newPassword, CancellationToken cancellationToken = default)
    {
```

In `src/Vitals.Api/Users/UserAdministration.cs`, replace:

```csharp
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, newPassword);
        if (!reset.Succeeded)
```

with:

```csharp
        var token = await users.GeneratePasswordResetTokenAsync(user);
        db.Audit.Label(user, AuditAction.PasswordReset);
        var reset = await users.ResetPasswordAsync(user, token, newPassword);
        if (!reset.Succeeded)
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 501, Skipped: 0, Total: 501`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Users/UserAdministration.cs tests/Vitals.Api.Tests/UserAuditTests.cs
git commit -m "feat(api): every password reset is audited as a password reset

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 12: README, a clean build and a real end-to-end run

The README explains the development key, how to set keys outside Development and rotate them, the secret endpoints and the audit log. Then everything is built and tested from clean, and a real run stores, reads and reveals a secret value and reads the record's history.

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Document secrets and the audit log**

In `README.md`, replace:

```markdown
The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with an empty database, stop the API and delete the `App_Data` folder.

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:
```

with:

```markdown
The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with an empty database, stop the API and delete the `App_Data` folder.

The first run also creates the key that secret values are encrypted with, and stores it in your user-secrets for this project (`dotnet user-secrets list --project src/Vitals.Api` shows it). The log says so once: `Created the development secret key 'dev-…' in user-secrets`. Secret values in the development database can only be read with that key, so keep it while you keep the database.

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:
```

In `README.md`, replace:

```markdown
A save (`PUT systems/{id}`) sends the whole record back with the `concurrencyStamp` it read. If someone else saved in between, the answer is 409 with `currentConcurrencyStamp`, and nothing is saved. The API reference (`/scalar`) lists every endpoint with its request and response.

## Configuration
```

with:

````markdown
A save (`PUT systems/{id}`) sends the whole record back with the `concurrencyStamp` it read. If someone else saved in between, the answer is 409 with `currentConcurrencyStamp`, and nothing is saved. The API reference (`/scalar`) lists every endpoint with its request and response.

## Secrets and the audit log

A secret field (or a list of secrets) holds a description in the record: name, used by, location, owner and expiry. The value itself is stored separately, encrypted, and only for a secret that is already in the saved record. Continuing the script above, with a new system that has a list of secrets of its own:

```bash
SYSTEM=$(send $B/systems -d "{\"name\":\"Payroll\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\",\"values\":{\"secrets\":[{\"name\":\"svc_harbor_sftp\"}]},\"extraFields\":[{\"key\":\"secrets\",\"section\":\"overview\",\"label\":\"Secrets\",\"type\":\"list\",\"settings\":{\"itemType\":\"secret\"}}]}")
ID=$(echo "$SYSTEM" | jq -r .id); SECRET=$(echo "$SYSTEM" | jq -r '.values.secrets[0].id')
send -X PUT $B/records/$ID/secrets/secrets/$SECRET -d '{"value":"an example password"}'
send -X POST $B/records/$ID/secrets/secrets/$SECRET/reveal
curl -sk -b jar $B/records/$ID/audit | jq '.items[] | {at, userName, action, entityType}'
```

Record reads show `hasStoredValue` on each secret, never the value. Editors and administrators set, clear and reveal values; readers cannot. Every reveal is recorded in the audit log with who, when, the record and the secret.

Every change to records, templates, knowledge entries, reviews, links, secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's history, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`. Events are kept for good: there is no retention period yet.

## Configuration
````

In `README.md`, replace:

```markdown
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.
```

with:

```markdown
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.
```

In `README.md`, replace:

```markdown
- Persist the ASP.NET Core data protection keys (for example in a shared folder or in the database). Without that, every restart, and every second instance, signs everyone out and invalidates antiforgery tokens.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.

## Test
```

with:

```markdown
- Persist the ASP.NET Core data protection keys (for example in a shared folder or in the database). Without that, every restart, and every second instance, signs everyone out and invalidates antiforgery tokens.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys.

## Test
```

In `README.md`, replace:

```markdown
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
```

with:

```markdown
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values and the audit log). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
```

- [ ] **Step 2: Build and test from clean**

```bash
dotnet clean Vitals.slnx
```

Run: `dotnet build Vitals.slnx`
Expected: `Build succeeded.`, `0 Warning(s)` and `0 Error(s)`

Run: `dotnet test Vitals.slnx`
Expected: `Passed: 429, Skipped: 0, Total: 429`, `Passed: 368, Skipped: 0, Total: 368` and `Passed: 501, Skipped: 0, Total: 501` for `Vitals.Core.Tests` (423 at the start), `Vitals.Data.Tests` (299) and `Vitals.Api.Tests` (455).

No database files or test folders are left behind by the build or the tests:

Run: `find . -name '*.db' -not -path './.git/*' -not -path './src/Vitals.Api/App_Data/*' | wc -l | tr -d ' ' && ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected:

```
0
0
```

- [ ] **Step 3: Exercise secrets and the audit log on the running API**

Stop any API you are running first: this run uses port 5180, and the last step stops every `src/Vitals.Api` process. Start the API with the `http` profile on a database of its own, with a secret key in environment variables, so the run starts empty, leaves the development database alone and writes nothing to your user-secrets:

```bash
rm -f /tmp/vitals-smoke.db /tmp/vitals.jar
export Secrets__ActiveKeyId=smoke Secrets__Keys__smoke=$(openssl rand -base64 32)
ConnectionStrings__Vitals="Data Source=/tmp/vitals-smoke.db" dotnet run --project src/Vitals.Api --launch-profile http > /tmp/vitals-api.log 2>&1 &
for i in $(seq 1 90); do curl -s -o /dev/null http://localhost:5180/api/v1/health && break; sleep 1; done
grep -E "Created the administrator|Now listening|secret key" /tmp/vitals-api.log
```

Expected (no line about a development secret key: the key came from the environment):

```
      Created the administrator account 'admin'.
      Now listening on: http://localhost:5180
```

Sign in as `admin`, add the lookups a system needs and a template with a list of secrets, create a system with one secret, store its value, read the record, reveal the value and read the record's history:

```bash
B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals.jar; }
send() { curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -o /dev/null -w "antiforgery %{http_code}\n" $B/auth/antiforgery
send -o /dev/null -w "login %{http_code}\n" $B/auth/login -d '{"userName":"admin","password":"Vitals-Admin-1"}'
send -X PUT -o /dev/null -w "system types %{http_code}\n" $B/lookups/SystemType -d '{"expectedVersion":0,"values":[{"code":"Vended","label":"Vended","sortOrder":10,"isActive":true,"reviewCycleDays":null,"inverseLabel":null}]}'
send -X PUT -o /dev/null -w "system classes %{http_code}\n" $B/lookups/SystemClass -d '{"expectedVersion":0,"values":[{"code":"A","label":"A","sortOrder":10,"isActive":true,"reviewCycleDays":90,"inverseLabel":null}]}'
TEMPLATE=$(send $B/templates -d '{"name":"Vended System","appliesTo":"system","sections":[{"key":"access","title":"Access","order":40}],"fields":[{"key":"secrets","section":"access","label":"Secrets","type":"list","settings":{"itemType":"secret"},"order":10}]}' | jq -r .id)
SYSTEM=$(send $B/systems -d "{\"name\":\"Harbor HR\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\",\"values\":{\"secrets\":[{\"name\":\"svc_harbor_sftp\",\"usedBy\":\"Payroll export\"}]}}")
ID=$(echo "$SYSTEM" | jq -r .id); SECRET=$(echo "$SYSTEM" | jq -r '.values.secrets[0].id'); STAMP=$(echo "$SYSTEM" | jq -r .concurrencyStamp)
echo "created: $(echo "$SYSTEM" | jq -c '{name, secret: (.values.secrets[0] | {name, hasStoredValue})}')"
send -X PUT -o /dev/null -w "set %{http_code}\n" $B/records/$ID/secrets/secrets/$SECRET -d '{"value":"Harbor-SFTP-2026!"}'
echo "read: $(curl -s -b /tmp/vitals.jar $B/systems/$ID | jq -c --arg stamp "$STAMP" '{hasStoredValue: .values.secrets[0].hasStoredValue, sameStamp: (.concurrencyStamp == $stamp)}')"
echo "reveal: $(send -X POST $B/records/$ID/secrets/secrets/$SECRET/reveal | jq -c .)"
echo "audit:"; curl -s -b /tmp/vitals.jar "$B/records/$ID/audit" | jq -c '.items[] | {action, entityType, userName}'
echo "value in the log: $(grep -c 'Harbor-SFTP-2026!' /tmp/vitals-api.log)"
```

Expected:

```
antiforgery 204
login 200
system types 200
system classes 200
created: {"name":"Harbor HR","secret":{"name":"svc_harbor_sftp","hasStoredValue":false}}
set 204
read: {"hasStoredValue":true,"sameStamp":true}
reveal: {"value":"Harbor-SFTP-2026!"}
audit:
{"action":"reveal","entityType":"SecretValue","userName":"Administrator"}
{"action":"create","entityType":"SecretValue","userName":"Administrator"}
{"action":"create","entityType":"System","userName":"Administrator"}
value in the log: 0
```

Stop the API and remove the run's files:

```bash
pkill -f "src/Vitals.Api"
unset Secrets__ActiveKeyId Secrets__Keys__smoke
rm -f /tmp/vitals-smoke.db /tmp/vitals.jar /tmp/vitals-api.log
```

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: README covers secret keys, secret values and the audit log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 4a exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 429 Core, 368 Data and 501 Api tests.
- One new migration, `SecretsAndAudit`, for SQLite and SQL Server; `Initial`, `ArchiveBatch` and `Identity` are untouched.
- **Audit:** every change to records, templates and template versions, knowledge entries, reviews, links, attachments, secret values, lookups, settings, users and role assignments writes an event in the same `SaveChanges`, with old and new values per property, the changed field keys of a record's document, and no password hash, ciphertext or key id. Archive, restore, review, template upgrade and password reset are recorded as themselves; every reveal is recorded before the value is returned.
- **Audit reads:** `GET records/{recordId}/audit` (CanRead) and `GET audit` (CanAdminister) page newest first; the log filters by entity type, entity id, record, user, action and time.
- **Secrets:** values are AES-256-GCM encrypted under a key id; `PUT`/`DELETE records/{recordId}/secrets/{fieldKey}/{valueId}` and `POST …/reveal` (CanEdit) work only for secrets in the saved document; archived records refuse changes but reveal; record reads show `hasStoredValue`; values never appear in record reads, index tables, the audit log or logs; a value goes when its secret leaves the document and follows a renamed field on upgrade; no secret write touches the record's stamp or `UpdatedAt`.
- **Keys:** outside Development the API does not start without a valid key; Development creates one in user-secrets on its first run; tests use an in-memory key; startup warns about stored values whose key is gone.
- A real `dotnet run` stores, reads and reveals a secret value and shows the record's history (Task 12), and Development creates its key once (Task 8).
- [ ] **Still open from Phase 3a:** the first run on a Windows development machine against a real SQL Server, as described in the Phase 3a exit criteria. It now also applies `SecretsAndAudit`.

## Next: Phase 4b (attachments)

Phase 4b (`docs/superpowers/plans/2026-10-04-foundation-phase-4b-attachments.md`) should know the following.

- **Audit is already in place for attachments.** The `Attachment` rule in `AuditCapture` records uploads and deletes with the record they belong to, and already leaves `StoragePath` out. Test both.
- **Labels.** If an attachment action ever needs its own name in the log, label the entity (`db.Audit.Label`) rather than writing a second event.
- **Endpoint conventions** are unchanged: a row per endpoint in `EndpointProtectionTests.ExpectedPolicies`, rows in `BuildTimeDocumentTests`, `ApiResults` for every service result, and the 3b OpenAPI convention.
- **The 4 MB body limit** in `RequestLimits` is applied per request under `/api/v1`. The upload endpoint needs its own (Storage:MaxAttachmentBytes, 25 MB by default) without lifting the limit for anything else.
- **Test hosts** must keep attachments in a temporary folder and delete it with the factory.

## Next: Phase 5 (seeding and the Angular scaffold)

- **Sample secret values** (spec 7: "obviously fake strings") are seeded after the key is resolved, through `SecretValueService.SetAsync` acting as `SystemUser`, once the sample records exist. Seeding writes audit events like everything else; that is intended.
- **The client:** a secret value shows `hasStoredValue`; the edit form saves the record first, then `PUT`s each new value, because the secret must be in the saved document. Reveal is a POST and needs the antiforgery token. The record's history is `GET records/{id}/audit`; `changes` is an open JSON object.
- **The history view (sub-project 6)** reads `GET audit`; a link is in its From record's history only (Decision 8), and there is no retention yet (Decision 6).
- **Settings that hold secrets** (the SMTP password of sub-project 5) must be added to the `Setting` rule's redacted properties, or kept out of `AppSettings`: today a setting's value is recorded in full. `Seed:` settings written by Phase 5's seeding appear in the administrators' log; that is intended.
- **Sub-project 6 (SSO):** linking an external login to an account lets someone sign in as it, like a password reset. Audit `AspNetUserLogins` (and the claims, if used) before SSO ships.

**Left open by this phase:**
- Re-encrypting stored values with a new active key (a rotation command). Until then, keep old keys configured.
- Audit retention and archiving.
- A link in the To record's history.

**Deployment (before the first server install; carried from 3b):**
- Set `Secrets__ActiveKeyId` and `Secrets__Keys__<id>` outside the repository, and back the key up with the database.
- Persist the data protection keys, handle forwarded headers behind a reverse proxy (restricted to known proxies), add security headers such as `X-Content-Type-Options: nosniff` when Phase 5 serves the SPA, and use SQL Server 2016 or later.

## Status at merge (recorded after execution)

- **Final counts:** Core 429, Data 396, Api 518, with 0 warnings.
- **Changes after review:**
  - **Crypto and secrets:** wrong-length nonce or tag gives a 409; known-answer, tamper and audit-failure tests added; strict UTF-8; key buffers zeroed; the active key id value is no longer echoed.
  - **Startup key handling:** IO and permission failures are logged as Critical; comments are tolerated in `secrets.json`; the file is flushed before the move.
  - **Audit:** `SecretsAndAudit` regenerated with an `(EntityId, At)` index; the audit `changes` shape is documented in OpenAPI, with enum filters.
  - **Reveal:** documents its 409.
  - **Test isolation:** API tests redirect `APPDATA` and `HOME` to a per-run temporary folder. `SecretKeySetup` refuses the real store when `VITALS_TEST_RUN` is set.
- **Incident:** during one fix round, a test wrote a Development key into the developer's real user-secrets store before the isolation existed. The file holds only an unused dev key, and the isolation above prevents a repeat.
