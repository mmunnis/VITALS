# VITALS Foundation, Phase 2b: record, knowledge-entry, review and link services, and the review-date recompute. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add the domain services that Phase 3's API will call for everything except templates, lookups and settings (Phase 2a):
- `RecordService`: create, update, read, list, archive, restore, move and upgrade systems and components, through one save pipeline that validates, normalizes, checks names and structure, computes `NextReviewDue` and rebuilds the projections in the same transaction
- `KnowledgeEntryService`: knowledge entries numbered from the `Counters` table
- `ReviewService`: "Mark as reviewed"
- `LinkService`: record links shown on both records with inverse labels
- `ReviewScheduleService`: the `NextReviewDue` recompute, wired into `RecordService`, `LookupService` and `SettingsService`
- One schema change: `Records.ArchiveBatchId`, in a new migration `ArchiveBatch` for both providers, so a restore brings back exactly the components archived with the record

**Architecture:**
- **Shape.** Everything stays in `Vitals.Data`, next to the Phase 2a services. Each service takes the scoped `VitalsDbContext` (plus the Core services, `TimeProvider` and `ICurrentUser` where needed) and returns `OperationResult<T>`. `RecordService` is a partial class with one file per concern.
- **Concurrency.** Editor-owned writes check and regenerate `ConcurrencyStamp`. A stale stamp is a Conflict that carries the current stamp (`OperationResult<T>.CurrentStamp`, new in Task 1). Server-owned writes (reviews, review-date recomputes, cascaded archives) keep the stamp in the WHERE clause, leave its value alone, and retry once after a collision (`ServerWrites`). The review-date recompute works one system at a time, never throws, and logs what it could not update.
- **Projections.** `ExpiryWatches` and `FieldIndex` are rebuilt through the change tracker, so they are saved in the record's own `SaveChanges` transaction. Archive and restore keep them; readers join on `Records.IsArchived`.
- **Schema.** One nullable column, `Records.ArchiveBatchId`, in a new migration `ArchiveBatch` for SQLite and SQL Server (Task 6). `Initial` is merged and stays untouched.

**Tech Stack:** unchanged from Phase 2a:
- .NET 10 (SDK 10.0.401 at `~/.dotnet`)
- EF Core 10.0.12 (SQLite and SQL Server)
- xUnit 2.9.3
- `Microsoft.Extensions.TimeProvider.Testing` 10.10.0
- New: `Microsoft.Extensions.Logging` 10.0.12 in `Vitals.Data` (the version EF Core 10.0.12 already brings in), for `ILogger<T>` and `AddLogging`
- `dotnet-ef` 10.0.12 as the local tool (`.config/dotnet-tools.json`), for the `ArchiveBatch` migration

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 4.1, 4.3, 4.5, 4.6, 5, 10 and 11. **Design log:** `docs/design-log.md`, section "Phase 2 (persistence)". **Previous plan:** `docs/superpowers/plans/2026-10-03-foundation-phase-2a-schema.md`. Its "Next: Phase 2b", "Added after the schema review", "Status at merge" and "More notes for Phase 2b" sections are binding; they are mapped to tasks below.

**Out of scope:**
- Phase 3: API endpoints and DTOs, Identity, `UserPreferences`
- Phase 4: `SecretValues` (the template-upgrade re-key is a marked hook), attachment upload and storage, audit events
- Phase 5: seeding (tests insert the reference data they need)
- Sub-project 4: search

---

## Phase 2a requirements handled here

| Requirement (Phase 2a plan) | Where |
|---|---|
| `RecordService`: create, update, archive, restore and move systems and components | Tasks 7, 8, 10 |
| Template `AppliesTo` matches the record kind; no archived template for a new record; the template is checked at save time | Task 7 |
| A component's parent is in the same system; depth at most two, re-checked on move; no moving to another system | Tasks 7, 10 |
| Names unique among siblings ignoring case, re-checked on restore | Tasks 7, 8, 10 |
| `TypeCode`, `ClassCode`, `server.environment`, `recordLink.linkType` stored in the lookup's spelling; new type and class codes must be active | Tasks 5, 7, 8 |
| `DocumentProcessor` runs with `DbFieldValidationContext` | Task 7 |
| Projections rebuilt on every save with `RecordProjector` and the entity factories, including `LinkType` terms; archive and restore keep them | Tasks 7, 8, 10 |
| Editor-owned versus server-owned stamp rules; a stale stamp is Conflict and returns the current stamp | Tasks 1, 8, 10, 11, 13 |
| `upgrade-template` returns the record with its errors and carries unknown values forward | Task 11 |
| `NextReviewDue` on save; the system rollup of `ExpiryWatches` | Tasks 7, 9 |
| Every `*By` value written through `UserStamp.Name` | Tasks 7, 8, 10, 11, 12, 13 |
| Knowledge-entry numbers from `Counters` (an `ExecuteUpdate` increment and a read in one transaction), one retry on a unique-index violation, the counter row created when missing | Task 12 |
| `Counters.Value` is a concurrency token: code that loads the counter entity must expect a concurrency failure | Task 12 never loads it for update. It only changes it with `ExecuteUpdate` |
| `ReviewService` updates `LastReviewed*` and `NextReviewDue` without touching the stamp | Task 13 |
| `LinkService`: active link types in their lookup spelling, no self-links, duplicates are Conflict before saving (the unique index is the safety net), both records exist, inverse labels | Task 14 |
| Review recompute on class change, from `LookupService.ReplaceCategoryAsync` and from `SettingsService.UpdateAsync`; classes loaded once per run | Tasks 3, 4, 8 |
| Server-owned writes retry once after colliding with an editor's save | Tasks 3, 10, 13 |
| Copy the `Versions.SaveAsync` pattern: concurrency failures, or a database error after which the data moved, are Conflict; anything else is rethrown | Tasks 8 (`SaveEditAsync`), 12, 14 |
| Race tests that involve a service's own transaction use a separate connection | Tasks 2, 12 |
| Accepted races (and limits found in review) | Decisions 46–50 |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

**Results and concurrency**
1. `OperationResult<T>` gains `CurrentStamp` (a `Guid?`), set only by the new `Conflict(message, currentStamp)` overload. It is used for stale record saves, moves, upgrades and knowledge-entry saves. Phase 3 puts it in the 409 ProblemDetails.
2. Stale-save message: "Someone else changed this record. Reload it and make your changes again." The knowledge-entry message says "knowledge entry" instead.
3. Server-owned writes (`ServerWrites`) retry exactly once. After a second collision, reviews and archive or restore return Conflict ("Someone else is saving … right now. Try again."). The review-date recompute skips that system, logs it and carries on (decision 25).
4. `SaveEditAsync` (records) follows `Versions.SaveAsync`. A `DbUpdateConcurrencyException`, or any other `DbUpdateException` after which the stored stamp has moved, is Conflict. Any other error is rethrown.

**Records: input and columns**
5. One write model, `RecordInput`, serves both kinds:
   - Fields that don't apply to the kind are ignored: `ClassCode` and `Placement` on a system.
   - `TemplateId` is read on create only.
   - `ConcurrencyStamp` is read on update only.
6. Owner name and email are optional for systems as well as components. This deviates from the spec table, which marks the owner columns ✓ for systems (only `TypeCode` is explicitly required). Records must be quick to start, like required fields. Sub-project 5's "incomplete" list should flag systems without an owner, because reminders go to `OwnerEmail`. The email must be a valid address. Short description is at most 500 characters, owner name 200, owner email 320.
7. Aliases are trimmed. Blanks and duplicates (ignoring case) are dropped silently, and each alias is at most 200 characters (error path `aliases[i]`).
8. Lookup-code errors: "Choose a system type." (missing), "X is not a system type." (unknown), "Label is no longer offered. Choose another system type." (deactivated and not the value the record already holds). The same wording is used for classes and link types.
9. Error order in one Invalid result: column errors, then placement, then document errors. Name conflicts are checked only after the input is valid.
10. Only create refuses an archived template (Conflict). `PUT` and upgrade-template keep working for a record that follows a template archived since: the record keeps working on its version and may still move to the newest one. A missing template, or one for the other kind, is Invalid at `templateId`.

**Records: structure, archive and restore**
11. A component's place is optional in the write model: `RecordInput.Placement` (`ComponentPlacement(ParentComponentId, SortOrder)`). Null keeps the component where it is, and a new component goes directly under its system, first. A whole-record save that leaves placement out therefore never moves anything.
12. `MoveAsync(componentId, parentComponentId, sortOrder, expectedStamp)` moves a component without resending the record (drag and drop). It checks the stamp, placement and name, regenerates the stamp, and does not validate the document again. A save with a `Placement` applies the same rules.
13. A component cannot be its own parent. A component that has sub-components, archived ones included, can only sit directly under its system. `SortOrder` is any integer the client sends, with no renumbering.
14. Archived records are read-only until restored. Their columns, document, placement, template version and knowledge entries cannot change, and they cannot be reviewed (Conflict). No component can be added under an archived system or moved under an archived component. Links follow decision 41.
15. Archive takes no stamp, since `DELETE` has no body. It archives the record and everything below it that is not archived yet, gives each a new stamp and one new `ArchiveBatchId`, and leaves records archived earlier with their own batch. Archiving an archived record is a no-op (Ok).
16. Restore brings back the record and the components with its `ArchiveBatchId`, and clears it. A component archived on its own before has another batch and stays archived. Schema: `Records.ArchiveBatchId` (nullable Guid, no index) in the new migration `ArchiveBatch`.
17. Restore re-checks only the record's own name: nothing can be added under an archived record, so the components restored with it cannot clash. A component can be restored only under an active system and parent (Conflict). Restoring an active record is a no-op. Restore is allowed while the template is archived.
18. Not-found messages: "This system does not exist.", "This component does not exist." or "This system or component does not exist.", depending on the `RecordKind?` the caller passes. Passing a kind makes a record of the other kind not found.

**Records: read model and lists**
19. `RecordDetails` adds `SystemName` (for components) and `TemplateName` and `TemplateCurrentVersion` (so the client can offer an upgrade) to the spec's read model. `pinnedFields` is left to Phase 3 to derive from `Layout`.
20. "The components below a record" (`ComponentsBelow`) are a system's components or a component's sub-components: the active ones for an active record, and those archived with it (same batch) for an archived record. `Components`, `Expiring`, `KnowledgeEntryCountWithComponents` and the knowledge-entry list's `includeComponents` all use this one rule. `KnowledgeEntryCount` counts the record's own entries.
21. `Expiring` holds every watch row, not just the ones expiring soon, ordered by date, then name, then record name.
22. `ListSystemsAsync`:
    - Page must be at least 1 and page size 1 to 200 (otherwise Invalid).
    - `Archived = false` lists active systems and `true` lists archived ones. There is no "both".
    - Type and class filters match codes ignoring case. Owner matches part of the name or email.
    - Results are ordered by name (ignoring case), then creation time.
    - Filtering, sorting and paging happen in memory over summary columns.
23. `ListComponentsAsync` orders siblings by `SortOrder`, then name, then creation time. The tree builder skips a row that names itself as its parent.

**Review dates**
24. `ReviewCycles` includes inactive classes' cycles: records may still hold those classes.
25. The recompute works one system at a time: a system and its components are saved in their own `SaveChanges`, retried once. It returns `RecomputeResult(Updated, FailedSystemIds, Aborted)` and never throws, except for cancellation. Skipped systems are logged as a warning with their ids and the trigger ("after the default review cycle changed"). Database errors are logged as errors. A skipped record gets its date on its next save or review, and sub-project 5's nightly job runs `RecomputeAllAsync` as a backstop.
26. `RecomputeAllAsync` covers every record, archived ones included, so a restore needs no recompute. It writes only the rows whose date changes.
27. `LookupService` recomputes only when an existing class's cycle changes; added and deleted classes cannot be in use. `SettingsService` recomputes only when the default cycle changes.
28. These recomputes, and the class-change recompute in `RecordService.UpdateAsync`, run after the triggering save has committed, not inside it. The triggering result is Ok whatever the recompute reports. Lookup and settings results do not report the recompute; its log does.
29. `SettingsService.ReadValuesAsync` is an internal static helper, so `ReviewScheduleService` can read the default cycle while `SettingsService` depends on `ReviewScheduleService`.
30. Every record save recomputes `NextReviewDue`. EF writes the column only when the value changes.
31. `AddVitalsData` calls `AddLogging()` (idempotent), so the recompute's `ILogger` resolves in any host.

**Knowledge entries**
32. A missing `KnowledgeEntry` counter row is created with the highest stored number, not 0, so entries inserted before the counter existed are never reused.
33. One retry on a number clash: if the insert fails and an entry already holds that number, move the counter up to the highest stored number and take the next one, in the same transaction. A counter far behind therefore needs one retry, not one per missing number. EF rolls back to its savepoint, so the transaction stays open. A clash is recognised by re-reading the data, never by provider error codes.
34. Delete is a hard delete with no stamp, since `DELETE` has no body, and the number is never reused. A rival edit that lands first is Conflict with the current stamp; a rival delete counts as done. Delete returns `OperationResult<Guid>` (the id).
35. Each tag is at most 100 characters. Tags are trimmed, and blanks and duplicates (ignoring case) are dropped.
36. Rich text goes through the registry's `richText` type with a lookup-free validation context. The solution is "missing" when it is empty after sanitizing.
37. Displayed as `KB-` plus at least four digits (`KB-0031`, `KB-12345`).
38. Lists are newest first (by number). Each entry carries `RecordName` and `RecordKind`, which is how a list tags its components' entries.

**Reviews**
39. Notes are optional, trimmed, and at most 4,000 characters. Reviews list newest first. A review does not change `UpdatedAt`/`UpdatedBy`.

**Links**
40. The caller chooses the direction: `CreateAsync(fromRecordId, …)` makes the record in the URL the From side.
41. An active record may link to or unlink from an archived one, in either direction (Harbor HR "replaced by" a retired PeopleTrack). Only a link between two archived records cannot be added or deleted (Conflict). Links to archived records are listed with `OtherRecordIsArchived`, so the UI can grey them out.
42. Duplicates compare the link type ignoring case. The same pair with another type, or in the reverse direction, is a different link.
43. Lists show outgoing links first, then sort by label, then by the other record's name. Incoming links use `InverseLabel`, falling back to `Label`, then to the code. Delete takes no stamp; a rival delete counts as done.

**Tests**
44. `TestDatabase.OnFile()` gives each context its own connection to a temporary SQLite file, with `Pooling=False`, deleted on dispose. It is used for the knowledge-entry numbering races.
45. `RecordTestBase` seeds the default lookups and two templates through `TemplateService`. `BeforeEachSave` simulates a rival that always wins. `TestLogger<T>` keeps log entries. `TestServices.ReviewSchedule(db)` builds the recompute with a null logger for tests that are not about it.

**Accepted races and limits** (add to the design log's list of accepted races)
46. Two records created, renamed or restored at the same moment with the same name can both succeed. There is no portable unique index, as for templates.
47. An editor's save and an administrator's cycle change can interleave so that one record keeps a date computed from the old cycle until its next save or review (or the nightly backstop). A system's class change heals itself: the system is recomputed again after its own save.
48. Archived checks are read-then-write. A component created under a system at the same moment the system is archived stays active under an archived system, and restoring the system leaves it as it is. Likewise, a knowledge entry or review added at the moment its record is archived is saved, and so is a link added at the moment its second record is archived.
49. A recompute after a committed save can be incomplete (decision 25). The change is saved either way, and the log names the systems left behind.
50. On SQL Server, an error that dooms the whole numbering transaction (for example being chosen as a deadlock victim) can make the clash check itself fail, so the reported exception may not be the original one. It is still an exception, never a wrong or duplicate number.

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-2b`.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- Run `dotnet-ef` as the local tool: `dotnet tool run dotnet-ef …` (after `dotnet tool restore`). Never edit or regenerate `Initial`.
- Namespaces:
  - `Vitals.Data.Records`: `RecordService` and its models, `LookupSpelling`
  - `Vitals.Data.Knowledge`
  - `Vitals.Data.Reviews`: `ReviewScheduleService`, `ReviewCycles`, `ReviewService`
  - `Vitals.Data.Links`
  - `ServerWrites` (internal) sits in `Vitals.Data`
  - Tests: `Vitals.Data.Tests.*`, mirroring the folders
- Database tests use `TestDatabase` (in-memory SQLite, one shared connection), except the races in Task 12, which use `TestDatabase.OnFile()`. Each test opens one `DbContext` per unit of work, as the app will, and checks results through a fresh context.
- Tests control time with `FakeTimeProvider` and the acting user with `TestUser` ("Michael Munnis"). `TestData.Now` is 2026-10-03 14:30 UTC. Note that `TestData.Now` + 90 days (class A) is exactly the 2027-01-01 that `TestData` stores as `NextReviewDue`. Tests that must see a date change use class B (180 days) or C (365).
- Expected test counts are for `Vitals.Data.Tests` unless stated. `Vitals.Core.Tests` (420) and `Vitals.Api.Tests` (10) do not change in this phase.

## File map (created or changed in this phase)

```
Directory.Packages.props                                    + Microsoft.Extensions.Logging 10.0.12
README.md                                                   layout row for Vitals.Data
src/Vitals.Data/Vitals.Data.csproj                          + Microsoft.Extensions.Logging
src/Vitals.Data/OperationResult.cs                          + CurrentStamp, Conflict(message, currentStamp)
src/Vitals.Data/ServerWrites.cs                             internal: save-or-retry for server-owned writes
src/Vitals.Data/ServiceCollectionExtensions.cs              + AddLogging, the five new scoped services
src/Vitals.Data/Entities/RecordEntity.cs                    + ArchiveBatchId
src/Vitals.Data/Lookups/LookupService.cs                    + ReviewScheduleService dependency, recompute on cycle change
src/Vitals.Data/Settings/SettingsService.cs                 + static ReadValuesAsync, recompute on default-cycle change
src/Vitals.Data/Validation/DbFieldValidationContext.cs      + CanonicalEnvironment, CanonicalLinkType
src/Vitals.Data/Reviews/ReviewScheduleService.cs            ReviewCycles, RecomputeResult, ReviewScheduleService
src/Vitals.Data/Reviews/ReviewService.cs                    ReviewDetails, AddedReview, ReviewService
src/Vitals.Data/Records/RecordModels.cs                     RecordKind, ComponentPlacement, RecordInput, RecordDetails, ComponentNode, ExpiringItem
src/Vitals.Data/Records/LookupSpelling.cs                   internal: codes inside documents take the lookup's spelling
src/Vitals.Data/Records/ComponentsBelow.cs                  internal: the components a record's page shows
src/Vitals.Data/Records/RecordService.cs                    create and the shared save pipeline
src/Vitals.Data/Records/RecordService.Placement.cs          where a component may sit (replaced in Task 10)
src/Vitals.Data/Records/RecordService.Details.cs            the read model (replaced in Task 9)
src/Vitals.Data/Records/RecordService.Update.cs             the whole-record save
src/Vitals.Data/Records/RecordService.Lists.cs              SystemListQuery, SystemSummary, PagedResult<T>, lists
src/Vitals.Data/Records/RecordService.Archive.cs            archive and restore
src/Vitals.Data/Records/RecordService.Move.cs               MoveAsync
src/Vitals.Data/Records/RecordService.Upgrade.cs            UpgradeOutcome, upgrade-template
src/Vitals.Data/Knowledge/KnowledgeEntryService.cs          KnowledgeEntryInput, KnowledgeEntryDetails, KnowledgeEntryService
src/Vitals.Data/Links/LinkService.cs                        LinkInput, LinkDirection, RecordLinkView, LinkService
src/Vitals.Data.Sqlite/Migrations/<timestamp>_ArchiveBatch.cs, .Designer.cs, VitalsDbContextModelSnapshot.cs      (generated)
src/Vitals.Data.SqlServer/Migrations/<timestamp>_ArchiveBatch.cs, .Designer.cs, VitalsDbContextModelSnapshot.cs   (generated)
tests/Vitals.Data.Tests/Support/TestDatabase.cs             + OnFile()
tests/Vitals.Data.Tests/Support/BeforeEachSave.cs, TestLogger.cs, TestServices.cs, RecordTestBase.cs, TestDatabaseTests.cs
tests/Vitals.Data.Tests/Services/OperationResultTests.cs    + 1 test
tests/Vitals.Data.Tests/Migrations/MigrationTests.cs        expects Initial and ArchiveBatch
tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs       constructor change, + 2 tests
tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs    constructor change, + 2 tests
tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs  + 1 test
tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs     + record services
tests/Vitals.Data.Tests/{Reviews,Records,Knowledge,Links}/*Tests.cs
```

---

### Task 1: A conflict can carry the current stamp

Spec section 5: a stale record save returns 409 with the stamp the record has now, so the editor can reload. Today `OperationResult<T>.Conflict` carries only a message. This task adds `CurrentStamp`, set only by the new `Conflict(message, currentStamp)` overload. Every existing caller keeps working.

**Files:**
- Modify: `src/Vitals.Data/OperationResult.cs`
- Test: `tests/Vitals.Data.Tests/Services/OperationResultTests.cs`

- [ ] **Step 1: Write the failing test**

In `tests/Vitals.Data.Tests/Services/OperationResultTests.cs`, replace:

```csharp
    [Fact]
    public void The_system_user_has_no_user_id()
```

with:

```csharp
    [Fact]
    public void A_stale_stamp_conflict_carries_the_current_stamp()
    {
        var current = Guid.NewGuid();

        var stale = OperationResult<string>.Conflict("Someone else changed this record.", current);

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        Assert.Equal("Someone else changed this record.", stale.Message);
        Assert.Equal(current, stale.CurrentStamp);
        Assert.Null(stale.Value);
        Assert.Null(OperationResult<string>.Conflict("A template named Vended System already exists.").CurrentStamp);
        Assert.Null(OperationResult<string>.Ok("Harbor HR").CurrentStamp);
    }

    [Fact]
    public void The_system_user_has_no_user_id()
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~OperationResultTests"`
Expected: `error CS1501: No overload for method 'Conflict' takes 2 arguments` (the build fails; `CurrentStamp` is also reported missing with `CS1061`).

- [ ] **Step 3: Add the stamp**

Replace `src/Vitals.Data/OperationResult.cs` with:

```csharp
using System.Diagnostics.CodeAnalysis;
using Vitals.Core.Fields;

namespace Vitals.Data;

public enum OperationStatus
{
    Ok,
    Invalid,
    NotFound,
    Conflict,
}

/// <summary>
/// The outcome of a domain operation. Expected outcomes are results, not exceptions.
/// Phase 3 maps Ok, Invalid, NotFound and Conflict to 200, 400, 404 and 409.
/// </summary>
public sealed class OperationResult<T>
    where T : notnull
{
    private OperationResult(OperationStatus status, T? value, IReadOnlyList<FieldError> errors, string? message, Guid? currentStamp = null)
    {
        Status = status;
        Value = value;
        Errors = errors;
        Message = message;
        CurrentStamp = currentStamp;
    }

    public OperationStatus Status { get; }

    /// <summary>Set only when the status is Ok.</summary>
    public T? Value { get; }

    /// <summary>Path-keyed errors (for example <c>values.environments[id].ips[1]</c>); set only when the status is Invalid.</summary>
    public IReadOnlyList<FieldError> Errors { get; }

    /// <summary>A sentence for the user, for NotFound and Conflict (and optionally Invalid).</summary>
    public string? Message { get; }

    /// <summary>
    /// Set only on a Conflict caused by a stale <c>ConcurrencyStamp</c>: the stamp the record (or knowledge entry) has now.
    /// Phase 3 returns it in the 409 ProblemDetails (spec section 5).
    /// </summary>
    public Guid? CurrentStamp { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsOk => Status == OperationStatus.Ok;

    public static OperationResult<T> Ok(T value) => new(OperationStatus.Ok, value, [], null);

    public static OperationResult<T> Invalid(IReadOnlyList<FieldError> errors, string? message = null)
    {
        if (errors.Count == 0)
        {
            throw new ArgumentException("An invalid result needs at least one error.", nameof(errors));
        }

        return new(OperationStatus.Invalid, default, errors, message);
    }

    public static OperationResult<T> Invalid(string path, string message) => Invalid([new FieldError(path, message)]);

    public static OperationResult<T> NotFound(string message) => new(OperationStatus.NotFound, default, [], message);

    public static OperationResult<T> Conflict(string message) => new(OperationStatus.Conflict, default, [], message);

    /// <summary>A stale save: someone else saved since the caller read <paramref name="currentStamp"/>'s predecessor.</summary>
    public static OperationResult<T> Conflict(string message, Guid currentStamp) => new(OperationStatus.Conflict, default, [], message, currentStamp);
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 118, Skipped: 0, Total: 118` (117 before this phase, plus 1).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/OperationResult.cs tests/Vitals.Data.Tests/Services/OperationResultTests.cs
git commit -m "feat(data): a stale-save conflict carries the current stamp

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: A file-backed test database for races across connections

`TestDatabase` shares one in-memory connection between every context. That is right for almost every test, but not for a race against a transaction a service opens itself (the knowledge-entry counter in Task 12): a rival save on the same connection joins the open transaction instead of competing with it (Phase 2a "More notes for Phase 2b"). `TestDatabase.OnFile()` gives each context its own connection to a temporary SQLite file, deleted when the test ends.

**Files:**
- Modify: `tests/Vitals.Data.Tests/Support/TestDatabase.cs`
- Test: `tests/Vitals.Data.Tests/Support/TestDatabaseTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Support/TestDatabaseTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;

namespace Vitals.Data.Tests.Support;

public sealed class TestDatabaseTests
{
    [Fact]
    public void In_memory_contexts_share_one_connection()
    {
        using var database = new TestDatabase();
        using var first = database.CreateContext();
        using var second = database.CreateContext();

        Assert.Same(first.Database.GetDbConnection(), second.Database.GetDbConnection());
    }

    [Fact]
    public async Task File_contexts_each_open_their_own_connection_to_the_same_data()
    {
        using var database = TestDatabase.OnFile();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();

        first.Counters.Add(new() { Name = "Probe", Value = 7 });
        await first.SaveChangesAsync();

        Assert.NotSame(first.Database.GetDbConnection(), second.Database.GetDbConnection());
        Assert.Equal(7, (await second.Counters.SingleAsync(c => c.Name == "Probe")).Value);
    }

    [Fact]
    public void A_file_database_is_deleted_when_disposed()
    {
        string path;
        using (var database = TestDatabase.OnFile())
        {
            using var db = database.CreateContext();
            path = db.Database.GetDbConnection().DataSource;
            Assert.True(File.Exists(path));
        }

        Assert.False(File.Exists(path));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~TestDatabaseTests"`
Expected: `error CS0117: 'TestDatabase' does not contain a definition for 'OnFile'` (the build fails).

- [ ] **Step 3: Add the file variant**

Replace `tests/Vitals.Data.Tests/Support/TestDatabase.cs` with:

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// A SQLite database built by the real migrations, for one test. Migrate fails when the model has changes the SQLite
/// migrations do not cover, so every database test also guards them.
/// <list type="bullet">
/// <item><c>new TestDatabase()</c>: in memory, with one connection kept open for this object's lifetime and shared by
/// every context. Fast, and right for almost every test.</item>
/// <item><see cref="OnFile"/>: a temporary file. Every context opens its own connection, as the app's contexts do.
/// Use it for races that involve a transaction a service opens: on the shared in-memory connection, a rival save made
/// while that transaction is open would join it instead of competing with it.</item>
/// </list>
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection? _connection;
    private readonly string? _path;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Migrate();
    }

    private TestDatabase(string path)
    {
        _path = path;
        Migrate();
    }

    /// <summary>A temporary file database, deleted on Dispose. Pooling is off so no connection outlives its context.</summary>
    public static TestDatabase OnFile() => new(Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db"));

    /// <summary>A new context. Use one context per unit of work, as the app does.</summary>
    public VitalsDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var builder = new DbContextOptionsBuilder<VitalsDbContext>();
        if (_connection is not null)
        {
            builder.UseSqlite(_connection, o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly));
        }
        else
        {
            builder.UseSqlite($"Data Source={_path};Pooling=False", o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly));
        }

        return new(builder.AddInterceptors(interceptors).Options);
    }

    public void Dispose()
    {
        _connection?.Dispose();
        if (_path is not null)
        {
            foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
            {
                File.Delete(_path + suffix);
            }
        }
    }

    private void Migrate()
    {
        using var db = CreateContext();
        db.Database.Migrate();
    }
}
```

`Pooling=False` matters: Microsoft.Data.Sqlite pools connections by default, and a pooled connection would keep the file open after its context is disposed (Windows could then not delete it).

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 121, Skipped: 0, Total: 121`

No test database file is left behind: `ls "${TMPDIR:-/tmp}" | grep vitals-test` prints nothing.

- [ ] **Step 5: Commit**

```bash
git add tests/Vitals.Data.Tests/Support/TestDatabase.cs tests/Vitals.Data.Tests/Support/TestDatabaseTests.cs
git commit -m "test(data): file-backed test database for races across connections

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: `ReviewScheduleService`, the review-date recompute

Spec 4.6: `NextReviewDue` = last review (or creation) + the class's cycle (components use their system's class), or the default cycle. This task adds:
- `ReviewCycles`: the class cycles and the default, loaded once per run (Phase 2b requirement "classes are loaded once").
- `ReviewScheduleService`: loads the cycles, finds the class that applies to a record, and recomputes one system (with its components) or every record.
  - It loads and saves entities normally, never `ExecuteUpdate`, so the Phase 4 audit interceptor will see the changes (spec 4.8).
  - It works one system at a time: each system and its components are saved in their own `SaveChanges`. A system busy with editors' saves is retried once and then skipped, and never holds back the others.
  - It returns a `RecomputeResult` (records updated, systems that failed). A recompute always runs after a save that has already committed, so it never throws (except for cancellation). Skipped systems are logged as a warning with their ids, and database errors are logged as errors. Each skipped record gets its date on its next save or review, and sub-project 5's nightly job adds a backstop (see "Next").
- `ServerWrites`: the save used by every server-owned write. `NextReviewDue` is server-owned, so the stamp stays as it is. The stamp is still in the UPDATE's WHERE clause, though, so a write that collides with an editor's save reloads and tries once more (Phase 2b requirement "server-owned writes retry").
- `SettingsService.ReadValuesAsync`: the settings read becomes a static helper. The recompute needs the default cycle, and Task 4 makes `SettingsService` depend on the recompute, so the recompute cannot depend on `SettingsService`.
- The package `Microsoft.Extensions.Logging` for `Vitals.Data`, for `ILogger<T>` here and for `AddLogging` in `AddVitalsData` (Task 4). It is the version EF Core 10.0.12 already brings in. Tests use `TestLogger<T>` to read what was logged, and `TestServices.ReviewSchedule(db)` (a null logger) wherever the recompute is not what the test checks.

The recompute's tests use class B (180 days). `TestData` stores `NextReviewDue` 2027-01-01, which is exactly `TestData.Now` + 90 days, so a class A record would not change and a race test would prove nothing.

**Files:**
- Create: `src/Vitals.Data/ServerWrites.cs`, `src/Vitals.Data/Reviews/ReviewScheduleService.cs`
- Modify: `src/Vitals.Data/Settings/SettingsService.cs`, `Directory.Packages.props`, `src/Vitals.Data/Vitals.Data.csproj`
- Create: `tests/Vitals.Data.Tests/Support/BeforeEachSave.cs`, `TestLogger.cs`, `TestServices.cs`
- Test: `tests/Vitals.Data.Tests/Reviews/ReviewScheduleServiceTests.cs`

- [ ] **Step 1: Add the logging package**

In `Directory.Packages.props`, replace:

```xml
    <PackageVersion Include="Microsoft.Extensions.Configuration.Abstractions" Version="10.0.12" />
```

with:

```xml
    <PackageVersion Include="Microsoft.Extensions.Configuration.Abstractions" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Logging" Version="10.0.12" />
```

In `src/Vitals.Data/Vitals.Data.csproj`, replace:

```xml
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" />
```

with:

```xml
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" />
    <PackageReference Include="Microsoft.Extensions.Logging" />
```

- [ ] **Step 2: Add the test helpers**

A rival that wins every time, `tests/Vitals.Data.Tests/Support/BeforeEachSave.cs`:

```csharp
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>Runs an action just before every save of the context it is attached to, to simulate a rival that keeps winning.</summary>
internal sealed class BeforeEachSave(Func<Task> action) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await action();
        return result;
    }
}
```

A logger that keeps its entries, `tests/Vitals.Data.Tests/Support/TestLogger.cs`:

```csharp
using Microsoft.Extensions.Logging;

namespace Vitals.Data.Tests.Support;

/// <summary>Collects log entries so tests can check what a service reported.</summary>
internal sealed class TestLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception)));
}
```

- [ ] **Step 3: Write the failing tests**

`tests/Vitals.Data.Tests/Reviews/ReviewScheduleServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Reviews;

public sealed class ReviewScheduleServiceTests : IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(TestData.Now);

    private readonly TestDatabase _database = new();
    private readonly TestLogger<ReviewScheduleService> _logger = new();

    public async Task InitializeAsync()
    {
        await using var db = _database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
    }

    public Task DisposeAsync()
    {
        _database.Dispose();
        return Task.CompletedTask;
    }

    // Class B (180 days): TestData stores NextReviewDue 2027-01-01, which is exactly TestData.Now + 90 days (class A).
    private async Task<(SystemRecord System, ComponentRecord Component)> AddSystemWithComponentAsync(string name = "Harbor HR", string classCode = "B")
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db, name);
        system.ClassCode = classCode;
        var component = TestData.Component(system);
        db.Records.Add(component);
        await db.SaveChangesAsync();
        return (system, component);
    }

    private async Task SetCycleAsync(string classCode, int days)
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Category == "SystemClass" && l.Code == classCode)).ReviewCycleDays = days;
        await db.SaveChangesAsync();
    }

    private ReviewScheduleService Service(VitalsDbContext db) => new(db, _logger);

    private async Task<RecordEntity> ReadAsync(Guid id)
    {
        await using var db = _database.CreateContext();
        return await db.Records.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    [Fact]
    public async Task Cycles_come_from_the_classes_and_the_default_setting()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "B")).IsActive = false;
            db.AppSettings.Add(new AppSettingEntity { Key = SettingsService.DefaultReviewCycleDaysKey, Value = "200" });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var cycles = await Service(read).LoadCyclesAsync();

        Assert.Equal(90, cycles.ForClass("a"));
        Assert.Equal(180, cycles.ForClass("B"));
        Assert.Null(cycles.ForClass("Z"));
        Assert.Null(cycles.ForClass(null));
        Assert.Equal(200, cycles.DefaultCycleDays);
    }

    [Fact]
    public void The_due_date_counts_from_the_last_review_or_else_from_creation()
    {
        var cycles = new ReviewCycles(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 90 }, 365);
        var record = TestData.System(TestData.Template());

        Assert.Equal(Today.AddDays(90), cycles.NextReviewDue(record, "A"));
        Assert.Equal(Today.AddDays(365), cycles.NextReviewDue(record, "Z"));

        record.LastReviewedAt = TestData.Now.AddDays(10);
        Assert.Equal(Today.AddDays(100), cycles.NextReviewDue(record, "A"));
    }

    [Fact]
    public async Task The_class_of_a_component_is_its_systems_class()
    {
        var (system, component) = await AddSystemWithComponentAsync(classCode: "C");

        await using var db = _database.CreateContext();
        var service = Service(db);

        Assert.Equal("C", await service.SystemClassAsync(await db.Records.SingleAsync(r => r.Id == system.Id)));
        Assert.Equal("C", await service.SystemClassAsync(await db.Records.SingleAsync(r => r.Id == component.Id)));
    }

    [Fact]
    public async Task Recomputing_everything_updates_systems_and_components_without_touching_their_stamps()
    {
        var (system, component) = await AddSystemWithComponentAsync(classCode: "A");
        await SetCycleAsync("A", 30);

        await using (var db = _database.CreateContext())
        {
            var result = await Service(db).RecomputeAllAsync("a test");

            Assert.Equal((2, 0, true), (result.Updated, result.Failed, result.IsComplete));
        }

        var storedSystem = await ReadAsync(system.Id);
        var storedComponent = await ReadAsync(component.Id);
        Assert.Equal((Today.AddDays(30), system.ConcurrencyStamp), (storedSystem.NextReviewDue, storedSystem.ConcurrencyStamp));
        Assert.Equal((Today.AddDays(30), component.ConcurrencyStamp), (storedComponent.NextReviewDue, storedComponent.ConcurrencyStamp));
    }

    [Fact]
    public async Task Recomputing_a_system_touches_only_that_system_and_its_components()
    {
        var (harbor, payroll) = await AddSystemWithComponentAsync("Harbor HR");
        var (permit, _) = await AddSystemWithComponentAsync("Permit Portal");

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(2, (await Service(db).RecomputeSystemAsync(harbor.Id)).Updated);
        }

        Assert.Equal(Today.AddDays(180), (await ReadAsync(harbor.Id)).NextReviewDue);
        Assert.Equal(Today.AddDays(180), (await ReadAsync(payroll.Id)).NextReviewDue);
        Assert.Equal(new DateOnly(2027, 1, 1), (await ReadAsync(permit.Id)).NextReviewDue);
    }

    [Fact]
    public async Task A_collision_with_an_editors_save_is_retried_and_keeps_the_editors_change()
    {
        var (system, _) = await AddSystemWithComponentAsync();
        var editorStamp = Guid.NewGuid();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            var record = await other.Records.SingleAsync(r => r.Id == system.Id);
            record.Name = "Harbor HR (renamed)";
            record.ConcurrencyStamp = editorStamp;
            await other.SaveChangesAsync();
        });

        await using (var db = _database.CreateContext(rival))
        {
            Assert.True((await Service(db).RecomputeAllAsync("a test")).IsComplete);
        }

        var stored = await ReadAsync(system.Id);
        Assert.Equal(("Harbor HR (renamed)", editorStamp, Today.AddDays(180)), (stored.Name, stored.ConcurrencyStamp, stored.NextReviewDue));
    }

    [Fact]
    public async Task A_system_that_collides_twice_is_logged_and_skipped_while_the_others_are_updated()
    {
        var (busy, _) = await AddSystemWithComponentAsync("Harbor HR");
        var (quiet, quietComponent) = await AddSystemWithComponentAsync("Permit Portal");
        var rival = new BeforeEachSave(async () =>
        {
            await using var other = _database.CreateContext();
            (await other.Records.SingleAsync(r => r.Id == busy.Id)).ConcurrencyStamp = Guid.NewGuid();
            await other.SaveChangesAsync();
        });

        RecomputeResult result;
        await using (var db = _database.CreateContext(rival))
        {
            result = await Service(db).RecomputeAllAsync("a test");
        }

        Assert.Equal((2, 1, false), (result.Updated, result.Failed, result.IsComplete));
        Assert.Equal([busy.Id], result.FailedSystemIds);
        Assert.Equal(new DateOnly(2027, 1, 1), (await ReadAsync(busy.Id)).NextReviewDue);
        Assert.Equal(Today.AddDays(180), (await ReadAsync(quiet.Id)).NextReviewDue);
        Assert.Equal(Today.AddDays(180), (await ReadAsync(quietComponent.Id)).NextReviewDue);
        var warning = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(busy.Id.ToString(), warning.Message, StringComparison.Ordinal);
        Assert.Contains("after a test", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_database_error_is_logged_and_reported_never_thrown()
    {
        await AddSystemWithComponentAsync();

        RecomputeResult result;
        await using (var db = _database.CreateContext(new ThrowOnSave()))
        {
            result = await Service(db).RecomputeAllAsync("a test");
        }

        Assert.Equal((0, 1), (result.Updated, result.Failed));
        Assert.Contains(_logger.Entries, e => e.Level == LogLevel.Error);
    }
}
```

- [ ] **Step 4: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~ReviewScheduleServiceTests"`
Expected: `error CS0234: The type or namespace name 'Reviews' does not exist in the namespace 'Vitals.Data'` (the build fails).

- [ ] **Step 5: Make the settings read static**

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
    public async Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next update is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Settings, cancellationToken);
        var stored = await db.AppSettings
```

with:

```csharp
    public async Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next update is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Settings, cancellationToken);
        return new SettingsSnapshot(await ReadValuesAsync(db, cancellationToken), version);
    }

    /// <summary>
    /// The stored settings, each falling back to its default when missing or unreadable. Static so the review recompute,
    /// which this service calls when the default cycle changes, can read them without a dependency cycle.
    /// </summary>
    internal static async Task<AppSettingsValues> ReadValuesAsync(VitalsDbContext db, CancellationToken cancellationToken)
    {
        var stored = await db.AppSettings
```

Then, at the end of the same method:

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
            : Defaults.ExpiryReminderWindows;
        return new SettingsSnapshot(new AppSettingsValues(days, windows), version);
    }
```

with:

```csharp
            : Defaults.ExpiryReminderWindows;
        return new AppSettingsValues(days, windows);
    }
```

- [ ] **Step 6: Add the server-owned save**

`src/Vitals.Data/ServerWrites.cs`:

```csharp
using Microsoft.EntityFrameworkCore;

namespace Vitals.Data;

/// <summary>
/// Saves for writes the server makes on its own behalf (reviews, review-date recomputes, cascaded archives). Records
/// keep <c>ConcurrencyStamp</c> in every UPDATE's WHERE clause, so such a write collides with an editor's save made
/// since it loaded the rows. The caller then reloads and tries once more (<see cref="Attempts"/>), instead of failing
/// the user's action.
/// </summary>
internal static class ServerWrites
{
    public const int Attempts = 2;

    /// <summary>
    /// Saves. On a concurrency failure, clears the tracker and returns false so the caller can reload and retry.
    /// Every other database error is a real error and is rethrown.
    /// </summary>
    public static async Task<bool> TrySaveAsync(VitalsDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
```

- [ ] **Step 7: Add the recompute service**

`src/Vitals.Data/Reviews/ReviewScheduleService.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Reviews;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Data.Reviews;

/// <summary>
/// The review cycles in force: each system class's cycle (inactive classes included, since records may still hold
/// them) and the default cycle from the settings. Load once per run, never once per record.
/// </summary>
public sealed class ReviewCycles(IReadOnlyDictionary<string, int> classCycleDays, int defaultCycleDays)
{
    public int DefaultCycleDays => defaultCycleDays;

    /// <summary>The class's own cycle, or null when the class is unknown or has none. Codes ignore case.</summary>
    public int? ForClass(string? classCode) =>
        classCode is not null && classCycleDays.TryGetValue(classCode, out var days) ? days : null;

    /// <summary>
    /// Spec 4.6: (last review, or creation) + the class's cycle, or the default when the class has none.
    /// A component passes its system's class.
    /// </summary>
    public DateOnly NextReviewDue(RecordEntity record, string? systemClassCode) =>
        ReviewSchedule.NextReviewDue(record.LastReviewedAt, record.CreatedAt, ForClass(systemClassCode), defaultCycleDays);
}

/// <summary>
/// How a recompute went. <see cref="Updated"/> counts the records whose date changed. <see cref="FailedSystemIds"/>
/// lists the systems (each with its components) whose dates could not be saved; each of those records gets its date
/// on its next save or review. <see cref="Aborted"/> is true when the run could not even start.
/// </summary>
public sealed record RecomputeResult(int Updated, IReadOnlyList<Guid> FailedSystemIds, bool Aborted = false)
{
    public int Failed => FailedSystemIds.Count;

    public bool IsComplete => !Aborted && FailedSystemIds.Count == 0;
}

/// <summary>
/// Recomputes <c>NextReviewDue</c> (spec 4.6). <c>NextReviewDue</c> is server-owned: these writes never change a
/// record's <c>ConcurrencyStamp</c>, so they never make an open edit fail. Each system is saved together with its
/// components in its own SaveChanges, retried once after a collision with an editor's save, so one busy system never
/// holds back the others. Records are loaded and saved as entities (no ExecuteUpdate), so the Phase 4 audit
/// interceptor sees every change. The recompute runs after a save that has already committed, so it never throws:
/// systems it cannot save are logged (with their ids) and reported in the result.
/// </summary>
public sealed class ReviewScheduleService(VitalsDbContext db, ILogger<ReviewScheduleService> logger)
{
    public async Task<ReviewCycles> LoadCyclesAsync(CancellationToken cancellationToken = default)
    {
        var classes = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemClass && l.ReviewCycleDays != null)
            .Select(l => new { l.Code, l.ReviewCycleDays })
            .ToListAsync(cancellationToken);
        var settings = await SettingsService.ReadValuesAsync(db, cancellationToken);
        return new ReviewCycles(
            classes.ToDictionary(c => c.Code, c => c.ReviewCycleDays!.Value, StringComparer.OrdinalIgnoreCase),
            settings.DefaultReviewCycleDays);
    }

    /// <summary>The class that sets a record's review cycle: its own for a system, its system's for a component.</summary>
    public async Task<string?> SystemClassAsync(RecordEntity record, CancellationToken cancellationToken = default) => record switch
    {
        SystemRecord system => system.ClassCode,
        ComponentRecord component => await db.Records
            .OfType<SystemRecord>()
            .Where(s => s.Id == component.SystemId)
            .Select(s => s.ClassCode)
            .SingleAsync(cancellationToken),
        _ => null,
    };

    /// <summary>
    /// Recomputes a system and all its components (archived ones too, so restoring them needs no recompute).
    /// Called when the system's class changes.
    /// </summary>
    public Task<RecomputeResult> RecomputeSystemAsync(Guid systemId, CancellationToken cancellationToken = default) =>
        RecomputeAsync([systemId], "the system's class changed", cancellationToken);

    /// <summary>
    /// Recomputes every record, one system at a time. Called when a class's review cycle or the default cycle changes;
    /// <paramref name="reason"/> names that change in the log.
    /// </summary>
    public async Task<RecomputeResult> RecomputeAllAsync(string reason, CancellationToken cancellationToken = default)
    {
        List<Guid> systemIds;
        try
        {
            systemIds = await db.Records.OfType<SystemRecord>().AsNoTracking().Select(s => s.Id).ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Review dates were not recomputed after {Reason}: the systems could not be read.", reason);
            return new RecomputeResult(0, [], Aborted: true);
        }

        return await RecomputeAsync(systemIds, reason, cancellationToken);
    }

    private async Task<RecomputeResult> RecomputeAsync(IReadOnlyList<Guid> systemIds, string reason, CancellationToken cancellationToken)
    {
        ReviewCycles cycles;
        try
        {
            cycles = await LoadCyclesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Review dates were not recomputed after {Reason}: the review cycles could not be read.", reason);
            return new RecomputeResult(0, systemIds, Aborted: true);
        }

        var updated = 0;
        var failed = new List<Guid>();
        foreach (var systemId in systemIds)
        {
            try
            {
                if (await RecomputeOneSystemAsync(systemId, cycles, cancellationToken) is { } changed)
                {
                    updated += changed;
                }
                else
                {
                    failed.Add(systemId);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Review dates of system {SystemId} were not recomputed after {Reason}.", systemId, reason);
                failed.Add(systemId);
            }
        }

        if (failed.Count > 0)
        {
            logger.LogWarning(
                "Review dates of {Count} system(s) were not recomputed after {Reason}; each record gets its date on its next save or review. Systems: {SystemIds}",
                failed.Count,
                reason,
                string.Join(", ", failed));
        }

        return new RecomputeResult(updated, failed);
    }

    /// <summary>
    /// One system and its components, in one SaveChanges, retried once. Returns the number of records changed, or
    /// null when editors' saves won twice.
    /// </summary>
    private async Task<int?> RecomputeOneSystemAsync(Guid systemId, ReviewCycles cycles, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var system = await db.Records.OfType<SystemRecord>().SingleOrDefaultAsync(s => s.Id == systemId, cancellationToken);
            if (system is null)
            {
                return 0;
            }

            var components = await db.Records.OfType<ComponentRecord>().Where(c => c.SystemId == systemId).ToListAsync(cancellationToken);
            var changed = 0;
            foreach (var record in components.Prepend<RecordEntity>(system))
            {
                var due = cycles.NextReviewDue(record, system.ClassCode);
                if (record.NextReviewDue != due)
                {
                    record.NextReviewDue = due;
                    changed++;
                }
            }

            if (changed == 0 || await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return changed;
            }
        }

        return null;
    }
}
```

- [ ] **Step 8: Add the shortcut later tasks use**

`tests/Vitals.Data.Tests/Support/TestServices.cs`:

```csharp
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Data.Reviews;

namespace Vitals.Data.Tests.Support;

/// <summary>Services that other services depend on, built the way tests that are not about them need them.</summary>
internal static class TestServices
{
    public static ReviewScheduleService ReviewSchedule(VitalsDbContext db) => new(db, NullLogger<ReviewScheduleService>.Instance);
}
```

- [ ] **Step 9: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 129, Skipped: 0, Total: 129`

- [ ] **Step 10: Commit**

```bash
git add Directory.Packages.props src/Vitals.Data/Vitals.Data.csproj src/Vitals.Data/ServerWrites.cs src/Vitals.Data/Reviews/ReviewScheduleService.cs src/Vitals.Data/Settings/SettingsService.cs tests/Vitals.Data.Tests/Support/BeforeEachSave.cs tests/Vitals.Data.Tests/Support/TestLogger.cs tests/Vitals.Data.Tests/Support/TestServices.cs tests/Vitals.Data.Tests/Reviews/ReviewScheduleServiceTests.cs
git commit -m "feat(data): review-date recompute service

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Recompute review dates when a class cycle or the default cycle changes

Spec 4.6 lists two administrator triggers: a class's `ReviewCycleDays` changes, or the default cycle changes. `LookupService.ReplaceCategoryAsync` and `SettingsService.UpdateAsync` now call `ReviewScheduleService.RecomputeAllAsync`, but only when a cycle really changed, and only after their own save succeeded. They do not recompute inside the same save: a record collision would then fail the administrator's change with a misleading "someone else changed these values".

Both services gain a constructor parameter, so every `new LookupService(db)` and `new SettingsService(db)` in the existing tests changes. `ReviewScheduleService` and logging (`AddLogging`, for its `ILogger`) are registered in `AddVitalsData` in this task, because the DI test resolves both services. The recompute names its trigger in the log, so an incomplete run after a lookup or settings save says which change caused it; the lookup and settings results are not affected.

**Files:**
- Modify: `src/Vitals.Data/Lookups/LookupService.cs`, `src/Vitals.Data/Settings/SettingsService.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs`, `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Pass the recompute service in the existing tests**

```bash
perl -pi -e 's/new (LookupService|SettingsService)\((\w+)\)/new $1($2, TestServices.ReviewSchedule($2))/g' tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs
```

- [ ] **Step 2: Write the failing tests**

In `tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs`, replace:

```csharp
    [Fact]
    public async Task The_inverse_label_is_trimmed_and_stored()
```

with:

```csharp
    [Fact]
    public async Task Changing_a_class_review_cycle_recomputes_the_review_dates_without_touching_stamps()
    {
        SystemRecord system;
        ComponentRecord component;
        await using (var db = _database.CreateContext())
        {
            system = await TestData.AddSystemAsync(db);
            component = TestData.Component(system);
            db.Records.Add(component);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            var service = new LookupService(db, TestServices.ReviewSchedule(db));
            var classes = (await service.ListAsync(LookupCategories.SystemClass, includeInactive: true)).Value!;
            var changed = classes.Values.Select(v => v.Code == "A" ? v with { ReviewCycleDays = 30 } : v).ToList();

            Assert.True((await service.ReplaceCategoryAsync(LookupCategories.SystemClass, changed, classes.Version)).IsOk);
        }

        await using var read = _database.CreateContext();
        var today = DateOnly.FromDateTime(TestData.Now);
        var storedSystem = await read.Records.SingleAsync(r => r.Id == system.Id);
        var storedComponent = await read.Records.SingleAsync(r => r.Id == component.Id);
        Assert.Equal((today.AddDays(30), system.ConcurrencyStamp), (storedSystem.NextReviewDue, storedSystem.ConcurrencyStamp));
        Assert.Equal((today.AddDays(30), component.ConcurrencyStamp), (storedComponent.NextReviewDue, storedComponent.ConcurrencyStamp));
    }

    [Fact]
    public async Task Changing_a_class_label_leaves_the_review_dates_alone()
    {
        Guid systemId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.NextReviewDue = new DateOnly(2030, 1, 1); // a recompute would change this
            await db.SaveChangesAsync();
            systemId = system.Id;
        }

        await using (var db = _database.CreateContext())
        {
            var service = new LookupService(db, TestServices.ReviewSchedule(db));
            var classes = (await service.ListAsync(LookupCategories.SystemClass, includeInactive: true)).Value!;
            var relabelled = classes.Values.Select(v => v with { Label = $"Class {v.Code}" }).ToList();

            Assert.True((await service.ReplaceCategoryAsync(LookupCategories.SystemClass, relabelled, classes.Version)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(new DateOnly(2030, 1, 1), (await read.Records.SingleAsync(r => r.Id == systemId)).NextReviewDue);
    }

    [Fact]
    public async Task The_inverse_label_is_trimmed_and_stored()
```

In `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`, replace:

```csharp
    [Fact]
    public async Task A_database_error_that_is_not_a_rival_change_is_not_reported_as_a_conflict()
```

with:

```csharp
    [Fact]
    public async Task Changing_the_default_cycle_recomputes_the_review_dates_of_records_without_a_class_cycle()
    {
        SystemRecord system;
        await using (var db = _database.CreateContext())
        {
            system = await TestData.AddSystemAsync(db); // class A, but no SystemClass lookups exist here, so the default applies
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [30]), 0)).IsOk);
        }

        await using var read = _database.CreateContext();
        var stored = await read.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal((DateOnly.FromDateTime(TestData.Now).AddDays(180), system.ConcurrencyStamp), (stored.NextReviewDue, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task Saving_the_same_default_cycle_leaves_the_review_dates_alone()
    {
        Guid systemId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.NextReviewDue = new DateOnly(2030, 1, 1); // a recompute would change this
            await db.SaveChangesAsync();
            systemId = system.Id;
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [60, 30]), 0)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(new DateOnly(2030, 1, 1), (await read.Records.SingleAsync(r => r.Id == systemId)).NextReviewDue);
    }

    [Fact]
    public async Task A_database_error_that_is_not_a_rival_change_is_not_reported_as_a_conflict()
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
using Vitals.Data.Lookups;
using Vitals.Data.Settings;
```

with:

```csharp
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<SettingsService>());
```

with:

```csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<SettingsService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewScheduleService>());
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `error CS1729: 'LookupService' does not contain a constructor that takes 2 arguments` (the build fails; `SettingsService` is reported the same way).

- [ ] **Step 4: Recompute after a class cycle changes**

In `src/Vitals.Data/Lookups/LookupService.cs`, replace:

```csharp
using Vitals.Data.Entities;

namespace Vitals.Data.Lookups;
```

with:

```csharp
using Vitals.Data.Entities;
using Vitals.Data.Reviews;

namespace Vitals.Data.Lookups;
```

In `src/Vitals.Data/Lookups/LookupService.cs`, replace:

```csharp
public sealed class LookupService(VitalsDbContext db)
```

with:

```csharp
public sealed class LookupService(VitalsDbContext db, ReviewScheduleService reviewSchedule)
```

In the summary of `ReplaceCategoryAsync`:

In `src/Vitals.Data/Lookups/LookupService.cs`, replace:

```csharp
    /// Link types need an inverse label; other categories may not have one. Changing a class's review cycle does not recompute NextReviewDue here;
    /// the review recompute service (Phase 2b) does that.
```

with:

```csharp
    /// Link types need an inverse label; other categories may not have one. When a class's review cycle changes, every
    /// record's NextReviewDue is recomputed right after the save (<see cref="ReviewScheduleService.RecomputeAllAsync"/>).
```

In `src/Vitals.Data/Lookups/LookupService.cs`, replace:

```csharp
        foreach (var value in cleaned)
        {
            var row = existing.FirstOrDefault(r => string.Equals(r.Code, value.Code, StringComparison.OrdinalIgnoreCase));
```

with:

```csharp
        // Only a changed cycle on an existing class can move a due date: added classes and deleted ones are not in use.
        var cyclesChanged = false;
        foreach (var value in cleaned)
        {
            var row = existing.FirstOrDefault(r => string.Equals(r.Code, value.Code, StringComparison.OrdinalIgnoreCase));
```

In `src/Vitals.Data/Lookups/LookupService.cs`, replace:

```csharp
            row.Label = value.Label;
            row.SortOrder = value.SortOrder;
```

with:

```csharp
            cyclesChanged |= row.ReviewCycleDays != value.ReviewCycleDays;
            row.Label = value.Label;
            row.SortOrder = value.SortOrder;
```

In `src/Vitals.Data/Lookups/LookupService.cs`, replace:

```csharp
            return OperationResult<LookupList>.Conflict(ChangedMessage);
        }

        return OperationResult<LookupList>.Ok(new LookupList(await LoadAsync(canonical, includeInactive: true, cancellationToken), counter.Value));
```

with:

```csharp
            return OperationResult<LookupList>.Conflict(ChangedMessage);
        }

        if (cyclesChanged)
        {
            // After the save, not in it: a collision with an editor's record save must not undo the administrator's change.
            // The recompute logs any system it could not update and never throws.
            await reviewSchedule.RecomputeAllAsync("a system class's review cycle changed", cancellationToken);
        }

        return OperationResult<LookupList>.Ok(new LookupList(await LoadAsync(canonical, includeInactive: true, cancellationToken), counter.Value));
```

- [ ] **Step 5: Recompute after the default cycle changes**

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
using Vitals.Data.Lookups;

namespace Vitals.Data.Settings;
```

with:

```csharp
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;

namespace Vitals.Data.Settings;
```

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
public sealed class SettingsService(VitalsDbContext db)
```

with:

```csharp
public sealed class SettingsService(VitalsDbContext db, ReviewScheduleService reviewSchedule)
```

In the summary of `UpdateAsync`:

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
    /// the administrator edited; if the settings changed since, the result is Conflict and nothing is written. A changed default review cycle does not recompute NextReviewDue here;
    /// the review recompute service (Phase 2b) does that.
```

with:

```csharp
    /// the administrator edited; if the settings changed since, the result is Conflict and nothing is written. When the
    /// default review cycle changes, every record's NextReviewDue is recomputed right after the save
    /// (<see cref="ReviewScheduleService.RecomputeAllAsync"/>).
```

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
        await UpsertAsync(DefaultReviewCycleDaysKey, JsonSerializer.Serialize(values.DefaultReviewCycleDays), cancellationToken);
```

with:

```csharp
        var before = await ReadValuesAsync(db, cancellationToken);
        await UpsertAsync(DefaultReviewCycleDaysKey, JsonSerializer.Serialize(values.DefaultReviewCycleDays), cancellationToken);
```

In `src/Vitals.Data/Settings/SettingsService.cs`, replace:

```csharp
            return OperationResult<SettingsSnapshot>.Conflict(ChangedMessage);
        }

        return OperationResult<SettingsSnapshot>.Ok(await GetAsync(cancellationToken));
```

with:

```csharp
            return OperationResult<SettingsSnapshot>.Conflict(ChangedMessage);
        }

        if (before.DefaultReviewCycleDays != values.DefaultReviewCycleDays)
        {
            // After the save, not in it: a collision with an editor's record save must not undo the administrator's change.
            // The recompute logs any system it could not update and never throws.
            await reviewSchedule.RecomputeAllAsync("the default review cycle changed", cancellationToken);
        }

        return OperationResult<SettingsSnapshot>.Ok(await GetAsync(cancellationToken));
```

- [ ] **Step 6: Register the recompute service**

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
using Vitals.Data.Lookups;
using Vitals.Data.Settings;
```

with:

```csharp
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);

        services.TryAddScoped<LookupService>();
```

with:

```csharp
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.AddLogging();

        services.TryAddScoped<ReviewScheduleService>();
        services.TryAddScoped<LookupService>();
```

- [ ] **Step 7: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 133, Skipped: 0, Total: 133`

- [ ] **Step 8: Commit**

```bash
git add src/Vitals.Data/Lookups/LookupService.cs src/Vitals.Data/Settings/SettingsService.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): recompute review dates when a review cycle changes

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: The validation snapshot knows each code's stored spelling

Records store `server.environment` and `recordLink.linkType` values with the lookup's spelling (design log, "Lookup codes keep the stored spelling"). `DbFieldValidationContext` already holds every Environment and LinkType code in case-insensitive sets, so `HashSet.TryGetValue` returns the stored spelling with no further query. `RecordService` (Task 7) uses these two methods after validation.

**Files:**
- Modify: `src/Vitals.Data/Validation/DbFieldValidationContext.cs`
- Test: `tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs`

- [ ] **Step 1: Write the failing test**

In `tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs`, replace:

```csharp
    [Fact]
    public async Task Link_type_codes_ignore_case_and_include_inactive_ones()
```

with:

```csharp
    [Fact]
    public async Task Codes_report_their_stored_spelling()
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Code == "Integration")).IsActive = false;
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.Equal("Production", context.CanonicalEnvironment(" production "));
        Assert.Equal("Integration", context.CanonicalEnvironment("INTEGRATION"));
        Assert.Null(context.CanonicalEnvironment("Staging"));
        Assert.Equal("depends-on", context.CanonicalLinkType("Depends-On"));
        Assert.Null(context.CanonicalLinkType("Production"));
    }

    [Fact]
    public async Task Link_type_codes_ignore_case_and_include_inactive_ones()
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~DbFieldValidationContextTests"`
Expected: `error CS1061: 'DbFieldValidationContext' does not contain a definition for 'CanonicalEnvironment'` (the build fails).

- [ ] **Step 3: Add the two methods**

In `src/Vitals.Data/Validation/DbFieldValidationContext.cs`, replace:

```csharp
    public bool IsKnownLinkType(string code) => _linkTypes.Contains(code.Trim());
```

with:

```csharp
    public bool IsKnownLinkType(string code) => _linkTypes.Contains(code.Trim());

    /// <summary>The environment code as the lookup stores it ("Production" for "production"), or null when unknown.</summary>
    public string? CanonicalEnvironment(string code) => _environments.TryGetValue(code.Trim(), out var stored) ? stored : null;

    /// <summary>The link type code as the lookup stores it ("depends-on" for "Depends-On"), or null when unknown.</summary>
    public string? CanonicalLinkType(string code) => _linkTypes.TryGetValue(code.Trim(), out var stored) ? stored : null;
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 134, Skipped: 0, Total: 134`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Validation/DbFieldValidationContext.cs tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs
git commit -m "feat(data): the validation snapshot reports each code's stored spelling

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: `Records.ArchiveBatchId` and the `ArchiveBatch` migration

Archiving a system archives its components, and restoring it must bring back exactly those, not a component someone had archived on its own before. A nullable `ArchiveBatchId` records which archive action archived each record. Archive (Task 10) sets one new id on the record and on the components it cascades to. Restore brings back the records with that id and clears it. The column needs no index: restore reads one system's components, which the existing `SystemId` index already finds.

This is the phase's only schema change, in a new migration `ArchiveBatch` for each provider. `Initial` is merged and is not touched.

**Files:**
- Modify: `src/Vitals.Data/Entities/RecordEntity.cs`
- Create: `src/Vitals.Data.Sqlite/Migrations/<timestamp>_ArchiveBatch.cs` and `.Designer.cs`, and the same in `src/Vitals.Data.SqlServer/Migrations/` (generated); both `VitalsDbContextModelSnapshot.cs` files change
- Test: `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`

- [ ] **Step 1: Expect the second migration**

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        await using var db = SqliteContext(connection);

        Assert.EndsWith("_Initial", db.Database.GetMigrations().First());
```

with:

```csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
```

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        using var db = SqlServerContext(guard);

        Assert.EndsWith("_Initial", db.Database.GetMigrations().First());
```

with:

```csharp
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
```

- [ ] **Step 2: Run the migration tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~MigrationTests"`
Expected: `Failed: 2, Passed: 2, Skipped: 0, Total: 4` Both `*_model_matches_its_migrations*` tests fail: only `Initial` exists.

- [ ] **Step 3: Add the column to the model**

In `src/Vitals.Data/Entities/RecordEntity.cs`, replace:

```csharp
    public bool IsArchived { get; set; }
```

with:

```csharp
    public bool IsArchived { get; set; }

    /// <summary>
    /// Set by an archive on the record and on every component it archives with it, so a restore brings back exactly
    /// those. Null while the record is active.
    /// </summary>
    public Guid? ArchiveBatchId { get; set; }
```

- [ ] **Step 4: See the pending-model guard at work**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Failed: 107, Passed: 27, Skipped: 0, Total: 134` Every database test now fails: `Migrate()` refuses a model that has changes no migration covers (`PendingModelChangesWarning`). This is the guard from Phase 2a working.

- [ ] **Step 5: Generate the migration for both providers**

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add ArchiveBatch --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet tool run dotnet-ef migrations add ArchiveBatch --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Neither command needs a database. Each provider gets `<timestamp>_ArchiveBatch.cs` and `<timestamp>_ArchiveBatch.Designer.cs`, and its `VitalsDbContextModelSnapshot.cs` gains the property. Check `Up` in both: it holds exactly one `migrationBuilder.AddColumn<Guid>(name: "ArchiveBatchId", table: "Records", … nullable: true)`, with `type: "TEXT"` for SQLite and `type: "uniqueidentifier"` for SQL Server. `Down` holds the matching `DropColumn`.

Run: `grep -c "ArchiveBatchId" src/Vitals.Data.Sqlite/Migrations/*_ArchiveBatch.cs src/Vitals.Data.SqlServer/Migrations/*_ArchiveBatch.cs`
Expected: `_ArchiveBatch.cs:2` for each file (one `AddColumn`, one `DropColumn`).

- [ ] **Step 6: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 134, Skipped: 0, Total: 134`

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Data/Entities/RecordEntity.cs src/Vitals.Data.Sqlite/Migrations src/Vitals.Data.SqlServer/Migrations tests/Vitals.Data.Tests/Migrations/MigrationTests.cs
git commit -m "feat(data): records remember which archive action archived them

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: `RecordService`: creating systems and components

The save pipeline, used by create here and by update (Task 8) and upgrade (Task 11):
1. Load the template version the record follows.
2. Check the columns. Name is required (at most 200 characters). Short description (500), owner name (200) and owner email (320, valid format) are optional. Aliases are trimmed, blanks dropped, duplicates (ignoring case) dropped, each at most 200 characters. `TypeCode` (required for systems) and `ClassCode` (systems only, required) must be active lookup codes for new values. A code the record already holds stays valid when it has been deactivated since. Both are stored in the lookup's spelling.
3. Check a component's place when the input gives one (`RecordInput.Placement`): its parent must be a top-level, non-archived component of the same system. Without a placement, a new component goes directly under its system and an existing one stays where it is, so a whole-record save that leaves placement out never moves anything.
4. Build a `DbFieldValidationContext` snapshot and run `DocumentProcessor` (the previous document is the stored one on update). Every error so far comes back as one Invalid result, and nothing is written.
5. Check the name among active siblings, trimmed and ignoring case, in memory (Conflict).
6. Copy the values in. Rewrite `server.environment` and `recordLink.linkType` to the lookup's spelling (`LookupSpelling`). Compute `NextReviewDue` (a component uses its system's class). Rebuild `ExpiryWatches` and `FieldIndex` through the change tracker, so they are saved in the same `SaveChanges` (one transaction) as the record.

Create also checks the template: it must exist (Invalid at `templateId`), apply to the record's kind (Invalid), and not be archived at save time (Conflict, the backstop for a template archived while the form was open). A component also needs an existing system (NotFound) that is not archived (Conflict).

`RecordService` is a partial class, one file per concern, so later tasks add files instead of editing this one. `RecordService.Details.cs` builds the read model. In this task it leaves `Components`, the knowledge-entry counts and `Expiring` empty; Task 9 replaces the file. `RecordService.Placement.cs` is replaced in Task 10, which adds the rules for moving a component.

**Files:**
- Create: `src/Vitals.Data/Records/RecordModels.cs` (`RecordKind`, `ComponentPlacement`, `RecordInput`, `RecordDetails`, `ComponentNode`, `ExpiringItem`)
- Create: `src/Vitals.Data/Records/LookupSpelling.cs`
- Create: `src/Vitals.Data/Records/RecordService.cs`, `RecordService.Placement.cs`, `RecordService.Details.cs`
- Create: `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`
- Test: `tests/Vitals.Data.Tests/Records/RecordServiceCreateTests.cs`

- [ ] **Step 1: Add the test base for record services**

Each test class that works with records derives from it. It seeds the default lookups, a system template and a component template through `TemplateService`, and builds the services with a `FakeTimeProvider` and a `TestUser`.

`tests/Vitals.Data.Tests/Support/RecordTestBase.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// A fresh database with the default lookups, a system template ("Vended System") and a component template
/// ("Interface"), and builders for the record services. Every test class that works with records derives from it.
/// </summary>
public abstract class RecordTestBase(TestDatabase database) : IAsyncLifetime
{
    /// <summary>Vendor fields: a required text, a watched date, a list of certificates and a record link.</summary>
    public const string SystemDefinition = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 },
            { "key": "certificates", "section": "vendor", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 30 },
            { "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 }
          ]
        }
        """;

    /// <summary>A schedule and a list of secrets.</summary>
    public const string ComponentDefinition = """
        {
          "sections": [ { "key": "job", "title": "Job", "order": 40 } ],
          "fields": [
            { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "order": 10 },
            { "key": "secrets", "section": "job", "label": "Secrets", "type": "list", "settings": { "itemType": "secret" }, "order": 20 }
          ]
        }
        """;

    protected static readonly FieldTypeRegistry Registry = FieldTypeRegistry.CreateDefault();

    protected static readonly DateOnly Today = DateOnly.FromDateTime(TestData.Now);

    protected RecordTestBase()
        : this(new TestDatabase())
    {
    }

    protected TestDatabase Database { get; } = database;

    protected FakeTimeProvider Clock { get; } = new(new DateTimeOffset(TestData.Now));

    protected ICurrentUser User { get; } = new TestUser();

    protected Guid SystemTemplateId { get; private set; }

    protected Guid ComponentTemplateId { get; private set; }

    public async Task InitializeAsync()
    {
        await using var db = Database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
        SystemTemplateId = await AddTemplateAsync(db, "Vended System", TemplateAppliesTo.System, SystemDefinition);
        ComponentTemplateId = await AddTemplateAsync(db, "Interface", TemplateAppliesTo.Component, ComponentDefinition);
    }

    public Task DisposeAsync()
    {
        Database.Dispose();
        return Task.CompletedTask;
    }

    protected static TemplateDefinition Definition(string json) => JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options)!;

    protected static RecordDocument Doc(string valuesJson) => new() { Values = JsonNode.Parse(valuesJson)!.AsObject() };

    protected static string Describe<T>(OperationResult<T> result)
        where T : notnull =>
        $"{result.Status}: {result.Message} {string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}"))}";

    protected TemplateService Templates(VitalsDbContext db) => new(db, new TemplateDefinitionValidator(Registry), Clock, User);

    protected RecordService Records(VitalsDbContext db) =>
        new(db, Registry, new DocumentProcessor(Registry), new RecordProjector(Registry), TestServices.ReviewSchedule(db), Clock, User);

    protected async Task<Guid> AddTemplateAsync(VitalsDbContext db, string name, TemplateAppliesTo appliesTo, string definitionJson)
    {
        var result = await Templates(db).CreateAsync(new NewTemplate(name, appliesTo, null, Definition(definitionJson)));
        Assert.True(result.IsOk, Describe(result));
        return result.Value!.Id;
    }

    protected RecordInput SystemInput(string name = "Harbor HR", string valuesJson = "{}", string classCode = "A") => new()
    {
        Name = name,
        TypeCode = "Vended",
        ClassCode = classCode,
        TemplateId = SystemTemplateId,
        Document = Doc(valuesJson),
    };

    protected RecordInput ComponentInput(string name = "Payroll export feed", Guid? parentComponentId = null, string valuesJson = "{}") => new()
    {
        Name = name,
        TemplateId = ComponentTemplateId,
        Placement = parentComponentId is null ? null : new ComponentPlacement(parentComponentId, 0),
        Document = Doc(valuesJson),
    };

    protected async Task<RecordDetails> CreateSystemAsync(RecordInput? input = null)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).CreateSystemAsync(input ?? SystemInput());
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    protected async Task<RecordDetails> CreateComponentAsync(Guid systemId, RecordInput? input = null)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).CreateComponentAsync(systemId, input ?? ComponentInput());
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    /// <summary>
    /// What an editor's client sends back after changing nothing: the record as read, with its stamp. A component's
    /// placement is left out, so the save keeps it where it is.
    /// </summary>
    protected static RecordInput Edit(RecordDetails details) => new()
    {
        Name = details.Name,
        ShortDescription = details.ShortDescription,
        Aliases = [.. details.Aliases],
        TypeCode = details.TypeCode,
        ClassCode = details.ClassCode,
        OwnerName = details.OwnerName,
        OwnerEmail = details.OwnerEmail,
        TemplateId = details.TemplateId,
        Document = details.Document.Clone(),
        ConcurrencyStamp = details.ConcurrencyStamp,
    };
}
```

- [ ] **Step 2: Write the failing tests**

`tests/Vitals.Data.Tests/Records/RecordServiceCreateTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceCreateTests : RecordTestBase
{
    [Fact]
    public async Task Creating_a_system_stores_trimmed_columns_in_the_lookups_spelling()
    {
        var details = await CreateSystemAsync(new RecordInput
        {
            Name = " Harbor HR ",
            ShortDescription = " HR and payroll for Riverton staff. ",
            Aliases = [" Harbor ", "", null, "harbor", "HRIS"],
            TypeCode = "vended",
            ClassCode = "a",
            OwnerName = " Dana Wells ",
            OwnerEmail = "dana.wells@riverton.gov",
            TemplateId = SystemTemplateId,
            Document = Doc("""{"vendorName":" Northwind HR ","longDescription":"<p>Payroll<script>alert(1)</script></p>"}"""),
        });

        Assert.Equal(RecordKind.System, details.Kind);
        Assert.Equal(("Harbor HR", "HR and payroll for Riverton staff."), (details.Name, details.ShortDescription));
        Assert.Equal(["Harbor", "HRIS"], details.Aliases);
        Assert.Equal(("Vended", "A"), (details.TypeCode, details.ClassCode));
        Assert.Equal(("Dana Wells", "dana.wells@riverton.gov"), (details.OwnerName, details.OwnerEmail));
        Assert.Equal(("Vended System", 1, 1), (details.TemplateName, details.TemplateVersion, details.TemplateCurrentVersion));
        Assert.Equal((TestData.Now, "Michael Munnis", TestData.Now, "Michael Munnis"), (details.CreatedAt, details.CreatedBy, details.UpdatedAt, details.UpdatedBy));
        Assert.Equal(Today.AddDays(90), details.NextReviewDue);
        Assert.Equal("Northwind HR", details.Document.Values["vendorName"]!.GetValue<string>());
        Assert.Equal("<p>Payroll</p>", details.Document.Values["longDescription"]!.GetValue<string>());
        Assert.Empty(details.MissingRequired);
        Assert.False(details.IsArchived);

        await using var db = Database.CreateContext();
        var stored = await db.Records.OfType<SystemRecord>().SingleAsync();
        Assert.Equal((details.Id, details.ConcurrencyStamp, "Vended", "A"), (stored.Id, stored.ConcurrencyStamp, stored.TypeCode, stored.ClassCode));
    }

    [Fact]
    public async Task Empty_required_fields_are_reported_but_do_not_block_the_save()
    {
        var details = await CreateSystemAsync();

        Assert.Equal(["vendorName"], details.MissingRequired);
        Assert.Equal(1, details.Document.SchemaVersion);
    }

    [Fact]
    public async Task Invalid_columns_and_values_are_reported_at_their_paths_and_nothing_is_saved()
    {
        await using (var db = Database.CreateContext())
        {
            var result = await Records(db).CreateSystemAsync(new RecordInput
            {
                Name = "  ",
                Aliases = ["Harbor", new string('x', 201)],
                OwnerEmail = "dana at riverton",
                TemplateId = SystemTemplateId,
                Document = Doc("""{"renewalDate":"next March","nope":"x"}"""),
            });

            Assert.Equal(OperationStatus.Invalid, result.Status);
            Assert.Equal(
                [
                    new FieldError("name", "Enter a name."),
                    new FieldError("ownerEmail", "Enter a valid email address."),
                    new FieldError("aliases[1]", "Use at most 200 characters."),
                    new FieldError("typeCode", "Choose a system type."),
                    new FieldError("classCode", "Choose a system class."),
                    new FieldError("values.renewalDate", "Enter a date as YYYY-MM-DD."),
                    new FieldError("values.nope", "This field is not part of the template or the record's added fields."),
                ],
                result.Errors);
        }

        await using var read = Database.CreateContext();
        Assert.Empty(await read.Records.ToListAsync());
    }

    [Fact]
    public async Task New_values_must_be_known_active_lookup_codes()
    {
        await using (var db = Database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "Developed")).IsActive = false;
            await db.SaveChangesAsync();
        }

        await using var context = Database.CreateContext();
        var result = await Records(context).CreateSystemAsync(SystemInput() with { TypeCode = "developed", ClassCode = "Z" });

        Assert.Equal(
            [
                new FieldError("typeCode", "Developed is no longer offered. Choose another system type."),
                new FieldError("classCode", "Z is not a system class."),
            ],
            result.Errors);
    }

    [Fact]
    public async Task Environments_and_link_types_in_the_document_take_the_lookups_spelling()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));

        var details = await CreateSystemAsync(SystemInput(valuesJson: $$"""
            {
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "PRODUCTION" } ],
              "upstream": { "recordId": "{{erp.Id}}", "linkType": "Depends-On" }
            }
            """));

        Assert.Equal("Production", details.Document.Values["environments"]![0]!["environment"]!.GetValue<string>());
        Assert.Equal("depends-on", details.Document.Values["upstream"]!["linkType"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_projections_are_written_with_the_record()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));

        var details = await CreateSystemAsync(SystemInput(valuesJson: $$"""
            {
              "renewalDate": "2027-03-31",
              "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ],
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "ips": "10.20.4.11", "environment": "production" } ],
              "upstream": { "recordId": "{{erp.Id}}", "linkType": "depends-on" }
            }
            """));

        await using var db = Database.CreateContext();
        var watches = await db.ExpiryWatches.Where(w => w.RecordId == details.Id).OrderBy(w => w.ExpiresOn).ToListAsync();
        Assert.Equal(
            [
                (details.Id, "certificates", WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 12, 1)),
                (details.Id, "renewalDate", WatchKind.Date, "Renewal date", new DateOnly(2027, 3, 31)),
            ],
            watches.Select(w => (w.SystemId, w.FieldKey, w.Kind, w.Name, w.ExpiresOn)));
        var certificateId = Guid.Parse(details.Document.Values["certificates"]![0]!["id"]!.GetValue<string>());
        Assert.Equal(certificateId, watches[0].ItemId);

        var terms = await db.FieldIndex.Where(f => f.RecordId == details.Id).ToListAsync();
        Assert.Equal(
            [
                (IndexTermKind.Environment, "production"),
                (IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"),
                (IndexTermKind.Ip, "10.20.4.11"),
                (IndexTermKind.LinkType, "depends-on"),
            ],
            terms.Select(t => (t.TermKind, t.Value)).OrderBy(t => t.TermKind.ToString(), StringComparer.Ordinal));
        Assert.All(terms, t => Assert.Equal(details.Id, t.SystemId));
    }

    [Fact]
    public async Task A_system_needs_an_active_system_template()
    {
        Guid archivedId;
        await using (var db = Database.CreateContext())
        {
            archivedId = await AddTemplateAsync(db, "Retired System", TemplateAppliesTo.System, "{}");
            Assert.True((await Templates(db).ArchiveAsync(archivedId)).IsOk);
        }

        await using var context = Database.CreateContext();
        var records = Records(context);
        var unknown = await records.CreateSystemAsync(SystemInput() with { TemplateId = Guid.NewGuid() });
        var forComponents = await records.CreateSystemAsync(SystemInput() with { TemplateId = ComponentTemplateId });
        var archived = await records.CreateSystemAsync(SystemInput() with { TemplateId = archivedId });

        Assert.Equal(new FieldError("templateId", "Choose a template."), Assert.Single(unknown.Errors));
        Assert.Equal(new FieldError("templateId", "This template is for components. Choose a system template."), Assert.Single(forComponents.Errors));
        Assert.Equal((OperationStatus.Conflict, "This template is archived. Choose another template."), (archived.Status, archived.Message));
    }

    [Fact]
    public async Task System_names_are_unique_among_active_systems_ignoring_case()
    {
        await CreateSystemAsync();
        var retired = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            (await db.Records.SingleAsync(r => r.Id == retired.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        await using var context = Database.CreateContext();
        var duplicate = await Records(context).CreateSystemAsync(SystemInput(" harbor hr "));
        var reused = await Records(context).CreateSystemAsync(SystemInput("permit portal"));

        Assert.Equal((OperationStatus.Conflict, "A system named Harbor HR already exists."), (duplicate.Status, duplicate.Message));
        Assert.True(reused.IsOk, Describe(reused));
    }

    [Fact]
    public async Task A_component_belongs_to_its_system_and_follows_the_systems_review_cycle()
    {
        var system = await CreateSystemAsync(SystemInput(classCode: "B"));

        var component = await CreateComponentAsync(system.Id, ComponentInput() with { TypeCode = "developed", Placement = new ComponentPlacement(null, 3) });

        Assert.Equal(RecordKind.Component, component.Kind);
        Assert.Equal((system.Id, "Harbor HR", (Guid?)null, 3), (component.SystemId, component.SystemName, component.ParentComponentId, component.SortOrder));
        Assert.Equal(("Developed", (string?)null), (component.TypeCode, component.ClassCode));
        Assert.Equal(Today.AddDays(180), component.NextReviewDue);
        Assert.Equal("Interface", component.TemplateName);
    }

    [Fact]
    public async Task A_component_needs_an_active_system_and_a_component_template()
    {
        var system = await CreateSystemAsync();
        var archived = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            (await db.Records.SingleAsync(r => r.Id == archived.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        await using var context = Database.CreateContext();
        var records = Records(context);
        var missing = await records.CreateComponentAsync(Guid.NewGuid(), ComponentInput());
        var underArchived = await records.CreateComponentAsync(archived.Id, ComponentInput());
        var systemTemplate = await records.CreateComponentAsync(system.Id, ComponentInput() with { TemplateId = SystemTemplateId });

        Assert.Equal((OperationStatus.NotFound, "This system does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.Conflict, "This system is archived. Restore it before adding components."), (underArchived.Status, underArchived.Message));
        Assert.Equal(new FieldError("templateId", "This template is for systems. Choose a component template."), Assert.Single(systemTemplate.Errors));
    }

    [Fact]
    public async Task Component_names_are_unique_among_siblings_under_the_same_parent()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var feed = await CreateComponentAsync(harbor.Id);
        await CreateComponentAsync(permit.Id);
        await CreateComponentAsync(harbor.Id, ComponentInput(parentComponentId: feed.Id));

        await using var db = Database.CreateContext();
        var duplicate = await Records(db).CreateComponentAsync(harbor.Id, ComponentInput("PAYROLL EXPORT FEED"));

        Assert.Equal((OperationStatus.Conflict, "A component named Payroll export feed already exists here."), (duplicate.Status, duplicate.Message));
    }

    [Fact]
    public async Task Components_nest_two_levels_deep_within_one_system()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var feed = await CreateComponentAsync(harbor.Id);
        var roster = await CreateComponentAsync(harbor.Id, ComponentInput("Roster file", feed.Id));
        var portalApi = await CreateComponentAsync(permit.Id, ComponentInput("Portal API"));

        await using var db = Database.CreateContext();
        var records = Records(db);
        var tooDeep = await records.CreateComponentAsync(harbor.Id, ComponentInput("Retry queue", roster.Id));
        var otherSystem = await records.CreateComponentAsync(harbor.Id, ComponentInput("Retry queue", portalApi.Id));
        var unknown = await records.CreateComponentAsync(harbor.Id, ComponentInput("Retry queue", Guid.NewGuid()));

        Assert.Equal(feed.Id, roster.ParentComponentId);
        Assert.Equal(new FieldError("parentComponentId", "Components can nest two levels deep."), Assert.Single(tooDeep.Errors));
        Assert.Equal(new FieldError("parentComponentId", "Choose a component of the same system."), Assert.Single(otherSystem.Errors));
        Assert.Equal(new FieldError("parentComponentId", "Choose a component of the same system."), Assert.Single(unknown.Errors));
    }

    [Fact]
    public async Task A_components_projections_point_at_its_system()
    {
        var system = await CreateSystemAsync();

        var component = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-11-15" } ] }
            """));

        await using var db = Database.CreateContext();
        var watch = await db.ExpiryWatches.SingleAsync();
        Assert.Equal(
            (component.Id, system.Id, "secrets", WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 11, 15)),
            (watch.RecordId, watch.SystemId, watch.FieldKey, watch.Kind, watch.Name, watch.ExpiresOn));
    }
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~RecordServiceCreateTests"`
Expected: `error CS0234: The type or namespace name 'Records' does not exist in the namespace 'Vitals.Data'` (the build fails).

- [ ] **Step 4: Add the record models**

`src/Vitals.Data/Records/RecordModels.cs`:

```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Data.Records;

public enum RecordKind
{
    System,
    Component,
}

/// <summary>Where a component sits: under a top-level component of its system, or (null) directly under the system.</summary>
public sealed record ComponentPlacement(Guid? ParentComponentId, int SortOrder);

/// <summary>
/// The record write model (spec 5): the editor-owned columns plus the document. Every save sends the whole record.
/// Fields that do not apply to the record's kind are ignored (<see cref="ClassCode"/> and <see cref="Placement"/> on
/// a system).
/// </summary>
public sealed record RecordInput
{
    public string? Name { get; init; }

    public string? ShortDescription { get; init; }

    public IReadOnlyList<string?>? Aliases { get; init; }

    /// <summary>Lookup SystemType. Required for systems, optional for components.</summary>
    public string? TypeCode { get; init; }

    /// <summary>Lookup SystemClass. Systems only (required); components take their system's class.</summary>
    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    /// <summary>Read on create only. A record changes template version only through upgrade-template.</summary>
    public Guid TemplateId { get; init; }

    /// <summary>
    /// Components only. Null keeps the component where it is (a new component goes directly under its system, first).
    /// A value moves it, with the same placement and name checks as <c>MoveAsync</c>.
    /// </summary>
    public ComponentPlacement? Placement { get; init; }

    /// <summary>Values, record-only sections and record-only fields. The server sets <c>schemaVersion</c>.</summary>
    public RecordDocument? Document { get; init; }

    /// <summary>Read on update only: the stamp of the version the editor started from.</summary>
    public Guid ConcurrencyStamp { get; init; }
}

/// <summary>A component in a system's tree, with its sub-components.</summary>
public sealed record ComponentNode(
    Guid Id,
    Guid? ParentComponentId,
    string Name,
    string? ShortDescription,
    string? TypeCode,
    Guid TemplateId,
    int SortOrder,
    DateOnly NextReviewDue,
    bool IsArchived,
    IReadOnlyList<ComponentNode> Children);

/// <summary>A watched date (certificate, secret or date field) of a record or of a component under it (spec 4.6 rollup).</summary>
public sealed record ExpiringItem(
    Guid RecordId,
    string RecordName,
    string FieldKey,
    Guid? ItemId,
    WatchKind Kind,
    string Name,
    DateOnly ExpiresOn);

/// <summary>
/// The record read model (spec 5): the record's columns, its document, the effective layout to render it with, the
/// empty required fields, its components, its knowledge-entry count and every watched date under it.
/// </summary>
public sealed record RecordDetails
{
    public required Guid Id { get; init; }

    public required RecordKind Kind { get; init; }

    /// <summary>Components only: the root system.</summary>
    public Guid? SystemId { get; init; }

    public string? SystemName { get; init; }

    public Guid? ParentComponentId { get; init; }

    public int SortOrder { get; init; }

    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public required IReadOnlyList<string> Aliases { get; init; }

    public string? TypeCode { get; init; }

    /// <summary>Systems only.</summary>
    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    public required Guid TemplateId { get; init; }

    public required string TemplateName { get; init; }

    /// <summary>The template version this record follows.</summary>
    public required int TemplateVersion { get; init; }

    /// <summary>The template's newest version. When it is higher than <see cref="TemplateVersion"/>, the editor may upgrade.</summary>
    public required int TemplateCurrentVersion { get; init; }

    public required RecordDocument Document { get; init; }

    public required EffectiveLayout Layout { get; init; }

    /// <summary>Keys of required fields that are empty (a completeness rule; never blocks a save).</summary>
    public required IReadOnlyList<string> MissingRequired { get; init; }

    public DateTime? LastReviewedAt { get; init; }

    public string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public required bool IsArchived { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required string UpdatedBy { get; init; }

    /// <summary>Send it back with the next save of this record.</summary>
    public required Guid ConcurrencyStamp { get; init; }

    /// <summary>
    /// A system's component tree, or a component's sub-components: the active ones, or, for an archived record, the
    /// ones archived together with it.
    /// </summary>
    public required IReadOnlyList<ComponentNode> Components { get; init; }

    /// <summary>Knowledge entries filed on this record itself.</summary>
    public required int KnowledgeEntryCount { get; init; }

    /// <summary>Knowledge entries of this record and of the components in <see cref="Components"/>.</summary>
    public required int KnowledgeEntryCountWithComponents { get; init; }

    /// <summary>Watched dates of this record and of the components in <see cref="Components"/>, soonest first.</summary>
    public required IReadOnlyList<ExpiringItem> Expiring { get; init; }
}
```

- [ ] **Step 5: Add the lookup spelling rewrite**

`src/Vitals.Data/Records/LookupSpelling.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Validation;

namespace Vitals.Data.Records;

/// <summary>
/// Rewrites lookup codes inside a validated document to the lookup's stored spelling: <c>server.environment</c> and
/// <c>recordLink.linkType</c>, as single values or list items (tables cannot hold either type). SQLite compares text
/// case-sensitively and SQL Server does not, so storing one spelling makes both behave the same.
/// </summary>
internal static class LookupSpelling
{
    private const string ServerType = "server";
    private const string RecordLinkType = "recordLink";
    private const string ListType = "list";

    public static void Apply(RecordDocument document, TemplateDefinition template, DbFieldValidationContext context)
    {
        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            var itemType = definition.Type == ListType ? ItemType(definition.Settings) : null;
            IEnumerable<JsonNode?> values = definition.Type == ListType && value is JsonArray items ? items : Enumerable.Repeat(value, 1);
            switch (itemType ?? definition.Type)
            {
                case ServerType:
                    Fix(values, "environment", context.CanonicalEnvironment);
                    break;
                case RecordLinkType:
                    Fix(values, "linkType", context.CanonicalLinkType);
                    break;
            }
        }
    }

    private static string? ItemType(JsonObject? settings) =>
        settings?["itemType"] is JsonValue value && value.TryGetValue<string>(out var itemType) ? itemType : null;

    private static void Fix(IEnumerable<JsonNode?> values, string property, Func<string, string?> canonical)
    {
        foreach (var value in values)
        {
            if (value is JsonObject item
                && item[property] is JsonValue code
                && code.TryGetValue<string>(out var text)
                && canonical(text) is { } stored
                && stored != text)
            {
                item[property] = stored;
            }
        }
    }
}
```

`Enumerable.Repeat(value, 1)` is deliberate. A collection expression (`[value]`) in that conditional would be typed as `JsonArray` and would throw "The node already has a parent".

- [ ] **Step 6: Add the service and its save pipeline**

`src/Vitals.Data/Records/RecordService.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;
using Vitals.Data.Validation;

namespace Vitals.Data.Records;

/// <summary>
/// Systems and components (spec 4.1, 4.3, 4.6). Every save runs one pipeline:
/// <list type="number">
/// <item>the columns are checked; lookup codes must be active for new values and are stored in the lookup's spelling;</item>
/// <item>a component's place in its system is checked (same system, at most two levels);</item>
/// <item>the document is normalized and validated by <see cref="DocumentProcessor"/> against a preloaded
/// <see cref="DbFieldValidationContext"/>; environments and link types inside it take the lookup's spelling;</item>
/// <item>the name must be unique among active siblings, compared trimmed and ignoring case;</item>
/// <item><c>NextReviewDue</c> is computed, and the record's <c>ExpiryWatches</c> and <c>FieldIndex</c> rows are rebuilt
/// in the same SaveChanges as the record.</item>
/// </list>
/// Malformed input is Invalid with path-keyed errors and nothing is written. Empty required fields never block a save.
/// </summary>
public sealed partial class RecordService(
    VitalsDbContext db,
    FieldTypeRegistry registry,
    DocumentProcessor processor,
    RecordProjector projector,
    ReviewScheduleService reviewSchedule,
    TimeProvider clock,
    ICurrentUser user)
{
    private const string SystemMissingMessage = "This system does not exist.";

    public Task<OperationResult<RecordDetails>> CreateSystemAsync(RecordInput input, CancellationToken cancellationToken = default) =>
        CreateAsync(input, null, cancellationToken);

    public Task<OperationResult<RecordDetails>> CreateComponentAsync(Guid systemId, RecordInput input, CancellationToken cancellationToken = default) =>
        CreateAsync(input, systemId, cancellationToken);

    internal static RecordKind KindOf(RecordEntity record) => record is SystemRecord ? RecordKind.System : RecordKind.Component;

    private async Task<OperationResult<RecordDetails>> CreateAsync(RecordInput input, Guid? systemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var kind = systemId is null ? RecordKind.System : RecordKind.Component;
        if (systemId is { } id)
        {
            var system = await db.Records
                .OfType<SystemRecord>()
                .AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new { s.IsArchived })
                .SingleOrDefaultAsync(cancellationToken);
            if (system is null)
            {
                return OperationResult<RecordDetails>.NotFound(SystemMissingMessage);
            }

            if (system.IsArchived)
            {
                return OperationResult<RecordDetails>.Conflict("This system is archived. Restore it before adding components.");
            }
        }

        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == input.TemplateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<RecordDetails>.Invalid("templateId", "Choose a template.");
        }

        if (template.AppliesTo != (kind == RecordKind.System ? TemplateAppliesTo.System : TemplateAppliesTo.Component))
        {
            return OperationResult<RecordDetails>.Invalid("templateId", kind == RecordKind.System
                ? "This template is for components. Choose a system template."
                : "This template is for systems. Choose a component template.");
        }

        // Checked at save time: archiving a template can race with creating a record that uses it.
        if (template.IsArchived)
        {
            return OperationResult<RecordDetails>.Conflict("This template is archived. Choose another template.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        RecordEntity record = systemId is { } parentSystemId
            ? new ComponentRecord { SystemId = parentSystemId, Name = string.Empty, CreatedBy = by, UpdatedBy = by }
            : new SystemRecord { Name = string.Empty, CreatedBy = by, UpdatedBy = by };
        record.TemplateId = template.Id;
        record.TemplateVersion = template.CurrentVersion;
        record.CreatedAt = now;
        record.UpdatedAt = now;

        if (await ApplyAsync(record, input, isNew: true, cancellationToken) is { } refused)
        {
            return refused;
        }

        db.Records.Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<RecordDetails>.Ok(await DetailsAsync(record.Id, cancellationToken));
    }

    /// <summary>
    /// Checks <paramref name="input"/> against the record and copies it in, ready to save. Returns the refusal
    /// (Invalid or Conflict), or null when the record may be saved. Nothing is changed when it refuses.
    /// </summary>
    private async Task<OperationResult<RecordDetails>?> ApplyAsync(RecordEntity record, RecordInput input, bool isNew, CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();
        var columns = await ReadColumnsAsync(record, input, errors, cancellationToken);
        // A component's place changes only when the input says so; a new component starts directly under its system.
        var component = record as ComponentRecord;
        var placement = component is null
            ? null
            : input.Placement ?? (isNew ? new ComponentPlacement(null, 0) : new ComponentPlacement(component.ParentComponentId, component.SortOrder));
        if (component is not null
            && (isNew || input.Placement is not null)
            && await PlacementErrorAsync(component, placement!.ParentComponentId, isNew, cancellationToken) is { } placementError)
        {
            errors.Add(placementError);
        }

        var definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var previous = isNew ? null : RecordDocument.FromJson(record.Document);
        var (processed, context) = await ProcessAsync(record, isNew, input.Document ?? new RecordDocument(), definition, previous, cancellationToken);
        errors.AddRange(processed.Errors);
        if (errors.Count > 0)
        {
            return OperationResult<RecordDetails>.Invalid(errors);
        }

        if (await NameTakenAsync(record, columns.Name, placement?.ParentComponentId, cancellationToken) is { } taken)
        {
            return OperationResult<RecordDetails>.Conflict(NameTakenMessage(record, taken));
        }

        record.Name = columns.Name;
        record.ShortDescription = columns.ShortDescription;
        record.Aliases = columns.Aliases;
        record.TypeCode = columns.TypeCode;
        record.OwnerName = columns.OwnerName;
        record.OwnerEmail = columns.OwnerEmail;
        if (record is SystemRecord system)
        {
            system.ClassCode = columns.ClassCode;
        }

        if (component is not null)
        {
            component.ParentComponentId = placement!.ParentComponentId;
            component.SortOrder = placement.SortOrder;
        }

        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
        await StoreDocumentAsync(record, processed.Document, definition, context, cancellationToken);
        return null;
    }

    private async Task<TemplateDefinition> DefinitionAsync(Guid templateId, int version, CancellationToken cancellationToken) =>
        TemplateDefinitionJson.Deserialize(await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId && v.Version == version)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken));

    /// <summary>Normalizes and validates a document against a snapshot loaded for it.</summary>
    private async Task<(DocumentResult Result, DbFieldValidationContext Context)> ProcessAsync(
        RecordEntity record,
        bool isNew,
        RecordDocument incoming,
        TemplateDefinition definition,
        RecordDocument? previous,
        CancellationToken cancellationToken)
    {
        var context = await DbFieldValidationContext.CreateAsync(db, isNew ? null : record.Id, incoming, cancellationToken);
        return (processor.Process(incoming, definition, context, previous), context);
    }

    /// <summary>
    /// Stores a processed document and rebuilds the record's projection rows. The old rows are deleted and the new
    /// ones added through the change tracker, so they are written in the same SaveChanges (one transaction) as the record.
    /// </summary>
    private async Task StoreDocumentAsync(
        RecordEntity record,
        RecordDocument document,
        TemplateDefinition definition,
        DbFieldValidationContext context,
        CancellationToken cancellationToken)
    {
        LookupSpelling.Apply(document, definition, context);
        record.Document = document.ToJson();

        var systemId = record is ComponentRecord component ? component.SystemId : record.Id;
        db.ExpiryWatches.RemoveRange(await db.ExpiryWatches.Where(w => w.RecordId == record.Id).ToListAsync(cancellationToken));
        db.FieldIndex.RemoveRange(await db.FieldIndex.Where(f => f.RecordId == record.Id).ToListAsync(cancellationToken));
        var projection = projector.Project(document, definition);
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));
    }

    private sealed record RecordColumns(
        string Name,
        string? ShortDescription,
        List<string> Aliases,
        string? TypeCode,
        string? ClassCode,
        string? OwnerName,
        string? OwnerEmail);

    private async Task<RecordColumns> ReadColumnsAsync(RecordEntity record, RecordInput input, List<FieldError> errors, CancellationToken cancellationToken)
    {
        var name = input.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            errors.Add(new FieldError("name", "Enter a name."));
        }
        else if (name.Length > ColumnLengths.Name)
        {
            errors.Add(new FieldError("name", TooLong(ColumnLengths.Name)));
        }

        var shortDescription = Optional(input.ShortDescription, "shortDescription", ColumnLengths.ShortDescription, errors);
        var ownerName = Optional(input.OwnerName, "ownerName", ColumnLengths.Name, errors);
        var ownerEmail = Optional(input.OwnerEmail, "ownerEmail", ColumnLengths.Email, errors);
        if (ownerEmail is not null && ownerEmail.Length <= ColumnLengths.Email && !Validators.IsEmail(ownerEmail))
        {
            errors.Add(new FieldError("ownerEmail", "Enter a valid email address."));
        }

        var aliases = new List<string>();
        for (var i = 0; i < (input.Aliases?.Count ?? 0); i++)
        {
            var alias = input.Aliases![i]?.Trim();
            if (string.IsNullOrEmpty(alias) || aliases.Contains(alias, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (alias.Length > ColumnLengths.Name)
            {
                errors.Add(new FieldError(FieldPath.Root("aliases").Index(i), TooLong(ColumnLengths.Name)));
                continue;
            }

            aliases.Add(alias);
        }

        var lookups = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemType || l.Category == LookupCategories.SystemClass)
            .ToListAsync(cancellationToken);
        var typeCode = Code(lookups, LookupCategories.SystemType, "system type", input.TypeCode, record.TypeCode, required: record is SystemRecord, "typeCode", errors);
        var classCode = record is SystemRecord system
            ? Code(lookups, LookupCategories.SystemClass, "system class", input.ClassCode, system.ClassCode, required: true, "classCode", errors)
            : null;
        return new RecordColumns(name, shortDescription, aliases, typeCode, classCode, ownerName, ownerEmail);
    }

    /// <summary>
    /// A lookup code in the lookup's spelling. New values must be active codes; a code the record already holds stays
    /// valid when it has been deactivated since.
    /// </summary>
    private static string? Code(
        List<LookupValueEntity> lookups,
        string category,
        string noun,
        string? input,
        string? current,
        bool required,
        string path,
        List<FieldError> errors)
    {
        var code = input?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            if (required)
            {
                errors.Add(new FieldError(path, $"Choose a {noun}."));
            }

            return null;
        }

        var match = lookups.FirstOrDefault(l => l.Category == category && string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            errors.Add(new FieldError(path, $"{code} is not a {noun}."));
            return null;
        }

        if (!match.IsActive && !string.Equals(match.Code, current, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new FieldError(path, $"{match.Label} is no longer offered. Choose another {noun}."));
            return null;
        }

        return match.Code;
    }

    private static string? Optional(string? value, string path, int maxLength, List<FieldError> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors.Add(new FieldError(path, TooLong(maxLength)));
        }

        return trimmed;
    }

    private static string TooLong(int maxLength) => $"Use at most {maxLength} characters.";

    /// <summary>
    /// The stored name of an active sibling with the same name (trimmed, ignoring case), or null. Systems are siblings
    /// of every system; components of the components under the same parent. Compared in memory: SQLite and SQL Server
    /// compare strings with different case rules.
    /// </summary>
    private async Task<string?> NameTakenAsync(RecordEntity record, string name, Guid? parentComponentId, CancellationToken cancellationToken)
    {
        IQueryable<RecordEntity> siblings = record is ComponentRecord component
            ? db.Records.OfType<ComponentRecord>().Where(c => c.SystemId == component.SystemId && c.ParentComponentId == parentComponentId)
            : db.Records.OfType<SystemRecord>();
        var names = await siblings
            .AsNoTracking()
            .Where(r => !r.IsArchived && r.Id != record.Id)
            .Select(r => r.Name)
            .ToListAsync(cancellationToken);
        return names.FirstOrDefault(n => string.Equals(n.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string NameTakenMessage(RecordEntity record, string taken) => record is SystemRecord
        ? $"A system named {taken} already exists."
        : $"A component named {taken} already exists here.";
}
```

`src/Vitals.Data/Records/RecordService.Placement.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    internal const string DepthMessage = "Components can nest two levels deep.";

    private const string ParentPath = "parentComponentId";

    /// <summary>
    /// Where a component may sit: directly under its system, or under a top-level component of the same system that is
    /// not archived (system → component → sub-component). Moving to another system is out of scope.
    /// </summary>
    private async Task<FieldError?> PlacementErrorAsync(ComponentRecord component, Guid? parentId, bool isNew, CancellationToken cancellationToken)
    {
        if (parentId is not { } id)
        {
            return null;
        }

        var parent = await db.Records
            .OfType<ComponentRecord>()
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { c.SystemId, c.ParentComponentId, c.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (parent is null || parent.SystemId != component.SystemId)
        {
            return new FieldError(ParentPath, "Choose a component of the same system.");
        }

        if (parent.ParentComponentId is not null)
        {
            return new FieldError(ParentPath, DepthMessage);
        }

        if (parent.IsArchived)
        {
            return new FieldError(ParentPath, "This component is archived. Choose another parent.");
        }

        return null;
    }
}
```

`src/Vitals.Data/Records/RecordService.Details.cs`:

```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    /// <summary>The record read model. Pass <paramref name="kind"/> to treat a record of the other kind as not found.</summary>
    public async Task<OperationResult<RecordDetails>> GetAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(id, kind, tracked: false, cancellationToken);
        return record is null
            ? OperationResult<RecordDetails>.NotFound(MissingMessage(kind))
            : OperationResult<RecordDetails>.Ok(await DetailsAsync(record, cancellationToken));
    }

    private async Task<RecordEntity?> FindAsync(Guid id, RecordKind? kind, bool tracked, CancellationToken cancellationToken)
    {
        var query = tracked ? db.Records : db.Records.AsNoTracking();
        var record = await query.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        return record is not null && (kind is null || KindOf(record) == kind) ? record : null;
    }

    private static string MissingMessage(RecordKind? kind) => kind switch
    {
        RecordKind.System => SystemMissingMessage,
        RecordKind.Component => "This component does not exist.",
        _ => "This system or component does not exist.",
    };

    private async Task<RecordDetails> DetailsAsync(Guid id, CancellationToken cancellationToken) =>
        await DetailsAsync(await db.Records.AsNoTracking().SingleAsync(r => r.Id == id, cancellationToken), cancellationToken);

    private async Task<RecordDetails> DetailsAsync(RecordEntity record, CancellationToken cancellationToken)
    {
        var template = await db.Templates
            .AsNoTracking()
            .Where(t => t.Id == record.TemplateId)
            .Select(t => new { t.Name, t.CurrentVersion })
            .SingleAsync(cancellationToken);
        var definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var document = RecordDocument.FromJson(record.Document);
        var layout = EffectiveLayout.Build(definition, document);
        var component = record as ComponentRecord;
        var systemName = component is null
            ? null
            : await db.Records.AsNoTracking().Where(r => r.Id == component.SystemId).Select(r => r.Name).SingleAsync(cancellationToken);

        return new RecordDetails
        {
            Id = record.Id,
            Kind = KindOf(record),
            SystemId = component?.SystemId,
            SystemName = systemName,
            ParentComponentId = component?.ParentComponentId,
            SortOrder = component?.SortOrder ?? 0,
            Name = record.Name,
            ShortDescription = record.ShortDescription,
            Aliases = record.Aliases,
            TypeCode = record.TypeCode,
            ClassCode = (record as SystemRecord)?.ClassCode,
            OwnerName = record.OwnerName,
            OwnerEmail = record.OwnerEmail,
            TemplateId = record.TemplateId,
            TemplateName = template.Name,
            TemplateVersion = record.TemplateVersion,
            TemplateCurrentVersion = template.CurrentVersion,
            Document = document,
            Layout = layout,
            MissingRequired = MissingRequired(layout, document),
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            CreatedAt = record.CreatedAt,
            CreatedBy = record.CreatedBy,
            UpdatedAt = record.UpdatedAt,
            UpdatedBy = record.UpdatedBy,
            ConcurrencyStamp = record.ConcurrencyStamp,
            Components = [],
            KnowledgeEntryCount = 0,
            KnowledgeEntryCountWithComponents = 0,
            Expiring = [],
        };
    }

    /// <summary>The same completeness rule DocumentProcessor applies on save, for the stored document.</summary>
    private List<string> MissingRequired(EffectiveLayout layout, RecordDocument document) =>
        layout.AllFields
            .Where(f => f.Definition.Required && !HasValue(f.Definition, document.Values[f.Definition.Key]))
            .Select(f => f.Definition.Key)
            .ToList();

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;
}
```

- [ ] **Step 7: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 147, Skipped: 0, Total: 147`

- [ ] **Step 8: Commit**

```bash
git add src/Vitals.Data/Records/RecordModels.cs src/Vitals.Data/Records/LookupSpelling.cs src/Vitals.Data/Records/RecordService.cs src/Vitals.Data/Records/RecordService.Placement.cs src/Vitals.Data/Records/RecordService.Details.cs tests/Vitals.Data.Tests/Support/RecordTestBase.cs tests/Vitals.Data.Tests/Records/RecordServiceCreateTests.cs
git commit -m "feat(data): create systems and components through the record save pipeline

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: `RecordService`: the whole-record save, stamps and projection rebuilds

`UpdateAsync` is the `PUT`. It runs the Task 7 pipeline with the stored document as the previous one, so values of a type this build does not know are carried forward. The concurrency rules (spec 4.1 and 5):
- The incoming stamp must equal the stored stamp. Otherwise the result is Conflict with `CurrentStamp` set, and nothing is written.
- The save regenerates the stamp and keeps the old one in the UPDATE's WHERE clause. A rival save that lands between our read and our write fails ours with `DbUpdateConcurrencyException`, which becomes the same Conflict with the rival's stamp. `SaveEditAsync` follows the `Versions.SaveAsync` rule: any other database error is a conflict only if the stamp has moved, and is otherwise rethrown.
- An archived record cannot be changed (Conflict).
- When a system's class changes, `ReviewScheduleService.RecomputeSystemAsync` runs after the save, so its components' dates follow without touching their stamps. The recompute never throws, so the save's result is Ok even if it could not update everything; it logs what it skipped.
- A component moves only when the input carries a `Placement`. A client that leaves it out (an older form, a form without the tree) never moves anything by accident.

**Files:**
- Create: `src/Vitals.Data/Records/RecordService.Update.cs`
- Test: `tests/Vitals.Data.Tests/Records/RecordServiceUpdateTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Records/RecordServiceUpdateTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceUpdateTests : RecordTestBase
{
    private async Task<OperationResult<RecordDetails>> UpdateAsync(Guid id, RecordInput input, RecordKind? kind = null)
    {
        await using var db = Database.CreateContext();
        return await Records(db).UpdateAsync(id, input, kind);
    }

    private async Task<RecordEntity> StoredAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        return await db.Records.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    [Fact]
    public async Task An_update_saves_the_whole_record_and_issues_a_new_stamp()
    {
        var created = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(1));

        var result = await UpdateAsync(created.Id, Edit(created) with
        {
            Name = "Harbor HR Cloud",
            ShortDescription = "Hosted HR.",
            Document = Doc("""{"vendorName":"Northwind HR"}"""),
        });

        Assert.True(result.IsOk, Describe(result));
        var details = result.Value;
        Assert.Equal(("Harbor HR Cloud", "Hosted HR."), (details.Name, details.ShortDescription));
        Assert.Equal((TestData.Now, TestData.Now.AddDays(1), "Michael Munnis"), (details.CreatedAt, details.UpdatedAt, details.UpdatedBy));
        Assert.NotEqual(created.ConcurrencyStamp, details.ConcurrencyStamp);
        Assert.Empty(details.MissingRequired);
        Assert.Equal(details.ConcurrencyStamp, (await StoredAsync(created.Id)).ConcurrencyStamp);
    }

    [Fact]
    public async Task A_save_that_leaves_placement_out_keeps_the_component_where_it_is()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file") with { Placement = new ComponentPlacement(feed.Id, 3) });

        var result = await UpdateAsync(file.Id, Edit(file) with { ShortDescription = "The nightly roster." });

        Assert.Equal(("The nightly roster.", feed.Id, 3), (result.Value!.ShortDescription, result.Value.ParentComponentId, result.Value.SortOrder));
    }

    [Fact]
    public async Task A_stale_stamp_is_a_conflict_that_carries_the_current_stamp()
    {
        var created = await CreateSystemAsync();
        var first = (await UpdateAsync(created.Id, Edit(created) with { Name = "Harbor HR Cloud" })).Value!;

        var stale = await UpdateAsync(created.Id, Edit(created) with { Name = "Harbor" });

        Assert.Equal(OperationStatus.Conflict, stale.Status);
        Assert.Equal("Someone else changed this record. Reload it and make your changes again.", stale.Message);
        Assert.Equal(first.ConcurrencyStamp, stale.CurrentStamp);
        Assert.Equal("Harbor HR Cloud", (await StoredAsync(created.Id)).Name);
    }

    [Fact]
    public async Task A_rival_save_that_lands_first_is_a_conflict_that_carries_its_stamp()
    {
        var created = await CreateSystemAsync();
        Guid rivalStamp = default;
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            rivalStamp = (await Records(other).UpdateAsync(created.Id, Edit(created) with { Name = "Harbor (rival)" })).Value!.ConcurrencyStamp;
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Records(db).UpdateAsync(created.Id, Edit(created) with { Name = "Harbor (mine)" });

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal(rivalStamp, result.CurrentStamp);
        }

        var stored = await StoredAsync(created.Id);
        Assert.Equal(("Harbor (rival)", rivalStamp), (stored.Name, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task Invalid_input_leaves_the_stored_record_untouched()
    {
        var created = await CreateSystemAsync();

        var result = await UpdateAsync(created.Id, Edit(created) with { Name = "Harbor HR Cloud", Document = Doc("""{"renewalDate":"soon"}""") });

        Assert.Equal(new FieldError("values.renewalDate", "Enter a date as YYYY-MM-DD."), Assert.Single(result.Errors));
        var stored = await StoredAsync(created.Id);
        Assert.Equal(("Harbor HR", created.ConcurrencyStamp), (stored.Name, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task The_projections_are_rebuilt_on_every_save()
    {
        var created = await CreateSystemAsync(SystemInput(valuesJson: """
            {
              "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ],
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "Production" } ]
            }
            """));

        var result = await UpdateAsync(created.Id, Edit(created) with
        {
            Document = Doc("""{ "environments": [ { "host": "hrapp-t01.corp.riverton.gov", "environment": "integration" } ] }"""),
        });

        Assert.True(result.IsOk, Describe(result));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.ExpiryWatches.ToListAsync());
        Assert.Equal(
            [(IndexTermKind.Environment, "integration"), (IndexTermKind.Host, "hrapp-t01.corp.riverton.gov")],
            (await db.FieldIndex.ToListAsync()).Select(t => (t.TermKind, t.Value)).OrderBy(t => t.TermKind.ToString(), StringComparer.Ordinal));
    }

    [Fact]
    public async Task Changing_a_systems_class_recomputes_its_components_without_touching_their_stamps()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);

        var result = await UpdateAsync(system.Id, Edit(system) with { ClassCode = "c" });

        Assert.Equal(("C", Today.AddDays(365)), (result.Value!.ClassCode, result.Value.NextReviewDue));
        var stored = await StoredAsync(component.Id);
        Assert.Equal((Today.AddDays(365), component.ConcurrencyStamp), (stored.NextReviewDue, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_deactivated_code_the_record_already_holds_stays_valid_but_cannot_be_newly_chosen()
    {
        var created = await CreateSystemAsync(SystemInput() with { TypeCode = "Developed" });
        await using (var db = Database.CreateContext())
        {
            foreach (var code in new[] { "Developed", "D" })
            {
                (await db.LookupValues.SingleAsync(l => l.Code == code)).IsActive = false;
            }

            await db.SaveChangesAsync();
        }

        var kept = await UpdateAsync(created.Id, Edit(created) with { TypeCode = "developed" });
        var changed = await UpdateAsync(created.Id, Edit(kept.Value!) with { ClassCode = "D" });

        Assert.Equal("Developed", kept.Value!.TypeCode);
        Assert.Equal(new FieldError("classCode", "D is no longer offered. Choose another system class."), Assert.Single(changed.Errors));
    }

    [Fact]
    public async Task An_archived_record_cannot_be_changed()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            (await db.Records.SingleAsync(r => r.Id == created.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        var result = await UpdateAsync(created.Id, Edit(created));

        Assert.Equal((OperationStatus.Conflict, "This record is archived. Restore it before changing it."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_missing_record_or_one_of_the_other_kind_is_not_found()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);

        var missing = await UpdateAsync(Guid.NewGuid(), Edit(system));
        var wrongKind = await UpdateAsync(component.Id, Edit(component), RecordKind.System);

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.NotFound, "This system does not exist."), (wrongKind.Status, wrongKind.Message));
    }

    [Fact]
    public async Task Renaming_to_another_systems_name_is_a_conflict_but_recasing_your_own_is_fine()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));

        var clash = await UpdateAsync(permit.Id, Edit(permit) with { Name = "harbor hr" });
        var recased = await UpdateAsync(harbor.Id, Edit(harbor) with { Name = "HARBOR HR" });

        Assert.Equal((OperationStatus.Conflict, "A system named Harbor HR already exists."), (clash.Status, clash.Message));
        Assert.Equal("HARBOR HR", recased.Value!.Name);
    }

    [Fact]
    public async Task A_stored_value_of_a_type_this_build_does_not_know_is_kept_even_when_the_client_leaves_it_out()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            var record = await db.Records.SingleAsync(r => r.Id == created.Id);
            record.Document = """
                {"schemaVersion":1,"values":{"legacy":{"beam":"blue"}},
                 "extraFields":[{"key":"legacy","section":"overview","label":"Legacy","type":"hologram"}]}
                """;
            await db.SaveChangesAsync();
        }

        RecordDetails read;
        await using (var db = Database.CreateContext())
        {
            read = (await Records(db).GetAsync(created.Id)).Value!;
        }

        var input = Edit(read);
        input.Document!.Values.Remove("legacy");

        var result = await UpdateAsync(created.Id, input);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal("""{"beam":"blue"}""", result.Value.Document.Values["legacy"]!.ToJsonString());
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~RecordServiceUpdateTests"`
Expected: `error CS1061: 'RecordService' does not contain a definition for 'UpdateAsync'` (the build fails).

- [ ] **Step 3: Add the update**

`src/Vitals.Data/Records/RecordService.Update.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    internal const string StaleMessage = "Someone else changed this record. Reload it and make your changes again.";

    private const string ArchivedMessage = "This record is archived. Restore it before changing it.";

    /// <summary>
    /// The whole-record save (PUT). <see cref="RecordInput.ConcurrencyStamp"/> must be the stamp the editor read: a
    /// stale stamp, or a rival save that lands first, is a Conflict carrying the current stamp, and nothing is written.
    /// The save regenerates the stamp. A component stays where it is unless <see cref="RecordInput.Placement"/> is
    /// given. When a system's class changes, its components' review dates are recomputed right after the save; that
    /// recompute logs what it could not update and never fails the save.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> UpdateAsync(
        Guid id,
        RecordInput input,
        RecordKind? kind = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var record = await FindAsync(id, kind, tracked: true, cancellationToken);
        if (record is null)
        {
            return OperationResult<RecordDetails>.NotFound(MissingMessage(kind));
        }

        if (record.ConcurrencyStamp != input.ConcurrencyStamp)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, record.ConcurrencyStamp);
        }

        if (record.IsArchived)
        {
            return OperationResult<RecordDetails>.Conflict(ArchivedMessage);
        }

        var classBefore = (record as SystemRecord)?.ClassCode;
        if (await ApplyAsync(record, input, isNew: false, cancellationToken) is { } refused)
        {
            return refused;
        }

        record.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        record.UpdatedBy = UserStamp.Name(user);
        record.ConcurrencyStamp = Guid.NewGuid();
        if (await SaveEditAsync(id, input.ConcurrencyStamp, cancellationToken) is { } current)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, current);
        }

        if (record is SystemRecord system && !string.Equals(classBefore, system.ClassCode, StringComparison.Ordinal))
        {
            // Components take their cycle from the system's class. Each is a server-owned write, so no stamp changes.
            await reviewSchedule.RecomputeSystemAsync(system.Id, cancellationToken);
        }

        return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
    }

    /// <summary>
    /// Saves an editor-owned change (the stamp is in the UPDATE's WHERE clause). Returns null when saved, or the
    /// record's current stamp when a rival's save won; the context is then cleared. The same rule as
    /// <see cref="Versions.SaveAsync"/>: any other database error is a conflict only if the stamp has moved, and is
    /// otherwise rethrown.
    /// </summary>
    private async Task<Guid?> SaveEditAsync(Guid id, Guid expectedStamp, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return await CurrentStampAsync(id, cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var current = await CurrentStampAsync(id, cancellationToken);
            if (current != expectedStamp)
            {
                return current;
            }

            throw;
        }
    }

    private Task<Guid> CurrentStampAsync(Guid id, CancellationToken cancellationToken) =>
        db.Records.AsNoTracking().Where(r => r.Id == id).Select(r => r.ConcurrencyStamp).SingleAsync(cancellationToken);
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 159, Skipped: 0, Total: 159`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Records/RecordService.Update.cs tests/Vitals.Data.Tests/Records/RecordServiceUpdateTests.cs
git commit -m "feat(data): whole-record saves with concurrency stamps and projection rebuilds

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: `RecordService`: the read model, the system list and the component tree

- **Details** (replaces the Task 7 file) fill the parts left empty so far. They use one rule for "the components below a record" (`ComponentsBelow`, also used by knowledge-entry lists in Task 12): a system's components or a component's sub-components; for an active record the active ones, for an archived record the ones archived together with it (same `ArchiveBatchId`), so an archived system's page still shows what it was archived with.
  - `Components`: that tree.
  - `KnowledgeEntryCount` (the record's own entries) and `KnowledgeEntryCountWithComponents` (including the components in the tree).
  - `Expiring`: the system rollup from spec 4.6. It holds every `ExpiryWatches` row of the record and of those components, soonest first, each tagged with the record it lives on. A component's page shows its own rows and its sub-components' rows. Archive keeps the projection rows (Phase 2a), so this join is what leaves archived components out of an active system's rollup.
- **`ListSystemsAsync`** (`GET systems`): paged (page ≥ 1, page size 1 to 200, otherwise Invalid), with filters for type, class, owner (part of the name or email), template and archived. It reads summary columns only, never the document, and filters, sorts and pages in memory, so text compares the same way on both providers (a few hundred systems).
- **`ListComponentsAsync`** (`GET systems/{id}/components`): the tree, ordered by `SortOrder` and then by name, with archived components only when asked for. The tree builder skips a row that names itself as its parent, so bad data cannot recurse forever. Task 10 adds the rule that stops a component becoming its own parent; without the guard, its failing test would crash the test host.

**Files:**
- Modify: `src/Vitals.Data/Records/RecordService.Details.cs` (replaced)
- Create: `src/Vitals.Data/Records/ComponentsBelow.cs`
- Create: `src/Vitals.Data/Records/RecordService.Lists.cs` (`SystemListQuery`, `SystemSummary`, `PagedResult<T>`)
- Test: `tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceReadTests : RecordTestBase
{
    private async Task ArchiveDirectlyAsync(Guid id, Guid? batch = null)
    {
        await using var db = Database.CreateContext();
        var record = await db.Records.SingleAsync(r => r.Id == id);
        record.IsArchived = true;
        record.ArchiveBatchId = batch ?? Guid.NewGuid();
        await db.SaveChangesAsync();
    }

    private async Task<RecordDetails> GetAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).GetAsync(id);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task<PagedResult<SystemSummary>> ListAsync(SystemListQuery query)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).ListSystemsAsync(query);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    [Fact]
    public async Task A_systems_details_hold_its_component_tree_without_archived_components()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput("Payroll export feed") with { Placement = new ComponentPlacement(null, 2) });
        await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync") with { Placement = new ComponentPlacement(null, 1) });
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed"));
        await ArchiveDirectlyAsync(retired.Id);

        var details = await GetAsync(system.Id);

        Assert.Equal(["Nightly roster sync", "Payroll export feed"], details.Components.Select(c => c.Name));
        Assert.Empty(details.Components[0].Children);
        Assert.Equal("Roster file", Assert.Single(details.Components[1].Children).Name);
    }

    [Fact]
    public async Task An_archived_systems_details_hold_the_components_archived_with_it()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-11-15" } ] }
            """));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-10-20" } ] }
            """));
        var batch = Guid.NewGuid();
        await ArchiveDirectlyAsync(retired.Id);
        await ArchiveDirectlyAsync(feed.Id, batch);
        await ArchiveDirectlyAsync(system.Id, batch);

        var details = await GetAsync(system.Id);

        Assert.Equal(["Payroll export feed"], details.Components.Select(c => c.Name));
        Assert.Equal(["svc_harbor_sftp"], details.Expiring.Select(e => e.Name));
    }

    [Fact]
    public async Task A_components_details_hold_its_sub_components_and_name_its_system()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));

        var details = await GetAsync(feed.Id);

        Assert.Equal("Harbor HR", details.SystemName);
        Assert.Equal("Roster file", Assert.Single(details.Components).Name);
    }

    [Fact]
    public async Task The_system_rollup_lists_every_watched_date_under_it_soonest_first()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """
            { "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ] }
            """));
        var feed = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-11-15" } ] }
            """));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-10-20" } ] }
            """));
        await ArchiveDirectlyAsync(retired.Id);

        var expiring = (await GetAsync(system.Id)).Expiring;

        Assert.Equal(
            [
                (feed.Id, "Payroll export feed", WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 11, 15)),
                (system.Id, "Harbor HR", WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 12, 1)),
            ],
            expiring.Select(e => (e.RecordId, e.RecordName, e.Kind, e.Name, e.ExpiresOn)));
        Assert.Equal("svc_harbor_sftp", Assert.Single((await GetAsync(feed.Id)).Expiring).Name);
    }

    [Fact]
    public async Task The_details_count_knowledge_entries_with_and_without_components()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await using (var db = Database.CreateContext())
        {
            foreach (var (recordId, number) in new[] { (system.Id, 8L), (system.Id, 12L), (feed.Id, 31L) })
            {
                db.KnowledgeEntries.Add(new KnowledgeEntryEntity
                {
                    Number = number,
                    RecordId = recordId,
                    Title = $"Entry {number}",
                    Solution = "<p>Fixed.</p>",
                    CreatedAt = TestData.Now,
                    CreatedBy = "Test",
                    UpdatedAt = TestData.Now,
                    UpdatedBy = "Test",
                });
            }

            await db.SaveChangesAsync();
        }

        var systemDetails = await GetAsync(system.Id);
        var feedDetails = await GetAsync(feed.Id);
        Assert.Equal((2, 3), (systemDetails.KnowledgeEntryCount, systemDetails.KnowledgeEntryCountWithComponents));
        Assert.Equal((1, 1), (feedDetails.KnowledgeEntryCount, feedDetails.KnowledgeEntryCountWithComponents));
    }

    [Fact]
    public async Task Getting_a_missing_record_or_one_of_the_other_kind_is_not_found()
    {
        var system = await CreateSystemAsync();

        await using var db = Database.CreateContext();
        var missing = await Records(db).GetAsync(Guid.NewGuid());
        var wrongKind = await Records(db).GetAsync(system.Id, RecordKind.Component);

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.NotFound, "This component does not exist."), (wrongKind.Status, wrongKind.Message));
    }

    [Fact]
    public async Task Systems_are_listed_by_name_one_page_at_a_time()
    {
        foreach (var name in new[] { "Permit Portal", "harbor HR", "Keystone Access" })
        {
            await CreateSystemAsync(SystemInput(name));
        }

        var first = await ListAsync(new SystemListQuery(Page: 1, PageSize: 2));
        var second = await ListAsync(new SystemListQuery(Page: 2, PageSize: 2));

        Assert.Equal((3, 1, 2), (first.Total, first.Page, first.PageSize));
        Assert.Equal(["harbor HR", "Keystone Access"], first.Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], second.Items.Select(s => s.Name));
        Assert.Equal("Vended System", first.Items[0].TemplateName);
    }

    [Fact]
    public async Task Systems_can_be_filtered_by_type_class_owner_and_template()
    {
        Guid otherTemplate;
        await using (var db = Database.CreateContext())
        {
            otherTemplate = await AddTemplateAsync(db, "Developed System", TemplateAppliesTo.System, "{}");
        }

        await CreateSystemAsync(SystemInput("Harbor HR") with { OwnerName = "Dana Wells", OwnerEmail = "dana.wells@riverton.gov" });
        await CreateSystemAsync(SystemInput("Permit Portal", classCode: "B") with { TypeCode = "Developed", TemplateId = otherTemplate });
        await CreateSystemAsync(SystemInput("Keystone Access") with { OwnerEmail = "it-security@riverton.gov" });

        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(TypeCode: "developed"))).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(ClassCode: "b"))).Items.Select(s => s.Name));
        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery(Owner: "WELLS"))).Items.Select(s => s.Name));
        Assert.Equal(["Keystone Access"], (await ListAsync(new SystemListQuery(Owner: "security@"))).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(TemplateId: otherTemplate))).Items.Select(s => s.Name));
    }

    [Fact]
    public async Task Archived_systems_are_listed_only_when_asked_for()
    {
        await CreateSystemAsync();
        var retired = await CreateSystemAsync(SystemInput("Permit Portal"));
        await ArchiveDirectlyAsync(retired.Id);

        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery())).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(Archived: true))).Items.Select(s => s.Name));
    }

    [Fact]
    public async Task Paging_outside_the_limits_is_invalid()
    {
        await using var db = Database.CreateContext();

        var result = await Records(db).ListSystemsAsync(new SystemListQuery(Page: 0, PageSize: 201));

        Assert.Equal(
            [new FieldError("page", "Use a page number of 1 or more."), new FieldError("pageSize", "Use a page size from 1 to 200.")],
            result.Errors);
    }

    [Fact]
    public async Task The_component_tree_includes_archived_components_only_when_asked_for()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await ArchiveDirectlyAsync(file.Id);

        await using var db = Database.CreateContext();
        var active = (await Records(db).ListComponentsAsync(system.Id)).Value!;
        var all = (await Records(db).ListComponentsAsync(system.Id, includeArchived: true)).Value!;
        var missing = await Records(db).ListComponentsAsync(Guid.NewGuid());

        Assert.Empty(Assert.Single(active).Children);
        Assert.True(Assert.Single(Assert.Single(all).Children).IsArchived);
        Assert.Equal((OperationStatus.NotFound, "This system does not exist."), (missing.Status, missing.Message));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~RecordServiceReadTests"`
Expected: `error CS0246: The type or namespace name 'SystemListQuery' could not be found` (the build fails; `PagedResult<>` and `SystemSummary` are missing too).

- [ ] **Step 3: Fill in the read model**

Replace `src/Vitals.Data/Records/RecordService.Details.cs` with:

```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    /// <summary>The record read model. Pass <paramref name="kind"/> to treat a record of the other kind as not found.</summary>
    public async Task<OperationResult<RecordDetails>> GetAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(id, kind, tracked: false, cancellationToken);
        return record is null
            ? OperationResult<RecordDetails>.NotFound(MissingMessage(kind))
            : OperationResult<RecordDetails>.Ok(await DetailsAsync(record, cancellationToken));
    }

    private async Task<RecordEntity?> FindAsync(Guid id, RecordKind? kind, bool tracked, CancellationToken cancellationToken)
    {
        var query = tracked ? db.Records : db.Records.AsNoTracking();
        var record = await query.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        return record is not null && (kind is null || KindOf(record) == kind) ? record : null;
    }

    private static string MissingMessage(RecordKind? kind) => kind switch
    {
        RecordKind.System => SystemMissingMessage,
        RecordKind.Component => "This component does not exist.",
        _ => "This system or component does not exist.",
    };

    private async Task<RecordDetails> DetailsAsync(Guid id, CancellationToken cancellationToken) =>
        await DetailsAsync(await db.Records.AsNoTracking().SingleAsync(r => r.Id == id, cancellationToken), cancellationToken);

    private async Task<RecordDetails> DetailsAsync(RecordEntity record, CancellationToken cancellationToken)
    {
        var template = await db.Templates
            .AsNoTracking()
            .Where(t => t.Id == record.TemplateId)
            .Select(t => new { t.Name, t.CurrentVersion })
            .SingleAsync(cancellationToken);
        var definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var document = RecordDocument.FromJson(record.Document);
        var layout = EffectiveLayout.Build(definition, document);
        var component = record as ComponentRecord;
        var systemName = component is null
            ? null
            : await db.Records.AsNoTracking().Where(r => r.Id == component.SystemId).Select(r => r.Name).SingleAsync(cancellationToken);

        var below = await ComponentRowsAsync(ComponentsBelow.Of(db, record), includeArchived: true, cancellationToken);
        var belowIds = below.Select(c => c.Id).ToList();
        var names = below.ToDictionary(c => c.Id, c => c.Name);
        names[record.Id] = record.Name;
        var ids = names.Keys.ToList();
        var watches = await db.ExpiryWatches.AsNoTracking().Where(w => ids.Contains(w.RecordId)).ToListAsync(cancellationToken);
        var ownEntries = await db.KnowledgeEntries.CountAsync(k => k.RecordId == record.Id, cancellationToken);
        var componentEntries = belowIds.Count == 0 ? 0 : await db.KnowledgeEntries.CountAsync(k => belowIds.Contains(k.RecordId), cancellationToken);

        return new RecordDetails
        {
            Id = record.Id,
            Kind = KindOf(record),
            SystemId = component?.SystemId,
            SystemName = systemName,
            ParentComponentId = component?.ParentComponentId,
            SortOrder = component?.SortOrder ?? 0,
            Name = record.Name,
            ShortDescription = record.ShortDescription,
            Aliases = record.Aliases,
            TypeCode = record.TypeCode,
            ClassCode = (record as SystemRecord)?.ClassCode,
            OwnerName = record.OwnerName,
            OwnerEmail = record.OwnerEmail,
            TemplateId = record.TemplateId,
            TemplateName = template.Name,
            TemplateVersion = record.TemplateVersion,
            TemplateCurrentVersion = template.CurrentVersion,
            Document = document,
            Layout = layout,
            MissingRequired = MissingRequired(layout, document),
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            CreatedAt = record.CreatedAt,
            CreatedBy = record.CreatedBy,
            UpdatedAt = record.UpdatedAt,
            UpdatedBy = record.UpdatedBy,
            ConcurrencyStamp = record.ConcurrencyStamp,
            Components = Tree(below, component?.Id),
            KnowledgeEntryCount = ownEntries,
            KnowledgeEntryCountWithComponents = ownEntries + componentEntries,
            Expiring = watches
                .Select(w => new ExpiringItem(w.RecordId, names[w.RecordId], w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn))
                .OrderBy(e => e.ExpiresOn)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.RecordName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
    }

    /// <summary>The same completeness rule DocumentProcessor applies on save, for the stored document.</summary>
    private List<string> MissingRequired(EffectiveLayout layout, RecordDocument document) =>
        layout.AllFields
            .Where(f => f.Definition.Required && !HasValue(f.Definition, document.Values[f.Definition.Key]))
            .Select(f => f.Definition.Key)
            .ToList();

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;
}
```

`src/Vitals.Data/Records/ComponentsBelow.cs`:

```csharp
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary>
/// The components a record's page shows, and whose knowledge entries and watched dates it rolls up: a system's
/// components (both levels) or a component's sub-components. For an active record, the active ones; for an archived
/// record, the ones archived together with it (same <see cref="RecordEntity.ArchiveBatchId"/>).
/// </summary>
internal static class ComponentsBelow
{
    public static IQueryable<ComponentRecord> Of(VitalsDbContext db, RecordEntity record) =>
        Of(db, record.Id, record is SystemRecord, record.IsArchived, record.ArchiveBatchId);

    public static IQueryable<ComponentRecord> Of(VitalsDbContext db, Guid recordId, bool isSystem, bool isArchived, Guid? archiveBatchId)
    {
        var components = db.Records.OfType<ComponentRecord>();
        var below = isSystem ? components.Where(c => c.SystemId == recordId) : components.Where(c => c.ParentComponentId == recordId);
        return isArchived
            ? below.Where(c => c.IsArchived && c.ArchiveBatchId != null && c.ArchiveBatchId == archiveBatchId)
            : below.Where(c => !c.IsArchived);
    }
}
```

- [ ] **Step 4: Add the lists**

`src/Vitals.Data/Records/RecordService.Lists.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary>
/// <c>GET systems</c> (spec 5). Filters match ignoring case; <paramref name="Owner"/> matches part of the owner's name
/// or email. <paramref name="Archived"/> false lists active systems (the default), true lists archived ones.
/// </summary>
public sealed record SystemListQuery(
    int Page = 1,
    int PageSize = 25,
    string? TypeCode = null,
    string? ClassCode = null,
    string? Owner = null,
    Guid? TemplateId = null,
    bool Archived = false);

public sealed record SystemSummary(
    Guid Id,
    string Name,
    string? ShortDescription,
    string? TypeCode,
    string? ClassCode,
    string? OwnerName,
    string? OwnerEmail,
    Guid TemplateId,
    string TemplateName,
    DateOnly NextReviewDue,
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt);

/// <summary>One page of a list, with the total across all pages.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed partial class RecordService
{
    public const int MaxPageSize = 200;

    /// <summary>
    /// Systems ordered by name. At a few hundred systems the summary columns (never the document) are read and then
    /// filtered, sorted and paged in memory, so text compares the same way on SQLite and SQL Server.
    /// </summary>
    public async Task<OperationResult<PagedResult<SystemSummary>>> ListSystemsAsync(SystemListQuery query, CancellationToken cancellationToken = default)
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

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<SystemSummary>>.Invalid(errors);
        }

        var systems = db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => s.IsArchived == query.Archived);
        if (query.TemplateId is { } templateId)
        {
            systems = systems.Where(s => s.TemplateId == templateId);
        }

        var rows = await systems
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.ShortDescription,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
                s.TemplateId,
                s.NextReviewDue,
                s.LastReviewedAt,
                s.IsArchived,
                s.CreatedAt,
                s.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
        var templateNames = await db.Templates.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var type = query.TypeCode?.Trim();
        var systemClass = query.ClassCode?.Trim();
        var owner = query.Owner?.Trim();
        var matching = rows
            .Where(s => string.IsNullOrEmpty(type) || string.Equals(s.TypeCode, type, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(systemClass) || string.Equals(s.ClassCode, systemClass, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(owner)
                || (s.OwnerName?.Contains(owner, StringComparison.OrdinalIgnoreCase) ?? false)
                || (s.OwnerEmail?.Contains(owner, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.CreatedAt)
            .ToList();

        var page = matching
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new SystemSummary(
                s.Id,
                s.Name,
                s.ShortDescription,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
                s.TemplateId,
                templateNames.GetValueOrDefault(s.TemplateId, string.Empty),
                s.NextReviewDue,
                s.LastReviewedAt,
                s.IsArchived,
                s.UpdatedAt))
            .ToList();
        return OperationResult<PagedResult<SystemSummary>>.Ok(new PagedResult<SystemSummary>(page, matching.Count, query.Page, query.PageSize));
    }

    /// <summary><c>GET systems/{id}/components</c>: the system's component tree, ordered by SortOrder then name.</summary>
    public async Task<OperationResult<IReadOnlyList<ComponentNode>>> ListComponentsAsync(
        Guid systemId,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Records.OfType<SystemRecord>().AnyAsync(s => s.Id == systemId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<ComponentNode>>.NotFound(SystemMissingMessage);
        }

        var rows = await ComponentRowsAsync(db.Records.OfType<ComponentRecord>().Where(c => c.SystemId == systemId), includeArchived, cancellationToken);
        return OperationResult<IReadOnlyList<ComponentNode>>.Ok(Tree(rows, null));
    }

    private sealed record ComponentRow(
        Guid Id,
        Guid? ParentComponentId,
        string Name,
        string? ShortDescription,
        string? TypeCode,
        Guid TemplateId,
        int SortOrder,
        DateOnly NextReviewDue,
        bool IsArchived,
        DateTime CreatedAt);

    private static async Task<List<ComponentRow>> ComponentRowsAsync(IQueryable<ComponentRecord> components, bool includeArchived, CancellationToken cancellationToken)
    {
        if (!includeArchived)
        {
            components = components.Where(c => !c.IsArchived);
        }

        return await components
            .AsNoTracking()
            .Select(c => new ComponentRow(c.Id, c.ParentComponentId, c.Name, c.ShortDescription, c.TypeCode, c.TemplateId, c.SortOrder, c.NextReviewDue, c.IsArchived, c.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    /// <summary>The children of <paramref name="parentId"/> (null: the top level). A row that names itself as its parent is skipped, so bad data cannot recurse forever.</summary>
    private static List<ComponentNode> Tree(IReadOnlyList<ComponentRow> rows, Guid? parentId) =>
        rows
            .Where(r => r.ParentComponentId == parentId && r.Id != parentId)
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.CreatedAt)
            .Select(r => new ComponentNode(r.Id, r.ParentComponentId, r.Name, r.ShortDescription, r.TypeCode, r.TemplateId, r.SortOrder, r.NextReviewDue, r.IsArchived, Tree(rows, r.Id)))
            .ToList();
}
```

- [ ] **Step 5: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 170, Skipped: 0, Total: 170`

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Data/Records/RecordService.Details.cs src/Vitals.Data/Records/ComponentsBelow.cs src/Vitals.Data/Records/RecordService.Lists.cs tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs
git commit -m "feat(data): record read model with rollup, system list and component tree

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: `RecordService`: archive, restore and moving components

- **Archive** (`DELETE systems/{id}`, `DELETE components/{id}`): archives the record and every record below it that is not archived yet, and gives them all one new `ArchiveBatchId` (Task 6). Archive changes editor-owned state, so each of them gets a new stamp (spec 4.1), and an open edit of any of them now fails with 409. Records archived earlier keep their own batch. Projection rows are kept, and readers leave archived records out (Task 9). Archiving an archived record changes nothing. The cascade includes rows that editors may be saving at that moment, so a collision is reloaded and retried once (`ServerWrites`), and a second collision is Conflict.
- **Restore** (`POST records/{id}/restore`): brings back the record and the components with the same `ArchiveBatchId`, and clears it. A component archived on its own before belongs to another batch and stays archived. Nothing can be added under an archived record, so the restored components cannot clash by name with each other. The record itself is re-checked against its active siblings (Conflict, nothing restored). A component comes back only under an active system and parent (Conflict).
- **Move:** `MoveAsync(componentId, parentComponentId, sortOrder, expectedStamp)` moves a component within its system without resending the record (drag and drop in the tree).
  - It checks the stamp (Conflict with the current stamp), the placement and the name among the new siblings, and regenerates the stamp.
  - It does not validate the document again, so a record whose values fail a rule added since can still be moved.
  - A whole-record save with a `Placement` (Task 8) applies the same rules.
  - Moving adds two rules, added by replacing `RecordService.Placement.cs`. A component can't be its own parent. A component that has sub-components, archived ones included so they can still be restored, stays directly under its system, because moving it under another component would put them three levels deep.

**Files:**
- Create: `src/Vitals.Data/Records/RecordService.Archive.cs`, `src/Vitals.Data/Records/RecordService.Move.cs`
- Modify: `src/Vitals.Data/Records/RecordService.Placement.cs` (replaced)
- Test: `tests/Vitals.Data.Tests/Records/RecordServiceArchiveTests.cs`, `tests/Vitals.Data.Tests/Records/RecordServiceMoveTests.cs`

- [ ] **Step 1: Write the failing archive and restore tests**

`tests/Vitals.Data.Tests/Records/RecordServiceArchiveTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceArchiveTests : RecordTestBase
{
    private async Task<OperationResult<RecordDetails>> ArchiveAsync(Guid id, RecordKind? kind = null)
    {
        await using var db = Database.CreateContext();
        return await Records(db).ArchiveAsync(id, kind);
    }

    private async Task<OperationResult<RecordDetails>> RestoreAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        return await Records(db).RestoreAsync(id);
    }

    private async Task<Dictionary<Guid, RecordEntity>> StoredAsync()
    {
        await using var db = Database.CreateContext();
        return await db.Records.AsNoTracking().ToDictionaryAsync(r => r.Id);
    }

    [Fact]
    public async Task Archiving_a_system_archives_its_components_and_gives_each_a_new_stamp()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """
            { "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ] }
            """));
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        Clock.Advance(TimeSpan.FromHours(1));

        var result = await ArchiveAsync(system.Id);

        Assert.True(result.Value!.IsArchived);
        var stored = await StoredAsync();
        var batch = stored[system.Id].ArchiveBatchId;
        Assert.NotNull(batch);
        foreach (var before in new[] { system, feed, file })
        {
            var after = stored[before.Id];
            Assert.Equal((true, batch), (after.IsArchived, after.ArchiveBatchId));
            Assert.NotEqual(before.ConcurrencyStamp, after.ConcurrencyStamp);
            Assert.Equal((TestData.Now.AddHours(1), "Michael Munnis"), (after.UpdatedAt, after.UpdatedBy));
        }

        await using var db = Database.CreateContext();
        Assert.Single(await db.ExpiryWatches.ToListAsync());
    }

    [Fact]
    public async Task Archiving_a_component_archives_its_sub_components_only()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        await ArchiveAsync(feed.Id);

        var stored = await StoredAsync();
        Assert.Equal(
            [false, true, true, false],
            new[] { system.Id, feed.Id, file.Id, sync.Id }.Select(id => stored[id].IsArchived));
        Assert.Equal(system.ConcurrencyStamp, stored[system.Id].ConcurrencyStamp);
    }

    [Fact]
    public async Task Archiving_an_archived_record_changes_nothing()
    {
        var system = await CreateSystemAsync();
        var first = (await ArchiveAsync(system.Id)).Value!;

        var second = await ArchiveAsync(system.Id);

        Assert.True(second.IsOk);
        Assert.Equal(first.ConcurrencyStamp, second.Value.ConcurrencyStamp);
    }

    [Fact]
    public async Task An_open_edit_of_a_component_fails_once_its_system_is_archived()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await ArchiveAsync(system.Id);

        await using var db = Database.CreateContext();
        var result = await Records(db).UpdateAsync(feed.Id, Edit(feed) with { Name = "Payroll feed" });

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal((await StoredAsync())[feed.Id].ConcurrencyStamp, result.CurrentStamp);
    }

    [Fact]
    public async Task Restoring_a_system_brings_back_the_components_archived_with_it()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed"));
        Clock.Advance(TimeSpan.FromHours(1));
        await ArchiveAsync(retired.Id);
        Clock.Advance(TimeSpan.FromHours(1));
        var archived = (await ArchiveAsync(system.Id)).Value!;
        Clock.Advance(TimeSpan.FromHours(1));

        var result = await RestoreAsync(system.Id);

        Assert.False(result.Value!.IsArchived);
        Assert.NotEqual(archived.ConcurrencyStamp, result.Value.ConcurrencyStamp);
        var stored = await StoredAsync();
        Assert.Equal([false, false, false, true], new[] { system.Id, feed.Id, file.Id, retired.Id }.Select(id => stored[id].IsArchived));
        Assert.Equal([null, null, null], new[] { system.Id, feed.Id, file.Id }.Select(id => stored[id].ArchiveBatchId));
        Assert.NotNull(stored[retired.Id].ArchiveBatchId);
        Assert.Equal(TestData.Now.AddHours(3), stored[feed.Id].UpdatedAt);
    }

    [Fact]
    public async Task Restoring_checks_the_name_again()
    {
        var old = await CreateSystemAsync();
        await ArchiveAsync(old.Id);
        await CreateSystemAsync();

        var result = await RestoreAsync(old.Id);

        Assert.Equal((OperationStatus.Conflict, "A system named Harbor HR already exists."), (result.Status, result.Message));
        Assert.True((await StoredAsync())[old.Id].IsArchived);
    }

    [Fact]
    public async Task A_component_comes_back_only_under_an_active_system_and_parent()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await ArchiveAsync(feed.Id);

        var underArchivedParent = await RestoreAsync(file.Id);
        await ArchiveAsync(system.Id);
        var underArchivedSystem = await RestoreAsync(feed.Id);

        Assert.Equal((OperationStatus.Conflict, "This component's parent is archived. Restore the parent first."), (underArchivedParent.Status, underArchivedParent.Message));
        Assert.Equal((OperationStatus.Conflict, "This component's system is archived. Restore the system first."), (underArchivedSystem.Status, underArchivedSystem.Message));
    }

    [Fact]
    public async Task Restoring_an_active_record_changes_nothing()
    {
        var system = await CreateSystemAsync();

        var result = await RestoreAsync(system.Id);

        Assert.Equal(system.ConcurrencyStamp, result.Value!.ConcurrencyStamp);
    }

    [Fact]
    public async Task Missing_records_and_records_of_the_other_kind_are_not_found()
    {
        var system = await CreateSystemAsync();

        var archiveMissing = await ArchiveAsync(Guid.NewGuid());
        var archiveWrongKind = await ArchiveAsync(system.Id, RecordKind.Component);
        var restoreMissing = await RestoreAsync(Guid.NewGuid());

        Assert.Equal(OperationStatus.NotFound, archiveMissing.Status);
        Assert.Equal((OperationStatus.NotFound, "This component does not exist."), (archiveWrongKind.Status, archiveWrongKind.Message));
        Assert.Equal(OperationStatus.NotFound, restoreMissing.Status);
    }

    [Fact]
    public async Task An_archive_that_collides_with_an_editors_save_is_retried()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Records(other).UpdateAsync(feed.Id, Edit(feed) with { Name = "Payroll feed" })).IsOk);
        });

        await using (var db = Database.CreateContext(rival))
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        var stored = (await StoredAsync())[feed.Id];
        Assert.Equal((true, "Payroll feed"), (stored.IsArchived, stored.Name));
    }
}
```

- [ ] **Step 2: Write the move tests**

`tests/Vitals.Data.Tests/Records/RecordServiceMoveTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceMoveTests : RecordTestBase
{
    private async Task<OperationResult<RecordDetails>> MoveAsync(RecordDetails component, Guid? parentId, int sortOrder = 0, Guid? stamp = null)
    {
        await using var db = Database.CreateContext();
        return await Records(db).MoveAsync(component.Id, parentId, sortOrder, stamp ?? component.ConcurrencyStamp);
    }

    [Fact]
    public async Task A_component_moves_under_a_sibling_and_back_to_the_top()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        var moved = await MoveAsync(sync, feed.Id, 4);
        var back = await MoveAsync(moved.Value!, null);

        Assert.Equal((feed.Id, 4), (moved.Value!.ParentComponentId, moved.Value.SortOrder));
        Assert.NotEqual(sync.ConcurrencyStamp, moved.Value.ConcurrencyStamp);
        Assert.Null(back.Value!.ParentComponentId);
    }

    [Fact]
    public async Task A_whole_record_save_with_a_placement_moves_the_component_too()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        await using var db = Database.CreateContext();
        var result = await Records(db).UpdateAsync(sync.Id, Edit(sync) with { Placement = new ComponentPlacement(feed.Id, 2) });

        Assert.Equal((feed.Id, 2), (result.Value!.ParentComponentId, result.Value.SortOrder));
    }

    [Fact]
    public async Task A_move_with_a_stale_stamp_is_a_conflict_that_carries_the_current_stamp()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        RecordDetails renamed;
        await using (var db = Database.CreateContext())
        {
            renamed = (await Records(db).UpdateAsync(sync.Id, Edit(sync) with { Name = "Roster sync" })).Value!;
        }

        var result = await MoveAsync(sync, feed.Id);

        Assert.Equal((OperationStatus.Conflict, renamed.ConcurrencyStamp), (result.Status, result.CurrentStamp));
    }

    [Fact]
    public async Task A_move_does_not_validate_the_document_again()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        await using (var db = Database.CreateContext())
        {
            // A value a save would now refuse ("Expected text."), for example after a rule was tightened.
            (await db.Records.SingleAsync(r => r.Id == sync.Id)).Document = """{"schemaVersion":1,"values":{"schedule":42}}""";
            await db.SaveChangesAsync();
        }

        var result = await MoveAsync(sync, feed.Id);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(42, result.Value.Document.Values["schedule"]!.GetValue<int>());
    }

    [Fact]
    public async Task A_component_cannot_be_its_own_parent()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);

        var result = await MoveAsync(feed, feed.Id);

        Assert.Equal(new FieldError("parentComponentId", "A component can't be its own parent."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_component_with_sub_components_stays_directly_under_its_system()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));

        var result = await MoveAsync(feed, sync.Id);

        Assert.Equal(new FieldError("parentComponentId", "Components can nest two levels deep."), Assert.Single(result.Errors));
        await using var db = Database.CreateContext();
        Assert.Null((await db.Records.OfType<ComponentRecord>().SingleAsync(c => c.Id == feed.Id)).ParentComponentId);
    }

    [Fact]
    public async Task A_component_cannot_move_under_a_sub_component_or_into_another_system()
    {
        var harbor = await CreateSystemAsync();
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        var feed = await CreateComponentAsync(harbor.Id);
        var file = await CreateComponentAsync(harbor.Id, ComponentInput("Roster file", feed.Id));
        var sync = await CreateComponentAsync(harbor.Id, ComponentInput("Nightly roster sync"));
        var portalApi = await CreateComponentAsync(permit.Id, ComponentInput("Portal API"));

        var tooDeep = await MoveAsync(sync, file.Id);
        var otherSystem = await MoveAsync(sync, portalApi.Id);

        Assert.Equal(new FieldError("parentComponentId", "Components can nest two levels deep."), Assert.Single(tooDeep.Errors));
        Assert.Equal(new FieldError("parentComponentId", "Choose a component of the same system."), Assert.Single(otherSystem.Errors));
    }

    [Fact]
    public async Task A_move_checks_the_name_among_the_new_siblings()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var topLevelFile = await CreateComponentAsync(system.Id, ComponentInput("Roster file"));

        var result = await MoveAsync(topLevelFile, feed.Id);

        Assert.Equal((OperationStatus.Conflict, "A component named Roster file already exists here."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_component_cannot_move_under_an_archived_component()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var sync = await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
        }

        var result = await MoveAsync(sync, feed.Id);

        Assert.Equal(new FieldError("parentComponentId", "This component is archived. Choose another parent."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Only_existing_components_move()
    {
        var system = await CreateSystemAsync();

        await using var db = Database.CreateContext();
        var missing = await Records(db).MoveAsync(Guid.NewGuid(), null, 0, Guid.NewGuid());
        var aSystem = await Records(db).MoveAsync(system.Id, null, 0, system.ConcurrencyStamp);

        Assert.Equal((OperationStatus.NotFound, "This component does not exist."), (missing.Status, missing.Message));
        Assert.Equal(OperationStatus.NotFound, aSystem.Status);
    }
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~RecordServiceArchiveTests|FullyQualifiedName~RecordServiceMoveTests"`
Expected: `error CS1061: 'RecordService' does not contain a definition for 'ArchiveAsync'` (the build fails; `RestoreAsync` and `MoveAsync` are missing too).

- [ ] **Step 4: Add archive, restore and move**

`src/Vitals.Data/Records/RecordService.Archive.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    private const string BusyMessage = "Someone else is saving this system or its components right now. Try again.";

    /// <summary>
    /// Archives a system with its components, or a component with its sub-components (spec 4.1, <c>DELETE</c>).
    /// Every record archived here gets a new stamp, so an open edit of any of them fails, and they all get one new
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is how <see cref="RestoreAsync"/> knows they were archived
    /// together. Records archived earlier keep their own batch. Projection rows are kept; readers leave archived records
    /// out. Archiving an archived record changes nothing. A collision with an editor's save is retried once.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> ArchiveAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var record = await FindAsync(id, kind, tracked: true, cancellationToken);
            if (record is null)
            {
                return OperationResult<RecordDetails>.NotFound(MissingMessage(kind));
            }

            if (record.IsArchived)
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }

            var batch = Guid.CreateVersion7();
            var now = clock.GetUtcNow().UtcDateTime;
            var by = UserStamp.Name(user);
            foreach (var target in (await DescendantsAsync(record, cancellationToken)).Append(record).Where(r => !r.IsArchived))
            {
                target.IsArchived = true;
                target.ArchiveBatchId = batch;
                Touch(target, now, by);
            }

            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }
        }

        return OperationResult<RecordDetails>.Conflict(BusyMessage);
    }

    /// <summary>
    /// Restores an archived record and the components archived together with it (same
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is then cleared); components archived on their own before stay
    /// archived. The name rule is checked again (Conflict, nothing restored). A component comes back only under an
    /// active system and parent. Restoring an active record changes nothing.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var record = await FindAsync(id, null, tracked: true, cancellationToken);
            if (record is null)
            {
                return OperationResult<RecordDetails>.NotFound(MissingMessage(null));
            }

            if (!record.IsArchived)
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }

            var component = record as ComponentRecord;
            if (component is not null && await ArchivedAncestorAsync(component, cancellationToken) is { } blocked)
            {
                return OperationResult<RecordDetails>.Conflict(blocked);
            }

            if (await NameTakenAsync(record, record.Name, component?.ParentComponentId, cancellationToken) is { } taken)
            {
                return OperationResult<RecordDetails>.Conflict(NameTakenMessage(record, taken));
            }

            // Nothing can be added under an archived record, so the components archived with it cannot clash by name.
            var batch = record.ArchiveBatchId;
            var together = batch is null
                ? []
                : (await DescendantsAsync(record, cancellationToken)).Where(r => r.IsArchived && r.ArchiveBatchId == batch);
            var now = clock.GetUtcNow().UtcDateTime;
            var by = UserStamp.Name(user);
            foreach (var target in together.Append(record))
            {
                target.IsArchived = false;
                target.ArchiveBatchId = null;
                Touch(target, now, by);
            }

            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }
        }

        return OperationResult<RecordDetails>.Conflict(BusyMessage);
    }

    /// <summary>A system's components, or a component's sub-components (tracked).</summary>
    private async Task<List<RecordEntity>> DescendantsAsync(RecordEntity record, CancellationToken cancellationToken)
    {
        var components = db.Records.OfType<ComponentRecord>();
        var below = record is SystemRecord
            ? components.Where(c => c.SystemId == record.Id)
            : components.Where(c => c.ParentComponentId == record.Id);
        return [.. await below.ToListAsync(cancellationToken)];
    }

    private async Task<string?> ArchivedAncestorAsync(ComponentRecord component, CancellationToken cancellationToken)
    {
        if (await db.Records.AnyAsync(r => r.Id == component.SystemId && r.IsArchived, cancellationToken))
        {
            return "This component's system is archived. Restore the system first.";
        }

        if (component.ParentComponentId is { } parentId && await db.Records.AnyAsync(r => r.Id == parentId && r.IsArchived, cancellationToken))
        {
            return "This component's parent is archived. Restore the parent first.";
        }

        return null;
    }

    /// <summary>Archive and restore change editor-owned state, so they regenerate the stamp (spec 4.1).</summary>
    private static void Touch(RecordEntity record, DateTime now, string by)
    {
        record.UpdatedAt = now;
        record.UpdatedBy = by;
        record.ConcurrencyStamp = Guid.NewGuid();
    }
}
```

`src/Vitals.Data/Records/RecordService.Move.cs`:

```csharp
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    /// <summary>
    /// Moves a component within its system without resending the whole record (drag and drop in the tree). The stamp
    /// must be the one the editor read: a stale stamp, or a rival save that lands first, is a Conflict carrying the
    /// current stamp. The placement and name rules of a save apply. The document is not validated again, so a record
    /// whose values fail a rule added since can still be moved. Placement is editor-owned, so the stamp is regenerated.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> MoveAsync(
        Guid componentId,
        Guid? parentComponentId,
        int sortOrder,
        Guid expectedStamp,
        CancellationToken cancellationToken = default)
    {
        if (await FindAsync(componentId, RecordKind.Component, tracked: true, cancellationToken) is not ComponentRecord component)
        {
            return OperationResult<RecordDetails>.NotFound(MissingMessage(RecordKind.Component));
        }

        if (component.ConcurrencyStamp != expectedStamp)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, component.ConcurrencyStamp);
        }

        if (component.IsArchived)
        {
            return OperationResult<RecordDetails>.Conflict(ArchivedMessage);
        }

        if (await PlacementErrorAsync(component, parentComponentId, isNew: false, cancellationToken) is { } error)
        {
            return OperationResult<RecordDetails>.Invalid([error]);
        }

        if (await NameTakenAsync(component, component.Name, parentComponentId, cancellationToken) is { } taken)
        {
            return OperationResult<RecordDetails>.Conflict(NameTakenMessage(component, taken));
        }

        component.ParentComponentId = parentComponentId;
        component.SortOrder = sortOrder;
        Touch(component, clock.GetUtcNow().UtcDateTime, UserStamp.Name(user));
        if (await SaveEditAsync(componentId, expectedStamp, cancellationToken) is { } current)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, current);
        }

        return OperationResult<RecordDetails>.Ok(await DetailsAsync(componentId, cancellationToken));
    }
}
```

- [ ] **Step 5: Run the tests to see the two move rules fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Failed: 2, Passed: 188, Skipped: 0, Total: 190` The failures are `A_component_cannot_be_its_own_parent` and `A_component_with_sub_components_stays_directly_under_its_system`: both moves are saved today. The other placement tests pin rules Task 7 already enforces.

- [ ] **Step 6: Add the move rules**

Replace `src/Vitals.Data/Records/RecordService.Placement.cs` with:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    internal const string DepthMessage = "Components can nest two levels deep.";

    private const string ParentPath = "parentComponentId";

    /// <summary>
    /// Where a component may sit: directly under its system, or under a top-level component of the same system that is
    /// not archived (system → component → sub-component). A move is checked the same way, and a component that has
    /// sub-components (archived ones count, so they can be restored) can only sit directly under its system. Moving
    /// to another system is out of scope.
    /// </summary>
    private async Task<FieldError?> PlacementErrorAsync(ComponentRecord component, Guid? parentId, bool isNew, CancellationToken cancellationToken)
    {
        if (parentId is not { } id)
        {
            return null;
        }

        if (id == component.Id)
        {
            return new FieldError(ParentPath, "A component can't be its own parent.");
        }

        var parent = await db.Records
            .OfType<ComponentRecord>()
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { c.SystemId, c.ParentComponentId, c.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (parent is null || parent.SystemId != component.SystemId)
        {
            return new FieldError(ParentPath, "Choose a component of the same system.");
        }

        if (parent.ParentComponentId is not null
            || (!isNew && await db.Records.OfType<ComponentRecord>().AnyAsync(c => c.ParentComponentId == component.Id, cancellationToken)))
        {
            return new FieldError(ParentPath, DepthMessage);
        }

        if (parent.IsArchived)
        {
            return new FieldError(ParentPath, "This component is archived. Choose another parent.");
        }

        return null;
    }
}
```

- [ ] **Step 7: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 190, Skipped: 0, Total: 190`

- [ ] **Step 8: Commit**

```bash
git add src/Vitals.Data/Records/RecordService.Archive.cs src/Vitals.Data/Records/RecordService.Move.cs src/Vitals.Data/Records/RecordService.Placement.cs tests/Vitals.Data.Tests/Records/RecordServiceArchiveTests.cs tests/Vitals.Data.Tests/Records/RecordServiceMoveTests.cs
git commit -m "feat(data): archive and restore records with their components, and move components within a system

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 11: `RecordService`: upgrading a record to its template's newest version

`UpgradeTemplateAsync` (`POST records/{id}/upgrade-template`) moves a record to its template's newest version once an editor accepts it (spec 4.3):
- It changes editor-owned content, so the editor's stamp is required: a stale stamp is Conflict with the current stamp. The upgrade regenerates the stamp.
- `TemplateUpgrader` keeps every value. Removed fields become record-only fields, record-only fields the new version adds are adopted, and type clashes move to a renamed `…Record` field.
- The upgraded document is processed against the new version with *itself* as the previous document. Values this build cannot understand are carried forward from it, including one the upgrader moved to a renamed field. The stored document would not have that key, and the value would be lost.
- Spec 11: carried values that fail stricter settings in the new version do not refuse the upgrade. The record is saved and the errors come back in `UpgradeOutcome.Errors`.
- Projections are rebuilt: a field the new version watches starts producing `ExpiryWatches` rows.
- `SecretValues` re-keying for `UpgradeResult.RenamedKeys` is a Phase 4 hook, marked in the code. No secret values exist before Phase 4.
- An archived template does not block the upgrade. Only new records are refused an archived template (Task 7). A record can follow an archived template when it was archived together with the template's last records and then restored. Leaving it unable to reach the newest version would strand it.

**Files:**
- Create: `src/Vitals.Data/Records/RecordService.Upgrade.cs`
- Test: `tests/Vitals.Data.Tests/Records/RecordServiceUpgradeTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Records/RecordServiceUpgradeTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceUpgradeTests : RecordTestBase
{
    /// <summary>Version 2 drops the record link, adds a required contract number and a watched support end date.</summary>
    private const string Version2 = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 },
            { "key": "certificates", "section": "vendor", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 30 },
            { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "required": true, "order": 50 },
            { "key": "supportEnds", "section": "vendor", "label": "Support ends", "type": "date", "settings": { "watch": true }, "order": 60 }
          ]
        }
        """;

    private async Task SaveVersionAsync(string definitionJson, int expectedVersion = 1)
    {
        await using var db = Database.CreateContext();
        var result = await Templates(db).SaveNewVersionAsync(SystemTemplateId, expectedVersion, Definition(definitionJson));
        Assert.True(result.IsOk, Describe(result));
    }

    private async Task<OperationResult<UpgradeOutcome>> UpgradeAsync(Guid id, Guid stamp)
    {
        await using var db = Database.CreateContext();
        return await Records(db).UpgradeTemplateAsync(id, stamp);
    }

    [Fact]
    public async Task Upgrading_moves_the_record_to_the_newest_version_without_losing_data()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var created = await CreateSystemAsync(SystemInput() with
        {
            Document = new()
            {
                Values = Doc($$"""
                    { "vendorName": "Northwind", "supportEnds": "2027-06-30", "upstream": { "recordId": "{{erp.Id}}", "linkType": "depends-on" } }
                    """).Values,
                ExtraFields = [new FieldDefinition { Key = "supportEnds", Section = "vendor", Label = "Support ends", Type = "date" }],
            },
        });
        await SaveVersionAsync(Version2);

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        var record = result.Value.Record;
        Assert.Empty(result.Value.Errors);
        Assert.Equal((2, 2), (record.TemplateVersion, record.TemplateCurrentVersion));
        Assert.NotEqual(created.ConcurrencyStamp, record.ConcurrencyStamp);
        Assert.Equal(["upstream"], record.Document.ExtraFields.Select(f => f.Key));
        Assert.Equal("depends-on", record.Document.Values["upstream"]!["linkType"]!.GetValue<string>());
        Assert.Equal("2027-06-30", record.Document.Values["supportEnds"]!.GetValue<string>());
        Assert.Equal(["contractNumber"], record.MissingRequired);

        await using var db = Database.CreateContext();
        var watch = await db.ExpiryWatches.SingleAsync(w => w.RecordId == created.Id);
        Assert.Equal(("supportEnds", new DateOnly(2027, 6, 30)), (watch.FieldKey, watch.ExpiresOn));
    }

    [Fact]
    public async Task Values_that_fail_the_new_versions_stricter_settings_are_saved_and_reported()
    {
        var created = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind HR"}"""));
        await SaveVersionAsync(Version2.Replace("\"type\": \"text\", \"required\": true, \"order\": 10", "\"type\": \"text\", \"settings\": { \"maxLength\": 5 }, \"required\": true, \"order\": 10", StringComparison.Ordinal));

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(new FieldError("values.vendorName", "Must be 5 characters or fewer."), Assert.Single(result.Value.Errors));
        Assert.Equal((2, "Northwind HR"), (result.Value.Record.TemplateVersion, result.Value.Record.Document.Values["vendorName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_value_this_build_cannot_understand_is_carried_into_its_renamed_field()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            var stored = await db.Records.SingleAsync(r => r.Id == created.Id);
            stored.Document = """
                {"schemaVersion":1,"values":{"legacy":{"beam":"blue"}},
                 "extraFields":[{"key":"legacy","section":"overview","label":"Legacy","type":"hologram"}]}
                """;
            await db.SaveChangesAsync();
        }

        await SaveVersionAsync(Version2.Replace(
            "\"fields\": [",
            "\"fields\": [ { \"key\": \"legacy\", \"section\": \"vendor\", \"label\": \"Legacy notes\", \"type\": \"text\", \"order\": 70 },",
            StringComparison.Ordinal));

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        var document = result.Value.Record.Document;
        Assert.Null(document.Values["legacy"]);
        Assert.Equal("""{"beam":"blue"}""", document.Values["legacyRecord"]!.ToJsonString());
        Assert.Equal(("legacyRecord", "hologram"), (Assert.Single(document.ExtraFields).Key, document.ExtraFields[0].Type));
    }

    [Fact]
    public async Task A_record_already_on_the_newest_version_is_left_as_it_is()
    {
        var created = await CreateSystemAsync();

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.Equal((1, created.ConcurrencyStamp), (result.Value!.Record.TemplateVersion, result.Value.Record.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_stale_stamp_is_a_conflict_that_carries_the_current_stamp()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);

        var result = await UpgradeAsync(created.Id, Guid.NewGuid());

        Assert.Equal((OperationStatus.Conflict, created.ConcurrencyStamp), (result.Status, result.CurrentStamp));
    }

    [Fact]
    public async Task An_archived_record_cannot_be_upgraded()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);
        RecordDetails archived;
        await using (var db = Database.CreateContext())
        {
            archived = (await Records(db).ArchiveAsync(created.Id)).Value!;
        }

        var result = await UpgradeAsync(created.Id, archived.ConcurrencyStamp);

        Assert.Equal((OperationStatus.Conflict, "This record is archived. Restore it before changing it."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_record_may_move_to_the_newest_version_of_a_template_archived_since()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);
        RecordDetails restored;
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(created.Id)).IsOk);
            Assert.True((await Templates(db).ArchiveAsync(SystemTemplateId)).IsOk);
            restored = (await Records(db).RestoreAsync(created.Id)).Value!;
        }

        var result = await UpgradeAsync(created.Id, restored.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(2, result.Value.Record.TemplateVersion);
    }

    [Fact]
    public async Task Upgrading_a_missing_record_is_not_found()
    {
        var result = await UpgradeAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (result.Status, result.Message));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~RecordServiceUpgradeTests"`
Expected: `error CS0246: The type or namespace name 'UpgradeOutcome' could not be found` (the build fails).

- [ ] **Step 3: Add the upgrade**

`src/Vitals.Data/Records/RecordService.Upgrade.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;

namespace Vitals.Data.Records;

/// <summary>
/// The record on its new template version, and the errors of values it carried over that fail the new version's
/// stricter settings. The record is saved all the same; the editor fixes the values in the next save (spec 11).
/// </summary>
public sealed record UpgradeOutcome(RecordDetails Record, IReadOnlyList<FieldError> Errors);

public sealed partial class RecordService
{
    /// <summary>
    /// <c>POST records/{id}/upgrade-template</c>: moves the record to its template's newest version when an editor
    /// accepts it (spec 4.3). The stamp must be the one the editor read. <see cref="TemplateUpgrader"/> keeps every
    /// value (removed fields become record-only fields), the document is processed against the new version, and the
    /// projections are rebuilt. A record already on the newest version is left as it is. The template may have been
    /// archived since: a record that follows it may still move to its newest version (only new records are refused).
    /// </summary>
    public async Task<OperationResult<UpgradeOutcome>> UpgradeTemplateAsync(Guid id, Guid concurrencyStamp, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(id, null, tracked: true, cancellationToken);
        if (record is null)
        {
            return OperationResult<UpgradeOutcome>.NotFound(MissingMessage(null));
        }

        if (record.ConcurrencyStamp != concurrencyStamp)
        {
            return OperationResult<UpgradeOutcome>.Conflict(StaleMessage, record.ConcurrencyStamp);
        }

        if (record.IsArchived)
        {
            return OperationResult<UpgradeOutcome>.Conflict(ArchivedMessage);
        }

        var template = await db.Templates.AsNoTracking().SingleAsync(t => t.Id == record.TemplateId, cancellationToken);
        if (record.TemplateVersion == template.CurrentVersion)
        {
            return OperationResult<UpgradeOutcome>.Ok(new UpgradeOutcome(await DetailsAsync(id, cancellationToken), []));
        }

        var from = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var to = await DefinitionAsync(record.TemplateId, template.CurrentVersion, cancellationToken);
        var upgraded = TemplateUpgrader.Upgrade(RecordDocument.FromJson(record.Document), from, to);

        // Phase 4: SecretValues rows of the fields in upgraded.RenamedKeys (old key → new key) are re-keyed here, in
        // this same SaveChanges (spec 4.3). Until then no secret values are stored, so nothing needs re-keying.

        // The upgraded document is also the "previous" one: values this build cannot understand are carried forward
        // from it, including any the upgrader moved to a renamed record-only field.
        var (processed, context) = await ProcessAsync(record, isNew: false, upgraded.Document, to, upgraded.Document, cancellationToken);
        record.TemplateVersion = template.CurrentVersion;
        await StoreDocumentAsync(record, processed.Document, to, context, cancellationToken);
        record.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        record.UpdatedBy = UserStamp.Name(user);
        record.ConcurrencyStamp = Guid.NewGuid();
        if (await SaveEditAsync(id, concurrencyStamp, cancellationToken) is { } current)
        {
            return OperationResult<UpgradeOutcome>.Conflict(StaleMessage, current);
        }

        return OperationResult<UpgradeOutcome>.Ok(new UpgradeOutcome(await DetailsAsync(id, cancellationToken), processed.Errors));
    }
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 198, Skipped: 0, Total: 198`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Records/RecordService.Upgrade.cs tests/Vitals.Data.Tests/Records/RecordServiceUpgradeTests.cs
git commit -m "feat(data): upgrade a record to its template's newest version

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 12: `KnowledgeEntryService`

Knowledge entries (spec 4.5) are saved on their own and never touch the record or its stamp, so adding one never conflicts with an open edit.
- **Numbers.** `CreateAsync` opens a transaction, runs one `ExecuteUpdate` (`Value = Value + 1`) on the `KnowledgeEntry` counter and reads the value back, then inserts the entry.
  - On SQL Server the UPDATE's row lock is held until commit. On SQLite, Microsoft.Data.Sqlite begins transactions with `BEGIN IMMEDIATE`. Either way a second creator waits instead of reading the same number.
  - If the insert breaks the unique index on `Number`, EF has rolled back to its savepoint and the transaction is still open. If an entry already holds that number (the counter is behind the stored numbers), the service moves the counter up to the highest stored number and takes the next one, once. Otherwise the error is rethrown. This is the `Versions.SaveAsync` rule: decide by re-reading the data, never by provider error codes.
- **The counter row** is created when missing (Phase 5 seeds it), starting at the highest stored number. Two first saves may both try, and the loser finds the winner's row.
- **Content.** Title is required (at most 300 characters). Symptoms, cause and solution are rich text, sanitized and checked by the registry's `richText` type, so the limits and messages match record fields. The solution is required and must not be empty after sanitizing. Tags are trimmed, blanks and duplicates (ignoring case) dropped, and each is at most 100 characters.
- **Update** checks the stamp: Conflict with the current stamp, as for records.
- **Delete** removes the entry, and its number is never reused. A rival edit that lands first is Conflict with the current stamp. A rival delete counts as done.
- **Archived records** are read-only: their entries cannot be added, changed or deleted.
- **Lists** are newest first. `includeComponents` adds the entries of the components the record's page shows (`ComponentsBelow` from Task 9: a system's components, a component's sub-components), each named by the record it is filed on.

The race tests use `TestDatabase.OnFile()` (Task 2). The numbering transaction is open while a rival works, and on the shared in-memory connection the rival would join it.

**Files:**
- Create: `src/Vitals.Data/Knowledge/KnowledgeEntryService.cs` (`KnowledgeEntryInput`, `KnowledgeEntryDetails`, `KnowledgeEntryService`)
- Test: `tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryServiceTests.cs`, `tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryNumberingRaceTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Knowledge;

public sealed class KnowledgeEntryServiceTests : RecordTestBase
{
    private static KnowledgeEntryInput Entry(string title = "Payroll export fails after password rotation") => new()
    {
        Title = title,
        Symptoms = "<p>The nightly file is missing.</p>",
        Solution = "<p>Update the SFTP password in the vault.</p>",
    };

    private KnowledgeEntryService Service(VitalsDbContext db) => new(db, Registry, Clock, User);

    private async Task<KnowledgeEntryDetails> CreateAsync(Guid recordId, KnowledgeEntryInput? input = null)
    {
        await using var db = Database.CreateContext();
        var result = await Service(db).CreateAsync(recordId, input ?? Entry());
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task AddStoredEntryAsync(Guid recordId, long number)
    {
        await using var db = Database.CreateContext();
        db.KnowledgeEntries.Add(new KnowledgeEntryEntity
        {
            Number = number,
            RecordId = recordId,
            Title = $"Entry {number}",
            Solution = "<p>Fixed.</p>",
            CreatedAt = TestData.Now,
            CreatedBy = "Test",
            UpdatedAt = TestData.Now,
            UpdatedBy = "Test",
        });
        await db.SaveChangesAsync();
    }

    private async Task<long?> CounterAsync()
    {
        await using var db = Database.CreateContext();
        return await db.Counters.Where(c => c.Name == KnowledgeEntryService.CounterName).Select(c => (long?)c.Value).SingleOrDefaultAsync();
    }

    [Fact]
    public async Task Entries_are_numbered_from_the_counter_and_shown_as_KB_numbers()
    {
        var system = await CreateSystemAsync();

        var first = await CreateAsync(system.Id, new KnowledgeEntryInput
        {
            Title = " Payroll export fails ",
            Cause = "<p>Expired password<script>alert(1)</script></p>",
            Solution = "<p>Rotate it.</p>",
            Tags = [" payroll ", "", "SFTP", "Payroll"],
        });
        var second = await CreateAsync(system.Id);

        Assert.Equal((1L, "KB-0001", 2L, "KB-0002"), (first.Number, first.DisplayNumber, second.Number, second.DisplayNumber));
        Assert.Equal(("Payroll export fails", "<p>Expired password</p>", (string?)null), (first.Title, first.Cause, first.Symptoms));
        Assert.Equal(["payroll", "SFTP"], first.Tags);
        Assert.Equal((system.Id, "Harbor HR", RecordKind.System), (first.RecordId, first.RecordName, first.RecordKind));
        Assert.Equal((TestData.Now, "Michael Munnis"), (first.CreatedAt, first.CreatedBy));
        Assert.Equal(2L, await CounterAsync());
    }

    [Fact]
    public async Task A_missing_counter_starts_after_the_highest_stored_number()
    {
        var system = await CreateSystemAsync();
        await AddStoredEntryAsync(system.Id, 30);

        var entry = await CreateAsync(system.Id);

        Assert.Equal(31, entry.Number);
    }

    [Fact]
    public async Task When_the_counter_is_behind_the_stored_numbers_it_catches_up_and_the_next_number_is_taken()
    {
        var system = await CreateSystemAsync();
        foreach (var number in new long[] { 1, 2, 3 })
        {
            await AddStoredEntryAsync(system.Id, number);
        }

        await using (var db = Database.CreateContext())
        {
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = 0 });
            await db.SaveChangesAsync();
        }

        var entry = await CreateAsync(system.Id);

        Assert.Equal(4, entry.Number);
        Assert.Equal(4L, await CounterAsync());
    }

    [Fact]
    public async Task A_database_error_that_is_not_a_number_clash_is_rethrown_and_nothing_is_kept()
    {
        var system = await CreateSystemAsync();
        await CreateAsync(system.Id);

        await using (var db = Database.CreateContext(new ThrowOnSave()))
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Service(db).CreateAsync(system.Id, Entry()));
        }

        await using var read = Database.CreateContext();
        Assert.Equal(1, await read.KnowledgeEntries.CountAsync());
        Assert.Equal(1L, await CounterAsync());
    }

    [Fact]
    public async Task Title_and_solution_are_required_and_rich_text_is_checked()
    {
        var system = await CreateSystemAsync();

        await using var db = Database.CreateContext();
        var empty = await Service(db).CreateAsync(system.Id, new KnowledgeEntryInput { Title = " ", Solution = "<p> </p>" });
        var tooLong = await Service(db).CreateAsync(system.Id, new KnowledgeEntryInput
        {
            Title = new string('t', 301),
            Symptoms = "<p>" + new string('s', 200_001) + "</p>",
            Solution = "<p>Fixed.</p>",
            Tags = ["ok", new string('x', 101)],
        });

        Assert.Equal([new FieldError("title", "Enter a title."), new FieldError("solution", "Enter the solution.")], empty.Errors);
        Assert.Equal(
            [
                new FieldError("title", "Use at most 300 characters."),
                new FieldError("symptoms", "This text is too long."),
                new FieldError("tags[1]", "Use at most 100 characters."),
            ],
            tooLong.Errors);
        Assert.Empty(await db.KnowledgeEntries.ToListAsync());
    }

    [Fact]
    public async Task Entries_need_an_existing_record_that_is_not_archived()
    {
        var system = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using var context = Database.CreateContext();
        var missing = await Service(context).CreateAsync(Guid.NewGuid(), Entry());
        var archived = await Service(context).CreateAsync(system.Id, Entry());

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal(OperationStatus.Conflict, archived.Status);
    }

    [Fact]
    public async Task Adding_an_entry_never_conflicts_with_an_open_edit_of_its_record()
    {
        var system = await CreateSystemAsync();
        await CreateAsync(system.Id);

        await using var db = Database.CreateContext();
        var edit = await Records(db).UpdateAsync(system.Id, Edit(system) with { ShortDescription = "HR and payroll." });

        Assert.True(edit.IsOk, Describe(edit));
    }

    [Fact]
    public async Task An_update_needs_the_current_stamp_and_issues_a_new_one()
    {
        var system = await CreateSystemAsync();
        var created = await CreateAsync(system.Id);
        Clock.Advance(TimeSpan.FromDays(1));

        await using var db = Database.CreateContext();
        var updated = await Service(db).UpdateAsync(created.Id, Entry("Payroll export fails") with { ConcurrencyStamp = created.ConcurrencyStamp });
        var stale = await Service(db).UpdateAsync(created.Id, Entry("Payroll export broken") with { ConcurrencyStamp = created.ConcurrencyStamp });

        Assert.Equal(("Payroll export fails", 1L, TestData.Now.AddDays(1)), (updated.Value!.Title, updated.Value.Number, updated.Value.UpdatedAt));
        Assert.NotEqual(created.ConcurrencyStamp, updated.Value.ConcurrencyStamp);
        Assert.Equal((OperationStatus.Conflict, updated.Value.ConcurrencyStamp), (stale.Status, stale.CurrentStamp));
    }

    [Fact]
    public async Task A_rival_update_that_lands_first_is_a_conflict_that_carries_its_stamp()
    {
        var system = await CreateSystemAsync();
        var created = await CreateAsync(system.Id);
        Guid rivalStamp = default;
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            rivalStamp = (await Service(other).UpdateAsync(created.Id, Entry("Rival title") with { ConcurrencyStamp = created.ConcurrencyStamp })).Value!.ConcurrencyStamp;
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Service(db).UpdateAsync(created.Id, Entry("My title") with { ConcurrencyStamp = created.ConcurrencyStamp });

            Assert.Equal((OperationStatus.Conflict, rivalStamp), (result.Status, result.CurrentStamp));
        }

        await using var read = Database.CreateContext();
        Assert.Equal("Rival title", (await read.KnowledgeEntries.SingleAsync()).Title);
    }

    [Fact]
    public async Task Deleting_removes_the_entry_and_its_number_is_not_reused()
    {
        var system = await CreateSystemAsync();
        var created = await CreateAsync(system.Id);

        await using (var db = Database.CreateContext())
        {
            Assert.Equal(created.Id, (await Service(db).DeleteAsync(created.Id)).Value);
            Assert.Equal(OperationStatus.NotFound, (await Service(db).DeleteAsync(created.Id)).Status);
            Assert.Equal(OperationStatus.NotFound, (await Service(db).GetAsync(created.Id)).Status);
        }

        Assert.Equal(2, (await CreateAsync(system.Id)).Number);
    }

    [Fact]
    public async Task A_systems_list_can_include_its_components_entries_tagged_with_their_component()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed"));
        await CreateAsync(system.Id, Entry("System entry"));
        await CreateAsync(feed.Id, Entry("Feed entry"));
        await CreateAsync(retired.Id, Entry("Retired entry"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(retired.Id)).IsOk);
        }

        await using var context = Database.CreateContext();
        var own = (await Service(context).ListForRecordAsync(system.Id)).Value!;
        var all = (await Service(context).ListForRecordAsync(system.Id, includeComponents: true)).Value!;
        var missing = await Service(context).ListForRecordAsync(Guid.NewGuid());

        Assert.Equal(["System entry"], own.Select(e => e.Title));
        Assert.Equal(
            [("KB-0002", "Feed entry", "Payroll export feed"), ("KB-0001", "System entry", "Harbor HR")],
            all.Select(e => (e.DisplayNumber, e.Title, e.RecordName)));
        Assert.Equal(OperationStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task A_components_list_can_include_its_sub_components_entries()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await CreateAsync(feed.Id, Entry("Feed entry"));
        await CreateAsync(file.Id, Entry("File entry"));

        await using var db = Database.CreateContext();
        var all = (await Service(db).ListForRecordAsync(feed.Id, includeComponents: true)).Value!;

        Assert.Equal(["File entry", "Feed entry"], all.Select(e => e.Title));
    }
}
```

`tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryNumberingRaceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Knowledge;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Knowledge;

/// <summary>
/// Races against the numbering transaction. These use a file database so that every context has its own connection:
/// a rival then really competes for the counter row instead of joining the open transaction.
/// </summary>
public sealed class KnowledgeEntryNumberingRaceTests() : RecordTestBase(TestDatabase.OnFile())
{
    private static KnowledgeEntryInput Entry(string title) => new() { Title = title, Solution = "<p>Fixed.</p>" };

    private KnowledgeEntryService Service(VitalsDbContext db) => new(db, Registry, Clock, User);

    [Fact]
    public async Task Parallel_creates_take_distinct_consecutive_numbers()
    {
        var system = await CreateSystemAsync();

        var numbers = await Task.WhenAll(Enumerable.Range(1, 8).Select(async i =>
        {
            await using var db = Database.CreateContext();
            var result = await Service(db).CreateAsync(system.Id, Entry($"Entry {i}"));
            Assert.True(result.IsOk, Describe(result));
            return result.Value!.Number;
        }));

        Assert.Equal(Enumerable.Range(1, 8).Select(n => (long)n), numbers.Order());
    }

    [Fact]
    public async Task A_counter_row_a_rival_creates_at_the_same_moment_is_used()
    {
        var system = await CreateSystemAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.Equal(1, (await Service(other).CreateAsync(system.Id, Entry("Rival entry"))).Value!.Number);
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Service(db).CreateAsync(system.Id, Entry("My entry"));

            Assert.Equal(2, result.Value!.Number);
        }

        await using var read = Database.CreateContext();
        Assert.Equal(2, await read.Counters.Where(c => c.Name == KnowledgeEntryService.CounterName).Select(c => c.Value).SingleAsync());
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~Vitals.Data.Tests.Knowledge"`
Expected: `error CS0234: The type or namespace name 'Knowledge' does not exist in the namespace 'Vitals.Data'` (the build fails).

- [ ] **Step 3: Add the service**

`src/Vitals.Data/Knowledge/KnowledgeEntryService.cs`:

```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Knowledge;

/// <summary>What an editor writes. <see cref="Symptoms"/>, <see cref="Cause"/> and <see cref="Solution"/> are rich text.</summary>
public sealed record KnowledgeEntryInput
{
    public string? Title { get; init; }

    public string? Symptoms { get; init; }

    public string? Cause { get; init; }

    public string? Solution { get; init; }

    public IReadOnlyList<string?>? Tags { get; init; }

    /// <summary>Read on update only: the stamp of the version the editor started from.</summary>
    public Guid ConcurrencyStamp { get; init; }
}

/// <summary>A knowledge entry with the record it is filed on (so a system's list can tag its components' entries).</summary>
public sealed record KnowledgeEntryDetails(
    Guid Id,
    long Number,
    string DisplayNumber,
    Guid RecordId,
    string RecordName,
    RecordKind RecordKind,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy,
    Guid ConcurrencyStamp);

/// <summary>
/// Knowledge entries (spec 4.5). They are saved on their own, so adding or editing one never touches the record or its
/// stamp. Numbers come from the <c>KnowledgeEntry</c> counter: a single-statement increment and a read inside one
/// transaction, so two saves can never take the same number. Archived records are read-only, entries included.
/// </summary>
public sealed class KnowledgeEntryService(VitalsDbContext db, FieldTypeRegistry registry, TimeProvider clock, ICurrentUser user)
{
    public const string CounterName = "KnowledgeEntry";
    public const int MaxTagLength = 100;

    private const string RichTextType = "richText";
    private const string RecordMissingMessage = "This system or component does not exist.";
    private const string EntryMissingMessage = "This knowledge entry does not exist.";
    private const string ArchivedMessage = "This record is archived. Restore it before changing its knowledge entries.";
    private const string StaleMessage = "Someone else changed this knowledge entry. Reload it and make your changes again.";

    /// <summary>How numbers are shown: KB-0031.</summary>
    public static string FormatNumber(long number) => $"KB-{number:D4}";

    public async Task<OperationResult<KnowledgeEntryDetails>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await db.KnowledgeEntries.AsNoTracking().SingleOrDefaultAsync(k => k.Id == id, cancellationToken);
        return entry is null
            ? OperationResult<KnowledgeEntryDetails>.NotFound(EntryMissingMessage)
            : OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, (await RecordAsync(entry.RecordId, cancellationToken))!));
    }

    /// <summary>
    /// The entries filed on a record, newest first. <paramref name="includeComponents"/> adds the entries of the
    /// components the record's page shows (<see cref="ComponentsBelow"/>: a system's components, a component's
    /// sub-components); each entry names the record it is filed on.
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<KnowledgeEntryDetails>>> ListForRecordAsync(
        Guid recordId,
        bool includeComponents = false,
        CancellationToken cancellationToken = default)
    {
        var record = await RecordAsync(recordId, cancellationToken);
        if (record is null)
        {
            return OperationResult<IReadOnlyList<KnowledgeEntryDetails>>.NotFound(RecordMissingMessage);
        }

        var records = new Dictionary<Guid, RecordInfo> { [record.Id] = record };
        if (includeComponents)
        {
            var components = await ComponentsBelow
                .Of(db, record.Id, record.Kind == RecordKind.System, record.IsArchived, record.ArchiveBatchId)
                .AsNoTracking()
                .Select(c => new RecordInfo(c.Id, c.Name, RecordKind.Component, c.IsArchived, c.ArchiveBatchId))
                .ToListAsync(cancellationToken);
            foreach (var component in components)
            {
                records[component.Id] = component;
            }
        }

        var ids = records.Keys.ToList();
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => ids.Contains(k.RecordId)).ToListAsync(cancellationToken);
        return OperationResult<IReadOnlyList<KnowledgeEntryDetails>>.Ok(entries
            .OrderByDescending(k => k.Number)
            .Select(k => ToDetails(k, records[k.RecordId]))
            .ToList());
    }

    public async Task<OperationResult<KnowledgeEntryDetails>> CreateAsync(Guid recordId, KnowledgeEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var record = await RecordAsync(recordId, cancellationToken);
        if (record is null)
        {
            return OperationResult<KnowledgeEntryDetails>.NotFound(RecordMissingMessage);
        }

        if (record.IsArchived)
        {
            return OperationResult<KnowledgeEntryDetails>.Conflict(ArchivedMessage);
        }

        var errors = new List<FieldError>();
        var content = Read(input, errors);
        if (errors.Count > 0)
        {
            return OperationResult<KnowledgeEntryDetails>.Invalid(errors);
        }

        await EnsureCounterAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var entry = new KnowledgeEntryEntity
        {
            RecordId = recordId,
            Title = content.Title,
            Symptoms = content.Symptoms,
            Cause = content.Cause,
            Solution = content.Solution,
            Tags = content.Tags,
            CreatedAt = now,
            CreatedBy = by,
            UpdatedAt = now,
            UpdatedBy = by,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        entry.Number = await NextNumberAsync(cancellationToken);
        db.KnowledgeEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // EF rolled back to its savepoint, so the transaction (and the counter increment) is still open. If another
            // entry already holds the number, the counter is behind the stored numbers (for example after hand-edited
            // data): move it up to the highest stored number and take the next one, once. Any other error is real.
            if (!await db.KnowledgeEntries.AnyAsync(k => k.Number == entry.Number, cancellationToken))
            {
                throw;
            }

            var highest = await db.KnowledgeEntries.MaxAsync(k => k.Number, cancellationToken);
            await db.Counters
                .Where(c => c.Name == CounterName && c.Value < highest)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, highest), cancellationToken);
            entry.Number = await NextNumberAsync(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, record));
    }

    /// <summary>Saves the whole entry. A stale stamp, or a rival save that lands first, is a Conflict carrying the current stamp.</summary>
    public async Task<OperationResult<KnowledgeEntryDetails>> UpdateAsync(Guid id, KnowledgeEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var entry = await db.KnowledgeEntries.SingleOrDefaultAsync(k => k.Id == id, cancellationToken);
        if (entry is null)
        {
            return OperationResult<KnowledgeEntryDetails>.NotFound(EntryMissingMessage);
        }

        if (entry.ConcurrencyStamp != input.ConcurrencyStamp)
        {
            return OperationResult<KnowledgeEntryDetails>.Conflict(StaleMessage, entry.ConcurrencyStamp);
        }

        var record = (await RecordAsync(entry.RecordId, cancellationToken))!;
        if (record.IsArchived)
        {
            return OperationResult<KnowledgeEntryDetails>.Conflict(ArchivedMessage);
        }

        var errors = new List<FieldError>();
        var content = Read(input, errors);
        if (errors.Count > 0)
        {
            return OperationResult<KnowledgeEntryDetails>.Invalid(errors);
        }

        entry.Title = content.Title;
        entry.Symptoms = content.Symptoms;
        entry.Cause = content.Cause;
        entry.Solution = content.Solution;
        entry.Tags = content.Tags;
        entry.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        entry.UpdatedBy = UserStamp.Name(user);
        entry.ConcurrencyStamp = Guid.NewGuid();
        if (await TrySaveAsync(id, cancellationToken) is { } refused)
        {
            return refused;
        }

        return OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, record));
    }

    /// <summary>Deletes an entry. Its number is never reused.</summary>
    public async Task<OperationResult<Guid>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entry = await db.KnowledgeEntries.SingleOrDefaultAsync(k => k.Id == id, cancellationToken);
        if (entry is null)
        {
            return OperationResult<Guid>.NotFound(EntryMissingMessage);
        }

        if ((await RecordAsync(entry.RecordId, cancellationToken))!.IsArchived)
        {
            return OperationResult<Guid>.Conflict(ArchivedMessage);
        }

        db.KnowledgeEntries.Remove(entry);
        if (await TrySaveAsync(id, cancellationToken) is { } refused)
        {
            return refused.Status == OperationStatus.NotFound
                ? OperationResult<Guid>.Ok(id)
                : OperationResult<Guid>.Conflict(StaleMessage, refused.CurrentStamp!.Value);
        }

        return OperationResult<Guid>.Ok(id);
    }

    /// <summary>
    /// Saves a change to an entry (its stamp is in the WHERE clause). Returns null when saved; otherwise NotFound when
    /// the entry is gone, or Conflict with the current stamp.
    /// </summary>
    private async Task<OperationResult<KnowledgeEntryDetails>?> TrySaveAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            var current = await db.KnowledgeEntries.AsNoTracking().Where(k => k.Id == id).Select(k => (Guid?)k.ConcurrencyStamp).SingleOrDefaultAsync(cancellationToken);
            return current is { } stamp
                ? OperationResult<KnowledgeEntryDetails>.Conflict(StaleMessage, stamp)
                : OperationResult<KnowledgeEntryDetails>.NotFound(EntryMissingMessage);
        }
    }

    /// <summary>
    /// Creates the counter row when it is missing (Phase 5 seeds it), starting after the highest stored number.
    /// Two first saves may both try; the one that loses finds the winner's row and carries on.
    /// </summary>
    private async Task EnsureCounterAsync(CancellationToken cancellationToken)
    {
        if (await db.Counters.AnyAsync(c => c.Name == CounterName, cancellationToken))
        {
            return;
        }

        var highest = await db.KnowledgeEntries.MaxAsync(k => (long?)k.Number, cancellationToken) ?? 0;
        var counter = new CounterEntity { Name = CounterName, Value = highest };
        db.Counters.Add(counter);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(counter).State = EntityState.Detached;
            if (!await db.Counters.AnyAsync(c => c.Name == CounterName, cancellationToken))
            {
                throw;
            }

            return;
        }

        // From here on the row changes through ExecuteUpdate; a tracked copy would be stale.
        db.Entry(counter).State = EntityState.Detached;
    }

    /// <summary>
    /// One UPDATE statement takes the next number and holds the row lock until the transaction ends, so a second save
    /// waits instead of reading the same value. Must run inside the caller's transaction.
    /// </summary>
    private async Task<long> NextNumberAsync(CancellationToken cancellationToken)
    {
        await db.Counters
            .Where(c => c.Name == CounterName)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, c => c.Value + 1), cancellationToken);
        return await db.Counters.AsNoTracking().Where(c => c.Name == CounterName).Select(c => c.Value).SingleAsync(cancellationToken);
    }

    private sealed record EntryContent(string Title, string? Symptoms, string? Cause, string Solution, List<string> Tags);

    private EntryContent Read(KnowledgeEntryInput input, List<FieldError> errors)
    {
        var title = input.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors.Add(new FieldError("title", "Enter a title."));
        }
        else if (title.Length > ColumnLengths.Title)
        {
            errors.Add(new FieldError("title", $"Use at most {ColumnLengths.Title} characters."));
        }

        var symptoms = RichText(input.Symptoms, "symptoms", "Symptoms", errors);
        var cause = RichText(input.Cause, "cause", "Cause", errors);
        var solution = RichText(input.Solution, "solution", "Solution", errors);
        if (solution is null && !errors.Any(e => e.Path == "solution"))
        {
            errors.Add(new FieldError("solution", "Enter the solution."));
        }

        var tags = new List<string>();
        for (var i = 0; i < (input.Tags?.Count ?? 0); i++)
        {
            var tag = input.Tags![i]?.Trim();
            if (string.IsNullOrEmpty(tag) || tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (tag.Length > MaxTagLength)
            {
                errors.Add(new FieldError(FieldPath.Root("tags").Index(i), $"Use at most {MaxTagLength} characters."));
                continue;
            }

            tags.Add(tag);
        }

        return new EntryContent(title, symptoms, cause, solution ?? string.Empty, tags);
    }

    /// <summary>Sanitizes and checks rich text exactly as a richText field does. Null when empty or rejected.</summary>
    private string? RichText(string? html, string path, string label, List<FieldError> errors)
    {
        if (html is null)
        {
            return null;
        }

        var type = registry.Get(RichTextType);
        var definition = new FieldDefinition { Key = path, Section = path, Label = label, Type = RichTextType };
        var normalized = type.Normalize(JsonValue.Create(html), definition);
        var problems = type.Validate(normalized, definition, FieldPath.Root(path), NoLookups.Instance).ToList();
        errors.AddRange(problems);
        return problems.Count == 0 && normalized is JsonValue value ? value.GetValue<string>() : null;
    }

    private sealed record RecordInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived, Guid? ArchiveBatchId);

    private Task<RecordInfo?> RecordAsync(Guid id, CancellationToken cancellationToken) =>
        db.Records
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RecordInfo(r.Id, r.Name, r is SystemRecord ? RecordKind.System : RecordKind.Component, r.IsArchived, r.ArchiveBatchId))
            .SingleOrDefaultAsync(cancellationToken);

    private static KnowledgeEntryDetails ToDetails(KnowledgeEntryEntity k, RecordInfo record) => new(
        k.Id,
        k.Number,
        FormatNumber(k.Number),
        k.RecordId,
        record.Name,
        record.Kind,
        k.Title,
        k.Symptoms,
        k.Cause,
        k.Solution,
        k.Tags,
        k.CreatedAt,
        k.CreatedBy,
        k.UpdatedAt,
        k.UpdatedBy,
        k.ConcurrencyStamp);

    /// <summary>Rich text never consults lookups, attachments or other records.</summary>
    private sealed class NoLookups : IFieldValidationContext
    {
        public static readonly NoLookups Instance = new();

        public bool IsKnownEnvironment(string code) => false;

        public bool IsRecordAttachment(Guid attachmentId) => false;

        public bool RecordExists(Guid recordId) => false;

        public bool IsKnownLinkType(string code) => false;
    }
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 212, Skipped: 0, Total: 212`

No test database file is left behind: `ls "${TMPDIR:-/tmp}" | grep vitals-test` prints nothing.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Knowledge/KnowledgeEntryService.cs tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryServiceTests.cs tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryNumberingRaceTests.cs
git commit -m "feat(data): knowledge entries numbered from the counter

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 13: `ReviewService`

"Mark as reviewed" adds a `Reviews` row and sets the record's `LastReviewedAt`, `LastReviewedBy` and `NextReviewDue` in the same save. All three are server-owned (spec 4.1), so the stamp stays as it is and the editor's open form still saves. The stamp is still in the WHERE clause, so a review that collides with an editor's save reloads the record and tries once more. A second collision is Conflict, with nothing saved. A component's review uses its system's class. The note is optional, trimmed, and at most 4,000 characters. Archived records cannot be reviewed.

**Files:**
- Create: `src/Vitals.Data/Reviews/ReviewService.cs` (`ReviewDetails`, `AddedReview`, `ReviewService`)
- Test: `tests/Vitals.Data.Tests/Reviews/ReviewServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Reviews/ReviewServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Vitals.Core.Fields;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Reviews;

public sealed class ReviewServiceTests : RecordTestBase
{
    private ReviewService Service(VitalsDbContext db) => new(db, TestServices.ReviewSchedule(db), Clock, User);

    private async Task<OperationResult<AddedReview>> AddAsync(Guid recordId, string? note = null, params IInterceptor[] interceptors)
    {
        await using var db = Database.CreateContext(interceptors);
        return await Service(db).AddAsync(recordId, note);
    }

    [Fact]
    public async Task A_review_moves_the_review_dates_without_changing_the_stamp()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));

        var result = await AddAsync(system.Id, " Checked the support contacts. ");

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal((TestData.Now.AddDays(10), Today.AddDays(100)), (result.Value.LastReviewedAt, result.Value.NextReviewDue));
        Assert.Equal(("Michael Munnis", "Checked the support contacts."), (result.Value.Review.ReviewedBy, result.Value.Review.Note));
        await using var db = Database.CreateContext();
        var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal(
            (TestData.Now.AddDays(10), "Michael Munnis", Today.AddDays(100), system.ConcurrencyStamp),
            (stored.LastReviewedAt, stored.LastReviewedBy, stored.NextReviewDue, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_component_review_uses_its_systems_class()
    {
        var system = await CreateSystemAsync(SystemInput(classCode: "B"));
        var feed = await CreateComponentAsync(system.Id);

        var result = await AddAsync(feed.Id);

        Assert.Equal(Today.AddDays(180), result.Value!.NextReviewDue);
    }

    [Fact]
    public async Task A_review_never_makes_an_open_edit_fail()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));
        Assert.True((await AddAsync(system.Id)).IsOk);

        await using var db = Database.CreateContext();
        var edit = await Records(db).UpdateAsync(system.Id, Edit(system) with { ShortDescription = "HR and payroll." });

        Assert.True(edit.IsOk, Describe(edit));
        Assert.Equal((TestData.Now.AddDays(10), Today.AddDays(100)), (edit.Value.LastReviewedAt, edit.Value.NextReviewDue));
    }

    [Fact]
    public async Task A_review_that_collides_with_an_editors_save_is_retried()
    {
        var system = await CreateSystemAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.True((await Records(other).UpdateAsync(system.Id, Edit(system) with { Name = "Harbor HR Cloud" })).IsOk);
        });

        var result = await AddAsync(system.Id, "Looked fine.", rival);

        Assert.True(result.IsOk, Describe(result));
        await using var db = Database.CreateContext();
        var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal(("Harbor HR Cloud", TestData.Now), (stored.Name, stored.LastReviewedAt));
        Assert.Single(await db.Reviews.ToListAsync());
    }

    [Fact]
    public async Task Two_collisions_in_a_row_are_a_conflict_and_nothing_is_saved()
    {
        var system = await CreateSystemAsync();
        var rival = new BeforeEachSave(async () =>
        {
            await using var other = Database.CreateContext();
            (await other.Records.SingleAsync(r => r.Id == system.Id)).ConcurrencyStamp = Guid.NewGuid();
            await other.SaveChangesAsync();
        });

        var result = await AddAsync(system.Id, null, rival);

        Assert.Equal((OperationStatus.Conflict, "Someone else is saving this record right now. Try again."), (result.Status, result.Message));
        await using var db = Database.CreateContext();
        Assert.Empty(await db.Reviews.ToListAsync());
        Assert.Null((await db.Records.SingleAsync(r => r.Id == system.Id)).LastReviewedAt);
    }

    [Fact]
    public async Task Reviews_are_listed_newest_first()
    {
        var system = await CreateSystemAsync();
        await AddAsync(system.Id, "First");
        Clock.Advance(TimeSpan.FromDays(30));
        await AddAsync(system.Id, "Second");

        await using var db = Database.CreateContext();
        var reviews = (await Service(db).ListAsync(system.Id)).Value!;

        Assert.Equal(["Second", "First"], reviews.Select(r => r.Note));
    }

    [Fact]
    public async Task Long_notes_missing_records_and_archived_records_are_refused()
    {
        var system = await CreateSystemAsync();
        var archived = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(archived.Id)).IsOk);
        }

        var tooLong = await AddAsync(system.Id, new string('n', 4001));
        var missing = await AddAsync(Guid.NewGuid());
        var onArchived = await AddAsync(archived.Id);
        await using var context = Database.CreateContext();
        var listMissing = await Service(context).ListAsync(Guid.NewGuid());

        Assert.Equal(new FieldError("note", "Use at most 4000 characters."), Assert.Single(tooLong.Errors));
        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.Conflict, "This record is archived. Restore it before reviewing it."), (onArchived.Status, onArchived.Message));
        Assert.Equal(OperationStatus.NotFound, listMissing.Status);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~ReviewServiceTests"`
Expected: `error CS0246: The type or namespace name 'ReviewService' could not be found` (the build fails; `AddedReview` is missing too).

- [ ] **Step 3: Add the service**

`src/Vitals.Data/Reviews/ReviewService.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Reviews;

public sealed record ReviewDetails(Guid Id, Guid RecordId, DateTime ReviewedAt, string ReviewedBy, string? Note);

/// <summary>The new review and the record's review dates after it.</summary>
public sealed record AddedReview(ReviewDetails Review, DateTime LastReviewedAt, DateOnly NextReviewDue);

/// <summary>
/// "Mark as reviewed" (spec 4.5). A review sets the record's <c>LastReviewed*</c> and <c>NextReviewDue</c>, which are
/// server-owned: the stamp is left alone, so a review never makes someone's open edit fail. A collision with an
/// editor's save is reloaded and retried once. Archived records cannot be reviewed.
/// </summary>
public sealed class ReviewService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
{
    private const string RecordMissingMessage = "This system or component does not exist.";

    public async Task<OperationResult<IReadOnlyList<ReviewDetails>>> ListAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (!await db.Records.AnyAsync(r => r.Id == recordId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<ReviewDetails>>.NotFound(RecordMissingMessage);
        }

        var reviews = await db.Reviews.AsNoTracking().Where(r => r.RecordId == recordId).ToListAsync(cancellationToken);
        return OperationResult<IReadOnlyList<ReviewDetails>>.Ok(reviews.OrderByDescending(r => r.ReviewedAt).Select(ToDetails).ToList());
    }

    public async Task<OperationResult<AddedReview>> AddAsync(Guid recordId, string? note, CancellationToken cancellationToken = default)
    {
        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmed?.Length > ColumnLengths.Note)
        {
            return OperationResult<AddedReview>.Invalid("note", $"Use at most {ColumnLengths.Note} characters.");
        }

        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var record = await db.Records.SingleOrDefaultAsync(r => r.Id == recordId, cancellationToken);
            if (record is null)
            {
                return OperationResult<AddedReview>.NotFound(RecordMissingMessage);
            }

            if (record.IsArchived)
            {
                return OperationResult<AddedReview>.Conflict("This record is archived. Restore it before reviewing it.");
            }

            record.LastReviewedAt = now;
            record.LastReviewedBy = by;
            record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
            var review = new ReviewEntity { RecordId = recordId, ReviewedAt = now, ReviewedBy = by, Note = trimmed };
            db.Reviews.Add(review);
            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return OperationResult<AddedReview>.Ok(new AddedReview(ToDetails(review), now, record.NextReviewDue));
            }
        }

        return OperationResult<AddedReview>.Conflict("Someone else is saving this record right now. Try again.");
    }

    private static ReviewDetails ToDetails(ReviewEntity r) => new(r.Id, r.RecordId, r.ReviewedAt, r.ReviewedBy, r.Note);
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 219, Skipped: 0, Total: 219`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Reviews/ReviewService.cs tests/Vitals.Data.Tests/Reviews/ReviewServiceTests.cs
git commit -m "feat(data): reviews update review dates without touching the stamp

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 14: `LinkService`

`RecordLinks` (spec 4.5) are shown on both records: the From record reads the link type's label ("Depends on"), the To record its inverse label ("Required by", Phase 2a "`LinkService` uses `LookupValue.InverseLabel`").
- **Create** (the record in the URL is the From side; the caller chooses the direction):
  - The From record must exist (NotFound).
  - The target must exist and differ from the From record (Invalid at `toRecordId`).
  - An active record may link to an archived one (Harbor HR "replaced by" a retired system) or the other way round; only a link between two archived records is refused (Conflict).
  - The link type must be an active LinkType code (Invalid at `linkTypeCode`) and is stored in the lookup's spelling.
  - The note is optional, at most 4,000 characters.
  - A duplicate (From, To, type, ignoring case) is Conflict, checked first. The unique index from `Initial` is the safety net: if a rival's identical link wins the race, the unique violation is turned into the same Conflict after re-reading. The same direction with another type, or the reverse direction, is a different link.
- **Delete** is refused only while both records are archived. A rival delete counts as done.
- **List** returns both directions: outgoing first, then by label and by the other record's name. Each entry carries the other record's kind and archived flag, so the UI can grey out archived ones.

**Files:**
- Create: `src/Vitals.Data/Links/LinkService.cs` (`LinkInput`, `LinkDirection`, `RecordLinkView`, `LinkService`)
- Test: `tests/Vitals.Data.Tests/Links/LinkServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Links/LinkServiceTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Links;

public sealed class LinkServiceTests : RecordTestBase
{
    private async Task<OperationResult<RecordLinkView>> LinkAsync(Guid fromId, Guid toId, string? linkType = "depends-on", string? note = null)
    {
        await using var db = Database.CreateContext();
        return await new LinkService(db).CreateAsync(fromId, new LinkInput(toId, linkType, note));
    }

    private async Task<IReadOnlyList<RecordLinkView>> ListAsync(Guid recordId)
    {
        await using var db = Database.CreateContext();
        var result = await new LinkService(db).ListForRecordAsync(recordId);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    [Fact]
    public async Task A_link_shows_on_both_records_with_the_label_for_each_side()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));

        var created = await LinkAsync(harbor.Id, erp.Id, " DEPENDS-ON ", " Payroll totals. ");

        Assert.True(created.IsOk, Describe(created));
        Assert.Equal(
            (LinkDirection.Outgoing, erp.Id, "Riverton ERP", "depends-on", "Depends on", "Payroll totals."),
            (created.Value.Direction, created.Value.OtherRecordId, created.Value.OtherRecordName, created.Value.LinkTypeCode, created.Value.Label, created.Value.Note));
        Assert.Equal((LinkDirection.Outgoing, "Riverton ERP", "Depends on"), Single(await ListAsync(harbor.Id)));
        Assert.Equal((LinkDirection.Incoming, "Harbor HR", "Required by"), Single(await ListAsync(erp.Id)));

        await using var db = Database.CreateContext();
        Assert.Equal("depends-on", (await db.RecordLinks.SingleAsync()).LinkTypeCode);
        var edit = await Records(db).UpdateAsync(harbor.Id, Edit(harbor));
        Assert.True(edit.IsOk, "a link never changes the record's stamp");

        static (LinkDirection, string, string) Single(IReadOnlyList<RecordLinkView> links)
        {
            var link = Assert.Single(links);
            return (link.Direction, link.OtherRecordName, link.Label);
        }
    }

    [Fact]
    public async Task Links_are_listed_outgoing_first_then_by_label()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var directory = await CreateSystemAsync(SystemInput("Active Directory"));
        var peopleTrack = await CreateSystemAsync(SystemInput("PeopleTrack"));
        await LinkAsync(harbor.Id, peopleTrack.Id, "replaced-by");
        await LinkAsync(directory.Id, harbor.Id, "integrates-with");
        await LinkAsync(harbor.Id, erp.Id);

        var links = await ListAsync(harbor.Id);

        Assert.Equal(
            [
                (LinkDirection.Outgoing, "Depends on", "Riverton ERP"),
                (LinkDirection.Outgoing, "Replaced by", "PeopleTrack"),
                (LinkDirection.Incoming, "Integrates with", "Active Directory"),
            ],
            links.Select(l => (l.Direction, l.Label, l.OtherRecordName)));
    }

    [Fact]
    public async Task A_record_cannot_link_to_itself_or_to_a_missing_record()
    {
        var harbor = await CreateSystemAsync();

        var self = await LinkAsync(harbor.Id, harbor.Id);
        var missing = await LinkAsync(harbor.Id, Guid.NewGuid());
        var fromMissing = await LinkAsync(Guid.NewGuid(), harbor.Id);

        Assert.Equal(new FieldError("toRecordId", "A record can't link to itself."), Assert.Single(self.Errors));
        Assert.Equal(new FieldError("toRecordId", "Choose a system or component."), Assert.Single(missing.Errors));
        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (fromMissing.Status, fromMissing.Message));
    }

    [Fact]
    public async Task The_link_type_must_be_an_active_link_type_and_the_note_fit()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await using (var db = Database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "replaced-by")).IsActive = false;
            await db.SaveChangesAsync();
        }

        var blank = await LinkAsync(harbor.Id, erp.Id, " ");
        var unknown = await LinkAsync(harbor.Id, erp.Id, "blocks");
        var inactive = await LinkAsync(harbor.Id, erp.Id, "replaced-by", new string('n', 4001));

        Assert.Equal(new FieldError("linkTypeCode", "Choose a link type."), Assert.Single(blank.Errors));
        Assert.Equal(new FieldError("linkTypeCode", "blocks is not a link type."), Assert.Single(unknown.Errors));
        Assert.Equal(
            [
                new FieldError("linkTypeCode", "Replaced by is no longer offered. Choose another link type."),
                new FieldError("note", "Use at most 4000 characters."),
            ],
            inactive.Errors);
    }

    [Fact]
    public async Task A_duplicate_link_is_a_conflict_but_another_type_or_the_other_direction_is_fine()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await LinkAsync(harbor.Id, erp.Id);

        var duplicate = await LinkAsync(harbor.Id, erp.Id, "Depends-On");
        var otherType = await LinkAsync(harbor.Id, erp.Id, "integrates-with");
        var otherDirection = await LinkAsync(erp.Id, harbor.Id);

        Assert.Equal((OperationStatus.Conflict, "Harbor HR is already linked to Riverton ERP as \"Depends on\"."), (duplicate.Status, duplicate.Message));
        Assert.True(otherType.IsOk);
        Assert.True(otherDirection.IsOk);
    }

    [Fact]
    public async Task A_duplicate_saved_by_a_rival_at_the_same_moment_is_a_conflict()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var rival = new BeforeFirstSave(async () => Assert.True((await LinkAsync(harbor.Id, erp.Id)).IsOk));

        await using (var db = Database.CreateContext(rival))
        {
            var result = await new LinkService(db).CreateAsync(harbor.Id, new LinkInput(erp.Id, "depends-on"));

            Assert.Equal(OperationStatus.Conflict, result.Status);
        }

        Assert.Single(await ListAsync(harbor.Id));
    }

    [Fact]
    public async Task Deleting_a_link_removes_it_from_both_records()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var link = (await LinkAsync(harbor.Id, erp.Id)).Value!;

        await using (var db = Database.CreateContext())
        {
            Assert.Equal(link.Id, (await new LinkService(db).DeleteAsync(link.Id)).Value);
            Assert.Equal(OperationStatus.NotFound, (await new LinkService(db).DeleteAsync(link.Id)).Status);
        }

        Assert.Empty(await ListAsync(harbor.Id));
        Assert.Empty(await ListAsync(erp.Id));
    }

    [Fact]
    public async Task An_active_record_may_link_to_and_unlink_from_an_archived_one()
    {
        var harbor = await CreateSystemAsync();
        var peopleTrack = await CreateSystemAsync(SystemInput("PeopleTrack"));
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(peopleTrack.Id)).IsOk);
            Assert.True((await Records(db).ArchiveAsync(permit.Id)).IsOk);
        }

        var toArchived = await LinkAsync(harbor.Id, peopleTrack.Id, "replaced-by");
        var fromArchived = await LinkAsync(permit.Id, harbor.Id);
        OperationResult<Guid> unlink;
        await using (var db = Database.CreateContext())
        {
            unlink = await new LinkService(db).DeleteAsync(fromArchived.Value!.Id);
        }

        Assert.True(toArchived.IsOk, Describe(toArchived));
        Assert.True(unlink.IsOk, Describe(unlink));
        var link = Assert.Single(await ListAsync(harbor.Id));
        Assert.Equal(("PeopleTrack", true, "Replaced by"), (link.OtherRecordName, link.OtherRecordIsArchived, link.Label));
    }

    [Fact]
    public async Task Links_between_two_archived_records_cannot_change_but_are_still_listed()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var directory = await CreateSystemAsync(SystemInput("Active Directory"));
        var link = (await LinkAsync(harbor.Id, erp.Id)).Value!;
        await using (var db = Database.CreateContext())
        {
            foreach (var id in new[] { harbor.Id, erp.Id, directory.Id })
            {
                Assert.True((await Records(db).ArchiveAsync(id)).IsOk);
            }
        }

        var add = await LinkAsync(harbor.Id, directory.Id);
        OperationResult<Guid> delete;
        await using (var db = Database.CreateContext())
        {
            delete = await new LinkService(db).DeleteAsync(link.Id);
        }

        Assert.Equal((OperationStatus.Conflict, "Both records are archived. Restore one of them before changing their links."), (add.Status, add.Message));
        Assert.Equal(OperationStatus.Conflict, delete.Status);
        var fromErp = Assert.Single(await ListAsync(erp.Id));
        Assert.Equal(("Harbor HR", true, RecordKind.System), (fromErp.OtherRecordName, fromErp.OtherRecordIsArchived, fromErp.OtherRecordKind));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~LinkServiceTests"`
Expected: `error CS0234: The type or namespace name 'Links' does not exist in the namespace 'Vitals.Data'` (the build fails).

- [ ] **Step 3: Add the service**

`src/Vitals.Data/Links/LinkService.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Records;

namespace Vitals.Data.Links;

/// <summary>A new link from the record in the URL to <paramref name="ToRecordId"/>.</summary>
public sealed record LinkInput(Guid ToRecordId, string? LinkTypeCode, string? Note = null);

public enum LinkDirection
{
    /// <summary>This record is the link's From side; the label is the link type's label ("Depends on").</summary>
    Outgoing,

    /// <summary>This record is the link's To side; the label is the inverse label ("Required by").</summary>
    Incoming,
}

/// <summary>A link as one of its two records sees it.</summary>
public sealed record RecordLinkView(
    Guid Id,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    string LinkTypeCode,
    string Label,
    string? Note);

/// <summary>
/// Relationships between records (spec 4.5), shown on both records. A link joins two different existing records, at
/// most once per link type and direction. New links need an active LinkType code, stored in the lookup's spelling.
/// Links are their own rows, so they never touch a record's stamp. An active record may link to or unlink from an
/// archived one (Harbor HR "replaced by" a retired system); only links between two archived records cannot change.
/// The caller chooses the direction: the record in the URL is the link's From side.
/// </summary>
public sealed class LinkService(VitalsDbContext db)
{
    private const string RecordMissingMessage = "This system or component does not exist.";
    private const string BothArchivedMessage = "Both records are archived. Restore one of them before changing their links.";

    /// <summary>Every link of a record, in both directions: outgoing first, then by label and by the other record's name.</summary>
    public async Task<OperationResult<IReadOnlyList<RecordLinkView>>> ListForRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (await RecordAsync(recordId, cancellationToken) is null)
        {
            return OperationResult<IReadOnlyList<RecordLinkView>>.NotFound(RecordMissingMessage);
        }

        var links = await db.RecordLinks
            .AsNoTracking()
            .Where(l => l.FromRecordId == recordId || l.ToRecordId == recordId)
            .ToListAsync(cancellationToken);
        var otherIds = links.Select(l => l.FromRecordId == recordId ? l.ToRecordId : l.FromRecordId).Distinct().ToList();
        var others = await Project(db.Records.Where(r => otherIds.Contains(r.Id))).ToDictionaryAsync(r => r.Id, cancellationToken);
        var types = await LinkTypesAsync(cancellationToken);

        return OperationResult<IReadOnlyList<RecordLinkView>>.Ok(links
            .Select(l => l.FromRecordId == recordId
                ? View(l, LinkDirection.Outgoing, others[l.ToRecordId], types)
                : View(l, LinkDirection.Incoming, others[l.FromRecordId], types))
            .OrderBy(v => v.Direction)
            .ThenBy(v => v.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(v => v.OtherRecordName, StringComparer.OrdinalIgnoreCase)
            .ToList());
    }

    public async Task<OperationResult<RecordLinkView>> CreateAsync(Guid fromRecordId, LinkInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var from = await RecordAsync(fromRecordId, cancellationToken);
        if (from is null)
        {
            return OperationResult<RecordLinkView>.NotFound(RecordMissingMessage);
        }

        var errors = new List<FieldError>();
        RecordInfo? to = null;
        if (input.ToRecordId == fromRecordId)
        {
            errors.Add(new FieldError("toRecordId", "A record can't link to itself."));
        }
        else if ((to = await RecordAsync(input.ToRecordId, cancellationToken)) is null)
        {
            errors.Add(new FieldError("toRecordId", "Choose a system or component."));
        }

        var types = await LinkTypesAsync(cancellationToken);
        var code = input.LinkTypeCode?.Trim();
        LookupValueEntity? type = null;
        if (string.IsNullOrEmpty(code))
        {
            errors.Add(new FieldError("linkTypeCode", "Choose a link type."));
        }
        else if (!types.TryGetValue(code, out type))
        {
            errors.Add(new FieldError("linkTypeCode", $"{code} is not a link type."));
        }
        else if (!type.IsActive)
        {
            errors.Add(new FieldError("linkTypeCode", $"{type.Label} is no longer offered. Choose another link type."));
        }

        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (note?.Length > ColumnLengths.Note)
        {
            errors.Add(new FieldError("note", $"Use at most {ColumnLengths.Note} characters."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<RecordLinkView>.Invalid(errors);
        }

        if (from.IsArchived && to!.IsArchived)
        {
            return OperationResult<RecordLinkView>.Conflict(BothArchivedMessage);
        }

        if (await ExistsAsync(from.Id, to!.Id, type!.Code, cancellationToken))
        {
            return OperationResult<RecordLinkView>.Conflict(DuplicateMessage(from, to, type));
        }

        var link = new RecordLinkEntity { FromRecordId = from.Id, ToRecordId = to.Id, LinkTypeCode = type.Code, Note = note };
        db.RecordLinks.Add(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique index on (From, To, LinkType) is the safety net for two saves of the same link at once.
            db.ChangeTracker.Clear();
            if (await ExistsAsync(from.Id, to.Id, type.Code, cancellationToken))
            {
                return OperationResult<RecordLinkView>.Conflict(DuplicateMessage(from, to, type));
            }

            throw;
        }

        return OperationResult<RecordLinkView>.Ok(View(link, LinkDirection.Outgoing, to, types));
    }

    public async Task<OperationResult<Guid>> DeleteAsync(Guid linkId, CancellationToken cancellationToken = default)
    {
        var link = await db.RecordLinks.SingleOrDefaultAsync(l => l.Id == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult<Guid>.NotFound("This link does not exist.");
        }

        if (await db.Records.CountAsync(r => (r.Id == link.FromRecordId || r.Id == link.ToRecordId) && r.IsArchived, cancellationToken) == 2)
        {
            return OperationResult<Guid>.Conflict(BothArchivedMessage);
        }

        db.RecordLinks.Remove(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else deleted it first: the link is gone either way.
            db.ChangeTracker.Clear();
        }

        return OperationResult<Guid>.Ok(linkId);
    }

    /// <summary>Compared in memory, ignoring case: SQLite and SQL Server compare strings with different case rules.</summary>
    private async Task<bool> ExistsAsync(Guid fromId, Guid toId, string code, CancellationToken cancellationToken)
    {
        var codes = await db.RecordLinks
            .AsNoTracking()
            .Where(l => l.FromRecordId == fromId && l.ToRecordId == toId)
            .Select(l => l.LinkTypeCode)
            .ToListAsync(cancellationToken);
        return codes.Contains(code, StringComparer.OrdinalIgnoreCase);
    }

    private static string DuplicateMessage(RecordInfo from, RecordInfo to, LookupValueEntity type) =>
        $"{from.Name} is already linked to {to.Name} as \"{type.Label}\".";

    private async Task<Dictionary<string, LookupValueEntity>> LinkTypesAsync(CancellationToken cancellationToken) =>
        await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.LinkType)
            .ToDictionaryAsync(l => l.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

    /// <summary>Outgoing links read with the label, incoming ones with the inverse label (the code if the type is gone).</summary>
    private static RecordLinkView View(RecordLinkEntity link, LinkDirection direction, RecordInfo other, Dictionary<string, LookupValueEntity> types)
    {
        var type = types.GetValueOrDefault(link.LinkTypeCode);
        var label = direction == LinkDirection.Outgoing ? type?.Label : type?.InverseLabel ?? type?.Label;
        return new RecordLinkView(link.Id, direction, other.Id, other.Name, other.Kind, other.IsArchived, link.LinkTypeCode, label ?? link.LinkTypeCode, link.Note);
    }

    private sealed record RecordInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived);

    /// <summary>Filter before projecting: EF cannot translate a filter on the constructed record.</summary>
    private static IQueryable<RecordInfo> Project(IQueryable<RecordEntity> records) =>
        records
            .AsNoTracking()
            .Select(r => new RecordInfo(r.Id, r.Name, r is SystemRecord ? RecordKind.System : RecordKind.Component, r.IsArchived));

    private Task<RecordInfo?> RecordAsync(Guid id, CancellationToken cancellationToken) =>
        Project(db.Records.Where(r => r.Id == id)).SingleOrDefaultAsync(cancellationToken);
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 228, Skipped: 0, Total: 228`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Links/LinkService.cs tests/Vitals.Data.Tests/Links/LinkServiceTests.cs
git commit -m "feat(data): record links shown on both records with inverse labels

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 15: Register the record services

`RecordService`, `KnowledgeEntryService`, `ReviewService` and `LinkService` are scoped, like the Phase 2a services, so the services of one request share one `DbContext`. `ReviewScheduleService` and logging were registered in Task 4.

**Files:**
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing test**

Replace `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs` with:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Wiring;

public class DomainServiceRegistrationTests
{
    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .Build();
        return new ServiceCollection()
            .AddVitalsData(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void Domain_services_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.NotNull(first.ServiceProvider.GetRequiredService<LookupService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<SettingsService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewScheduleService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<TemplateService>(), first.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<TemplateService>(), second.ServiceProvider.GetRequiredService<TemplateService>());
    }

    [Fact]
    public void Record_services_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.NotNull(first.ServiceProvider.GetRequiredService<KnowledgeEntryService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<LinkService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<RecordService>(), first.ServiceProvider.GetRequiredService<RecordService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~DomainServiceRegistrationTests"`
Expected: `Failed: 1, Passed: 1, Skipped: 0, Total: 2` with `System.InvalidOperationException : No service for type 'Vitals.Data.Knowledge.KnowledgeEntryService' has been registered.`

- [ ] **Step 3: Register the services**

Replace `src/Vitals.Data/ServiceCollectionExtensions.cs` with:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;

namespace Vitals.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
    /// Domain services are scoped, so the services of one request share one DbContext. Logging is added if the host has
    /// not added it (the review recompute logs what it could not update).
    /// </summary>
    public static IServiceCollection AddVitalsData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VitalsDbContext>(options => VitalsDbOptions.Configure(
            options,
            VitalsDbOptions.ReadProvider(configuration),
            VitalsDbOptions.ReadConnectionString(configuration)));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
        services.TryAddSingleton<TemplateDefinitionValidator>();
        services.TryAddSingleton<DocumentProcessor>();
        services.TryAddSingleton<RecordProjector>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.AddLogging();

        services.TryAddScoped<ReviewScheduleService>();
        services.TryAddScoped<LookupService>();
        services.TryAddScoped<SettingsService>();
        services.TryAddScoped<TemplateService>();
        services.TryAddScoped<RecordService>();
        services.TryAddScoped<KnowledgeEntryService>();
        services.TryAddScoped<ReviewService>();
        services.TryAddScoped<LinkService>();
        return services;
    }
}
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 229, Skipped: 0, Total: 229`

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): register the record, knowledge-entry, review and link services

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 16: README and final verification

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Describe the new services in the layout table**

In `README.md`, replace:

```markdown
| `src/Vitals.Data` | EF Core DbContext, entities and domain services (templates, lookups, settings).
```

with:

```markdown
| `src/Vitals.Data` | EF Core DbContext, entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings).
```

- [ ] **Step 2: Run everything from clean**

```bash
dotnet clean Vitals.slnx
```

Run: `dotnet build Vitals.slnx`
Expected: `Build succeeded.`, `0 Warning(s)` and `0 Error(s)`

Run: `dotnet test Vitals.slnx`
Expected: `Passed: 420, Skipped: 0, Total: 420`, `Passed: 229, Skipped: 0, Total: 229` and `Passed: 10, Skipped: 0, Total: 10` for `Vitals.Core.Tests` (unchanged), `Vitals.Data.Tests` (117 at the end of Phase 2a, plus 112) and `Vitals.Api.Tests` (unchanged).

No database files are left behind, in the repo or in the temp folder:

Run: `find . -name '*.db' -not -path './.git/*' | wc -l | tr -d ' ' && ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected: `0 0` (two zeros).

- [ ] **Step 3: Commit**

```bash
git add README.md
git commit -m "docs: README lists the record services

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 2b exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 420 Core, 229 Data and 10 Api tests.
- Each provider has a new migration `ArchiveBatch` (one nullable column, `Records.ArchiveBatchId`) made with the local `dotnet-ef`. `Initial` is unchanged, and neither provider has pending model changes.
- **`RecordService`:**
  - creates, updates, reads, lists, archives, restores, moves and upgrades systems and components through one pipeline
  - checks template kind (and archived state on create), columns, active lookup codes stored in the lookup's spelling, placement and depth, and sibling names (ignoring case)
  - runs `DocumentProcessor` with `DbFieldValidationContext`, and rewrites environments and link types inside documents to the lookup's spelling
  - computes `NextReviewDue`, and rebuilds `ExpiryWatches` and `FieldIndex` in the record's own transaction
  - follows the editor-owned and server-owned stamp rules
  - a save without a placement never moves a component
  - restore brings back exactly the components archived in the same action
  - its read model has the effective layout, `missingRequired`, the components below the record, both knowledge-entry counts and the system rollup of watched dates
- `OperationResult<T>.CurrentStamp` carries the current stamp on every stale-save Conflict.
- `KnowledgeEntryService` numbers entries from the `KnowledgeEntry` counter in one transaction (one retry on a number clash, catching up a counter that is behind) and creates the counter row when it is missing. Parallel creates on a real second connection get distinct, consecutive numbers.
- `ReviewService` records reviews without touching the stamp and retries once after a collision.
- `LinkService` creates, deletes and lists links in both directions with inverse labels. Only links between two archived records are frozen.
- `ReviewScheduleService` recomputes review dates:
  - when a system's class changes (from `RecordService`)
  - when a class's cycle or the default cycle changes (from `LookupService` and `SettingsService`)
  - one system at a time, loading the cycles once per run and saving entities normally
  - never throwing, and logging the systems it skipped
- `AddVitalsData` adds logging and registers all five new services (scoped). `src/Vitals.Api` is unchanged.

## Next: Phase 3 (API and local authentication)

Phase 3 should know the following.

**Results map to HTTP as planned (`OperationResult<T>`):**
- Ok is 200, or 201 with a `Location` header for creates.
- Invalid is 400 `ValidationProblemDetails`, with `errors` keyed by `FieldError.Path` as returned. Record paths are `name`, `typeCode`, `classCode`, `ownerEmail`, `aliases[i]`, `templateId`, `parentComponentId` and the `DocumentProcessor` paths (`values.environments[<id>].ips[1]`, `extraFields[0].key`). Knowledge-entry paths are `title`, `solution`, `tags[i]`. Link paths are `toRecordId`, `linkTypeCode`, `note`.
- NotFound is 404, and Conflict is 409 `ProblemDetails` with `Message` as `detail`. When `CurrentStamp` is set (a stale save), use the title "Someone else changed this record" (spec 5) and add the extension `currentConcurrencyStamp`.

**Routes to services:**

| Route | Service call |
|---|---|
| `GET systems` | `RecordService.ListSystemsAsync(new SystemListQuery(page, pageSize, type, class, owner, template, archived))`; the client takes the page size from its preferences, at most `RecordService.MaxPageSize` |
| `GET systems/{id}`, `PUT systems/{id}`, `DELETE systems/{id}` | `GetAsync(id, RecordKind.System)`, `UpdateAsync(id, input, RecordKind.System)`, `ArchiveAsync(id, RecordKind.System)` |
| `POST systems` | `CreateSystemAsync(input)` |
| `GET systems/{id}/components` | `ListComponentsAsync(id, includeArchived)` |
| `POST systems/{id}/components` | `CreateComponentAsync(id, input)` |
| `GET/PUT/DELETE components/{id}` | the same calls with `RecordKind.Component` |
| `POST components/{id}/move` (new; the spec has no move route) | `MoveAsync(id, body.parentComponentId, body.sortOrder, body.concurrencyStamp)` |
| `POST records/{id}/restore` | `RestoreAsync(id)` |
| `POST records/{id}/upgrade-template` | `UpgradeTemplateAsync(id, body.concurrencyStamp)`; returns 200 with the record and `errors` (spec 11: never a 400 for carried values) |
| `GET/POST records/{id}/knowledge-entries` | `KnowledgeEntryService.ListForRecordAsync(id, includeComponents)`, `CreateAsync(id, input)` |
| `GET/PUT/DELETE knowledge-entries/{id}` | `GetAsync`, `UpdateAsync` (body carries `concurrencyStamp`), `DeleteAsync` |
| `GET/POST records/{id}/reviews` | `ReviewService.ListAsync(id)`, `AddAsync(id, note)` |
| `GET/POST records/{id}/links`, `DELETE links/{id}` | `LinkService.ListForRecordAsync(id)`, `CreateAsync(id, new LinkInput(...))`, `DeleteAsync(id)`. The caller chooses the direction: the record in the URL is the From side, so "PeopleTrack replaces Harbor HR" is posted on Harbor HR as `replaced-by` |

**Read model DTO (from `RecordDetails`):**
- the record columns
- `layout`: `Layout.Sections`, each with its section, `source` (`template` or `record`) and fields (definition plus `source`)
- `values`: `Document.Values`, plus `extraSections` and `extraFields`
- `pinnedFields`: the layout's fields with `Pinned`, derived by Phase 3
- `missingRequired`, `components` (tree), `knowledgeEntryCount`, `knowledgeEntryCountWithComponents`, `expiring`, `concurrencyStamp`, `templateName`, `templateCurrentVersion` and, for components, `systemId` and `systemName`
- Phase 4 adds `hasStoredValue` to secret values.

**Write model DTO (to `RecordInput`):**
- The columns, plus `values`, `extraSections` and `extraFields` assembled into a `RecordDocument`, plus `concurrencyStamp`.
- `templateId` only on `POST`.
- An optional `placement` (`parentComponentId`, `sortOrder`) for components. Omitted means "leave it where it is", so forms without the tree never move anything.

**Wiring:**
- Register the HTTP `ICurrentUser` before `AddVitalsData`.
- The Testing environment needs the shared-cache in-memory database described in Phase 2a.
- The review-date recompute logs a warning, with system ids, when it skips systems. Make sure the host's logging keeps `Vitals.Data.Reviews` warnings.
- If `EnableRetryOnFailure` is ever turned on for SQL Server, the knowledge-entry numbering transaction must run inside `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`: EF refuses user-started transactions under a retrying strategy.
- Request size limits: rich text in records and knowledge entries is capped at 200,000 characters, so set Kestrel and form limits accordingly (design log, "Rich text is parsed under a time budget").

**Notes for later phases:**
- **Phase 4:**
  - Re-key `SecretValues` in `RecordService.UpgradeTemplateAsync` (the marked hook, using `UpgradeResult.RenamedKeys`).
  - Delete the `SecretValues` rows of secrets that disappear from a document in `StoreDocumentAsync` (spec 4.4).
  - Write the explicit audit events (`Review`, `Archive`, `Restore`, `UpgradeTemplate`) in `ReviewService.AddAsync`, `ArchiveAsync`, `RestoreAsync` and `UpgradeTemplateAsync`.
  - The secret endpoints must refuse archived records. So must attachment upload and delete. Neither may touch `Records.UpdatedAt` or `ArchiveBatchId`.
- **Phase 5:**
  - Seed sample records through `RecordService` (acting as `SystemUser`), so projections, lookup spelling and review dates are right.
  - The sample knowledge entries have fixed numbers, dates and authors, so insert them directly, then set the `KnowledgeEntry` counter to the highest seeded number (spec 7).
  - **Backdated sample reviews** (Permit Portal's stale review) are inserted directly too. Also set the record's `LastReviewedAt` and `LastReviewedBy` to match the newest inserted review, then call `ReviewScheduleService.RecomputeSystemAsync`. The recompute reads only the record's own `LastReviewedAt` (or `CreatedAt`), never the `Reviews` table.
  - **Recompute after a committed save:** when the API passes `HttpContext.RequestAborted` to `UpdateAsync`, `LookupService` or `SettingsService`, the follow-up recompute must run with `CancellationToken.None`, or log when it is cancelled. A client that disconnects must not stop it partway without a trace. The nightly backstop repairs any leftovers.
- **Sub-project 5 (dashboard and reminders):**
  - The nightly reminder job also runs `ReviewScheduleService.RecomputeAllAsync` as a backstop for systems an earlier recompute skipped.
  - The "incomplete" list flags systems without an owner (decision 6), since reminders go to `OwnerEmail`.

## Status at merge (recorded after execution)

- **Final counts:** Core 420, Data 262 or more, Api 10, with 0 warnings. The plan's 229 rose with the review fixes in `cb65b90`, `04fddee`, `d984068` and the final fix.
- **What changed after review:**
  - The parallel numbering test really runs in parallel (`Task.Run`).
  - Recomputes after a committed save are never cancelled. They detach each saved batch, use fresh rows after a class change (`ChangeTracker.Clear`), and log an Information line when a run completes.
  - Class and link-type lookups survive codes that differ only by case.
  - Paging can't overflow. The component tree shows orphaned components at the top level.
  - An upgrade with structural errors is Invalid and saves nothing.
  - An update with no document is Invalid.
  - Placement errors on a save are reported under `placement.`.

### Corrections to the Phase 3 notes
- **Error paths:**
  - On a save, placement errors are `placement.parentComponentId`. `MoveAsync` reports `parentComponentId`.
  - Also expect `shortDescription`, `ownerName`, `document` (update with no document), `page`/`pageSize`, and the review's `note`.
- **409 titles:** use the service's `Message` as the ProblemDetails title. Knowledge-entry conflicts carry `CurrentStamp` too, so a single "Someone else changed this record" title would be wrong.
- **Required fields:** the DTOs must make `concurrencyStamp` (and `document` on PUT) required. A missing stamp otherwise binds to `Guid.Empty` and becomes a 409 instead of a 400.
- **Reviews and links have no get-by-id route.** Return 201 with the body and no meaningful `Location`, or 200.
- **Archived systems:** the UI shows them through the read model (`GetAsync`). `ListComponentsAsync(includeArchived: false)` returns nothing for an archived system.
- **Recompute after a committed save:** already handled inside the services. Phase 3 has nothing to do here.
