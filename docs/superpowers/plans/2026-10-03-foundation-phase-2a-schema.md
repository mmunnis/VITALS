# VITALS Foundation, Phase 2a: Database schema, migrations, lookups, settings and templates. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a tested persistence library, `Vitals.Data`. It holds:
- the EF Core model for every Foundation table except Identity, `UserPreferences`, `SecretValues` and `AuditEvents`
- an `Initial` migration for SQLite and for SQL Server
- provider selection by configuration
- the lookup, settings and template services
- the database snapshot that `DocumentProcessor` validates against

This phase also makes two small Core changes:
- It fixes a Phase 1 carry-forward bug: a stored record-only list or table whose item or column type is unknown blocks saving.
- `recordLink` values now report their link type as an index term, so a LinkType code used inside a document counts as in use.

**Architecture:** `Vitals.Data` references `Vitals.Core` and both EF Core providers.
- **Migrations:** each provider's migrations live in their own assembly (`Vitals.Data.Sqlite`, `Vitals.Data.SqlServer`). That assembly has an `IDesignTimeDbContextFactory`, so `dotnet ef` never runs the API.
- **Services:** domain services take the `DbContext`, a `TimeProvider` and an `ICurrentUser`. They return `OperationResult<T>` (Ok, Invalid, NotFound or Conflict) instead of throwing for expected outcomes.
- **Portable storage:**
  - JSON is stored as text and never queried in the database.
  - Timestamps are UTC `DateTime`, marked UTC on read. Calendar dates are `DateOnly`.
  - Enums are stored as strings.
  - Strings whose case rules matter (names, lookup codes) are compared in memory with `OrdinalIgnoreCase`, because SQLite and SQL Server collations differ.
- **API untouched:** `src/Vitals.Api` does not change in this phase (API wiring is Phase 3).

**Tech Stack:**
- .NET 10 (SDK 10.0.401 at `~/.dotnet`)
- EF Core 10.0.12 (`Microsoft.EntityFrameworkCore`, `.Relational`, `.Sqlite`, `.SqlServer`, `.Design`)
- `dotnet-ef` 10.0.12 as a local tool
- `Microsoft.Extensions.Configuration(.Abstractions)` 10.0.12
- `Microsoft.Extensions.TimeProvider.Testing` 10.10.0 (current stable on nuget.org)
- xUnit 2.9.3

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 3, 4.1, 4.2, 4.5, 4.6, 10 and 11. **Design log:** `docs/design-log.md`, section "Phase 2 (persistence)". **Previous plan:** `docs/superpowers/plans/2026-10-03-foundation-phase-1-core.md`. Its carry-forward notes are mapped to tasks below.

**SQL Server:** this Mac has no SQL Server. Here, the SQL Server migration is generated, compiled and checked against the model (`HasPendingModelChanges`) with a test that proves no connection is opened. It is applied to a real SQL Server for the first time on the Windows development machines. Nothing in this phase needs a running SQL Server.

**Out of scope:**
- Phase 2b (separate plan): `RecordService`, `KnowledgeEntryService`, `ReviewService`, `LinkService` and the review recompute service
- Phase 3: API changes, Identity and `UserPreferences`
- Phase 4: secrets and audit
- Phase 5: seeding (spec 7). Tests insert the reference data they need themselves.

---

## Phase 1 carry-forward notes handled here

| Note | Where |
|---|---|
| `IFieldValidationContext` is a preloaded snapshot; document whether code lookups ignore case | Task 10 (`DbFieldValidationContext`: codes ignore case) |
| `ExpiryWatches` has no unique key on (RecordId, FieldKey, ItemId) | Task 4 (configuration and a test) |
| Validate `ReviewCycleDays` (1–3650) and the default review cycle | Tasks 7 and 8 |
| `ReviewSchedule` expects UTC timestamps | Task 4 (UTC converter: every `DateTime` reads back as UTC) |
| Truncate `ExpiryWatches.Name` | Task 4 (`ExpiryWatchEntity.Create` truncates to 500) |
| Record-only list or table with an unknown item or column type blocks saving after a downgrade | Task 1 |
| Raise the 500-character limit for `url` and `contact.directoryUrl` | Not changed. Raising it later is safe, and the indexed columns don't hold URLs. |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

**Users and naming**
1. `ICurrentUser.UserId` is a `Guid?`, in step with Guid v7 ids for Identity users in Phase 3. It is null for `SystemUser`, whose display name is "System".
2. Entity classes carry an `Entity` suffix (`TemplateEntity`, `LookupValueEntity`, …), except `RecordEntity`, `SystemRecord` and `ComponentRecord`. The suffix keeps them apart from Core types and read models.

**Records table**
3. The discriminator is a shadow string column, `Kind`, holding `System` or `Component`.
4. `SystemId`, `ParentComponentId` and `SortOrder` live on `ComponentRecord`. `ClassCode` lives on `SystemRecord`. `TypeCode` and `Owner*` live on the base.

**Keys and indexes**
5. Every foreign key is `Restrict`, with no cascades:
   - Records are soft-deleted.
   - SQL Server rejects multiple cascade paths, such as the two foreign keys `RecordLinks` has to `Records`.
6. `Records` has a composite foreign key to `TemplateVersions(TemplateId, Version)`, so a record always points at a real version.
7. `TemplateVersions` has the primary key (TemplateId, Version).
8. `Templates.CurrentVersion` is a concurrency token. A rival save of the same version becomes Conflict, not an exception.
9. `LookupValues` has a Guid key plus a unique index on (Category, Code) as a safety net.
10. `ExpiryWatches` and `FieldIndex` are also indexed on `SystemId`, for system rollups. `ExpiryWatches` is indexed on `ExpiresOn`.
11. `FieldIndex.Value` is truncated to 500 characters defensively; Core already caps these values at 500.
12. `RecordLinks` has no audit columns, because the spec lists none and the audit table (Phase 4) records who and when.
13. `RecordLinks` has a unique index on (FromRecordId, ToRecordId, LinkTypeCode), added to `Initial` now while it costs nothing. It is a safety net: Phase 2b's `LinkService` rejects duplicates first and returns Conflict.

**Column sizes**
14. Column lengths are in `ColumnLengths`:
    - names 200, short description 500
    - codes 100, labels 200
    - email 320, user names 200
    - template description 2,000, notes 4,000
    - knowledge-entry title 300
    - field keys 64, watch names and index values 500

**Lookups**
15. Category names in requests ignore case. An unknown category is NotFound.
16. Codes keep their stored spelling. Replacing a category matches codes ignoring case, so a code cannot be renamed; delete and re-add it while unused.
17. `ReviewCycleDays` is allowed only on `SystemClass` values; elsewhere it is Invalid.
18. "In use" counts archived records too, so restoring them can't break.
19. Environment use is read from `FieldIndex` terms of kind `Environment`. LinkType use is read from `RecordLinks.LinkTypeCode` and from `FieldIndex` terms of kind `LinkType`. The second covers `recordLink.linkType` values inside documents, which Core indexes from Task 2. Without it, deleting a link type a document uses would make every later save of that record a 400.

**Settings**
20. Only the typed settings exist: `DefaultReviewCycleDays` and `ExpiryReminderWindows`. Internal `Seed:` keys therefore can never be read or written.
21. At least one reminder window is required.
22. A stored value that can't be read, or breaks the rules, falls back to its default.
23. Updating replaces both settings.

**Templates**
24. Limits: name 200 characters, description 2,000 (a blank description becomes null).
25. `AppliesTo` must be a defined value.
26. An archived template cannot get a new version (Conflict). Archiving twice is fine. There is no restore.
27. Name uniqueness is checked by the service only, so two simultaneous creates could both succeed (accepted).
28. `SaveNewVersionAsync` takes only the definition. Renaming a template or editing its description is left to Phase 3, if `PUT templates/{id}` should carry them.
29. Definition errors keep the validator's root paths (`fields[0].type`). Phase 3 decides whether the API prefixes them.

**Validation snapshot**
30. Archived records count as existing.
31. A record that is not saved yet owns no attachments.
32. Only ids referenced by the document are loaded.

**Wiring and tooling**
33. `AddVitalsData` reads configuration when the first `DbContext` is created, not when it is called. A missing `Database:Provider` means Sqlite. A missing connection string throws `InvalidOperationException`.
34. Registration order, verified on EF Core 10 and pinned by tests in Task 5:
    - **Core services, `TimeProvider` and `ICurrentUser`** use `TryAdd`, so a registration made earlier wins. Phase 3 registers its `ICurrentUser` before calling `AddVitalsData`.
    - **The DbContext** behaves the other way. EF Core 10 applies every `AddDbContext` configuration in registration order, so the last one wins:
      - An `AddDbContext<VitalsDbContext>(o => o.UseSqlite(connection))` made after `AddVitalsData` replaces the connection and keeps the migrations assembly.
      - One made before `AddVitalsData` is overridden by it.
      - Configuring a different provider either way throws "Only a single database provider can be registered".
35. The tool manifest is `.config/dotnet-tools.json`. .NET 10's `dotnet new tool-manifest` writes to the repo root unless told `-o .config`.
36. New packages beyond the brief: `Microsoft.Extensions.Configuration.Abstractions` (for `AddVitalsData(IConfiguration)`) and `Microsoft.Extensions.Configuration` (tests only).

**Core**
37. `FieldDefinitionRules.Validate` gains an optional `validateSettings` parameter (Task 1). This is a public Core API addition.
38. `IndexTermKind` gains `LinkType` (Task 2). `RecordLinkFieldType.GetIndexTerms` emits the link type, lower-cased like every index term, when it is present. Lists of links inherit this. Enums are stored as strings, so the schema does not change.

**Acting user**
39. Every service writes the acting user's name through one internal helper, `UserStamp.Name(ICurrentUser)`. It trims the name and cuts it to `ColumnLengths.UserName` (200). A blank name becomes "Unknown user". SQLite would store an over-long name, but SQL Server rejects it.

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-2`.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- Run `dotnet-ef` as the local tool: `dotnet tool run dotnet-ef …` (after `dotnet tool restore`).
- Namespaces:
  - `Vitals.Data`: the context, provider options, DI registration, `OperationResult<T>` and `ICurrentUser`
  - `Vitals.Data.Entities`
  - `Vitals.Data.Configurations` (internal)
  - `Vitals.Data.Conversions`
  - `Vitals.Data.Lookups`
  - `Vitals.Data.Settings`
  - `Vitals.Data.Templates`
  - `Vitals.Data.Validation`
  - Migrations: `Vitals.Data.Sqlite.Migrations` and `Vitals.Data.SqlServer.Migrations`
  - Tests: `Vitals.Data.Tests.*`, mirroring the folders
- Database tests use `TestDatabase`: in-memory SQLite with a connection kept open for the test's lifetime. Each test opens one `DbContext` per unit of work, as the app will, and checks results through a fresh context.
- Tests control time with `FakeTimeProvider` and the acting user with `TestUser`.

## File map (created or changed in this phase)

```
Directory.Packages.props                                   + EF Core, configuration and TimeProvider.Testing versions
Vitals.slnx                                                + 4 projects
.config/dotnet-tools.json                                  dotnet-ef 10.0.12 (local tool)
README.md                                                  + database migrations, layout rows
src/Vitals.Core/Records/DocumentProcessor.cs               fix: stored record-only fields of a partly unknown type
src/Vitals.Core/Templates/FieldDefinitionRules.cs          + validateSettings parameter
src/Vitals.Core/Fields/Projections.cs                      + IndexTermKind.LinkType
src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs        + GetIndexTerms (link type)
src/Vitals.Data/Vitals.Data.csproj
src/Vitals.Data/OperationResult.cs                         OperationStatus, OperationResult<T>
src/Vitals.Data/CurrentUser.cs                             ICurrentUser, SystemUser
src/Vitals.Data/UserStamp.cs                               internal: the acting user's name, trimmed and cut to 200
src/Vitals.Data/VitalsDbContext.cs                         DbSets and global conventions
src/Vitals.Data/VitalsDbOptions.cs                         DatabaseProvider, provider + migrations assembly selection
src/Vitals.Data/ServiceCollectionExtensions.cs             AddVitalsData(IConfiguration)
src/Vitals.Data/Entities/ColumnLengths.cs
src/Vitals.Data/Entities/RecordEntity.cs                   RecordEntity, SystemRecord, ComponentRecord
src/Vitals.Data/Entities/TemplateEntity.cs                 TemplateAppliesTo, TemplateEntity, TemplateVersionEntity
src/Vitals.Data/Entities/RecordChildEntities.cs            KnowledgeEntry, Review, RecordLink, Attachment entities
src/Vitals.Data/Entities/ReferenceDataEntities.cs          LookupValue, AppSetting, Counter entities
src/Vitals.Data/Entities/ProjectionEntities.cs             ExpiryWatchEntity, FieldIndexEntity (+ Create factories)
src/Vitals.Data/Conversions/UtcDateTimeConverter.cs
src/Vitals.Data/Conversions/StringListConversion.cs        JSON-array converter + comparer for List<string>
src/Vitals.Data/Configurations/*.cs                        IEntityTypeConfiguration classes (5 files)
src/Vitals.Data/Lookups/LookupCategories.cs
src/Vitals.Data/Lookups/LookupService.cs                   LookupValue, LookupService
src/Vitals.Data/Settings/SettingsService.cs                AppSettingsValues, SettingsService
src/Vitals.Data/Templates/TemplateDefinitionJson.cs        internal JSON helper
src/Vitals.Data/Templates/TemplateService.cs               NewTemplate, TemplateSummary, TemplateDetails, TemplateVersionDetails, TemplateService
src/Vitals.Data/Validation/DbFieldValidationContext.cs
src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj, DesignTimeDbContextFactory.cs, Migrations/ (generated)
src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj, DesignTimeDbContextFactory.cs, Migrations/ (generated)
tests/Vitals.Core.Tests/Records/DocumentProcessorTests.cs  + 3 tests (5 cases)
tests/Vitals.Core.Tests/Fields/Types/ReferenceTypesTests.cs + 3 tests
tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj
tests/Vitals.Data.Tests/Support/TestDatabase.cs, TestData.cs, TestUser.cs
tests/Vitals.Data.Tests/{Services,Model,Wiring,Migrations,Lookups,Settings,Templates,Validation}/*Tests.cs
```

---

### Task 1: Core fix: stored record-only fields of a partly unknown type no longer block saving

After a downgrade, suppose a record-only `list` has an item type this build doesn't know, or a `table` has a column of such a type. `DocumentProcessor` then runs the type's settings check, which reports "Unknown field type". The record can't be saved, even though its value is carried forward correctly as read-only. The fix: when the stored record already had the field with the same type and the type does not fully understand the definition (`!type.Understands(def)`), skip the settings check. A new record-only field with an unknown item type is still rejected.

**Files:**
- Modify: `src/Vitals.Core/Templates/FieldDefinitionRules.cs`, `src/Vitals.Core/Records/DocumentProcessor.cs`
- Test: `tests/Vitals.Core.Tests/Records/DocumentProcessorTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Core.Tests/Records/DocumentProcessorTests.cs`, add these three tests directly above the test `A_list_with_a_known_item_type_still_takes_the_client_value`. They reuse `PartlyUnknownFields`, `ProcessorWithoutHolograms` and `Doc` from the same class:

```csharp
    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_stored_record_only_field_this_build_cannot_fully_understand_does_not_block_saving(string type, string settings, string stored)
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = type, Settings = F.Obj(settings) }];
        var previous = Doc($$"""{"legacy":{{stored}}}""", extra);

        var result = ProcessorWithoutHolograms().Process(Doc("{}", extra), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.True(result.IsValid);
        Assert.Equal(stored, result.Document.Values["legacy"]!.ToJsonString());
    }

    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_new_record_only_field_this_build_cannot_fully_understand_is_rejected(string type, string settings, string stored)
    {
        _ = stored;
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = type, Settings = F.Obj(settings) }];

        var result = ProcessorWithoutHolograms().Process(Doc("{}", extra), new TemplateDefinition(), FakeContext.Default);

        Assert.StartsWith("extraFields[0].settings", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void A_stored_record_only_field_this_build_understands_still_has_its_settings_checked()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "text", Settings = F.Obj("""{"bogus":1}""") }];
        var previous = Doc("""{"legacy":"kept"}""", extra);

        var result = ProcessorWithoutHolograms().Process(Doc("""{"legacy":"kept"}""", extra), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.Equal("extraFields[0].settings.bogus", Assert.Single(result.Errors).Path);
    }
```

- [ ] **Step 2: Run the tests to verify the new behaviour fails**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~DocumentProcessorTests"`
Expected: `Failed: 2, Passed: 41, Total: 43`. Both cases of `A_stored_record_only_field_this_build_cannot_fully_understand_does_not_block_saving` fail with `Assert.True() Failure`. The other new tests already pass: they pin behaviour that must not change.

- [ ] **Step 3: Add the `validateSettings` parameter**

Replace `src/Vitals.Core/Templates/FieldDefinitionRules.cs` with:
```csharp
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>Checks shared by template fields and record-only fields.</summary>
public static class FieldDefinitionRules
{
    /// <param name="allowUnknownType">True for a definition the stored record already had: an unregistered type is then not an error.</param>
    /// <param name="validateSettings">False skips the type's settings check, for a stored definition this build cannot fully understand.</param>
    public static IEnumerable<FieldError> Validate(
        FieldDefinition field,
        FieldPath path,
        IReadOnlySet<string> sectionKeys,
        FieldTypeRegistry registry,
        bool allowUnknownType = false,
        bool validateSettings = true)
    {
        if (!KeyRules.IsValid(field.Key))
        {
            yield return new FieldError(path.Property("key"), KeyRules.InvalidMessage);
        }

        if (string.IsNullOrWhiteSpace(field.Label))
        {
            yield return new FieldError(path.Property("label"), "Enter a label.");
        }

        if (!sectionKeys.Contains(field.Section))
        {
            yield return new FieldError(path.Property("section"), "Choose an existing section.");
        }

        if (string.IsNullOrWhiteSpace(field.Type))
        {
            yield return new FieldError(path.Property("type"), "Choose a field type.");
        }
        else if (registry.TryGet(field.Type, out var type))
        {
            if (!validateSettings)
            {
                yield break;
            }

            foreach (var error in type.ValidateSettings(field.Settings, path.Property("settings")))
            {
                yield return error;
            }
        }
        else if (!allowUnknownType)
        {
            yield return new FieldError(path.Property("type"), $"Unknown field type '{field.Type}'.");
        }
    }
}
```

- [ ] **Step 4: Skip the settings check for a stored field this build cannot fully understand**

In `src/Vitals.Core/Records/DocumentProcessor.cs`, inside the loop over `incoming.ExtraFields`, replace this line:

```csharp
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry, allowUnknownType: existedBefore));
```

with:

```csharp

            // A field the stored record already had, of a type this build cannot fully understand (for example a list whose
            // item type is unknown after a downgrade), keeps its stored settings unchecked. Its value is read-only below.
            var keptAsStored = existedBefore && IsReadOnly(field);
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry, allowUnknownType: existedBefore, validateSettings: !keptAsStored));
```

`IsReadOnly` is the existing private helper at the bottom of the class: `!registry.TryGet(definition.Type, out var type) || !type.Understands(definition)`.

- [ ] **Step 5: Run the Core tests**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: `Passed: 413, Total: 413` (408 before this task, plus 5 new cases).

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Core/Records/DocumentProcessor.cs src/Vitals.Core/Templates/FieldDefinitionRules.cs tests/Vitals.Core.Tests/Records/DocumentProcessorTests.cs
git commit -m "fix(core): stored record-only fields this build cannot fully understand no longer block saving

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Core: a record link's link type is an index term

`LookupService` (Task 7) must not delete a LinkType code that is still in use. Codes are used in two places: in `RecordLinks`, and in `recordLink` values inside record documents. Only the first is visible to a database query today. Deleting a code a document uses would make every later save of that record a 400, because `RecordLinkFieldType` rejects unknown link types.

The fix: `recordLink` values report their link type as an `IndexTerm` of the new kind `IndexTermKind.LinkType`, lower-cased like every index term. Phase 2b's projection rebuild then writes these terms to `FieldIndex`, where `LookupService` finds them. Lists of links inherit this through `ListFieldType`. Enums are stored as strings, so this does not change the database model. It lands before the migrations are generated all the same.

**Files:**
- Modify: `src/Vitals.Core/Fields/Projections.cs`, `src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/ReferenceTypesTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Core.Tests/Fields/Types/ReferenceTypesTests.cs`, add these tests at the end of the `RecordLinkFieldTypeTests` class, after `Link_type_must_be_known`:

```csharp
    [Fact]
    public void Link_type_is_an_index_term_so_lookups_can_tell_it_is_in_use()
    {
        var value = _type.Normalize(F.J($$"""{"recordId":"{{Guid.NewGuid()}}","linkType":" Depends-On "}"""), F.Def("recordLink"));

        Assert.Equal(IndexTerm.Of(IndexTermKind.LinkType, "depends-on"), Assert.Single(_type.GetIndexTerms(value, F.Def("recordLink"))));
    }

    [Fact]
    public void A_link_without_a_link_type_has_no_index_terms()
    {
        var value = _type.Normalize(F.J($$"""{"recordId":"{{Guid.NewGuid()}}"}"""), F.Def("recordLink"));

        Assert.Empty(_type.GetIndexTerms(value, F.Def("recordLink")));
    }

    [Fact]
    public void Link_types_in_a_list_of_links_are_index_terms()
    {
        var definition = F.Def("list", """{"itemType":"recordLink"}""");
        var list = F.Registry.Get("list");
        var value = list.Normalize(F.J($$"""[{"recordId":"{{Guid.NewGuid()}}","linkType":"depends-on"},{"recordId":"{{Guid.NewGuid()}}","linkType":"integrates-with"}]"""), definition);

        Assert.Equal(
            [IndexTerm.Of(IndexTermKind.LinkType, "depends-on"), IndexTerm.Of(IndexTermKind.LinkType, "integrates-with")],
            list.GetIndexTerms(value, definition));
    }
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~RecordLinkFieldTypeTests"`
Expected: build FAILS with `error CS0117: 'IndexTermKind' does not contain a definition for 'LinkType'`.

- [ ] **Step 3: Add the term kind**

In `src/Vitals.Core/Fields/Projections.cs`, replace the end of the `IndexTermKind` enum:

```csharp
    Environment,
    ExternalId,
}
```

with:

```csharp
    Environment,
    ExternalId,

    /// <summary>The link type of a recordLink value, so a LinkType code used inside documents counts as in use.</summary>
    LinkType,
}
```

- [ ] **Step 4: Emit the term**

In `src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs`, add this method after `HasValue`, at the end of the class:

```csharp

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "linkType") is { } linkType && !string.IsNullOrWhiteSpace(linkType))
        {
            yield return IndexTerm.Of(IndexTermKind.LinkType, linkType);
        }
    }
```

- [ ] **Step 5: Run the Core tests**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: `Passed: 416, Total: 416`.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Core/Fields/Projections.cs src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs tests/Vitals.Core.Tests/Fields/Types/ReferenceTypesTests.cs
git commit -m "feat(core): record links report their link type as an index term

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Data projects, packages, the local dotnet-ef tool and `OperationResult<T>`

**Files:**
- Create: `src/Vitals.Data/Vitals.Data.csproj`, `src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj`, `src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj`, `tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj`, `.config/dotnet-tools.json`
- Create: `src/Vitals.Data/OperationResult.cs`, `src/Vitals.Data/CurrentUser.cs`
- Modify: `Directory.Packages.props`, `Vitals.slnx`
- Test: `tests/Vitals.Data.Tests/Services/OperationResultTests.cs`

- [ ] **Step 1: Generate the projects, add them to the solution and install the local tool**

```bash
dotnet new classlib -o src/Vitals.Data --no-restore
dotnet new classlib -o src/Vitals.Data.Sqlite --no-restore
dotnet new classlib -o src/Vitals.Data.SqlServer --no-restore
dotnet new xunit -o tests/Vitals.Data.Tests --no-restore
rm src/Vitals.Data/Class1.cs src/Vitals.Data.Sqlite/Class1.cs src/Vitals.Data.SqlServer/Class1.cs tests/Vitals.Data.Tests/UnitTest1.cs
dotnet sln Vitals.slnx add src/Vitals.Data/Vitals.Data.csproj src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj
dotnet new tool-manifest -o .config
dotnet tool install dotnet-ef --version 10.0.12
```

Expected:
- Each `dotnet sln add` prints `Project ... added to the solution.`
- `dotnet tool install` ends with `Tool 'dotnet-ef' (version '10.0.12') was successfully installed. Entry is added to the manifest file .../.config/dotnet-tools.json.`
- The .NET 10 SDK would put the manifest at the repo root without `-o .config`.

`Vitals.slnx` now reads:
```xml
<Solution>
  <Folder Name="/src/">
    <Project Path="src/Vitals.Api/Vitals.Api.csproj" />
    <Project Path="src/Vitals.Core/Vitals.Core.csproj" />
    <Project Path="src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj" />
    <Project Path="src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj" />
    <Project Path="src/Vitals.Data/Vitals.Data.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj" />
    <Project Path="tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj" />
    <Project Path="tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj" />
  </Folder>
</Solution>
```

`.config/dotnet-tools.json` reads:
```json
{
  "version": 1,
  "isRoot": true,
  "tools": {
    "dotnet-ef": {
      "version": "10.0.12",
      "commands": [
        "dotnet-ef"
      ],
      "rollForward": false
    }
  }
}
```

- [ ] **Step 2: Replace `Directory.Packages.props`**

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Scalar.AspNetCore" Version="2.17.13" />
    <PackageVersion Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.12" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.12" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.Relational" Version="10.0.12" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.12" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Configuration" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.Configuration.Abstractions" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.10.0" />
    <PackageVersion Include="coverlet.collector" Version="6.0.4" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageVersion Include="xunit" Version="2.9.3" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.4" />
  </ItemGroup>
</Project>
```

- [ ] **Step 3: Replace the four project files**

`src/Vitals.Data/Vitals.Data.csproj`:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Relational" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" />
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Data.Tests" />
  </ItemGroup>
</Project>
```

`src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj` and `src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj` (identical):
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" PrivateAssets="all" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
  </ItemGroup>
</Project>
```

`tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj`:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.Extensions.Configuration" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 4: Write the failing test**

`tests/Vitals.Data.Tests/Services/OperationResultTests.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Data.Tests.Services;

public class OperationResultTests
{
    [Fact]
    public void Ok_carries_the_value_and_no_errors()
    {
        var result = OperationResult<string>.Ok("Harbor HR");

        Assert.True(result.IsOk);
        Assert.Equal(OperationStatus.Ok, result.Status);
        Assert.Equal("Harbor HR", result.Value);
        Assert.Empty(result.Errors);
        Assert.Null(result.Message);
    }

    [Fact]
    public void Invalid_carries_path_keyed_errors()
    {
        var result = OperationResult<string>.Invalid("name", "Enter a name.");

        Assert.False(result.IsOk);
        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Equal(new FieldError("name", "Enter a name."), Assert.Single(result.Errors));
    }

    [Fact]
    public void Invalid_needs_at_least_one_error()
    {
        Assert.Throws<ArgumentException>(() => OperationResult<string>.Invalid([]));
    }

    [Fact]
    public void NotFound_and_Conflict_carry_a_message()
    {
        var notFound = OperationResult<string>.NotFound("This template does not exist.");
        var conflict = OperationResult<string>.Conflict("Someone else changed this template.");

        Assert.Equal(OperationStatus.NotFound, notFound.Status);
        Assert.Equal("This template does not exist.", notFound.Message);
        Assert.Equal(OperationStatus.Conflict, conflict.Status);
        Assert.Equal("Someone else changed this template.", conflict.Message);
        Assert.Empty(conflict.Errors);
    }

    [Fact]
    public void The_system_user_has_no_user_id()
    {
        Assert.Null(SystemUser.Instance.UserId);
        Assert.Equal("System", SystemUser.Instance.DisplayName);
    }
}
```

- [ ] **Step 5: Run the test to verify it fails**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: the restore succeeds with no NuGet warnings, then the build FAILS with `error CS0103: The name 'OperationResult' does not exist in the current context`.

- [ ] **Step 6: Write `OperationResult<T>` and the acting user**

`src/Vitals.Data/OperationResult.cs`:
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
    private OperationResult(OperationStatus status, T? value, IReadOnlyList<FieldError> errors, string? message)
    {
        Status = status;
        Value = value;
        Errors = errors;
        Message = message;
    }

    public OperationStatus Status { get; }

    /// <summary>Set only when the status is Ok.</summary>
    public T? Value { get; }

    /// <summary>Path-keyed errors (for example <c>values.environments[id].ips[1]</c>); set only when the status is Invalid.</summary>
    public IReadOnlyList<FieldError> Errors { get; }

    /// <summary>A sentence for the user, for NotFound and Conflict (and optionally Invalid).</summary>
    public string? Message { get; }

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
}
```

`src/Vitals.Data/CurrentUser.cs`:
```csharp
namespace Vitals.Data;

/// <summary>The person (or the application itself) on whose behalf a service writes. Phase 3 supplies the signed-in user.</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user's id, or null for work the application does itself (startup, seeding, background jobs).</summary>
    Guid? UserId { get; }

    /// <summary>The name written to CreatedBy, UpdatedBy and similar columns.</summary>
    string DisplayName { get; }
}

/// <summary>The application acting on its own behalf. The default until Phase 3 registers the signed-in user.</summary>
public sealed class SystemUser : ICurrentUser
{
    public static SystemUser Instance { get; } = new();

    private SystemUser()
    {
    }

    public Guid? UserId => null;

    public string DisplayName => "System";
}
```

- [ ] **Step 7: Run the tests and build the solution**

Run: `dotnet test tests/Vitals.Data.Tests && dotnet build Vitals.slnx`
Expected: `Passed: 5, Total: 5`, then `Build succeeded` with `0 Warning(s)` and `0 Error(s)`.

- [ ] **Step 8: Commit**

```bash
git add Directory.Packages.props Vitals.slnx .config/dotnet-tools.json src/Vitals.Data/Vitals.Data.csproj src/Vitals.Data/OperationResult.cs src/Vitals.Data/CurrentUser.cs src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj tests/Vitals.Data.Tests/Services/OperationResultTests.cs
git commit -m "build: add Vitals.Data, provider migration projects and Data tests

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Entities, DbContext and portable conventions

Every table except Identity (Phase 3), `UserPreferences` (Phase 3), `SecretValues` and `AuditEvents` (Phase 4). Ids are Guid v7, assigned in code by property initializers, and keys are `ValueGeneratedNever`.

Global conventions in `ConfigureConventions`:
- every `DateTime` and `DateTime?` passes through `UtcDateTimeConverter`
- every enum is stored as a string, up to 32 characters
- every `List<string>` (`Aliases`, `Tags`) is stored as JSON array text, with a value comparer so in-place edits are detected

Every foreign key is `Restrict`, and `RecordLinks` has a unique (FromRecordId, ToRecordId, LinkTypeCode) index (Decisions 5 and 13).

Until Task 6 adds the migrations, `TestDatabase` builds the schema with `EnsureCreated`.

**Files:**
- Create: `src/Vitals.Data/VitalsDbContext.cs`, `src/Vitals.Data/Entities/*.cs` (6 files), `src/Vitals.Data/Conversions/*.cs` (2 files), `src/Vitals.Data/Configurations/*.cs` (5 files)
- Test: `tests/Vitals.Data.Tests/Support/TestDatabase.cs`, `tests/Vitals.Data.Tests/Support/TestData.cs`, `tests/Vitals.Data.Tests/Model/ModelTests.cs`

- [ ] **Step 1: Write the test support and the failing tests**

`tests/Vitals.Data.Tests/Support/TestDatabase.cs` (Task 6 switches it to the migrations):
```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>An in-memory SQLite database that lives as long as this object (the connection stays open).</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestDatabase()
    {
        _connection.Open();
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    /// <summary>A new context on the shared connection. Use one context per unit of work, as the app does.</summary>
    public VitalsDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<VitalsDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptors)
            .Options);

    public void Dispose() => _connection.Dispose();
}
```

`tests/Vitals.Data.Tests/Support/TestData.cs` (Task 7 adds lookups):
```csharp
using Vitals.Data.Entities;

namespace Vitals.Data.Tests.Support;

/// <summary>Small builders so tests read like the data they check.</summary>
internal static class TestData
{
    public static readonly DateTime Now = new(2026, 10, 3, 14, 30, 0, DateTimeKind.Utc);

    public static TemplateEntity Template(string name = "Vended System", TemplateAppliesTo appliesTo = TemplateAppliesTo.System) => new()
    {
        Name = name,
        AppliesTo = appliesTo,
        CurrentVersion = 1,
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    public static TemplateVersionEntity Version(TemplateEntity template, int version = 1, string definition = "{}") => new()
    {
        TemplateId = template.Id,
        Version = version,
        Definition = definition,
        CreatedAt = Now,
        CreatedBy = "Test",
    };

    public static SystemRecord System(TemplateEntity template, string name = "Harbor HR") => new()
    {
        Name = name,
        TemplateId = template.Id,
        TemplateVersion = template.CurrentVersion,
        TypeCode = "Vended",
        ClassCode = "A",
        NextReviewDue = new DateOnly(2027, 1, 1),
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    public static ComponentRecord Component(SystemRecord system, string name = "Payroll export feed") => new()
    {
        Name = name,
        SystemId = system.Id,
        TemplateId = system.TemplateId,
        TemplateVersion = system.TemplateVersion,
        NextReviewDue = new DateOnly(2027, 1, 1),
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    /// <summary>Adds a template (version 1) and a system that uses it, and saves.</summary>
    public static async Task<SystemRecord> AddSystemAsync(VitalsDbContext db, string name = "Harbor HR")
    {
        var template = Template();
        var system = System(template, name);
        db.AddRange(template, Version(template), system);
        await db.SaveChangesAsync();
        return system;
    }
}
```

`tests/Vitals.Data.Tests/Model/ModelTests.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

public sealed class ModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void Ids_are_version_7_guids_assigned_in_code()
    {
        Assert.Equal(7, TestData.Template().Id.Version);
        Assert.Equal(7, new ReviewEntity { ReviewedBy = "Test" }.Id.Version);
    }

    [Fact]
    public async Task Timestamps_read_back_as_utc()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.LastReviewedAt = TestData.Now.AddDays(-3);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.Records.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, stored.CreatedAt.Kind);
        Assert.Equal(TestData.Now, stored.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, stored.LastReviewedAt!.Value.Kind);
        Assert.Equal(TestData.Now.AddDays(-3), stored.LastReviewedAt);
    }

    [Fact]
    public async Task Calendar_dates_round_trip()
    {
        await using (var db = _database.CreateContext())
        {
            await TestData.AddSystemAsync(db);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(new DateOnly(2027, 1, 1), (await read.Records.SingleAsync()).NextReviewDue);
    }

    [Fact]
    public async Task Aliases_are_stored_as_a_json_array_and_changes_are_detected()
    {
        await using (var db = _database.CreateContext())
        {
            var template = TestData.Template();
            var system = TestData.System(template);
            system.Aliases = ["Harbor", "HHR"];
            db.AddRange(template, TestData.Version(template), system);
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            var stored = await db.Records.SingleAsync();
            Assert.Equal(["Harbor", "HHR"], stored.Aliases);
            stored.Aliases.Add("Payroll");
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var raw = await read.Database.SqlQueryRaw<string>("""SELECT "Aliases" AS "Value" FROM "Records" """).SingleAsync();
        Assert.Equal("""["Harbor","HHR","Payroll"]""", raw);
    }

    [Fact]
    public async Task Enums_are_stored_as_strings()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            var template = TestData.Template("Interface", TemplateAppliesTo.Component);
            db.AddRange(template, ExpiryWatchEntity.Create(system.Id, system.Id, new WatchedDate("certificates", null, WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 11, 1))));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var appliesTo = await read.Database.SqlQueryRaw<string>("""SELECT "AppliesTo" AS "Value" FROM "Templates" ORDER BY "AppliesTo" """).ToListAsync();
        Assert.Equal(["Component", "System"], appliesTo);
        Assert.Equal("Certificate", await read.Database.SqlQueryRaw<string>("""SELECT "Kind" AS "Value" FROM "ExpiryWatches" """).SingleAsync());
    }

    [Fact]
    public async Task Systems_and_components_share_the_records_table()
    {
        Guid systemId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            systemId = system.Id;
            db.Add(TestData.Component(system));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var kinds = await read.Database.SqlQueryRaw<string>("""SELECT "Kind" AS "Value" FROM "Records" ORDER BY "Kind" """).ToListAsync();
        Assert.Equal(["Component", "System"], kinds);
        Assert.Equal(systemId, (await read.Records.OfType<ComponentRecord>().SingleAsync()).SystemId);
        Assert.Equal("A", (await read.Records.OfType<SystemRecord>().SingleAsync()).ClassCode);
    }

    [Fact]
    public async Task A_stale_record_concurrency_stamp_is_rejected()
    {
        await using (var db = _database.CreateContext())
        {
            await TestData.AddSystemAsync(db);
        }

        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        var a = await first.Records.SingleAsync();
        var b = await second.Records.SingleAsync();

        a.Name = "Harbor HR Cloud";
        a.ConcurrencyStamp = Guid.NewGuid();
        await first.SaveChangesAsync();

        b.Name = "Harbor";
        b.ConcurrencyStamp = Guid.NewGuid();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task A_template_current_version_is_a_concurrency_token()
    {
        await using (var db = _database.CreateContext())
        {
            var template = TestData.Template();
            db.AddRange(template, TestData.Version(template));
            await db.SaveChangesAsync();
        }

        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        var a = await first.Templates.SingleAsync();
        var b = await second.Templates.SingleAsync();

        a.CurrentVersion = 2;
        await first.SaveChangesAsync();

        b.CurrentVersion = 2;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Knowledge_entry_numbers_are_unique()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.AddRange(Entry(system.Id, 31), Entry(system.Id, 31));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_record_link_of_the_same_type_between_the_same_records_is_unique()
    {
        await using var db = _database.CreateContext();
        var harbor = await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        db.AddRange(
            new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "depends-on" },
            new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "integrates-with" });
        await db.SaveChangesAsync();

        db.Add(new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "depends-on" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Expiry_watches_may_repeat_a_record_field_and_item()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        var itemId = Guid.NewGuid();
        var watched = new WatchedDate("renewals", itemId, WatchKind.Date, "Renewal", new DateOnly(2027, 6, 30));
        db.AddRange(ExpiryWatchEntity.Create(system.Id, system.Id, watched), ExpiryWatchEntity.Create(system.Id, system.Id, watched));

        await db.SaveChangesAsync();

        Assert.Equal(2, await db.ExpiryWatches.CountAsync());
    }

    [Fact]
    public void Expiry_watch_names_are_truncated_to_the_column_length()
    {
        var watched = new WatchedDate("certificates", null, WatchKind.Certificate, new string('x', 600), new DateOnly(2026, 11, 1));

        var watch = ExpiryWatchEntity.Create(Guid.NewGuid(), Guid.NewGuid(), watched);

        Assert.Equal(ColumnLengths.ExpiryWatchName, watch.Name.Length);
    }

    [Fact]
    public void Field_index_rows_come_from_projected_terms()
    {
        var recordId = Guid.NewGuid();
        var systemId = Guid.NewGuid();

        var row = FieldIndexEntity.Create(recordId, systemId, new FieldIndexTerm("environments", IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"));

        Assert.Equal(recordId, row.RecordId);
        Assert.Equal(systemId, row.SystemId);
        Assert.Equal("environments", row.FieldKey);
        Assert.Equal(IndexTermKind.Host, row.TermKind);
        Assert.Equal("hrapp-p01.corp.riverton.gov", row.Value);
    }

    private static KnowledgeEntryEntity Entry(Guid recordId, int number) => new()
    {
        Number = number,
        RecordId = recordId,
        Title = "Payroll export fails after password change",
        Solution = "<p>Update the stored credential.</p>",
        CreatedAt = TestData.Now,
        CreatedBy = "Test",
        UpdatedAt = TestData.Now,
        UpdatedBy = "Test",
    };
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: build FAILS with errors such as `error CS0234: The type or namespace name 'Entities' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Write the entities**

`src/Vitals.Data/Entities/ColumnLengths.cs`:
```csharp
namespace Vitals.Data.Entities;

/// <summary>
/// Maximum lengths of string columns. Indexed columns stay well under SQL Server's 1,700-byte index key limit.
/// Services validate against these so a value never fails at the database.
/// </summary>
public static class ColumnLengths
{
    public const int Name = 200;
    public const int ShortDescription = 500;
    public const int Code = 100;
    public const int Label = 200;
    public const int LookupCategory = 50;
    public const int Email = 320;
    public const int UserName = 200;
    public const int Description = 2000;
    public const int Note = 4000;
    public const int Title = 300;
    public const int FileName = 255;
    public const int ContentType = 200;
    public const int Sha256 = 64;
    public const int StoragePath = 500;
    public const int FieldKey = 64;
    public const int ExpiryWatchName = 500;
    public const int IndexValue = 500;
    public const int SettingKey = 200;
    public const int CounterName = 100;
    public const int Discriminator = 20;
    public const int Enum = 32;
}
```

`src/Vitals.Data/Entities/RecordEntity.cs`:
```csharp
namespace Vitals.Data.Entities;

/// <summary>
/// A system or a component (spec 4.1). Both live in the Records table (table-per-hierarchy, discriminator column Kind).
/// Editor-owned columns: Name, ShortDescription, Aliases, TypeCode, ClassCode, Owner*, Document, ParentComponentId, SortOrder.
/// Only writes of those regenerate <see cref="ConcurrencyStamp"/>.
/// </summary>
public abstract class RecordEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public string? ShortDescription { get; set; }

    /// <summary>Stored as a JSON array of strings.</summary>
    public List<string> Aliases { get; set; } = [];

    /// <summary>Lookup SystemType. Required for systems, optional for components (enforced by the domain service).</summary>
    public string? TypeCode { get; set; }

    public string? OwnerName { get; set; }

    public string? OwnerEmail { get; set; }

    public Guid TemplateId { get; set; }

    public int TemplateVersion { get; set; }

    /// <summary>The record document (spec 4.3) as JSON text. Never queried inside the database.</summary>
    public string Document { get; set; } = "{}";

    public DateTime? LastReviewedAt { get; set; }

    public string? LastReviewedBy { get; set; }

    public DateOnly NextReviewDue { get; set; }

    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }

    /// <summary>EF concurrency token. Regenerated only by writes of editor-owned content.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

public sealed class SystemRecord : RecordEntity
{
    /// <summary>Lookup SystemClass; sets the review cycle of the system and its components.</summary>
    public string? ClassCode { get; set; }
}

public sealed class ComponentRecord : RecordEntity
{
    /// <summary>The root system.</summary>
    public Guid SystemId { get; set; }

    /// <summary>Set for a sub-component. Depth is at most two (enforced by the domain service).</summary>
    public Guid? ParentComponentId { get; set; }

    /// <summary>Order among siblings.</summary>
    public int SortOrder { get; set; }
}
```

`src/Vitals.Data/Entities/TemplateEntity.cs`:
```csharp
namespace Vitals.Data.Entities;

public enum TemplateAppliesTo
{
    System,
    Component,
}

public sealed class TemplateEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Name { get; set; }

    public TemplateAppliesTo AppliesTo { get; set; }

    public string? Description { get; set; }

    /// <summary>Concurrency token, so two administrators cannot both create the next version.</summary>
    public int CurrentVersion { get; set; }

    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }
}

/// <summary>An immutable version of a template. The key is (TemplateId, Version).</summary>
public sealed class TemplateVersionEntity
{
    public Guid TemplateId { get; set; }

    public int Version { get; set; }

    /// <summary>The template definition (spec 4.2) as JSON text.</summary>
    public required string Definition { get; set; }

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }
}
```

`src/Vitals.Data/Entities/RecordChildEntities.cs`:
```csharp
namespace Vitals.Data.Entities;

/// <summary>Saved independently of its record, so adding one never conflicts with an open edit.</summary>
public sealed class KnowledgeEntryEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Displayed as KB-0031. Unique; taken from the KnowledgeEntry counter.</summary>
    public int Number { get; set; }

    public Guid RecordId { get; set; }

    public required string Title { get; set; }

    public string? Symptoms { get; set; }

    public string? Cause { get; set; }

    public required string Solution { get; set; }

    /// <summary>Stored as a JSON array of strings.</summary>
    public List<string> Tags { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    public required string CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }

    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

public sealed class ReviewEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public DateTime ReviewedAt { get; set; }

    public required string ReviewedBy { get; set; }

    public string? Note { get; set; }
}

/// <summary>A relationship shown on both records (spec 4.5).</summary>
public sealed class RecordLinkEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid FromRecordId { get; set; }

    public Guid ToRecordId { get; set; }

    /// <summary>Lookup LinkType.</summary>
    public required string LinkTypeCode { get; set; }

    public string? Note { get; set; }
}

/// <summary>Attachment metadata. Upload and storage arrive in Phase 4.</summary>
public sealed class AttachmentEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public required string FileName { get; set; }

    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }

    /// <summary>Lower-case hex.</summary>
    public required string Sha256 { get; set; }

    /// <summary>Generated name under Storage:AttachmentsPath, never the uploaded name.</summary>
    public required string StoragePath { get; set; }

    public DateTime UploadedAt { get; set; }

    public required string UploadedBy { get; set; }
}
```

`src/Vitals.Data/Entities/ReferenceDataEntities.cs`:
```csharp
namespace Vitals.Data.Entities;

/// <summary>One administrator-editable code in a lookup category (spec 4.5).</summary>
public sealed class LookupValueEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Category { get; set; }

    public required string Code { get; set; }

    public required string Label { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Inactive codes stay valid on existing values but are not offered for new ones.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>System classes only.</summary>
    public int? ReviewCycleDays { get; set; }
}

/// <summary>An app-wide setting. Keys starting with "Seed:" are internal.</summary>
public sealed class AppSettingEntity
{
    public required string Key { get; set; }

    /// <summary>JSON text.</summary>
    public required string Value { get; set; }
}

/// <summary>A portable replacement for database sequences.</summary>
public sealed class CounterEntity
{
    public required string Name { get; set; }

    public long Value { get; set; }
}
```

`src/Vitals.Data/Entities/ProjectionEntities.cs`:
```csharp
using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Data.Entities;

/// <summary>
/// A watched date, rebuilt from the record document on every save (spec 4.6).
/// (RecordId, FieldKey, ItemId) is deliberately not unique: one table row can hold two watched date columns.
/// </summary>
public sealed class ExpiryWatchEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public required string FieldKey { get; set; }

    public Guid? ItemId { get; set; }

    public WatchKind Kind { get; set; }

    public required string Name { get; set; }

    public DateOnly ExpiresOn { get; set; }

    /// <summary>Builds a row from a projected date. Names longer than the column are truncated.</summary>
    public static ExpiryWatchEntity Create(Guid recordId, Guid systemId, WatchedDate watched) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        FieldKey = watched.FieldKey,
        ItemId = watched.ValueId,
        Kind = watched.Kind,
        Name = Truncate(watched.Name, ColumnLengths.ExpiryWatchName),
        ExpiresOn = watched.ExpiresOn,
    };

    internal static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];
}

/// <summary>An exact-match term (host, IP, environment, external id), rebuilt on every save (spec 4.6).</summary>
public sealed class FieldIndexEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public Guid SystemId { get; set; }

    public required string FieldKey { get; set; }

    public IndexTermKind TermKind { get; set; }

    /// <summary>Normalized lower-case.</summary>
    public required string Value { get; set; }

    /// <summary>Builds a row from a projected term. Core limits these values to 500 characters; longer ones are truncated.</summary>
    public static FieldIndexEntity Create(Guid recordId, Guid systemId, FieldIndexTerm term) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        FieldKey = term.FieldKey,
        TermKind = term.Kind,
        Value = ExpiryWatchEntity.Truncate(term.Value, ColumnLengths.IndexValue),
    };
}
```

- [ ] **Step 4: Write the converters**

`src/Vitals.Data/Conversions/UtcDateTimeConverter.cs`:
```csharp
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vitals.Data.Conversions;

/// <summary>
/// Timestamps are UTC. Local values are converted on write, and every value read back is marked
/// <see cref="DateTimeKind.Utc"/> (SQLite returns <see cref="DateTimeKind.Unspecified"/>).
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
```

`src/Vitals.Data/Conversions/StringListConversion.cs`:
```csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vitals.Data.Conversions;

/// <summary>Stores a list of strings as JSON array text, so no provider-specific JSON mapping is involved.</summary>
public sealed class StringListJsonConverter() : ValueConverter<List<string>, string>(
    value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
    json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>());

/// <summary>Compares lists by content, so adding or editing an item marks the property as changed.</summary>
public sealed class StringListComparer() : ValueComparer<List<string>>(
    (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
    list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, StringComparer.Ordinal.GetHashCode(item))),
    list => list.ToList());
```

- [ ] **Step 5: Write the entity configurations**

`src/Vitals.Data/Configurations/RecordConfigurations.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class RecordConfiguration : IEntityTypeConfiguration<RecordEntity>
{
    public void Configure(EntityTypeBuilder<RecordEntity> builder)
    {
        builder.ToTable("Records");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasDiscriminator<string>("Kind")
            .HasValue<SystemRecord>("System")
            .HasValue<ComponentRecord>("Component");
        builder.Property<string>("Kind").HasMaxLength(ColumnLengths.Discriminator);

        builder.Property(r => r.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.ShortDescription).HasMaxLength(ColumnLengths.ShortDescription);
        builder.Property(r => r.TypeCode).HasMaxLength(ColumnLengths.Code);
        builder.Property(r => r.OwnerName).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.OwnerEmail).HasMaxLength(ColumnLengths.Email);
        builder.Property(r => r.LastReviewedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.UpdatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasOne<TemplateVersionEntity>()
            .WithMany()
            .HasForeignKey(r => new { r.TemplateId, r.TemplateVersion })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.NextReviewDue);
    }
}

internal sealed class SystemRecordConfiguration : IEntityTypeConfiguration<SystemRecord>
{
    public void Configure(EntityTypeBuilder<SystemRecord> builder)
    {
        builder.Property(s => s.ClassCode).HasMaxLength(ColumnLengths.Code);
    }
}

internal sealed class ComponentRecordConfiguration : IEntityTypeConfiguration<ComponentRecord>
{
    public void Configure(EntityTypeBuilder<ComponentRecord> builder)
    {
        builder.HasOne<SystemRecord>()
            .WithMany()
            .HasForeignKey(c => c.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ComponentRecord>()
            .WithMany()
            .HasForeignKey(c => c.ParentComponentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

`src/Vitals.Data/Configurations/TemplateConfigurations.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class TemplateConfiguration : IEntityTypeConfiguration<TemplateEntity>
{
    public void Configure(EntityTypeBuilder<TemplateEntity> builder)
    {
        builder.ToTable("Templates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(t => t.Description).HasMaxLength(ColumnLengths.Description);
        builder.Property(t => t.CurrentVersion).IsConcurrencyToken();
        builder.Property(t => t.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(t => t.UpdatedBy).HasMaxLength(ColumnLengths.UserName);
    }
}

internal sealed class TemplateVersionConfiguration : IEntityTypeConfiguration<TemplateVersionEntity>
{
    public void Configure(EntityTypeBuilder<TemplateVersionEntity> builder)
    {
        builder.ToTable("TemplateVersions");
        builder.HasKey(v => new { v.TemplateId, v.Version });
        builder.Property(v => v.Version).ValueGeneratedNever();
        builder.Property(v => v.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.HasOne<TemplateEntity>()
            .WithMany()
            .HasForeignKey(v => v.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

`src/Vitals.Data/Configurations/RecordChildConfigurations.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class KnowledgeEntryConfiguration : IEntityTypeConfiguration<KnowledgeEntryEntity>
{
    public void Configure(EntityTypeBuilder<KnowledgeEntryEntity> builder)
    {
        builder.ToTable("KnowledgeEntries");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedNever();
        builder.HasIndex(k => k.Number).IsUnique();
        builder.Property(k => k.Title).HasMaxLength(ColumnLengths.Title);
        builder.Property(k => k.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(k => k.UpdatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(k => k.ConcurrencyStamp).IsConcurrencyToken();
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(k => k.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<ReviewEntity>
{
    public void Configure(EntityTypeBuilder<ReviewEntity> builder)
    {
        builder.ToTable("Reviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.ReviewedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.Note).HasMaxLength(ColumnLengths.Note);
        builder.HasIndex(r => new { r.RecordId, r.ReviewedAt });
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(r => r.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RecordLinkConfiguration : IEntityTypeConfiguration<RecordLinkEntity>
{
    public void Configure(EntityTypeBuilder<RecordLinkEntity> builder)
    {
        builder.ToTable("RecordLinks");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.LinkTypeCode).HasMaxLength(ColumnLengths.Code);
        builder.Property(l => l.Note).HasMaxLength(ColumnLengths.Note);

        // One link of a type between two records. LinkService (Phase 2b) checks first and stores the lookup's spelling of
        // the code, so SQLite (case-sensitive) and SQL Server (case-insensitive) agree; this index is the safety net.
        builder.HasIndex(l => new { l.FromRecordId, l.ToRecordId, l.LinkTypeCode }).IsUnique();
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(l => l.FromRecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(l => l.ToRecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<AttachmentEntity>
{
    public void Configure(EntityTypeBuilder<AttachmentEntity> builder)
    {
        builder.ToTable("Attachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.FileName).HasMaxLength(ColumnLengths.FileName);
        builder.Property(a => a.ContentType).HasMaxLength(ColumnLengths.ContentType);
        builder.Property(a => a.Sha256).HasMaxLength(ColumnLengths.Sha256);
        builder.Property(a => a.StoragePath).HasMaxLength(ColumnLengths.StoragePath);
        builder.Property(a => a.UploadedBy).HasMaxLength(ColumnLengths.UserName);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(a => a.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

`src/Vitals.Data/Configurations/ReferenceDataConfigurations.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class LookupValueConfiguration : IEntityTypeConfiguration<LookupValueEntity>
{
    public void Configure(EntityTypeBuilder<LookupValueEntity> builder)
    {
        builder.ToTable("LookupValues");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Category).HasMaxLength(ColumnLengths.LookupCategory);
        builder.Property(l => l.Code).HasMaxLength(ColumnLengths.Code);
        builder.Property(l => l.Label).HasMaxLength(ColumnLengths.Label);

        // A safety net only: LookupService also rejects codes that differ just by case.
        builder.HasIndex(l => new { l.Category, l.Code }).IsUnique();
    }
}

internal sealed class AppSettingConfiguration : IEntityTypeConfiguration<AppSettingEntity>
{
    public void Configure(EntityTypeBuilder<AppSettingEntity> builder)
    {
        builder.ToTable("AppSettings");
        builder.HasKey(s => s.Key);
        builder.Property(s => s.Key).HasMaxLength(ColumnLengths.SettingKey);
    }
}

internal sealed class CounterConfiguration : IEntityTypeConfiguration<CounterEntity>
{
    public void Configure(EntityTypeBuilder<CounterEntity> builder)
    {
        builder.ToTable("Counters");
        builder.HasKey(c => c.Name);
        builder.Property(c => c.Name).HasMaxLength(ColumnLengths.CounterName);
    }
}
```

`src/Vitals.Data/Configurations/ProjectionConfigurations.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class ExpiryWatchConfiguration : IEntityTypeConfiguration<ExpiryWatchEntity>
{
    public void Configure(EntityTypeBuilder<ExpiryWatchEntity> builder)
    {
        builder.ToTable("ExpiryWatches");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(w => w.Name).HasMaxLength(ColumnLengths.ExpiryWatchName);

        // No unique key on (RecordId, FieldKey, ItemId): duplicates are legitimate (spec 11, Projections).
        builder.HasIndex(w => w.RecordId);
        builder.HasIndex(w => w.SystemId);
        builder.HasIndex(w => w.ExpiresOn);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(w => w.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FieldIndexConfiguration : IEntityTypeConfiguration<FieldIndexEntity>
{
    public void Configure(EntityTypeBuilder<FieldIndexEntity> builder)
    {
        builder.ToTable("FieldIndex");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(f => f.Value).HasMaxLength(ColumnLengths.IndexValue);
        builder.HasIndex(f => new { f.TermKind, f.Value });
        builder.HasIndex(f => f.RecordId);
        builder.HasIndex(f => f.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(f => f.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

- [ ] **Step 6: Write the DbContext**

`src/Vitals.Data/VitalsDbContext.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Conversions;
using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// The VITALS database. Portable between SQLite and SQL Server: no provider-specific SQL, JSON stored as text,
/// UTC DateTime timestamps, DateOnly calendar dates and enums stored as strings.
/// </summary>
public sealed class VitalsDbContext(DbContextOptions<VitalsDbContext> options) : DbContext(options)
{
    public DbSet<RecordEntity> Records => Set<RecordEntity>();

    public DbSet<TemplateEntity> Templates => Set<TemplateEntity>();

    public DbSet<TemplateVersionEntity> TemplateVersions => Set<TemplateVersionEntity>();

    public DbSet<KnowledgeEntryEntity> KnowledgeEntries => Set<KnowledgeEntryEntity>();

    public DbSet<ReviewEntity> Reviews => Set<ReviewEntity>();

    public DbSet<RecordLinkEntity> RecordLinks => Set<RecordLinkEntity>();

    public DbSet<AttachmentEntity> Attachments => Set<AttachmentEntity>();

    public DbSet<LookupValueEntity> LookupValues => Set<LookupValueEntity>();

    public DbSet<AppSettingEntity> AppSettings => Set<AppSettingEntity>();

    public DbSet<CounterEntity> Counters => Set<CounterEntity>();

    public DbSet<ExpiryWatchEntity> ExpiryWatches => Set<ExpiryWatchEntity>();

    public DbSet<FieldIndexEntity> FieldIndex => Set<FieldIndexEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(ColumnLengths.Enum);
        configurationBuilder.Properties<List<string>>().HaveConversion<StringListJsonConverter, StringListComparer>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitalsDbContext).Assembly);
}
```

- [ ] **Step 7: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 18, Total: 18`.

- [ ] **Step 8: Commit**

```bash
git add src/Vitals.Data/VitalsDbContext.cs src/Vitals.Data/Entities/ColumnLengths.cs src/Vitals.Data/Entities/RecordEntity.cs src/Vitals.Data/Entities/TemplateEntity.cs src/Vitals.Data/Entities/RecordChildEntities.cs src/Vitals.Data/Entities/ReferenceDataEntities.cs src/Vitals.Data/Entities/ProjectionEntities.cs src/Vitals.Data/Conversions/UtcDateTimeConverter.cs src/Vitals.Data/Conversions/StringListConversion.cs src/Vitals.Data/Configurations/RecordConfigurations.cs src/Vitals.Data/Configurations/TemplateConfigurations.cs src/Vitals.Data/Configurations/RecordChildConfigurations.cs src/Vitals.Data/Configurations/ReferenceDataConfigurations.cs src/Vitals.Data/Configurations/ProjectionConfigurations.cs tests/Vitals.Data.Tests/Support/TestDatabase.cs tests/Vitals.Data.Tests/Support/TestData.cs tests/Vitals.Data.Tests/Model/ModelTests.cs
git commit -m "feat(data): entities, DbContext and portable conventions

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Provider selection, `AddVitalsData` and the design-time factories

`AddVitalsData(IConfiguration)` reads `Database:Provider` (`Sqlite` or `SqlServer`, ignoring case; Sqlite when missing) and `ConnectionStrings:Vitals` when the first `DbContext` is created. It uses `MigrationsAssembly("Vitals.Data.Sqlite")` or `MigrationsAssembly("Vitals.Data.SqlServer")`. The design-time factories use the same `VitalsDbOptions.Configure`, so `dotnet ef` builds exactly the runtime model.

Two tests pin how EF Core 10 combines several `AddDbContext` calls (Decision 34): every configuration is applied in registration order, so the last one wins. Phase 3's test wiring relies on this.

**Files:**
- Create: `src/Vitals.Data/VitalsDbOptions.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data.Sqlite/DesignTimeDbContextFactory.cs`, `src/Vitals.Data.SqlServer/DesignTimeDbContextFactory.cs`
- Test: `tests/Vitals.Data.Tests/Wiring/ProviderWiringTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Wiring/ProviderWiringTests.cs`:
```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;

namespace Vitals.Data.Tests.Wiring;

public class ProviderWiringTests
{
    private static ServiceProvider Build(
        Dictionary<string, string?> settings,
        Action<IServiceCollection>? before = null,
        Action<IServiceCollection>? after = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        before?.Invoke(services);
        services.AddVitalsData(configuration);
        after?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private static string? MigrationsAssemblyOf(DbContext db) =>
        RelationalOptionsExtension.Extract(db.GetService<IDbContextOptions>()).MigrationsAssembly;

    [Fact]
    public void Sqlite_is_the_default_provider()
    {
        using var provider = Build(new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" });
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", db.Database.ProviderName);
        Assert.Equal("Vitals.Data.Sqlite", MigrationsAssemblyOf(db));
    }

    [Fact]
    public void SqlServer_is_chosen_by_configuration_without_connecting()
    {
        using var provider = Build(new()
        {
            ["Database:Provider"] = "SqlServer",
            ["ConnectionStrings:Vitals"] = "Server=vitals-sql.invalid;Database=Vitals;Integrated Security=true;TrustServerCertificate=true",
        });
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", db.Database.ProviderName);
        Assert.Equal("Vitals.Data.SqlServer", MigrationsAssemblyOf(db));
    }

    [Fact]
    public void Provider_names_ignore_case()
    {
        using var provider = Build(new() { ["Database:Provider"] = "sqlite", ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" });
        using var scope = provider.CreateScope();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.ProviderName);
    }

    [Fact]
    public void An_unknown_provider_fails_with_a_clear_message()
    {
        using var provider = Build(new() { ["Database:Provider"] = "Oracle", ["ConnectionStrings:Vitals"] = "x" });
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
        Assert.Equal("Database:Provider must be Sqlite or SqlServer, not 'Oracle'.", error.Message);
    }

    [Fact]
    public void A_missing_connection_string_fails_with_a_clear_message()
    {
        using var provider = Build([]);
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
        Assert.Equal("The connection string 'ConnectionStrings:Vitals' is not set.", error.Message);
    }

    [Fact]
    public void Core_services_time_and_the_system_user_are_registered()
    {
        using var provider = Build(new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" });

        Assert.Same(provider.GetRequiredService<FieldTypeRegistry>(), provider.GetRequiredService<FieldTypeRegistry>());
        Assert.NotNull(provider.GetRequiredService<TemplateDefinitionValidator>());
        Assert.NotNull(provider.GetRequiredService<DocumentProcessor>());
        Assert.NotNull(provider.GetRequiredService<RecordProjector>());
        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
        Assert.Same(SystemUser.Instance, provider.GetRequiredService<ICurrentUser>());
    }

    [Fact]
    public void Registrations_made_before_AddVitalsData_win()
    {
        var registry = FieldTypeRegistry.CreateDefault();
        var user = new FixedUser();
        using var provider = Build(
            new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" },
            services => services.AddSingleton(registry).AddSingleton<ICurrentUser>(user));

        Assert.Same(registry, provider.GetRequiredService<FieldTypeRegistry>());
        Assert.Same(user, provider.GetRequiredService<ICurrentUser>());
    }

    [Fact]
    public void A_later_AddDbContext_replaces_the_connection_and_keeps_the_migrations_assembly()
    {
        // EF Core 10 applies every AddDbContext configuration in registration order, so the last one wins.
        using var connection = new SqliteConnection("DataSource=:memory:");
        using var provider = Build(
            new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" },
            after: services => services.AddDbContext<VitalsDbContext>(o => o.UseSqlite(connection)));
        using var scope = provider.CreateScope();
        var options = RelationalOptionsExtension.Extract(scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>());

        Assert.Same(connection, options.Connection);
        Assert.Equal("Vitals.Data.Sqlite", options.MigrationsAssembly);
    }

    [Fact]
    public void An_earlier_AddDbContext_is_overridden_by_AddVitalsData()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        using var provider = Build(
            new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" },
            before: services => services.AddDbContext<VitalsDbContext>(o => o.UseSqlite(connection)));
        using var scope = provider.CreateScope();
        var options = RelationalOptionsExtension.Extract(scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>());

        Assert.Null(options.Connection);
        Assert.Equal("Data Source=vitals.db", options.ConnectionString);
    }

    [Fact]
    public void Design_time_factories_never_need_the_api()
    {
        using var sqlite = new Vitals.Data.Sqlite.DesignTimeDbContextFactory().CreateDbContext([]);
        using var sqlServer = new Vitals.Data.SqlServer.DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", sqlite.Database.ProviderName);
        Assert.Equal("Vitals.Data.Sqlite", MigrationsAssemblyOf(sqlite));
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", sqlServer.Database.ProviderName);
        Assert.Equal("Vitals.Data.SqlServer", MigrationsAssemblyOf(sqlServer));
    }

    private sealed class FixedUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.CreateVersion7();

        public string DisplayName => "Michael Munnis";
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: build FAILS with errors such as `error CS1061: 'ServiceCollection' does not contain a definition for 'AddVitalsData'` and `error CS0234: The type or namespace name 'Sqlite' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Write the provider options**

`src/Vitals.Data/VitalsDbOptions.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Vitals.Data;

public enum DatabaseProvider
{
    Sqlite,
    SqlServer,
}

/// <summary>Provider selection, shared by the app (<see cref="ServiceCollectionExtensions.AddVitalsData"/>) and the design-time factories.</summary>
public static class VitalsDbOptions
{
    public const string ProviderKey = "Database:Provider";
    public const string ConnectionStringName = "Vitals";
    public const string SqliteMigrationsAssembly = "Vitals.Data.Sqlite";
    public const string SqlServerMigrationsAssembly = "Vitals.Data.SqlServer";

    /// <summary>Reads Database:Provider (Sqlite when missing; names ignore case).</summary>
    public static DatabaseProvider ReadProvider(IConfiguration configuration)
    {
        var value = configuration[ProviderKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return DatabaseProvider.Sqlite;
        }

        return Enum.TryParse<DatabaseProvider>(value.Trim(), ignoreCase: true, out var provider) && Enum.IsDefined(provider)
            ? provider
            : throw new InvalidOperationException($"{ProviderKey} must be Sqlite or SqlServer, not '{value}'.");
    }

    /// <summary>Reads ConnectionStrings:Vitals.</summary>
    public static string ReadConnectionString(IConfiguration configuration)
    {
        var value = configuration.GetConnectionString(ConnectionStringName);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"The connection string 'ConnectionStrings:{ConnectionStringName}' is not set.")
            : value;
    }

    /// <summary>Selects the provider and its migrations assembly. Never opens a connection.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, DatabaseProvider provider, string connectionString) =>
        provider switch
        {
            DatabaseProvider.Sqlite => builder.UseSqlite(connectionString, o => o.MigrationsAssembly(SqliteMigrationsAssembly)),
            DatabaseProvider.SqlServer => builder.UseSqlServer(connectionString, o => o.MigrationsAssembly(SqlServerMigrationsAssembly)),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown database provider."),
        };
}
```

- [ ] **Step 4: Write `AddVitalsData`**

`src/Vitals.Data/ServiceCollectionExtensions.cs` (Task 11 adds the domain services):
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;

namespace Vitals.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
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
        return services;
    }
}
```

- [ ] **Step 5: Write the design-time factories**

`src/Vitals.Data.Sqlite/DesignTimeDbContextFactory.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vitals.Data.Sqlite;

/// <summary>
/// Used only by <c>dotnet ef</c>, so making migrations never runs the API's startup and never needs a secret key.
/// Adding a migration does not open the connection.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<VitalsDbContext>
{
    public VitalsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(builder, DatabaseProvider.Sqlite, "Data Source=vitals-design-time.db");
        return new VitalsDbContext(builder.Options);
    }
}
```

`src/Vitals.Data.SqlServer/DesignTimeDbContextFactory.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vitals.Data.SqlServer;

/// <summary>
/// Used only by <c>dotnet ef</c>, so making migrations never runs the API's startup and never needs a secret key.
/// Adding a migration does not open the connection, so no SQL Server is needed (this Mac has none).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<VitalsDbContext>
{
    public VitalsDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(builder, DatabaseProvider.SqlServer, "Server=(localdb)\\mssqllocaldb;Database=VitalsDesignTime;Trusted_Connection=True;TrustServerCertificate=True");
        return new VitalsDbContext(builder.Options);
    }
}
```

- [ ] **Step 6: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 28, Total: 28`.

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Data/VitalsDbOptions.cs src/Vitals.Data/ServiceCollectionExtensions.cs src/Vitals.Data.Sqlite/DesignTimeDbContextFactory.cs src/Vitals.Data.SqlServer/DesignTimeDbContextFactory.cs tests/Vitals.Data.Tests/Wiring/ProviderWiringTests.cs
git commit -m "feat(data): provider selection, AddVitalsData and design-time factories

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: The `Initial` migration for SQLite and SQL Server

The tests come first:
- the SQLite migrations build every table in an empty database
- for both providers, the model has no changes that a migration does not cover
- the SQL Server check runs with an interceptor that fails the test if anything opens a connection
- the SQL Server create script is generated without a connection. Every keyed string column has an explicit length, and every key fits SQL Server's limits: 900 bytes for a clustered primary key, 1,700 for other indexes. This guards the limits, because SQL Server would silently give an unsized indexed string `nvarchar(450)` rather than fail.

`TestDatabase` switches from `EnsureCreated` to `Migrate`, so every database test runs on the migrated schema. Once a migration exists, EF Core 10's `Migrate` also throws `PendingModelChangesWarning` when the SQLite model has changes that no migration covers. The SQL Server test catches the rest, such as a changed maximum length, which SQLite ignores.

**Files:**
- Create (generated): `src/Vitals.Data.Sqlite/Migrations/<timestamp>_Initial.cs`, `<timestamp>_Initial.Designer.cs`, `VitalsDbContextModelSnapshot.cs`. The same three files are generated under `src/Vitals.Data.SqlServer/Migrations/`.
- Modify: `tests/Vitals.Data.Tests/Support/TestDatabase.cs`
- Test: `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`:
```csharp
using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Vitals.Data.Tests.Migrations;

public class MigrationTests
{
    private static readonly string[] Tables =
    [
        "AppSettings", "Attachments", "Counters", "ExpiryWatches", "FieldIndex", "KnowledgeEntries",
        "LookupValues", "RecordLinks", "Records", "Reviews", "TemplateVersions", "Templates",
    ];

    [Fact]
    public async Task Sqlite_migrations_create_every_table()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = SqliteContext(connection);

        await db.Database.MigrateAsync();

        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        var tables = await db.Database
            .SqlQueryRaw<string>("""SELECT "name" AS "Value" FROM "sqlite_master" WHERE "type" = 'table' AND "name" NOT LIKE 'sqlite%' AND "name" NOT LIKE '__EF%' ORDER BY "name" """)
            .ToListAsync();
        Assert.Equal(Tables.Order(StringComparer.Ordinal), tables);
    }

    [Fact]
    public async Task Sqlite_model_matches_its_migrations()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.EndsWith("_Initial", db.Database.GetMigrations().First());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void SqlServer_model_matches_its_migrations_without_connecting()
    {
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.EndsWith("_Initial", db.Database.GetMigrations().First());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }

    [Fact]
    public void SqlServer_keys_have_explicit_lengths_and_fit_the_index_size_limits()
    {
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        var script = db.Database.GenerateCreateScript();
        var tables = db.GetService<IDesignTimeModel>().Model.GetRelationalModel().Tables.ToList();
        var primaryKeys = tables.Select(t => t.PrimaryKey!).ToList();
        var otherKeys = tables
            .SelectMany(t => t.Indexes.Select(i => (Name: i.Name, Columns: i.Columns))
                .Concat(t.UniqueConstraints.Where(u => !u.GetIsPrimaryKey()).Select(u => (Name: u.Name, Columns: u.Columns))))
            .ToList();
        var keyedStrings = primaryKeys.SelectMany(k => k.Columns)
            .Concat(otherKeys.SelectMany(k => k.Columns))
            .Where(c => c.PropertyMappings.First().Property.ClrType == typeof(string))
            .Distinct();

        Assert.Contains("CREATE TABLE [Records]", script);

        // SQL Server would silently give a keyed string without a length nvarchar(450); every one is sized on purpose.
        Assert.Empty(keyedStrings.Where(c => c.PropertyMappings.First().Property.GetMaxLength() is null).Select(c => $"{c.Table.Name}.{c.Name}"));

        // Clustered primary keys are limited to 900 bytes, other index keys to 1,700.
        Assert.Empty(primaryKeys.Where(k => k.Columns.Sum(KeyBytes) > 900).Select(k => k.Name));
        Assert.Empty(otherKeys.Where(k => k.Columns.Sum(KeyBytes) > 1700).Select(k => k.Name));
        Assert.Equal(1064, otherKeys.Single(k => k.Name == "IX_FieldIndex_TermKind_Value").Columns.Sum(KeyBytes));
        Assert.False(guard.Attempted);
    }

    private static int KeyBytes(IColumn column) => column.StoreType switch
    {
        "uniqueidentifier" => 16,
        "int" => 4,
        "bigint" => 8,
        "bit" => 1,
        "date" => 3,
        "datetime2" => 8,
        var type when type.StartsWith("nvarchar(", StringComparison.Ordinal) && !type.Contains("max", StringComparison.Ordinal) =>
            2 * int.Parse(type["nvarchar(".Length..^1], System.Globalization.CultureInfo.InvariantCulture),
        var type => throw new InvalidOperationException($"Add the key size of {type} for {column.Table.Name}.{column.Name}."),
    };

    private static VitalsDbContext SqlServerContext(NoConnectionInterceptor guard)
    {
        var options = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(options, DatabaseProvider.SqlServer, "Server=vitals-sql.invalid;Database=Vitals;Integrated Security=true;Connect Timeout=1");
        options.AddInterceptors(guard);
        return new VitalsDbContext(options.Options);
    }

    private static VitalsDbContext SqliteContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<VitalsDbContext>()
            .UseSqlite(connection, o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly))
            .Options);

    /// <summary>Fails the test if anything tries to open a connection.</summary>
    private sealed class NoConnectionInterceptor : DbConnectionInterceptor
    {
        public bool Attempted { get; private set; }

        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            Attempted = true;
            throw new InvalidOperationException("This check must not connect to SQL Server.");
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Attempted = true;
            throw new InvalidOperationException("This check must not connect to SQL Server.");
        }
    }
}
```

Replace `tests/Vitals.Data.Tests/Support/TestDatabase.cs` with:
```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// An in-memory SQLite database built by the real migrations. It lives as long as this object (the connection stays open).
/// Migrate fails when the model has changes the SQLite migrations do not cover, so every database test also guards them.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestDatabase()
    {
        _connection.Open();
        using var db = CreateContext();
        db.Database.Migrate();
    }

    /// <summary>A new context on the shared connection. Use one context per unit of work, as the app does.</summary>
    public VitalsDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<VitalsDbContext>()
            .UseSqlite(_connection, o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly))
            .AddInterceptors(interceptors)
            .Options);

    public void Dispose() => _connection.Dispose();
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Failed: 13, Passed: 19, Total: 32`.
- Three migration tests fail; there are no migrations yet.
- The ten model tests that touch the database fail with `SQLite Error 1: 'no such table: Templates'`, because `Migrate` has nothing to apply.
- The key-size test already passes, because it reads the model, not the migrations.

- [ ] **Step 3: Generate the migrations**

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add Initial --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet tool run dotnet-ef migrations add Initial --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Expected: each command prints `Build started...`, `Build succeeded.` and `Done. To undo this action, use 'ef migrations remove'`. Neither command opens a database: the design-time factory is used and no `.db` file appears. Do not edit the generated files.

- [ ] **Step 4: Check what was generated**

```bash
git status --short
for f in src/Vitals.Data.Sqlite/Migrations/*_Initial.cs src/Vitals.Data.SqlServer/Migrations/*_Initial.cs; do
  echo "$f tables=$(grep -c 'migrationBuilder.CreateTable(' "$f") indexes=$(grep -c 'migrationBuilder.CreateIndex(' "$f") unique=$(grep -c 'unique: true' "$f") restrict=$(grep -c 'ReferentialAction.Restrict' "$f") cascade=$(grep -c 'ReferentialAction.Cascade' "$f")"
done
find . -name '*.db' -not -path './.git/*'
```

Expected:
- `git status` lists only the two new `Migrations/` folders, plus the test files from Step 1.
- Each migration reports `tables=12 indexes=17 unique=3 restrict=11 cascade=0`. The three unique indexes are `IX_KnowledgeEntries_Number`, `IX_LookupValues_Category_Code` and `IX_RecordLinks_FromRecordId_ToRecordId_LinkTypeCode`. The last one also serves the `FromRecordId` foreign key, so EF creates no separate `IX_RecordLinks_FromRecordId`.
- `find` prints nothing.
- Spot-check the SQL Server migration:
  - `Document`, `Definition`, `Aliases`, `Tags` and `AppSettings.Value` are `nvarchar(max)`
  - timestamps are `datetime2`
  - `NextReviewDue` and `ExpiresOn` are `date`
  - ids are `uniqueidentifier`
  - enum columns are `nvarchar(32)`
  - `Kind` is `nvarchar(20)`
  - `FieldIndex.Value` is `nvarchar(500)`

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests && dotnet build Vitals.slnx`
Expected: `Passed: 32, Total: 32`, then `Build succeeded` with `0 Warning(s)`. The generated code compiles under `TreatWarningsAsErrors`.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Data.Sqlite/Migrations src/Vitals.Data.SqlServer/Migrations tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Support/TestDatabase.cs
git commit -m "feat(data): initial migrations for SQLite and SQL Server

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

(The two `Migrations` folder paths are explicit and contain only the generated files listed in Step 4.)

---

### Task 7: `LookupService`

Behaviour:
- **Reading:** list a category (active values only unless asked), find one code (active or not), and read a system class's `ReviewCycleDays`.
- **Replacing** a category's values:
  - Codes compare ignoring case and keep their stored spelling.
  - `ReviewCycleDays` must be 1–3650 and is allowed only on `SystemClass`.
  - A code that is in use cannot be deleted: Conflict, and the message says to deactivate it.
- **Where "in use" is read:**
  - `SystemType`: `Records.TypeCode`
  - `SystemClass`: `Records.ClassCode`
  - `Environment`: `FieldIndex` terms of kind `Environment`
  - `LinkType`: `RecordLinks.LinkTypeCode`, plus `FieldIndex` terms of kind `LinkType` (link types inside documents; Task 2)
- **Not here:** changing a review cycle does not recompute `NextReviewDue`. That is the review recompute service in Phase 2b.

**Files:**
- Create: `src/Vitals.Data/Lookups/LookupCategories.cs`, `src/Vitals.Data/Lookups/LookupService.cs`
- Modify: `tests/Vitals.Data.Tests/Support/TestData.cs`
- Test: `tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs`

- [ ] **Step 1: Add the default lookups to the test data**

Replace `tests/Vitals.Data.Tests/Support/TestData.cs` with:
```csharp
using Vitals.Data.Entities;
using Vitals.Data.Lookups;

namespace Vitals.Data.Tests.Support;

/// <summary>Small builders so tests read like the data they check.</summary>
internal static class TestData
{
    public static readonly DateTime Now = new(2026, 10, 3, 14, 30, 0, DateTimeKind.Utc);

    public static TemplateEntity Template(string name = "Vended System", TemplateAppliesTo appliesTo = TemplateAppliesTo.System) => new()
    {
        Name = name,
        AppliesTo = appliesTo,
        CurrentVersion = 1,
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    public static TemplateVersionEntity Version(TemplateEntity template, int version = 1, string definition = "{}") => new()
    {
        TemplateId = template.Id,
        Version = version,
        Definition = definition,
        CreatedAt = Now,
        CreatedBy = "Test",
    };

    public static SystemRecord System(TemplateEntity template, string name = "Harbor HR") => new()
    {
        Name = name,
        TemplateId = template.Id,
        TemplateVersion = template.CurrentVersion,
        TypeCode = "Vended",
        ClassCode = "A",
        NextReviewDue = new DateOnly(2027, 1, 1),
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    public static ComponentRecord Component(SystemRecord system, string name = "Payroll export feed") => new()
    {
        Name = name,
        SystemId = system.Id,
        TemplateId = system.TemplateId,
        TemplateVersion = system.TemplateVersion,
        NextReviewDue = new DateOnly(2027, 1, 1),
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    /// <summary>The reference data spec section 4.5 seeds (seeding itself arrives in Phase 5).</summary>
    public static async Task AddDefaultLookupsAsync(VitalsDbContext db)
    {
        db.LookupValues.AddRange(
            Lookup(LookupCategories.SystemType, "Vended", 10),
            Lookup(LookupCategories.SystemType, "Developed", 20),
            Lookup(LookupCategories.SystemClass, "A", 10, 90),
            Lookup(LookupCategories.SystemClass, "B", 20, 180),
            Lookup(LookupCategories.SystemClass, "C", 30, 365),
            Lookup(LookupCategories.SystemClass, "D", 40, 365),
            Lookup(LookupCategories.Environment, "Development", 10),
            Lookup(LookupCategories.Environment, "Integration", 20),
            Lookup(LookupCategories.Environment, "Production", 30),
            Lookup(LookupCategories.LinkType, "depends-on", 10, label: "Depends on"),
            Lookup(LookupCategories.LinkType, "integrates-with", 20, label: "Integrates with"),
            Lookup(LookupCategories.LinkType, "replaced-by", 30, label: "Replaced by"));
        await db.SaveChangesAsync();
    }

    public static LookupValueEntity Lookup(string category, string code, int sortOrder, int? reviewCycleDays = null, string? label = null) => new()
    {
        Category = category,
        Code = code,
        Label = label ?? code,
        SortOrder = sortOrder,
        ReviewCycleDays = reviewCycleDays,
    };

    /// <summary>Adds a template (version 1) and a system that uses it, and saves.</summary>
    public static async Task<SystemRecord> AddSystemAsync(VitalsDbContext db, string name = "Harbor HR")
    {
        var template = Template();
        var system = System(template, name);
        db.AddRange(template, Version(template), system);
        await db.SaveChangesAsync();
        return system;
    }
}
```

- [ ] **Step 2: Write the failing tests**

`tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Lookups;

public sealed class LookupServiceTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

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

    [Fact]
    public async Task Lists_active_values_in_sort_order_unless_inactive_ones_are_asked_for()
    {
        await using (var db = _database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "Integration")).IsActive = false;
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var service = new LookupService(read);
        var active = await service.ListAsync(LookupCategories.Environment);
        var all = await service.ListAsync(LookupCategories.Environment, includeInactive: true);

        Assert.Equal(["Development", "Production"], active.Value!.Select(v => v.Code));
        Assert.Equal(["Development", "Integration", "Production"], all.Value!.Select(v => v.Code));
    }

    [Fact]
    public async Task Category_names_ignore_case()
    {
        await using var db = _database.CreateContext();

        var result = await new LookupService(db).ListAsync("environment");

        Assert.True(result.IsOk);
        Assert.Equal(3, result.Value.Count);
    }

    [Fact]
    public async Task An_unknown_category_is_not_found()
    {
        await using var db = _database.CreateContext();

        var result = await new LookupService(db).ListAsync("Colour");

        Assert.Equal(OperationStatus.NotFound, result.Status);
        Assert.Equal("There is no lookup category named 'Colour'.", result.Message);
    }

    [Fact]
    public async Task Find_ignores_the_case_of_codes()
    {
        await using var db = _database.CreateContext();

        var value = await new LookupService(db).FindAsync(LookupCategories.LinkType, "DEPENDS-ON");

        Assert.Equal(new LookupValue("depends-on", "Depends on", 10), value);
    }

    [Fact]
    public async Task Review_cycle_days_come_from_the_system_class()
    {
        await using var db = _database.CreateContext();
        var service = new LookupService(db);

        Assert.Equal(180, await service.GetReviewCycleDaysAsync("b"));
        Assert.Null(await service.GetReviewCycleDaysAsync("Z"));
        Assert.Null(await service.GetReviewCycleDaysAsync(null));
    }

    [Fact]
    public async Task Replacing_a_category_adds_updates_and_deletes_unused_codes()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db).ReplaceCategoryAsync(
                LookupCategories.SystemType,
                [new LookupValue(" Vended ", " Vended product ", 10), new LookupValue("SaaS", "Software as a service", 30)]);

            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var values = (await new LookupService(read).ListAsync(LookupCategories.SystemType, includeInactive: true)).Value!;
        Assert.Equal(
            [new LookupValue("Vended", "Vended product", 10), new LookupValue("SaaS", "Software as a service", 30)],
            values);
    }

    [Fact]
    public async Task Replacing_keeps_the_stored_spelling_of_a_code()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db).ReplaceCategoryAsync(
                LookupCategories.Environment,
                [new LookupValue("development", "Dev", 10), new LookupValue("integration", "Test", 20), new LookupValue("PRODUCTION", "Live", 30)]);
            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var values = (await new LookupService(read).ListAsync(LookupCategories.Environment)).Value!;
        Assert.Equal(["Development", "Integration", "Production"], values.Select(v => v.Code));
        Assert.Equal(["Dev", "Test", "Live"], values.Select(v => v.Label));
    }

    [Fact]
    public async Task Invalid_values_are_reported_at_their_paths_and_nothing_is_saved()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new LookupService(db).ReplaceCategoryAsync(
                LookupCategories.SystemClass,
                [
                    new LookupValue(" ", "Blank", 10),
                    new LookupValue("A", " ", 20, ReviewCycleDays: 90),
                    new LookupValue("a", "Again", 30, ReviewCycleDays: 90),
                    new LookupValue("E", "E", 40, ReviewCycleDays: 0),
                    new LookupValue("F", "F", 50, ReviewCycleDays: 3651),
                    new LookupValue(new string('x', 101), "Long", 60),
                ]);

            Assert.Equal(OperationStatus.Invalid, result.Status);
            Assert.Equal(
                [
                    new FieldError("values[0].code", "Enter a code."),
                    new FieldError("values[1].label", "Enter a label."),
                    new FieldError("values[2].code", "Two values share this code."),
                    new FieldError("values[3].reviewCycleDays", "Use a number of days from 1 to 3650."),
                    new FieldError("values[4].reviewCycleDays", "Use a number of days from 1 to 3650."),
                    new FieldError("values[5].code", "Use at most 100 characters."),
                ],
                result.Errors);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(4, await read.LookupValues.CountAsync(l => l.Category == LookupCategories.SystemClass));
    }

    [Fact]
    public async Task Only_system_classes_have_a_review_cycle()
    {
        await using var db = _database.CreateContext();

        var result = await new LookupService(db).ReplaceCategoryAsync(LookupCategories.Environment, [new LookupValue("Production", "Production", 10, ReviewCycleDays: 30)]);

        Assert.Equal(new FieldError("values[0].reviewCycleDays", "Only system classes have a review cycle."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task A_system_type_in_use_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        await TestData.AddSystemAsync(db);

        var result = await new LookupService(db).ReplaceCategoryAsync(LookupCategories.SystemType, [new LookupValue("Developed", "Developed", 20)]);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Vended is in use, so it can't be deleted. Deactivate it instead.", result.Message);
        await using var read = _database.CreateContext();
        Assert.Equal(2, await read.LookupValues.CountAsync(l => l.Category == LookupCategories.SystemType));
    }

    [Fact]
    public async Task Several_codes_in_use_are_named_together()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        var component = TestData.Component(system);
        component.TypeCode = "developed";
        db.Add(component);
        await db.SaveChangesAsync();

        var result = await new LookupService(db).ReplaceCategoryAsync(LookupCategories.SystemType, []);

        Assert.Equal("Developed, Vended are in use, so they can't be deleted. Deactivate them instead.", result.Message);
    }

    [Fact]
    public async Task A_system_class_in_use_cannot_be_deleted_even_by_an_archived_system()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        system.IsArchived = true;
        await db.SaveChangesAsync();

        var result = await new LookupService(db).ReplaceCategoryAsync(
            LookupCategories.SystemClass,
            [new LookupValue("B", "B", 20, ReviewCycleDays: 180), new LookupValue("C", "C", 30, ReviewCycleDays: 365), new LookupValue("D", "D", 40, ReviewCycleDays: 365)]);

        Assert.Equal("A is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task An_environment_in_use_by_a_server_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.Add(new FieldIndexEntity { RecordId = system.Id, SystemId = system.Id, FieldKey = "environments", TermKind = IndexTermKind.Environment, Value = "production" });
        await db.SaveChangesAsync();

        var result = await new LookupService(db).ReplaceCategoryAsync(
            LookupCategories.Environment,
            [new LookupValue("Development", "Development", 10), new LookupValue("Integration", "Integration", 20)]);

        Assert.Equal("Production is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task A_link_type_in_use_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        var harbor = await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        db.Add(new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "depends-on" });
        await db.SaveChangesAsync();

        var result = await new LookupService(db).ReplaceCategoryAsync(
            LookupCategories.LinkType,
            [new LookupValue("integrates-with", "Integrates with", 20), new LookupValue("replaced-by", "Replaced by", 30)]);

        Assert.Equal("depends-on is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task A_link_type_used_inside_a_record_document_cannot_be_deleted()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        db.Add(new FieldIndexEntity { RecordId = system.Id, SystemId = system.Id, FieldKey = "upstream", TermKind = IndexTermKind.LinkType, Value = "integrates-with" });
        await db.SaveChangesAsync();

        var result = await new LookupService(db).ReplaceCategoryAsync(
            LookupCategories.LinkType,
            [new LookupValue("depends-on", "Depends on", 10), new LookupValue("replaced-by", "Replaced by", 30)]);

        Assert.Equal("integrates-with is in use, so it can't be deleted. Deactivate it instead.", result.Message);
    }

    [Fact]
    public async Task A_code_in_use_can_be_deactivated()
    {
        await using (var db = _database.CreateContext())
        {
            await TestData.AddSystemAsync(db);

            var result = await new LookupService(db).ReplaceCategoryAsync(
                LookupCategories.SystemType,
                [new LookupValue("Vended", "Vended", 10, IsActive: false), new LookupValue("Developed", "Developed", 20)]);

            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.False((await new LookupService(read).FindAsync(LookupCategories.SystemType, "Vended"))!.IsActive);
    }
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: build FAILS with `error CS0234: The type or namespace name 'Lookups' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 4: Write the categories and the service**

`src/Vitals.Data/Lookups/LookupCategories.cs`:
```csharp
using System.Diagnostics.CodeAnalysis;

namespace Vitals.Data.Lookups;

/// <summary>The lookup categories of spec 4.5. Stored with this exact spelling.</summary>
public static class LookupCategories
{
    public const string SystemType = "SystemType";
    public const string SystemClass = "SystemClass";
    public const string Environment = "Environment";
    public const string LinkType = "LinkType";

    public static IReadOnlyList<string> All { get; } = [SystemType, SystemClass, Environment, LinkType];

    /// <summary>Matches a category name ignoring case (URLs may use any case) and returns its stored spelling.</summary>
    public static bool TryNormalize(string? category, [NotNullWhen(true)] out string? canonical)
    {
        canonical = All.FirstOrDefault(c => string.Equals(c, category?.Trim(), StringComparison.OrdinalIgnoreCase));
        return canonical is not null;
    }
}
```

`src/Vitals.Data/Lookups/LookupService.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Lookups;

/// <summary>One code in a lookup category, as administrators read and write it.</summary>
public sealed record LookupValue(string Code, string Label, int SortOrder = 0, bool IsActive = true, int? ReviewCycleDays = null);

/// <summary>
/// Administrator-edited reference data (spec 4.5). Codes are compared ignoring case (OrdinalIgnoreCase) everywhere,
/// so "production" and "Production" are the same code, and a code keeps the spelling it was created with.
/// </summary>
public sealed class LookupService(VitalsDbContext db)
{
    public const int MinReviewCycleDays = 1;
    public const int MaxReviewCycleDays = 3650;

    public async Task<OperationResult<IReadOnlyList<LookupValue>>> ListAsync(
        string category,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<IReadOnlyList<LookupValue>>.NotFound(UnknownCategory(category));
        }

        return OperationResult<IReadOnlyList<LookupValue>>.Ok(await LoadAsync(canonical, includeInactive, cancellationToken));
    }

    /// <summary>Finds a code, active or not. Null when the category or the code is unknown.</summary>
    public async Task<LookupValue?> FindAsync(string category, string code, CancellationToken cancellationToken = default)
    {
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return null;
        }

        var values = await LoadAsync(canonical, includeInactive: true, cancellationToken);
        return values.FirstOrDefault(v => string.Equals(v.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The class's review cycle, or null when the class is unknown or has none (callers then use the default cycle).</summary>
    public async Task<int?> GetReviewCycleDaysAsync(string? classCode, CancellationToken cancellationToken = default) =>
        classCode is null ? null : (await FindAsync(LookupCategories.SystemClass, classCode, cancellationToken))?.ReviewCycleDays;

    /// <summary>
    /// Replaces every value in a category. Codes missing from <paramref name="values"/> are deleted, unless they are
    /// in use (Conflict: deactivate them instead). Changing a class's review cycle does not recompute NextReviewDue here;
    /// the review recompute service (Phase 2b) does that.
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<LookupValue>>> ReplaceCategoryAsync(
        string category,
        IReadOnlyList<LookupValue?> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<IReadOnlyList<LookupValue>>.NotFound(UnknownCategory(category));
        }

        var errors = new List<FieldError>();
        var cleaned = new List<LookupValue>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < values.Count; i++)
        {
            var path = FieldPath.Root("values").Index(i);
            if (values[i] is not { } value)
            {
                errors.Add(new FieldError(path, "Expected a value."));
                continue;
            }

            var code = value.Code?.Trim() ?? string.Empty;
            var label = value.Label?.Trim() ?? string.Empty;
            if (code.Length == 0)
            {
                errors.Add(new FieldError(path.Property("code"), "Enter a code."));
            }
            else if (code.Length > ColumnLengths.Code)
            {
                errors.Add(new FieldError(path.Property("code"), $"Use at most {ColumnLengths.Code} characters."));
            }
            else if (!codes.Add(code))
            {
                errors.Add(new FieldError(path.Property("code"), "Two values share this code."));
            }

            if (label.Length == 0)
            {
                errors.Add(new FieldError(path.Property("label"), "Enter a label."));
            }
            else if (label.Length > ColumnLengths.Label)
            {
                errors.Add(new FieldError(path.Property("label"), $"Use at most {ColumnLengths.Label} characters."));
            }

            if (value.ReviewCycleDays is { } days)
            {
                if (canonical != LookupCategories.SystemClass)
                {
                    errors.Add(new FieldError(path.Property("reviewCycleDays"), "Only system classes have a review cycle."));
                }
                else if (days is < MinReviewCycleDays or > MaxReviewCycleDays)
                {
                    errors.Add(new FieldError(path.Property("reviewCycleDays"), $"Use a number of days from {MinReviewCycleDays} to {MaxReviewCycleDays}."));
                }
            }

            cleaned.Add(value with { Code = code, Label = label });
        }

        if (errors.Count > 0)
        {
            return OperationResult<IReadOnlyList<LookupValue>>.Invalid(errors);
        }

        var existing = await db.LookupValues.Where(l => l.Category == canonical).ToListAsync(cancellationToken);
        var removed = existing.Where(row => !codes.Contains(row.Code)).ToList();
        if (removed.Count > 0)
        {
            var inUse = await CodesInUseAsync(canonical, cancellationToken);
            var blocked = removed.Select(row => row.Code).Where(inUse.Contains).Order(StringComparer.OrdinalIgnoreCase).ToList();
            if (blocked.Count > 0)
            {
                return OperationResult<IReadOnlyList<LookupValue>>.Conflict(InUseMessage(blocked));
            }
        }

        foreach (var value in cleaned)
        {
            var row = existing.FirstOrDefault(r => string.Equals(r.Code, value.Code, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                db.LookupValues.Add(new LookupValueEntity
                {
                    Category = canonical,
                    Code = value.Code,
                    Label = value.Label,
                    SortOrder = value.SortOrder,
                    IsActive = value.IsActive,
                    ReviewCycleDays = value.ReviewCycleDays,
                });
                continue;
            }

            row.Label = value.Label;
            row.SortOrder = value.SortOrder;
            row.IsActive = value.IsActive;
            row.ReviewCycleDays = value.ReviewCycleDays;
        }

        db.LookupValues.RemoveRange(removed);
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<IReadOnlyList<LookupValue>>.Ok(await LoadAsync(canonical, includeInactive: true, cancellationToken));
    }

    private async Task<IReadOnlyList<LookupValue>> LoadAsync(string category, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = db.LookupValues.AsNoTracking().Where(l => l.Category == category);
        if (!includeInactive)
        {
            query = query.Where(l => l.IsActive);
        }

        var rows = await query.ToListAsync(cancellationToken);
        return rows
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Label, StringComparer.OrdinalIgnoreCase)
            .Select(l => new LookupValue(l.Code, l.Label, l.SortOrder, l.IsActive, l.ReviewCycleDays))
            .ToList();
    }

    /// <summary>
    /// Codes used anywhere, including by archived records (restoring them must not break). Environments and link types
    /// inside record documents are found through their FieldIndex terms; link types are also used by RecordLinks.
    /// Read as distinct values and compared in memory, because SQLite and SQL Server compare strings with different case rules.
    /// </summary>
    private async Task<HashSet<string>> CodesInUseAsync(string category, CancellationToken cancellationToken)
    {
        List<string> used = category switch
        {
            LookupCategories.SystemType => await db.Records
                .Where(r => r.TypeCode != null)
                .Select(r => r.TypeCode!)
                .Distinct()
                .ToListAsync(cancellationToken),
            LookupCategories.SystemClass => await db.Records.OfType<SystemRecord>()
                .Where(s => s.ClassCode != null)
                .Select(s => s.ClassCode!)
                .Distinct()
                .ToListAsync(cancellationToken),
            LookupCategories.Environment => await db.FieldIndex
                .Where(f => f.TermKind == IndexTermKind.Environment)
                .Select(f => f.Value)
                .Distinct()
                .ToListAsync(cancellationToken),
            LookupCategories.LinkType =>
            [
                .. await db.RecordLinks
                    .Select(l => l.LinkTypeCode)
                    .Distinct()
                    .ToListAsync(cancellationToken),
                .. await db.FieldIndex
                    .Where(f => f.TermKind == IndexTermKind.LinkType)
                    .Select(f => f.Value)
                    .Distinct()
                    .ToListAsync(cancellationToken),
            ],
            _ => [],
        };
        return new HashSet<string>(used, StringComparer.OrdinalIgnoreCase);
    }

    private static string UnknownCategory(string category) => $"There is no lookup category named '{category}'.";

    private static string InUseMessage(IReadOnlyList<string> codes) => codes.Count == 1
        ? $"{codes[0]} is in use, so it can't be deleted. Deactivate it instead."
        : $"{string.Join(", ", codes)} are in use, so they can't be deleted. Deactivate them instead.";
}
```

- [ ] **Step 5: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 48, Total: 48`.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Data/Lookups/LookupCategories.cs src/Vitals.Data/Lookups/LookupService.cs tests/Vitals.Data.Tests/Support/TestData.cs tests/Vitals.Data.Tests/Lookups/LookupServiceTests.cs
git commit -m "feat(data): lookup service with in-use protection

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: `SettingsService`

Two typed settings:
- `DefaultReviewCycleDays`: default 365, 1–3650
- `ExpiryReminderWindows`: default `[90, 30, 7]`; at least one; each 1–365; distinct; listed from longest to shortest

They are stored as JSON text in `AppSettings`. Only these two keys are ever read or written, so internal keys starting with `Seed:` are never returned or writable. As with lookups, a changed default cycle is recomputed by Phase 2b's review recompute service.

**Files:**
- Create: `src/Vitals.Data/Settings/SettingsService.cs`
- Test: `tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Settings;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Defaults_apply_when_nothing_is_stored()
    {
        await using var db = _database.CreateContext();

        var settings = await new SettingsService(db).GetAsync();

        Assert.Equal(365, settings.DefaultReviewCycleDays);
        Assert.Equal([90, 30, 7], settings.ExpiryReminderWindows);
        Assert.Equal(365, await new SettingsService(db).GetDefaultReviewCycleDaysAsync());
    }

    [Fact]
    public async Task Updates_are_stored_as_json_and_read_back()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]));
            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var rows = await read.AppSettings.OrderBy(s => s.Key).ToListAsync();
        Assert.Equal(["DefaultReviewCycleDays", "ExpiryReminderWindows"], rows.Select(r => r.Key));
        Assert.Equal(["180", "[60,14,1]"], rows.Select(r => r.Value));
        var settings = await new SettingsService(read).GetAsync();
        Assert.Equal(180, settings.DefaultReviewCycleDays);
        Assert.Equal([60, 14, 1], settings.ExpiryReminderWindows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    public async Task The_default_review_cycle_is_1_to_3650_days(int days)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(days, [90, 30, 7]));

        Assert.Equal(new FieldError("defaultReviewCycleDays", "Use a number of days from 1 to 3650."), Assert.Single(result.Errors));
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    public static TheoryData<int[], string, string> BadWindows() => new()
    {
        { [], "expiryReminderWindows", "Add at least one reminder window." },
        { [90, 0], "expiryReminderWindows[1]", "Use a number of days from 1 to 365." },
        { [366, 30], "expiryReminderWindows[0]", "Use a number of days from 1 to 365." },
        { [30, 30], "expiryReminderWindows[1]", "This window is already in the list." },
        { [7, 30, 90], "expiryReminderWindows", "List the windows from longest to shortest, for example 90, 30, 7." },
    };

    [Theory]
    [MemberData(nameof(BadWindows))]
    public async Task Reminder_windows_are_distinct_descending_and_1_to_365_days(int[] windows, string path, string message)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(365, windows));

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Unreadable_or_invalid_stored_values_fall_back_to_the_defaults()
    {
        await using var db = _database.CreateContext();
        db.AppSettings.AddRange(
            new AppSettingEntity { Key = SettingsService.DefaultReviewCycleDaysKey, Value = "\"often\"" },
            new AppSettingEntity { Key = SettingsService.ExpiryReminderWindowsKey, Value = "[5,5]" });
        await db.SaveChangesAsync();

        var settings = await new SettingsService(db).GetAsync();

        Assert.Equal(SettingsService.Defaults.DefaultReviewCycleDays, settings.DefaultReviewCycleDays);
        Assert.Equal(SettingsService.Defaults.ExpiryReminderWindows, settings.ExpiryReminderWindows);
    }

    [Fact]
    public async Task Internal_seed_keys_are_never_read_or_written()
    {
        await using (var db = _database.CreateContext())
        {
            db.AppSettings.Add(new AppSettingEntity { Key = "Seed:ReferenceDataVersion", Value = "3" });
            await db.SaveChangesAsync();
            Assert.True((await new SettingsService(db).UpdateAsync(new AppSettingsValues(200, [30]))).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("3", (await read.AppSettings.SingleAsync(s => s.Key == "Seed:ReferenceDataVersion")).Value);
        Assert.True(SettingsService.IsInternalKey("Seed:ReferenceDataVersion"));
        Assert.True(SettingsService.IsInternalKey("seed:anything"));
        Assert.False(SettingsService.IsInternalKey(SettingsService.DefaultReviewCycleDaysKey));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: build FAILS with `error CS0234: The type or namespace name 'Settings' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Write the service**

`src/Vitals.Data/Settings/SettingsService.cs`:
```csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;

namespace Vitals.Data.Settings;

/// <summary>The app-wide settings administrators edit (spec 4.5). SMTP and schedule settings join later.</summary>
public sealed record AppSettingsValues(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows);

/// <summary>
/// Typed access to the AppSettings table. Only the keys below are read or written, so internal keys
/// (those starting with "Seed:", used by seeding in Phase 5) are never returned or writable.
/// A stored value that cannot be read, or breaks the rules, falls back to its default.
/// </summary>
public sealed class SettingsService(VitalsDbContext db)
{
    public const string DefaultReviewCycleDaysKey = "DefaultReviewCycleDays";
    public const string ExpiryReminderWindowsKey = "ExpiryReminderWindows";
    public const string InternalKeyPrefix = "Seed:";
    public const int MinReminderWindowDays = 1;
    public const int MaxReminderWindowDays = 365;

    public static AppSettingsValues Defaults { get; } = new(365, [90, 30, 7]);

    public static bool IsInternalKey(string key) => key.StartsWith(InternalKeyPrefix, StringComparison.OrdinalIgnoreCase);

    public async Task<AppSettingsValues> GetAsync(CancellationToken cancellationToken = default)
    {
        var stored = await db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == DefaultReviewCycleDaysKey || s.Key == ExpiryReminderWindowsKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var days = TryRead<int>(stored, DefaultReviewCycleDaysKey, out var storedDays) && CycleErrors(storedDays).Count == 0
            ? storedDays
            : Defaults.DefaultReviewCycleDays;
        var windows = TryRead<int[]>(stored, ExpiryReminderWindowsKey, out var storedWindows) && WindowErrors(storedWindows).Count == 0
            ? storedWindows
            : Defaults.ExpiryReminderWindows;
        return new AppSettingsValues(days, windows);
    }

    public async Task<int> GetDefaultReviewCycleDaysAsync(CancellationToken cancellationToken = default) =>
        (await GetAsync(cancellationToken)).DefaultReviewCycleDays;

    /// <summary>
    /// Validates and stores every setting. A changed default review cycle does not recompute NextReviewDue here;
    /// the review recompute service (Phase 2b) does that.
    /// </summary>
    public async Task<OperationResult<AppSettingsValues>> UpdateAsync(AppSettingsValues values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var errors = CycleErrors(values.DefaultReviewCycleDays).Concat(WindowErrors(values.ExpiryReminderWindows)).ToList();
        if (errors.Count > 0)
        {
            return OperationResult<AppSettingsValues>.Invalid(errors);
        }

        await UpsertAsync(DefaultReviewCycleDaysKey, JsonSerializer.Serialize(values.DefaultReviewCycleDays), cancellationToken);
        await UpsertAsync(ExpiryReminderWindowsKey, JsonSerializer.Serialize(values.ExpiryReminderWindows), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<AppSettingsValues>.Ok(await GetAsync(cancellationToken));
    }

    private static List<FieldError> CycleErrors(int days) =>
        days is < LookupService.MinReviewCycleDays or > LookupService.MaxReviewCycleDays
            ? [new FieldError("defaultReviewCycleDays", $"Use a number of days from {LookupService.MinReviewCycleDays} to {LookupService.MaxReviewCycleDays}.")]
            : [];

    private static List<FieldError> WindowErrors(IReadOnlyList<int>? windows)
    {
        var path = FieldPath.Root("expiryReminderWindows");
        if (windows is null || windows.Count == 0)
        {
            return [new FieldError(path, "Add at least one reminder window.")];
        }

        var errors = new List<FieldError>();
        var seen = new HashSet<int>();
        for (var i = 0; i < windows.Count; i++)
        {
            if (windows[i] is < MinReminderWindowDays or > MaxReminderWindowDays)
            {
                errors.Add(new FieldError(path.Index(i), $"Use a number of days from {MinReminderWindowDays} to {MaxReminderWindowDays}."));
            }
            else if (!seen.Add(windows[i]))
            {
                errors.Add(new FieldError(path.Index(i), "This window is already in the list."));
            }
        }

        if (errors.Count == 0 && !windows.SequenceEqual(windows.OrderDescending()))
        {
            errors.Add(new FieldError(path, "List the windows from longest to shortest, for example 90, 30, 7."));
        }

        return errors;
    }

    private static bool TryRead<T>(Dictionary<string, string> stored, string key, out T value)
    {
        value = default!;
        if (!stored.TryGetValue(key, out var json))
        {
            return false;
        }

        try
        {
            if (JsonSerializer.Deserialize<T>(json) is not { } parsed)
            {
                return false;
            }

            value = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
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
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 59, Total: 59`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Settings/SettingsService.cs tests/Vitals.Data.Tests/Settings/SettingsServiceTests.cs
git commit -m "feat(data): typed settings service

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: `TemplateService`

Operations:
- **Create:** a name that is unique (trimmed, ignoring case) among non-archived templates, `AppliesTo` System or Component, and a definition that passes `TemplateDefinitionValidator`. The result is version 1.
- **Save a new version** (`templateId`, `expectedVersion`, `definition`):
  - A stale `expectedVersion` is Conflict.
  - The definition is validated against all earlier versions.
  - If a rival saves the same version at the same moment, the `CurrentVersion` concurrency token or the (TemplateId, Version) key makes that a Conflict too.
- **Archive:** Conflict while any non-archived record uses the template. The message gives the count.
- **Read:** list templates, get the current definition, or get a specific version.

Definitions are stored with `VitalsJson.Options` through a small internal `TemplateDefinitionJson` helper. Core has no `TemplateDefinition.FromJson`, and Core does not change for this.

This is the first service that writes a user name. Every name goes through one internal helper, `UserStamp.Name(ICurrentUser)`, which trims it and cuts it to `ColumnLengths.UserName` (Decision 39). Phase 2b's services use the same helper.

**Files:**
- Create: `src/Vitals.Data/UserStamp.cs`, `src/Vitals.Data/Templates/TemplateDefinitionJson.cs`, `src/Vitals.Data/Templates/TemplateService.cs`
- Test: `tests/Vitals.Data.Tests/Support/TestUser.cs`, `tests/Vitals.Data.Tests/Services/UserStampTests.cs`, `tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs`

- [ ] **Step 1: Write the test user and the failing tests**

`tests/Vitals.Data.Tests/Support/TestUser.cs`:
```csharp
namespace Vitals.Data.Tests.Support;

internal sealed class TestUser(string displayName = "Michael Munnis") : ICurrentUser
{
    public Guid? UserId { get; } = Guid.CreateVersion7();

    public string DisplayName { get; } = displayName;
}
```

`tests/Vitals.Data.Tests/Services/UserStampTests.cs`:
```csharp
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Services;

public class UserStampTests
{
    [Fact]
    public void Names_are_trimmed()
    {
        Assert.Equal("Michael Munnis", UserStamp.Name(new TestUser("  Michael Munnis  ")));
    }

    [Fact]
    public void Long_names_are_cut_to_the_column_length()
    {
        var name = UserStamp.Name(new TestUser(new string('n', 300)));

        Assert.Equal(ColumnLengths.UserName, name.Length);
    }

    [Fact]
    public void A_blank_name_becomes_unknown_user()
    {
        Assert.Equal("Unknown user", UserStamp.Name(new TestUser("   ")));
    }
}
```

`tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs`:
```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Templates;

public sealed class TemplateServiceTests : IDisposable
{
    private static readonly TemplateDefinitionValidator Validator = new(FieldTypeRegistry.CreateDefault());

    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new();

    public void Dispose() => _database.Dispose();

    private TemplateService Service(VitalsDbContext db) => new(db, Validator, _clock, _user);

    private static FieldDefinition Field(string key, string type, string? settingsJson = null) => new()
    {
        Key = key,
        Section = "vendor",
        Label = key,
        Type = type,
        Settings = settingsJson is null ? null : JsonNode.Parse(settingsJson)!.AsObject(),
    };

    private static TemplateDefinition Vendor(params FieldDefinition[] fields) => new()
    {
        Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }],
        Fields = fields,
    };

    private static NewTemplate Vended(string name = "Vended System") =>
        new(name, TemplateAppliesTo.System, "Products bought from a vendor.", Vendor(Field("vendorName", "text")));

    private async Task<Guid> CreateAsync(NewTemplate? input = null)
    {
        await using var db = _database.CreateContext();
        return (await Service(db).CreateAsync(input ?? Vended())).Value!.Id;
    }

    [Fact]
    public async Task Create_stores_version_1_with_the_acting_user_and_time()
    {
        var id = await CreateAsync();

        await using var read = _database.CreateContext();
        var template = await read.Templates.SingleAsync();
        var version = await read.TemplateVersions.SingleAsync();
        Assert.Equal((1, "Michael Munnis", TestData.Now), (template.CurrentVersion, template.CreatedBy, template.CreatedAt));
        Assert.Equal((id, 1, "Michael Munnis", TestData.Now), (version.TemplateId, version.Version, version.CreatedBy, version.CreatedAt));
        var details = (await Service(read).GetAsync(id)).Value!;
        Assert.Equal("Vended System", details.Name);
        Assert.Equal("vendorName", Assert.Single(details.Definition.Fields).Key);
    }

    [Fact]
    public async Task A_long_display_name_is_cut_to_the_column_length()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new TemplateService(db, Validator, _clock, new TestUser(new string('n', 300))).CreateAsync(Vended())).IsOk);
        }

        await using var read = _database.CreateContext();
        var template = await read.Templates.SingleAsync();
        var version = await read.TemplateVersions.SingleAsync();
        Assert.All([template.CreatedBy, template.UpdatedBy, version.CreatedBy], name => Assert.Equal(ColumnLengths.UserName, name.Length));
    }

    [Fact]
    public async Task Create_trims_the_name_and_drops_a_blank_description()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).CreateAsync(new NewTemplate("  Interface  ", TemplateAppliesTo.Component, "   ", new TemplateDefinition()));

        Assert.Equal(("Interface", (string?)null, TemplateAppliesTo.Component), (result.Value!.Name, result.Value.Description, result.Value.AppliesTo));
    }

    [Fact]
    public async Task Create_reports_invalid_input_at_its_paths()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).CreateAsync(new NewTemplate(" ", (TemplateAppliesTo)7, new string('d', 2001), Vendor(Field("legacy", "hologram"))));

        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.Equal(
            [
                new FieldError("name", "Enter a name."),
                new FieldError("appliesTo", "Choose System or Component."),
                new FieldError("description", "Use at most 2000 characters."),
                new FieldError("fields[0].type", "Unknown field type 'hologram'."),
            ],
            result.Errors);
        Assert.Empty(await db.Templates.ToListAsync());
    }

    [Fact]
    public async Task Create_rejects_a_name_in_use_ignoring_case()
    {
        await CreateAsync();
        await using var db = _database.CreateContext();

        var result = await Service(db).CreateAsync(Vended("  vended SYSTEM "));

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("A template named Vended System already exists.", result.Message);
    }

    [Fact]
    public async Task Create_may_reuse_the_name_of_an_archived_template()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        Assert.True((await Service(db).ArchiveAsync(id)).IsOk);

        var result = await Service(db).CreateAsync(Vended());

        Assert.True(result.IsOk);
    }

    [Fact]
    public async Task Saving_creates_the_next_version_and_keeps_the_old_one()
    {
        var id = await CreateAsync();
        _clock.Advance(TimeSpan.FromHours(1));
        await using (var db = _database.CreateContext())
        {
            var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("contractNumber", "text")));
            Assert.Equal(2, result.Value!.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        var current = (await Service(read).GetAsync(id)).Value!;
        var first = (await Service(read).GetVersionAsync(id, 1)).Value!;
        Assert.Equal(["vendorName", "contractNumber"], current.Definition.Fields.Select(f => f.Key));
        Assert.Equal(TestData.Now.AddHours(1), current.UpdatedAt);
        Assert.Equal("vendorName", Assert.Single(first.Definition.Fields).Key);
        Assert.Equal(TestData.Now, first.CreatedAt);
    }

    [Fact]
    public async Task A_stale_expected_version_is_a_conflict()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        Assert.True((await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text")))).IsOk);

        var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text")));

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Someone else saved version 2 of this template. Reload it and make your changes again.", result.Message);
    }

    [Fact]
    public async Task A_field_type_is_checked_against_every_earlier_version()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        Assert.True((await Service(db).SaveNewVersionAsync(id, 1, Vendor())).IsOk);

        var result = await Service(db).SaveNewVersionAsync(id, 2, Vendor(Field("vendorName", "number")));

        Assert.Equal(new FieldError("fields[0].type", TemplateDefinitionValidator.TypeChangeMessage), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Saving_a_missing_template_is_not_found()
    {
        await using var db = _database.CreateContext();

        var result = await Service(db).SaveNewVersionAsync(Guid.NewGuid(), 1, Vendor());

        Assert.Equal(OperationStatus.NotFound, result.Status);
        Assert.Equal("This template does not exist.", result.Message);
    }

    [Fact]
    public async Task An_archived_template_cannot_get_a_new_version()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();
        await Service(db).ArchiveAsync(id);

        var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor());

        Assert.Equal("This template is archived, so it can't be changed.", result.Message);
    }

    [Fact]
    public async Task A_version_saved_by_someone_else_at_the_same_moment_is_a_conflict()
    {
        var id = await CreateAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await Service(other).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("rival", "text")))).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await Service(db).SaveNewVersionAsync(id, 1, Vendor(Field("vendorName", "text"), Field("mine", "text")));
            Assert.Equal("Someone else saved version 2 of this template. Reload it and make your changes again.", result.Message);
        }

        await using var read = _database.CreateContext();
        Assert.Contains((await Service(read).GetAsync(id)).Value!.Definition.Fields, f => f.Key == "rival");
        Assert.Equal(2, await read.TemplateVersions.CountAsync());
    }

    [Theory]
    [InlineData(1, "This template is used by 1 record, so it can't be archived.")]
    [InlineData(2, "This template is used by 2 records, so it can't be archived.")]
    public async Task Archiving_is_blocked_while_records_use_the_template(int records, string message)
    {
        await CreateAsync();
        await using var db = _database.CreateContext();
        var template = await db.Templates.SingleAsync();
        for (var i = 0; i < records; i++)
        {
            db.Add(TestData.System(template, $"System {i}"));
        }

        var archived = TestData.System(template, "Old system");
        archived.IsArchived = true;
        db.Add(archived);
        await db.SaveChangesAsync();

        var result = await Service(db).ArchiveAsync(template.Id);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal(message, result.Message);
    }

    [Fact]
    public async Task Archived_templates_are_listed_only_on_request()
    {
        var id = await CreateAsync();
        await CreateAsync(new NewTemplate("Interface", TemplateAppliesTo.Component, null, new TemplateDefinition()));
        await using var db = _database.CreateContext();

        var result = await Service(db).ArchiveAsync(id);

        Assert.True(result.Value!.IsArchived);
        Assert.Equal(["Interface"], (await Service(db).ListAsync()).Select(t => t.Name));
        Assert.Equal(["Interface", "Vended System"], (await Service(db).ListAsync(includeArchived: true)).Select(t => t.Name));
    }

    [Fact]
    public async Task Missing_templates_and_versions_are_not_found()
    {
        var id = await CreateAsync();
        await using var db = _database.CreateContext();

        Assert.Equal(OperationStatus.NotFound, (await Service(db).GetAsync(Guid.NewGuid())).Status);
        Assert.Equal("This template version does not exist.", (await Service(db).GetVersionAsync(id, 2)).Message);
        Assert.Equal(OperationStatus.NotFound, (await Service(db).ArchiveAsync(Guid.NewGuid())).Status);
    }

    [Fact]
    public void Definitions_are_stored_as_camel_case_json_with_their_settings()
    {
        var definition = Vendor(Field("certificates", "list", """{"itemType":"certificate"}"""));

        var json = TemplateDefinitionJson.Serialize(definition);
        var read = TemplateDefinitionJson.Deserialize(json);

        Assert.StartsWith("""{"sections":[{"key":"vendor","title":"Vendor","order":40}],"fields":[{"key":"certificates",""", json);
        Assert.Equal("certificate", read.Fields[0].Settings!["itemType"]!.GetValue<string>());
    }

    /// <summary>Runs an action just before the first save of the context it is attached to.</summary>
    private sealed class BeforeFirstSave(Func<Task> action) : SaveChangesInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await action();
            }

            return result;
        }
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: build FAILS with errors such as `error CS0103: The name 'UserStamp' does not exist in the current context` and `error CS0246: The type or namespace name 'TemplateService' could not be found`.

- [ ] **Step 3: Write the user stamp, the JSON helper and the service**

`src/Vitals.Data/UserStamp.cs`:
```csharp
using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// The acting user's name as every service writes it to CreatedBy, UpdatedBy and similar columns: trimmed and cut to
/// <see cref="ColumnLengths.UserName"/>. SQL Server rejects a longer value; SQLite would silently store it.
/// </summary>
internal static class UserStamp
{
    public const string Unknown = "Unknown user";

    public static string Name(ICurrentUser user)
    {
        var name = user.DisplayName?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Unknown;
        }

        return name.Length <= ColumnLengths.UserName ? name : name[..ColumnLengths.UserName];
    }
}
```

`src/Vitals.Data/Templates/TemplateDefinitionJson.cs`:
```csharp
using System.Text.Json;
using Vitals.Core;
using Vitals.Core.Templates;

namespace Vitals.Data.Templates;

/// <summary>Reads and writes TemplateVersions.Definition with the shared <see cref="VitalsJson.Options"/>.</summary>
internal static class TemplateDefinitionJson
{
    public static string Serialize(TemplateDefinition definition) => JsonSerializer.Serialize(definition, VitalsJson.Options);

    public static TemplateDefinition Deserialize(string json) =>
        JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options) ?? new TemplateDefinition();
}
```

`src/Vitals.Data/Templates/TemplateService.cs`:
```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;

namespace Vitals.Data.Templates;

public sealed record NewTemplate(string Name, TemplateAppliesTo AppliesTo, string? Description, TemplateDefinition Definition);

public sealed record TemplateSummary(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy);

/// <summary>A template with the definition of its current version.</summary>
public sealed record TemplateDetails(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy,
    TemplateDefinition Definition);

public sealed record TemplateVersionDetails(Guid TemplateId, int Version, TemplateDefinition Definition, DateTime CreatedAt, string CreatedBy);

/// <summary>
/// Templates and their immutable versions (spec 4.2). Names are unique among non-archived templates, compared trimmed
/// and ignoring case. Definition errors use the template validator's paths (<c>fields[2].type</c>, <c>sections[0].key</c>).
/// </summary>
public sealed class TemplateService(VitalsDbContext db, TemplateDefinitionValidator validator, TimeProvider clock, ICurrentUser user)
{
    private const string MissingMessage = "This template does not exist.";

    public async Task<IReadOnlyList<TemplateSummary>> ListAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        var query = db.Templates.AsNoTracking();
        if (!includeArchived)
        {
            query = query.Where(t => !t.IsArchived);
        }

        var rows = await query.ToListAsync(cancellationToken);
        return rows.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(ToSummary).ToList();
    }

    public async Task<OperationResult<TemplateDetails>> GetAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateDetails>.NotFound(MissingMessage);
        }

        var version = await db.TemplateVersions
            .AsNoTracking()
            .SingleAsync(v => v.TemplateId == templateId && v.Version == template.CurrentVersion, cancellationToken);
        return OperationResult<TemplateDetails>.Ok(ToDetails(template, version.Definition));
    }

    public async Task<OperationResult<TemplateVersionDetails>> GetVersionAsync(Guid templateId, int version, CancellationToken cancellationToken = default)
    {
        var row = await db.TemplateVersions
            .AsNoTracking()
            .SingleOrDefaultAsync(v => v.TemplateId == templateId && v.Version == version, cancellationToken);
        return row is null
            ? OperationResult<TemplateVersionDetails>.NotFound("This template version does not exist.")
            : OperationResult<TemplateVersionDetails>.Ok(new TemplateVersionDetails(
                row.TemplateId,
                row.Version,
                TemplateDefinitionJson.Deserialize(row.Definition),
                row.CreatedAt,
                row.CreatedBy));
    }

    /// <summary>Creates a template and its version 1.</summary>
    public async Task<OperationResult<TemplateDetails>> CreateAsync(NewTemplate input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var name = input.Name?.Trim() ?? string.Empty;
        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        var errors = new List<FieldError>();
        if (name.Length == 0)
        {
            errors.Add(new FieldError("name", "Enter a name."));
        }
        else if (name.Length > ColumnLengths.Name)
        {
            errors.Add(new FieldError("name", $"Use at most {ColumnLengths.Name} characters."));
        }

        if (!Enum.IsDefined(input.AppliesTo))
        {
            errors.Add(new FieldError("appliesTo", "Choose System or Component."));
        }

        if (description?.Length > ColumnLengths.Description)
        {
            errors.Add(new FieldError("description", $"Use at most {ColumnLengths.Description} characters."));
        }

        if (input.Definition is null)
        {
            errors.Add(new FieldError("definition", "Add a template definition."));
        }
        else
        {
            errors.AddRange(validator.Validate(input.Definition));
        }

        if (errors.Count > 0)
        {
            return OperationResult<TemplateDetails>.Invalid(errors);
        }

        if (await FindActiveNameAsync(name, cancellationToken) is { } taken)
        {
            return OperationResult<TemplateDetails>.Conflict($"A template named {taken} already exists.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var json = TemplateDefinitionJson.Serialize(input.Definition!);
        var template = new TemplateEntity
        {
            Name = name,
            AppliesTo = input.AppliesTo,
            Description = description,
            CurrentVersion = 1,
            CreatedAt = now,
            CreatedBy = by,
            UpdatedAt = now,
            UpdatedBy = by,
        };
        db.Templates.Add(template);
        db.TemplateVersions.Add(new TemplateVersionEntity
        {
            TemplateId = template.Id,
            Version = 1,
            Definition = json,
            CreatedAt = now,
            CreatedBy = by,
        });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<TemplateDetails>.Ok(ToDetails(template, json));
    }

    /// <summary>
    /// Saves <paramref name="definition"/> as the next version. <paramref name="expectedVersion"/> is the version the
    /// administrator edited; if someone else saved since, the result is Conflict and nothing is written.
    /// A field may never change type from the one it had in any earlier version.
    /// </summary>
    public async Task<OperationResult<TemplateDetails>> SaveNewVersionAsync(
        Guid templateId,
        int expectedVersion,
        TemplateDefinition definition,
        CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateDetails>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            return OperationResult<TemplateDetails>.Conflict("This template is archived, so it can't be changed.");
        }

        if (template.CurrentVersion != expectedVersion)
        {
            return OperationResult<TemplateDetails>.Conflict(StaleMessage(template.CurrentVersion));
        }

        if (definition is null)
        {
            return OperationResult<TemplateDetails>.Invalid("definition", "Add a template definition.");
        }

        var earlier = await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId)
            .Select(v => v.Definition)
            .ToListAsync(cancellationToken);
        var errors = validator.Validate(definition, earlier.Select(TemplateDefinitionJson.Deserialize).ToList());
        if (errors.Count > 0)
        {
            return OperationResult<TemplateDetails>.Invalid(errors);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var json = TemplateDefinitionJson.Serialize(definition);
        var next = template.CurrentVersion + 1;
        db.TemplateVersions.Add(new TemplateVersionEntity
        {
            TemplateId = templateId,
            Version = next,
            Definition = json,
            CreatedAt = now,
            CreatedBy = by,
        });
        template.CurrentVersion = next;
        template.UpdatedAt = now;
        template.UpdatedBy = by;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // CurrentVersion is a concurrency token and (TemplateId, Version) is the key, so a rival save of the same
            // version fails here. Report it like a stale expectedVersion; anything else is a real error.
            db.ChangeTracker.Clear();
            var current = await db.Templates
                .AsNoTracking()
                .Where(t => t.Id == templateId)
                .Select(t => t.CurrentVersion)
                .SingleAsync(cancellationToken);
            if (current != expectedVersion)
            {
                return OperationResult<TemplateDetails>.Conflict(StaleMessage(current));
            }

            throw;
        }

        return OperationResult<TemplateDetails>.Ok(ToDetails(template, json));
    }

    /// <summary>Archives a template. Blocked while any non-archived record uses it. Archiving twice is fine.</summary>
    public async Task<OperationResult<TemplateSummary>> ArchiveAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateSummary>.NotFound(MissingMessage);
        }

        if (!template.IsArchived)
        {
            var inUse = await db.Records.CountAsync(r => r.TemplateId == templateId && !r.IsArchived, cancellationToken);
            if (inUse > 0)
            {
                return OperationResult<TemplateSummary>.Conflict(
                    $"This template is used by {inUse} {(inUse == 1 ? "record" : "records")}, so it can't be archived.");
            }

            template.IsArchived = true;
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            template.UpdatedBy = UserStamp.Name(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        return OperationResult<TemplateSummary>.Ok(ToSummary(template));
    }

    /// <summary>Compared in memory: SQLite and SQL Server compare strings with different case rules.</summary>
    private async Task<string?> FindActiveNameAsync(string name, CancellationToken cancellationToken)
    {
        var names = await db.Templates.AsNoTracking().Where(t => !t.IsArchived).Select(t => t.Name).ToListAsync(cancellationToken);
        return names.FirstOrDefault(n => string.Equals(n.Trim(), name, StringComparison.OrdinalIgnoreCase));
    }

    private static string StaleMessage(int currentVersion) =>
        $"Someone else saved version {currentVersion} of this template. Reload it and make your changes again.";

    private static TemplateSummary ToSummary(TemplateEntity t) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy);

    private static TemplateDetails ToDetails(TemplateEntity t, string definitionJson) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy, TemplateDefinitionJson.Deserialize(definitionJson));
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 79, Total: 79`.

`A_version_saved_by_someone_else_at_the_same_moment_is_a_conflict` exercises the `catch (DbUpdateException)` path. An interceptor saves a rival version 2 just before this context's save. Without the catch, the test fails with `UNIQUE constraint failed: TemplateVersions.TemplateId, TemplateVersions.Version`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/UserStamp.cs src/Vitals.Data/Templates/TemplateDefinitionJson.cs src/Vitals.Data/Templates/TemplateService.cs tests/Vitals.Data.Tests/Support/TestUser.cs tests/Vitals.Data.Tests/Services/UserStampTests.cs tests/Vitals.Data.Tests/Templates/TemplateServiceTests.cs
git commit -m "feat(data): template service with versioning, name rules and archive guard

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: `DbFieldValidationContext`, the preloaded validation snapshot

`static Task<DbFieldValidationContext> CreateAsync(VitalsDbContext db, Guid? recordId, RecordDocument document, CancellationToken)` loads everything before validation:
- **Codes:** all Environment codes and all LinkType codes, active and inactive. Inactive codes stay valid on existing values.
- **Attachments:** the record's own attachment ids.
- **Records:** which of the record ids referenced in the document exist. It walks the document's values for properties named `recordId` whose value parses as a Guid, at any depth.

Code lookups ignore case; the class documents this.

**Files:**
- Create: `src/Vitals.Data/Validation/DbFieldValidationContext.cs`
- Test: `tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs`

- [ ] **Step 1: Write the failing tests**

`tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs`:
```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;
using Vitals.Data.Validation;

namespace Vitals.Data.Tests.Validation;

public sealed class DbFieldValidationContextTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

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

    private static RecordDocument Document(string valuesJson) => new() { Values = JsonNode.Parse(valuesJson)!.AsObject() };

    [Fact]
    public async Task Environment_codes_ignore_case_and_include_inactive_ones()
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Code == "Integration")).IsActive = false;
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.True(context.IsKnownEnvironment("production"));
        Assert.True(context.IsKnownEnvironment("Integration"));
        Assert.False(context.IsKnownEnvironment("Staging"));
        Assert.False(context.IsKnownEnvironment("depends-on"));
    }

    [Fact]
    public async Task Link_type_codes_ignore_case_and_include_inactive_ones()
    {
        await using var db = _database.CreateContext();
        (await db.LookupValues.SingleAsync(l => l.Code == "replaced-by")).IsActive = false;
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.True(context.IsKnownLinkType("DEPENDS-ON"));
        Assert.True(context.IsKnownLinkType("replaced-by"));
        Assert.False(context.IsKnownLinkType("blocks"));
        Assert.False(context.IsKnownLinkType("Production"));
    }

    [Fact]
    public async Task Only_the_record_s_own_attachments_belong_to_it()
    {
        await using var db = _database.CreateContext();
        var harbor = await TestData.AddSystemAsync(db);
        var erp = TestData.System(await db.Templates.SingleAsync(), "Riverton ERP");
        db.Add(erp);
        var diagram = Attachment(harbor.Id, "harbor-architecture.png");
        var other = Attachment(erp.Id, "erp-contract.pdf");
        db.AddRange(diagram, other);
        await db.SaveChangesAsync();

        var context = await DbFieldValidationContext.CreateAsync(db, harbor.Id, new RecordDocument());
        var newRecord = await DbFieldValidationContext.CreateAsync(db, null, new RecordDocument());

        Assert.True(context.IsRecordAttachment(diagram.Id));
        Assert.False(context.IsRecordAttachment(other.Id));
        Assert.False(newRecord.IsRecordAttachment(diagram.Id));
    }

    [Fact]
    public async Task Records_referenced_anywhere_in_the_document_are_looked_up()
    {
        await using var db = _database.CreateContext();
        await TestData.AddSystemAsync(db);
        var template = await db.Templates.SingleAsync();
        var erp = TestData.System(template, "Riverton ERP");
        var peopleTrack = TestData.System(template, "PeopleTrack");
        db.AddRange(erp, peopleTrack);
        await db.SaveChangesAsync();
        var missing = Guid.NewGuid();
        var document = Document($$"""
            {
              "upstream": { "id": "{{Guid.NewGuid()}}", "recordId": "{{erp.Id.ToString().ToUpperInvariant()}}" },
              "dependencies": [ { "id": "{{Guid.NewGuid()}}", "recordId": "{{missing}}", "linkType": "depends-on" } ],
              "notes": { "recordId": "not-a-guid", "other": 42 }
            }
            """);

        var context = await DbFieldValidationContext.CreateAsync(db, null, document);

        Assert.True(context.RecordExists(erp.Id));
        Assert.False(context.RecordExists(missing));
        Assert.False(context.RecordExists(peopleTrack.Id));
    }

    [Fact]
    public void Referenced_record_ids_are_found_at_any_depth()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var values = JsonNode.Parse($$$"""{"x":[{"y":{"recordId":"{{{a}}}"}},[{"recordId":"{{{b}}}"}]],"recordId":7,"z":{"RecordId":"{{{Guid.NewGuid()}}}"}}""");

        Assert.Equal(new HashSet<Guid> { a, b }, DbFieldValidationContext.ReferencedRecordIds(values));
    }

    [Fact]
    public async Task The_document_processor_validates_against_the_database()
    {
        await using var db = _database.CreateContext();
        var missing = Guid.NewGuid();
        var template = new TemplateDefinition
        {
            Fields = [new FieldDefinition { Key = "upstream", Section = "overview", Label = "Upstream system", Type = "recordLink" }],
        };
        var document = Document($$"""
            {
              "upstream": { "recordId": "{{missing}}" },
              "environments": [ { "host": "hrapp-p01.corp.riverton.gov", "environment": "production" } ]
            }
            """);
        var context = await DbFieldValidationContext.CreateAsync(db, null, document);

        var result = new DocumentProcessor(FieldTypeRegistry.CreateDefault()).Process(document, template, context);

        Assert.Equal(new FieldError("values.upstream.recordId", "The linked system or component no longer exists."), Assert.Single(result.Errors));
    }

    private static AttachmentEntity Attachment(Guid recordId, string fileName) => new()
    {
        RecordId = recordId,
        FileName = fileName,
        ContentType = "application/octet-stream",
        SizeBytes = 1024,
        Sha256 = new string('a', 64),
        StoragePath = Guid.NewGuid().ToString("N"),
        UploadedAt = TestData.Now,
        UploadedBy = "Test",
    };
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: build FAILS with `error CS0234: The type or namespace name 'Validation' does not exist in the namespace 'Vitals.Data'`.

- [ ] **Step 3: Write the snapshot**

`src/Vitals.Data/Validation/DbFieldValidationContext.cs`:
```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Lookups;

namespace Vitals.Data.Validation;

/// <summary>
/// The database implementation of <see cref="IFieldValidationContext"/>: a snapshot loaded once, before a record
/// document is validated, so field types never wait on I/O. It holds:
/// <list type="bullet">
/// <item>every Environment and LinkType code, active and inactive (inactive codes stay valid on existing values;
/// keeping them out of pickers for new values is the client's job);</item>
/// <item>the ids of the record's own attachments (none for a record that is not saved yet);</item>
/// <item>which of the record ids referenced by the document exist (archived records count as existing).
/// Ids the document does not reference are not loaded, so <see cref="RecordExists"/> is false for them.</item>
/// </list>
/// Codes are compared ignoring case (<see cref="StringComparer.OrdinalIgnoreCase"/>), the same rule
/// <see cref="LookupService"/> applies, so "production" matches the code "Production".
/// </summary>
public sealed class DbFieldValidationContext : IFieldValidationContext
{
    private const string RecordIdProperty = "recordId";

    private readonly HashSet<string> _environments;
    private readonly HashSet<string> _linkTypes;
    private readonly HashSet<Guid> _attachments;
    private readonly HashSet<Guid> _existingRecords;

    private DbFieldValidationContext(
        HashSet<string> environments,
        HashSet<string> linkTypes,
        HashSet<Guid> attachments,
        HashSet<Guid> existingRecords)
    {
        _environments = environments;
        _linkTypes = linkTypes;
        _attachments = attachments;
        _existingRecords = existingRecords;
    }

    /// <param name="recordId">The record being saved, or null for a new record.</param>
    /// <param name="document">The incoming document; every <c>recordId</c> property in its values is looked up.</param>
    public static async Task<DbFieldValidationContext> CreateAsync(
        VitalsDbContext db,
        Guid? recordId,
        RecordDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(document);

        var codes = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.Environment || l.Category == LookupCategories.LinkType)
            .Select(l => new { l.Category, l.Code })
            .ToListAsync(cancellationToken);

        List<Guid> attachments = recordId is { } id
            ? await db.Attachments.AsNoTracking().Where(a => a.RecordId == id).Select(a => a.Id).ToListAsync(cancellationToken)
            : [];

        var referenced = ReferencedRecordIds(document.Values).ToList();
        List<Guid> existing = referenced.Count == 0
            ? []
            : await db.Records.AsNoTracking().Where(r => referenced.Contains(r.Id)).Select(r => r.Id).ToListAsync(cancellationToken);

        return new DbFieldValidationContext(
            codes.Where(c => c.Category == LookupCategories.Environment).Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
            codes.Where(c => c.Category == LookupCategories.LinkType).Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
            [.. attachments],
            [.. existing]);
    }

    public bool IsKnownEnvironment(string code) => _environments.Contains(code.Trim());

    public bool IsRecordAttachment(Guid attachmentId) => _attachments.Contains(attachmentId);

    public bool RecordExists(Guid recordId) => _existingRecords.Contains(recordId);

    public bool IsKnownLinkType(string code) => _linkTypes.Contains(code.Trim());

    /// <summary>Every property named exactly <c>recordId</c> whose value is a string that parses as a GUID, at any depth.</summary>
    internal static HashSet<Guid> ReferencedRecordIds(JsonNode? node)
    {
        var ids = new HashSet<Guid>();
        Collect(node, ids);
        return ids;
    }

    private static void Collect(JsonNode? node, HashSet<Guid> ids)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, child) in obj)
                {
                    if (name == RecordIdProperty
                        && child is JsonValue value
                        && value.TryGetValue<string>(out var text)
                        && Guid.TryParse(text, out var id))
                    {
                        ids.Add(id);
                    }
                    else
                    {
                        Collect(child, ids);
                    }
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Collect(item, ids);
                }

                break;
        }
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 85, Total: 85`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Validation/DbFieldValidationContext.cs tests/Vitals.Data.Tests/Validation/DbFieldValidationContextTests.cs
git commit -m "feat(data): preloaded database validation context

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 11: Register the domain services

**Files:**
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing test**

`tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`:
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Wiring;

public class DomainServiceRegistrationTests
{
    [Fact]
    public void Domain_services_resolve_per_scope()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .Build();
        using var provider = new ServiceCollection()
            .AddVitalsData(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.NotNull(first.ServiceProvider.GetRequiredService<LookupService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<SettingsService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<TemplateService>(), first.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<TemplateService>(), second.ServiceProvider.GetRequiredService<TemplateService>());
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~DomainServiceRegistrationTests"`
Expected: `Failed: 1`, with `System.InvalidOperationException : No service for type 'Vitals.Data.Lookups.LookupService' has been registered.`

- [ ] **Step 3: Register the services**

Replace `src/Vitals.Data/ServiceCollectionExtensions.cs` with:
```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Lookups;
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

        services.TryAddScoped<LookupService>();
        services.TryAddScoped<SettingsService>();
        services.TryAddScoped<TemplateService>();
        return services;
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 86, Total: 86`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): register the domain services

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 12: README and final verification

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Document migrations and the new projects**

In `README.md`, insert this section between `## Test` (and its code block) and `## Layout`:

````markdown
## Database migrations

SQLite (the default for development and tests) and SQL Server each have their own migrations project. After changing the model in `src/Vitals.Data`, add a migration for both providers. The `dotnet-ef` tool version is pinned in `.config/dotnet-tools.json`:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet ef migrations add <Name> --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Neither command needs a database or runs the API. `dotnet test` fails if the model has changes that no migration covers.
````

In the `## Layout` table, replace the `src/Vitals.Api` row with these three rows:

```markdown
| `src/Vitals.Data` | EF Core DbContext, entities and domain services (templates, lookups, settings). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host and HTTP endpoints. |
```

- [ ] **Step 2: Run everything from clean**

```bash
dotnet clean Vitals.slnx && dotnet build Vitals.slnx && dotnet test Vitals.slnx
```

Expected: `Build succeeded` with `0 Warning(s)` and `0 Error(s)`, and:
- `Vitals.Core.Tests`: `Passed: 416`
- `Vitals.Data.Tests`: `Passed: 86`
- `Vitals.Api.Tests`: `Passed: 10`

No `.db` files are created (`find . -name '*.db' -not -path './.git/*'` prints nothing).

- [ ] **Step 3: Commit**

```bash
git add README.md
git commit -m "docs: README database migrations and data projects

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 2a exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 416 Core, 86 Data and 10 Api tests.
- `Vitals.Data` maps every Foundation table except Identity, `UserPreferences`, `SecretValues` and `AuditEvents`:
  - Records (TPH)
  - Templates and TemplateVersions
  - KnowledgeEntries, Reviews, RecordLinks and Attachments
  - LookupValues, AppSettings and Counters
  - ExpiryWatches and FieldIndex
- The model follows the portable conventions: UTC timestamps, `DateOnly` dates, string enums, JSON as text, Guid v7 ids assigned in code, and concurrency tokens. Every keyed string column has an explicit length, and every key fits SQL Server's index size limits.
- Each provider has an `Initial` migration made with the local `dotnet-ef` 10.0.12 through its design-time factory.
  - The SQLite migrations build an empty database.
  - Neither provider has pending model changes.
  - The SQL Server checks run without a connection.
- `services.AddVitalsData(configuration)` selects the provider from `Database:Provider` and `ConnectionStrings:Vitals`. It also registers the Core services, `TimeProvider.System`, `SystemUser` and the lookup, settings and template services. `src/Vitals.Api` is unchanged.
- `LookupService`, `SettingsService` and `TemplateService` enforce the rules in spec 4.2, 4.5 and 10 and return `OperationResult<T>`.
- A LinkType code used inside a record document counts as in use.
- Every user name written to a `*By` column goes through `UserStamp` and fits its column.
- `DbFieldValidationContext` supplies the preloaded snapshot that `DocumentProcessor` validates against.
- The Phase 1 carry-forward fix for stored record-only fields of a partly unknown type is in Core, with tests.
- [ ] **First run on a Windows development machine:** run `dotnet tool restore`, then `dotnet tool run dotnet-ef database update --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --connection "<a real SQL Server connection string>"` against a scratch database. It must apply `Initial` cleanly. This is the first time the SQL Server migration meets a real server.

## Next: Phase 2b (separate plan)

These are firm requirements, not suggestions.

- **`RecordService`:**
  - create, update, archive, restore and move systems and components
  - **Templates:** the template's `AppliesTo` must match the record kind (System or Component). A new record may not use an archived template.
  - **Structure:**
    - a component's parent component must belong to the same system
    - depth is at most two (system → component → sub-component), re-checked on move
    - moving to another system is out of scope
  - **Names:** unique among siblings, ignoring case, re-checked on restore
  - **Lookup spelling:** store `TypeCode`, `ClassCode`, `server.environment` and `recordLink.linkType` values with the lookup's stored spelling. SQLite compares case-sensitively and SQL Server ignores case, so this keeps the two databases behaving the same. Lookups match ignoring case.
    - `TypeCode` and `ClassCode` must be active lookups for new values. A value the record already holds stays valid when inactive.
  - **Validation:** `DocumentProcessor` runs with `DbFieldValidationContext`
  - **Projections:**
    - rebuilt on every save with `RecordProjector`, `ExpiryWatchEntity.Create` and `FieldIndexEntity.Create`, including the new `LinkType` terms
    - archive and restore keep projection rows; dashboards and reminders filter archived records out through a join on `Records.IsArchived`
  - **Concurrency:** the editor-owned versus server-owned `ConcurrencyStamp` rules. A stale stamp is Conflict and returns the current stamp.
  - **Template upgrade:** `upgrade-template` returns the record with its errors and carries unknown values forward.
  - **Review date:** `NextReviewDue` on save
  - **Rollup:** the system rollup of `ExpiryWatches`
  - **User names:** every `*By` value is written through `UserStamp.Name`
- **`KnowledgeEntryService`:**
  - the next number comes from `Counters` (an `ExecuteUpdate` increment, then a read, inside the transaction)
  - one retry on a unique-index violation
  - the `KnowledgeEntry` counter row is created when it is missing, until Phase 5 seeds it
- **`ReviewService`:** add a review and update `LastReviewed*` and `NextReviewDue`, without touching the stamp.
- **`LinkService`:**
  - add and delete `RecordLinks` and supply the inverse labels
  - the LinkType must be an active lookup, stored with its lookup spelling
  - no self-links (From = To): Invalid
  - a duplicate (From, To, LinkType) is Conflict, checked before saving; the unique index from `Initial` is the safety net
  - both records must exist
- **Review recompute service:** recompute `NextReviewDue` when a system's class changes (the system and its components). Call it from `LookupService.ReplaceCategoryAsync` when a `ReviewCycleDays` changes, and from `SettingsService.UpdateAsync` when the default cycle changes.

### Added after the schema review (firm requirements for 2b)

- **Conflicts carry the current stamp.** `OperationResult<T>` must be able to return a value on Conflict, so a stale record save returns the current `ConcurrencyStamp` (spec §5).
- **Server-owned writes retry.** Reviews, `NextReviewDue` recomputes and cascaded archives still include `ConcurrencyStamp` in the update's WHERE clause. When one of them collides with an editor's save, reload and retry once instead of failing.

- **Archived templates.** `RecordService` must refuse a template that is archived at save time. Archiving a template can race with creating a record that uses it, and the record-time check is the backstop.
- **A rare race to accept.** A code can be deleted while a record that uses it is being saved, because the in-use check and the delete aren't atomic. The two saves can also race the other way: a template can get a new version in the moment it is being archived. Both are logged as accepted.
- **Classes are loaded once.** The review recompute loads the classes' review cycles once per run, not once per record.

## Notes for Phase 3

- **Test database wiring.** The Testing environment needs one shared in-memory SQLite connection, kept open for the factory's lifetime. Add an overload, `AddVitalsData(IConfiguration, DbConnection)`, that configures `UseSqlite(connection)` with the SQLite migrations assembly. The alternative is an `AddDbContext<VitalsDbContext>(o => o.UseSqlite(connection))` call made after `AddVitalsData`: Task 5 pins that it works, but the overload says what it means.
- **Identity in the same context.** `VitalsDbContext` will derive from `IdentityDbContext<…, Guid>`. `OnModelCreating` must then call `base.OnModelCreating(modelBuilder)` before applying the configurations.
  - The Identity tables arrive in a new migration for each provider.
  - The key-size test from Task 6 will flag Identity's string keys that have no explicit length, and the composite keys of `AspNetUserLogins` and `AspNetUserTokens`: unsized they become `nvarchar(450)` each, more than 900 bytes. Set `options.Stores.MaxLengthForKeys = 128` in `AddIdentityCore`, and keep the test strict.
- **`LockoutEnd`.** Identity's `LockoutEnd` is a `DateTimeOffset?`. Treat it as the one accepted exception to "no `DateTimeOffset` columns", because it is only compared in memory by Identity and never in queries. Otherwise convert it with a `DateTimeOffset` → UTC `DateTime` value converter. Decide when Identity is added, and log it.
- **Acting user.** Register the HTTP-based `ICurrentUser` before calling `AddVitalsData` (Decision 34).

### Added after the schema review

- **The API references both migrations assemblies.** `src/Vitals.Api` must reference `Vitals.Data.Sqlite` and `Vitals.Data.SqlServer`. EF loads the migrations assembly by name at runtime, so a missing reference only fails at startup.
- **`AuditEvents.EntityId` is a sized string** (Phase 4), not a Guid. AppSettings has a string key and TemplateVersions has a composite key.
- **SQL Server 2016 or later is required.** Index keys up to 1,700 bytes depend on it; older versions allow 900. Put this in the README when deployment is documented.
- **Guid v7 ordering on SQL Server is accepted.** SQL Server sorts `uniqueidentifier` by its last bytes, so new rows land in random places in the clustered index. This is irrelevant at a few hundred systems.

## Status at merge (recorded after execution)

- **Final counts:** Core 420, Data 117, Api 10, with 0 warnings. The counts in Tasks 5–12 are lower because review fixes added tests.
- **What changed after review:**
  - projection foreign keys on SystemId
  - relaxed JSON escaping for string lists
  - `KnowledgeEntries.Number` is a long
  - SQLite NOCASE on lookup codes
  - versioned lookups and settings (`Versions.SaveAsync`)
  - `LookupValues.InverseLabel`
  - surrogate-safe truncation
  - strict provider names
  - the `Initial` migration was regenerated several times; it has never been applied anywhere
- **Moved to after merge (Phase 3 checklist):** the first `dotnet tool run dotnet-ef database update` against a real SQL Server on a Windows development machine. No SQL Server is available on the Mac where this phase was built.

### More notes for Phase 2b
- **Copy `Versions.SaveAsync`.** Concurrency failures, or a database error after which the version moved, become Conflict. Everything else is rethrown.
- **Use a separate connection for race tests that involve transactions** (for example a temporary file database). With the shared connection, a rival save made while a transaction is open joins that transaction, so `BeforeFirstSave` race tests no longer model a real rival once a service opens its own transaction (the knowledge-entry counter, projection rebuilds).
- **`LinkService` uses `LookupValue.InverseLabel`** for the other side of a link.

### More notes for Phase 3
- **Testing-environment database:** use a named shared-cache in-memory SQLite database (`Data Source=vitals-test-{guid};Mode=Memory;Cache=Shared`) with one connection kept open for its lifetime. Each context opens its own connection, so concurrent API test requests are safe. One shared `DbConnection` is not thread-safe.
- **First run on SQL Server:** the Windows check described above.
- **Lookup PUT (Phase 3):** an administrator's edit must start from the list that includes inactive values. Saving an active-only list would delete unused inactive codes, or return a 409 for inactive codes still in use. The API returns inactive values to administrators.
- **Knowledge-entry numbers (2b):** `Counters.Value` is now a concurrency token. The single-statement increment (`ExecuteUpdate`) is unaffected. Code that loads and changes the counter entity must expect a concurrency failure and retry.
- **Seed wording (Phase 5):** use "Required by" as the inverse label for "Depends on". It matches the entity comment and the tests, and the spec example should change to match.
