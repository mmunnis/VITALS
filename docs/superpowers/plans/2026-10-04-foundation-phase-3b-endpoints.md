# VITALS Foundation, Phase 3b: the domain endpoints (systems, components, records, templates, knowledge entries, reviews, links, lookups and settings). Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Put the Phase 2 domain services behind the Phase 3a host, so systems, components, templates, knowledge entries, reviews, links, lookups and settings can be created, read, changed and archived through `/api/v1`:
- systems: the paged and filtered list, the record read model, create, the whole-record save with its concurrency stamp, archive, and restore
- components: the system's tree, the read model, create with an optional placement, the whole-record save, archive, and move
- `records/{id}/upgrade-template`, which answers 200 with the upgraded record and the errors of the values it carried over
- templates: list, read, read a version, create, save a new version against `expectedVersion`, archive
- knowledge entries, reviews and links on any record
- lookups (every value, inactive ones included) and settings, both saved against the version that was read
- explicit request and response contracts for all of them, an OpenAPI document that types every operation (numbers included), and tests per resource for the happy path, validation errors at their documented paths, 404, 409, roles and the antiforgery token

**Architecture:**
- **Shape.** One file per area in `src/Vitals.Api/Endpoints/`, each a `Map…Endpoints(this RouteGroupBuilder api)` extension called from `Program.cs` on the `/api/v1` group (which already requires `CanRead` and the antiforgery token on every unsafe method). Writes add `RequireAuthorization(Policies.CanEdit)` or `Policies.CanAdminister`. Every handler is one service call mapped by `ApiResults` (or `TypedResults.Ok` where the service returns a plain value: the templates list and the settings).
- **Contracts.** Request and response records live in `src/Vitals.Api/Contracts/<Area>Contracts.cs`. Responses map from the service models with a static `From`; requests map to the service inputs with `ToInput()`. The record and template contracts are flat (spec 5): `values`, `extraSections`, `extraFields`, `sections` and `fields` sit beside the columns, so the services' error paths are the contracts' own property paths and nothing is rewritten.
- **Required members.** A create request requires what identifies the new thing. A save (PUT) requires every member, because it replaces the whole record; only a component's `placement` may be left out. A member that is left out is a 400 from the JSON layer, so a forgotten stamp can never become a 409 or an emptied record.
- **Checks before the service.** The endpoint answers two things itself, as a 400 keyed by the request's property names: on a save, a part that replaces content sent as `null` (`values`, `sections`, …), and a key repeated inside free-form JSON (`values`, a field's `settings`), which would otherwise be a 500 or be stored twice (`RequestJson`).
- **OpenAPI.** Every endpoint declares its success type and status and the problems it can answer (the 3a convention). A schema transformer turns the framework's `integer | string` schemas into plain integers, so the client generated in Phase 5 sends and receives numbers.
- **Tests.** Black-box over HTTP with `ApiSession`, reading responses as `JsonObject`, so they check the JSON names a client sees and compile before the endpoints exist. Each test class has its own host and database; the lookups and two templates the record tests need are added through the services once per host (`ReferenceData`), because reference-data seeding arrives in Phase 5.

**Tech Stack:** unchanged from Phase 3a:
- .NET 10 (SDK 10.0.401 at `~/.dotnet`), ASP.NET Core minimal APIs, `Microsoft.AspNetCore.OpenApi` 10.0.12 (Microsoft.OpenApi 2.x)
- EF Core 10.0.12 (SQLite in tests)
- xUnit 2.9.3, `Microsoft.AspNetCore.Mvc.Testing` 10.0.12
- No new packages. The smoke test uses `curl` and `jq` (both ship with macOS).

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 4.1–4.5, 5, 6, 10 and 11. **Design log:** `docs/design-log.md`. **Previous plans (binding notes, mapped to tasks below):**
- `docs/superpowers/plans/2026-10-03-foundation-phase-2a-schema.md`: "Notes for Phase 3" and "More notes for Phase 3"
- `docs/superpowers/plans/2026-10-03-foundation-phase-2b-services.md`: "Next: Phase 3" and "Corrections to the Phase 3 notes"
- `docs/superpowers/plans/2026-10-04-foundation-phase-3a-host-auth.md`: "Next: Phase 3b" and "More notes for Phase 3b"

**Out of scope:**
- Phase 4: secrets (`hasStoredValue`, the secret endpoints, re-keying on upgrade), attachments, audit events
- Phase 5: reference-data and sample-data seeding, the Angular scaffold and its generated client
- Later sub-projects: search, exports, the dashboard and reminders

---

## Binding notes handled here

| Note (source) | Where |
|---|---|
| `OperationResult` → 200/201/204, 400 keyed by path, 404, 409 (2b "Next: Phase 3"; 3a `ApiResults`) | Every endpoint that gets an `OperationResult` maps it with `ApiResults` (Tasks 2–9; the templates list and settings GET return plain values); `ApiResults.Created` gains an overload that maps the value first (Task 1) |
| Routes to services, the full table (2b "Next: Phase 3") | Systems: Tasks 2–3. Components and `move`: Task 4. `restore`: Task 3. `upgrade-template`: Task 6. Templates: Task 5. Knowledge entries: Task 7. Reviews and links: Task 8. Lookups and settings: Task 9 |
| Record read model: columns, `layout` with `source`, `values` with `extraSections`/`extraFields`, `pinnedFields` derived in the API, `missingRequired`, `components`, both knowledge-entry counts, `expiring`, `concurrencyStamp`, `templateName`, `templateCurrentVersion`, `systemId`/`systemName` (2b; 3a "Things 3b must not forget") | `RecordResponse` (Task 2, Decisions 2 and 7) |
| Write model: columns plus `values`, `extraSections`, `extraFields` and `concurrencyStamp`; `templateId` only on POST; optional nested `placement` that keeps the component where it is when left out (2b; spec 11) | `CreateSystemRequest`, `UpdateSystemRequest` (Task 2), `CreateComponentRequest`, `UpdateComponentRequest`, `PlacementRequest` (Task 4); Decisions 2 and 4 |
| Error paths: `name`, `typeCode`, `classCode`, `ownerEmail`, `aliases[i]`, `templateId`, `values.…`, `extraFields[0].key`, `shortDescription`, `ownerName`, `page`/`pageSize`; `placement.parentComponentId` on a save and `parentComponentId` on a move; knowledge `title`, `solution`, `tags[i]`; links `toRecordId`, `linkTypeCode`, `note`; the review's `note` (2b and its corrections) | A test per resource that errors come back at those paths: Tasks 2, 3, 4, 5, 7, 8, 9. The service's `document` path cannot be reached: the JSON layer refuses a missing document part and the endpoint refuses an explicit null at the part's own name (Decision 4) |
| 409 titles are the service's `Message`; a stale stamp adds `currentConcurrencyStamp` (2b correction; 3a) | `ApiResults` (3a); asserted for systems (Task 3), components and move (Task 4), upgrade (Task 6) and knowledge entries (Task 7) |
| `concurrencyStamp`, and the document on PUT, are required members, so a missing stamp is a 400 and not a 409 (2b correction; 3a Decision 38) | Decision 4; tests in Tasks 3, 4, 6 and 7 leave the stamp out and expect 400 |
| Reviews and links have no get-by-id: 201 with the body (2b correction) | Task 8 (Decision 9: `Location` is the record's list) |
| Archived systems are shown through the read model; the tree leaves archived components out unless asked (2b correction) | Tasks 3 and 4 (`GET systems/{id}` of an archived system; `includeArchived` on the tree) |
| Upgrade answers 200 with the record and its errors, never a 400 for carried values (spec 11; 3a) | Task 6 (`UpgradeTemplateResponse`) |
| `GET`/`PUT settings` never return or accept keys under `Seed:` (spec 5; 3a) | Task 9 (`Internal_keys_are_never_returned_or_written`) |
| Lookup PUT must start from the list that includes inactive values; the API returns inactive values to administrators (2a "More notes for Phase 3") | Task 9 and Decision 12: `GET lookups/{category}` returns every value to every reader |
| Enums in read models are camelCase strings (3a) | `Enums_are_camel_case_strings` (Tasks 2, 5 and 8) and the JSON assertions of every resource test |
| Authorization per endpoint group: reads `CanRead`; records, components, knowledge, reviews and links `CanEdit`; templates, lookups and settings `CanAdminister` (spec 5; 3a table) | A policy table in `EndpointProtectionTests` (Task 1) that every task extends, plus a test that every protected endpoint is in it; role tests per resource |
| OpenAPI convention: `.Produces<T>(status)`, `ProducesValidationProblem`, `ProducesProblem(404/409)`, `DocumentProblems`; extend `BuildTimeDocumentTests` (3a "More notes") | Every endpoint; `BuildTimeDocumentTests` rows in every task |
| `page` and `pageSize` are documented as `integer \| string`; add a schema transformer (3a "More notes") | Task 1 (`OpenApiSetup.PlainNumbers`, for query and body integers alike: Decision 15) |
| Pass `CancellationToken` to the services (3a) | Every handler |
| Tests insert the lookups and templates they need through the services (3a) | `ReferenceData` (Task 2) |
| Recompute after a committed save (2b) | Nothing to do: the services already ignore the request's token for it |
| `WithTags`, `WithName` (the operation id) and `WithSummary` on every endpoint (3a) | Every endpoint; Decision 19 |
| Paging `?page=1&pageSize=25`, page size 1 to 200, `PagedResult<T>` with `total` (spec 5; 3a) | Task 2 (`GET systems`, `Bad_paging_is_a_validation_problem_at_page_and_page_size`) |
| A missing required member is a generic 400; a JSON-exception handler is optional (3a) | Decision 4 (not added) and "Left open" |
| The record in the URL is the link's From side ("PeopleTrack replaces Harbor HR" is posted on Harbor HR as `replaced-by`) (2b) | Task 8 (`CreateLink`) |
| Phase 4, Phase 5, deployment and sub-project 5 and 6 notes (2a, 2b, 3a) | Not in this phase; carried forward in "Next: Phase 4" |
| The first SQL Server run on a Windows machine (2a, 3a) | Still open; carried in the exit criteria |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

**Contracts**
1. Contracts live in `src/Vitals.Api/Contracts/<Area>Contracts.cs`, namespace `Vitals.Api.Contracts` (3a's `Contracts.cs` stays as it is). Responses are records with a static `From(serviceModel)`; requests are records with `ToInput()` (or `ToValues()`, `ToDefinition()`). Service models never reach the wire. Two shared shapes are reused on purpose: `PagedResult<T>` from `Vitals.Data.Records` (users already use it), and Core's `SectionDefinition` and `FieldDefinition`, which are the definition JSON of spec 4.2 and 4.3.
2. **The record contracts are flat**, as spec 5 lists them: the columns, `values`, `extraSections`, `extraFields`, `concurrencyStamp`, and `placement` for components. The services' error paths (`values.environments[<id>].ips[1]`, `extraFields[0].key`, `placement.parentComponentId`) are therefore the request's own property paths, and the read model has the same names, so a client saves what it read.
3. **The template contracts are flat too:** `sections` and `fields` sit beside `name`, with no `definition` wrapper, so the validator's paths (`fields[2].type`, `sections[0].key`) match the request. `PUT templates/{id}` carries `expectedVersion`, `sections` and `fields`; it does not rename a template (the service has no rename; see "Left open").
4. **Required members.**
   - A create request requires what identifies the new thing: `name` and `templateId` for records, `name` and `appliesTo` for templates, `title` and `solution` for knowledge entries, `toRecordId` and `linkTypeCode` for links.
   - A save (PUT) requires every member, because it replaces the whole thing; `null` clears an optional column. The only optional member is a component's `placement` (spec 11).
   - Stamps and `expectedVersion` are always required, so a missing one is a 400, never a 409.
   - A member that is left out is the framework's 400 ProblemDetails without `errors`. No JSON-exception handler is added: the generated client marks these members required, and the framework's message would have to be parsed to key it.
   - On a save (PUT), an explicit `null` for a part that replaces content (`values`, `extraSections`, `extraFields`, a template's `sections` or `fields`, a lookup category's `values`) is a 400 keyed by that part's name, answered by the endpoint before the service runs, so a null never empties a record.
5. A definition entry that the JSON layer cannot read (an `extraFields` item without `label`, for example: Core's `FieldDefinition` has required members) is the same plain 400. Malformed values inside `values` always reach the service and come back at their paths. Reusing Core's definition records means a change to them changes the API contract; `BuildTimeDocumentTests` pins the required members of `FieldDefinition` and `SectionDefinition` as well as of the request contracts, so such a change shows up in a test. On a create, a `null` `values`, `extraSections`, `extraFields`, `sections` or `fields` reads as empty.
6. **A key repeated inside free-form JSON is a 400 at the part that holds it** (`values`, `extraFields[i].settings`, a template's `fields[i].settings`). System.Text.Json reads a `JsonObject` lazily, so without the check a repeated key in `values` is a 500 from deep inside the service, and one in `settings` is stored with both copies, for good, in an immutable template version. `RequestJson` uses every object in the tree before the service runs, as the 3a preferences service does for its body. `AllowDuplicateProperties = false` is not used: it does not cover `JsonObject` values and turns the settings case into a 500. A repeated *typed* member (`"name"` twice) keeps System.Text.Json's default, last one wins, as in Phase 3a.
7. `pinnedFields` is the list of pinned field keys in layout order. The definitions are in `layout` and the values in `values`, so keys are enough for the header.
8. **Archive versus delete.** `DELETE` of a system, component or template archives it and answers 200 with the archived resource: the record read model for systems and components (it has a new stamp, and archived records stay readable), the template summary for templates (what `TemplateService.ArchiveAsync` returns). `DELETE` of a knowledge entry or a link really deletes it and answers 204.
9. Reviews and links have no get-by-id route. A new one answers 201 with its body and a `Location` of the record's list (`/api/v1/records/{id}/reviews`, `…/links`). A review's body (the note) is optional, so "Mark as reviewed" can be a POST with no body.
10. `upgrade-template` answers 200 with `{ record, errors }`. `errors` has the shape of a validation problem's `errors` (path → messages) and is `{}` when every carried value is valid. A broken record-only definition is a 400 and nothing is saved (spec 11).
11. 409s for templates, lookups and settings carry no stamp: they are versioned (`expectedVersion`), and the client reloads.
12. **Lookups for everyone.** `GET lookups/{category}` returns every value, inactive ones included, with `isActive`, to every reader, not only to administrators. A reader viewing an old record still needs the label of an inactive code; forms offer only active values. Administrators therefore always start a replace from the full list (2a note).
13. A lookup value in a replace requires all six members (`code`, `label`, `sortOrder`, `isActive`, `reviewCycleDays`, `inverseLabel`), as read. Leaving out `isActive` must not reactivate a value, and leaving out `reviewCycleDays` must not drop a class to the default cycle.
14. Settings use a typed contract. Unknown members in a PUT (a `Seed:` key, say) are ignored and never stored; GET returns only the typed settings. More generally, unknown members are ignored everywhere (System.Text.Json's default): refusing them would break clients that send a read model back. The cost is that a misspelled optional member (`placment`) is silently ignored, which for `placement` means the component stays where it is.

**OpenAPI and routes**

15. One schema transformer (`OpenApiSetup.PlainNumbers`) turns every `integer | string` and `number | string` schema into a plain number, in query parameters and bodies alike (`total`, `sortOrder` and `version` had the same problem as `page`). The API still reads numeric strings in bodies (the web defaults), so the document is stricter than the server, never looser.
16. Route parameters: `{id:guid}` for the resource itself, `{systemId:guid}` or `{recordId:guid}` for the parent of a nested collection, `{version:int}` for template versions, and `{category}` as text (any case; the response carries the stored spelling).
17. `GET systems` takes the spec's filter names: `type`, `class`, `owner`, `template` and `archived`, with `page=1` and `pageSize=25` by default. `GET templates` and `GET systems/{systemId}/components` take `includeArchived` (default false); `GET records/{recordId}/knowledge-entries` takes `includeComponents` (default false).
18. Endpoint files: `SystemRecordEndpoints` (systems), `ComponentEndpoints`, `RecordEndpoints` (restore and upgrade, which work on either kind), `TemplateEndpoints`, `KnowledgeEndpoints`, `ReviewEndpoints`, `LinkEndpoints` and `ReferenceDataEndpoints` (lookups and settings). The 3a `SystemEndpoints` keeps health and field types; its name means "the API system", not systems as records.
19. Tags: Systems, Components, Records, Templates, Knowledge, Reviews, Links, Lookups, Settings. Operation names are verb-first (`ListSystems`, `CreateComponent`, `UpgradeRecordTemplate`) and become the generated client's method names.

**Tests**

20. Each resource has its own test class and so its own host and database. The record tests share reference data added once per host through the services (`ReferenceData`: the spec 4.5 lookups, a "Vended System" template with a pinned external reference, a required text and a watched date, and an "Interface" component template). Tests that share a host create records with unique names and never change the shared lookups, settings or templates: a test that changes lookups or settings, or needs a pristine database, uses `factory.With()`, and a test that archives a template archives one it created. A 404 is asserted with the service's title, because an unmapped route is a 404 too.
21. Tests read responses as `JsonObject` rather than through the contracts. They check the names a client sees, and each task's tests compile (and fail) before its endpoints exist.
22. `EndpointProtectionTests` gains a table of the strongest policy each endpoint needs, and a test that every protected endpoint is in it, so an endpoint added later without a row fails the build's tests.

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-3b`.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- No migrations in this phase. Never edit `Initial`, `ArchiveBatch` or `Identity`.
- Namespaces: `Vitals.Api.Endpoints`, `Vitals.Api.Http`; contracts in `Vitals.Api.Contracts`; tests in `Vitals.Api.Tests` (support classes in `Vitals.Api.Tests.Support`).
- API tests use `VitalsApiFactory` as a class fixture, `ApiSession.AdminAsync(factory)` for an administrator and `ApiSession.WithRoleAsync(factory, Roles.Editor)` (Task 2) for a new user with one role.
- `dotnet test tests/Vitals.Api.Tests` also builds `Vitals.Api`, which rewrites `artifacts/openapi/Vitals.Api.json`, so `BuildTimeDocumentTests` always read the document of the code under test.
- Expected test counts per project. At the start: `Vitals.Core.Tests` 423, `Vitals.Data.Tests` 294, `Vitals.Api.Tests` 176. Core and Data do not change in this phase.

## File map (created or changed in this phase)

```
README.md                                                     the record endpoints from a script
src/Vitals.Api/Program.cs                                     + Map…Endpoints for each area
src/Vitals.Api/Http/ApiResults.cs                             + Created with a map, ValidationProblem
src/Vitals.Api/Http/RequestJson.cs                            a key repeated inside free-form request JSON
src/Vitals.Api/Http/OpenApiSetup.cs                           + PlainNumbers schema transformer
src/Vitals.Api/Contracts/RecordContracts.cs                   record read model, system list item, system requests
src/Vitals.Api/Contracts/ComponentContracts.cs                component requests, placement, move
src/Vitals.Api/Contracts/UpgradeContracts.cs                  upgrade request and response
src/Vitals.Api/Contracts/TemplateContracts.cs                 template summary, details, version, requests
src/Vitals.Api/Contracts/KnowledgeContracts.cs                knowledge entry and its requests
src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs            reviews and links
src/Vitals.Api/Contracts/ReferenceDataContracts.cs            lookups and settings
src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs             systems
src/Vitals.Api/Endpoints/RecordEndpoints.cs                   restore, upgrade-template
src/Vitals.Api/Endpoints/ComponentEndpoints.cs                components
src/Vitals.Api/Endpoints/TemplateEndpoints.cs                 templates
src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs                knowledge entries
src/Vitals.Api/Endpoints/ReviewEndpoints.cs                   reviews
src/Vitals.Api/Endpoints/LinkEndpoints.cs                     links
src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs            lookups, settings
tests/Vitals.Api.Tests/Support/ApiSession.cs                  + WithRoleAsync
tests/Vitals.Api.Tests/Support/ReferenceData.cs               lookups and two templates, once per host
tests/Vitals.Api.Tests/Support/RecordApi.cs                   record requests and response readers
tests/Vitals.Api.Tests/ProblemMappingTests.cs                 + Created with a map, ValidationProblem
tests/Vitals.Api.Tests/RequestJsonTests.cs                    repeated keys at any depth
tests/Vitals.Api.Tests/EndpointProtectionTests.cs             + the policy table
tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs              + rows and theories for every new operation
tests/Vitals.Api.Tests/RoleTests.cs                           + anonymous 401 rows
tests/Vitals.Api.Tests/{SystemEndpoints,SystemSave,ComponentEndpoints,TemplateEndpoints,UpgradeTemplate,KnowledgeEntryEndpoints,ReviewEndpoints,LinkEndpoints,LookupEndpoints,SettingsEndpoints}Tests.cs
```

---

### Task 1: Plain integers in the OpenAPI document, request plumbing, and the policy table

Plumbing every later task uses. `ApiResults.Created` gains an overload that turns the service model into the response contract before building the `Location`, and `ApiResults.ValidationProblem` answers errors an endpoint finds before calling a service. `RequestJson` finds a key repeated inside free-form JSON. A schema transformer documents integers as integers (the framework writes `integer | string` with a digits pattern, because the API's JSON options read numbers from strings). `EndpointProtectionTests` gains a table of the strongest policy each endpoint needs, with a test that every protected endpoint is in it; each later task adds its rows.

**Files:**
- Create: `src/Vitals.Api/Http/RequestJson.cs`
- Modify: `src/Vitals.Api/Http/ApiResults.cs`, `src/Vitals.Api/Http/OpenApiSetup.cs`
- Test: `tests/Vitals.Api.Tests/RequestJsonTests.cs` (new), `tests/Vitals.Api.Tests/ProblemMappingTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/ProblemMappingTests.cs`, replace:

```csharp
    [Fact]
    public void No_content_is_204()
```

with:

```csharp
    [Fact]
    public void Created_can_map_the_value_and_build_the_location_from_the_response()
    {
        var result = Assert.IsType<Created<int>>(ApiResults.Created(OperationResult<string>.Ok("Harbor HR"), name => name.Length, length => $"/api/v1/lengths/{length}"));

        Assert.Equal(StatusCodes.Status201Created, result.StatusCode);
        Assert.Equal("/api/v1/lengths/9", result.Location);
        Assert.Equal(9, result.Value);
    }

    [Fact]
    public void Created_with_a_map_turns_a_problem_into_its_response()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Created(OperationResult<string>.NotFound("This system does not exist."), name => name.Length, length => $"/{length}"));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
    }

    [Fact]
    public void Errors_found_by_the_endpoint_are_a_validation_problem_keyed_by_path()
    {
        var result = Assert.IsType<ValidationProblem>(ApiResults.ValidationProblem([new FieldError("values", "Send the record's values.")]));

        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
        Assert.Equal(["Send the record's values."], result.ProblemDetails.Errors["values"]);
    }

    [Fact]
    public void No_content_is_204()
```

Create `tests/Vitals.Api.Tests/RequestJsonTests.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Http;
using Vitals.Core.Fields;

namespace Vitals.Api.Tests;

public class RequestJsonTests
{
    [Fact]
    public void An_object_without_repeated_keys_is_fine()
    {
        Assert.Null(RequestJson.RepeatedKey(Read("""{"a":1,"b":{"c":[{"d":1},{"d":2}]}}"""), "values"));
        Assert.Null(RequestJson.RepeatedKey(null, "values"));
    }

    [Theory]
    [InlineData("""{"a":1,"a":2}""")]
    [InlineData("""{"a":{"b":1,"b":2}}""")]
    [InlineData("""{"a":[{"id":1},{"id":2,"id":3}]}""")]
    public void A_key_repeated_at_any_depth_is_an_error_at_the_path(string json)
    {
        var error = RequestJson.RepeatedKey(Read(json), "values");

        Assert.Equal(new FieldError("values", RequestJson.RepeatedKeyMessage), error);
    }

    [Fact]
    public void Settings_are_checked_field_by_field()
    {
        var fields = JsonSerializer.Deserialize<List<FieldDefinition>>(
            """
            [
              { "key": "a", "section": "overview", "label": "A", "type": "text", "settings": { "maxLength": 10 } },
              { "key": "b", "section": "overview", "label": "B", "type": "text", "settings": { "maxLength": 4001, "maxLength": 5 } },
              { "key": "c", "section": "overview", "label": "C", "type": "text" }
            ]
            """,
            JsonSerializerOptions.Web)!;

        Assert.Equal([new FieldError("fields[1].settings", RequestJson.RepeatedKeyMessage)], RequestJson.RepeatedKeysInSettings(fields, "fields"));
        Assert.Empty(RequestJson.RepeatedKeysInSettings(null, "fields"));
    }

    /// <summary>Read the way the API binds a body: the object is created lazily, so a repeated key does not throw here.</summary>
    private static JsonObject Read(string json) => JsonSerializer.Deserialize<JsonObject>(json, JsonSerializerOptions.Web)!;
}
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [Fact]
    public void Startup_work_runs_outside_document_generation()
```

with:

```csharp
    [Theory]
    [InlineData("/api/v1/users")]
    public void Paging_parameters_are_plain_integers(string path)
    {
        var paging = Document()["paths"]![path]!["get"]!["parameters"]!.AsArray()
            .Where(p => p!["name"]!.GetValue<string>() is "page" or "pageSize")
            .ToList();

        Assert.Equal(2, paging.Count);
        Assert.All(paging, p => Assert.Equal("integer", p!["schema"]!["type"]!.GetValue<string>()));
        Assert.All(paging, p => Assert.Null(p!["schema"]!["pattern"]));
    }

    [Fact]
    public void Integers_in_bodies_are_plain_integers()
    {
        var total = Schema("PagedResultOfUserSummary")["properties"]!["total"]!;

        Assert.Equal("integer", total["type"]!.GetValue<string>());
        Assert.Null(total["pattern"]);
    }

    [Theory]
    [InlineData("/api/v1/users", "post", "UserSummary")]
    public void Creates_answer_201_with_their_schema(string path, string method, string schema)
    {
        var created = Response(path, method, "201");

        Assert.Equal($"#/components/schemas/{schema}", created["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>());
        Assert.Null(Responses(path, method)["200"]);
    }

    [Theory]
    [InlineData("/api/v1/field-types", "get", "FieldTypeSummary")]
    public void Lists_name_their_item_schema(string path, string method, string schema)
    {
        var list = Response(path, method, "200")["content"]!["application/json"]!["schema"]!;

        Assert.Equal("array", list["type"]!.GetValue<string>());
        Assert.Equal($"#/components/schemas/{schema}", list["items"]!["$ref"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("CreateUserRequest", new[] { "userName", "displayName", "password", "roles" })]
    public void Requests_require_exactly_the_members_a_client_must_send(string schema, string[] members)
    {
        var required = Schema(schema)["required"]!.AsArray().Select(m => m!.GetValue<string>());

        Assert.Equal(members.Order(StringComparer.Ordinal), required.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Startup_work_runs_outside_document_generation()
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    private static JsonNode Responses(string path, string method) => Document()["paths"]![path]![method]!["responses"]!;
```

with:

```csharp
    private static JsonNode Schema(string name) =>
        Document()["components"]!["schemas"]![name] ?? throw new Xunit.Sdk.XunitException($"The document has no schema {name}.");

    private static JsonNode Responses(string path, string method) => Document()["paths"]![path]![method]!["responses"]!;
```

Each later task adds rows to these theories for its own operations and request contracts.

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
    private static readonly string[] AcceptedPolicies = [Policies.CanRead, Policies.CanEdit, Policies.CanAdminister];
```

with:

```csharp
    private static readonly string[] AcceptedPolicies = [Policies.CanRead, Policies.CanEdit, Policies.CanAdminister];

    /// <summary>
    /// The strongest policy each protected endpoint needs (spec 5 and 6): CanRead when the group's policy is all it needs,
    /// CanEdit for record changes, CanAdminister for templates, lookups, settings and users.
    /// </summary>
    public static readonly TheoryData<string, string> ExpectedPolicies = new()
    {
        { "POST api/v1/auth/logout", Policies.CanRead },
        { "GET api/v1/me", Policies.CanRead },
        { "GET api/v1/me/preferences", Policies.CanRead },
        { "PUT api/v1/me/preferences", Policies.CanRead },
        { "GET api/v1/field-types", Policies.CanRead },
        { "GET api/v1/users", Policies.CanAdminister },
        { "GET api/v1/users/{id:guid}", Policies.CanAdminister },
        { "POST api/v1/users", Policies.CanAdminister },
        { "PUT api/v1/users/{id:guid}", Policies.CanAdminister },
        { "POST api/v1/users/{id:guid}/reset-password", Policies.CanAdminister },
    };
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
    private List<(string Name, RouteEndpoint Endpoint)> ApiEndpoints() => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
```

with:

```csharp
    [Theory]
    [MemberData(nameof(ExpectedPolicies))]
    public void Each_endpoint_needs_its_documented_policy(string name, string policy)
    {
        var endpoint = Assert.Single(ApiEndpoints(), e => e.Name == name).Endpoint;
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).OfType<string>().ToHashSet(StringComparer.Ordinal);

        Assert.Equal(policy, new[] { Policies.CanAdminister, Policies.CanEdit, Policies.CanRead }.FirstOrDefault(policies.Contains));
    }

    [Fact]
    public void Every_protected_endpoint_is_in_the_policy_table()
    {
        var listed = ExpectedPolicies.Select(row => (string)row[0]).ToHashSet(StringComparer.Ordinal);

        var missing = ApiEndpoints().Select(e => e.Name).Where(name => !AnonymousEndpoints.Contains(name) && !listed.Contains(name)).ToList();

        Assert.True(missing.Count == 0, "Add these endpoints to ExpectedPolicies: " + string.Join(", ", missing));
    }

    private List<(string Name, RouteEndpoint Endpoint)> ApiEndpoints() => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
```

An endpoint added later without a row fails `Every_protected_endpoint_is_in_the_policy_table`, so the table stays complete.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet build tests/Vitals.Api.Tests 2>&1 | grep -o "error CS[0-9]*: [^[]*" | sort -u`
Expected: the test project does not compile yet (`ApiResults.ValidationProblem` and `RequestJson` do not exist, and the three-argument `Created` binds to the two-argument overload, whose location must be a string):
```
error CS0029: Cannot implicitly convert type 'int' to 'string'
error CS0103: The name 'RequestJson' does not exist in the current context
error CS0117: 'ApiResults' does not contain a definition for 'ValidationProblem'
error CS1662: Cannot convert lambda expression to intended delegate type because some of the return types in the block are not implicitly convertible to the delegate return type
```

- [ ] **Step 3: Add `Created` with a map, `ValidationProblem` and `RequestJson`**

In `src/Vitals.Api/Http/ApiResults.cs`, replace:

```csharp
/// <item>Ok: 200 with the value, 201 with a Location (<see cref="Created{T}"/>) or 204 (<see cref="NoContent{T}"/>).</item>
```

with:

```csharp
/// <item>Ok: 200 with the value, 201 with a Location (<see cref="Created{T}"/>) or 204 (<see cref="NoContent{T}"/>). The
/// overloads that take a map turn a service model into the endpoint's response contract first.</item>
```

In `src/Vitals.Api/Http/ApiResults.cs`, replace:

```csharp
    public static IResult NoContent<T>(OperationResult<T> result)
```

with:

```csharp
    /// <summary>201 with the value turned into a response, and a Location built from the response.</summary>
    public static IResult Created<T, TResponse>(OperationResult<T> result, Func<T, TResponse> map, Func<TResponse, string> location)
        where T : notnull
    {
        if (!result.IsOk)
        {
            return Problem(result);
        }

        var response = map(result.Value);
        return TypedResults.Created(location(response), response);
    }

    public static IResult NoContent<T>(OperationResult<T> result)
```

In `src/Vitals.Api/Http/ApiResults.cs`, replace:

```csharp
    /// <summary>The problem response for a result that is not Ok.</summary>
```

with:

```csharp
    /// <summary>A 400 validation problem for errors the endpoint found before calling a service.</summary>
    public static IResult ValidationProblem(IEnumerable<FieldError> errors) => TypedResults.ValidationProblem(Errors(errors));

    /// <summary>The problem response for a result that is not Ok.</summary>
```

Create `src/Vitals.Api/Http/RequestJson.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Api.Http;

/// <summary>
/// Checks the free-form JSON in a request (a record's <c>values</c>, a field's <c>settings</c>) before a service sees it.
/// System.Text.Json reads a <see cref="JsonObject"/> lazily: a key that appears twice only throws when the object is
/// first used, deep inside a service (a 500), and an object nobody reads is written back with both copies. Each check
/// uses every object in the tree now and turns a repeated key into an error at the request's own path, as the
/// preferences service does for its body.
/// </summary>
public static class RequestJson
{
    public const string RepeatedKeyMessage = "A key appears twice in the same object. Send each key once.";

    /// <summary>An error at <paramref name="path"/> when any object in <paramref name="node"/> repeats a key; otherwise null.</summary>
    public static FieldError? RepeatedKey(JsonNode? node, string path)
    {
        try
        {
            Materialize(node);
            return null;
        }
        catch (ArgumentException)
        {
            return new FieldError(path, RepeatedKeyMessage);
        }
    }

    /// <summary>Errors at <c>{path}[i].settings</c> for the field definitions whose settings repeat a key.</summary>
    public static IEnumerable<FieldError> RepeatedKeysInSettings(IReadOnlyList<FieldDefinition>? fields, string path) =>
        (fields ?? [])
            .Select((field, i) => RepeatedKey(field?.Settings, $"{path}[{i}].settings"))
            .OfType<FieldError>();

    private static void Materialize(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                _ = obj.Count;
                foreach (var property in obj)
                {
                    Materialize(property.Value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Materialize(item);
                }

                break;
        }
    }
}
```

Tasks 2, 4 and 5 call it from the request contracts. Without it a key sent twice inside `values` is a 500 (the service reads the object and it throws), and a key sent twice inside a field's `settings` is stored with both copies, in an immutable template version.

- [ ] **Step 4: Run the tests: only the integer tests fail now**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 2, Passed: 198, Skipped: 0, Total: 200`. The failures are `Paging_parameters_are_plain_integers("/api/v1/users")` and `Integers_in_bodies_are_plain_integers`: the document still says `["integer", "string"]` with a pattern.

- [ ] **Step 5: Document integers as integers**

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

```csharp
/// <item>The sign-in cookie is a security scheme, and signed-in-only operations require it.</item>
/// </list>
```

with:

```csharp
/// <item>The sign-in cookie is a security scheme, and signed-in-only operations require it.</item>
/// <item>Numbers are plain numbers. The API's JSON options read numbers from strings too, so the framework documents
/// every integer as <c>integer | string</c> with a digits pattern; <see cref="PlainNumbers"/> drops the string, so the
/// generated TypeScript client sends and receives numbers (query parameters such as <c>page</c> included).</item>
/// </list>
```

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

```csharp
            options.AddOperationTransformer((operation, context, _) =>
```

with:

```csharp
            options.AddSchemaTransformer((schema, _, _) =>
            {
                PlainNumbers(schema);
                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
```

In `src/Vitals.Api/Http/OpenApiSetup.cs`, replace:

```csharp
    /// <summary>Adds the problems every operation of the group can answer. Call on the /api/v1 group.</summary>
```

with:

```csharp
    /// <summary>An <c>integer | string</c> (or <c>number | string</c>) schema becomes a plain integer (or number).</summary>
    public static void PlainNumbers(OpenApiSchema schema)
    {
        if (schema.Type is { } type
            && type.HasFlag(JsonSchemaType.String)
            && (type.HasFlag(JsonSchemaType.Integer) || type.HasFlag(JsonSchemaType.Number)))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }
    }

    /// <summary>Adds the problems every operation of the group can answer. Call on the /api/v1 group.</summary>
```

The transformer runs on every schema the document generator produces, parameters included, so `page`, `pageSize` and body members such as `total` all become `"type": "integer"`. A nullable integer keeps its `null` (`["null", "integer"]`).

- [ ] **Step 6: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 200, Skipped: 0, Total: 200` (176 plus 3 mapping tests, 5 `RequestJson` tests, 5 document tests and 11 policy tests).

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Api/Http/ApiResults.cs src/Vitals.Api/Http/OpenApiSetup.cs src/Vitals.Api/Http/RequestJson.cs tests/Vitals.Api.Tests/ProblemMappingTests.cs tests/Vitals.Api.Tests/RequestJsonTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -m "feat(api): plain integers in the OpenAPI document, request plumbing and a policy table

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Systems: the read model, create, read and the paged list

The record read model (`RecordResponse`) and the system contracts, and the first three systems endpoints. The tests run against the HTTP API with the lookups and two templates that `ReferenceData` adds once per host, and read responses as JSON, so they pin the names a client sees: `kind` is `"system"`, the layout's `source` is `"template"`, `pinnedFields` lists keys.

**Files:**
- Create: `src/Vitals.Api/Contracts/RecordContracts.cs`, `src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/Support/ReferenceData.cs`, `tests/Vitals.Api.Tests/Support/RecordApi.cs`, `tests/Vitals.Api.Tests/SystemEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/Support/ApiSession.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/RoleTests.cs`

- [ ] **Step 1: Write the test support**

In `tests/Vitals.Api.Tests/Support/ApiSession.cs`, replace:

```csharp
    public static Task<ApiSession> AdminAsync(WebApplicationFactory<Program> factory) => SignInAsync(factory, "admin", VitalsApiFactory.AdminPassword);
```

with:

```csharp
    public static Task<ApiSession> AdminAsync(WebApplicationFactory<Program> factory) => SignInAsync(factory, "admin", VitalsApiFactory.AdminPassword);

    /// <summary>A signed-in session of a new user who holds <paramref name="role"/>.</summary>
    public static async Task<ApiSession> WithRoleAsync(WebApplicationFactory<Program> factory, string role)
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName(role.ToLowerInvariant()), role);
        return await SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
    }
```

Create `tests/Vitals.Api.Tests/Support/ReferenceData.cs`:

```csharp
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Core;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Templates;

namespace Vitals.Api.Tests.Support;

/// <summary>The ids of the two templates <see cref="ReferenceData"/> adds to a factory's database.</summary>
public sealed record SeededTemplates(Guid System, Guid Component);

/// <summary>
/// The lookups of spec 4.5 and two templates, added through the services once per factory (seeding arrives in Phase 5).
/// Tests that share a factory share this data, so they never change it: a test that changes lookups, settings or
/// templates uses a factory of its own (<c>factory.With()</c>) or a template it created.
/// </summary>
public static class ReferenceData
{
    /// <summary>A pinned external reference in Overview, and a required text and a watched date in Vendor.</summary>
    public const string SystemDefinition = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI", "type": "externalReference", "settings": { "source": "ServiceNow CI" }, "order": 5, "pinned": true },
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 }
          ]
        }
        """;

    /// <summary>A schedule in Job.</summary>
    public const string ComponentDefinition = """
        {
          "sections": [ { "key": "job", "title": "Job", "order": 40 } ],
          "fields": [ { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "order": 10 } ]
        }
        """;

    private static readonly ConditionalWeakTable<object, Lazy<Task<SeededTemplates>>> Seeded = new();

    /// <summary>Adds the reference data to the factory's database the first time it is asked for, and returns the template ids.</summary>
    public static Task<SeededTemplates> ReferenceDataAsync(this WebApplicationFactory<Program> factory) =>
        Seeded.GetValue(factory, _ => new Lazy<Task<SeededTemplates>>(() => SeedAsync(factory))).Value;

    public static TemplateDefinition Definition(string json) => JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options)!;

    private static async Task<SeededTemplates> SeedAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var lookups = scope.ServiceProvider.GetRequiredService<LookupService>();
        await ReplaceAsync(lookups, LookupCategories.SystemType, new("Vended", "Vended", 10), new("Developed", "Developed", 20));
        await ReplaceAsync(
            lookups,
            LookupCategories.SystemClass,
            new("A", "A", 10, ReviewCycleDays: 90),
            new("B", "B", 20, ReviewCycleDays: 180),
            new("C", "C", 30, ReviewCycleDays: 365),
            new("D", "D", 40, ReviewCycleDays: 365));
        await ReplaceAsync(lookups, LookupCategories.Environment, new("Development", "Development", 10), new("Production", "Production", 20));
        await ReplaceAsync(
            lookups,
            LookupCategories.LinkType,
            new("depends-on", "Depends on", 10, InverseLabel: "Required by"),
            new("replaced-by", "Replaced by", 20, InverseLabel: "Replaces"));

        var templates = scope.ServiceProvider.GetRequiredService<TemplateService>();
        return new SeededTemplates(
            await CreateTemplateAsync(templates, "Vended System", TemplateAppliesTo.System, SystemDefinition),
            await CreateTemplateAsync(templates, "Interface", TemplateAppliesTo.Component, ComponentDefinition));
    }

    private static async Task ReplaceAsync(LookupService lookups, string category, params LookupValue[] values)
    {
        var result = await lookups.ReplaceCategoryAsync(category, values, expectedVersion: 0);
        Assert.True(result.IsOk, $"{category}: {result.Message}");
    }

    private static async Task<Guid> CreateTemplateAsync(TemplateService templates, string name, TemplateAppliesTo appliesTo, string definition)
    {
        var result = await templates.CreateAsync(new NewTemplate(name, appliesTo, null, Definition(definition)));
        Assert.True(result.IsOk, $"{name}: {result.Message} {string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}"))}");
        return result.Value!.Id;
    }
}
```

`ConditionalWeakTable` keeps one `Lazy` per host, so the data is added once even when tests ask for it at the same moment, and it goes away with the host.

Create `tests/Vitals.Api.Tests/Support/RecordApi.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;

namespace Vitals.Api.Tests.Support;

/// <summary>Requests and readers the record tests share. Bodies are plain JSON, as a client sends them.</summary>
public static class RecordApi
{
    /// <summary>A name no other test uses (system names are unique among active systems).</summary>
    public static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];

    public static JsonObject NewSystem(Guid templateId, string? name = null) => new()
    {
        ["name"] = name ?? UniqueName("System"),
        ["typeCode"] = "Vended",
        ["classCode"] = "A",
        ["templateId"] = templateId,
    };

    public static async Task<JsonObject> CreateSystemAsync(this ApiSession session, Guid templateId, string? name = null)
    {
        var response = await session.Client.PostAsJsonAsync("/api/v1/systems", NewSystem(templateId, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    /// <summary>What a client sends back to save a record it read: the write model's members, with the stamp it read.</summary>
    public static JsonObject UpdateOf(JsonObject record)
    {
        string[] members = record["kind"]!.GetValue<string>() == "system"
            ? ["name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp"]
            : ["name", "shortDescription", "aliases", "typeCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp"];
        var update = new JsonObject();
        foreach (var member in members)
        {
            update[member] = record[member]?.DeepClone();
        }

        return update;
    }

    /// <summary>A body sent exactly as written, for JSON a <see cref="JsonObject"/> cannot hold (a repeated key).</summary>
    public static StringContent RawJson(string json) => new(json, Encoding.UTF8, "application/json");

    public static Guid Id(this JsonNode node) => node["id"]!.GetValue<Guid>();

    public static Guid Stamp(this JsonNode node) => node["concurrencyStamp"]!.GetValue<Guid>();

    public static async Task<JsonObject> JsonAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonObject>())!;

    public static async Task<JsonArray> JsonArrayAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonArray>())!;

    /// <summary>The errors of a 400 validation problem, keyed by path.</summary>
    public static async Task<IDictionary<string, string[]>> ErrorsAsync(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors;
    }

    /// <summary>The title of a problem response with the expected status.</summary>
    public static async Task<string> ProblemTitleAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title!;
    }
}
```

- [ ] **Step 2: Write the failing tests**

Create `tests/Vitals.Api.Tests/SystemEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SystemEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Creating_a_system_answers_201_with_the_read_model()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Harbor HR"));
        body["values"] = new JsonObject { ["renewalDate"] = "2027-01-31", ["serviceNowCi"] = new JsonObject { ["externalId"] = "CI0004127" } };

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var system = await response.JsonAsync();
        Assert.Equal($"/api/v1/systems/{system.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal("system", system["kind"]!.GetValue<string>());
        Assert.Equal("Vended System", system["templateName"]!.GetValue<string>());
        Assert.Equal(["overview", "environments", "supportContacts", "vendor"], system["layout"]!.AsArray().Select(s => s!["key"]!.GetValue<string>()));
        Assert.All(system["layout"]!.AsArray(), s => Assert.Equal("template", s!["source"]!.GetValue<string>()));
        Assert.Equal("CI0004127", system["values"]!["serviceNowCi"]!["externalId"]!.GetValue<string>());
        Assert.Equal("ServiceNow CI", system["values"]!["serviceNowCi"]!["source"]!.GetValue<string>());
        Assert.Equal(["serviceNowCi"], system["pinnedFields"]!.AsArray().Select(k => k!.GetValue<string>()));
        Assert.Equal(["vendorName"], system["missingRequired"]!.AsArray().Select(k => k!.GetValue<string>()));
        Assert.Equal("date", system["expiring"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal("2027-01-31", system["expiring"]![0]!["expiresOn"]!.GetValue<string>());
        Assert.Empty(system["extraFields"]!.AsArray());
        Assert.Empty(system["components"]!.AsArray());
        Assert.Equal(0, system["knowledgeEntryCount"]!.GetValue<int>());
        Assert.NotEqual(Guid.Empty, system.Stamp());
    }

    [Fact]
    public async Task Readers_read_a_system_back_by_id()
    {
        var templates = await factory.ReferenceDataAsync();
        var created = await (await ApiSession.WithRoleAsync(factory, Roles.Editor)).CreateSystemAsync(templates.System);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var read = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{created.Id()}");

        Assert.Equal(created.ToJsonString(), read!.ToJsonString());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var serverId = Guid.NewGuid();
        var body = new JsonObject
        {
            ["name"] = " ",
            ["templateId"] = templates.System,
            ["classCode"] = "A",
            ["ownerEmail"] = "not an email",
            ["values"] = new JsonObject
            {
                ["renewalDate"] = "31/01/2027",
                ["environments"] = new JsonArray(new JsonObject { ["id"] = serverId, ["host"] = "hrapp-p01", ["ips"] = new JsonArray("10.20.4.11", "10.20.4") }),
                ["unknownField"] = "x",
            },
            ["extraFields"] = new JsonArray(new JsonObject { ["key"] = "Bad Key", ["section"] = "overview", ["label"] = "Bad", ["type"] = "text" }),
        };

        var errors = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).ErrorsAsync();

        Assert.Equal(["Enter a name."], errors["name"]);
        Assert.Equal(["Choose a system type."], errors["typeCode"]);
        Assert.Equal(["Enter a valid email address."], errors["ownerEmail"]);
        Assert.True(errors.ContainsKey("values.renewalDate"));
        Assert.True(errors.ContainsKey($"values.environments[{serverId}].ips[1]"));
        Assert.Equal(["This field is not part of the template or the record's added fields."], errors["values.unknownField"]);
        Assert.True(errors.ContainsKey("extraFields[0].key"));
    }

    [Fact]
    public async Task A_key_repeated_in_values_or_settings_is_refused_at_its_part()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var body = $$"""
            {
              "name": "{{RecordApi.UniqueName("Repeated")}}", "typeCode": "Vended", "classCode": "A", "templateId": "{{templates.System}}",
              "values": { "vendorName": "Northwind", "vendorName": "Contoso" },
              "extraFields": [ { "key": "notes", "section": "overview", "label": "Notes", "type": "text", "settings": { "maxLength": 10, "maxLength": 20 } } ]
            }
            """;

        var errors = await (await editor.Client.PostAsync("/api/v1/systems", RecordApi.RawJson(body))).ErrorsAsync();

        Assert.Equal(["values", "extraFields[0].settings"], errors.Keys);
        Assert.Equal([RequestJson.RepeatedKeyMessage], errors["values"]);
    }

    [Fact]
    public async Task A_component_template_is_refused_at_template_id()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        var errors = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.Component))).ErrorsAsync();

        Assert.Equal(["This template is for components. Choose a system template."], errors["templateId"]);
    }

    [Fact]
    public async Task A_request_without_a_template_is_a_bad_request()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", new { name = "No Template", typeCode = "Vended", classCode = "A" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_name_is_a_conflict()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var name = RecordApi.UniqueName("Permit Portal");
        await editor.CreateSystemAsync(templates.System, name);

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System, name.ToUpperInvariant()));

        Assert.Equal($"A system named {name} already exists.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task The_list_is_filtered_sorted_and_paged()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var owner = RecordApi.UniqueName("Owner");
        foreach (var (name, classCode) in new[] { ("Charlie", "A"), ("alpha", "B"), ("Bravo", "B") })
        {
            var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName(name));
            body["classCode"] = classCode;
            body["ownerName"] = owner;
            Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);
        }

        var first = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&pageSize=2");
        var second = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&pageSize=2&page=2");
        var classB = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&class=b&type=vended&template={templates.System}");

        Assert.Equal(3, first!["total"]!.GetValue<int>());
        Assert.Equal(["alpha", "Bravo"], first["items"]!.AsArray().Select(i => i!["name"]!.GetValue<string>().Split(' ')[0]));
        Assert.Equal(["Charlie"], second!["items"]!.AsArray().Select(i => i!["name"]!.GetValue<string>().Split(' ')[0]));
        Assert.Equal(2, second["page"]!.GetValue<int>());
        Assert.Equal(2, classB!["total"]!.GetValue<int>());
        Assert.Equal("Vended System", classB["items"]![0]!["templateName"]!.GetValue<string>());
    }

    [Fact]
    public async Task Bad_paging_is_a_validation_problem_at_page_and_page_size()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync("/api/v1/systems?page=0&pageSize=201")).ErrorsAsync();

        Assert.Equal(["Use a page number of 1 or more."], errors["page"]);
        Assert.Equal(["Use a page size from 1 to 200."], errors["pageSize"]);
    }

    [Fact]
    public async Task An_unknown_system_is_404()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.GetAsync($"/api/v1/systems/{Guid.NewGuid()}");

        Assert.Equal("This system does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_create_systems()
    {
        var templates = await factory.ReferenceDataAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Creating_a_system_needs_the_antiforgery_token()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        editor.SendXsrfHeader = false;

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System));

        Assert.Equal(AntiforgeryFilter.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }
}
```

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/health", "get", "#/components/schemas/HealthResponse")]
```

with:

```csharp
    [InlineData("/api/v1/health", "get", "#/components/schemas/HealthResponse")]
    [InlineData("/api/v1/systems", "get", "#/components/schemas/PagedResultOfSystemListItemResponse")]
    [InlineData("/api/v1/systems/{id}", "get", "#/components/schemas/RecordResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/auth/logout", "post", new[] { "400", "401", "403", "429" })]
```

with:

```csharp
    [InlineData("/api/v1/auth/logout", "post", new[] { "400", "401", "403", "429" })]
    [InlineData("/api/v1/systems", "get", new[] { "400", "401", "403" })]
    [InlineData("/api/v1/systems", "post", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/systems/{id}", "get", new[] { "401", "403", "404" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/users")]
```

with:

```csharp
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/systems")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/users", "post", "UserSummary")]
```

with:

```csharp
    [InlineData("/api/v1/users", "post", "UserSummary")]
    [InlineData("/api/v1/systems", "post", "RecordResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("CreateUserRequest", new[] { "userName", "displayName", "password", "roles" })]
```

with:

```csharp
    [InlineData("CreateUserRequest", new[] { "userName", "displayName", "password", "roles" })]
    [InlineData("CreateSystemRequest", new[] { "name", "templateId" })]
    [InlineData("FieldDefinition", new[] { "key", "section", "label", "type" })]
    [InlineData("SectionDefinition", new[] { "key", "title" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "POST api/v1/users/{id:guid}/reset-password", Policies.CanAdminister },
```

with:

```csharp
        { "POST api/v1/users/{id:guid}/reset-password", Policies.CanAdminister },
        { "GET api/v1/systems", Policies.CanRead },
        { "GET api/v1/systems/{id:guid}", Policies.CanRead },
        { "POST api/v1/systems", Policies.CanEdit },
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
    [InlineData("/api/v1/users")]
```

with:

```csharp
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/systems")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [Fact]
    public void Startup_work_runs_outside_document_generation()
```

with:

```csharp
    [Theory]
    [InlineData("RecordKind", new[] { "system", "component" })]
    [InlineData("FieldSource", new[] { "template", "record" })]
    [InlineData("WatchKind", new[] { "certificate", "secret", "date" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
    {
        Assert.Equal(values, Schema(schema)["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
    }

    [Fact]
    public void The_component_tree_refers_to_itself()
    {
        var children = Schema("ComponentNodeResponse")["properties"]!["children"]!;

        Assert.Equal("#/components/schemas/ComponentNodeResponse", children["items"]!["$ref"]!.GetValue<string>());
    }

    [Fact]
    public void Startup_work_runs_outside_document_generation()
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 30, Passed: 200, Skipped: 0, Total: 230`. The 12 system tests fail with 404 (no route yet), as do the anonymous `GET /api/v1/systems` case (404 instead of 401), the 3 new policy rows (no such endpoint) and the 14 new document tests (no such path or schema; `FieldDefinition` and `SectionDefinition` appear in the document only once a record endpoint uses them).

- [ ] **Step 4: Add the record contracts**

Create `src/Vitals.Api/Contracts/RecordContracts.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>
/// The record read model (spec 5): the record's columns, the effective layout to render it with, its values and
/// record-only sections and fields, the pinned and missing required fields, its components, knowledge-entry counts and
/// watched dates. The client renders a record from this alone. Send <see cref="ConcurrencyStamp"/> back with the next save.
/// </summary>
public sealed record RecordResponse
{
    public required Guid Id { get; init; }

    public required RecordKind Kind { get; init; }

    /// <summary>Components only: the root system.</summary>
    public required Guid? SystemId { get; init; }

    public required string? SystemName { get; init; }

    /// <summary>Components only: the component this one sits under, or null when it sits directly under its system.</summary>
    public required Guid? ParentComponentId { get; init; }

    public required int SortOrder { get; init; }

    public required string Name { get; init; }

    public required string? ShortDescription { get; init; }

    public required IReadOnlyList<string> Aliases { get; init; }

    public required string? TypeCode { get; init; }

    /// <summary>Systems only.</summary>
    public required string? ClassCode { get; init; }

    public required string? OwnerName { get; init; }

    public required string? OwnerEmail { get; init; }

    public required Guid TemplateId { get; init; }

    public required string TemplateName { get; init; }

    /// <summary>The template version this record follows.</summary>
    public required int TemplateVersion { get; init; }

    /// <summary>The template's newest version. When it is higher than <see cref="TemplateVersion"/>, an editor may upgrade.</summary>
    public required int TemplateCurrentVersion { get; init; }

    /// <summary>Sections in display order, each with its fields in display order.</summary>
    public required IReadOnlyList<LayoutSectionResponse> Layout { get; init; }

    /// <summary>Values keyed by field key.</summary>
    public required JsonObject Values { get; init; }

    /// <summary>Sections added to this record only.</summary>
    public required IReadOnlyList<SectionDefinition> ExtraSections { get; init; }

    /// <summary>Fields added to this record only.</summary>
    public required IReadOnlyList<FieldDefinition> ExtraFields { get; init; }

    /// <summary>Keys of the pinned fields, in layout order, for the record's header.</summary>
    public required IReadOnlyList<string> PinnedFields { get; init; }

    /// <summary>Keys of required fields that are empty. A completeness rule: it never blocks a save.</summary>
    public required IReadOnlyList<string> MissingRequired { get; init; }

    public required DateTime? LastReviewedAt { get; init; }

    public required string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public required bool IsArchived { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required string UpdatedBy { get; init; }

    /// <summary>
    /// A system's component tree, or a component's sub-components: the active ones or, for an archived record, the
    /// ones archived together with it.
    /// </summary>
    public required IReadOnlyList<ComponentNodeResponse> Components { get; init; }

    /// <summary>Knowledge entries filed on this record itself.</summary>
    public required int KnowledgeEntryCount { get; init; }

    /// <summary>Knowledge entries of this record and of the components in <see cref="Components"/>.</summary>
    public required int KnowledgeEntryCountWithComponents { get; init; }

    /// <summary>Watched dates of this record and of the components in <see cref="Components"/>, soonest first.</summary>
    public required IReadOnlyList<ExpiringItemResponse> Expiring { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    public static RecordResponse From(RecordDetails record) => new()
    {
        Id = record.Id,
        Kind = record.Kind,
        SystemId = record.SystemId,
        SystemName = record.SystemName,
        ParentComponentId = record.ParentComponentId,
        SortOrder = record.SortOrder,
        Name = record.Name,
        ShortDescription = record.ShortDescription,
        Aliases = record.Aliases,
        TypeCode = record.TypeCode,
        ClassCode = record.ClassCode,
        OwnerName = record.OwnerName,
        OwnerEmail = record.OwnerEmail,
        TemplateId = record.TemplateId,
        TemplateName = record.TemplateName,
        TemplateVersion = record.TemplateVersion,
        TemplateCurrentVersion = record.TemplateCurrentVersion,
        Layout = record.Layout.Sections.Select(LayoutSectionResponse.From).ToList(),
        Values = record.Document.Values,
        ExtraSections = record.Document.ExtraSections,
        ExtraFields = record.Document.ExtraFields,
        PinnedFields = record.Layout.AllFields.Where(f => f.Definition.Pinned).Select(f => f.Definition.Key).ToList(),
        MissingRequired = record.MissingRequired,
        LastReviewedAt = record.LastReviewedAt,
        LastReviewedBy = record.LastReviewedBy,
        NextReviewDue = record.NextReviewDue,
        IsArchived = record.IsArchived,
        CreatedAt = record.CreatedAt,
        CreatedBy = record.CreatedBy,
        UpdatedAt = record.UpdatedAt,
        UpdatedBy = record.UpdatedBy,
        Components = record.Components.Select(ComponentNodeResponse.From).ToList(),
        KnowledgeEntryCount = record.KnowledgeEntryCount,
        KnowledgeEntryCountWithComponents = record.KnowledgeEntryCountWithComponents,
        Expiring = record.Expiring.Select(ExpiringItemResponse.From).ToList(),
        ConcurrencyStamp = record.ConcurrencyStamp,
    };
}

/// <param name="Source"><c>template</c>, or <c>record</c> for a section added to this record only.</param>
public sealed record LayoutSectionResponse(string Key, string Title, int Order, FieldSource Source, IReadOnlyList<LayoutFieldResponse> Fields)
{
    public static LayoutSectionResponse From(EffectiveSection section) => new(
        section.Section.Key,
        section.Section.Title,
        section.Section.Order,
        section.Source,
        section.Fields.Select(LayoutFieldResponse.From).ToList());
}

/// <summary>A field's effective definition.</summary>
/// <param name="Source"><c>template</c>, or <c>record</c> for a field added to this record only.</param>
public sealed record LayoutFieldResponse(
    string Key,
    string Section,
    string Label,
    string Type,
    JsonObject? Settings,
    string? Help,
    bool Required,
    int Order,
    bool Pinned,
    FieldSource Source)
{
    public static LayoutFieldResponse From(EffectiveField field) => new(
        field.Definition.Key,
        field.Definition.Section,
        field.Definition.Label,
        field.Definition.Type,
        field.Definition.Settings,
        field.Definition.Help,
        field.Definition.Required,
        field.Definition.Order,
        field.Definition.Pinned,
        field.Source);
}

/// <summary>A component in a system's tree, with its sub-components.</summary>
public sealed record ComponentNodeResponse(
    Guid Id,
    Guid? ParentComponentId,
    string Name,
    string? ShortDescription,
    string? TypeCode,
    Guid TemplateId,
    int SortOrder,
    DateOnly NextReviewDue,
    bool IsArchived,
    IReadOnlyList<ComponentNodeResponse> Children)
{
    public static ComponentNodeResponse From(ComponentNode node) => new(
        node.Id,
        node.ParentComponentId,
        node.Name,
        node.ShortDescription,
        node.TypeCode,
        node.TemplateId,
        node.SortOrder,
        node.NextReviewDue,
        node.IsArchived,
        node.Children.Select(From).ToList());
}

/// <summary>A watched date (certificate, secret or date field) of the record or of a component under it.</summary>
/// <param name="ItemId">The list item or object value the date belongs to; null for a plain date field.</param>
public sealed record ExpiringItemResponse(Guid RecordId, string RecordName, string FieldKey, Guid? ItemId, WatchKind Kind, string Name, DateOnly ExpiresOn)
{
    public static ExpiringItemResponse From(ExpiringItem item) =>
        new(item.RecordId, item.RecordName, item.FieldKey, item.ItemId, item.Kind, item.Name, item.ExpiresOn);
}

/// <summary>A system in the systems list.</summary>
public sealed record SystemListItemResponse(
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
    DateTime UpdatedAt)
{
    public static SystemListItemResponse From(SystemSummary system) => new(
        system.Id,
        system.Name,
        system.ShortDescription,
        system.TypeCode,
        system.ClassCode,
        system.OwnerName,
        system.OwnerEmail,
        system.TemplateId,
        system.TemplateName,
        system.NextReviewDue,
        system.LastReviewedAt,
        system.IsArchived,
        system.UpdatedAt);

    public static PagedResult<SystemListItemResponse> Page(PagedResult<SystemSummary> page) =>
        new(page.Items.Select(From).ToList(), page.Total, page.Page, page.PageSize);
}

/// <summary>
/// A new system (spec 5 write model). <see cref="Values"/>, <see cref="ExtraSections"/> and <see cref="ExtraFields"/>
/// may be left out; the record then starts empty. Errors are keyed by these property names (<c>name</c>,
/// <c>typeCode</c>, <c>values.environments[&lt;id&gt;].ips[1]</c>, <c>extraFields[0].key</c>).
/// </summary>
public sealed record CreateSystemRequest
{
    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public IReadOnlyList<string?>? Aliases { get; init; }

    /// <summary>Lookup SystemType (required for a system).</summary>
    public string? TypeCode { get; init; }

    /// <summary>Lookup SystemClass (required for a system).</summary>
    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    /// <summary>A system template. The record follows its current version.</summary>
    public required Guid TemplateId { get; init; }

    public JsonObject? Values { get; init; }

    public IReadOnlyList<SectionDefinition>? ExtraSections { get; init; }

    public IReadOnlyList<FieldDefinition>? ExtraFields { get; init; }

    /// <summary>Errors the endpoint answers before the service runs (see <see cref="RecordDocuments.Problems"/>).</summary>
    public IReadOnlyList<FieldError> Problems() => RecordDocuments.Problems(Values, ExtraSections, ExtraFields, isSave: false);

    public RecordInput ToInput() => new()
    {
        Name = Name,
        ShortDescription = ShortDescription,
        Aliases = Aliases,
        TypeCode = TypeCode,
        ClassCode = ClassCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        TemplateId = TemplateId,
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
    };
}

/// <summary>
/// A whole-system save (spec 5 write model). It replaces everything the editor owns, so every member must be sent:
/// null clears an optional column; send <c>{}</c> and <c>[]</c> for no values, sections or fields.
/// <see cref="ConcurrencyStamp"/> is the stamp the editor read.
/// </summary>
public sealed record UpdateSystemRequest
{
    public required string Name { get; init; }

    public required string? ShortDescription { get; init; }

    public required IReadOnlyList<string?>? Aliases { get; init; }

    public required string? TypeCode { get; init; }

    public required string? ClassCode { get; init; }

    public required string? OwnerName { get; init; }

    public required string? OwnerEmail { get; init; }

    public required JsonObject Values { get; init; }

    public required IReadOnlyList<SectionDefinition> ExtraSections { get; init; }

    public required IReadOnlyList<FieldDefinition> ExtraFields { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    /// <summary>Errors the endpoint answers before the service runs (see <see cref="RecordDocuments.Problems"/>).</summary>
    public IReadOnlyList<FieldError> Problems() => RecordDocuments.Problems(Values, ExtraSections, ExtraFields, isSave: true);

    public RecordInput ToInput() => new()
    {
        Name = Name,
        ShortDescription = ShortDescription,
        Aliases = Aliases,
        TypeCode = TypeCode,
        ClassCode = ClassCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
        ConcurrencyStamp = ConcurrencyStamp,
    };
}

/// <summary>The write model's document parts, which sit beside the columns in the requests.</summary>
internal static class RecordDocuments
{
    public static RecordDocument Create(JsonObject? values, IReadOnlyList<SectionDefinition>? sections, IReadOnlyList<FieldDefinition>? fields) => new()
    {
        Values = values ?? [],
        ExtraSections = [.. sections ?? []],
        ExtraFields = [.. fields ?? []],
    };

    /// <summary>
    /// What the endpoint refuses before the service runs, keyed by the request's property names:
    /// <list type="bullet">
    /// <item>on a save, a document part sent as null. A save replaces the whole document, so a null part would
    /// silently empty it. (The JSON layer already refuses a part that is left out.)</item>
    /// <item>a key repeated in an object inside <c>values</c> or a field's <c>settings</c> (<see cref="RequestJson"/>).</item>
    /// </list>
    /// </summary>
    public static IReadOnlyList<FieldError> Problems(JsonObject? values, IReadOnlyList<SectionDefinition>? sections, IReadOnlyList<FieldDefinition>? fields, bool isSave)
    {
        var errors = new List<FieldError>();
        if (isSave && values is null)
        {
            errors.Add(new FieldError("values", "Send the record's values ({} when there are none)."));
        }

        if (isSave && sections is null)
        {
            errors.Add(new FieldError("extraSections", "Send the record's own sections ([] when there are none)."));
        }

        if (isSave && fields is null)
        {
            errors.Add(new FieldError("extraFields", "Send the record's own fields ([] when there are none)."));
        }

        if (RequestJson.RepeatedKey(values, "values") is { } repeated)
        {
            errors.Add(repeated);
        }

        errors.AddRange(RequestJson.RepeatedKeysInSettings(fields, "extraFields"));
        return errors;
    }
}
```

`UpdateSystemRequest` is used from Task 3. Every one of its members is `required`: a save replaces the record, so a member that is left out must be a 400, never a silently cleared column or a stamp of `Guid.Empty`. `RecordDocuments.Problems` is what the endpoints answer before the service runs: a document part sent as `null` on a save, and a key repeated inside `values` or a record-only field's `settings` (`RequestJson`, Task 1).

- [ ] **Step 5: Add the systems endpoints**

Create `src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs`:

```csharp
using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Systems (spec 5): the paged list, the read model, create, the whole-record save and archive.</summary>
public static class SystemRecordEndpoints
{
    public static RouteGroupBuilder MapSystemRecordEndpoints(this RouteGroupBuilder api)
    {
        var systems = api.MapGroup("/systems").WithTags("Systems");

        systems.MapGet("", async (
                    RecordService records,
                    CancellationToken cancellationToken,
                    int page = 1,
                    int pageSize = 25,
                    [FromQuery(Name = "type")] string? typeCode = null,
                    [FromQuery(Name = "class")] string? classCode = null,
                    string? owner = null,
                    [FromQuery(Name = "template")] Guid? templateId = null,
                    bool archived = false) =>
                ApiResults.Ok(
                    await records.ListSystemsAsync(new SystemListQuery(page, pageSize, typeCode, classCode, owner, templateId, archived), cancellationToken),
                    SystemListItemResponse.Page))
            .Produces<PagedResult<SystemListItemResponse>>()
            .ProducesValidationProblem()
            .WithName("ListSystems")
            .WithSummary("Lists systems by name, one page at a time. Filters: type and class codes, part of the owner's name or email, template id, and archived (false lists active systems).");

        systems.MapGet("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.GetAsync(id, RecordKind.System, cancellationToken), RecordResponse.From))
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetSystem")
            .WithSummary("A system's read model, archived or not: columns, layout, values, components, knowledge-entry counts and watched dates.");

        systems.MapPost("", async (CreateSystemRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Created(await records.CreateSystemAsync(request.ToInput(), cancellationToken), RecordResponse.From, r => $"/api/v1/systems/{r.Id}"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateSystem")
            .WithSummary("Creates a system on its template's current version. Empty required fields are allowed and reported in missingRequired.");

        return api;
    }
}
```

The file's summary already names the save and archive, which Task 3 adds to it.

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapUserEndpoints();
```

with:

```csharp
api.MapUserEndpoints();
api.MapSystemRecordEndpoints();
```

- [ ] **Step 6: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 230, Skipped: 0, Total: 230`.

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Api/Contracts/RecordContracts.cs src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/Support/ApiSession.cs tests/Vitals.Api.Tests/Support/ReferenceData.cs tests/Vitals.Api.Tests/Support/RecordApi.cs tests/Vitals.Api.Tests/SystemEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/RoleTests.cs
git commit -m "feat(api): create, read and list systems, with the record read model

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: Systems: the whole-record save, archive and restore

`PUT systems/{id}` sends the whole write model back with the stamp that was read. A stale stamp is a 409 titled with the service's message and carrying `currentConcurrencyStamp`; a member that is left out is a 400, never a 409 or an emptied column. `DELETE` archives and answers with the archived record, which stays readable. Restore works on systems and components alike, so it lives under `records/{id}` in a file of its own, which Task 6 extends with the template upgrade.

**Files:**
- Create: `src/Vitals.Api/Endpoints/RecordEndpoints.cs`
- Modify: `src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs`, `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/SystemSaveTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/SystemSaveTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SystemSaveTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string StaleTitle = "Someone else changed this record. Reload it and make your changes again.";
    private const string ArchivedTitle = "This record is archived. Restore it before changing it.";

    [Fact]
    public async Task Saving_with_the_stamp_returns_the_record_with_a_new_stamp()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["ownerName"] = "Dana Whitfield";
        update["values"]!["vendorName"] = "Northwind Payroll";

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await response.JsonAsync();
        Assert.Equal("Dana Whitfield", saved["ownerName"]!.GetValue<string>());
        Assert.Equal("Northwind Payroll", saved["values"]!["vendorName"]!.GetValue<string>());
        Assert.Empty(saved["missingRequired"]!.AsArray());
        Assert.NotEqual(system.Stamp(), saved.Stamp());
    }

    [Fact]
    public async Task A_stale_stamp_is_a_409_with_the_current_stamp_and_nothing_is_saved()
    {
        var (editor, system) = await SystemAsync();
        var first = RecordApi.UpdateOf(system);
        first["shortDescription"] = "First";
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", first)).JsonAsync();
        var second = RecordApi.UpdateOf(system);
        second["shortDescription"] = "Second";

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", second);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.JsonAsync();
        Assert.Equal(StaleTitle, problem["title"]!.GetValue<string>());
        Assert.Equal(saved.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
        var current = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal("First", current!["shortDescription"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("concurrencyStamp")]
    [InlineData("values")]
    [InlineData("extraFields")]
    [InlineData("ownerEmail")]
    public async Task A_save_that_leaves_out_a_member_is_a_400_not_a_409(string member)
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update.Remove(member);

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_save_with_null_values_is_refused_at_values()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["values"] = null;
        update["extraSections"] = null;

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).ErrorsAsync();

        Assert.Equal(["values", "extraSections"], errors.Keys);
    }

    [Fact]
    public async Task Save_errors_come_back_at_the_documented_paths()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["aliases"] = new JsonArray("HHR", new string('x', 201));
        update["shortDescription"] = new string('d', 501);
        update["ownerName"] = new string('o', 201);
        update["classCode"] = "Z";
        update["values"]!["renewalDate"] = "soon";

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).ErrorsAsync();

        Assert.Equal(["Use at most 200 characters."], errors["aliases[1]"]);
        Assert.Equal(["Use at most 500 characters."], errors["shortDescription"]);
        Assert.Equal(["Use at most 200 characters."], errors["ownerName"]);
        Assert.Equal(["Z is not a system class."], errors["classCode"]);
        Assert.True(errors.ContainsKey("values.renewalDate"));
    }

    [Fact]
    public async Task Saving_an_unknown_system_is_404()
    {
        var (editor, system) = await SystemAsync();

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{Guid.NewGuid()}", RecordApi.UpdateOf(system));

        Assert.Equal("This system does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task A_key_repeated_in_values_is_refused_at_values()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system).ToJsonString().Replace("\"values\":{}", "\"values\":{\"vendorName\":\"A\",\"vendorName\":\"B\"}", StringComparison.Ordinal);

        var errors = await (await editor.Client.PutAsync($"/api/v1/systems/{system.Id()}", RecordApi.RawJson(update))).ErrorsAsync();

        Assert.Contains("\"vendorName\":\"B\"", update, StringComparison.Ordinal);
        Assert.Equal(["values"], errors.Keys);
    }

    [Fact]
    public async Task Archiving_returns_the_archived_system_which_the_list_shows_only_when_asked()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var owner = RecordApi.UniqueName("Owner");
        var body = RecordApi.NewSystem(templates.System);
        body["ownerName"] = owner;
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync();

        var response = await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var archived = await response.JsonAsync();
        Assert.True(archived["isArchived"]!.GetValue<bool>());
        Assert.NotEqual(system.Stamp(), archived.Stamp());
        Assert.Empty(await ListedIdsAsync(editor, owner, archived: false));
        Assert.Equal([system.Id()], await ListedIdsAsync(editor, owner, archived: true));
        var read = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.True(read!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task An_archived_system_is_read_only_until_it_is_restored()
    {
        var (editor, system) = await SystemAsync();
        var archived = await (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).JsonAsync();

        var refused = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(archived));
        var restore = await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/restore", content: null);

        Assert.Equal(ArchivedTitle, await refused.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        var restored = await restore.JsonAsync();
        Assert.False(restored["isArchived"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(restored))).StatusCode);
    }

    [Fact]
    public async Task Restoring_into_a_taken_name_is_a_conflict()
    {
        var (editor, system) = await SystemAsync();
        var name = system["name"]!.GetValue<string>();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");
        await editor.CreateSystemAsync((await factory.ReferenceDataAsync()).System, name);

        var response = await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/restore", content: null);

        Assert.Equal($"A system named {name} already exists.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Archiving_or_restoring_an_unknown_record_is_404()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        Assert.Equal("This system does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/systems/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsync($"/api/v1/records/{Guid.NewGuid()}/restore", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_save_archive_or_restore()
    {
        var (_, system) = await SystemAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(system))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsync($"/api/v1/records/{system.Id()}/restore", content: null)).StatusCode);
    }

    [Fact]
    public async Task Saving_and_archiving_need_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        editor.SendXsrfHeader = false;

        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(system))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }

    private static async Task<List<Guid>> ListedIdsAsync(ApiSession session, string owner, bool archived)
    {
        var page = await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&archived={archived}");
        return page!["items"]!.AsArray().Select(i => i!.Id()).ToList();
    }
}
```

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/systems/{id}", "get", "#/components/schemas/RecordResponse")]
```

with:

```csharp
    [InlineData("/api/v1/systems/{id}", "get", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/systems/{id}", "put", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/systems/{id}", "delete", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/records/{id}/restore", "post", "#/components/schemas/RecordResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/systems/{id}", "get", new[] { "401", "403", "404" })]
```

with:

```csharp
    [InlineData("/api/v1/systems/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/systems/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/systems/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{id}/restore", "post", new[] { "400", "401", "403", "404", "409", "429" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("SectionDefinition", new[] { "key", "title" })]
```

with:

```csharp
    [InlineData("SectionDefinition", new[] { "key", "title" })]
    [InlineData("UpdateSystemRequest", new[] { "name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "POST api/v1/systems", Policies.CanEdit },
```

with:

```csharp
        { "POST api/v1/systems", Policies.CanEdit },
        { "PUT api/v1/systems/{id:guid}", Policies.CanEdit },
        { "DELETE api/v1/systems/{id:guid}", Policies.CanEdit },
        { "POST api/v1/records/{id:guid}/restore", Policies.CanEdit },
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 26, Passed: 230, Skipped: 0, Total: 256`. The 16 save tests fail: `PUT` and `DELETE` on `systems/{id}` are 405 (only `GET` is mapped) and `records/{id}/restore` is 404. So do the 3 new policy rows and the 7 new document rows.

- [ ] **Step 3: Add the save, archive and restore endpoints**

In `src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs`, replace:

```csharp
            .WithSummary("Creates a system on its template's current version. Empty required fields are allowed and reported in missingRequired.");
```

with:

```csharp
            .WithSummary("Creates a system on its template's current version. Empty required fields are allowed and reported in missingRequired.");

        systems.MapPut("/{id:guid}", async (Guid id, UpdateSystemRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await records.UpdateAsync(id, request.ToInput(), RecordKind.System, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateSystem")
            .WithSummary("Saves the whole system. A stale concurrencyStamp is a 409 carrying currentConcurrencyStamp, and nothing is saved.");

        systems.MapDelete("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.ArchiveAsync(id, RecordKind.System, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveSystem")
            .WithSummary("Archives a system with its components and returns it. Archived records are read-only until restored.");
```

Create `src/Vitals.Api/Endpoints/RecordEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Actions on a system or a component alike (spec 5, records/{id}): restore and the template upgrade.</summary>
public static class RecordEndpoints
{
    public static RouteGroupBuilder MapRecordEndpoints(this RouteGroupBuilder api)
    {
        var records = api.MapGroup("/records").WithTags("Records");

        records.MapPost("/{id:guid}/restore", async (Guid id, RecordService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.RestoreAsync(id, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("RestoreRecord")
            .WithSummary("Restores an archived system or component, with the components archived together with it.");

        return api;
    }
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapSystemRecordEndpoints();
```

with:

```csharp
api.MapSystemRecordEndpoints();
api.MapRecordEndpoints();
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 256, Skipped: 0, Total: 256`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs src/Vitals.Api/Endpoints/RecordEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/SystemSaveTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(api): save, archive and restore systems with the concurrency stamp

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: Components: the tree, create with a placement, save, archive and move

A component is created under the system in the URL, directly under it unless an optional `placement` names a top-level component of the same system. A save without `placement` keeps the component where it is (spec 11), and `move` changes its place without resending the record. The two report placement errors at different paths, as the services do: `placement.parentComponentId` on a create or save, `parentComponentId` on a move.

**Files:**
- Create: `src/Vitals.Api/Contracts/ComponentContracts.cs`, `src/Vitals.Api/Endpoints/ComponentEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/ComponentEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/ComponentEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ComponentEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string DepthMessage = "Components can nest two levels deep.";

    [Fact]
    public async Task A_component_is_created_under_its_system_and_shows_in_the_tree()
    {
        var (editor, system, templates) = await SystemAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "Payroll export feed"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var component = await response.JsonAsync();
        Assert.Equal($"/api/v1/components/{component.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal("component", component["kind"]!.GetValue<string>());
        Assert.Equal(system.Id(), component["systemId"]!.GetValue<Guid>());
        Assert.Equal(system["name"]!.GetValue<string>(), component["systemName"]!.GetValue<string>());
        Assert.Null(component["parentComponentId"]);
        var tree = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components");
        Assert.Equal([component.Id()], tree!.Select(n => n!.Id()));
        var read = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal([component.Id()], read!["components"]!.AsArray().Select(n => n!.Id()));
    }

    [Fact]
    public async Task A_placement_puts_a_component_under_another_one()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "SAML sign-in connector");

        var child = await CreateAsync(editor, system, templates, "Token signing", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 5 });

        Assert.Equal(parent.Id(), child["parentComponentId"]!.GetValue<Guid>());
        Assert.Equal(5, child["sortOrder"]!.GetValue<int>());
        var tree = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components");
        Assert.Equal([child.Id()], tree!.Single()!["children"]!.AsArray().Select(n => n!.Id()));
        var parentRead = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/components/{parent.Id()}");
        Assert.Equal([child.Id()], parentRead!["components"]!.AsArray().Select(n => n!.Id()));
    }

    [Fact]
    public async Task Create_and_save_errors_come_back_at_the_documented_paths()
    {
        var (editor, system, templates) = await SystemAsync();
        var top = await CreateAsync(editor, system, templates, "Nightly roster sync");
        var sub = await CreateAsync(editor, system, templates, "Roster upload", new JsonObject { ["parentComponentId"] = top.Id(), ["sortOrder"] = 0 });
        var tooDeep = NewComponent(templates, "Too deep");
        tooDeep["placement"] = new JsonObject { ["parentComponentId"] = sub.Id(), ["sortOrder"] = 0 };
        tooDeep["values"] = new JsonObject { ["unknownField"] = "x" };
        var saveUnderSystem = RecordApi.UpdateOf(top);
        saveUnderSystem["placement"] = new JsonObject { ["parentComponentId"] = system.Id(), ["sortOrder"] = 0 };

        var createErrors = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", tooDeep)).ErrorsAsync();
        var saveErrors = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{top.Id()}", saveUnderSystem)).ErrorsAsync();
        var templateErrors = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = "Wrong template", templateId = templates.System })).ErrorsAsync();

        Assert.Equal([DepthMessage], createErrors["placement.parentComponentId"]);
        Assert.True(createErrors.ContainsKey("values.unknownField"));
        Assert.Equal(["Choose a component of the same system."], saveErrors["placement.parentComponentId"]);
        Assert.Equal(["This template is for systems. Choose a component template."], templateErrors["templateId"]);
    }

    [Fact]
    public async Task A_save_without_a_placement_keeps_the_component_where_it_is()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "Parent");
        var child = await CreateAsync(editor, system, templates, "Child", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 3 });
        var update = RecordApi.UpdateOf(child);
        update["shortDescription"] = "Renamed nothing, moved nothing";

        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{child.Id()}", update)).JsonAsync();

        Assert.Equal(parent.Id(), saved["parentComponentId"]!.GetValue<Guid>());
        Assert.Equal(3, saved["sortOrder"]!.GetValue<int>());
        Assert.NotEqual(child.Stamp(), saved.Stamp());
    }

    [Fact]
    public async Task A_stale_save_is_a_409_with_the_current_stamp_and_a_null_document_part_is_a_400()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Stale");
        var first = RecordApi.UpdateOf(component);
        first["values"] = new JsonObject { ["schedule"] = "Nightly at 02:00" };
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", first)).JsonAsync();
        var nullValues = RecordApi.UpdateOf(saved);
        nullValues["values"] = null;

        var stale = await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", RecordApi.UpdateOf(component));
        var refused = await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", nullValues);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var problem = await stale.JsonAsync();
        Assert.Equal("Someone else changed this record. Reload it and make your changes again.", problem["title"]!.GetValue<string>());
        Assert.Equal(saved.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
        Assert.Equal(["values"], (await refused.ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task Moving_needs_the_current_stamp_and_reports_its_error_at_parent_component_id()
    {
        var (editor, system, templates) = await SystemAsync();
        var first = await CreateAsync(editor, system, templates, "First");
        var second = await CreateAsync(editor, system, templates, "Second");
        var third = await CreateAsync(editor, system, templates, "Third", new JsonObject { ["parentComponentId"] = first.Id(), ["sortOrder"] = 0 });

        var moved = await editor.Client.PostAsJsonAsync($"/api/v1/components/{second.Id()}/move", new { parentComponentId = first.Id(), sortOrder = 1, concurrencyStamp = second.Stamp() });
        var stale = await editor.Client.PostAsJsonAsync($"/api/v1/components/{second.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 0, concurrencyStamp = second.Stamp() });
        var tooDeep = await editor.Client.PostAsJsonAsync($"/api/v1/components/{first.Id()}/move", new { parentComponentId = third.Id(), sortOrder = 0, concurrencyStamp = first.Stamp() });

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var movedRecord = await moved.JsonAsync();
        Assert.Equal(first.Id(), movedRecord["parentComponentId"]!.GetValue<Guid>());
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(movedRecord.Stamp(), (await stale.JsonAsync())["currentConcurrencyStamp"]!.GetValue<Guid>());
        Assert.Equal([DepthMessage], (await tooDeep.ErrorsAsync())["parentComponentId"]);
    }

    [Fact]
    public async Task A_move_without_a_stamp_is_a_bad_request()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Unstamped");

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 2 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Systems_and_components_are_not_found_through_each_others_routes()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Kind check");

        Assert.Equal("This system does not exist.", await (await editor.Client.GetAsync($"/api/v1/systems/{component.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This component does not exist.", await (await editor.Client.GetAsync($"/api/v1/components/{system.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system does not exist.", await (await editor.Client.GetAsync($"/api/v1/systems/{Guid.NewGuid()}/components")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{component.Id()}/components", NewComponent(templates, "Orphan"))).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Saving_archiving_or_moving_an_unknown_component_is_404()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Template for the request");
        var unknown = Guid.NewGuid();

        Assert.Equal("This component does not exist.", await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{unknown}", RecordApi.UpdateOf(component))).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This component does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/components/{unknown}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This component does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/components/{unknown}/move", new { parentComponentId = (Guid?)null, sortOrder = 0, concurrencyStamp = component.Stamp() })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Archiving_a_component_archives_its_sub_components()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "Archived parent");
        var child = await CreateAsync(editor, system, templates, "Archived child", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 0 });

        var archived = await (await editor.Client.DeleteAsync($"/api/v1/components/{parent.Id()}")).JsonAsync();

        Assert.True(archived["isArchived"]!.GetValue<bool>());
        Assert.Equal([child.Id()], archived["components"]!.AsArray().Select(n => n!.Id()));
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components"))!);
        var withArchived = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components?includeArchived=true");
        Assert.True(withArchived!.Single()!["children"]![0]!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Restoring_a_component_brings_back_the_sub_components_archived_with_it()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "Restored parent");
        var child = await CreateAsync(editor, system, templates, "Restored child", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 0 });
        await editor.Client.DeleteAsync($"/api/v1/components/{parent.Id()}");

        var response = await editor.Client.PostAsync($"/api/v1/records/{parent.Id()}/restore", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("component", (await response.JsonAsync())["kind"]!.GetValue<string>());
        var tree = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components");
        Assert.Equal([child.Id()], tree!.Single()!["children"]!.AsArray().Select(n => n!.Id()));
    }

    [Fact]
    public async Task An_archived_system_takes_no_new_components()
    {
        var (editor, system, templates) = await SystemAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "Too late"));

        Assert.Equal("This system is archived. Restore it before adding components.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Readers_read_components_but_cannot_change_them()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Read only");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/components/{component.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/systems/{system.Id()}/components")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "No"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", RecordApi.UpdateOf(component))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/components/{component.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 0, concurrencyStamp = component.Stamp() })).StatusCode);
    }

    [Fact]
    public async Task Every_component_change_needs_the_antiforgery_token()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "No token");
        editor.SendXsrfHeader = false;

        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "Refused"))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", RecordApi.UpdateOf(component))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.DeleteAsync($"/api/v1/components/{component.Id()}")).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 1, concurrencyStamp = component.Stamp() })).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private static JsonObject NewComponent(SeededTemplates templates, string name) => new() { ["name"] = name, ["templateId"] = templates.Component };

    private static async Task<JsonObject> CreateAsync(ApiSession editor, JsonObject system, SeededTemplates templates, string name, JsonObject? placement = null)
    {
        var body = NewComponent(templates, name);
        if (placement is not null)
        {
            body["placement"] = placement;
        }

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<(ApiSession Editor, JsonObject System, SeededTemplates Templates)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System), templates);
    }
}
```

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{id}/restore", "post", "#/components/schemas/RecordResponse")]
```

with:

```csharp
    [InlineData("/api/v1/records/{id}/restore", "post", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}", "get", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}", "put", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}", "delete", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/components/{id}/move", "post", "#/components/schemas/RecordResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{id}/restore", "post", new[] { "400", "401", "403", "404", "409", "429" })]
```

with:

```csharp
    [InlineData("/api/v1/records/{id}/restore", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/systems/{systemId}/components", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/systems/{systemId}/components", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/components/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/components/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/components/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/components/{id}/move", "post", new[] { "400", "401", "403", "404", "409", "429" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/systems", "post", "RecordResponse")]
```

with:

```csharp
    [InlineData("/api/v1/systems", "post", "RecordResponse")]
    [InlineData("/api/v1/systems/{systemId}/components", "post", "RecordResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/field-types", "get", "FieldTypeSummary")]
```

with:

```csharp
    [InlineData("/api/v1/field-types", "get", "FieldTypeSummary")]
    [InlineData("/api/v1/systems/{systemId}/components", "get", "ComponentNodeResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("UpdateSystemRequest", new[] { "name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp" })]
```

with:

```csharp
    [InlineData("UpdateSystemRequest", new[] { "name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp" })]
    [InlineData("CreateComponentRequest", new[] { "name", "templateId" })]
    [InlineData("UpdateComponentRequest", new[] { "name", "shortDescription", "aliases", "typeCode", "ownerName", "ownerEmail", "values", "extraSections", "extraFields", "concurrencyStamp" })]
    [InlineData("PlacementRequest", new[] { "parentComponentId", "sortOrder" })]
    [InlineData("MoveComponentRequest", new[] { "parentComponentId", "sortOrder", "concurrencyStamp" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "POST api/v1/records/{id:guid}/restore", Policies.CanEdit },
```

with:

```csharp
        { "POST api/v1/records/{id:guid}/restore", Policies.CanEdit },
        { "GET api/v1/systems/{systemId:guid}/components", Policies.CanRead },
        { "POST api/v1/systems/{systemId:guid}/components", Policies.CanEdit },
        { "GET api/v1/components/{id:guid}", Policies.CanRead },
        { "PUT api/v1/components/{id:guid}", Policies.CanEdit },
        { "DELETE api/v1/components/{id:guid}", Policies.CanEdit },
        { "POST api/v1/components/{id:guid}/move", Policies.CanEdit },
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 36, Passed: 256, Skipped: 0, Total: 292`: the 14 component tests (no component can be created yet), the 6 new policy rows and the 16 new document rows.

- [ ] **Step 3: Add the component contracts**

Create `src/Vitals.Api/Contracts/ComponentContracts.cs`:

```csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>Where a component sits: under a top-level component of its system, or (null) directly under the system.</summary>
public sealed record PlacementRequest
{
    public required Guid? ParentComponentId { get; init; }

    /// <summary>Order among its siblings.</summary>
    public required int SortOrder { get; init; }

    public ComponentPlacement ToPlacement() => new(ParentComponentId, SortOrder);
}

/// <summary>
/// A new component of the system in the URL. Without <see cref="Placement"/> it goes directly under the system, first.
/// Placement errors are keyed <c>placement.parentComponentId</c>.
/// </summary>
public sealed record CreateComponentRequest
{
    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public IReadOnlyList<string?>? Aliases { get; init; }

    /// <summary>Lookup SystemType (optional for a component).</summary>
    public string? TypeCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    /// <summary>A component template. The record follows its current version.</summary>
    public required Guid TemplateId { get; init; }

    public PlacementRequest? Placement { get; init; }

    public JsonObject? Values { get; init; }

    public IReadOnlyList<SectionDefinition>? ExtraSections { get; init; }

    public IReadOnlyList<FieldDefinition>? ExtraFields { get; init; }

    /// <summary>Errors the endpoint answers before the service runs (see <see cref="RecordDocuments.Problems"/>).</summary>
    public IReadOnlyList<FieldError> Problems() => RecordDocuments.Problems(Values, ExtraSections, ExtraFields, isSave: false);

    public RecordInput ToInput() => new()
    {
        Name = Name,
        ShortDescription = ShortDescription,
        Aliases = Aliases,
        TypeCode = TypeCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        TemplateId = TemplateId,
        Placement = Placement?.ToPlacement(),
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
    };
}

/// <summary>
/// A whole-component save. Every member must be sent except <see cref="Placement"/>: leaving it out keeps the
/// component where it is, so a form without the tree never moves anything (spec 11).
/// </summary>
public sealed record UpdateComponentRequest
{
    public required string Name { get; init; }

    public required string? ShortDescription { get; init; }

    public required IReadOnlyList<string?>? Aliases { get; init; }

    public required string? TypeCode { get; init; }

    public required string? OwnerName { get; init; }

    public required string? OwnerEmail { get; init; }

    public PlacementRequest? Placement { get; init; }

    public required JsonObject Values { get; init; }

    public required IReadOnlyList<SectionDefinition> ExtraSections { get; init; }

    public required IReadOnlyList<FieldDefinition> ExtraFields { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    /// <summary>Errors the endpoint answers before the service runs (see <see cref="RecordDocuments.Problems"/>).</summary>
    public IReadOnlyList<FieldError> Problems() => RecordDocuments.Problems(Values, ExtraSections, ExtraFields, isSave: true);

    public RecordInput ToInput() => new()
    {
        Name = Name,
        ShortDescription = ShortDescription,
        Aliases = Aliases,
        TypeCode = TypeCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        Placement = Placement?.ToPlacement(),
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
        ConcurrencyStamp = ConcurrencyStamp,
    };
}

/// <summary>Moves a component within its system without resending the record. Errors are keyed <c>parentComponentId</c>.</summary>
public sealed record MoveComponentRequest
{
    /// <summary>A top-level component of the same system, or null for directly under the system.</summary>
    public required Guid? ParentComponentId { get; init; }

    public required int SortOrder { get; init; }

    /// <summary>The stamp the editor read.</summary>
    public required Guid ConcurrencyStamp { get; init; }
}
```

- [ ] **Step 4: Add the component endpoints**

Create `src/Vitals.Api/Endpoints/ComponentEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>Components (spec 5 and 11): a system's tree, the read model, create, the whole-record save, archive and move.</summary>
public static class ComponentEndpoints
{
    public static RouteGroupBuilder MapComponentEndpoints(this RouteGroupBuilder api)
    {
        var ofSystem = api.MapGroup("/systems/{systemId:guid}/components").WithTags("Components");

        ofSystem.MapGet("", async (Guid systemId, RecordService records, CancellationToken cancellationToken, bool includeArchived = false) =>
                ApiResults.Ok(
                    await records.ListComponentsAsync(systemId, includeArchived, cancellationToken),
                    nodes => nodes.Select(ComponentNodeResponse.From).ToList()))
            .Produces<List<ComponentNodeResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListComponents")
            .WithSummary("A system's component tree, by sort order then name. Archived components are left out unless includeArchived is true.");

        ofSystem.MapPost("", async (Guid systemId, CreateComponentRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Created(
                        await records.CreateComponentAsync(systemId, request.ToInput(), cancellationToken),
                        RecordResponse.From,
                        r => $"/api/v1/components/{r.Id}"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateComponent")
            .WithSummary("Creates a component of the system, directly under it unless a placement says otherwise.");

        var components = api.MapGroup("/components").WithTags("Components");

        components.MapGet("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.GetAsync(id, RecordKind.Component, cancellationToken), RecordResponse.From))
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetComponent")
            .WithSummary("A component's read model, archived or not, with its sub-components.");

        components.MapPut("/{id:guid}", async (Guid id, UpdateComponentRequest request, RecordService records, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await records.UpdateAsync(id, request.ToInput(), RecordKind.Component, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateComponent")
            .WithSummary("Saves the whole component. Without a placement it stays where it is. A stale concurrencyStamp is a 409 carrying currentConcurrencyStamp.");

        components.MapDelete("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(await records.ArchiveAsync(id, RecordKind.Component, cancellationToken), RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveComponent")
            .WithSummary("Archives a component with its sub-components and returns it.");

        components.MapPost("/{id:guid}/move", async (Guid id, MoveComponentRequest request, RecordService records, CancellationToken cancellationToken) =>
                ApiResults.Ok(
                    await records.MoveAsync(id, request.ParentComponentId, request.SortOrder, request.ConcurrencyStamp, cancellationToken),
                    RecordResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("MoveComponent")
            .WithSummary("Moves a component within its system (a new parent or sort order) without validating its values again.");

        return api;
    }
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapRecordEndpoints();
```

with:

```csharp
api.MapRecordEndpoints();
api.MapComponentEndpoints();
```

- [ ] **Step 5: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 292, Skipped: 0, Total: 292`.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Contracts/ComponentContracts.cs src/Vitals.Api/Endpoints/ComponentEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/ComponentEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(api): components: tree, create with a placement, save, archive and move

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Templates: list, read, versions, create, new version and archive

Everyone reads templates; only administrators change them. A new version sends the whole definition (`sections` and `fields`) with the `expectedVersion` it was edited from, so two administrators can never both create version N+1. The contracts are flat, so the validator's paths (`fields[1].type`) are the request's own.

**Files:**
- Create: `src/Vitals.Api/Contracts/TemplateContracts.cs`, `src/Vitals.Api/Endpoints/TemplateEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/TemplateEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/RoleTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/TemplateEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class TemplateEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Administrators_create_templates_that_readers_can_read()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(RecordApi.UniqueName("Developed System")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var template = await response.JsonAsync();
        Assert.Equal($"/api/v1/templates/{template.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal("system", template["appliesTo"]!.GetValue<string>());
        Assert.Equal(1, template["currentVersion"]!.GetValue<int>());
        Assert.Equal(["repositories"], template["fields"]!.AsArray().Select(f => f!["key"]!.GetValue<string>()));
        Assert.Equal(template.ToJsonString(), (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{template.Id()}"))!.ToJsonString());
        var listed = await reader.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates");
        Assert.Contains(listed!, t => t!.Id() == template.Id());
        var version = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{template.Id()}/versions/1");
        Assert.Equal(1, version!["version"]!.GetValue<int>());
        Assert.Equal("build", version["sections"]![0]!["key"]!.GetValue<string>());
    }

    [Fact]
    public async Task Definition_errors_come_back_at_the_documented_paths()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var body = NewTemplate(" ");
        body["sections"]![0]!["key"] = "Build Section";
        body["fields"]!.AsArray().Add(new JsonObject { ["key"] = "owner", ["section"] = "overview", ["label"] = "Owner", ["type"] = "person" });

        var errors = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", body)).ErrorsAsync();

        Assert.Equal(["Enter a name."], errors["name"]);
        Assert.True(errors.ContainsKey("sections[0].key"));
        Assert.Equal(["Unknown field type 'person'."], errors["fields[1].type"]);
    }

    [Fact]
    public async Task A_duplicate_name_is_a_conflict_and_a_repeated_settings_key_is_refused()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var repeated = NewTemplate(RecordApi.UniqueName("Repeated")).ToJsonString()
            .Replace("\"itemType\":\"url\"", "\"itemType\":\"url\",\"itemType\":\"text\"", StringComparison.Ordinal);

        var duplicate = await admin.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(template["name"]!.GetValue<string>().ToLowerInvariant()));
        var errors = await (await admin.Client.PostAsync("/api/v1/templates", RecordApi.RawJson(repeated))).ErrorsAsync();

        Assert.Equal($"A template named {template["name"]} already exists.", await duplicate.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Contains("\"itemType\":\"text\"", repeated, StringComparison.Ordinal);
        Assert.Equal(["fields[0].settings"], errors.Keys);
    }

    [Fact]
    public async Task A_new_version_needs_the_version_it_was_edited_from()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit["fields"]!.AsArray().Add(new JsonObject { ["key"] = "buildNotes", ["section"] = "build", ["label"] = "Build notes", ["type"] = "richText", ["order"] = 20 });

        var saved = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit);
        var stale = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(2, (await saved.JsonAsync())["currentVersion"]!.GetValue<int>());
        Assert.Equal("Someone else saved version 2 of this template. Reload it and make your changes again.", await stale.ProblemTitleAsync(HttpStatusCode.Conflict));
        var first = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{template.Id()}/versions/1");
        Assert.Single(first!["fields"]!.AsArray());
    }

    [Fact]
    public async Task A_new_version_cannot_change_the_type_of_a_field()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit["fields"]![0]!["type"] = "text";
        edit["fields"]![0]!["settings"] = null;

        var errors = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit)).ErrorsAsync();

        Assert.Equal(["Add a new field instead of changing the type of an existing one."], errors["fields[0].type"]);
    }

    [Theory]
    [InlineData("expectedVersion")]
    [InlineData("fields")]
    public async Task A_new_version_that_leaves_out_a_member_is_a_bad_request(string member)
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit.Remove(member);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_new_version_with_null_sections_is_refused_at_sections()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit["sections"] = null;

        var errors = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit)).ErrorsAsync();

        Assert.Equal(["sections"], errors.Keys);
    }

    [Fact]
    public async Task A_template_in_use_cannot_be_archived_and_an_unused_one_can()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var used = await CreateAsync(admin);
        await admin.CreateSystemAsync(used.Id());
        var unused = await CreateAsync(admin);

        var inUse = await admin.Client.DeleteAsync($"/api/v1/templates/{used.Id()}");
        var archived = await admin.Client.DeleteAsync($"/api/v1/templates/{unused.Id()}");

        Assert.Equal("This template is used by 1 record, so it can't be archived.", await inUse.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        Assert.True((await archived.JsonAsync())["isArchived"]!.GetValue<bool>());
        Assert.DoesNotContain((await admin.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates"))!, t => t!.Id() == unused.Id());
        Assert.Contains((await admin.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates?includeArchived=true"))!, t => t!.Id() == unused.Id());
    }

    [Fact]
    public async Task Unknown_templates_and_versions_are_404()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);

        Assert.Equal("This template does not exist.", await (await admin.Client.GetAsync($"/api/v1/templates/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This template version does not exist.", await (await admin.Client.GetAsync($"/api/v1/templates/{template.Id()}/versions/9")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This template does not exist.", await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{Guid.NewGuid()}", UpdateOf(template))).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Editors_cannot_change_templates()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync($"/api/v1/templates/{template.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(RecordApi.UniqueName("Editor template")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", UpdateOf(template))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.DeleteAsync($"/api/v1/templates/{template.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Saving_a_template_needs_the_antiforgery_token()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        admin.SendXsrfHeader = false;

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", UpdateOf(template));

        Assert.Equal(AntiforgeryFilter.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private static JsonObject NewTemplate(string name) => new()
    {
        ["name"] = name,
        ["appliesTo"] = "system",
        ["description"] = "Systems built in house.",
        ["sections"] = new JsonArray(new JsonObject { ["key"] = "build", ["title"] = "Build and deploy", ["order"] = 40 }),
        ["fields"] = new JsonArray(new JsonObject
        {
            ["key"] = "repositories",
            ["section"] = "build",
            ["label"] = "Repositories",
            ["type"] = "list",
            ["settings"] = new JsonObject { ["itemType"] = "url" },
            ["order"] = 10,
        }),
    };

    /// <summary>What the template editor sends back: the definition it read and the version it read.</summary>
    private static JsonObject UpdateOf(JsonObject template) => new()
    {
        ["expectedVersion"] = template["currentVersion"]!.GetValue<int>(),
        ["sections"] = template["sections"]!.DeepClone(),
        ["fields"] = template["fields"]!.DeepClone(),
    };

    private static async Task<JsonObject> CreateAsync(ApiSession admin)
    {
        var response = await admin.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(RecordApi.UniqueName("Developed System")));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }
}
```

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/components/{id}/move", "post", "#/components/schemas/RecordResponse")]
```

with:

```csharp
    [InlineData("/api/v1/components/{id}/move", "post", "#/components/schemas/RecordResponse")]
    [InlineData("/api/v1/templates/{id}", "get", "#/components/schemas/TemplateResponse")]
    [InlineData("/api/v1/templates/{id}", "put", "#/components/schemas/TemplateResponse")]
    [InlineData("/api/v1/templates/{id}", "delete", "#/components/schemas/TemplateSummaryResponse")]
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", "#/components/schemas/TemplateVersionResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/components/{id}/move", "post", new[] { "400", "401", "403", "404", "409", "429" })]
```

with:

```csharp
    [InlineData("/api/v1/components/{id}/move", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/templates", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/templates", "post", new[] { "400", "401", "403", "409", "429" })]
    [InlineData("/api/v1/templates/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/templates/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/templates/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", new[] { "401", "403", "404" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/systems/{systemId}/components", "post", "RecordResponse")]
```

with:

```csharp
    [InlineData("/api/v1/systems/{systemId}/components", "post", "RecordResponse")]
    [InlineData("/api/v1/templates", "post", "TemplateResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/systems/{systemId}/components", "get", "ComponentNodeResponse")]
```

with:

```csharp
    [InlineData("/api/v1/systems/{systemId}/components", "get", "ComponentNodeResponse")]
    [InlineData("/api/v1/templates", "get", "TemplateSummaryResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("MoveComponentRequest", new[] { "parentComponentId", "sortOrder", "concurrencyStamp" })]
```

with:

```csharp
    [InlineData("MoveComponentRequest", new[] { "parentComponentId", "sortOrder", "concurrencyStamp" })]
    [InlineData("CreateTemplateRequest", new[] { "name", "appliesTo" })]
    [InlineData("UpdateTemplateRequest", new[] { "expectedVersion", "sections", "fields" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("WatchKind", new[] { "certificate", "secret", "date" })]
```

with:

```csharp
    [InlineData("WatchKind", new[] { "certificate", "secret", "date" })]
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "POST api/v1/components/{id:guid}/move", Policies.CanEdit },
```

with:

```csharp
        { "POST api/v1/components/{id:guid}/move", Policies.CanEdit },
        { "GET api/v1/templates", Policies.CanRead },
        { "GET api/v1/templates/{id:guid}", Policies.CanRead },
        { "GET api/v1/templates/{id:guid}/versions/{version:int}", Policies.CanRead },
        { "POST api/v1/templates", Policies.CanAdminister },
        { "PUT api/v1/templates/{id:guid}", Policies.CanAdminister },
        { "DELETE api/v1/templates/{id:guid}", Policies.CanAdminister },
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
    [InlineData("/api/v1/systems")]
```

with:

```csharp
    [InlineData("/api/v1/systems")]
    [InlineData("/api/v1/templates")]
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 34, Passed: 292, Skipped: 0, Total: 326`: the 12 template tests, the anonymous `GET /api/v1/templates` case, the 6 new policy rows and the 15 new document rows.

- [ ] **Step 3: Add the template contracts**

Create `src/Vitals.Api/Contracts/TemplateContracts.cs`:

```csharp
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Templates;

namespace Vitals.Api.Contracts;

/// <summary>A template in the templates list.</summary>
public sealed record TemplateSummaryResponse(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy)
{
    public static TemplateSummaryResponse From(TemplateSummary t) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy);
}

/// <summary>
/// A template with the definition of its current version: its sections and fields (spec 4.2). The core sections and
/// fields every template has are not listed unless the definition overrides them.
/// </summary>
public sealed record TemplateResponse(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy,
    IReadOnlyList<SectionDefinition> Sections,
    IReadOnlyList<FieldDefinition> Fields)
{
    public static TemplateResponse From(TemplateDetails t) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy, t.Definition.Sections, t.Definition.Fields);
}

/// <summary>One immutable version of a template's definition.</summary>
public sealed record TemplateVersionResponse(
    Guid TemplateId,
    int Version,
    IReadOnlyList<SectionDefinition> Sections,
    IReadOnlyList<FieldDefinition> Fields,
    DateTime CreatedAt,
    string CreatedBy)
{
    public static TemplateVersionResponse From(TemplateVersionDetails v) =>
        new(v.TemplateId, v.Version, v.Definition.Sections, v.Definition.Fields, v.CreatedAt, v.CreatedBy);
}

/// <summary>
/// A new template and its version 1. Definition errors are keyed by these property names (<c>sections[0].key</c>,
/// <c>fields[2].type</c>).
/// </summary>
public sealed record CreateTemplateRequest
{
    public required string Name { get; init; }

    /// <summary><c>system</c> or <c>component</c>.</summary>
    public required TemplateAppliesTo AppliesTo { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<SectionDefinition>? Sections { get; init; }

    public IReadOnlyList<FieldDefinition>? Fields { get; init; }

    /// <summary>A key repeated in a field's settings, which the service would otherwise store with both copies.</summary>
    public IReadOnlyList<FieldError> Problems() => RequestJson.RepeatedKeysInSettings(Fields, "fields").ToList();

    public NewTemplate ToNewTemplate() =>
        new(Name, AppliesTo, Description, new TemplateDefinition { Sections = Sections ?? [], Fields = Fields ?? [] });
}

/// <summary>
/// A template's next version: the whole definition, and the version it was edited from. If someone else saved a version
/// since, the save is a 409 and nothing is written.
/// </summary>
public sealed record UpdateTemplateRequest
{
    public required int ExpectedVersion { get; init; }

    public required IReadOnlyList<SectionDefinition> Sections { get; init; }

    public required IReadOnlyList<FieldDefinition> Fields { get; init; }

    /// <summary>
    /// A save replaces the whole definition, so a part sent as null is refused rather than read as empty; and a key
    /// repeated in a field's settings is refused rather than stored with both copies.
    /// </summary>
    public IReadOnlyList<FieldError> Problems()
    {
        var errors = new List<FieldError>();
        if (Sections is null)
        {
            errors.Add(new FieldError("sections", "Send the template's sections ([] when there are none)."));
        }

        if (Fields is null)
        {
            errors.Add(new FieldError("fields", "Send the template's fields ([] when there are none)."));
        }

        errors.AddRange(RequestJson.RepeatedKeysInSettings(Fields, "fields"));
        return errors;
    }

    public TemplateDefinition ToDefinition() => new() { Sections = Sections, Fields = Fields };
}
```

- [ ] **Step 4: Add the template endpoints**

Create `src/Vitals.Api/Endpoints/TemplateEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Templates;

namespace Vitals.Api.Endpoints;

/// <summary>Templates and their immutable versions (spec 4.2, 5). Everyone reads them; administrators change them.</summary>
public static class TemplateEndpoints
{
    public static RouteGroupBuilder MapTemplateEndpoints(this RouteGroupBuilder api)
    {
        var templates = api.MapGroup("/templates").WithTags("Templates");

        templates.MapGet("", async (TemplateService service, CancellationToken cancellationToken, bool includeArchived = false) =>
                TypedResults.Ok((await service.ListAsync(includeArchived, cancellationToken)).Select(TemplateSummaryResponse.From).ToList()))
            .Produces<List<TemplateSummaryResponse>>()
            .WithName("ListTemplates")
            .WithSummary("Lists templates by name. Archived templates are left out unless includeArchived is true.");

        templates.MapGet("/{id:guid}", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.GetAsync(id, cancellationToken), TemplateResponse.From))
            .Produces<TemplateResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetTemplate")
            .WithSummary("A template with the definition of its current version.");

        templates.MapGet("/{id:guid}/versions/{version:int}", async (Guid id, int version, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.GetVersionAsync(id, version, cancellationToken), TemplateVersionResponse.From))
            .Produces<TemplateVersionResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetTemplateVersion")
            .WithSummary("One version of a template's definition, as records on that version use it.");

        templates.MapPost("", async (CreateTemplateRequest request, TemplateService service, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Created(await service.CreateAsync(request.ToNewTemplate(), cancellationToken), TemplateResponse.From, t => $"/api/v1/templates/{t.Id}"))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateTemplate")
            .WithSummary("Creates a template and its version 1.");

        templates.MapPut("/{id:guid}", async (Guid id, UpdateTemplateRequest request, TemplateService service, CancellationToken cancellationToken) =>
                request.Problems() is { Count: > 0 } problems
                    ? ApiResults.ValidationProblem(problems)
                    : ApiResults.Ok(await service.SaveNewVersionAsync(id, request.ExpectedVersion, request.ToDefinition(), cancellationToken), TemplateResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateTemplate")
            .WithSummary("Saves the definition as the template's next version. expectedVersion must be the current version, or the save is a 409.");

        templates.MapDelete("/{id:guid}", async (Guid id, TemplateService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ArchiveAsync(id, cancellationToken), TemplateSummaryResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<TemplateSummaryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ArchiveTemplate")
            .WithSummary("Archives a template that no active record uses, and returns it. Records that already follow it keep working.");

        return api;
    }
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapComponentEndpoints();
```

with:

```csharp
api.MapComponentEndpoints();
api.MapTemplateEndpoints();
```

- [ ] **Step 5: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 326, Skipped: 0, Total: 326`.

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Contracts/TemplateContracts.cs src/Vitals.Api/Endpoints/TemplateEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/TemplateEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/RoleTests.cs
git commit -m "feat(api): templates: read, create, save a new version and archive

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: The template upgrade

`POST records/{id}/upgrade-template` moves a record to its template's newest version when an editor accepts it. Values the new version's rules now refuse are saved all the same and returned in `errors`, keyed by path like a validation problem, so the answer is 200 (spec 11). Only a broken record-only definition makes it a 400, and then nothing is saved.

**Files:**
- Create: `src/Vitals.Api/Contracts/UpgradeContracts.cs`
- Modify: `src/Vitals.Api/Endpoints/RecordEndpoints.cs`
- Create (tests): `tests/Vitals.Api.Tests/UpgradeTemplateTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/UpgradeTemplateTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class UpgradeTemplateTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Upgrading_moves_the_record_to_the_newest_version_and_returns_the_errors_of_carried_values()
    {
        var (editor, system, templateId) = await SystemOnTemplateWithNewVersionAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var outcome = await response.JsonAsync();
        var record = outcome["record"]!;
        Assert.Equal(2, record["templateVersion"]!.GetValue<int>());
        Assert.Equal(templateId, record["templateId"]!.GetValue<Guid>());
        Assert.Contains(record["layout"]!.AsArray().SelectMany(s => s!["fields"]!.AsArray()), f => f!["key"]!.GetValue<string>() == "buildNotes");
        Assert.Equal("ABC-12345", record["values"]!["code"]!.GetValue<string>());
        Assert.Equal(["values.code"], outcome["errors"]!.AsObject().Select(e => e.Key));
        Assert.NotEqual(system.Stamp(), record.Stamp());
    }

    [Fact]
    public async Task A_stale_stamp_is_a_409_with_the_current_stamp()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var update = RecordApi.UpdateOf(system);
        update["shortDescription"] = "Changed first";
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(saved.Stamp(), (await response.JsonAsync())["currentConcurrencyStamp"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task A_broken_record_only_definition_is_a_400_and_nothing_is_saved()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            var stored = await db.Records.SingleAsync(r => r.Id == system.Id());
            stored.Document = """{"schemaVersion":1,"values":{"code":"ABC-12345"},"extraFields":[{"key":"Bad Key","section":"overview","label":"Odd","type":"text"}]}""";
            await db.SaveChangesAsync();
        }

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() });

        Assert.True((await response.ErrorsAsync()).ContainsKey("extraFields[0].key"));
        var after = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal(1, after!["templateVersion"]!.GetValue<int>());
        Assert.Equal(system.Stamp(), after.Stamp());
    }

    [Fact]
    public async Task An_archived_record_cannot_be_upgraded()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var archived = await (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).JsonAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = archived.Stamp() });

        Assert.Equal("This record is archived. Restore it before changing it.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task An_upgrade_without_a_stamp_is_a_bad_request_and_an_unknown_record_is_404()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { })).StatusCode);
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_upgrade_and_editors_need_the_antiforgery_token()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        editor.SendXsrfHeader = false;

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).StatusCode);
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// A system on version 1 of a template of its own with code "ABC-12345"; version 2 adds a field and limits code to
    /// 5 characters, so the carried value fails the new rule.
    /// </summary>
    private async Task<(ApiSession Editor, JsonObject System, Guid TemplateId)> SystemOnTemplateWithNewVersionAsync()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var created = await admin.Client.PostAsJsonAsync("/api/v1/templates", new
        {
            name = RecordApi.UniqueName("Upgradable"),
            appliesTo = "system",
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new[] { new { key = "code", section = "build", label = "Code", type = "text", order = 10 } },
        });
        var template = await created.JsonAsync();

        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var body = RecordApi.NewSystem(template.Id());
        body["values"] = new JsonObject { ["code"] = "ABC-12345" };
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync();

        var saved = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", new
        {
            expectedVersion = 1,
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new object[]
            {
                new { key = "code", section = "build", label = "Code", type = "text", settings = new { maxLength = 5 }, order = 10 },
                new { key = "buildNotes", section = "build", label = "Build notes", type = "richText", order = 20 },
            },
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        return (editor, system, template.Id());
    }
}
```

The structural-error test writes a broken record-only field straight into the stored document, because no save through the API can store one.

Add the new operation to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", "#/components/schemas/TemplateVersionResponse")]
```

with:

```csharp
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", "#/components/schemas/TemplateVersionResponse")]
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", "#/components/schemas/UpgradeTemplateResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", new[] { "401", "403", "404" })]
```

with:

```csharp
    [InlineData("/api/v1/templates/{id}/versions/{version}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", new[] { "400", "401", "403", "404", "409", "429" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("UpdateTemplateRequest", new[] { "expectedVersion", "sections", "fields" })]
```

with:

```csharp
    [InlineData("UpdateTemplateRequest", new[] { "expectedVersion", "sections", "fields" })]
    [InlineData("UpgradeTemplateRequest", new[] { "concurrencyStamp" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "DELETE api/v1/templates/{id:guid}", Policies.CanAdminister },
```

with:

```csharp
        { "DELETE api/v1/templates/{id:guid}", Policies.CanAdminister },
        { "POST api/v1/records/{id:guid}/upgrade-template", Policies.CanEdit },
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 10, Passed: 326, Skipped: 0, Total: 336`: the 6 upgrade tests (404), the policy row and the 3 document rows.

- [ ] **Step 3: Add the upgrade contracts and endpoint**

Create `src/Vitals.Api/Contracts/UpgradeContracts.cs`:

```csharp
using Vitals.Api.Http;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

public sealed record UpgradeTemplateRequest
{
    /// <summary>The stamp the editor read.</summary>
    public required Guid ConcurrencyStamp { get; init; }
}

/// <summary>
/// The record on its template's newest version, and the errors of values it carried over that fail the new version's
/// rules, keyed by path like a validation problem. The record is saved all the same; the editor fixes the values in the
/// next save (spec 11).
/// </summary>
public sealed record UpgradeTemplateResponse(RecordResponse Record, IReadOnlyDictionary<string, string[]> Errors)
{
    public static UpgradeTemplateResponse From(UpgradeOutcome outcome) =>
        new(RecordResponse.From(outcome.Record), ApiResults.Errors(outcome.Errors));
}
```

In `src/Vitals.Api/Endpoints/RecordEndpoints.cs`, replace:

```csharp
            .WithSummary("Restores an archived system or component, with the components archived together with it.");
```

with:

```csharp
            .WithSummary("Restores an archived system or component, with the components archived together with it.");

        records.MapPost("/{id:guid}/upgrade-template", async (Guid id, UpgradeTemplateRequest request, RecordService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpgradeTemplateAsync(id, request.ConcurrencyStamp, cancellationToken), UpgradeTemplateResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<UpgradeTemplateResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpgradeRecordTemplate")
            .WithSummary("Moves the record to its template's newest version. Values that fail the new version's rules are saved and returned in errors (200); a broken record-only definition is a 400 and nothing is saved.");
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 336, Skipped: 0, Total: 336`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Contracts/UpgradeContracts.cs src/Vitals.Api/Endpoints/RecordEndpoints.cs tests/Vitals.Api.Tests/UpgradeTemplateTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(api): upgrade a record to its template's newest version

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: Knowledge entries

Knowledge entries are filed on a system or a component and saved on their own, so adding one never changes the record's stamp. On a system, `includeComponents=true` adds the entries of its components, each naming its record. A stale save is a 409 with the entry's current stamp.

**Files:**
- Create: `src/Vitals.Api/Contracts/KnowledgeContracts.cs`, `src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/KnowledgeEntryEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/KnowledgeEntryEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class KnowledgeEntryEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_entry_is_filed_on_a_record_with_the_next_number()
    {
        var (editor, system) = await SystemAsync();

        var first = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("Payroll export fails"));
        var second = await CreateAsync(editor, system.Id(), "Roster sync is late");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var entry = await first.JsonAsync();
        Assert.Equal($"/api/v1/knowledge-entries/{entry.Id()}", first.Headers.Location?.OriginalString);
        Assert.Matches("^KB-\\d{4}$", entry["displayNumber"]!.GetValue<string>());
        Assert.Equal(entry["number"]!.GetValue<long>() + 1, second["number"]!.GetValue<long>());
        Assert.Equal("system", entry["recordKind"]!.GetValue<string>());
        Assert.Equal(system["name"]!.GetValue<string>(), entry["recordName"]!.GetValue<string>());
        Assert.Equal("<p>Restart the export.</p>", entry["solution"]!.GetValue<string>());
        Assert.Equal(["payroll", "sftp"], entry["tags"]!.AsArray().Select(t => t!.GetValue<string>()));
        var record = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal(2, record!["knowledgeEntryCount"]!.GetValue<int>());
        Assert.Equal(system.Stamp(), record.Stamp());
    }

    [Fact]
    public async Task A_systems_list_can_include_its_components_entries()
    {
        var (editor, system) = await SystemAsync();
        var templates = await factory.ReferenceDataAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = "Payroll export feed", templateId = templates.Component })).JsonAsync();
        var own = await CreateAsync(editor, system.Id(), "On the system");
        var onComponent = await CreateAsync(editor, component.Id(), "On the component");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var systemOnly = await reader.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{system.Id()}/knowledge-entries");
        var withComponents = await reader.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{system.Id()}/knowledge-entries?includeComponents=true");

        Assert.Equal([own.Id()], systemOnly!.Select(e => e!.Id()));
        Assert.Equal([onComponent.Id(), own.Id()], withComponents!.Select(e => e!.Id()));
        Assert.Equal("component", withComponents![0]!["recordKind"]!.GetValue<string>());
        Assert.Equal("Payroll export feed", withComponents[0]!["recordName"]!.GetValue<string>());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", new
        {
            title = " ",
            solution = "",
            tags = new[] { "ok", new string('t', 101) },
        })).ErrorsAsync();

        Assert.Equal(["Enter a title."], errors["title"]);
        Assert.Equal(["Enter the solution."], errors["solution"]);
        Assert.Equal(["Use at most 100 characters."], errors["tags[1]"]);
    }

    [Fact]
    public async Task Saving_needs_the_current_stamp()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Certificate renewal");
        var update = UpdateOf(entry);
        update["title"] = "Certificate renewal steps";

        var saved = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update);
        var stale = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedEntry = await saved.JsonAsync();
        Assert.Equal("Certificate renewal steps", savedEntry["title"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var problem = await stale.JsonAsync();
        Assert.Equal("Someone else changed this knowledge entry. Reload it and make your changes again.", problem["title"]!.GetValue<string>());
        Assert.Equal(savedEntry.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Save_errors_come_back_at_the_documented_paths_and_an_unknown_entry_is_404()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Path check");
        var update = UpdateOf(entry);
        update["title"] = new string('t', 301);
        update["solution"] = null;

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update)).ErrorsAsync();
        var unknown = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{Guid.NewGuid()}", UpdateOf(entry));

        Assert.Equal(["Use at most 300 characters."], errors["title"]);
        Assert.Equal(["Enter the solution."], errors["solution"]);
        Assert.Equal("This knowledge entry does not exist.", await unknown.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("concurrencyStamp")]
    [InlineData("symptoms")]
    public async Task A_save_that_leaves_out_a_member_is_a_bad_request(string member)
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Missing member");
        var update = UpdateOf(entry);
        update.Remove(member);

        Assert.Equal(HttpStatusCode.BadRequest, (await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update)).StatusCode);
    }

    [Fact]
    public async Task Deleting_an_entry_answers_204_and_it_is_gone()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Short lived");

        var deleted = await editor.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal("This knowledge entry does not exist.", await (await editor.Client.GetAsync($"/api/v1/knowledge-entries/{entry.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This knowledge entry does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_archived_record_takes_no_entry_changes_and_an_unknown_record_is_404()
    {
        var (editor, system) = await SystemAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        var archived = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("Too late"));
        var unknown = await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/knowledge-entries", NewEntry("Nowhere"));

        Assert.Equal("This record is archived. Restore it before changing its knowledge entries.", await archived.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal("This system or component does not exist.", await unknown.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_read_entries_but_cannot_change_them()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Read only");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/knowledge-entries/{entry.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("No"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", UpdateOf(entry))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Adding_an_entry_needs_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        editor.SendXsrfHeader = false;

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("No token"));

        Assert.Equal(AntiforgeryFilter.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private static object NewEntry(string title) => new
    {
        title,
        symptoms = "<p>The export file is missing.</p>",
        solution = "<p>Restart the export.</p><script>alert(1)</script>",
        tags = new[] { "payroll", "sftp", "PAYROLL" },
    };

    /// <summary>What the entry editor sends back: every member as read, with the stamp it read.</summary>
    private static JsonObject UpdateOf(JsonObject entry)
    {
        var update = new JsonObject();
        foreach (var member in new[] { "title", "symptoms", "cause", "solution", "tags", "concurrencyStamp" })
        {
            update[member] = entry[member]?.DeepClone();
        }

        return update;
    }

    private static async Task<JsonObject> CreateAsync(ApiSession editor, Guid recordId, string title)
    {
        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{recordId}/knowledge-entries", NewEntry(title));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }
}
```

The tests share a host, so they compare KB numbers with each other, never with a fixed number.

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", "#/components/schemas/UpgradeTemplateResponse")]
```

with:

```csharp
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", "#/components/schemas/UpgradeTemplateResponse")]
    [InlineData("/api/v1/knowledge-entries/{id}", "get", "#/components/schemas/KnowledgeEntryResponse")]
    [InlineData("/api/v1/knowledge-entries/{id}", "put", "#/components/schemas/KnowledgeEntryResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/auth/antiforgery", "get", "204")]
```

with:

```csharp
    [InlineData("/api/v1/auth/antiforgery", "get", "204")]
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", "204")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", new[] { "400", "401", "403", "404", "409", "429" })]
```

with:

```csharp
    [InlineData("/api/v1/records/{id}/upgrade-template", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/knowledge-entries/{id}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/knowledge-entries/{id}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/templates", "post", "TemplateResponse")]
```

with:

```csharp
    [InlineData("/api/v1/templates", "post", "TemplateResponse")]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "post", "KnowledgeEntryResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/templates", "get", "TemplateSummaryResponse")]
```

with:

```csharp
    [InlineData("/api/v1/templates", "get", "TemplateSummaryResponse")]
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "get", "KnowledgeEntryResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("UpgradeTemplateRequest", new[] { "concurrencyStamp" })]
```

with:

```csharp
    [InlineData("UpgradeTemplateRequest", new[] { "concurrencyStamp" })]
    [InlineData("CreateKnowledgeEntryRequest", new[] { "title", "solution" })]
    [InlineData("UpdateKnowledgeEntryRequest", new[] { "title", "symptoms", "cause", "solution", "tags", "concurrencyStamp" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "POST api/v1/records/{id:guid}/upgrade-template", Policies.CanEdit },
```

with:

```csharp
        { "POST api/v1/records/{id:guid}/upgrade-template", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanEdit },
        { "GET api/v1/knowledge-entries/{id:guid}", Policies.CanRead },
        { "PUT api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
        { "DELETE api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 28, Passed: 336, Skipped: 0, Total: 364`: the 11 knowledge tests, the 5 new policy rows and the 12 new document rows.

- [ ] **Step 3: Add the knowledge contracts and endpoints**

Create `src/Vitals.Api/Contracts/KnowledgeContracts.cs`:

```csharp
using Vitals.Data.Knowledge;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>A knowledge entry, with the record it is filed on (a system's list tags its components' entries this way).</summary>
/// <param name="DisplayNumber">How the number is shown and cited: KB-0031.</param>
/// <param name="Symptoms">Rich text.</param>
/// <param name="Cause">Rich text.</param>
/// <param name="Solution">Rich text.</param>
public sealed record KnowledgeEntryResponse(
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
    Guid ConcurrencyStamp)
{
    public static KnowledgeEntryResponse From(KnowledgeEntryDetails k) => new(
        k.Id,
        k.Number,
        k.DisplayNumber,
        k.RecordId,
        k.RecordName,
        k.RecordKind,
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
}

/// <summary>A new knowledge entry. Errors are keyed <c>title</c>, <c>symptoms</c>, <c>cause</c>, <c>solution</c> and <c>tags[i]</c>.</summary>
public sealed record CreateKnowledgeEntryRequest
{
    public required string Title { get; init; }

    /// <summary>Rich text.</summary>
    public string? Symptoms { get; init; }

    /// <summary>Rich text.</summary>
    public string? Cause { get; init; }

    /// <summary>Rich text.</summary>
    public required string Solution { get; init; }

    public IReadOnlyList<string?>? Tags { get; init; }

    public KnowledgeEntryInput ToInput() => new() { Title = Title, Symptoms = Symptoms, Cause = Cause, Solution = Solution, Tags = Tags };
}

/// <summary>A whole-entry save: every member must be sent (null clears symptoms or cause), with the stamp the editor read.</summary>
public sealed record UpdateKnowledgeEntryRequest
{
    public required string Title { get; init; }

    public required string? Symptoms { get; init; }

    public required string? Cause { get; init; }

    public required string Solution { get; init; }

    public required IReadOnlyList<string?>? Tags { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    public KnowledgeEntryInput ToInput() => new()
    {
        Title = Title,
        Symptoms = Symptoms,
        Cause = Cause,
        Solution = Solution,
        Tags = Tags,
        ConcurrencyStamp = ConcurrencyStamp,
    };
}
```

Create `src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Knowledge;

namespace Vitals.Api.Endpoints;

/// <summary>Knowledge entries (spec 4.5, 5). They are saved on their own, so they never touch the record's stamp.</summary>
public static class KnowledgeEndpoints
{
    public static RouteGroupBuilder MapKnowledgeEndpoints(this RouteGroupBuilder api)
    {
        var ofRecord = api.MapGroup("/records/{recordId:guid}/knowledge-entries").WithTags("Knowledge");

        ofRecord.MapGet("", async (Guid recordId, KnowledgeEntryService entries, CancellationToken cancellationToken, bool includeComponents = false) =>
                ApiResults.Ok(
                    await entries.ListForRecordAsync(recordId, includeComponents, cancellationToken),
                    list => list.Select(KnowledgeEntryResponse.From).ToList()))
            .Produces<List<KnowledgeEntryResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListKnowledgeEntries")
            .WithSummary("A record's knowledge entries, newest first. includeComponents adds the entries of the components below the record, each naming its record.");

        ofRecord.MapPost("", async (Guid recordId, CreateKnowledgeEntryRequest request, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Created(
                    await entries.CreateAsync(recordId, request.ToInput(), cancellationToken),
                    KnowledgeEntryResponse.From,
                    k => $"/api/v1/knowledge-entries/{k.Id}"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<KnowledgeEntryResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateKnowledgeEntry")
            .WithSummary("Files a knowledge entry on a system or component and gives it the next KB number.");

        var knowledge = api.MapGroup("/knowledge-entries").WithTags("Knowledge");

        knowledge.MapGet("/{id:guid}", async (Guid id, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Ok(await entries.GetAsync(id, cancellationToken), KnowledgeEntryResponse.From))
            .Produces<KnowledgeEntryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetKnowledgeEntry")
            .WithSummary("One knowledge entry.");

        knowledge.MapPut("/{id:guid}", async (Guid id, UpdateKnowledgeEntryRequest request, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Ok(await entries.UpdateAsync(id, request.ToInput(), cancellationToken), KnowledgeEntryResponse.From))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<KnowledgeEntryResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateKnowledgeEntry")
            .WithSummary("Saves the whole entry. A stale concurrencyStamp is a 409 carrying currentConcurrencyStamp.");

        knowledge.MapDelete("/{id:guid}", async (Guid id, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await entries.DeleteAsync(id, cancellationToken)))
            .RequireAuthorization(Policies.CanEdit)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteKnowledgeEntry")
            .WithSummary("Deletes a knowledge entry for good. Its KB number is never used again.");

        return api;
    }
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapTemplateEndpoints();
```

with:

```csharp
api.MapTemplateEndpoints();
api.MapKnowledgeEndpoints();
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 364, Skipped: 0, Total: 364`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Contracts/KnowledgeContracts.cs src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/KnowledgeEntryEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(api): knowledge entries on systems and components

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: Reviews and links

"Mark as reviewed" moves the record's review dates without touching its stamp, so an open edit still saves afterwards. Links are posted on their From record and shown on both, with the link type's label on one side and its inverse label on the other. Neither has a get-by-id route, so a new one's `Location` is the record's list (Decision 9).

**Files:**
- Create: `src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs`, `src/Vitals.Api/Endpoints/ReviewEndpoints.cs`, `src/Vitals.Api/Endpoints/LinkEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/ReviewEndpointsTests.cs`, `tests/Vitals.Api.Tests/LinkEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/ReviewEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ReviewEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_review_answers_201_and_leaves_the_records_stamp_alone()
    {
        var (editor, system) = await SystemAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { note = "  Checked contacts and certificates.  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/records/{system.Id()}/reviews", response.Headers.Location?.OriginalString);
        var added = await response.JsonAsync();
        Assert.Equal("Checked contacts and certificates.", added["review"]!["note"]!.GetValue<string>());
        Assert.Equal(system.Id(), added["review"]!["recordId"]!.GetValue<Guid>());
        var record = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        Assert.Equal(system.Stamp(), record.Stamp());
        Assert.Equal(added["lastReviewedAt"]!.GetValue<DateTime>(), record["lastReviewedAt"]!.GetValue<DateTime>());
        Assert.Equal(added["nextReviewDue"]!.GetValue<string>(), record["nextReviewDue"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(system))).StatusCode);
    }

    [Fact]
    public async Task Reviews_are_listed_newest_first_and_the_body_is_optional()
    {
        var (editor, system) = await SystemAsync();
        await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { note = "First" });
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/reviews", content: null)).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var reviews = await reader.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{system.Id()}/reviews");

        Assert.Equal(2, reviews!.Count);
        Assert.Null(reviews[0]!["note"]);
        Assert.Equal("First", reviews[1]!["note"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_long_note_is_refused_at_note()
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { note = new string('n', 4001) })).ErrorsAsync();

        Assert.Equal(["Use at most 4000 characters."], errors["note"]);
    }

    [Fact]
    public async Task Archived_and_unknown_records_cannot_be_reviewed()
    {
        var (editor, system) = await SystemAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        Assert.Equal("This record is archived. Restore it before reviewing it.", await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { })).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/reviews", new { })).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/reviews")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_review_and_editors_need_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        editor.SendXsrfHeader = false;

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { })).StatusCode);
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { })).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }
}
```

Create `tests/Vitals.Api.Tests/LinkEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class LinkEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_link_shows_on_both_records_with_their_labels()
    {
        var (editor, from, to) = await TwoSystemsAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "Depends-On", note = "Nightly feed" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/records/{from.Id()}/links", response.Headers.Location?.OriginalString);
        var link = await response.JsonAsync();
        Assert.Equal("outgoing", link["direction"]!.GetValue<string>());
        Assert.Equal("depends-on", link["linkTypeCode"]!.GetValue<string>());
        Assert.Equal("Depends on", link["label"]!.GetValue<string>());
        Assert.Equal(to["name"]!.GetValue<string>(), link["otherRecordName"]!.GetValue<string>());
        var incoming = Assert.Single((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{to.Id()}/links"))!)!;
        Assert.Equal("incoming", incoming["direction"]!.GetValue<string>());
        Assert.Equal("Required by", incoming["label"]!.GetValue<string>());
        Assert.Equal(from.Id(), incoming["otherRecordId"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var (editor, from, _) = await TwoSystemsAsync();

        var errors = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = from.Id(), linkTypeCode = "owned-by", note = new string('n', 4001) })).ErrorsAsync();

        Assert.Equal(["A record can't link to itself."], errors["toRecordId"]);
        Assert.Equal(["owned-by is not a link type."], errors["linkTypeCode"]);
        Assert.Equal(["Use at most 4000 characters."], errors["note"]);
    }

    [Fact]
    public async Task The_same_link_twice_is_a_conflict()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" });

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" });

        Assert.Equal($"{from["name"]} is already linked to {to["name"]} as \"Replaced by\".", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Links_between_two_archived_records_are_frozen()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        var link = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "depends-on" })).JsonAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{from.Id()}");
        await editor.Client.DeleteAsync($"/api/v1/systems/{to.Id()}");
        const string frozen = "Both records are archived. Restore one of them before changing their links.";

        Assert.Equal(frozen, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" })).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(frozen, await (await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Deleting_a_link_answers_204_and_removes_it_from_both_records()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        var link = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "depends-on" })).JsonAsync();

        var deleted = await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{from.Id()}/links"))!);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{to.Id()}/links"))!);
        Assert.Equal("This link does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Links_of_an_unknown_record_are_404()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        const string missing = "This system or component does not exist.";

        Assert.Equal(missing, await (await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/links")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(missing, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/links", new { toRecordId = Guid.NewGuid(), linkTypeCode = "depends-on" })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_change_links_and_editors_need_the_antiforgery_token()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        var link = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "depends-on" })).JsonAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        editor.SendXsrfHeader = false;

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/records/{from.Id()}/links")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).StatusCode);
        Assert.Equal(AntiforgeryFilter.Title, await (await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private async Task<(ApiSession Editor, JsonObject From, JsonObject To)> TwoSystemsAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System), await editor.CreateSystemAsync(templates.System));
    }
}
```

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", "204")]
```

with:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", "204")]
    [InlineData("/api/v1/links/{id}", "delete", "204")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
```

with:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/reviews", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/reviews", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/records/{recordId}/links", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/records/{recordId}/links", "post", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/links/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "post", "KnowledgeEntryResponse")]
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "post", "KnowledgeEntryResponse")]
    [InlineData("/api/v1/records/{recordId}/reviews", "post", "AddedReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "post", "RecordLinkResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "get", "KnowledgeEntryResponse")]
```

with:

```csharp
    [InlineData("/api/v1/records/{recordId}/knowledge-entries", "get", "KnowledgeEntryResponse")]
    [InlineData("/api/v1/records/{recordId}/reviews", "get", "ReviewResponse")]
    [InlineData("/api/v1/records/{recordId}/links", "get", "RecordLinkResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("UpdateKnowledgeEntryRequest", new[] { "title", "symptoms", "cause", "solution", "tags", "concurrencyStamp" })]
```

with:

```csharp
    [InlineData("UpdateKnowledgeEntryRequest", new[] { "title", "symptoms", "cause", "solution", "tags", "concurrencyStamp" })]
    [InlineData("CreateLinkRequest", new[] { "toRecordId", "linkTypeCode" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
```

with:

```csharp
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "DELETE api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
```

with:

```csharp
        { "DELETE api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/reviews", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/reviews", Policies.CanEdit },
        { "GET api/v1/records/{recordId:guid}/links", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/links", Policies.CanEdit },
        { "DELETE api/v1/links/{id:guid}", Policies.CanEdit },
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 29, Passed: 364, Skipped: 0, Total: 393`: the 5 review and 7 link tests, the 5 new policy rows and the 12 new document rows.

- [ ] **Step 3: Add the contracts and endpoints**

Create `src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs`:

```csharp
using Vitals.Data.Links;
using Vitals.Data.Records;
using Vitals.Data.Reviews;

namespace Vitals.Api.Contracts;

public sealed record ReviewResponse(Guid Id, Guid RecordId, DateTime ReviewedAt, string ReviewedBy, string? Note)
{
    public static ReviewResponse From(ReviewDetails r) => new(r.Id, r.RecordId, r.ReviewedAt, r.ReviewedBy, r.Note);
}

/// <summary>The new review and the record's review dates after it. The record's stamp does not change.</summary>
public sealed record AddedReviewResponse(ReviewResponse Review, DateTime LastReviewedAt, DateOnly NextReviewDue)
{
    public static AddedReviewResponse From(AddedReview added) => new(ReviewResponse.From(added.Review), added.LastReviewedAt, added.NextReviewDue);
}

/// <summary>"Mark as reviewed", with an optional note (error key <c>note</c>).</summary>
public sealed record CreateReviewRequest
{
    public string? Note { get; init; }
}

/// <summary>A link as one of its two records sees it.</summary>
/// <param name="Direction"><c>outgoing</c> when this record is the link's From side, <c>incoming</c> when it is the To side.</param>
/// <param name="Label">The link type's label for an outgoing link ("Depends on"), its inverse label for an incoming one ("Required by").</param>
public sealed record RecordLinkResponse(
    Guid Id,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    string LinkTypeCode,
    string Label,
    string? Note)
{
    public static RecordLinkResponse From(RecordLinkView l) =>
        new(l.Id, l.Direction, l.OtherRecordId, l.OtherRecordName, l.OtherRecordKind, l.OtherRecordIsArchived, l.LinkTypeCode, l.Label, l.Note);
}

/// <summary>
/// A link from the record in the URL to <see cref="ToRecordId"/>. Errors are keyed <c>toRecordId</c>,
/// <c>linkTypeCode</c> and <c>note</c>.
/// </summary>
public sealed record CreateLinkRequest
{
    public required Guid ToRecordId { get; init; }

    /// <summary>An active LinkType code, for example depends-on.</summary>
    public required string LinkTypeCode { get; init; }

    public string? Note { get; init; }

    public LinkInput ToInput() => new(ToRecordId, LinkTypeCode, Note);
}
```

Create `src/Vitals.Api/Endpoints/ReviewEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Reviews;

namespace Vitals.Api.Endpoints;

/// <summary>Reviews (spec 4.5, 5). There is no route for a single review, so a new one's Location is the record's list.</summary>
public static class ReviewEndpoints
{
    public static RouteGroupBuilder MapReviewEndpoints(this RouteGroupBuilder api)
    {
        var reviews = api.MapGroup("/records/{recordId:guid}/reviews").WithTags("Reviews");

        reviews.MapGet("", async (Guid recordId, ReviewService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListAsync(recordId, cancellationToken), list => list.Select(ReviewResponse.From).ToList()))
            .Produces<List<ReviewResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListReviews")
            .WithSummary("A record's reviews, newest first.");

        reviews.MapPost("", async (Guid recordId, CreateReviewRequest? request, ReviewService service, CancellationToken cancellationToken) =>
                ApiResults.Created(
                    await service.AddAsync(recordId, request?.Note, cancellationToken),
                    AddedReviewResponse.From,
                    _ => $"/api/v1/records/{recordId}/reviews"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<AddedReviewResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateReview")
            .WithSummary("Marks the record as reviewed now and moves its next review date. The body (a note) is optional. The record's stamp does not change, so an open edit still saves.");

        return api;
    }
}
```

The request body is optional (`CreateReviewRequest?`), so "Mark as reviewed" without a note needs no body at all.

Create `src/Vitals.Api/Endpoints/LinkEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Links;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Links between records (spec 4.5, 5), shown on both records. The record in the URL is the new link's From side. There
/// is no route for a single link, so a new one's Location is the record's list.
/// </summary>
public static class LinkEndpoints
{
    public static RouteGroupBuilder MapLinkEndpoints(this RouteGroupBuilder api)
    {
        var ofRecord = api.MapGroup("/records/{recordId:guid}/links").WithTags("Links");

        ofRecord.MapGet("", async (Guid recordId, LinkService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListForRecordAsync(recordId, cancellationToken), list => list.Select(RecordLinkResponse.From).ToList()))
            .Produces<List<RecordLinkResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListLinks")
            .WithSummary("A record's links in both directions: outgoing first, then by label and the other record's name.");

        ofRecord.MapPost("", async (Guid recordId, CreateLinkRequest request, LinkService service, CancellationToken cancellationToken) =>
                ApiResults.Created(
                    await service.CreateAsync(recordId, request.ToInput(), cancellationToken),
                    RecordLinkResponse.From,
                    _ => $"/api/v1/records/{recordId}/links"))
            .RequireAuthorization(Policies.CanEdit)
            .Produces<RecordLinkResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateLink")
            .WithSummary("Links the record to another one. \"PeopleTrack replaces Harbor HR\" is posted on Harbor HR as replaced-by.");

        var links = api.MapGroup("/links").WithTags("Links");

        links.MapDelete("/{id:guid}", async (Guid id, LinkService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.DeleteAsync(id, cancellationToken)))
            .RequireAuthorization(Policies.CanEdit)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteLink")
            .WithSummary("Deletes a link. Refused only while both of its records are archived.");

        return api;
    }
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapKnowledgeEndpoints();
```

with:

```csharp
api.MapKnowledgeEndpoints();
api.MapReviewEndpoints();
api.MapLinkEndpoints();
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 393, Skipped: 0, Total: 393`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Contracts/ReviewAndLinkContracts.cs src/Vitals.Api/Endpoints/ReviewEndpoints.cs src/Vitals.Api/Endpoints/LinkEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/ReviewEndpointsTests.cs tests/Vitals.Api.Tests/LinkEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(api): reviews and links on systems and components

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: Lookups and settings

Both are replaced as a whole by an administrator, against the version that was read; a stale version is a 409 and nothing is written. `GET lookups/{category}` returns every value, inactive ones included, to every reader (Decision 12), so an administrator always starts from the full list and a viewer can label an inactive code. Settings never show or store a `Seed:` key. The tests that change lookups or settings use a host of their own (`factory.With()`).

**Files:**
- Create: `src/Vitals.Api/Contracts/ReferenceDataContracts.cs`, `src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Create (tests): `tests/Vitals.Api.Tests/LookupEndpointsTests.cs`, `tests/Vitals.Api.Tests/SettingsEndpointsTests.cs`
- Modify (tests): `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, `tests/Vitals.Api.Tests/RoleTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/LookupEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class LookupEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Everyone_gets_every_value_inactive_ones_included_with_the_version()
    {
        var own = factory.With();
        await own.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(own);
        var read = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/environment");
        var legacy = RecordApi.UniqueName("Legacy").Replace(' ', '-');
        var values = read!["values"]!.AsArray();
        values.Add(new JsonObject { ["code"] = legacy, ["label"] = "Legacy", ["sortOrder"] = 99, ["isActive"] = false, ["reviewCycleDays"] = null, ["inverseLabel"] = null });
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/lookups/Environment", new { values, expectedVersion = read["version"]!.GetValue<long>() });
        var reader = await ApiSession.WithRoleAsync(own, Roles.Reader);

        var list = await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/ENVIRONMENT");

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("Environment", list!["category"]!.GetValue<string>());
        Assert.Equal(read["version"]!.GetValue<long>() + 1, list["version"]!.GetValue<long>());
        Assert.Contains(list["values"]!.AsArray(), v => v!["code"]!.GetValue<string>() == "Production" && v["isActive"]!.GetValue<bool>());
        Assert.Contains(list["values"]!.AsArray(), v => v!["code"]!.GetValue<string>() == legacy && !v["isActive"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Replacing_needs_the_version_that_was_read()
    {
        var own = factory.With();
        await own.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(own);
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemClass"))!;
        var request = new { values = read["values"], expectedVersion = read["version"]!.GetValue<long>() };

        var saved = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemClass", request);
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemClass", request);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(read["version"]!.GetValue<long>() + 1, (await saved.JsonAsync())["version"]!.GetValue<long>());
        Assert.Equal("Someone else changed these values. Reload them and try again.", await stale.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_code_in_use_cannot_be_deleted()
    {
        var templates = await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        await admin.CreateSystemAsync(templates.System);
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemType"))!;
        var withoutVended = new JsonArray(read["values"]!.AsArray().Where(v => v!["code"]!.GetValue<string>() != "Vended").Select(v => v!.DeepClone()).ToArray());

        var response = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = withoutVended, expectedVersion = read["version"]!.GetValue<long>() });

        Assert.Equal("Vended is in use, so it can't be deleted. Deactivate it instead.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(read.ToJsonString(), (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemType"))!.ToJsonString());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/LinkType"))!;

        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/LinkType", new
        {
            values = new[]
            {
                new { code = "depends-on", label = "Depends on", sortOrder = 10, isActive = true, reviewCycleDays = (int?)null, inverseLabel = (string?)null },
                new { code = "DEPENDS-ON", label = "", sortOrder = 20, isActive = true, reviewCycleDays = (int?)30, inverseLabel = (string?)"Required by" },
            },
            expectedVersion = read["version"]!.GetValue<long>(),
        })).ErrorsAsync();

        Assert.Equal(["Enter the label for the other end of the link."], errors["values[0].inverseLabel"]);
        Assert.Equal(["Two values share this code."], errors["values[1].code"]);
        Assert.Equal(["Enter a label."], errors["values[1].label"]);
        Assert.Equal(["Only system classes have a review cycle."], errors["values[1].reviewCycleDays"]);
    }

    [Fact]
    public async Task A_replace_that_leaves_out_the_version_or_a_member_or_sends_null_values_is_a_bad_request()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var nullValues = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = (object?)null, expectedVersion = 0 });
        var noVersion = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = Array.Empty<object>() });
        var noIsActive = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new
        {
            values = new[] { new { code = "Vended", label = "Vended", sortOrder = 10, reviewCycleDays = (int?)null, inverseLabel = (string?)null } },
            expectedVersion = 0,
        });

        Assert.Equal(["values"], (await nullValues.ErrorsAsync()).Keys);
        Assert.Equal(HttpStatusCode.BadRequest, noVersion.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noIsActive.StatusCode);
    }

    [Fact]
    public async Task An_unknown_category_is_404()
    {
        var admin = await ApiSession.AdminAsync(factory);

        Assert.Equal("There is no lookup category named 'Colour'.", await (await admin.Client.GetAsync("/api/v1/lookups/Colour")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("There is no lookup category named 'Colour'.", await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/Colour", new { values = Array.Empty<object>(), expectedVersion = 0 })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Editors_cannot_replace_lookups_and_administrators_need_the_antiforgery_token()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        var request = new { values = Array.Empty<object>(), expectedVersion = 0 };

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync("/api/v1/lookups/SystemType")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", request)).StatusCode);
        Assert.Equal(AntiforgeryFilter.Title, await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", request)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }
}
```

Create `tests/Vitals.Api.Tests/SettingsEndpointsTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class SettingsEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Readers_get_the_defaults_with_version_0()
    {
        var reader = await ApiSession.WithRoleAsync(factory.With(), Roles.Reader);

        var settings = await reader.Client.GetStringAsync("/api/v1/settings");

        Assert.Equal("""{"defaultReviewCycleDays":365,"expiryReminderWindows":[90,30,7],"version":0}""", settings);
    }

    [Fact]
    public async Task Saving_needs_the_version_that_was_read()
    {
        var admin = await ApiSession.AdminAsync(factory.With());
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings"))!;
        var request = new { defaultReviewCycleDays = 400, expiryReminderWindows = new[] { 60, 14 }, expectedVersion = read["version"]!.GetValue<long>() };

        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings", request);
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings", request);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(
            $$"""{"defaultReviewCycleDays":400,"expiryReminderWindows":[60,14],"version":{{read["version"]!.GetValue<long>() + 1}}}""",
            await saved.Content.ReadAsStringAsync());
        Assert.Equal("Someone else changed the settings. Reload them and try again.", await stale.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 0, expiryReminderWindows = new[] { 30, 30, 400 }, expectedVersion = 0 })).ErrorsAsync();

        Assert.Equal(["Use a number of days from 1 to 3650."], errors["defaultReviewCycleDays"]);
        Assert.Equal(["This window is already in the list."], errors["expiryReminderWindows[1]"]);
        Assert.Equal(["Use a number of days from 1 to 365."], errors["expiryReminderWindows[2]"]);
    }

    [Fact]
    public async Task Internal_keys_are_never_returned_or_written()
    {
        var own = factory.With();
        using (var scope = own.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.AppSettings.Add(new AppSettingEntity { Key = "Seed:ReferenceDataVersion", Value = "3" });
            await db.SaveChangesAsync();
        }

        var admin = await ApiSession.AdminAsync(own);
        var read = await admin.Client.GetStringAsync("/api/v1/settings");
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings", new JsonObject
        {
            ["defaultReviewCycleDays"] = 365,
            ["expiryReminderWindows"] = new JsonArray(90, 30, 7),
            ["expectedVersion"] = 0,
            ["Seed:ReferenceDataVersion"] = "99",
            ["seed:referenceDataVersion"] = "99",
        });

        Assert.DoesNotContain("seed", read, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.DoesNotContain("seed", await saved.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        using var check = own.Services.CreateScope();
        var stored = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AppSettings.AsNoTracking().Where(s => s.Key.StartsWith("Seed:")).ToListAsync();
        Assert.Equal("3", Assert.Single(stored).Value);
    }

    [Fact]
    public async Task A_save_without_the_version_is_a_bad_request()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Editors_cannot_change_settings_and_administrators_need_the_antiforgery_token()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        var request = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, expectedVersion = 0 };

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync("/api/v1/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync("/api/v1/settings", request)).StatusCode);
        Assert.Equal(AntiforgeryFilter.Title, await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }
}
```

`Internal_keys_are_never_returned_or_written` puts a `Seed:` row in the database first, as Phase 5's seeding will, and checks that neither the GET nor the PUT shows it and that the PUT leaves it alone.

Add the new operations to the shared tests:

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "put", "#/components/schemas/KnowledgeEntryResponse")]
```

with:

```csharp
    [InlineData("/api/v1/knowledge-entries/{id}", "put", "#/components/schemas/KnowledgeEntryResponse")]
    [InlineData("/api/v1/lookups/{category}", "get", "#/components/schemas/LookupListResponse")]
    [InlineData("/api/v1/lookups/{category}", "put", "#/components/schemas/LookupListResponse")]
    [InlineData("/api/v1/settings", "get", "#/components/schemas/SettingsResponse")]
    [InlineData("/api/v1/settings", "put", "#/components/schemas/SettingsResponse")]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("/api/v1/links/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
```

with:

```csharp
    [InlineData("/api/v1/links/{id}", "delete", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/lookups/{category}", "get", new[] { "401", "403", "404" })]
    [InlineData("/api/v1/lookups/{category}", "put", new[] { "400", "401", "403", "404", "409", "429" })]
    [InlineData("/api/v1/settings", "get", new[] { "401", "403" })]
    [InlineData("/api/v1/settings", "put", new[] { "400", "401", "403", "409", "429" })]
```

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

```csharp
    [InlineData("CreateLinkRequest", new[] { "toRecordId", "linkTypeCode" })]
```

with:

```csharp
    [InlineData("CreateLinkRequest", new[] { "toRecordId", "linkTypeCode" })]
    [InlineData("ReplaceLookupsRequest", new[] { "values", "expectedVersion" })]
    [InlineData("LookupValueRequest", new[] { "code", "label", "sortOrder", "isActive", "reviewCycleDays", "inverseLabel" })]
    [InlineData("UpdateSettingsRequest", new[] { "defaultReviewCycleDays", "expiryReminderWindows", "expectedVersion" })]
```

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "DELETE api/v1/links/{id:guid}", Policies.CanEdit },
```

with:

```csharp
        { "DELETE api/v1/links/{id:guid}", Policies.CanEdit },
        { "GET api/v1/lookups/{category}", Policies.CanRead },
        { "PUT api/v1/lookups/{category}", Policies.CanAdminister },
        { "GET api/v1/settings", Policies.CanRead },
        { "PUT api/v1/settings", Policies.CanAdminister },
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
    [InlineData("/api/v1/templates")]
```

with:

```csharp
    [InlineData("/api/v1/templates")]
    [InlineData("/api/v1/lookups/SystemType")]
    [InlineData("/api/v1/settings")]
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 30, Passed: 393, Skipped: 0, Total: 423`: the 7 lookup and 6 settings tests, the 2 new anonymous cases, the 4 new policy rows and the 11 new document rows.

- [ ] **Step 3: Add the contracts and endpoints**

Create `src/Vitals.Api/Contracts/ReferenceDataContracts.cs`:

```csharp
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Api.Contracts;

/// <param name="ReviewCycleDays">SystemClass only: days between reviews of systems of this class.</param>
/// <param name="InverseLabel">LinkType only: the label for the other end of a link ("Required by" for "Depends on").</param>
public sealed record LookupValueResponse(string Code, string Label, int SortOrder, bool IsActive, int? ReviewCycleDays, string? InverseLabel)
{
    public static LookupValueResponse From(LookupValue v) => new(v.Code, v.Label, v.SortOrder, v.IsActive, v.ReviewCycleDays, v.InverseLabel);
}

/// <summary>
/// Every value of a lookup category, active and inactive, by sort order. Forms offer only the active ones; inactive
/// codes stay valid on the records that hold them. Send <see cref="Version"/> back when replacing the category.
/// </summary>
public sealed record LookupListResponse(string Category, IReadOnlyList<LookupValueResponse> Values, long Version)
{
    public static LookupListResponse From(string category, LookupList list) =>
        new(category, list.Values.Select(LookupValueResponse.From).ToList(), list.Version);
}

/// <summary>One value of a category being replaced. Every member is sent, as read (null where it does not apply).</summary>
public sealed record LookupValueRequest
{
    public required string Code { get; init; }

    public required string Label { get; init; }

    public required int SortOrder { get; init; }

    public required bool IsActive { get; init; }

    /// <summary>SystemClass only; null elsewhere.</summary>
    public required int? ReviewCycleDays { get; init; }

    /// <summary>Required for LinkType; null elsewhere.</summary>
    public required string? InverseLabel { get; init; }

    public LookupValue ToValue() => new(Code, Label, SortOrder, IsActive, ReviewCycleDays, InverseLabel);
}

/// <summary>
/// Replaces every value of a category. Start from the list GET returns, which includes inactive values: a code left
/// out is deleted, or refused (409) while in use. Errors are keyed <c>values[i].code</c> and so on.
/// </summary>
public sealed record ReplaceLookupsRequest
{
    public required IReadOnlyList<LookupValueRequest?> Values { get; init; }

    /// <summary>The version the administrator read.</summary>
    public required long ExpectedVersion { get; init; }

    public IReadOnlyList<LookupValue?> ToValues() => Values.Select(v => v?.ToValue()).ToList();
}

/// <param name="DefaultReviewCycleDays">Days between reviews when a system's class has no cycle of its own.</param>
/// <param name="ExpiryReminderWindows">Days before an expiry date that reminders go out, longest first.</param>
/// <param name="Version">Send it back when updating.</param>
public sealed record SettingsResponse(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows, long Version)
{
    public static SettingsResponse From(SettingsSnapshot snapshot) =>
        new(snapshot.Values.DefaultReviewCycleDays, snapshot.Values.ExpiryReminderWindows, snapshot.Version);
}

/// <summary>Every setting, with the version the administrator read. Errors are keyed by these property names.</summary>
public sealed record UpdateSettingsRequest
{
    public required int DefaultReviewCycleDays { get; init; }

    public required IReadOnlyList<int> ExpiryReminderWindows { get; init; }

    public required long ExpectedVersion { get; init; }

    public AppSettingsValues ToValues() => new(DefaultReviewCycleDays, ExpiryReminderWindows);
}
```

Create `src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Api.Endpoints;

/// <summary>Lookups and app-wide settings (spec 4.5, 5). Everyone reads them; administrators replace them.</summary>
public static class ReferenceDataEndpoints
{
    public static RouteGroupBuilder MapReferenceDataEndpoints(this RouteGroupBuilder api)
    {
        var lookups = api.MapGroup("/lookups").WithTags("Lookups");

        lookups.MapGet("/{category}", async (string category, LookupService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(
                    await service.ListAsync(category, includeInactive: true, cancellationToken),
                    list => LookupListResponse.From(Canonical(category), list)))
            .Produces<LookupListResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetLookups")
            .WithSummary("Every value of a lookup category (SystemType, SystemClass, Environment, LinkType), inactive ones included, with the category's version.");

        lookups.MapPut("/{category}", async (string category, ReplaceLookupsRequest request, LookupService service, CancellationToken cancellationToken) =>
                request.Values is null
                    ? ApiResults.ValidationProblem([new FieldError("values", "Send the category's values ([] to delete them all).")])
                    : ApiResults.Ok(
                        await service.ReplaceCategoryAsync(category, request.ToValues(), request.ExpectedVersion, cancellationToken),
                        list => LookupListResponse.From(Canonical(category), list)))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<LookupListResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ReplaceLookups")
            .WithSummary("Replaces every value of a category. expectedVersion must be the version read; a code left out is deleted, unless it is in use (409: deactivate it instead).");

        var settings = api.MapGroup("/settings").WithTags("Settings");

        settings.MapGet("", async (SettingsService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(SettingsResponse.From(await service.GetAsync(cancellationToken))))
            .Produces<SettingsResponse>()
            .WithName("GetSettings")
            .WithSummary("The app-wide settings with their version. Internal keys are never returned.");

        settings.MapPut("", async (UpdateSettingsRequest request, SettingsService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpdateAsync(request.ToValues(), request.ExpectedVersion, cancellationToken), SettingsResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<SettingsResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateSettings")
            .WithSummary("Saves every setting. expectedVersion must be the version read, or the save is a 409.");

        return api;
    }

    /// <summary>The category's stored spelling (the URL may use any case). Only called once the service found the category.</summary>
    private static string Canonical(string category) =>
        LookupCategories.TryNormalize(category, out var canonical) ? canonical : category;
}
```

In `src/Vitals.Api/Program.cs`, replace:

```csharp
api.MapLinkEndpoints();
```

with:

```csharp
api.MapLinkEndpoints();
api.MapReferenceDataEndpoints();
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 423, Skipped: 0, Total: 423`.

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Contracts/ReferenceDataContracts.cs src/Vitals.Api/Endpoints/ReferenceDataEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/LookupEndpointsTests.cs tests/Vitals.Api.Tests/SettingsEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs tests/Vitals.Api.Tests/RoleTests.cs
git commit -m "feat(api): lookups and settings, replaced against the version read

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: README, a clean build and a real end-to-end run

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Document creating a system from a script**

In `README.md`, replace:

````markdown
## Configuration
````

with:

````markdown
## Create a system from a script

The lookups and templates a system needs are not seeded yet (that arrives with the sample data), so on an empty database an administrator adds them first. After signing in as above (`token` reads the antiforgery token from the cookie jar, and `jq` ships with macOS):

```bash
B=https://localhost:7180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

send -X PUT $B/lookups/SystemType -d '{"expectedVersion":0,"values":[{"code":"Vended","label":"Vended","sortOrder":10,"isActive":true,"reviewCycleDays":null,"inverseLabel":null}]}'
send -X PUT $B/lookups/SystemClass -d '{"expectedVersion":0,"values":[{"code":"A","label":"A","sortOrder":10,"isActive":true,"reviewCycleDays":90,"inverseLabel":null}]}'
TEMPLATE=$(send $B/templates -d '{"name":"Vended System","appliesTo":"system","sections":[],"fields":[]}' | jq -r .id)
send $B/systems -d "{\"name\":\"Harbor HR\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\"}"
```

A save (`PUT systems/{id}`) sends the whole record back with the `concurrencyStamp` it read. If someone else saved in between, the answer is 409 with `currentConcurrencyStamp`, and nothing is saved. The API reference (`/scalar`) lists every endpoint with its request and response.

## Configuration
````

- [ ] **Step 2: Build and test from clean**

```bash
dotnet clean Vitals.slnx
```

Run: `dotnet build Vitals.slnx`
Expected: `Build succeeded.`, `0 Warning(s)` and `0 Error(s)`

Run: `dotnet test Vitals.slnx`
Expected: `Passed: 423, Skipped: 0, Total: 423`, `Passed: 294, Skipped: 0, Total: 294` and `Passed: 423, Skipped: 0, Total: 423` for `Vitals.Core.Tests` (unchanged), `Vitals.Data.Tests` (unchanged) and `Vitals.Api.Tests` (176 at the start; 423 now).

No database files are left behind by the build or the tests:

Run: `find . -name '*.db' -not -path './.git/*' -not -path './src/Vitals.Api/App_Data/*' | wc -l | tr -d ' ' && ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected (the development database in `src/Vitals.Api/App_Data/`, ignored by git, is left out):

```
0
0
```

- [ ] **Step 3: Exercise the endpoints on the running API**

Start the API with the `http` profile on a database of its own, so the run starts empty and leaves the development database alone:

```bash
rm -f /tmp/vitals-smoke.db /tmp/vitals.jar
ConnectionStrings__Vitals="Data Source=/tmp/vitals-smoke.db" dotnet run --project src/Vitals.Api --launch-profile http > /tmp/vitals-api.log 2>&1 &
for i in $(seq 1 60); do curl -s -o /dev/null http://localhost:5180/api/v1/health && break; sleep 1; done
grep -E "Created the administrator|Now listening" /tmp/vitals-api.log
```

Expected:

```
      Created the administrator account 'admin'.
      Now listening on: http://localhost:5180
```

Sign in as `admin`, add the two lookups a system needs and a template, create a system from it, read it back, save it with its stamp, try the old stamp again, and file a knowledge entry:

```bash
B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals.jar; }
send() { curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -o /dev/null -w "antiforgery %{http_code}\n" $B/auth/antiforgery
send -o /dev/null -w "login %{http_code}\n" $B/auth/login -d '{"userName":"admin","password":"Vitals-Admin-1"}'
send -X PUT -o /dev/null -w "system types %{http_code}\n" $B/lookups/SystemType -d '{"expectedVersion":0,"values":[{"code":"Vended","label":"Vended","sortOrder":10,"isActive":true,"reviewCycleDays":null,"inverseLabel":null},{"code":"Developed","label":"Developed","sortOrder":20,"isActive":true,"reviewCycleDays":null,"inverseLabel":null}]}'
send -X PUT -o /dev/null -w "system classes %{http_code}\n" $B/lookups/SystemClass -d '{"expectedVersion":0,"values":[{"code":"A","label":"A","sortOrder":10,"isActive":true,"reviewCycleDays":90,"inverseLabel":null}]}'
TEMPLATE=$(send $B/templates -d '{"name":"Vended System","appliesTo":"system","sections":[{"key":"vendor","title":"Vendor","order":40}],"fields":[{"key":"vendorName","section":"vendor","label":"Vendor name","type":"text","required":true,"order":10}]}')
echo "template: $(echo "$TEMPLATE" | jq -c '{name, appliesTo, currentVersion}')"
SYSTEM=$(send $B/systems -d "{\"name\":\"Harbor HR\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$(echo "$TEMPLATE" | jq -r .id)\"}")
ID=$(echo "$SYSTEM" | jq -r .id)
echo "created: $(echo "$SYSTEM" | jq -c '{name, kind, templateVersion, missingRequired}')"
READ=$(curl -s -b /tmp/vitals.jar $B/systems/$ID)
echo "read: $(echo "$READ" | jq -c '{name, sections: [.layout[].key]}')"
UPDATE=$(echo "$READ" | jq -c '{name, shortDescription, aliases, typeCode, classCode, ownerName, ownerEmail, values: (.values + {vendorName: "Northwind Payroll"}), extraSections, extraFields, concurrencyStamp}')
SAVED=$(send -X PUT $B/systems/$ID -d "$UPDATE")
echo "saved: $(echo "$SAVED" | jq -c --arg old "$(echo "$READ" | jq -r .concurrencyStamp)" '{vendorName: .values.vendorName, missingRequired, newStamp: (.concurrencyStamp != $old)}')"
send -X PUT -o /tmp/vitals-stale.json -w "stale save %{http_code} " $B/systems/$ID -d "$UPDATE"
jq -c --arg saved "$(echo "$SAVED" | jq -r .concurrencyStamp)" '{title, currentIsTheSavedStamp: (.currentConcurrencyStamp == $saved)}' /tmp/vitals-stale.json
ENTRY=$(send $B/records/$ID/knowledge-entries -d '{"title":"Payroll export fails","solution":"<p>Restart the export.</p>","tags":["payroll"]}')
echo "knowledge entry: $(echo "$ENTRY" | jq -c '{displayNumber, title, recordName}')"
echo "read again: $(curl -s -b /tmp/vitals.jar $B/systems/$ID | jq -c '{knowledgeEntryCount, missingRequired}')"
```

Expected:

```
antiforgery 204
login 200
system types 200
system classes 200
template: {"name":"Vended System","appliesTo":"system","currentVersion":1}
created: {"name":"Harbor HR","kind":"system","templateVersion":1,"missingRequired":["vendorName"]}
read: {"name":"Harbor HR","sections":["overview","environments","supportContacts","vendor"]}
saved: {"vendorName":"Northwind Payroll","missingRequired":[],"newStamp":true}
stale save 409 {"title":"Someone else changed this record. Reload it and make your changes again.","currentIsTheSavedStamp":true}
knowledge entry: {"displayNumber":"KB-0001","title":"Payroll export fails","recordName":"Harbor HR"}
read again: {"knowledgeEntryCount":1,"missingRequired":[]}
```

Stop the API and remove the run's files:

```bash
kill %1 2>/dev/null || pkill -f "src/Vitals.Api"
rm -f /tmp/vitals-smoke.db /tmp/vitals.jar /tmp/vitals-stale.json /tmp/vitals-api.log
```

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: README shows how to create a system from a script

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 3b exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 423 Core, 294 Data and 423 Api tests.
- No schema change: no new migration, and `Initial`, `ArchiveBatch` and `Identity` are untouched.
- **Endpoints** (all under `/api/v1`, all inside the group, reads `CanRead`, record writes `CanEdit`, template, lookup and settings writes `CanAdminister`):
  - systems: `GET systems` (paged; `type`, `class`, `owner`, `template`, `archived`), `GET/PUT/DELETE systems/{id}`, `POST systems`
  - components: `GET/POST systems/{systemId}/components`, `GET/PUT/DELETE components/{id}`, `POST components/{id}/move`
  - `POST records/{id}/restore`, `POST records/{id}/upgrade-template`
  - templates: `GET templates`, `GET templates/{id}`, `GET templates/{id}/versions/{version}`, `POST templates`, `PUT templates/{id}`, `DELETE templates/{id}`
  - `GET/POST records/{recordId}/knowledge-entries`, `GET/PUT/DELETE knowledge-entries/{id}`
  - `GET/POST records/{recordId}/reviews`, `GET/POST records/{recordId}/links`, `DELETE links/{id}`
  - `GET/PUT lookups/{category}`, `GET/PUT settings`
  - `GET field-types` unchanged
- **Contracts:** explicit request and response records in `src/Vitals.Api/Contracts/`; flat record and template contracts whose property paths are the services' error paths; every PUT member required except `placement`; stamps and `expectedVersion` always required; on a save, a `null` content part is a 400 at its name; a key repeated inside `values` or `settings` is a 400 at its part, never a 500 or a stored duplicate.
- **Behaviour pinned by tests**, per resource: the happy path; validation errors at their documented paths; 404; 409 with the service's message as the title and `currentConcurrencyStamp` for stale stamps; readers cannot write and editors cannot administer; writes need the antiforgery token.
- **OpenAPI:** every new operation declares its success type and status and the problems it can answer; integers are plain integers in queries and bodies; enums are camelCase string unions; the component tree refers to itself.
- A real `dotnet run` signs in `admin`, adds two lookups and a template, creates a system, reads it, saves it with its stamp (and gets a 409 with the old one), and files a knowledge entry (Task 10).
- [ ] **Still open from Phase 3a:** the first run on a Windows development machine against a real SQL Server (`dotnet tool run dotnet-ef database update …`, then a sign-in), as described in the Phase 3a exit criteria.

## Next: Phase 4 (secrets, attachments, audit)

Phase 4 should know the following.

**Patterns to reuse:**
- A new area is a `Map…Endpoints` file plus a `Contracts/<Area>Contracts.cs`, mapped in `Program.cs` on the `/api/v1` group. Add its rows to `EndpointProtectionTests.ExpectedPolicies` (the test that every protected endpoint is listed fails until you do) and to the `BuildTimeDocumentTests` theories.
- Map service results with `ApiResults.Ok(result, Response.From)`, `ApiResults.Created(result, Response.From, r => location)` and `ApiResults.NoContent(result)`.
- Record tests: `await factory.ReferenceDataAsync()` gives the lookups and two templates (`SeededTemplates.System`, `.Component`); `session.CreateSystemAsync(templateId)`, `RecordApi.UpdateOf(record)` (the write model from a read model) and `response.ErrorsAsync()` / `ProblemTitleAsync(status)` read responses.

**Secrets:**
- `PUT/DELETE records/{id}/secrets/{fieldKey}/{valueId}` and `POST …/reveal` go in their own endpoint file. Policies: `CanEdit` for all three (Editors and Administrators reveal; Readers cannot).
- The read model gains `hasStoredValue` on secret values. Add it where `RecordResponse.From` maps `values` (or in `RecordService`'s read model), never in a document that is saved, and keep ignoring a client's `hasStoredValue` on save (the services already do).
- The secret key is resolved at startup before migrations, inside the `BuildTimeDocument` guard (3a).
- The secret endpoints refuse archived records (409) and touch neither `Records.UpdatedAt`, `ArchiveBatchId` nor the stamp.
- Re-key `SecretValues` at the marked hook in `RecordService.UpgradeTemplateAsync`; delete the rows of secrets that disappear from a document in `StoreDocumentAsync`.

**Attachments:**
- `POST records/{id}/attachments` (multipart) needs its own body limit (`Storage:MaxAttachmentBytes`, 25 MB) above the 4 MB API default. Upload and `DELETE attachments/{id}` refuse archived records, and neither touches `Records.UpdatedAt` or `ArchiveBatchId` (2b).
- `GET attachments/{id}` sends `X-Content-Type-Options: nosniff` and `Content-Disposition: attachment` (images inline).

**Audit:**
- Explicit events (`Review`, `Archive`, `Restore`, `UpgradeTemplate`, `Reveal`) are written by the services; the endpoints of this phase need no change for them.
- Audit `Create`/`Update` of users and role assignments (3a), lookups and settings (versions are already in `Counters`), and template versions.
- `GET records/{id}/audit` is `CanRead`; `GET audit` is `CanAdminister`.
- `AuditEvents.EntityId` is a sized string, not a Guid: `AppSettings` has a string key and `TemplateVersions` a composite one (Phase 2a).

**Deployment (before the first server install; 2a, 3a):**
- Persist the data protection keys (`AddDataProtection().PersistKeysTo…`), so sign-in cookies and antiforgery tokens survive a restart.
- Handle forwarded headers behind a reverse proxy, restricted to `KnownProxies`/`KnownNetworks` (the rate limiter and HTTPS redirection need the client's address and scheme).
- Security headers such as `X-Content-Type-Options: nosniff` once Phase 5 serves the SPA.
- SQL Server 2016 or later is required (index keys up to 1,700 bytes).

**Left open by this phase (decide when the client needs it):**
- Templates cannot be renamed, their description cannot change, and an archived template cannot be brought back: `PUT templates/{id}` saves a new definition only, because `TemplateService` has none of these. Add them (with the name rule) when the template editor arrives.
- A missing required member is the framework's 400 without `errors`. If the client wants it keyed by path, add a JSON-exception handler that maps the member name.
- Numbers sent as strings (`"sortOrder": "5"`) are still read, although the document now says integer (Decision 15).
- A misspelled optional member is ignored (Decision 14).
- `GET systems` filters and sorts in memory, which suits a few hundred systems (Phase 2b).

**Phase 5 (seeding and the Angular scaffold; 2a, 2b, 3a):**
- Reference-data and sample-data seeding go in `StartupWork.InitializeVitalsAsync`, after migrations and the roles. Skip the SpaProxy start under `BuildTimeDocument.IsGenerating` too.
- Seed sample records through `RecordService`, acting as `SystemUser`, so projections, lookup spelling and review dates are right.
- Insert the sample knowledge entries (fixed numbers, dates and authors) directly, then set the `KnowledgeEntry` counter to the highest seeded number.
- Insert backdated sample reviews directly, set the record's `LastReviewedAt` and `LastReviewedBy` to the newest one, then call `ReviewScheduleService.RecomputeSystemAsync`.
- The inverse label for "Depends on" is "Required by".
- The seeded lookups make the tests' `ReferenceData` helper unnecessary for the app, but keep it in the tests, so they never depend on seed content.
- The Angular client calls `GET auth/antiforgery` at startup and after sign-in and sign-out, and its `openapi-typescript` script reads `artifacts/openapi/Vitals.Api.json`: integers are plain `number`, enums are string unions, and `RecordResponse` is all a record page needs.

**Sub-project 5 (dashboard and reminders):** the nightly job also runs `ReviewScheduleService.RecomputeAllAsync` as a backstop, and the "incomplete" list flags systems without an owner (reminders go to `OwnerEmail`).

**Sub-project 6 (SSO):** `Auth:Mode` `Sso` and `Hybrid` replace the startup error; SSO users become `VitalsUser` rows (with logins in `AspNetUserLogins`) mapped to the same roles through a configured group-to-role table.

## Status at merge (recorded after execution)

- **Final counts:** Core 423, Data 299, Api 437 or more, with 0 warnings. Data changed in this phase: the clean-up added version-conflict and sort-order tests.
- **Changes after review:**
  - `OperationResult.CurrentVersion` and the 409 `currentVersion` for stale template, lookup and settings saves. This supersedes the part of Decision 11 that said those 409s carry nothing.
  - Negative component sort orders are refused. No integer schema has a pattern.
  - `LookupList.Category`, plus wording fixes.
  - Test gaps filled.
  - OpenAPI: open `JsonObject`, a `ConflictProblem` schema, string enums, and `FieldDefinitionResponse`/`SectionDefinitionResponse` so always-sent members are required in responses without changing what requests must send.
  - Antiforgery moved ahead of body binding. `ReplaceLookupsRequest.Problems()`.

### Notes for Phase 4 and Phase 5
- **Generating the client (Phase 5):** run `openapi-typescript` against `artifacts/openapi/Vitals.Api.json`. Check that `values` and `settings` come out as open objects and that 409s expose `currentConcurrencyStamp` and `currentVersion`.
- **Telling 409s apart:** reload when `currentConcurrencyStamp` or `currentVersion` is present. Otherwise show the message and keep the user's edits.
- **Endpoint protection (Phase 4):** keep the `EndpointProtectionTests` policy table current. It fails for any unlisted endpoint.
