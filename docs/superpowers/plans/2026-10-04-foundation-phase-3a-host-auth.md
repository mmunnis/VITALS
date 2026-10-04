# VITALS Foundation, Phase 3a: API host wiring, local sign-in, roles, antiforgery, users and preferences. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn `src/Vitals.Api` from a two-endpoint scaffold into the real host that Phase 3b hangs the record, template, knowledge, review, link, lookup and settings endpoints on:
- the database wired in (`Database:Provider`, `ConnectionStrings:Vitals`), migrated at startup, and a per-host in-memory SQLite database for the `Testing` environment
- ASP.NET Core Identity in `VitalsDbContext` (a new `Identity` migration for both providers, with `UserPreferences`)
- cookie sign-in with lockout, the three roles and their policies, antiforgery on every unsafe request (sign-in included) and the signed-in `ICurrentUser`
- `auth/antiforgery`, `auth/login`, `auth/logout`, `me`, `me/preferences` and the administrators' `users` endpoints
- the admin account seeded from `Seed:AdminPassword` (moved forward from Phase 5, because this phase needs someone to sign in)
- the plumbing 3b reuses: `OperationResult` → HTTP mapping, string enums in API JSON, a request body limit, a rate limit on unsafe requests, the API reference gated to administrators outside Development, and the OpenAPI document written at build time

**Architecture:**
- **Shape.** `Program.cs` stays short and calls extension methods grouped by folder: `Hosting` (database, startup work, build-time document), `Auth` (Identity, cookies, roles, antiforgery, seeding, current user), `Http` (result mapping, limits, API reference), `Endpoints` (one `Map…Endpoints` per area) and `Users` (user administration). DTOs stay in `Contracts.cs`.
- **Identity in the one context.** `VitalsDbContext` becomes an `IdentityDbContext<VitalsUser, IdentityRole<Guid>, Guid>`. Its key lengths are fixed in the model itself, so `dotnet ef`, the migration tests and the running app all build the same model. A model-wide convention stores every `DateTimeOffset` as a UTC `DateTime` (Identity's `LockoutEnd`), so the "no `DateTimeOffset` columns" rule needs no exception.
- **Every request re-checks the user.** The sign-in cookie is validated against the database on every request, so deactivating a user, resetting a password or changing roles takes effect on that user's next request.
- **Antiforgery for a JSON API.** An endpoint filter on the `/api/v1` group validates `X-XSRF-TOKEN` on every unsafe method, `auth/login` included. Login and logout responses reissue the `XSRF-TOKEN` cookie for the new identity.
- **Testing database.** In the `Testing` environment each host gets a named shared-cache in-memory SQLite database (`Data Source=vitals-test-{guid};Mode=Memory;Cache=Shared`). One connection is kept open for the host's lifetime, and every `DbContext` opens its own, so concurrent test requests are safe.

**Tech Stack:**
- .NET 10 (SDK 10.0.401 at `~/.dotnet`), ASP.NET Core minimal APIs
- EF Core 10.0.12 (SQLite and SQL Server), `dotnet-ef` 10.0.12 as the local tool
- New: `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.12 (in `Vitals.Data`)
- New: `Microsoft.Extensions.ApiDescription.Server` 10.0.12 (in `Vitals.Api`, build only)
- Rate limiting, antiforgery, cookies and data protection come with the ASP.NET Core shared framework; no packages
- xUnit 2.9.3, `Microsoft.AspNetCore.Mvc.Testing` 10.0.12

**Spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`, sections 3, 4.5, 5, 6, 7, 10 and 11. **Design log:** `docs/design-log.md`. **Previous plans:** `docs/superpowers/plans/2026-10-03-foundation-phase-2a-schema.md` ("Notes for Phase 3", "More notes for Phase 3") and `docs/superpowers/plans/2026-10-03-foundation-phase-2b-services.md` ("Next: Phase 3", "Corrections to the Phase 3 notes"). They are binding; they are mapped to tasks below.

**Out of scope (Phase 3b and later):**
- Phase 3b: the systems, components, records, templates, knowledge-entry, review, link, lookup and settings endpoints
- Phase 4: secrets, attachments, audit events (including audit of users and role assignments)
- Phase 5: reference and sample data seeding, the SpaProxy one-command start, the Angular client
- Sub-project 6: single sign-on (`Auth:Mode` Sso and Hybrid)

---

## Phase 2 notes handled here

| Note | Where |
|---|---|
| The API references `Vitals.Data.Sqlite` and `Vitals.Data.SqlServer` (EF loads the migrations assembly by name) | Task 4 |
| Testing database: a named shared-cache in-memory SQLite database with one connection kept open; each context opens its own connection | Task 4 (the connection-string route of the 2a correction, so no `AddVitalsData(IConfiguration, DbConnection)` overload: Decision 1) |
| `VitalsDbContext` derives from `IdentityDbContext<…, Guid>` and calls `base.OnModelCreating` first; Identity tables in a new migration for each provider | Task 2 |
| `options.Stores.MaxLengthForKeys = 128`, and the key-size test stays strict | Tasks 2 and 6 (Decision 9) |
| Decide `LockoutEnd` and log it | Task 2 (Decision 11: converted, not an exception) |
| Register the HTTP `ICurrentUser` before `AddVitalsData` | Task 6 |
| Keep `Vitals.Data.Reviews` warnings in the host's logging | Task 4 (Decision 6) |
| `EnableRetryOnFailure` and the knowledge-entry transaction | Decision 5 (not turned on) |
| Request size limit (rich text is capped at 200,000 characters) and rate limiting on saves | Task 11 |
| `VitalsJson.Options` needs a string-enum converter for read models | Tasks 1 and 5 |
| `OperationResult` → 200/201, 400 keyed by path, 404, 409 with the service's `Message` as the title, and the current stamp on a stale save | Task 5 (Decision 31) |
| DTOs make their fields required, so a missing field is a 400 and never a default value | Tasks 7 and 9 (Decision 38); 3b applies it to `concurrencyStamp` and `document` |
| First SQL Server run on a Windows machine | Exit criteria (checklist item, now including `Identity`) |
| Recompute after a committed save | Nothing to do (already inside the services) |

## Decisions this plan makes (not settled by the spec or the design log)

Log these in `docs/design-log.md` when the phase is merged.

**Host and database**
1. No `AddVitalsData(IConfiguration, DbConnection)` overload. The Testing environment uses the ordinary connection string. When the `Testing` environment has no `ConnectionStrings:Vitals`, the host generates `Data Source=vitals-test-{guid};Mode=Memory;Cache=Shared` for itself. A singleton `SqliteKeepAlive` holds one connection to it for the host's lifetime and clears the connection pool when disposed. Every `DbContext` opens its own connection, so concurrent requests never share one.
2. A relative SQLite `Data Source` is resolved against the content root (the API project folder under `dotnet run`), and its folder is created at startup. Development uses `App_Data/vitals.dev.db`, so `src/Vitals.Api/App_Data/` is ignored by git.
3. Startup order for now: keep-alive connection, database folder, migrations, roles, admin account. The roles are ensured by name on every start, because they are constants in code, not editable reference data. Phase 4 puts the secret key before migrations and Phase 5 puts reference and sample data after them, as spec 3 orders.
4. Production has no default connection string. A missing one stops startup with the existing message ("The connection string 'ConnectionStrings:Vitals' is not set.").
5. `EnableRetryOnFailure` stays off. The Phase 2b caveat (the knowledge-entry transaction must then run inside the execution strategy) still applies to whoever turns it on.
6. Logging keeps the default `Information` level, so the review recompute's warnings (`Vitals.Data.Reviews`) are kept. Development lowers EF's SQL command log to `Warning`.

**Identity**
7. `VitalsUser : IdentityUser<Guid>` lives in `Vitals.Data.Entities`, because the context maps it. It adds `DisplayName` (required, at most 200 characters, the `UserStamp` length) and `IsActive`. Its id is a version 7 Guid set in the constructor; the seeder sets role ids the same way. Identity's own value-generation configuration is left alone.
8. Identity's tables keep their default names (`AspNet…`) and Identity's own cascading deletes between them. This is the one exception to "every foreign key is Restrict": users are never deleted (only deactivated), and changing Identity's schema invites trouble with every Identity upgrade. `UserPreferences.UserId` → `AspNetUsers` is Restrict.
9. Key lengths: `options.Stores.MaxLengthForKeys = 128` is set, and the configurations also give `AspNetUserLogins` and `AspNetUserTokens` key columns `HasMaxLength(128)`. Identity reads the store option only from the running app's service provider, so without the explicit lengths `dotnet ef` and the migration tests would build a different model from the app's. `AuthSetupTests.The_apps_model_matches_the_migrations` checks the app's own model.
10. Identity schema version 1 (Identity's default, so no passkeys table), the same at design time and at runtime.
11. **`LockoutEnd` is converted, not accepted as an exception.** A model-wide convention stores every `DateTimeOffset` as a UTC `DateTime` (`UtcDateTimeOffsetConverter`) and reads it back with offset zero. The "no `DateTimeOffset` columns" rule (spec 3) therefore holds without exceptions, and lockouts can be compared in a SQLite query (an administrator's "locked users" view, for example).
12. Passwords follow Identity's default rules. Lockout: 5 failed attempts lock the account for 15 minutes, for new users as well. Email addresses are not collected.
13. Sign-in cookie `VITALS.Auth`: HttpOnly, SameSite=Lax, Secure everywhere except Development (`SameAsRequest`, so the `http` launch profile works), 8 hours sliding. It is not persistent: closing the browser signs the user out. The tests use `https://localhost`, so the Testing environment keeps the Secure flag.
14. The cookie is validated against the database on every request (`SecurityStampValidatorOptions.ValidationInterval = 0`), and `VitalsSignInManager` refuses users who are no longer active there. Deactivation and role changes therefore apply on the user's next request. Deactivation and password reset also renew the security stamp. The cost is one user lookup per request and a renewed cookie on each response, which is negligible at this scale. Because of that renewal, signing out renews the security stamp too, which ends every session of that user: otherwise a request still in flight when the user signs out could hand the browser a valid cookie again.
15. Identity's full set of cookie schemes is registered (`AddIdentityCookies`), because Identity also signs out of its two-factor scheme whenever it rejects a cookie.
16. `Auth:Mode`: `Local`, `Sso` or `Hybrid`, names ignore case, missing means `Local`. `Sso` and `Hybrid` stop startup with "Auth:Mode is Sso, but single sign-on is not available yet (it arrives with sub-project 6). Set Auth:Mode to Local." Any other value stops startup too.
17. Every refused sign-in is a 401 ProblemDetails, with one of three titles: incorrect (unknown user name or wrong password), locked out, or deactivated. The account's state is checked only after the password, so "deactivated" is only said to someone who gave the right password, and wrong guesses against a deactivated account count towards its lockout like any other. Accepted: the response time can still show whether a user name exists.
18. A user holds one or more roles, and the policies encode the hierarchy (`CanRead` accepts any of the three, `CanEdit` Editor or Administrator, `CanAdminister` Administrator). `GET me` returns the effective roles (an Administrator gets Reader, Editor and Administrator), so the client can check `roles.includes('Editor')`. User administration shows the assigned roles. Creating or updating a user needs at least one role. A user with no role (only possible by editing the database) can sign in but gets 403 everywhere, logout included.
19. Every `/api/v1` endpoint needs at least `CanRead`, except `health`, `auth/antiforgery` and `auth/login`. That includes `logout`, `me` and `me/preferences`, which spec 5 lists as "any signed-in".
20. Antiforgery: the request token travels in the `XSRF-TOKEN` cookie (readable by scripts, SameSite=Strict), the cookie token in `VITALS.Antiforgery` (HttpOnly, SameSite=Strict), and requests send the header `X-XSRF-TOKEN`. An endpoint filter on the `/api/v1` group validates every method except GET, HEAD, OPTIONS and TRACE (ASP.NET's own antiforgery middleware only checks form posts). A failure is a 400 ProblemDetails titled "The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again." Login and logout responses reissue `XSRF-TOKEN` for the new identity, and the client may fetch it again as spec 5 says.
21. `GET auth/antiforgery` answers 204 No Content.
22. `HttpCurrentUser` (a singleton over `IHttpContextAccessor`) reads the user id from the `NameIdentifier` claim and the display name from a `vitals:display_name` claim that `VitalsClaimsPrincipalFactory` adds. Outside a request, or for an anonymous one, it is `SystemUser` ("System").
23. Data protection keys are ephemeral in the Testing environment, so tests never write keys to the developer's profile. Where Production keeps its keys is a deployment decision (see "Next").

**Preferences**
24. `UserPreferences(UserId, Json)`, with `UserPreferencesService` in `Vitals.Data.Users`. A PUT replaces the whole object, and the last write wins (preferences carry no stamp). Two first saves at the same moment insert once; the loser updates the winner's row.
    - `theme` must be exactly `system`, `light` or `dark` (case-sensitive), error path `theme`.
    - `pageSizes` must be an object of whole numbers from 1 to 200, error path `pageSizes.<list>` (or `pageSizes` when it is not an object).
    - Every other key is kept as sent. The whole object is limited to 16,000 characters of JSON (error path `preferences`).
    - GET fills in the defaults (`"theme": "system"`, `"pageSizes": {}`) and drops stored values that break the rules, so a hand-edited row never breaks the client.

**Users**
25. User administration (`UserAdministration`) lives in the API project, not in `Vitals.Data`: it is Identity plumbing over `UserManager`. It still returns `OperationResult<T>`, so the same mapper applies.
26. The endpoints add `GET users/{id}`, which spec 5 does not list, so a 201's `Location` points at something real.
27. Rules:
    - User name: required, trimmed, at most 256 characters, Identity's allowed characters, unique ignoring case (409 "A user named X already exists."). A create that loses a race on the unique index gets the same 409, recognised by reading the name again, never by provider error codes (the `Versions.SaveAsync` pattern).
    - Display name: required, trimmed, at most 200 characters.
    - Roles: at least one, each one of the three (error at `roles[i]`), stored in the role's own spelling.
    - Password errors are Identity's own sentences, at `password` (create) or `newPassword` (reset).
    - The list is ordered by display name, then user name, ignoring case, in memory. `page` is 1 or more and `pageSize` 1 to 200 (default 25).
28. A PUT that would leave no active Administrator (demoting or deactivating the last one, yourself included) is 409 "VITALS needs at least one active administrator. Make another user an administrator first." User updates run one at a time: each first writes the Administrator role row (a new concurrency stamp, with `ExecuteUpdate`), so a second update waits for the first to commit and then sees its result. SQLite already lets one writer through at a time; the write makes SQL Server, at its default READ COMMITTED isolation, behave the same. Two administrators demoting each other at the same moment therefore leave one.
29. Password reset uses Identity's reset token (`AddDefaultTokenProviders`), which renews the security stamp and so signs the user out everywhere. It also clears a lockout, checking each step's result. It returns 204.
30. Users are never deleted, only deactivated. There is no `DELETE users/{id}`.

**Plumbing for Phase 3b**
31. `ApiResults` maps `OperationResult<T>`:
    - Ok: 200 with the value, or `Created` (201 with `Location`), or `NoContent` (204).
    - Invalid: 400 `ValidationProblemDetails`, `errors` keyed by each `FieldError.Path` in the service's order; the title is the result's `Message` when it has one.
    - NotFound: 404 ProblemDetails titled with `Message`.
    - Conflict: 409 ProblemDetails titled with `Message`, plus the extension `currentConcurrencyStamp` when `CurrentStamp` is set. The name matches the `concurrencyStamp` field the client sends.
32. API JSON keeps ASP.NET's web defaults (camelCase, nulls written) and adds `VitalsJson.CreateEnumConverter()`: enums as camelCase strings, numbers refused. `VitalsJson.Options` gets the same converter. Stored documents contain no enums, so nothing already stored changes.
33. Request body limit `Api:Limits:MaxRequestBodyBytes`, default 4 MB rather than 1 MB: one rich-text field may hold 200,000 characters (up to about 600 KB as UTF-8 JSON), and a record can have several. It is checked against `Content-Length` before anything runs (413 ProblemDetails) and also set on the server's body-size feature for bodies sent without a length. It applies under `/api/v1` only; Phase 4's attachment upload sets its own.
34. Rate limit: a fixed window of `Api:Limits:UnsafeRequestsPerWindow` (120) per `Api:Limits:WindowSeconds` (60), counted per signed-in user, otherwise per remote address, for POST, PUT, PATCH and DELETE under `/api/v1` only. Refusals are 429 ProblemDetails with `Retry-After`. Sign-in attempts count per address, on top of the lockout. Forwarded headers are not handled yet (see "Next").
35. The limits are validated at startup (each at least 1, the body limit at least 1,024 bytes).
36. API reference: `Api:PublishReference` is `Everyone`, `Administrators` or `Nobody`. `appsettings.json` says `Administrators` and `appsettings.Development.json` says `Everyone`. Anyone not allowed gets a 404, as if the reference did not exist. `Nobody` does not map it at all.
37. The OpenAPI document is written at build time to `artifacts/openapi/Vitals.Api.json` (`artifacts/` is already ignored by git). Startup work is skipped when the entry assembly is `GetDocument.Insider`.

**Code and tests**
38. Request DTOs are records with `required` init properties, so a body that leaves one out is a 400 instead of a default value.
39. Tests: `VitalsApiFactory` runs the API in the Testing environment; `factory.With(settings)` gives a fresh host (and so a fresh database) with extra settings; `ApiSession` is a browser-like client on `https://localhost` that keeps cookies and sends `X-XSRF-TOKEN` like Angular does.

**Accepted races and limits** (add to the design log's list)
40. Preferences are last-write-wins (Decision 24).
41. Sign-in timing can reveal whether a user name exists (Decision 17).

## Conventions for every task

- Run all commands from the repo root `/Users/blackmetallic/Development/VITALS`, on branch `feature/foundation-phase-3`.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`. The command blocks below assume it.
- `TreatWarningsAsErrors` is on. A warning fails the build, so fix it; never suppress it.
- Commit with `git add` and explicit file paths. Never use `git add -A` or `git add .`.
- Commit messages end with the trailer line `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`.
- Run `dotnet-ef` as the local tool: `dotnet tool run dotnet-ef …` (after `dotnet tool restore`). Never edit or regenerate `Initial` or `ArchiveBatch`.
- Namespaces:
  - `Vitals.Data.Users`: `UserPreferencesService`
  - `Vitals.Api.Hosting`, `Vitals.Api.Auth`, `Vitals.Api.Http`, `Vitals.Api.Endpoints`, `Vitals.Api.Users`; DTOs stay in `Vitals.Api.Contracts`
  - Tests: `Vitals.Api.Tests` (support classes in `Vitals.Api.Tests.Support`) and `Vitals.Data.Tests.Users`
- API tests use `VitalsApiFactory` as a class fixture. A test that needs other settings, or a database nobody else touches, uses `factory.With(...)`. Tests that share a factory create users with unique names (`FactoryExtensions.NewUserName`).
- Expected test counts per project. At the start: `Vitals.Core.Tests` 420, `Vitals.Data.Tests` 262, `Vitals.Api.Tests` 10.

## File map (created or changed in this phase)

```
.gitignore                                                  + src/Vitals.Api/App_Data/
Directory.Packages.props                                    + Identity.EntityFrameworkCore, ApiDescription.Server
README.md                                                   run, sign-in, configuration, API reference
src/Vitals.Core/VitalsJson.cs                               + CreateEnumConverter, enums as camelCase strings
src/Vitals.Data/Vitals.Data.csproj                          + Microsoft.AspNetCore.Identity.EntityFrameworkCore
src/Vitals.Data/VitalsDbContext.cs                          IdentityDbContext, UserPreferences, DateTimeOffset convention
src/Vitals.Data/Entities/ColumnLengths.cs                   + IdentityKey
src/Vitals.Data/Entities/UserEntities.cs                    VitalsUser, UserPreferencesEntity
src/Vitals.Data/Configurations/UserConfigurations.cs        user, Identity key lengths, UserPreferences
src/Vitals.Data/Conversions/UtcDateTimeOffsetConverter.cs   DateTimeOffset stored as UTC DateTime
src/Vitals.Data/Users/UserPreferencesService.cs             preferences: defaults, validation, unknown keys kept
src/Vitals.Data/ServiceCollectionExtensions.cs              + UserPreferencesService
src/Vitals.Data.Sqlite/Migrations/<timestamp>_Identity.cs, .Designer.cs, VitalsDbContextModelSnapshot.cs      (generated)
src/Vitals.Data.SqlServer/Migrations/<timestamp>_Identity.cs, .Designer.cs, VitalsDbContextModelSnapshot.cs   (generated)
src/Vitals.Api/Vitals.Api.csproj                            + Data and both migrations projects, ApiDescription.Server
src/Vitals.Api/appsettings.json, appsettings.Development.json
src/Vitals.Api/Program.cs                                   composition only
src/Vitals.Api/Contracts.cs                                 + LoginRequest, MeResponse, user DTOs
src/Vitals.Api/Hosting/DatabaseSetup.cs                     AddVitalsDatabase, SqliteKeepAlive
src/Vitals.Api/Hosting/StartupWork.cs                       keep-alive, folder, migrations, roles, admin
src/Vitals.Api/Hosting/BuildTimeDocument.cs                 GetDocument.Insider check
src/Vitals.Api/Auth/AuthSetup.cs                            Auth:Mode, Identity, cookies, policies, antiforgery
src/Vitals.Api/Auth/Roles.cs                                Roles, Policies
src/Vitals.Api/Auth/HttpCurrentUser.cs                      VitalsClaims, HttpCurrentUser
src/Vitals.Api/Auth/VitalsSignInManager.cs                  VitalsSignInManager, VitalsClaimsPrincipalFactory
src/Vitals.Api/Auth/Antiforgery.cs                          AntiforgeryTokens, AntiforgeryFilter
src/Vitals.Api/Auth/IdentitySeeding.cs                      roles and the admin account
src/Vitals.Api/Http/ApiResults.cs                           OperationResult → IResult
src/Vitals.Api/Http/RequestLimits.cs                        ApiLimitsOptions, body limit, rate limit
src/Vitals.Api/Http/ApiReference.cs                         Api:PublishReference
src/Vitals.Api/Endpoints/SystemEndpoints.cs                 health, field types
src/Vitals.Api/Endpoints/AuthEndpoints.cs                   antiforgery, login, logout, me, preferences
src/Vitals.Api/Endpoints/UserEndpoints.cs                   users
src/Vitals.Api/Users/UserAdministration.cs                  list, get, create, update, reset password
tests/Vitals.Core.Tests/VitalsJsonTests.cs
tests/Vitals.Data.Tests/Migrations/MigrationTests.cs        expects Identity and its tables
tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs   + UserPreferencesService
tests/Vitals.Data.Tests/Users/IdentityModelTests.cs, UserPreferencesServiceTests.cs
tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs, ApiSession.cs
tests/Vitals.Api.Tests/FoundationEndpointsTests.cs, ProductionBehaviourTests.cs   (rewritten)
tests/Vitals.Api.Tests/{HostDatabase,ApiJson,ProblemMapping,AuthSetup,AdminSeed,Auth,Role,Preferences,UserAdministration,ApiReference,RequestLimit,BuildTimeDocument}Tests.cs
```

---

### Task 1: Core: enums are camelCase strings in VITALS JSON

The Phase 1 notes ask for a string-enum converter for read models. Phase 3b's read models carry enums (`kind`, `source`, `termKind`), and the API must write them as strings, not numbers. One converter factory in Core serves both the stored documents (`VitalsJson.Options`) and the API (Task 5). No stored document contains an enum today, so nothing already stored changes.

**Files:**
- Modify: `src/Vitals.Core/VitalsJson.cs`
- Test: `tests/Vitals.Core.Tests/VitalsJsonTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/VitalsJsonTests.cs`:

```csharp
using System.Text.Json;
using Vitals.Core.Fields;

namespace Vitals.Core.Tests;

public class VitalsJsonTests
{
    [Fact]
    public void Enums_are_written_and_read_as_camel_case_strings()
    {
        Assert.Equal("\"certificate\"", JsonSerializer.Serialize(WatchKind.Certificate, VitalsJson.Options));
        Assert.Equal("\"externalId\"", JsonSerializer.Serialize(IndexTermKind.ExternalId, VitalsJson.Options));
        Assert.Equal(IndexTermKind.ExternalId, JsonSerializer.Deserialize<IndexTermKind>("\"externalId\"", VitalsJson.Options));
    }

    [Fact]
    public void Enum_numbers_are_rejected()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WatchKind>("1", VitalsJson.Options));
    }

    [Fact]
    public void Each_call_gives_a_new_converter_with_the_same_rules()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { VitalsJson.CreateEnumConverter() } };

        Assert.NotSame(VitalsJson.CreateEnumConverter(), VitalsJson.CreateEnumConverter());
        Assert.Equal("\"date\"", JsonSerializer.Serialize(WatchKind.Date, options));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Core.Tests --filter "FullyQualifiedName~VitalsJsonTests"`
Expected: `error CS0117: 'VitalsJson' does not contain a definition for 'CreateEnumConverter'` (the build fails).

- [ ] **Step 3: Add the converter**

Replace `src/Vitals.Core/VitalsJson.cs` with:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitals.Core;

/// <summary>
/// JSON options shared by every stored VITALS document (camelCase, nulls omitted, enums as camelCase strings).
/// The API writes its JSON with the same enum rule (<see cref="CreateEnumConverter"/>).
/// </summary>
public static class VitalsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { CreateEnumConverter() },
    };

    /// <summary>Enums as camelCase strings ("certificate", "externalId"). Numbers are rejected on read.</summary>
    public static JsonStringEnumConverter CreateEnumConverter() => new(JsonNamingPolicy.CamelCase, allowIntegerValues: false);
}
```

- [ ] **Step 4: Run the Core tests**

Run: `dotnet test tests/Vitals.Core.Tests`
Expected: `Passed: 423, Skipped: 0, Total: 423` (420 plus 3).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Core/VitalsJson.cs tests/Vitals.Core.Tests/VitalsJsonTests.cs
git commit -m "feat(core): enums are camelCase strings in VITALS JSON

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: Identity tables, user preferences and the `Identity` migration

`VitalsDbContext` becomes an `IdentityDbContext<VitalsUser, IdentityRole<Guid>, Guid>` and gains `UserPreferences` (spec 4.5). Three details keep the model identical everywhere and inside the portable rules:
- `base.OnModelCreating` runs first, so the VITALS configurations can refine Identity's tables.
- The login and token key columns are sized to 128 in the model itself (Decision 9). Identity reads `MaxLengthForKeys` only from the running app's services, which `dotnet ef` and the migration tests never have.
- A model-wide convention stores every `DateTimeOffset` as a UTC `DateTime` (Decision 11). Identity's `LockoutEnd` is the only one today.

The new tables arrive in a new migration `Identity` for each provider. `Initial` and `ArchiveBatch` are not touched.

**Files:**
- Modify: `Directory.Packages.props`, `src/Vitals.Data/Vitals.Data.csproj`, `src/Vitals.Data/VitalsDbContext.cs`, `src/Vitals.Data/Entities/ColumnLengths.cs`
- Create: `src/Vitals.Data/Entities/UserEntities.cs`, `src/Vitals.Data/Configurations/UserConfigurations.cs`, `src/Vitals.Data/Conversions/UtcDateTimeOffsetConverter.cs`
- Create: `src/Vitals.Data.Sqlite/Migrations/<timestamp>_Identity.cs` and `.Designer.cs`, and the same in `src/Vitals.Data.SqlServer/Migrations/` (generated); both `VitalsDbContextModelSnapshot.cs` files change
- Test: `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, `tests/Vitals.Data.Tests/Users/IdentityModelTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        "LookupValues", "RecordLinks", "Records", "Reviews", "TemplateVersions", "Templates",
    ];
```

with:

```csharp
        "LookupValues", "RecordLinks", "Records", "Reviews", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "UserPreferences",
    ];
```

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
```

with:

```csharp
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
```

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

```csharp
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
```

with:

```csharp
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
```

Create `tests/Vitals.Data.Tests/Users/IdentityModelTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Users;

public sealed class IdentityModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void User_ids_are_version_7_guids_assigned_in_code()
    {
        var user = new VitalsUser("mmunnis");

        Assert.Equal(7, user.Id.Version);
        Assert.Equal("mmunnis", user.UserName);
        Assert.True(user.IsActive);
        Assert.False(string.IsNullOrEmpty(user.SecurityStamp));
    }

    [Fact]
    public async Task Users_are_stored_with_their_display_name_and_active_flag()
    {
        await using (var db = _database.CreateContext())
        {
            db.Users.Add(User("mmunnis", "Michael Munnis", isActive: false));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.Users.SingleAsync();
        Assert.Equal("Michael Munnis", stored.DisplayName);
        Assert.False(stored.IsActive);
    }

    [Fact]
    public async Task Lockout_end_is_stored_as_a_utc_timestamp_and_read_back_with_offset_zero()
    {
        await using (var db = _database.CreateContext())
        {
            var user = User("mmunnis", "Michael Munnis");
            user.LockoutEnd = new DateTimeOffset(2026, 10, 4, 10, 45, 0, TimeSpan.FromHours(-4));
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var raw = await read.Database.SqlQueryRaw<string>("""SELECT "LockoutEnd" AS "Value" FROM "AspNetUsers" """).SingleAsync();
        Assert.StartsWith("2026-10-04 14:45:00", raw);
        var stored = (await read.Users.SingleAsync()).LockoutEnd!.Value;
        Assert.Equal(new DateTimeOffset(2026, 10, 4, 14, 45, 0, TimeSpan.Zero), stored);
        Assert.Equal(TimeSpan.Zero, stored.Offset);
    }

    [Fact]
    public async Task Lockout_end_can_be_compared_in_a_query()
    {
        await using (var db = _database.CreateContext())
        {
            var locked = User("locked", "Locked User");
            locked.LockoutEnd = new DateTimeOffset(2026, 10, 4, 15, 0, 0, TimeSpan.Zero);
            var expired = User("expired", "Expired Lockout");
            expired.LockoutEnd = new DateTimeOffset(2026, 10, 4, 13, 0, 0, TimeSpan.Zero);
            db.Users.AddRange(locked, expired);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var now = new DateTimeOffset(2026, 10, 4, 14, 30, 0, TimeSpan.Zero);
        var lockedOut = await read.Users.Where(u => u.LockoutEnd > now).Select(u => u.UserName).ToListAsync();

        Assert.Equal(["locked"], lockedOut);
    }

    [Fact]
    public async Task Preferences_need_an_existing_user()
    {
        await using var db = _database.CreateContext();
        db.UserPreferences.Add(new UserPreferencesEntity { UserId = Guid.CreateVersion7(), Json = "{}" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    internal static VitalsUser User(string userName, string displayName, bool isActive = true) => new(userName)
    {
        NormalizedUserName = userName.ToUpperInvariant(),
        DisplayName = displayName,
        IsActive = isActive,
    };
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~IdentityModelTests|FullyQualifiedName~MigrationTests"`
Expected: `error CS0246: The type or namespace name 'VitalsUser' could not be found` (the build fails).

- [ ] **Step 3: Add the package**

In `Directory.Packages.props`, replace:

```xml
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
```

with:

```xml
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
```

In `src/Vitals.Data/Vitals.Data.csproj`, replace:

```xml
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
```

with:

```xml
    <PackageReference Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
```

- [ ] **Step 4: Add the user, the preferences and their configuration**

Create `src/Vitals.Data/Entities/UserEntities.cs`:

```csharp
using Microsoft.AspNetCore.Identity;

namespace Vitals.Data.Entities;

/// <summary>
/// A person who signs in to VITALS (spec 6). Local accounts only until single sign-on (sub-project 6), which maps its
/// users to the same roles. The id is a version 7 Guid assigned here, like every other VITALS id.
/// </summary>
public sealed class VitalsUser : IdentityUser<Guid>
{
    public VitalsUser()
    {
        Id = Guid.CreateVersion7();
        SecurityStamp = Guid.NewGuid().ToString();
    }

    public VitalsUser(string userName)
        : this()
    {
        UserName = userName;
    }

    /// <summary>The name shown in the app and written to CreatedBy, UpdatedBy and similar columns.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>An inactive user cannot sign in, and an open session ends on its next request.</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>One user's preferences (spec 4.5): a JSON object the client owns. Unknown keys are kept.</summary>
public sealed class UserPreferencesEntity
{
    public Guid UserId { get; set; }

    /// <summary>JSON text.</summary>
    public required string Json { get; set; }
}
```

In `src/Vitals.Data/Entities/ColumnLengths.cs`, replace:

```csharp
    public const int Enum = 32;
```

with:

```csharp
    public const int Enum = 32;

    /// <summary>Identity's login-provider and token-name key columns (IdentityOptions.Stores.MaxLengthForKeys).</summary>
    public const int IdentityKey = 128;
```

Create `src/Vitals.Data/Configurations/UserConfigurations.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class VitalsUserConfiguration : IEntityTypeConfiguration<VitalsUser>
{
    public void Configure(EntityTypeBuilder<VitalsUser> builder)
    {
        builder.Property(u => u.DisplayName).HasMaxLength(ColumnLengths.UserName);
    }
}

/// <summary>
/// Identity sizes these keys from IdentityOptions.Stores.MaxLengthForKeys, which only the app's service provider
/// supplies. Sizing them here as well keeps the design-time model (dotnet ef, the migration tests) identical to the
/// app's, and keeps the composite keys under SQL Server's 900-byte limit for clustered keys.
/// </summary>
internal sealed class IdentityUserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder)
    {
        builder.Property(l => l.LoginProvider).HasMaxLength(ColumnLengths.IdentityKey);
        builder.Property(l => l.ProviderKey).HasMaxLength(ColumnLengths.IdentityKey);
    }
}

internal sealed class IdentityUserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder)
    {
        builder.Property(t => t.LoginProvider).HasMaxLength(ColumnLengths.IdentityKey);
        builder.Property(t => t.Name).HasMaxLength(ColumnLengths.IdentityKey);
    }
}

internal sealed class UserPreferencesConfiguration : IEntityTypeConfiguration<UserPreferencesEntity>
{
    public void Configure(EntityTypeBuilder<UserPreferencesEntity> builder)
    {
        builder.ToTable("UserPreferences");
        builder.HasKey(p => p.UserId);
        builder.Property(p => p.UserId).ValueGeneratedNever();
        builder.HasOne<VitalsUser>()
            .WithOne()
            .HasForeignKey<UserPreferencesEntity>(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

Create `src/Vitals.Data/Conversions/UtcDateTimeOffsetConverter.cs`:

```csharp
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vitals.Data.Conversions;

/// <summary>
/// Stores a <see cref="DateTimeOffset"/> as a UTC <see cref="DateTime"/>, so the database has no DateTimeOffset columns
/// (spec 3: the SQLite provider cannot compare or order them in queries). Identity's LockoutEnd is the only one.
/// Values read back have offset zero.
/// </summary>
public sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTime>(
    value => value.UtcDateTime,
    value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)));
```

Replace `src/Vitals.Data/VitalsDbContext.cs` with:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Conversions;
using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// The VITALS database. Portable between SQLite and SQL Server: no provider-specific SQL, JSON stored as text,
/// UTC DateTime timestamps, DateOnly calendar dates and enums stored as strings. ASP.NET Core Identity's tables
/// (users, roles and their claims, logins and tokens) live here too.
/// </summary>
public sealed class VitalsDbContext(DbContextOptions<VitalsDbContext> options)
    : IdentityDbContext<VitalsUser, IdentityRole<Guid>, Guid>(options)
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

    public DbSet<UserPreferencesEntity> UserPreferences => Set<UserPreferencesEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(ColumnLengths.Enum);
        configurationBuilder.Properties<List<string>>().HaveConversion<StringListJsonConverter, StringListComparer>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity's tables first, so the configurations below can refine them.
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitalsDbContext).Assembly);

        // Lookup codes ignore case (LookupService compares them with OrdinalIgnoreCase). SQL Server's default database
        // collation is already case-insensitive, so it keeps the default; SQLite compares text exactly unless told
        // otherwise, so its unique (Category, Code) index needs NOCASE to reject "saas" next to "SaaS".
        if (Database.IsSqlite())
        {
            modelBuilder.Entity<LookupValueEntity>().Property(l => l.Code).UseCollation("NOCASE");
        }
    }
}
```

- [ ] **Step 5: See the pending-model guard at work**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Failed: 238, Passed: 29, Skipped: 0, Total: 267`. Every database test fails: `Migrate()` refuses a model that has changes no migration covers (`PendingModelChangesWarning`). This is the Phase 2a guard working.

- [ ] **Step 6: Generate the migration for both providers**

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add Identity --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet tool run dotnet-ef migrations add Identity --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Neither command needs a database. Each provider gets `<timestamp>_Identity.cs` and `<timestamp>_Identity.Designer.cs`, and its snapshot gains the Identity tables and `UserPreferences`. Check `Up` in both files:
- eight `CreateTable` calls: `AspNetRoles`, `AspNetUsers`, `AspNetRoleClaims`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserRoles`, `AspNetUserTokens`, `UserPreferences`
- `AspNetUsers` has `DisplayName` (`maxLength: 200`), `IsActive`, and `LockoutEnd` as a `DateTime` column (`TEXT` on SQLite, `datetime2` on SQL Server), never `datetimeoffset`
- `LoginProvider`, `ProviderKey` and the token `Name` have `maxLength: 128`
- `FK_UserPreferences_AspNetUsers_UserId` is `ReferentialAction.Restrict`; the Identity tables' own keys are `Cascade` (Decision 8)

Run: `grep -c "migrationBuilder.CreateTable" src/Vitals.Data.Sqlite/Migrations/*_Identity.cs src/Vitals.Data.SqlServer/Migrations/*_Identity.cs`
Expected: `_Identity.cs:8` for each file.

Run: `grep -h "LockoutEnd = " src/Vitals.Data.Sqlite/Migrations/*_Identity.cs src/Vitals.Data.SqlServer/Migrations/*_Identity.cs`
Expected:

```
                    LockoutEnd = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LockoutEnd = table.Column<DateTime>(type: "datetime2", nullable: true),
```

- [ ] **Step 7: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 267, Skipped: 0, Total: 267` (262 plus 5). The SQL Server key-size test passes unchanged: the composite keys of `AspNetUserLogins` (512 bytes) and `AspNetUserTokens` (528 bytes) fit under 900.

- [ ] **Step 8: Commit**

```bash
git add Directory.Packages.props src/Vitals.Data/Vitals.Data.csproj src/Vitals.Data/VitalsDbContext.cs src/Vitals.Data/Entities/ColumnLengths.cs src/Vitals.Data/Entities/UserEntities.cs src/Vitals.Data/Configurations/UserConfigurations.cs src/Vitals.Data/Conversions/UtcDateTimeOffsetConverter.cs src/Vitals.Data.Sqlite/Migrations src/Vitals.Data.SqlServer/Migrations tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Users/IdentityModelTests.cs
git commit -m "feat(data): Identity users and roles, user preferences and the Identity migration

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: `UserPreferencesService`

Spec 4.5: one JSON object per user, `theme` (`system`, `light` or `dark`) and `pageSizes` (`{ "<list>": 25 }`), with unknown keys kept so the client can add preferences without a server change. The service checks only the two keys it knows (Decision 24), keeps everything else verbatim, and returns the defaults for whatever is missing or unreadable.

**Files:**
- Create: `src/Vitals.Data/Users/UserPreferencesService.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Data.Tests/Users/UserPreferencesServiceTests.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Users/UserPreferencesServiceTests.cs`:

```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;
using Vitals.Data.Users;

namespace Vitals.Data.Tests.Users;

public sealed class UserPreferencesServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly Guid _userId;

    public UserPreferencesServiceTests()
    {
        using var db = _database.CreateContext();
        var user = IdentityModelTests.User("mmunnis", "Michael Munnis");
        db.Users.Add(user);
        db.SaveChanges();
        _userId = user.Id;
    }

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_user_without_preferences_gets_the_defaults()
    {
        await using var db = _database.CreateContext();

        var preferences = await new UserPreferencesService(db).GetAsync(_userId);

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", preferences.ToJsonString());
    }

    [Fact]
    public async Task Preferences_round_trip_and_unknown_keys_are_kept()
    {
        var sent = """{"theme":"dark","pageSizes":{"systems":50,"knowledge":10},"sidebar":{"collapsed":true},"recent":["KB-0031"]}""";
        await using (var db = _database.CreateContext())
        {
            var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object(sent));
            Assert.True(result.IsOk);
            Assert.Equal(sent, result.Value.ToJsonString());
        }

        await using var read = _database.CreateContext();
        Assert.Equal(sent, (await new UserPreferencesService(read).GetAsync(_userId)).ToJsonString());
        Assert.Equal(sent, (await read.UserPreferences.SingleAsync()).Json);
    }

    [Fact]
    public async Task An_update_replaces_what_was_stored()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"theme":"dark","pageSizes":{"systems":50}}"""))).IsOk);
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"density":"compact"}"""))).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("""{"density":"compact","theme":"system","pageSizes":{}}""", (await new UserPreferencesService(read).GetAsync(_userId)).ToJsonString());
        Assert.Equal(1, await read.UserPreferences.CountAsync());
    }

    [Theory]
    [InlineData("\"blue\"")]
    [InlineData("\"Dark\"")]
    [InlineData("1")]
    [InlineData("true")]
    public async Task The_theme_is_system_light_or_dark(string theme)
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object($$"""{"theme":{{theme}}}"""));

        Assert.Equal(new FieldError("theme", "Choose system, light or dark."), Assert.Single(result.Errors));
        Assert.Empty(await db.UserPreferences.ToListAsync());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("201")]
    [InlineData("25.5")]
    [InlineData("\"25\"")]
    [InlineData("null")]
    public async Task Page_sizes_are_whole_numbers_from_1_to_200(string size)
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object($$$"""{"pageSizes":{"systems":25,"knowledge":{{{size}}}}}"""));

        Assert.Equal(new FieldError("pageSizes.knowledge", "Use a page size from 1 to 200."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Page_sizes_must_be_an_object()
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, Object("""{"theme":"sepia","pageSizes":[25]}"""));

        Assert.Equal(
            [
                new FieldError("theme", "Choose system, light or dark."),
                new FieldError("pageSizes", "Page sizes must be an object that maps a list to its page size."),
            ],
            result.Errors);
    }

    [Fact]
    public async Task Preferences_are_limited_in_size()
    {
        await using var db = _database.CreateContext();
        var preferences = new JsonObject { ["notes"] = new string('x', UserPreferencesService.MaxJsonLength) };

        var result = await new UserPreferencesService(db).UpdateAsync(_userId, preferences);

        Assert.Equal(new FieldError("preferences", "Preferences are limited to 16,000 characters of JSON."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task An_unknown_user_is_not_found()
    {
        await using var db = _database.CreateContext();

        var result = await new UserPreferencesService(db).UpdateAsync(Guid.CreateVersion7(), Object("""{"theme":"dark"}"""));

        Assert.Equal(OperationStatus.NotFound, result.Status);
        Assert.Equal("This user does not exist.", result.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("""{"theme":"sepia","pageSizes":{"systems":500,"knowledge":10},"sidebar":true}""")]
    public async Task Unreadable_or_invalid_stored_values_fall_back_to_the_defaults(string stored)
    {
        await using (var db = _database.CreateContext())
        {
            db.UserPreferences.Add(new UserPreferencesEntity { UserId = _userId, Json = stored });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var preferences = await new UserPreferencesService(read).GetAsync(_userId);

        Assert.Equal("system", preferences["theme"]!.GetValue<string>());
        Assert.Null(preferences["pageSizes"]!["systems"]);
    }

    private static JsonObject Object(string json) => JsonNode.Parse(json)!.AsObject();
}
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
using Vitals.Data.Templates;
```

with:

```csharp
using Vitals.Data.Templates;
using Vitals.Data.Users;
```

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

```csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<LinkService>());
```

with:

```csharp
        Assert.NotNull(first.ServiceProvider.GetRequiredService<LinkService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<UserPreferencesService>());
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Data.Tests --filter "FullyQualifiedName~UserPreferencesServiceTests"`
Expected: `error CS0234: The type or namespace name 'Users' does not exist in the namespace 'Vitals.Data'` (the build fails).

- [ ] **Step 3: Write the service**

Create `src/Vitals.Data/Users/UserPreferencesService.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Users;

/// <summary>
/// A user's preferences (spec 4.5): one JSON object per user. The server checks only the keys it knows, theme and
/// pageSizes, and keeps every other key as the client sent it, so the client can add preferences without a server
/// change. An update replaces the whole object. Unreadable stored values fall back to the defaults.
/// </summary>
public sealed class UserPreferencesService(VitalsDbContext db)
{
    public const string ThemeKey = "theme";
    public const string PageSizesKey = "pageSizes";
    public const string DefaultTheme = "system";
    public const int MinPageSize = 1;
    public const int MaxPageSize = 200;

    /// <summary>The longest preferences object accepted, as JSON text.</summary>
    public const int MaxJsonLength = 16_000;

    public static IReadOnlyList<string> Themes { get; } = ["system", "light", "dark"];

    /// <summary>The stored preferences with the defaults filled in: theme "system" and no page sizes.</summary>
    public async Task<JsonObject> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var json = await db.UserPreferences.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => p.Json)
            .SingleOrDefaultAsync(cancellationToken);
        return WithDefaults(Parse(json));
    }

    /// <summary>Validates and stores <paramref name="preferences"/>, replacing what was stored. Returns what GET will return.</summary>
    public async Task<OperationResult<JsonObject>> UpdateAsync(Guid userId, JsonObject preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        var errors = Validate(preferences);
        var json = preferences.ToJsonString();
        if (json.Length > MaxJsonLength)
        {
            errors.Add(new FieldError("preferences", $"Preferences are limited to {MaxJsonLength:N0} characters of JSON."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<JsonObject>.Invalid(errors);
        }

        if (!await db.Users.AnyAsync(u => u.Id == userId, cancellationToken))
        {
            return OperationResult<JsonObject>.NotFound("This user does not exist.");
        }

        await SaveAsync(userId, json, cancellationToken);
        return OperationResult<JsonObject>.Ok(WithDefaults(Parse(json)));
    }

    /// <summary>Last write wins: two first saves at the same moment both insert, so the loser updates the winner's row.</summary>
    private async Task SaveAsync(Guid userId, string json, CancellationToken cancellationToken)
    {
        var row = await db.UserPreferences.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (row is not null)
        {
            row.Json = json;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        db.UserPreferences.Add(new UserPreferencesEntity { UserId = userId, Json = json });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var existing = await db.UserPreferences.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
            if (existing is null)
            {
                throw;
            }

            existing.Json = json;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static List<FieldError> Validate(JsonObject preferences)
    {
        var errors = new List<FieldError>();
        if (preferences[ThemeKey] is { } theme && !IsTheme(theme))
        {
            errors.Add(new FieldError(ThemeKey, "Choose system, light or dark."));
        }

        switch (preferences[PageSizesKey])
        {
            case null:
                break;
            case JsonObject sizes:
                errors.AddRange(sizes
                    .Where(size => !IsPageSize(size.Value))
                    .Select(size => new FieldError($"{PageSizesKey}.{size.Key}", $"Use a page size from {MinPageSize} to {MaxPageSize}.")));
                break;
            default:
                errors.Add(new FieldError(PageSizesKey, "Page sizes must be an object that maps a list to its page size."));
                break;
        }

        return errors;
    }

    private static bool IsTheme(JsonNode node) =>
        node.GetValueKind() == JsonValueKind.String && Themes.Contains(node.GetValue<string>(), StringComparer.Ordinal);

    private static bool IsPageSize(JsonNode? node) =>
        node is JsonValue value
        && value.GetValueKind() == JsonValueKind.Number
        && value.TryGetValue<int>(out var size)
        && size is >= MinPageSize and <= MaxPageSize;

    private static JsonObject Parse(string? json)
    {
        if (json is null)
        {
            return [];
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

    /// <summary>Fills in a missing or unreadable theme or page-size map, and drops page sizes that break the rules.</summary>
    private static JsonObject WithDefaults(JsonObject preferences)
    {
        if (preferences[ThemeKey] is not { } theme || !IsTheme(theme))
        {
            preferences[ThemeKey] = DefaultTheme;
        }

        if (preferences[PageSizesKey] is JsonObject sizes)
        {
            foreach (var key in sizes.Where(size => !IsPageSize(size.Value)).Select(size => size.Key).ToList())
            {
                sizes.Remove(key);
            }
        }
        else
        {
            preferences[PageSizesKey] = new JsonObject();
        }

        return preferences;
    }
}
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
using Vitals.Data.Templates;
```

with:

```csharp
using Vitals.Data.Templates;
using Vitals.Data.Users;
```

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

```csharp
        services.TryAddScoped<LinkService>();
```

with:

```csharp
        services.TryAddScoped<LinkService>();
        services.TryAddScoped<UserPreferencesService>();
```

- [ ] **Step 4: Run the Data tests**

Run: `dotnet test tests/Vitals.Data.Tests`
Expected: `Passed: 285, Skipped: 0, Total: 285` (267 plus 18).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Data/Users/UserPreferencesService.cs src/Vitals.Data/ServiceCollectionExtensions.cs tests/Vitals.Data.Tests/Users/UserPreferencesServiceTests.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -m "feat(data): user preferences keep unknown keys and fall back to defaults

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: The API opens the database: migrations at startup and a database per test host

The API now references `Vitals.Data` and both migrations projects (EF loads the migrations assembly by name, so a missing reference would only fail at startup). `AddVitalsDatabase` registers the database and the domain services, and `InitializeVitalsAsync` migrates at startup. In the `Testing` environment every host gets its own named in-memory database (Decision 1). The tests move to `VitalsApiFactory`, which runs the API in that environment. Without it, the default `WebApplicationFactory` would run in Development and create the developer's `App_Data` database.

**Files:**
- Modify: `src/Vitals.Api/Vitals.Api.csproj`, `src/Vitals.Api/Program.cs`, `src/Vitals.Api/appsettings.json`, `src/Vitals.Api/appsettings.Development.json`, `.gitignore`
- Create: `src/Vitals.Api/Hosting/DatabaseSetup.cs`, `src/Vitals.Api/Hosting/StartupWork.cs`
- Test: `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, `tests/Vitals.Api.Tests/HostDatabaseTests.cs`; rewrite `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs` and `tests/Vitals.Api.Tests/ProductionBehaviourTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`:

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Vitals.Api.Tests.Support;

/// <summary>The API in the Testing environment, with a fresh in-memory SQLite database of its own.</summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
    }
}

public static class FactoryExtensions
{
    /// <summary>A copy of the factory with extra settings (and a database of its own).</summary>
    public static WebApplicationFactory<Program> With(this WebApplicationFactory<Program> factory, params (string Key, string? Value)[] settings) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });
}
```

Create `tests/Vitals.Api.Tests/HostDatabaseTests.cs`:

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class HostDatabaseTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void The_testing_environment_uses_a_named_in_memory_database_kept_alive_by_the_host()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", db.Database.ProviderName);
        var connection = new SqliteConnectionStringBuilder(db.Database.GetConnectionString());
        Assert.Equal(SqliteOpenMode.Memory, connection.Mode);
        Assert.Equal(SqliteCacheMode.Shared, connection.Cache);
        Assert.StartsWith("vitals-test-", connection.DataSource, StringComparison.Ordinal);
        Assert.True(factory.Services.GetRequiredService<SqliteKeepAlive>().IsHolding);
    }

    [Fact]
    public async Task Migrations_are_applied_at_startup()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public void Each_host_gets_a_database_of_its_own()
    {
        using var first = factory.Services.CreateScope();
        using var second = factory.With().Services.CreateScope();

        Assert.NotEqual(
            first.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.GetConnectionString(),
            second.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.GetConnectionString());
    }

    [Fact]
    public async Task A_sqlite_file_database_gets_its_folder_and_tables_at_startup()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var path = Path.Combine(folder, "data", "vitals.db");
        try
        {
            await using (var host = factory.With(("ConnectionStrings:Vitals", $"Data Source={path};Pooling=False")))
            {
                using var scope = host.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
                Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
            }

            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Relative_sqlite_paths_are_resolved_against_the_content_root()
    {
        var root = Path.GetTempPath();

        var resolved = DatabaseSetup.ResolveSqliteFilePath("Data Source=App_Data/vitals.dev.db", root);

        Assert.Equal(Path.GetFullPath(Path.Combine(root, "App_Data", "vitals.dev.db")), new SqliteConnectionStringBuilder(resolved).DataSource);
    }

    [Theory]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=vitals-test-1;Mode=Memory;Cache=Shared")]
    [InlineData("Data Source=/srv/vitals/vitals.db")]
    public void In_memory_and_absolute_paths_are_left_alone(string connectionString)
    {
        Assert.Null(DatabaseSetup.ResolveSqliteFilePath(connectionString, Path.GetTempPath()));
    }
}
```

Replace `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs` with (the OpenAPI and Scalar tests now ask for Development explicitly, with an in-memory database):

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class FoundationEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Development, with an in-memory database instead of the developer's file.</summary>
    private WebApplicationFactory<Program> Development => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
    });

    [Fact]
    public async Task Health_reports_ok()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthResponse>("/api/v1/health");
        Assert.Equal("ok", health!.Status);
    }

    [Fact]
    public async Task Field_types_lists_every_registered_type()
    {
        var types = await factory.CreateClient().GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.Equal(17, types!.Count);
        Assert.Contains(types, t => t.Key == "secret" && t.IsSensitive);
        var list = types.Single(t => t.Key == "list");
        Assert.NotNull(list.SettingsSchema["properties"]?["itemType"]);
        Assert.Equal("object", list.SettingsSchema["type"]?.GetValue<string>());
        Assert.False(list.SettingsSchema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Every_settings_schema_is_a_closed_object()
    {
        var types = await factory.CreateClient().GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.All(types!, t =>
        {
            Assert.Equal("object", t.SettingsSchema["type"]?.GetValue<string>());
            Assert.False(t.SettingsSchema["additionalProperties"]!.GetValue<bool>());
        });
    }

    [Fact]
    public async Task OpenApi_document_is_published_in_development()
    {
        var response = await Development.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("/api/v1/field-types", document, StringComparison.Ordinal);
        Assert.Contains("\"System\"", document, StringComparison.Ordinal);
        Assert.Contains("\"Fields\"", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scalar_reference_is_served_in_development()
    {
        var response = await Development.CreateClient().GetAsync("/scalar/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_api_route_returns_a_problem_details_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/nope");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_wrong_method_returns_a_problem_details_405()
    {
        var response = await factory.CreateClient().PostAsync("/api/v1/health", content: null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
```

Replace `tests/Vitals.Api.Tests/ProductionBehaviourTests.cs` with (Production now needs a database; the test gives it an in-memory one):

```csharp
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ProductionBehaviourTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string SecretDetail = "very-secret-internal-detail";

    /// <summary>Production, with an in-memory database and keys, since a test has no real ones.</summary>
    private WebApplicationFactory<Program> Production() => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>();
        });
    });

    [Fact]
    public async Task The_openapi_document_is_not_published()
    {
        var response = await Production().CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_scalar_reference_is_not_served()
    {
        var response = await Production().CreateClient().GetAsync("/scalar/");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_unhandled_exception_returns_a_problem_details_500_without_the_message()
    {
        var response = await Production().CreateClient().GetAsync("/__test/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(SecretDetail, body, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(InvalidOperationException), body, StringComparison.Ordinal);
    }

    /// <summary>Adds an endpoint that throws, after the application's own pipeline, so its exception handling applies.</summary>
    private sealed class ThrowingEndpointStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/__test/throw", branch => branch.Run(_ => throw new InvalidOperationException(SecretDetail)));
        };
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: the build fails with `error CS0234`: `Hosting` does not exist in the namespace `Vitals.Api`, and the test project cannot see `Vitals.Data` or `Microsoft.EntityFrameworkCore` yet.

- [ ] **Step 3: Reference the data projects**

Replace `src/Vitals.Api/Vitals.Api.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.OpenApi" />
    <PackageReference Include="Scalar.AspNetCore" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 4: Register the database and migrate at startup**

Create `src/Vitals.Api/Hosting/DatabaseSetup.cs`:

```csharp
using Microsoft.Data.Sqlite;
using Vitals.Data;

namespace Vitals.Api.Hosting;

public static class DatabaseSetup
{
    public const string TestingEnvironment = "Testing";

    private static readonly string ConnectionStringKey = $"ConnectionStrings:{VitalsDbOptions.ConnectionStringName}";

    /// <summary>
    /// Registers the VITALS database (Database:Provider, ConnectionStrings:Vitals) and the domain services. Register the
    /// signed-in <see cref="ICurrentUser"/> before calling this, so the services write the user's name, not "System".
    /// <list type="bullet">
    /// <item>Testing, with no connection string set: a fresh named in-memory SQLite database for this host.</item>
    /// <item>A relative SQLite file path is resolved against the content root (the API project folder under dotnet run).</item>
    /// <item>A named in-memory SQLite database is kept alive by <see cref="SqliteKeepAlive"/> for the host's lifetime.</item>
    /// </list>
    /// </summary>
    public static WebApplicationBuilder AddVitalsDatabase(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        if (builder.Environment.IsEnvironment(TestingEnvironment)
            && string.IsNullOrWhiteSpace(configuration.GetConnectionString(VitalsDbOptions.ConnectionStringName)))
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [VitalsDbOptions.ProviderKey] = nameof(DatabaseProvider.Sqlite),
                [ConnectionStringKey] = InMemoryConnectionString(),
            });
        }

        if (VitalsDbOptions.ReadProvider(configuration) == DatabaseProvider.Sqlite
            && configuration.GetConnectionString(VitalsDbOptions.ConnectionStringName) is { Length: > 0 } connectionString
            && ResolveSqliteFilePath(connectionString, builder.Environment.ContentRootPath) is { } resolved)
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { [ConnectionStringKey] = resolved });
        }

        builder.Services.AddVitalsData(configuration);
        builder.Services.AddSingleton<SqliteKeepAlive>();
        return builder;
    }

    /// <summary>A named in-memory SQLite database shared by every connection that uses the same name (Cache=Shared).</summary>
    public static string InMemoryConnectionString() => $"Data Source=vitals-test-{Guid.CreateVersion7():N};Mode=Memory;Cache=Shared";

    /// <summary>True for a named in-memory SQLite database, which disappears when its last connection closes.</summary>
    public static bool IsInMemory(SqliteConnectionStringBuilder builder) =>
        builder.Mode == SqliteOpenMode.Memory || builder.DataSource == ":memory:";

    /// <summary>The SQLite connection string with its file path made absolute, or null when there is nothing to resolve.</summary>
    public static string? ResolveSqliteFilePath(string connectionString, string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (IsInMemory(builder) || string.IsNullOrEmpty(builder.DataSource) || Path.IsPathRooted(builder.DataSource))
        {
            return null;
        }

        builder.DataSource = Path.GetFullPath(Path.Combine(contentRoot, builder.DataSource));
        return builder.ToString();
    }
}

/// <summary>
/// Holds one connection open to a named in-memory SQLite database, so the database lives as long as the host. Every
/// DbContext still opens its own connection, so concurrent requests never share one (a single connection is not
/// thread-safe). Does nothing for file databases and SQL Server.
/// </summary>
public sealed class SqliteKeepAlive(IConfiguration configuration) : IDisposable
{
    private SqliteConnection? _connection;

    public bool IsHolding => _connection is not null;

    /// <summary>Opens the connection when the database is a named in-memory SQLite database. Safe to call twice.</summary>
    public void Open()
    {
        if (_connection is not null || VitalsDbOptions.ReadProvider(configuration) != DatabaseProvider.Sqlite)
        {
            return;
        }

        var connectionString = VitalsDbOptions.ReadConnectionString(configuration);
        if (!DatabaseSetup.IsInMemory(new SqliteConnectionStringBuilder(connectionString)))
        {
            return;
        }

        var connection = new SqliteConnection(connectionString);
        connection.Open();
        _connection = connection;
    }

    public void Dispose()
    {
        if (_connection is null)
        {
            return;
        }

        // Pooled connections would otherwise keep the database (and its memory) alive after the host has gone.
        SqliteConnection.ClearPool(_connection);
        _connection.Dispose();
        _connection = null;
    }
}
```

Create `src/Vitals.Api/Hosting/StartupWork.cs`:

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Data;

namespace Vitals.Api.Hosting;

public static class StartupWork
{
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the database (kept alive when in memory, its folder
    /// created when it is a SQLite file), then migrations. Task 6 adds the roles and the admin account; the secret key
    /// (Phase 4) and reference and sample data (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
    {
        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
    }

    private static void CreateDatabaseFolder(IConfiguration configuration)
    {
        if (VitalsDbOptions.ReadProvider(configuration) != DatabaseProvider.Sqlite)
        {
            return;
        }

        var builder = new SqliteConnectionStringBuilder(VitalsDbOptions.ReadConnectionString(configuration));
        if (!DatabaseSetup.IsInMemory(builder) && Path.GetDirectoryName(builder.DataSource) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }
    }
}
```

Replace `src/Vitals.Api/Program.cs` with (the `FieldTypeRegistry` now comes from `AddVitalsData`):

```csharp
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Scalar.AspNetCore;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Core.Fields;

// Settings are never null in a field definition's schema, so the root is a plain "object".
var schemaOptions = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };

var builder = WebApplication.CreateBuilder(args);

builder.AddVitalsDatabase();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();

app.UseHttpsRedirection();

// Phase 3 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var api = app.MapGroup("/api/v1");

api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithTags("System")
    .WithSummary("Reports that the API is running.");

// The registry never changes after startup, so the summaries (and their schemas) are built once.
var fieldTypes = app.Services.GetRequiredService<FieldTypeRegistry>().All
    .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
    .Select(t => new FieldTypeSummary(
        t.Key,
        t.DisplayName,
        t.Description,
        t.IsSensitive,
        t.IsScalar,
        JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType, schemaOptions)))
    .ToList();

api.MapGet("/field-types", () => TypedResults.Ok(fieldTypes))
    .WithName("ListFieldTypes")
    .WithTags("Fields")
    .WithSummary("Lists the field types available to templates and records.");

app.Run();

public partial class Program;
```

- [ ] **Step 5: Configure the provider and the development database**

Replace `src/Vitals.Api/appsettings.json` with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Database": {
    "Provider": "Sqlite"
  }
}
```

Replace `src/Vitals.Api/appsettings.Development.json` with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
    }
  },
  "ConnectionStrings": {
    "Vitals": "Data Source=App_Data/vitals.dev.db"
  }
}
```

Append to `.gitignore`, after a blank line:

```
# VITALS development database
src/Vitals.Api/App_Data/
```

- [ ] **Step 6: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 18, Skipped: 0, Total: 18` (7 foundation, 3 production and 8 database tests).

No database file was created by the tests:

Run: `find . -name '*.db' -not -path './.git/*' | wc -l | tr -d ' '`
Expected: `0`

- [ ] **Step 7: Commit**

```bash
git add .gitignore src/Vitals.Api/Vitals.Api.csproj src/Vitals.Api/Program.cs src/Vitals.Api/appsettings.json src/Vitals.Api/appsettings.Development.json src/Vitals.Api/Hosting/DatabaseSetup.cs src/Vitals.Api/Hosting/StartupWork.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Api.Tests/HostDatabaseTests.cs tests/Vitals.Api.Tests/FoundationEndpointsTests.cs tests/Vitals.Api.Tests/ProductionBehaviourTests.cs
git commit -m "feat(api): open and migrate the database at startup, with an in-memory database per test host

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Results and JSON for the endpoints

Every endpoint in 3a and 3b turns a service's `OperationResult<T>` into a response the same way (Decision 31), so the mapping is written once and tested on its own. The API's JSON also gets the string-enum converter from Task 1.

**Files:**
- Create: `src/Vitals.Api/Http/ApiResults.cs`
- Modify: `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/ProblemMappingTests.cs`, `tests/Vitals.Api.Tests/ApiJsonTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/ProblemMappingTests.cs`:

```csharp
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class ProblemMappingTests
{
    [Fact]
    public void Ok_is_200_with_the_value()
    {
        var result = Assert.IsType<Ok<string>>(ApiResults.Ok(OperationResult<string>.Ok("Harbor HR")));

        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Equal("Harbor HR", result.Value);
    }

    [Fact]
    public void Ok_can_map_the_value_to_a_response()
    {
        var result = Assert.IsType<Ok<int>>(ApiResults.Ok(OperationResult<string>.Ok("Harbor HR"), name => name.Length));

        Assert.Equal(9, result.Value);
    }

    [Fact]
    public void Created_is_201_with_the_location()
    {
        var id = Guid.CreateVersion7();

        var result = Assert.IsType<Created<Guid>>(ApiResults.Created(OperationResult<Guid>.Ok(id), value => $"/api/v1/systems/{value}"));

        Assert.Equal(StatusCodes.Status201Created, result.StatusCode);
        Assert.Equal($"/api/v1/systems/{id}", result.Location);
        Assert.Equal(id, result.Value);
    }

    [Fact]
    public void No_content_is_204()
    {
        Assert.IsType<NoContent>(ApiResults.NoContent(OperationResult<Guid>.Ok(Guid.CreateVersion7())));
    }

    [Fact]
    public void Invalid_is_a_400_validation_problem_keyed_by_path()
    {
        var invalid = OperationResult<string>.Invalid(
        [
            new FieldError("values.environments[3f1c].ips[1]", "Enter a valid IP address."),
            new FieldError("name", "Enter a name."),
            new FieldError("values.environments[3f1c].ips[1]", "Duplicate address."),
        ]);

        var result = Assert.IsType<ValidationProblem>(ApiResults.Ok(invalid));

        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
        Assert.Equal("One or more validation errors occurred.", result.ProblemDetails.Title);
        Assert.Equal(["values.environments[3f1c].ips[1]", "name"], result.ProblemDetails.Errors.Keys);
        Assert.Equal(["Enter a valid IP address.", "Duplicate address."], result.ProblemDetails.Errors["values.environments[3f1c].ips[1]"]);
    }

    [Fact]
    public void An_invalid_result_with_a_message_uses_it_as_the_title()
    {
        var result = Assert.IsType<ValidationProblem>(ApiResults.Ok(OperationResult<string>.Invalid([new FieldError("templateId", "Choose a template.")], "The record cannot be saved.")));

        Assert.Equal("The record cannot be saved.", result.ProblemDetails.Title);
    }

    [Fact]
    public void Not_found_is_a_404_problem_titled_with_the_message()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.NotFound("This system does not exist.")));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.Equal("This system does not exist.", result.ProblemDetails.Title);
    }

    [Fact]
    public void A_conflict_is_a_409_problem_titled_with_the_message()
    {
        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.Conflict("A system named Harbor HR already exists.")));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("A system named Harbor HR already exists.", result.ProblemDetails.Title);
        Assert.False(result.ProblemDetails.Extensions.ContainsKey(ApiResults.CurrentStampExtension));
    }

    [Fact]
    public void A_stale_stamp_conflict_carries_the_current_stamp()
    {
        var stamp = Guid.NewGuid();

        var result = Assert.IsType<ProblemHttpResult>(ApiResults.Ok(OperationResult<string>.Conflict("Someone else changed this knowledge entry. Reload it and make your changes again.", stamp)));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("Someone else changed this knowledge entry. Reload it and make your changes again.", result.ProblemDetails.Title);
        Assert.Equal(stamp, result.ProblemDetails.Extensions["currentConcurrencyStamp"]);
    }

    [Fact]
    public void An_ok_result_is_not_a_problem()
    {
        Assert.Throws<ArgumentException>(() => ApiResults.Problem(OperationResult<string>.Ok("Harbor HR")));
    }
}
```

Create `tests/Vitals.Api.Tests/ApiJsonTests.cs`:

```csharp
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Core.Fields;

namespace Vitals.Api.Tests;

public class ApiJsonTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void Api_json_is_camel_case_with_enums_as_camel_case_strings()
    {
        var options = factory.Services.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions;

        Assert.Equal("\"certificate\"", JsonSerializer.Serialize(WatchKind.Certificate, options));
        Assert.Equal("""{"status":"ok"}""", JsonSerializer.Serialize(new HealthResponse("ok"), options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WatchKind>("0", options));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `error CS0234: The type or namespace name 'Http' does not exist in the namespace 'Vitals.Api'` (the build fails).

- [ ] **Step 3: Write the mapper**

Create `src/Vitals.Api/Http/ApiResults.cs`:

```csharp
using Microsoft.AspNetCore.Http.HttpResults;
using Vitals.Core.Fields;
using Vitals.Data;

namespace Vitals.Api.Http;

/// <summary>
/// Turns a service's <see cref="OperationResult{T}"/> into an HTTP response (spec 5):
/// <list type="bullet">
/// <item>Ok: 200 with the value, 201 with a Location (<see cref="Created{T}"/>) or 204 (<see cref="NoContent{T}"/>).</item>
/// <item>Invalid: 400 ValidationProblemDetails, <c>errors</c> keyed by each error's path exactly as the service gave it.</item>
/// <item>NotFound: 404 ProblemDetails whose title is the service's message.</item>
/// <item>Conflict: 409 ProblemDetails whose title is the service's message, plus <c>currentConcurrencyStamp</c> when the
/// conflict is a stale concurrency stamp, so the client can reload without guessing.</item>
/// </list>
/// </summary>
public static class ApiResults
{
    public const string CurrentStampExtension = "currentConcurrencyStamp";

    public static IResult Ok<T>(OperationResult<T> result)
        where T : notnull =>
        result.IsOk ? TypedResults.Ok(result.Value) : Problem(result);

    public static IResult Ok<T, TResponse>(OperationResult<T> result, Func<T, TResponse> map)
        where T : notnull =>
        result.IsOk ? TypedResults.Ok(map(result.Value)) : Problem(result);

    public static IResult Created<T>(OperationResult<T> result, Func<T, string> location)
        where T : notnull =>
        result.IsOk ? TypedResults.Created(location(result.Value), result.Value) : Problem(result);

    public static IResult NoContent<T>(OperationResult<T> result)
        where T : notnull =>
        result.IsOk ? TypedResults.NoContent() : Problem(result);

    /// <summary>The problem response for a result that is not Ok.</summary>
    public static IResult Problem<T>(OperationResult<T> result)
        where T : notnull =>
        result.Status switch
        {
            OperationStatus.Invalid => TypedResults.ValidationProblem(Errors(result.Errors), title: result.Message),
            OperationStatus.NotFound => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: result.Message),
            OperationStatus.Conflict => TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: result.Message,
                extensions: result.CurrentStamp is { } stamp ? new Dictionary<string, object?> { [CurrentStampExtension] = stamp } : null),
            _ => throw new ArgumentException("An Ok result is not a problem.", nameof(result)),
        };

    /// <summary>Errors grouped by path, in the order the service reported them.</summary>
    public static Dictionary<string, string[]> Errors(IEnumerable<FieldError> errors) =>
        errors
            .GroupBy(e => e.Path, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray(), StringComparer.Ordinal);
}
```

- [ ] **Step 4: Run the tests again**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 1, Passed: 28, Skipped: 0, Total: 29`. Only `Api_json_is_camel_case_with_enums_as_camel_case_strings` fails (expected `"certificate"`, actual `0`): the API does not use the converter yet.

- [ ] **Step 5: Add the enum converter to the API's JSON**

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Scalar.AspNetCore;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Core;
using Vitals.Core.Fields;

// Settings are never null in a field definition's schema, so the root is a plain "object".
var schemaOptions = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };

var builder = WebApplication.CreateBuilder(args);

builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();

app.UseHttpsRedirection();

// Phase 3 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var api = app.MapGroup("/api/v1");

api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithTags("System")
    .WithSummary("Reports that the API is running.");

// The registry never changes after startup, so the summaries (and their schemas) are built once.
var fieldTypes = app.Services.GetRequiredService<FieldTypeRegistry>().All
    .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
    .Select(t => new FieldTypeSummary(
        t.Key,
        t.DisplayName,
        t.Description,
        t.IsSensitive,
        t.IsScalar,
        JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType, schemaOptions)))
    .ToList();

api.MapGet("/field-types", () => TypedResults.Ok(fieldTypes))
    .WithName("ListFieldTypes")
    .WithTags("Fields")
    .WithSummary("Lists the field types available to templates and records.");

app.Run();

public partial class Program;
```

- [ ] **Step 6: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 29, Skipped: 0, Total: 29` (18 plus 11).

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Api/Http/ApiResults.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/ProblemMappingTests.cs tests/Vitals.Api.Tests/ApiJsonTests.cs
git commit -m "feat(api): map service results to responses and write enums as strings

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: Identity, roles, the signed-in user and the admin account

`AddVitalsAuth` checks `Auth:Mode`, registers Identity over `VitalsDbContext` (lockout 5 attempts / 15 minutes), the Identity cookie (Decisions 13–15), the three policies and the HTTP `ICurrentUser`. It runs before `AddVitalsDatabase`, so `AddVitalsData` keeps the signed-in user instead of `SystemUser`. Startup now also ensures the three roles and seeds `admin` from `Seed:AdminPassword` (spec 7, moved forward from Phase 5). No endpoint uses any of this yet; Task 7 adds sign-in.

**Files:**
- Create: `src/Vitals.Api/Auth/Roles.cs`, `src/Vitals.Api/Auth/HttpCurrentUser.cs`, `src/Vitals.Api/Auth/VitalsSignInManager.cs`, `src/Vitals.Api/Auth/AuthSetup.cs`, `src/Vitals.Api/Auth/IdentitySeeding.cs`
- Modify: `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Program.cs`, `src/Vitals.Api/appsettings.json`, `src/Vitals.Api/appsettings.Development.json`
- Test: `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, `tests/Vitals.Api.Tests/AuthSetupTests.cs`, `tests/Vitals.Api.Tests/AdminSeedTests.cs`

- [ ] **Step 1: Write the failing tests**

Replace `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs` with (the factory now seeds `admin`, and tests can create users straight through Identity):

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests.Support;

/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database and an admin account seeded with
/// <see cref="AdminPassword"/>.
/// </summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Test-Admin-Pass1";
    public const string UserPassword = "Test-User-Pass1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
    }
}

public static class FactoryExtensions
{
    /// <summary>A copy of the factory with extra settings (and a database of its own).</summary>
    public static WebApplicationFactory<Program> With(this WebApplicationFactory<Program> factory, params (string Key, string? Value)[] settings) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    /// <summary>Creates a user straight through Identity, so tests about other endpoints do not depend on the users endpoints.</summary>
    public static async Task<VitalsUser> CreateUserAsync(this WebApplicationFactory<Program> factory, string userName, params string[] roles)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        var user = new VitalsUser(userName) { DisplayName = $"{userName} (test)" };
        var created = await users.CreateAsync(user, VitalsApiFactory.UserPassword);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));
        if (roles.Length > 0)
        {
            Assert.True((await users.AddToRolesAsync(user, roles)).Succeeded);
        }

        return user;
    }

    /// <summary>A unique user name, so tests that share a factory never collide.</summary>
    public static string NewUserName(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..20];
}
```

Create `tests/Vitals.Api.Tests/AuthSetupTests.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class AuthSetupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    public static TheoryData<string?, string, bool> Matrix() => new()
    {
        { null, Policies.CanRead, false },
        { null, Policies.CanEdit, false },
        { null, Policies.CanAdminister, false },
        { Roles.Reader, Policies.CanRead, true },
        { Roles.Reader, Policies.CanEdit, false },
        { Roles.Reader, Policies.CanAdminister, false },
        { Roles.Editor, Policies.CanRead, true },
        { Roles.Editor, Policies.CanEdit, true },
        { Roles.Editor, Policies.CanAdminister, false },
        { Roles.Administrator, Policies.CanRead, true },
        { Roles.Administrator, Policies.CanEdit, true },
        { Roles.Administrator, Policies.CanAdminister, true },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Policies_follow_the_role_hierarchy(string? role, string policy, bool allowed)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()) };
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();

        Assert.Equal(allowed, (await authorization.AuthorizeAsync(user, policy)).Succeeded);
    }

    [Fact]
    public void Effective_roles_include_the_roles_a_role_implies()
    {
        Assert.Equal([Roles.Reader, Roles.Editor, Roles.Administrator], Roles.Effective(["administrator"]));
        Assert.Equal([Roles.Reader, Roles.Editor], Roles.Effective([Roles.Reader, Roles.Editor]));
        Assert.Empty(Roles.Effective(["Owner"]));
        Assert.Equal([Roles.Reader, Roles.Administrator], Roles.Ordered([" ADMINISTRATOR ", "reader", "Reader", "Owner"]));
    }

    [Fact]
    public void The_apps_model_matches_the_migrations()
    {
        // The app's model is built with Identity's store options, which the design-time tools never see.
        using var scope = factory.Services.CreateScope();

        Assert.False(scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData("Sso")]
    [InlineData("hybrid")]
    public void Single_sign_on_modes_stop_startup_until_they_exist(string mode)
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Auth:Mode", mode)).CreateClient());

        Assert.StartsWith("Auth:Mode is ", error.Message, StringComparison.Ordinal);
        Assert.EndsWith("but single sign-on is not available yet (it arrives with sub-project 6). Set Auth:Mode to Local.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_auth_mode_stops_startup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Auth:Mode", "Kerberos")).CreateClient());

        Assert.Equal("Auth:Mode must be Local, Sso or Hybrid, not 'Kerberos'.", error.Message);
    }

    [Fact]
    public void Outside_a_request_the_acting_user_is_the_system()
    {
        var user = factory.Services.GetRequiredService<ICurrentUser>();

        Assert.IsType<HttpCurrentUser>(user);
        Assert.Null(user.UserId);
        Assert.Equal("System", user.DisplayName);
    }

    [Fact]
    public void The_signed_in_user_is_the_acting_user()
    {
        var id = Guid.CreateVersion7();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "mmunnis"), new Claim(VitalsClaims.DisplayName, "Michael Munnis")],
                "Test")),
        };

        var user = new HttpCurrentUser(new HttpContextAccessor { HttpContext = context });

        Assert.Equal(id, user.UserId);
        Assert.Equal("Michael Munnis", user.DisplayName);
    }

    [Fact]
    public void An_anonymous_request_acts_as_the_system()
    {
        var user = new HttpCurrentUser(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });

        Assert.Null(user.UserId);
        Assert.Equal("System", user.DisplayName);
    }
}
```

Create `tests/Vitals.Api.Tests/AdminSeedTests.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class AdminSeedTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_admin_account_is_created_when_no_users_exist()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();

        var admin = await users.FindByNameAsync("admin");

        Assert.NotNull(admin);
        Assert.Equal("Administrator", admin.DisplayName);
        Assert.True(admin.IsActive);
        Assert.Equal([Roles.Administrator], await users.GetRolesAsync(admin));
        Assert.True(await users.CheckPasswordAsync(admin, VitalsApiFactory.AdminPassword));
    }

    [Fact]
    public async Task The_three_roles_exist()
    {
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        Assert.Equal([Roles.Administrator, Roles.Editor, Roles.Reader], await roles.Roles.Select(r => r.Name!).OrderBy(n => n).ToListAsync());
    }

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
        using var scope = factory.Services.CreateScope();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:AdminPassword"] = "Another-Pass9" }).Build();

        await IdentitySeeding.EnsureRolesAsync(scope.ServiceProvider);
        var created = await IdentitySeeding.SeedAdminAsync(scope.ServiceProvider, configuration);

        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        Assert.False(created);
        Assert.True(await users.CheckPasswordAsync((await users.FindByNameAsync("admin"))!, VitalsApiFactory.AdminPassword));
        Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>().Roles.CountAsync());
    }

    [Fact]
    public async Task Without_a_password_no_account_is_created()
    {
        using var scope = factory.With(("Seed:AdminPassword", "")).Services.CreateScope();

        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().Users.CountAsync());
    }

    [Fact]
    public void A_rejected_password_stops_startup_with_identitys_messages()
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Seed:AdminPassword", "short")).CreateClient());

        Assert.StartsWith("Seed:AdminPassword was rejected. Passwords must be at least 6 characters.", error.Message, StringComparison.Ordinal);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `error CS0234: The type or namespace name 'Auth' does not exist in the namespace 'Vitals.Api'` (the build fails).

- [ ] **Step 3: Roles, policies and the signed-in user**

Create `src/Vitals.Api/Auth/Roles.cs`:

```csharp
namespace Vitals.Api.Auth;

/// <summary>
/// The three roles (spec 6). Editor implies Reader and Administrator implies Editor: the policies encode this, so a
/// user needs only the highest role they hold. Names are compared ignoring case and stored with this spelling.
/// </summary>
public static class Roles
{
    public const string Reader = "Reader";
    public const string Editor = "Editor";
    public const string Administrator = "Administrator";

    private static readonly string[] Hierarchy = [Reader, Editor, Administrator];

    /// <summary>Lowest to highest.</summary>
    public static IReadOnlyList<string> All => Hierarchy;

    /// <summary>The role's own spelling, or null when <paramref name="name"/> is not a role.</summary>
    public static string? Canonical(string? name) =>
        Hierarchy.FirstOrDefault(role => string.Equals(role, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Assigned roles in hierarchy order, each once, in their own spelling. Unknown names are dropped.</summary>
    public static IReadOnlyList<string> Ordered(IEnumerable<string?> assigned)
    {
        var known = assigned.Select(Canonical).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return Hierarchy.Where(known.Contains).ToList();
    }

    /// <summary>Every role the assigned ones grant, lowest first: Administrator gives all three.</summary>
    public static IReadOnlyList<string> Effective(IEnumerable<string?> assigned)
    {
        var ordered = Ordered(assigned);
        return ordered.Count == 0 ? [] : Hierarchy.Take(Array.IndexOf(Hierarchy, ordered[^1]) + 1).ToList();
    }
}

/// <summary>Authorization policies (spec 6). Every /api/v1 endpoint needs at least CanRead, except the three anonymous ones.</summary>
public static class Policies
{
    public const string CanRead = "CanRead";
    public const string CanEdit = "CanEdit";
    public const string CanAdminister = "CanAdminister";
}
```

Create `src/Vitals.Api/Auth/HttpCurrentUser.cs`:

```csharp
using System.Security.Claims;
using Vitals.Data;

namespace Vitals.Api.Auth;

/// <summary>Claim types VITALS adds to the sign-in cookie.</summary>
public static class VitalsClaims
{
    public const string DisplayName = "vitals:display_name";
}

/// <summary>
/// The signed-in user of the current request, for the domain services (CreatedBy, UpdatedBy). Outside a request, or
/// for an anonymous one, it is <see cref="SystemUser"/>: the application acting on its own behalf.
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId => Principal is { } user && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string DisplayName => Principal switch
    {
        null => SystemUser.Instance.DisplayName,
        var user when user.FindFirstValue(VitalsClaims.DisplayName) is { Length: > 0 } name => name,
        var user => user.Identity?.Name ?? SystemUser.Instance.DisplayName,
    };

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;
}
```

Create `src/Vitals.Api/Auth/VitalsSignInManager.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>
/// Identity's sign-in manager, refusing users who are no longer active on every request. Sign-in checks
/// <see cref="VitalsUser.IsActive"/> only after the password (AuthEndpoints), so failed guesses against a deactivated
/// account count towards its lockout like any other.
/// </summary>
public sealed class VitalsSignInManager(
    UserManager<VitalsUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<VitalsUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<VitalsUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<VitalsUser> confirmation)
    : SignInManager<VitalsUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    /// <summary>The cookie check that runs on every request: the user must still exist, be active and have the same security stamp.</summary>
    public override async Task<VitalsUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal) =>
        await base.ValidateSecurityStampAsync(principal) is { IsActive: true } user ? user : null;
}

/// <summary>Adds the display name to the signed-in principal, for <see cref="HttpCurrentUser"/>.</summary>
public sealed class VitalsClaimsPrincipalFactory(
    UserManager<VitalsUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<VitalsUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(VitalsUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(VitalsClaims.DisplayName, user.DisplayName));
        return identity;
    }
}
```

- [ ] **Step 4: Register Identity, the cookie and the policies**

Create `src/Vitals.Api/Auth/AuthSetup.cs`:

```csharp
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Vitals.Api.Hosting;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

public enum AuthMode
{
    Local,
    Sso,
    Hybrid,
}

public static class AuthSetup
{
    public const string ModeKey = "Auth:Mode";
    public const string AuthCookieName = "VITALS.Auth";
    public const string AntiforgeryCookieName = "VITALS.Antiforgery";
    public const int MaxFailedSignIns = 5;
    public static readonly TimeSpan LockoutLength = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan SessionLength = TimeSpan.FromHours(8);

    /// <summary>Reads Auth:Mode (Local when missing; names ignore case).</summary>
    public static AuthMode ReadMode(IConfiguration configuration)
    {
        var value = configuration[ModeKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return AuthMode.Local;
        }

        var name = Enum.GetNames<AuthMode>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new InvalidOperationException($"{ModeKey} must be Local, Sso or Hybrid, not '{value}'.")
            : Enum.Parse<AuthMode>(name);
    }

    /// <summary>
    /// Local accounts with ASP.NET Core Identity, the sign-in cookie, the roles' policies and the signed-in
    /// <see cref="ICurrentUser"/> (spec 6). Call before <see cref="DatabaseSetup.AddVitalsDatabase"/>.
    /// </summary>
    public static WebApplicationBuilder AddVitalsAuth(this WebApplicationBuilder builder)
    {
        var mode = ReadMode(builder.Configuration);
        if (mode != AuthMode.Local)
        {
            throw new InvalidOperationException(
                $"{ModeKey} is {mode}, but single sign-on is not available yet (it arrives with sub-project 6). Set {ModeKey} to Local.");
        }

        var services = builder.Services;

        // Development may run over plain HTTP (the http launch profile); everywhere else cookies are HTTPS-only.
        var secure = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        services.AddHttpContextAccessor();
        services.AddSingleton<ICurrentUser, HttpCurrentUser>();

        services.AddIdentityCore<VitalsUser>(options =>
            {
                options.Stores.MaxLengthForKeys = ColumnLengths.IdentityKey;
                options.Lockout.MaxFailedAccessAttempts = MaxFailedSignIns;
                options.Lockout.DefaultLockoutTimeSpan = LockoutLength;
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<VitalsDbContext>()
            .AddSignInManager<VitalsSignInManager>()
            .AddClaimsPrincipalFactory<VitalsClaimsPrincipalFactory>()
            .AddDefaultTokenProviders();

        // The cookie is checked against the database on every request: a deactivated user, a reset password or
        // changed roles take effect on the user's next request.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        // Identity's cookie schemes: the application cookie, plus the ones Identity signs out of when a cookie is rejected.
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = AuthCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = secure;
            options.ExpireTimeSpan = SessionLength;
            options.SlidingExpiration = true;

            // An API answers 401 and 403; it never redirects to a sign-in page.
            options.Events.OnRedirectToLogin = context => StatusAsync(context.Response, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => StatusAsync(context.Response, StatusCodes.Status403Forbidden);
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.CanRead, policy => policy.RequireRole(Roles.Reader, Roles.Editor, Roles.Administrator))
            .AddPolicy(Policies.CanEdit, policy => policy.RequireRole(Roles.Editor, Roles.Administrator))
            .AddPolicy(Policies.CanAdminister, policy => policy.RequireRole(Roles.Administrator));

        // Tests never write keys to the developer's profile.
        if (builder.Environment.IsEnvironment(DatabaseSetup.TestingEnvironment))
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
        }

        return builder;
    }

    private static Task StatusAsync(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
```

- [ ] **Step 5: Seed the roles and the admin account at startup**

Create `src/Vitals.Api/Auth/IdentitySeeding.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>The roles, and the first administrator account (spec 7). Both run at every startup and do nothing when done.</summary>
public static class IdentitySeeding
{
    public const string AdminPasswordKey = "Seed:AdminPassword";
    public const string AdminUserName = "admin";
    public const string AdminDisplayName = "Administrator";
    public const string LoggerName = "Vitals.Api.Seeding";

    /// <summary>Creates any of the three roles that is missing.</summary>
    public static async Task EnsureRolesAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var name in Roles.All)
        {
            if (!await roles.RoleExistsAsync(name))
            {
                ThrowIfFailed(await roles.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.CreateVersion7() }), $"The {name} role could not be created.");
            }
        }
    }

    /// <summary>
    /// Creates <c>admin</c> as an Administrator when no users exist and Seed:AdminPassword is set. A password that
    /// Identity rejects stops startup with Identity's messages. Without the setting nothing is created, and a warning
    /// says so. Returns true when the account was created.
    /// </summary>
    public static async Task<bool> SeedAdminAsync(IServiceProvider services, IConfiguration configuration)
    {
        var users = services.GetRequiredService<UserManager<VitalsUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        if (await users.Users.AnyAsync())
        {
            return false;
        }

        var password = configuration[AdminPasswordKey];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No users exist and {Setting} is not set, so no administrator account was created.", AdminPasswordKey);
            return false;
        }

        var db = services.GetRequiredService<VitalsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var admin = new VitalsUser(AdminUserName) { DisplayName = AdminDisplayName };
        ThrowIfFailed(await users.CreateAsync(admin, password), $"{AdminPasswordKey} was rejected.");
        ThrowIfFailed(await users.AddToRoleAsync(admin, Roles.Administrator), "The administrator account could not be given the Administrator role.");
        await transaction.CommitAsync();
        logger.LogInformation("Created the administrator account '{UserName}'.", AdminUserName);
        return true;
    }

    private static void ThrowIfFailed(IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{message} {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }
}
```

Replace `src/Vitals.Api/Hosting/StartupWork.cs` with:

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Data;

namespace Vitals.Api.Hosting;

public static class StartupWork
{
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the database (kept alive when in memory, its folder
    /// created when it is a SQLite file), migrations, the roles, then the admin account. The secret key (Phase 4) and
    /// reference and sample data (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
    {
        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
        await IdentitySeeding.EnsureRolesAsync(services);
        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
    }

    private static void CreateDatabaseFolder(IConfiguration configuration)
    {
        if (VitalsDbOptions.ReadProvider(configuration) != DatabaseProvider.Sqlite)
        {
            return;
        }

        var builder = new SqliteConnectionStringBuilder(VitalsDbOptions.ReadConnectionString(configuration));
        if (!DatabaseSetup.IsInMemory(builder) && Path.GetDirectoryName(builder.DataSource) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }
    }
}
```

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Scalar.AspNetCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Core;
using Vitals.Core.Fields;

// Settings are never null in a field definition's schema, so the root is a plain "object".
var schemaOptions = new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true };

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Phase 3 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

var api = app.MapGroup("/api/v1");

api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
    .WithName("GetHealth")
    .WithTags("System")
    .WithSummary("Reports that the API is running.");

// The registry never changes after startup, so the summaries (and their schemas) are built once.
var fieldTypes = app.Services.GetRequiredService<FieldTypeRegistry>().All
    .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
    .Select(t => new FieldTypeSummary(
        t.Key,
        t.DisplayName,
        t.Description,
        t.IsSensitive,
        t.IsScalar,
        JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType, schemaOptions)))
    .ToList();

api.MapGet("/field-types", () => TypedResults.Ok(fieldTypes))
    .WithName("ListFieldTypes")
    .WithTags("Fields")
    .WithSummary("Lists the field types available to templates and records.");

app.Run();

public partial class Program;
```

Replace `src/Vitals.Api/appsettings.json` with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Database": {
    "Provider": "Sqlite"
  },
  "Auth": {
    "Mode": "Local"
  }
}
```

Replace `src/Vitals.Api/appsettings.Development.json` with (`Vitals-Admin-1` satisfies Identity's default rules: six characters or more, a digit, a lower-case and an upper-case letter and a symbol; the README documents it in Task 13):

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
    }
  },
  "ConnectionStrings": {
    "Vitals": "Data Source=App_Data/vitals.dev.db"
  },
  "Seed": {
    "AdminPassword": "Vitals-Admin-1"
  }
}
```

- [ ] **Step 6: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 54, Skipped: 0, Total: 54` (29 plus 20 setup and 5 seeding tests).

- [ ] **Step 7: Commit**

```bash
git add src/Vitals.Api/Auth/Roles.cs src/Vitals.Api/Auth/HttpCurrentUser.cs src/Vitals.Api/Auth/VitalsSignInManager.cs src/Vitals.Api/Auth/AuthSetup.cs src/Vitals.Api/Auth/IdentitySeeding.cs src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/Program.cs src/Vitals.Api/appsettings.json src/Vitals.Api/appsettings.Development.json tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs tests/Vitals.Api.Tests/AuthSetupTests.cs tests/Vitals.Api.Tests/AdminSeedTests.cs
git commit -m "feat(api): Identity, roles and policies, the signed-in user and the admin account

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: Antiforgery, sign-in, sign-out and `GET me`; every endpoint needs a reader

Spec 5 and 6: cookie sign-in with an antiforgery token on every unsafe request, `auth/login` included. The `/api/v1` group now requires `CanRead` and carries the antiforgery filter; `health`, `auth/antiforgery` and `auth/login` opt out of the role check (Decision 19). Signing out renews the user's security stamp, which ends every session of that user (Decision 14). Health and field types move out of `Program.cs` into `SystemEndpoints`. `ApiSession` is the tests' browser: it keeps cookies on `https://localhost` and copies `XSRF-TOKEN` into `X-XSRF-TOKEN` like Angular.

**Files:**
- Create: `src/Vitals.Api/Auth/Antiforgery.cs`, `src/Vitals.Api/Endpoints/SystemEndpoints.cs`, `src/Vitals.Api/Endpoints/AuthEndpoints.cs`
- Modify: `src/Vitals.Api/Auth/AuthSetup.cs`, `src/Vitals.Api/Contracts.cs`, `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/Support/ApiSession.cs`, `tests/Vitals.Api.Tests/AuthTests.cs`, `tests/Vitals.Api.Tests/RoleTests.cs`; rewrite `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/Support/ApiSession.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace Vitals.Api.Tests.Support;

/// <summary>
/// A browser-like client over HTTPS: it keeps cookies and, like Angular, copies the XSRF-TOKEN cookie into the
/// X-XSRF-TOKEN header of every unsafe request (unless <see cref="SendXsrfHeader"/> is off).
/// </summary>
public sealed class ApiSession
{
    public static readonly Uri BaseAddress = new("https://localhost");

    public ApiSession(WebApplicationFactory<Program> factory)
    {
        Client = factory.CreateDefaultClient(BaseAddress, new XsrfHeaderHandler(this), new CookieContainerHandler(Cookies));
    }

    public HttpClient Client { get; }

    public CookieContainer Cookies { get; } = new();

    public bool SendXsrfHeader { get; set; } = true;

    public string? XsrfToken => Cookies.GetCookies(BaseAddress)["XSRF-TOKEN"]?.Value;

    /// <summary>A session that has fetched its antiforgery token, as the client does at startup.</summary>
    public static async Task<ApiSession> StartAsync(WebApplicationFactory<Program> factory)
    {
        var session = new ApiSession(factory);
        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        return session;
    }

    /// <summary>A started session, signed in.</summary>
    public static async Task<ApiSession> SignInAsync(WebApplicationFactory<Program> factory, string userName, string password)
    {
        var session = await StartAsync(factory);
        var response = await session.LoginAsync(userName, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return session;
    }

    public static Task<ApiSession> AdminAsync(WebApplicationFactory<Program> factory) => SignInAsync(factory, "admin", VitalsApiFactory.AdminPassword);

    public Task<HttpResponseMessage> LoginAsync(string userName, string password) =>
        Client.PostAsJsonAsync("/api/v1/auth/login", new { userName, password });

    private sealed class XsrfHeaderHandler(ApiSession session) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var safe = request.Method == HttpMethod.Get || request.Method == HttpMethod.Head || request.Method == HttpMethod.Options;
            if (!safe && session.SendXsrfHeader && session.XsrfToken is { } token)
            {
                request.Headers.Add("X-XSRF-TOKEN", token);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
```

Create `tests/Vitals.Api.Tests/AuthTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class AuthTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_antiforgery_endpoint_sets_a_script_readable_token_cookie()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/auth/antiforgery");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        var token = Assert.Single(cookies, c => c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        Assert.DoesNotContain("httponly", token, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", token, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", token, StringComparison.OrdinalIgnoreCase);
        var cookieToken = Assert.Single(cookies, c => c.StartsWith("VITALS.Antiforgery=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookieToken, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_without_an_antiforgery_token_is_refused()
    {
        var withoutCookie = await new ApiSession(factory).LoginAsync("admin", VitalsApiFactory.AdminPassword);
        var session = await ApiSession.StartAsync(factory);
        session.SendXsrfHeader = false;
        var withoutHeader = await session.LoginAsync("admin", VitalsApiFactory.AdminPassword);

        foreach (var response in new[] { withoutCookie, withoutHeader })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(AntiforgeryFilter.Title, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        }
    }

    [Fact]
    public async Task The_seeded_administrator_signs_in_and_reads_who_they_are()
    {
        var session = await ApiSession.StartAsync(factory);

        var login = await session.LoginAsync("admin", VitalsApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var authCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("VITALS.Auth=", StringComparison.Ordinal));
        Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", authCookie, StringComparison.OrdinalIgnoreCase);
        var me = await session.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal("admin", me!.UserName);
        Assert.Equal("Administrator", me.DisplayName);
        Assert.Equal([Roles.Reader, Roles.Editor, Roles.Administrator], me.Roles);
        var fromLogin = await login.Content.ReadFromJsonAsync<MeResponse>();
        Assert.Equal(me.Id, fromLogin!.Id);
        Assert.Equal(me.Roles, fromLogin.Roles);
    }

    [Fact]
    public async Task User_names_ignore_case_and_surrounding_spaces()
    {
        var session = await ApiSession.StartAsync(factory);

        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("  ADMIN ", VitalsApiFactory.AdminPassword)).StatusCode);
    }

    [Theory]
    [InlineData("admin", "wrong-password")]
    [InlineData("nobody", VitalsApiFactory.AdminPassword)]
    [InlineData("", "")]
    public async Task A_wrong_user_name_or_password_is_refused(string userName, string password)
    {
        var session = await ApiSession.StartAsync(factory);

        var response = await session.LoginAsync(userName, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(AuthEndpoints.IncorrectTitle, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Five_failed_sign_ins_lock_the_account_for_15_minutes()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("locked"), Roles.Reader);
        var session = await ApiSession.StartAsync(factory);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(AuthEndpoints.IncorrectTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        }

        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)));

        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByIdAsync(user.Id.ToString());
        var remaining = stored!.LockoutEnd!.Value - DateTimeOffset.UtcNow;
        Assert.InRange(remaining, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task A_deactivated_user_cannot_sign_in()
    {
        var user = await DeactivatedUserAsync();
        var session = await ApiSession.StartAsync(factory);

        Assert.Equal(AuthEndpoints.InactiveTitle, await TitleAsync(await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)));
        Assert.Equal(AuthEndpoints.IncorrectTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
    }

    [Fact]
    public async Task Failed_sign_ins_lock_a_deactivated_account_too()
    {
        var user = await DeactivatedUserAsync();
        var session = await ApiSession.StartAsync(factory);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(AuthEndpoints.IncorrectTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        }

        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)));
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var session = await ApiSession.AdminAsync(factory);

        var logout = await session.Client.PostAsync("/api/v1/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Signing_out_ends_every_session_of_the_user()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("twice"), Roles.Reader);
        var laptop = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var phone = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.NoContent, (await laptop.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Login_and_logout_responses_carry_a_token_for_the_new_identity()
    {
        var session = await ApiSession.StartAsync(factory);
        var anonymousToken = session.XsrfToken;

        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
        var signedInToken = session.XsrfToken;
        Assert.NotEqual(anonymousToken, signedInToken);

        // The token issued before sign-in belongs to the anonymous user and no longer counts.
        using (var stale = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout"))
        {
            session.SendXsrfHeader = false;
            stale.Headers.Add("X-XSRF-TOKEN", anonymousToken);
            Assert.Equal(HttpStatusCode.BadRequest, (await session.Client.SendAsync(stale)).StatusCode);
            session.SendXsrfHeader = true;
        }

        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);
        Assert.NotEqual(signedInToken, session.XsrfToken);
        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
    }

    [Fact]
    public async Task Me_needs_a_signed_in_user()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.False(response.Headers.Contains("Location"));
    }

    private async Task<VitalsUser> DeactivatedUserAsync()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("inactive"), Roles.Reader);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        var stored = await users.FindByIdAsync(user.Id.ToString());
        stored!.IsActive = false;
        Assert.True((await users.UpdateAsync(stored)).Succeeded);
        return stored;
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;
    }
}
```

Create `tests/Vitals.Api.Tests/RoleTests.cs`:

```csharp
using System.Net;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class RoleTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/field-types")]
    public async Task Anonymous_requests_get_401(string path)
    {
        var response = await new ApiSession(factory).Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Readers_and_editors_can_read()
    {
        foreach (var role in new[] { Roles.Reader, Roles.Editor })
        {
            var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName(role), role);
            var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

            Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/field-types")).StatusCode);
        }
    }

    [Fact]
    public async Task A_user_without_a_role_is_signed_in_but_forbidden()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("norole"));
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/v1/field-types")).StatusCode);
    }

    [Fact]
    public async Task Health_antiforgery_and_login_are_open_to_everyone()
    {
        var session = new ApiSession(factory);

        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
    }
}
```

Replace `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs` with (field types now need a signed-in reader):

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class FoundationEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Development, with an in-memory database instead of the developer's file.</summary>
    private WebApplicationFactory<Program> Development => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
    });

    [Fact]
    public async Task Health_reports_ok_to_anyone()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthResponse>("/api/v1/health");
        Assert.Equal("ok", health!.Status);
    }

    [Fact]
    public async Task Field_types_need_a_signed_in_user()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/field-types");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Field_types_lists_every_registered_type()
    {
        var types = await (await ReaderAsync()).Client.GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.Equal(17, types!.Count);
        Assert.Contains(types, t => t.Key == "secret" && t.IsSensitive);
        var list = types.Single(t => t.Key == "list");
        Assert.NotNull(list.SettingsSchema["properties"]?["itemType"]);
        Assert.Equal("object", list.SettingsSchema["type"]?.GetValue<string>());
        Assert.False(list.SettingsSchema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Every_settings_schema_is_a_closed_object()
    {
        var types = await (await ReaderAsync()).Client.GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.All(types!, t =>
        {
            Assert.Equal("object", t.SettingsSchema["type"]?.GetValue<string>());
            Assert.False(t.SettingsSchema["additionalProperties"]!.GetValue<bool>());
        });
    }

    [Fact]
    public async Task OpenApi_document_is_published_in_development()
    {
        var response = await Development.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("/api/v1/field-types", document, StringComparison.Ordinal);
        Assert.Contains("\"System\"", document, StringComparison.Ordinal);
        Assert.Contains("\"Fields\"", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scalar_reference_is_served_in_development()
    {
        var response = await Development.CreateClient().GetAsync("/scalar/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_api_route_returns_a_problem_details_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/nope");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_wrong_method_returns_a_problem_details_405()
    {
        var response = await factory.CreateClient().PostAsync("/api/v1/health", content: null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<ApiSession> ReaderAsync()
    {
        var reader = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        return await ApiSession.SignInAsync(factory, reader.UserName!, VitalsApiFactory.UserPassword);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `error CS0234: The type or namespace name 'Endpoints' does not exist in the namespace 'Vitals.Api'` (the build fails).

- [ ] **Step 3: The antiforgery token and its filter**

Create `src/Vitals.Api/Auth/Antiforgery.cs`:

```csharp
using Microsoft.AspNetCore.Antiforgery;

namespace Vitals.Api.Auth;

/// <summary>
/// Antiforgery for a cookie-authenticated JSON API (spec 5), in the shape Angular's built-in XSRF support expects:
/// GET auth/antiforgery puts the request token in the XSRF-TOKEN cookie (readable by scripts), and every unsafe
/// request sends it back in the X-XSRF-TOKEN header. The matching cookie token is HttpOnly. Tokens are bound to the
/// signed-in user, so login and logout responses carry a fresh XSRF-TOKEN cookie (and the client may fetch one again).
/// </summary>
public static class AntiforgeryTokens
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-XSRF-TOKEN";

    /// <summary>Issues a request token for <see cref="HttpContext.User"/> as it is now, in the XSRF-TOKEN cookie.</summary>
    public static void Issue(HttpContext context)
    {
        var tokens = context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context);
        context.Response.Cookies.Append(CookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }
}

/// <summary>Refuses unsafe requests (anything but GET, HEAD, OPTIONS and TRACE) without a valid antiforgery token.</summary>
public sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public const string Title = "The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        var safe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);
        if (!safe && !await antiforgery.IsRequestValidAsync(context.HttpContext))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: Title);
        }

        return await next(context);
    }
}
```

In `src/Vitals.Api/Auth/AuthSetup.cs`, replace:

```csharp
    /// Local accounts with ASP.NET Core Identity, the sign-in cookie, the roles' policies and the signed-in
    /// <see cref="ICurrentUser"/> (spec 6). Call before <see cref="DatabaseSetup.AddVitalsDatabase"/>.
```

with:

```csharp
    /// Local accounts with ASP.NET Core Identity, the sign-in cookie, the roles' policies, antiforgery and the signed-in
    /// <see cref="ICurrentUser"/> (spec 5 and 6). Call before <see cref="DatabaseSetup.AddVitalsDatabase"/>.
```

In `src/Vitals.Api/Auth/AuthSetup.cs`, replace:

```csharp
        // Tests never write keys to the developer's profile.
```

with:

```csharp
        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryTokens.HeaderName;
            options.Cookie.Name = AntiforgeryCookieName;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = secure;
        });

        // Tests never write keys to the developer's profile.
```

- [ ] **Step 4: The endpoints**

In `src/Vitals.Api/Contracts.cs`, replace:

```csharp
public sealed record FieldTypeSummary(string Key, string DisplayName, string Description, bool IsSensitive, bool IsScalar, JsonNode SettingsSchema);
```

with:

```csharp
public sealed record FieldTypeSummary(string Key, string DisplayName, string Description, bool IsSensitive, bool IsScalar, JsonNode SettingsSchema);

public sealed record LoginRequest
{
    public required string UserName { get; init; }

    public required string Password { get; init; }
}

/// <param name="Roles">Every role the user has, including the ones their highest role implies (an Administrator is also an Editor and a Reader), lowest first.</param>
public sealed record MeResponse(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles);
```

Create `src/Vitals.Api/Endpoints/SystemEndpoints.cs`:

```csharp
using System.Text.Json.Schema;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;

namespace Vitals.Api.Endpoints;

public static class SystemEndpoints
{
    // Settings are never null in a field definition's schema, so the root is a plain "object".
    private static readonly JsonSchemaExporterOptions SchemaOptions = new() { TreatNullObliviousAsNonNullable = true };

    public static RouteGroupBuilder MapSystemEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
            .AllowAnonymous()
            .WithName("GetHealth")
            .WithTags("System")
            .WithSummary("Reports that the API is running.");

        // The registry never changes after startup, so the summaries (and their schemas) are built once.
        var fieldTypes = ((IEndpointRouteBuilder)api).ServiceProvider.GetRequiredService<FieldTypeRegistry>().All
            .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(t => new FieldTypeSummary(
                t.Key,
                t.DisplayName,
                t.Description,
                t.IsSensitive,
                t.IsScalar,
                JsonSchemaExporter.GetJsonSchemaAsNode(FieldSettings.SerializerOptions, t.SettingsType, SchemaOptions)))
            .ToList();

        api.MapGet("/field-types", () => TypedResults.Ok(fieldTypes))
            .WithName("ListFieldTypes")
            .WithTags("Fields")
            .WithSummary("Lists the field types available to templates and records.");

        return api;
    }
}
```

Create `src/Vitals.Api/Endpoints/AuthEndpoints.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Data.Entities;

namespace Vitals.Api.Endpoints;

public static class AuthEndpoints
{
    public const string IncorrectTitle = "The user name or password is incorrect.";
    public const string LockedOutTitle = "This account is locked after too many failed sign-ins. Try again in 15 minutes, or ask an administrator to reset the password.";
    public const string InactiveTitle = "This account is deactivated. Ask an administrator to activate it.";

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/antiforgery", (HttpContext context) =>
            {
                AntiforgeryTokens.Issue(context);
                return TypedResults.NoContent();
            })
            .AllowAnonymous()
            .WithName("GetAntiforgeryToken")
            .WithSummary("Sets the XSRF-TOKEN cookie. Send its value in the X-XSRF-TOKEN header on every POST, PUT and DELETE.");

        auth.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("Signs in with a user name and password. The response carries a new XSRF-TOKEN cookie.");

        auth.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("Signs out of every session. The response carries a new XSRF-TOKEN cookie.");

        var me = api.MapGroup("/me").WithTags("Me");

        me.MapGet("", GetMeAsync)
            .WithName("GetMe")
            .WithSummary("The signed-in user, with every role they have.");

        return api;
    }

    private static async Task<Results<Ok<MeResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        HttpContext context,
        UserManager<VitalsUser> users,
        SignInManager<VitalsUser> signIn)
    {
        var user = string.IsNullOrWhiteSpace(request.UserName) ? null : await users.FindByNameAsync(request.UserName.Trim());
        if (user is null || string.IsNullOrEmpty(request.Password))
        {
            return Refused(IncorrectTitle);
        }

        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return Refused(LockedOutTitle);
        }

        if (!result.Succeeded)
        {
            return Refused(IncorrectTitle);
        }

        // Only someone who knows the password learns that the account is deactivated.
        if (!user.IsActive)
        {
            return Refused(InactiveTitle);
        }

        await signIn.SignInAsync(user, isPersistent: false);

        // The antiforgery token is bound to the user, so issue one for the user who just signed in.
        context.User = await signIn.CreateUserPrincipalAsync(user);
        AntiforgeryTokens.Issue(context);
        return TypedResults.Ok(await MeAsync(users, user));
    }

    private static async Task<NoContent> LogoutAsync(HttpContext context, UserManager<VitalsUser> users, SignInManager<VitalsUser> signIn)
    {
        // A new security stamp ends every session of this user. The cookie is renewed on every response, so without it
        // a request still in flight could hand the browser a valid cookie again after it signed out.
        if (await users.GetUserAsync(context.User) is { } user)
        {
            await users.UpdateSecurityStampAsync(user);
        }

        await signIn.SignOutAsync();
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        AntiforgeryTokens.Issue(context);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> GetMeAsync(HttpContext context, UserManager<VitalsUser> users) =>
        await users.GetUserAsync(context.User) is { } user
            ? TypedResults.Ok(await MeAsync(users, user))
            : TypedResults.Unauthorized();

    private static async Task<MeResponse> MeAsync(UserManager<VitalsUser> users, VitalsUser user) =>
        new(user.Id, user.UserName!, user.DisplayName, Roles.Effective(await users.GetRolesAsync(user)));

    private static ProblemHttpResult Refused(string title) => TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: title);
}
```

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using Scalar.AspNetCore;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Task 10 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Every endpoint needs at least CanRead and, for POST, PUT and DELETE, the antiforgery token. Health, the token
// itself and login are open to anonymous users.
var api = app.MapGroup("/api/v1")
    .RequireAuthorization(Policies.CanRead)
    .AddEndpointFilter<AntiforgeryFilter>();

api.MapSystemEndpoints();
api.MapAuthEndpoints();

app.Run();

public partial class Program;
```

- [ ] **Step 5: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 74, Skipped: 0, Total: 74` (54, plus 14 sign-in tests, 5 role tests and the new field-types test).

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Auth/Antiforgery.cs src/Vitals.Api/Auth/AuthSetup.cs src/Vitals.Api/Contracts.cs src/Vitals.Api/Endpoints/SystemEndpoints.cs src/Vitals.Api/Endpoints/AuthEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/Support/ApiSession.cs tests/Vitals.Api.Tests/AuthTests.cs tests/Vitals.Api.Tests/RoleTests.cs tests/Vitals.Api.Tests/FoundationEndpointsTests.cs
git commit -m "feat(api): sign-in, sign-out and me, with antiforgery on every change and a reader role on every endpoint

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: `GET` and `PUT me/preferences`

The endpoints hand the signed-in user's id to `UserPreferencesService` (Task 3) and map its result with `ApiResults` (Task 5). The concurrency test runs reads and first saves from several users at once, which exercises both the shared-cache database and the service's first-save race.

**Files:**
- Modify: `src/Vitals.Api/Endpoints/AuthEndpoints.cs`
- Test: `tests/Vitals.Api.Tests/PreferencesTests.cs`, `tests/Vitals.Api.Tests/RoleTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/PreferencesTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class PreferencesTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_new_user_gets_the_default_preferences()
    {
        var session = await ReaderAsync();

        var preferences = await session.Client.GetStringAsync("/api/v1/me/preferences");

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", preferences);
    }

    [Fact]
    public async Task Preferences_round_trip_with_unknown_keys_kept()
    {
        var session = await ReaderAsync();
        const string sent = """{"theme":"dark","pageSizes":{"systems":50},"sidebar":{"collapsed":true}}""";

        var put = await session.Client.PutAsync("/api/v1/me/preferences", Json(sent));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(sent, await put.Content.ReadAsStringAsync());
        Assert.Equal(sent, await session.Client.GetStringAsync("/api/v1/me/preferences"));
    }

    [Fact]
    public async Task Each_user_has_their_own_preferences()
    {
        var first = await ReaderAsync();
        var second = await ReaderAsync();

        await first.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"light"}"""));

        Assert.Equal("""{"theme":"system","pageSizes":{}}""", await second.Client.GetStringAsync("/api/v1/me/preferences"));
    }

    [Fact]
    public async Task Invalid_preferences_are_a_validation_problem_keyed_by_path()
    {
        var session = await ReaderAsync();

        var response = await session.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"blue","pageSizes":{"systems":500}}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Choose system, light or dark."], problem!.Errors["theme"]);
        Assert.Equal(["Use a page size from 1 to 200."], problem.Errors["pageSizes.systems"]);
        Assert.Equal("""{"theme":"system","pageSizes":{}}""", await session.Client.GetStringAsync("/api/v1/me/preferences"));
    }

    [Fact]
    public async Task Saving_preferences_needs_the_antiforgery_token()
    {
        var session = await ReaderAsync();
        session.SendXsrfHeader = false;

        var response = await session.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_reads_and_saves_all_succeed()
    {
        var sessions = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ReaderAsync()));

        var responses = await Task.WhenAll(sessions.SelectMany(session => Enumerable.Range(0, 5).Select(i => Task.Run(() => i % 2 == 0
            ? session.Client.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "dark", pageSizes = new { systems = 10 + i } })
            : session.Client.GetAsync("/api/v1/me/preferences")))));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    private async Task<ApiSession> ReaderAsync()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        return await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");
}
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/field-types")]
```

with:

```csharp
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/me/preferences")]
    [InlineData("/api/v1/field-types")]
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 7, Passed: 74, Skipped: 0, Total: 81`. The six preferences tests and the new `Anonymous_requests_get_401` case fail: `me/preferences` does not exist yet, so every request to it gets 404.

- [ ] **Step 3: Add the endpoints**

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Data.Entities;
```

with:

```csharp
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Users;
```

In `src/Vitals.Api/Endpoints/AuthEndpoints.cs`, replace:

```csharp
            .WithSummary("The signed-in user, with every role they have.");

        return api;
```

with:

```csharp
            .WithSummary("The signed-in user, with every role they have.");

        me.MapGet("/preferences", async (ICurrentUser user, UserPreferencesService preferences, CancellationToken cancellationToken) =>
                TypedResults.Ok(await preferences.GetAsync(user.UserId!.Value, cancellationToken)))
            .WithName("GetPreferences")
            .WithSummary("The signed-in user's preferences: theme, page sizes and any keys the client stored.");

        me.MapPut("/preferences", async (JsonObject body, ICurrentUser user, UserPreferencesService preferences, CancellationToken cancellationToken) =>
                ApiResults.Ok(await preferences.UpdateAsync(user.UserId!.Value, body, cancellationToken)))
            .WithName("UpdatePreferences")
            .WithSummary("Replaces the signed-in user's preferences. Keys the server does not know are kept as sent.");

        return api;
```

`user.UserId` is never null here: the group's `CanRead` policy only lets signed-in users through.

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 81, Skipped: 0, Total: 81` (74 plus 6 preferences tests and 1 role case).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Endpoints/AuthEndpoints.cs tests/Vitals.Api.Tests/PreferencesTests.cs tests/Vitals.Api.Tests/RoleTests.cs
git commit -m "feat(api): read and save the signed-in user's preferences

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: User administration

Administrators list, create and update users and reset passwords (spec 5, Users). `UserAdministration` wraps Identity's `UserManager` in one transaction per change and returns `OperationResult<T>`, so the endpoints are one line each (Decisions 25–30). Updates run one at a time, so the last-administrator rule also holds when two administrators demote each other at the same moment (Decision 28).

**Files:**
- Create: `src/Vitals.Api/Users/UserAdministration.cs`, `src/Vitals.Api/Endpoints/UserEndpoints.cs`
- Modify: `src/Vitals.Api/Contracts.cs`, `src/Vitals.Api/Program.cs`
- Test: `tests/Vitals.Api.Tests/UserAdministrationTests.cs`, `tests/Vitals.Api.Tests/RoleTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/UserAdministrationTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Api.Users;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Tests;

public class UserAdministrationTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_administrator_creates_a_user_who_can_then_sign_in()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var userName = FactoryExtensions.NewUserName("editor");

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new
        {
            userName,
            displayName = "Dana Editor",
            password = VitalsApiFactory.UserPassword,
            roles = new[] { "editor" },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<UserSummary>();
        Assert.Equal($"/api/v1/users/{created!.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal([Roles.Editor], created.Roles);
        Assert.True(created.IsActive);
        Assert.Equal("Dana Editor", (await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{created.Id}"))!.DisplayName);
        var me = await (await ApiSession.SignInAsync(factory, userName, VitalsApiFactory.UserPassword)).Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal([Roles.Reader, Roles.Editor], me!.Roles);
    }

    [Fact]
    public async Task Creating_a_user_checks_every_field()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = " ", displayName = "", password = "short", roles = new[] { "Owner" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["userName", "displayName", "roles[0]", "password"], problem!.Errors.Keys);
        Assert.Equal(["Enter a user name."], problem.Errors["userName"]);
        Assert.Equal(["'Owner' is not a role. Choose Reader, Editor or Administrator."], problem.Errors["roles[0]"]);
        Assert.Contains("Passwords must be at least 6 characters.", problem.Errors["password"]);
    }

    [Fact]
    public async Task A_request_without_a_required_field_is_a_bad_request()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "noroles", displayName = "No Roles", password = VitalsApiFactory.UserPassword });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_user_name_is_a_conflict()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "ADMIN", displayName = "Second Admin", password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("A user named ADMIN already exists.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Users_are_listed_by_display_name_one_page_at_a_time()
    {
        var fresh = factory.With();
        await fresh.CreateUserAsync("carol", Roles.Reader);
        await fresh.CreateUserAsync("bob", Roles.Editor);
        var admin = await ApiSession.AdminAsync(fresh);

        var first = await admin.Client.GetFromJsonAsync<PagedResult<UserSummary>>("/api/v1/users?page=1&pageSize=2");
        var second = await admin.Client.GetFromJsonAsync<PagedResult<UserSummary>>("/api/v1/users?page=2&pageSize=2");

        Assert.Equal(3, first!.Total);
        Assert.Equal(["Administrator", "bob (test)"], first.Items.Select(u => u.DisplayName));
        Assert.Equal(["carol (test)"], second!.Items.Select(u => u.DisplayName));
        Assert.Equal([Roles.Administrator], first.Items[0].Roles);
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=201", "pageSize")]
    public async Task Paging_outside_the_limits_is_invalid(string query, string path)
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/v1/users?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([path], (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
    }

    [Fact]
    public async Task Changes_to_a_user_apply_to_their_next_request()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Renamed Reader", roles = new[] { "Editor" }, isActive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([Roles.Editor], (await response.Content.ReadFromJsonAsync<UserSummary>())!.Roles);
        var me = await session.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal("Renamed Reader", me!.DisplayName);
        Assert.Equal([Roles.Reader, Roles.Editor], me.Roles);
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
    }

    [Fact]
    public async Task The_last_active_administrator_cannot_be_demoted_or_deactivated()
    {
        var fresh = factory.With();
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

    [Fact]
    public async Task Two_administrators_demoting_each_other_at_once_leave_one_administrator()
    {
        var fresh = factory.With();
        var second = await fresh.CreateUserAsync("second-admin", Roles.Administrator);
        var firstSession = await ApiSession.AdminAsync(fresh);
        var secondSession = await ApiSession.SignInAsync(fresh, "second-admin", VitalsApiFactory.UserPassword);
        var first = await firstSession.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        var stampBefore = await AdministratorRoleStampAsync(fresh);

        var responses = await Task.WhenAll(
            Task.Run(() => firstSession.Client.PutAsJsonAsync($"/api/v1/users/{second.Id}", new { displayName = "Second", roles = new[] { "Editor" }, isActive = true })),
            Task.Run(() => secondSession.Client.PutAsJsonAsync($"/api/v1/users/{first!.Id}", new { displayName = "Administrator", roles = new[] { "Editor" }, isActive = true })));

        // The loser is refused by the rule (409), or by its own demotion if that landed before its request began (403).
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Forbidden);
        using var scope = fresh.Services.CreateScope();
        var administrators = await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().GetUsersInRoleAsync(Roles.Administrator);
        Assert.Single(administrators, u => u.IsActive);

        // Each update first writes the Administrator role row. That write is what makes updates wait for each other on
        // SQL Server; SQLite already lets only one writer through at a time.
        Assert.NotEqual(stampBefore, await AdministratorRoleStampAsync(fresh));
    }

    [Fact]
    public async Task Resetting_a_password_signs_the_user_out_and_clears_a_lockout()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("forgetful"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var other = await ApiSession.StartAsync(factory);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await other.LoginAsync(user.UserName!, "wrong-password");
        }

        var admin = await ApiSession.AdminAsync(factory);
        var response = await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Null((await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{user.Id}"))!.LockedOutUntil);
        Assert.Equal(HttpStatusCode.OK, (await other.LoginAsync(user.UserName!, "Brand-New-Pass2")).StatusCode);
    }

    [Fact]
    public async Task A_weak_new_password_is_refused()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("weak"), Roles.Reader);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "password" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Passwords must have at least one digit ('0'-'9').", (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors["newPassword"]);
    }

    [Fact]
    public async Task An_unknown_user_is_not_found()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var id = Guid.CreateVersion7();

        var get = await admin.Client.GetAsync($"/api/v1/users/{id}");
        var put = await admin.Client.PutAsJsonAsync($"/api/v1/users/{id}", new { displayName = "Nobody", roles = new[] { "Reader" }, isActive = true });
        var reset = await admin.Client.PostAsJsonAsync($"/api/v1/users/{id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        foreach (var response in new[] { get, put, reset })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(UserAdministration.NotFoundMessage, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        }
    }

    private static async Task<string?> AdministratorRoleStampAsync(WebApplicationFactory<Program> host)
    {
        using var scope = host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>().FindByNameAsync(Roles.Administrator))!.ConcurrencyStamp;
    }
}
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
using System.Net;
using Vitals.Api.Auth;
```

with:

```csharp
using System.Net;
using System.Net.Http.Json;
using Vitals.Api.Auth;
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
    [InlineData("/api/v1/field-types")]
    public async Task Anonymous_requests_get_401(string path)
```

with:

```csharp
    [InlineData("/api/v1/field-types")]
    [InlineData("/api/v1/users")]
    public async Task Anonymous_requests_get_401(string path)
```

In `tests/Vitals.Api.Tests/RoleTests.cs`, replace:

```csharp
    [Fact]
    public async Task Readers_and_editors_can_read()
```

with:

```csharp
    [Theory]
    [InlineData(Roles.Reader)]
    [InlineData(Roles.Editor)]
    public async Task Only_administrators_manage_users(string role)
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName(role), role);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/v1/users")).StatusCode);
        var create = await session.Client.PostAsJsonAsync("/api/v1/users", new { userName = "x", displayName = "X", password = "Xx-12345", roles = new[] { "Reader" } });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Readers_and_editors_can_read()
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `error CS0234: The type or namespace name 'Users' does not exist in the namespace 'Vitals.Api'` (the build fails).

- [ ] **Step 3: The DTOs**

Append to `src/Vitals.Api/Contracts.cs`, after a blank line:

```csharp
/// <param name="Roles">The roles assigned to the user, lowest first.</param>
/// <param name="LockedOutUntil">Set while too many failed sign-ins keep the user out (UTC).</param>
public sealed record UserSummary(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles, bool IsActive, DateTime? LockedOutUntil);

public sealed record CreateUserRequest
{
    public required string UserName { get; init; }

    public required string DisplayName { get; init; }

    public required string Password { get; init; }

    /// <summary>At least one of Reader, Editor and Administrator.</summary>
    public required IReadOnlyList<string> Roles { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed record UpdateUserRequest
{
    public required string DisplayName { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    public required bool IsActive { get; init; }
}

public sealed record ResetPasswordRequest
{
    public required string NewPassword { get; init; }
}
```

- [ ] **Step 4: The service and the endpoints**

Create `src/Vitals.Api/Users/UserAdministration.cs`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Users;

/// <summary>
/// Administrators manage local accounts (spec 5, Users). Users are never deleted, only deactivated, and VITALS always
/// keeps at least one active Administrator. Each change runs in one transaction, and updates run one at a time.
/// </summary>
public sealed class UserAdministration(UserManager<VitalsUser> users, VitalsDbContext db, TimeProvider time)
{
    public const int MaxPageSize = 200;
    public const int MaxUserNameLength = 256;
    public const string LastAdministratorMessage = "VITALS needs at least one active administrator. Make another user an administrator first.";
    public const string NotFoundMessage = "This user does not exist.";
    public const string ChangedMessage = "Someone else changed this user. Reload and try again.";

    public async Task<OperationResult<PagedResult<UserSummary>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var errors = new List<FieldError>();
        if (page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<UserSummary>>.Invalid(errors);
        }

        // A few dozen accounts: read them all and sort in memory, so text compares the same way on every database.
        var all = await db.Users.AsNoTracking().ToListAsync(cancellationToken);
        var roles = await RolesByUserAsync(cancellationToken);
        var ordered = all
            .OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(u => u.UserName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var items = ordered
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .Select(u => Summary(u, roles.GetValueOrDefault(u.Id, [])))
            .ToList();
        return OperationResult<PagedResult<UserSummary>>.Ok(new PagedResult<UserSummary>(items, ordered.Count, page, pageSize));
    }

    public async Task<OperationResult<UserSummary>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null
            ? OperationResult<UserSummary>.NotFound(NotFoundMessage)
            : OperationResult<UserSummary>.Ok(Summary(user, await users.GetRolesAsync(user)));
    }

    public async Task<OperationResult<UserSummary>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var userName = request.UserName?.Trim() ?? string.Empty;
        var errors = new List<FieldError>();
        if (userName.Length == 0)
        {
            errors.Add(new FieldError("userName", "Enter a user name."));
        }
        else if (userName.Length > MaxUserNameLength)
        {
            errors.Add(new FieldError("userName", $"Use at most {MaxUserNameLength} characters."));
        }

        var displayName = CheckDisplayName(request.DisplayName, errors);
        var roles = CheckRoles(request.Roles, errors);
        var user = new VitalsUser(userName) { DisplayName = displayName, IsActive = request.IsActive };
        if (string.IsNullOrEmpty(request.Password))
        {
            errors.Add(new FieldError("password", "Enter a password."));
        }
        else
        {
            errors.AddRange(await PasswordErrorsAsync(user, request.Password, "password"));
        }

        if (errors.Count > 0)
        {
            return OperationResult<UserSummary>.Invalid(errors);
        }

        if (await users.FindByNameAsync(userName) is not null)
        {
            return OperationResult<UserSummary>.Conflict($"A user named {userName} already exists.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException)
        {
            // Someone created the same name since the check above, and the unique index refused this one. Any other
            // database error is rethrown, never disguised as a conflict.
            db.ChangeTracker.Clear();
            if (await users.FindByNameAsync(userName) is not null)
            {
                return OperationResult<UserSummary>.Conflict($"A user named {userName} already exists.");
            }

            throw;
        }

        if (!created.Succeeded)
        {
            return Failure<UserSummary>(created, "password", userName);
        }

        var added = await users.AddToRolesAsync(user, roles);
        if (!added.Succeeded)
        {
            return Failure<UserSummary>(added, "roles", userName);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<UserSummary>.Ok(Summary(user, roles));
    }

    public async Task<OperationResult<UserSummary>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new List<FieldError>();
        var displayName = CheckDisplayName(request.DisplayName, errors);
        var roles = CheckRoles(request.Roles, errors);
        if (errors.Count > 0)
        {
            return OperationResult<UserSummary>.Invalid(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Updates run one at a time: each first writes the Administrator role row, so a second update waits for this
        // transaction to finish. Two administrators demoting each other at the same moment then cannot both pass the
        // check below. Nothing else writes that row, and its stamp only guards edits to the role itself.
        var administrator = users.NormalizeName(Roles.Administrator);
        await db.Roles
            .Where(r => r.NormalizedName == administrator)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.ConcurrencyStamp, Guid.NewGuid().ToString()), cancellationToken);

        if (await users.FindByIdAsync(id.ToString()) is not { } user)
        {
            return OperationResult<UserSummary>.NotFound(NotFoundMessage);
        }

        var current = Roles.Ordered(await users.GetRolesAsync(user));
        var staysAdministrator = request.IsActive && roles.Contains(Roles.Administrator);
        if (user.IsActive && current.Contains(Roles.Administrator) && !staysAdministrator && !await AnotherActiveAdministratorAsync(user.Id))
        {
            return OperationResult<UserSummary>.Conflict(LastAdministratorMessage);
        }

        var deactivated = user.IsActive && !request.IsActive;
        user.DisplayName = displayName;
        user.IsActive = request.IsActive;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return Failure<UserSummary>(updated, "displayName", user.UserName!);
        }

        var removed = current.Except(roles).ToList();
        var added = roles.Except(current).ToList();
        if (removed.Count > 0 && await users.RemoveFromRolesAsync(user, removed) is { Succeeded: false } removeFailed)
        {
            return Failure<UserSummary>(removeFailed, "roles", user.UserName!);
        }

        if (added.Count > 0 && await users.AddToRolesAsync(user, added) is { Succeeded: false } addFailed)
        {
            return Failure<UserSummary>(addFailed, "roles", user.UserName!);
        }

        // A new security stamp ends the user's open sessions on their next request.
        if (deactivated)
        {
            await users.UpdateSecurityStampAsync(user);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<UserSummary>.Ok(Summary(user, roles));
    }

    /// <summary>Sets a new password, ends the user's sessions and clears any lockout.</summary>
    public async Task<OperationResult<Guid>> ResetPasswordAsync(Guid id, string? newPassword, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(newPassword))
        {
            return OperationResult<Guid>.Invalid("newPassword", "Enter a password.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await users.FindByIdAsync(id.ToString()) is not { } user)
        {
            return OperationResult<Guid>.NotFound(NotFoundMessage);
        }

        var errors = await PasswordErrorsAsync(user, newPassword, "newPassword");
        if (errors.Count > 0)
        {
            return OperationResult<Guid>.Invalid(errors);
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, newPassword);
        if (!reset.Succeeded)
        {
            return Failure<Guid>(reset, "newPassword", user.UserName!);
        }

        if (await users.SetLockoutEndDateAsync(user, null) is { Succeeded: false } unlocked)
        {
            return Failure<Guid>(unlocked, "newPassword", user.UserName!);
        }

        if (await users.ResetAccessFailedCountAsync(user) is { Succeeded: false } counted)
        {
            return Failure<Guid>(counted, "newPassword", user.UserName!);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<Guid>.Ok(user.Id);
    }

    private static string CheckDisplayName(string? value, List<FieldError> errors)
    {
        var displayName = value?.Trim() ?? string.Empty;
        if (displayName.Length == 0)
        {
            errors.Add(new FieldError("displayName", "Enter a display name."));
        }
        else if (displayName.Length > ColumnLengths.UserName)
        {
            errors.Add(new FieldError("displayName", $"Use at most {ColumnLengths.UserName} characters."));
        }

        return displayName;
    }

    private static IReadOnlyList<string> CheckRoles(IReadOnlyList<string?>? values, List<FieldError> errors)
    {
        if (values is null || values.Count == 0)
        {
            errors.Add(new FieldError("roles", "Choose at least one role."));
            return [];
        }

        for (var i = 0; i < values.Count; i++)
        {
            if (Roles.Canonical(values[i]) is null)
            {
                errors.Add(new FieldError($"roles[{i}]", $"'{values[i]}' is not a role. Choose Reader, Editor or Administrator."));
            }
        }

        return Roles.Ordered(values);
    }

    private async Task<List<FieldError>> PasswordErrorsAsync(VitalsUser user, string password, string path)
    {
        var errors = new List<FieldError>();
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, password);
            errors.AddRange(result.Errors.Select(e => new FieldError(path, e.Description)));
        }

        return errors;
    }

    private async Task<bool> AnotherActiveAdministratorAsync(Guid userId) =>
        (await users.GetUsersInRoleAsync(Roles.Administrator)).Any(u => u.IsActive && u.Id != userId);

    private async Task<Dictionary<Guid, List<string>>> RolesByUserAsync(CancellationToken cancellationToken)
    {
        var pairs = await (
                from userRole in db.UserRoles
                join role in db.Roles on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken);
        return pairs.GroupBy(p => p.UserId).ToDictionary(g => g.Key, g => g.Select(p => p.Name!).ToList());
    }

    private UserSummary Summary(VitalsUser user, IEnumerable<string> roles) => new(
        user.Id,
        user.UserName!,
        user.DisplayName,
        Roles.Ordered(roles),
        user.IsActive,
        user.LockoutEnd is { } end && end > time.GetUtcNow() ? end.UtcDateTime : null);

    /// <summary>Identity's own refusals: a duplicate name or a concurrent change is a conflict; anything else is invalid at <paramref name="path"/>.</summary>
    private static OperationResult<T> Failure<T>(IdentityResult result, string path, string userName)
        where T : notnull
    {
        var codes = result.Errors.Select(e => e.Code).ToList();
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return OperationResult<T>.Conflict($"A user named {userName} already exists.");
        }

        if (codes.Contains(nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            return OperationResult<T>.Conflict(ChangedMessage);
        }

        return OperationResult<T>.Invalid(result.Errors
            .Select(e => new FieldError(e.Code.Contains("UserName", StringComparison.Ordinal) ? "userName" : path, e.Description))
            .ToList());
    }
}
```

Create `src/Vitals.Api/Endpoints/UserEndpoints.cs`:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Users;

namespace Vitals.Api.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users").WithTags("Users").RequireAuthorization(Policies.CanAdminister);

        users.MapGet("", async (UserAdministration admin, CancellationToken cancellationToken, int page = 1, int pageSize = 25) =>
                ApiResults.Ok(await admin.ListAsync(page, pageSize, cancellationToken)))
            .WithName("ListUsers")
            .WithSummary("Lists users by display name, one page at a time.");

        users.MapGet("/{id:guid}", async (Guid id, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.GetAsync(id, cancellationToken)))
            .WithName("GetUser")
            .WithSummary("One user.");

        users.MapPost("", async (CreateUserRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Created(await admin.CreateAsync(request, cancellationToken), user => $"/api/v1/users/{user.Id}"))
            .WithName("CreateUser")
            .WithSummary("Creates a local account.");

        users.MapPut("/{id:guid}", async (Guid id, UpdateUserRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.Ok(await admin.UpdateAsync(id, request, cancellationToken)))
            .WithName("UpdateUser")
            .WithSummary("Changes a user's display name, roles and whether they can sign in. The last active administrator cannot be removed.");

        users.MapPost("/{id:guid}/reset-password", async (Guid id, ResetPasswordRequest request, UserAdministration admin, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await admin.ResetPasswordAsync(id, request.NewPassword, cancellationToken)))
            .WithName("ResetPassword")
            .WithSummary("Sets a new password, signs the user out everywhere and clears a lockout.");

        return api;
    }
}
```

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using Scalar.AspNetCore;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Users;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Task 10 opens these to Administrators outside Development (spec section 3).
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Every endpoint needs at least CanRead and, for POST, PUT and DELETE, the antiforgery token. Health, the token
// itself and login are open to anonymous users.
var api = app.MapGroup("/api/v1")
    .RequireAuthorization(Policies.CanRead)
    .AddEndpointFilter<AntiforgeryFilter>();

api.MapSystemEndpoints();
api.MapAuthEndpoints();
api.MapUserEndpoints();

app.Run();

public partial class Program;
```

- [ ] **Step 5: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 99, Skipped: 0, Total: 99` (81, plus 15 user tests and 3 role cases).

- [ ] **Step 6: Commit**

```bash
git add src/Vitals.Api/Contracts.cs src/Vitals.Api/Users/UserAdministration.cs src/Vitals.Api/Endpoints/UserEndpoints.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/UserAdministrationTests.cs tests/Vitals.Api.Tests/RoleTests.cs
git commit -m "feat(api): administrators manage users, and VITALS keeps an active administrator

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: The API reference: open in Development, administrators elsewhere

Spec 3: Scalar and the OpenAPI document are enabled in Development, and for Administrators only in other environments (configurable). `Api:PublishReference` (Decision 36) chooses `Everyone`, `Administrators` or `Nobody`. A middleware after authentication answers 404 to anyone else, so the reference looks absent rather than forbidden. The Development tests from Task 4 move into `ApiReferenceTests`.

**Files:**
- Create: `src/Vitals.Api/Http/ApiReference.cs`
- Modify: `src/Vitals.Api/Program.cs`, `src/Vitals.Api/appsettings.json`, `src/Vitals.Api/appsettings.Development.json`
- Test: `tests/Vitals.Api.Tests/ApiReferenceTests.cs`; rewrite `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs` and `tests/Vitals.Api.Tests/ProductionBehaviourTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/ApiReferenceTests.cs`:

```csharp
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Vitals.Api.Auth;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ApiReferenceTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Outside_development_only_administrators_see_the_reference(string path)
    {
        var reader = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        var readerSession = await ApiSession.SignInAsync(factory, reader.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.NotFound, (await new ApiSession(factory).Client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await readerSession.Client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await ApiSession.AdminAsync(factory)).Client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task The_openapi_document_describes_the_api()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var document = await admin.Client.GetStringAsync("/openapi/v1.json");

        Assert.Contains("/api/v1/field-types", document, StringComparison.Ordinal);
        Assert.Contains("/api/v1/auth/login", document, StringComparison.Ordinal);
        Assert.Contains("/api/v1/users/{id}/reset-password", document, StringComparison.Ordinal);
        Assert.Contains("\"System\"", document, StringComparison.Ordinal);
        Assert.Contains("\"Fields\"", document, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Everyone_sees_the_reference_when_it_is_published_to_everyone(string path)
    {
        var open = factory.With(("Api:PublishReference", "Everyone"));

        Assert.Equal(HttpStatusCode.OK, (await new ApiSession(open).Client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Development_publishes_the_reference_to_everyone(string path)
    {
        var development = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        });

        Assert.Equal(HttpStatusCode.OK, (await new ApiSession(development).Client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public void An_unknown_audience_stops_startup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Api:PublishReference", "Friends")).CreateClient());

        Assert.Equal("Api:PublishReference must be Everyone, Administrators or Nobody, not 'Friends'.", error.Message);
    }
}
```

Replace `tests/Vitals.Api.Tests/FoundationEndpointsTests.cs` with (the reference tests now live in `ApiReferenceTests`):

```csharp
using System.Net;
using System.Net.Http.Json;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class FoundationEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Health_reports_ok_to_anyone()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthResponse>("/api/v1/health");
        Assert.Equal("ok", health!.Status);
    }

    [Fact]
    public async Task Field_types_need_a_signed_in_user()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/field-types");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Field_types_lists_every_registered_type()
    {
        var types = await (await ReaderAsync()).Client.GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.Equal(17, types!.Count);
        Assert.Contains(types, t => t.Key == "secret" && t.IsSensitive);
        var list = types.Single(t => t.Key == "list");
        Assert.NotNull(list.SettingsSchema["properties"]?["itemType"]);
        Assert.Equal("object", list.SettingsSchema["type"]?.GetValue<string>());
        Assert.False(list.SettingsSchema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Every_settings_schema_is_a_closed_object()
    {
        var types = await (await ReaderAsync()).Client.GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.All(types!, t =>
        {
            Assert.Equal("object", t.SettingsSchema["type"]?.GetValue<string>());
            Assert.False(t.SettingsSchema["additionalProperties"]!.GetValue<bool>());
        });
    }

    [Fact]
    public async Task An_unknown_api_route_returns_a_problem_details_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/nope");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_wrong_method_returns_a_problem_details_405()
    {
        var response = await factory.CreateClient().PostAsync("/api/v1/health", content: null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<ApiSession> ReaderAsync()
    {
        var reader = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        return await ApiSession.SignInAsync(factory, reader.UserName!, VitalsApiFactory.UserPassword);
    }
}
```

Replace `tests/Vitals.Api.Tests/ProductionBehaviourTests.cs` with:

```csharp
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ProductionBehaviourTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string SecretDetail = "very-secret-internal-detail";

    /// <summary>Production, with an in-memory database and keys, since a test has no real ones.</summary>
    private WebApplicationFactory<Program> Production(params (string Key, string? Value)[] settings) => factory
        .With(settings)
        .WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
            builder.ConfigureTestServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>();
            });
        });

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task The_api_reference_is_hidden_from_anonymous_users(string path)
    {
        var response = await new ApiSession(Production()).Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Administrators_can_read_the_api_reference(string path)
    {
        var admin = await ApiSession.AdminAsync(Production());

        var response = await admin.Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Nobody_can_read_the_api_reference_when_it_is_switched_off()
    {
        var admin = await ApiSession.AdminAsync(Production(("Api:PublishReference", "Nobody")));

        var response = await admin.Client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_unhandled_exception_returns_a_problem_details_500_without_the_message()
    {
        var response = await new ApiSession(Production()).Client.GetAsync("/__test/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(SecretDetail, body, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(InvalidOperationException), body, StringComparison.Ordinal);
    }

    /// <summary>Adds an endpoint that throws, after the application's own pipeline, so its exception handling applies.</summary>
    private sealed class ThrowingEndpointStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/__test/throw", branch => branch.Run(_ => throw new InvalidOperationException(SecretDetail)));
        };
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Failed: 8, Passed: 100, Skipped: 0, Total: 108`. The tests that expect an administrator, or everyone, to see the reference outside Development fail, and so does the unknown-audience test. The Development tests and the 404 cases already pass.

- [ ] **Step 3: Gate the reference**

Create `src/Vitals.Api/Http/ApiReference.cs`:

```csharp
using Scalar.AspNetCore;
using Vitals.Api.Auth;

namespace Vitals.Api.Http;

/// <summary>Who may read the OpenAPI document (/openapi/v1.json) and the Scalar reference (/scalar).</summary>
public enum ReferenceAudience
{
    Everyone,
    Administrators,
    Nobody,
}

/// <summary>
/// Spec 3: the API reference is open in Development and limited to Administrators elsewhere, configurable with
/// Api:PublishReference. Anyone else gets 404, as if it did not exist.
/// </summary>
public static class ApiReference
{
    public const string AudienceKey = "Api:PublishReference";

    private static readonly PathString[] Paths = ["/openapi", "/scalar"];

    /// <summary>Reads Api:PublishReference (Administrators when missing; names ignore case).</summary>
    public static ReferenceAudience ReadAudience(IConfiguration configuration)
    {
        var value = configuration[AudienceKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return ReferenceAudience.Administrators;
        }

        var name = Enum.GetNames<ReferenceAudience>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new InvalidOperationException($"{AudienceKey} must be Everyone, Administrators or Nobody, not '{value}'.")
            : Enum.Parse<ReferenceAudience>(name);
    }

    /// <summary>Hides the reference from everyone but Administrators when the audience says so. Call after UseAuthentication.</summary>
    public static IApplicationBuilder UseApiReferenceGate(this WebApplication app)
    {
        if (ReadAudience(app.Configuration) != ReferenceAudience.Administrators)
        {
            return app;
        }

        return app.Use(async (context, next) =>
        {
            if (Paths.Any(path => context.Request.Path.StartsWithSegments(path)) && !context.User.IsInRole(Roles.Administrator))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context);
        });
    }

    public static WebApplication MapApiReference(this WebApplication app)
    {
        if (ReadAudience(app.Configuration) != ReferenceAudience.Nobody)
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        return app;
    }
}
```

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseApiReferenceGate();
app.UseAuthorization();

app.MapApiReference();

// Every endpoint needs at least CanRead and, for POST, PUT and DELETE, the antiforgery token. Health, the token
// itself and login are open to anonymous users.
var api = app.MapGroup("/api/v1")
    .RequireAuthorization(Policies.CanRead)
    .AddEndpointFilter<AntiforgeryFilter>();

api.MapSystemEndpoints();
api.MapAuthEndpoints();
api.MapUserEndpoints();

app.Run();

public partial class Program;
```

Replace `src/Vitals.Api/appsettings.json` with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Database": {
    "Provider": "Sqlite"
  },
  "Auth": {
    "Mode": "Local"
  },
  "Api": {
    "PublishReference": "Administrators"
  }
}
```

Replace `src/Vitals.Api/appsettings.Development.json` with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
    }
  },
  "ConnectionStrings": {
    "Vitals": "Data Source=App_Data/vitals.dev.db"
  },
  "Seed": {
    "AdminPassword": "Vitals-Admin-1"
  },
  "Api": {
    "PublishReference": "Everyone"
  }
}
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 108, Skipped: 0, Total: 108` (99, plus 8 reference tests and 3 more production tests, minus the 2 Development tests that moved).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Http/ApiReference.cs src/Vitals.Api/Program.cs src/Vitals.Api/appsettings.json src/Vitals.Api/appsettings.Development.json tests/Vitals.Api.Tests/ApiReferenceTests.cs tests/Vitals.Api.Tests/FoundationEndpointsTests.cs tests/Vitals.Api.Tests/ProductionBehaviourTests.cs
git commit -m "feat(api): the API reference is open in Development and for administrators elsewhere

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 11: Request body limit and rate limit

The design log asks for request size and rate limits at the API ("Rich text is parsed under a time budget"). Both apply under `/api/v1` only (Decisions 33–35). The rate limiter runs after authentication, so signed-in users are counted one by one. The test factory raises the rate limit so no other test ever meets it.

**Files:**
- Create: `src/Vitals.Api/Http/RequestLimits.cs`
- Modify: `src/Vitals.Api/Program.cs`, `src/Vitals.Api/appsettings.json`
- Test: `tests/Vitals.Api.Tests/RequestLimitTests.cs`, `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/RequestLimitTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class RequestLimitTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("Api:Limits:MaxRequestBodyBytes", "2048")));

        var small = await admin.Client.PutAsync("/api/v1/me/preferences", Json($$"""{"note":"{{new string('x', 1000)}}"}"""));
        var large = await admin.Client.PutAsync("/api/v1/me/preferences", Json($$"""{"note":"{{new string('x', 3000)}}"}"""));

        Assert.Equal(HttpStatusCode.OK, small.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
        Assert.Equal("The request is larger than the limit of 2 KB.", (await large.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public void The_default_body_limit_is_4_MB()
    {
        Assert.Equal(4 * 1024 * 1024, factory.Services.GetRequiredService<IOptions<ApiLimitsOptions>>().Value.MaxRequestBodyBytes);
    }

    [Fact]
    public async Task Too_many_changes_in_a_window_are_refused_with_429_but_reads_continue()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("Api:Limits:UnsafeRequestsPerWindow", "3")));

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark"}"""))).StatusCode);
        }

        var refused = await admin.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark"}"""));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.Contains("Retry-After"));
        Assert.Equal(RequestLimits.TooManyTitle, (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync("/api/v1/me/preferences")).StatusCode);
    }

    [Fact]
    public void Limits_below_their_minimum_stop_startup()
    {
        var error = Assert.Throws<OptionsValidationException>(() => factory.With(("Api:Limits:WindowSeconds", "0")).CreateClient());

        Assert.Contains("Api:Limits:WindowSeconds must be at least 1.", error.Message, StringComparison.Ordinal);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");
}
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database and an admin account seeded with
/// <see cref="AdminPassword"/>.
/// </summary>
```

with:

```csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, and a rate limit high enough never to get in a test's way.
/// </summary>
```

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

```csharp
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
```

with:

```csharp
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Api:Limits:UnsafeRequestsPerWindow", "100000");
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `error CS0246: The type or namespace name 'ApiLimitsOptions' could not be found` and `error CS0103: The name 'RequestLimits' does not exist in the current context` (the build fails).

- [ ] **Step 3: Add the limits**

Create `src/Vitals.Api/Http/RequestLimits.cs`:

```csharp
using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Vitals.Api.Http;

/// <summary>Api:Limits. The defaults suit people working in the app; scripts that import data may need more.</summary>
public sealed class ApiLimitsOptions
{
    public const string Section = "Api:Limits";

    /// <summary>The largest request body under /api/v1. Rich text alone may hold 200,000 characters per field.</summary>
    public long MaxRequestBodyBytes { get; set; } = 4 * 1024 * 1024;

    /// <summary>Unsafe requests (POST, PUT, PATCH, DELETE) to /api/v1 one user, or one address when signed out, may make per window.</summary>
    public int UnsafeRequestsPerWindow { get; set; } = 120;

    public int WindowSeconds { get; set; } = 60;
}

/// <summary>
/// The request body size limit and the rate limit on unsafe requests (design log, "Rich text is parsed under a time
/// budget"). Both apply under /api/v1 only. Reads are never rate limited.
/// </summary>
public static class RequestLimits
{
    public const string ApiPath = "/api/v1";
    public const string TooManyTitle = "Too many changes in a short time. Wait a moment and try again.";

    public static IServiceCollection AddVitalsRequestLimits(this IServiceCollection services)
    {
        services.AddOptions<ApiLimitsOptions>()
            .BindConfiguration(ApiLimitsOptions.Section)
            .Validate(o => o.MaxRequestBodyBytes >= 1024, $"{ApiLimitsOptions.Section}:MaxRequestBodyBytes must be at least 1024.")
            .Validate(o => o.UnsafeRequestsPerWindow >= 1, $"{ApiLimitsOptions.Section}:UnsafeRequestsPerWindow must be at least 1.")
            .Validate(o => o.WindowSeconds >= 1, $"{ApiLimitsOptions.Section}:WindowSeconds must be at least 1.")
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await WriteProblemAsync(context.HttpContext, StatusCodes.Status429TooManyRequests, TooManyTitle);
            };
        });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<ApiLimitsOptions>>((options, limits) => options.GlobalLimiter = CreateLimiter(limits.Value));
        return services;
    }

    /// <summary>Call after UseAuthentication, so signed-in users are limited one by one rather than by address.</summary>
    public static IApplicationBuilder UseVitalsRequestLimits(this IApplicationBuilder app)
    {
        var limit = app.ApplicationServices.GetRequiredService<IOptions<ApiLimitsOptions>>().Value.MaxRequestBodyBytes;
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(ApiPath))
            {
                if (context.Request.ContentLength > limit)
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    await WriteProblemAsync(context, StatusCodes.Status413PayloadTooLarge, $"The request is larger than the limit of {limit / 1024:N0} KB.");
                    return;
                }

                // A body sent without a length (chunked) is cut off by the server once it passes the limit.
                if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
                {
                    feature.MaxRequestBodySize = limit;
                }
            }

            await next(context);
        });
        app.UseRateLimiter();
        return app;
    }

    private static PartitionedRateLimiter<HttpContext> CreateLimiter(ApiLimitsOptions limits) =>
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsUnsafeApiRequest(context.Request)
                ? RateLimitPartition.GetFixedWindowLimiter(PartitionKey(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.UnsafeRequestsPerWindow,
                    Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                    QueueLimit = 0,
                })
                : RateLimitPartition.GetNoLimiter(string.Empty));

    private static bool IsUnsafeApiRequest(HttpRequest request) =>
        request.Path.StartsWithSegments(ApiPath)
        && !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method) || HttpMethods.IsTrace(request.Method));

    private static string PartitionKey(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } userId
            ? $"user:{userId}"
            : $"address:{context.Connection.RemoteIpAddress}";

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string title)
    {
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = statusCode, Title = title },
        });
    }
}
```

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddVitalsRequestLimits();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();

await app.InitializeVitalsAsync();

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseApiReferenceGate();
app.UseVitalsRequestLimits();
app.UseAuthorization();

app.MapApiReference();

// Every endpoint needs at least CanRead and, for POST, PUT and DELETE, the antiforgery token. Health, the token
// itself and login are open to anonymous users.
var api = app.MapGroup("/api/v1")
    .RequireAuthorization(Policies.CanRead)
    .AddEndpointFilter<AntiforgeryFilter>();

api.MapSystemEndpoints();
api.MapAuthEndpoints();
api.MapUserEndpoints();

app.Run();

public partial class Program;
```

Replace `src/Vitals.Api/appsettings.json` with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Database": {
    "Provider": "Sqlite"
  },
  "Auth": {
    "Mode": "Local"
  },
  "Api": {
    "PublishReference": "Administrators",
    "Limits": {
      "MaxRequestBodyBytes": 4194304,
      "UnsafeRequestsPerWindow": 120,
      "WindowSeconds": 60
    }
  }
}
```

- [ ] **Step 4: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 112, Skipped: 0, Total: 112` (108 plus 4).

- [ ] **Step 5: Commit**

```bash
git add src/Vitals.Api/Http/RequestLimits.cs src/Vitals.Api/Program.cs src/Vitals.Api/appsettings.json tests/Vitals.Api.Tests/RequestLimitTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs
git commit -m "feat(api): limit request bodies and the rate of changes

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 12: The OpenAPI document is written at build time

Spec 3: `Microsoft.Extensions.ApiDescription.Server` writes the OpenAPI document during the build, so client type generation (Phase 5) never needs a running API. The tool runs `Program.cs` inside its `GetDocument.Insider` process, so startup work must be skipped there. Step 3 shows why: without the check, the build itself tries to open the database.

**Files:**
- Modify: `Directory.Packages.props`, `src/Vitals.Api/Vitals.Api.csproj`, `src/Vitals.Api/Program.cs`
- Create: `src/Vitals.Api/Hosting/BuildTimeDocument.cs`
- Test: `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Add the package**

In `Directory.Packages.props`, replace:

```xml
    <PackageVersion Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.12" />
```

with:

```xml
    <PackageVersion Include="Microsoft.EntityFrameworkCore.SqlServer" Version="10.0.12" />
    <PackageVersion Include="Microsoft.Extensions.ApiDescription.Server" Version="10.0.12" />
```

Replace `src/Vitals.Api/Vitals.Api.csproj` with:

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <!-- Build-time OpenAPI document (spec 3), for client type generation without a running API. -->
    <OpenApiDocumentsDirectory>$(MSBuildThisFileDirectory)../../artifacts/openapi</OpenApiDocumentsDirectory>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.OpenApi" />
    <PackageReference Include="Microsoft.Extensions.ApiDescription.Server">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="Scalar.AspNetCore" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 2: Write the failing tests**

Create `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`:

```csharp
using Vitals.Api.Hosting;

namespace Vitals.Api.Tests;

public class BuildTimeDocumentTests
{
    [Fact]
    public void The_build_writes_the_openapi_document()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Vitals.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var document = File.ReadAllText(Path.Combine(root.FullName, "artifacts", "openapi", "Vitals.Api.json"));
        Assert.Contains("\"/api/v1/auth/login\"", document, StringComparison.Ordinal);
        Assert.Contains("\"/api/v1/users/{id}/reset-password\"", document, StringComparison.Ordinal);
    }

    [Fact]
    public void Startup_work_runs_outside_document_generation()
    {
        Assert.False(BuildTimeDocument.IsGenerating);
    }
}
```

- [ ] **Step 3: See the build try to open the database**

Run: `dotnet build src/Vitals.Api`
Expected: the build fails with `error : System.AggregateException: One or more errors occurred. (The connection string 'ConnectionStrings:Vitals' is not set.)`, reported by `Microsoft.Extensions.ApiDescription.Server.targets`, with `SqliteKeepAlive.Open()` and `StartupWork.InitializeVitalsAsync` in the stack. The document generator ran `Program.cs`, and the startup work tried to open a database. Nothing is written to `artifacts/openapi`.

- [ ] **Step 4: Skip startup work while the document is generated**

Create `src/Vitals.Api/Hosting/BuildTimeDocument.cs`:

```csharp
using System.Reflection;

namespace Vitals.Api.Hosting;

/// <summary>
/// Microsoft.Extensions.ApiDescription.Server writes the OpenAPI document during the build by running Program.cs
/// inside its GetDocument.Insider tool (spec 3). Startup work (migrations, seeding, the database itself) is skipped
/// there, so the build never touches a database.
/// </summary>
public static class BuildTimeDocument
{
    public const string ToolAssemblyName = "GetDocument.Insider";

    public static bool IsGenerating => Assembly.GetEntryAssembly()?.GetName().Name == ToolAssemblyName;
}
```

Replace `src/Vitals.Api/Program.cs` with:

```csharp
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;

var builder = WebApplication.CreateBuilder(args);

// Auth registers the signed-in ICurrentUser, so it comes before the database and the domain services.
builder.AddVitalsAuth();
builder.AddVitalsDatabase();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddVitalsRequestLimits();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();

if (!BuildTimeDocument.IsGenerating)
{
    await app.InitializeVitalsAsync();
}

// Development gets the developer exception page; everywhere else unhandled errors become ProblemDetails without details.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    app.UseHsts();
}

app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseApiReferenceGate();
app.UseVitalsRequestLimits();
app.UseAuthorization();

app.MapApiReference();

var api = app.MapGroup("/api/v1")
    .RequireAuthorization(Policies.CanRead)
    .AddEndpointFilter<AntiforgeryFilter>();

api.MapSystemEndpoints();
api.MapAuthEndpoints();
api.MapUserEndpoints();

app.Run();

public partial class Program;
```

Run: `dotnet build src/Vitals.Api`
Expected: `Build succeeded.`, `0 Warning(s)`, `0 Error(s)`.

Run: `ls artifacts/openapi && find . -name '*.db' -not -path './.git/*' | wc -l | tr -d ' '`
Expected: `Vitals.Api.json` and `0`: the document exists, and the build created no database.

- [ ] **Step 5: Run the API tests**

Run: `dotnet test tests/Vitals.Api.Tests`
Expected: `Passed: 114, Skipped: 0, Total: 114` (112 plus 2).

- [ ] **Step 6: Commit**

```bash
git add Directory.Packages.props src/Vitals.Api/Vitals.Api.csproj src/Vitals.Api/Hosting/BuildTimeDocument.cs src/Vitals.Api/Program.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(api): write the OpenAPI document at build time without touching a database

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 13: README, a real sign-in and final verification

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Document running, signing in and the settings**

Replace `README.md` with:

````markdown
# VITALS

Vended and In-house Technology Asset Library System: one home for what an IT department knows about every system it runs.

## Requirements

- .NET 10 SDK (10.0.100 or later)
- Node.js 22+ (from Phase 5 of the Foundation, for the Angular client)

## Run

```bash
dotnet run --project src/Vitals.Api
```

The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with an empty database, stop the API and delete the `App_Data` folder.

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
```

To run over plain HTTP instead (no certificate needed), use the `http` launch profile. The API reference opens at http://localhost:5180/scalar:

```bash
dotnet run --project src/Vitals.Api --launch-profile http
```

The API reference (Scalar, at `/scalar`) and the OpenAPI document (`/openapi/v1.json`) are open to everyone in Development. In other environments only administrators see them; `Api:PublishReference` (`Everyone`, `Administrators` or `Nobody`) changes that. Every build also writes the OpenAPI document to `artifacts/openapi/Vitals.Api.json`, without running the API or touching a database.

## Sign in from a script

Every POST, PUT and DELETE needs the antiforgery token, sign-in included. Fetch it first, send it back in the `X-XSRF-TOKEN` header, and use the new token that sign-in and sign-out return:

```bash
curl -s -c jar -b jar http://localhost:5180/api/v1/auth/antiforgery
curl -s -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(awk '$6=="XSRF-TOKEN"{print $7}' jar)" \
  -d '{"userName":"admin","password":"Vitals-Admin-1"}' http://localhost:5180/api/v1/auth/login
curl -s -c jar -b jar http://localhost:5180/api/v1/me
```

## Configuration

| Setting | Default | Meaning |
|---|---|---|
| `Database:Provider` | `Sqlite` | `Sqlite` or `SqlServer` |
| `ConnectionStrings:Vitals` | Development: `Data Source=App_Data/vitals.dev.db` | Required outside Development. A relative SQLite path is relative to the API project folder. |
| `Auth:Mode` | `Local` | `Sso` and `Hybrid` arrive with single sign-on; until then they stop startup. |
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
| `Api:PublishReference` | `Administrators` (Development: `Everyone`) | Who can see `/scalar` and `/openapi/v1.json`. |
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |

Passwords follow ASP.NET Core Identity's default rules: at least six characters, with a digit, a lower-case letter, an upper-case letter and a symbol. Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.

## Test

```bash
dotnet test Vitals.slnx
```

## Database migrations

SQLite (the default for development and tests) and SQL Server each have their own migrations project. After changing the model in `src/Vitals.Data`, add a migration for both providers. The `dotnet-ef` tool version is pinned in `.config/dotnet-tools.json`:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet ef migrations add <Name> --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Neither command needs a database or runs the API. `dotnet test` fails if the model has changes that no migration covers. The API applies pending migrations when it starts.

## Layout

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.
````

- [ ] **Step 2: Run everything from clean**

```bash
dotnet clean Vitals.slnx
```

Run: `dotnet build Vitals.slnx`
Expected: `Build succeeded.`, `0 Warning(s)` and `0 Error(s)`

Run: `dotnet test Vitals.slnx`
Expected: `Passed: 423, Skipped: 0, Total: 423`, `Passed: 285, Skipped: 0, Total: 285` and `Passed: 114, Skipped: 0, Total: 114` for `Vitals.Core.Tests` (420 plus 3), `Vitals.Data.Tests` (262 plus 23) and `Vitals.Api.Tests` (10 at the start; 114 now).

No database files are left behind by the build or the tests:

Run: `find . -name '*.db' -not -path './.git/*' | wc -l | tr -d ' ' && ls "${TMPDIR:-/tmp}" | grep -c vitals-test || true`
Expected: `0 0` (two zeros).

- [ ] **Step 3: Sign in to the running API**

Start the API in the background with the `http` profile and wait for it:

```bash
dotnet run --project src/Vitals.Api --launch-profile http > /tmp/vitals-api.log 2>&1 &
for i in $(seq 1 60); do curl -s -o /dev/null http://localhost:5180/api/v1/health && break; sleep 1; done
grep -E "Applying migration|Created the administrator|Now listening" /tmp/vitals-api.log
```

Expected on the first run (the `Identity` migration's timestamp differs; when `App_Data` already holds the database, only the last line appears):

```
      Applying migration '20261004015254_Initial'.
      Applying migration '20261004035424_ArchiveBatch'.
      Applying migration '20261004154919_Identity'.
      Created the administrator account 'admin'.
      Now listening on: http://localhost:5180
```

Sign in through the antiforgery flow, read `me`, sign out, and check that sign-in without a token is refused:

```bash
rm -f /tmp/vitals.jar
B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' /tmp/vitals.jar; }
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -o /dev/null -w "antiforgery %{http_code}\n" $B/auth/antiforgery
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" -d '{"userName":"admin","password":"Vitals-Admin-1"}' -w "\nlogin %{http_code}\n" $B/auth/login
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -w "\nme %{http_code}\n" $B/me
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -X POST -H "X-XSRF-TOKEN: $(token)" -o /dev/null -w "logout %{http_code}\n" $B/auth/logout
curl -s -c /tmp/vitals.jar -b /tmp/vitals.jar -o /dev/null -w "me after logout %{http_code}\n" $B/me
curl -s -H "Content-Type: application/json" -d '{"userName":"admin","password":"Vitals-Admin-1"}' -o /dev/null -w "login without a token %{http_code}\n" $B/auth/login
```

Expected (the id differs):

```
antiforgery 204
{"id":"01a107a0-cd59-7dca-8b59-19c0c9e52eb1","userName":"admin","displayName":"Administrator","roles":["Reader","Editor","Administrator"]}
login 200
{"id":"01a107a0-cd59-7dca-8b59-19c0c9e52eb1","userName":"admin","displayName":"Administrator","roles":["Reader","Editor","Administrator"]}
me 200
logout 204
me after logout 401
login without a token 400
```

Stop the API and remove the cookie jar:

```bash
kill %1 2>/dev/null || pkill -f "src/Vitals.Api"
rm -f /tmp/vitals.jar /tmp/vitals-api.log
```

The development database stays in `src/Vitals.Api/App_Data/`, which git ignores:

Run: `git status --porcelain --ignored src/Vitals.Api/App_Data`
Expected: `!! src/Vitals.Api/App_Data/`

- [ ] **Step 4: Commit**

```bash
git add README.md
git commit -m "docs: README covers the development database, signing in and the settings

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

## Phase 3a exit criteria

- `dotnet build Vitals.slnx` reports 0 warnings, and `dotnet test Vitals.slnx` is all green: 423 Core, 285 Data and 114 Api tests.
- Each provider has a new migration `Identity` made with the local `dotnet-ef`: the seven Identity tables and `UserPreferences`, with `LockoutEnd` stored as a UTC `DateTime` and Identity's key columns sized to 128. `Initial` and `ArchiveBatch` are unchanged, and neither provider has pending model changes, at design time or in the running app.
- **Host:** the API references `Vitals.Data` and both migrations projects, reads `Database:Provider` and `ConnectionStrings:Vitals`, resolves a relative SQLite path against the content root, and applies migrations, roles and the admin account at startup. The Testing environment gets a named shared-cache in-memory database per host, kept alive by `SqliteKeepAlive`.
- **Sign-in:** ASP.NET Core Identity with local accounts; lockout after 5 failures for 15 minutes, deactivated accounts included; inactive users refused at sign-in and on their next request; signing out ends every session of the user; `Auth:Mode` `Sso` and `Hybrid` stop startup with a clear message.
- **Cookies:** `VITALS.Auth` is HttpOnly, SameSite=Lax, Secure outside Development, 8 hours sliding; the API answers 401 and 403 and never redirects.
- **Roles:** Reader, Editor and Administrator, with the policies `CanRead`, `CanEdit` and `CanAdminister` encoding the hierarchy. Every `/api/v1` endpoint needs `CanRead` except `health`, `auth/antiforgery` and `auth/login`; `users` needs `CanAdminister`.
- **Antiforgery:** `GET auth/antiforgery` sets `XSRF-TOKEN`; every unsafe request, sign-in included, must send it as `X-XSRF-TOKEN`; sign-in and sign-out return a token for the new identity.
- `ICurrentUser` is the signed-in user (id and display name), or `SystemUser` outside a request.
- **Endpoints:** `auth/antiforgery`, `auth/login`, `auth/logout`, `me`, `me/preferences` (GET and PUT, unknown keys kept), and `users` (list, get, create, update, reset password) with the last-administrator rule.
- **Admin seed:** `admin` is created when no users exist and `Seed:AdminPassword` is set; a rejected password stops startup with Identity's messages; without the setting nothing is created.
- **Plumbing for 3b:** `ApiResults` (200/201/204, 400 keyed by path, 404, 409 with `currentConcurrencyStamp`), camelCase string enums in API JSON, a 4 MB body limit and a 120-per-minute limit on unsafe requests (both configurable), the API reference open in Development and for Administrators elsewhere, and the OpenAPI document written at build time with all startup work skipped.
- A real `dotnet run` signs in `admin` through the antiforgery flow and answers `GET me` (Task 13).
- [ ] **First run on a Windows development machine** (carried from Phase 2a): run `dotnet tool restore`, then `dotnet tool run dotnet-ef database update --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --connection "<a real SQL Server connection string>"` against a scratch database. It must apply `Initial`, `ArchiveBatch` and `Identity` cleanly. Then start the API once with `Database:Provider=SqlServer` and that connection string, and sign in as `admin`. This is the first time the SQL Server migrations meet a real server.

## Next: Phase 3b (record, template, knowledge, review, link, lookup and settings endpoints)

Phase 3b should know the following.

**Patterns to reuse:**
- One file per area in `src/Vitals.Api/Endpoints/`, each a `Map…Endpoints(this RouteGroupBuilder api)` extension called from `Program.cs` on the `/api/v1` group. The group already requires `CanRead` and validates antiforgery on every unsafe method, so a read endpoint needs nothing extra. Add `.RequireAuthorization(Policies.CanEdit)` or `Policies.CanAdminister` to a write endpoint or a sub-group; the policies combine with the group's.
- Map every service call with `ApiResults`: `ApiResults.Ok(result)`, `ApiResults.Ok(result, map)` to turn a service model into a DTO, `ApiResults.Created(result, value => $"/api/v1/systems/{value.Id}")` and `ApiResults.NoContent(result)`. 409 titles are the service's own `Message`, and a stale stamp adds `currentConcurrencyStamp`.
- Tag endpoints (`WithTags`), name them (`WithName`, used as the OpenAPI operation id and later by the generated client) and summarize them (`WithSummary`).
- DTOs live in `Contracts.cs` (or `Contracts/<Area>.cs` if it grows). Request DTOs are records with `required` init properties; make `concurrencyStamp`, and `document` on PUT, required (Phase 2b correction). A missing required member is a generic 400 ProblemDetails; if 3b wants that 400 keyed by path like the services' errors, it adds a small JSON-exception handler.
- Paging: `?page=1&pageSize=25`, page size 1 to 200, responses are `PagedResult<T>` (`items`, `total`, `page`, `pageSize`) from `Vitals.Data.Records`. The client takes the page size from `me/preferences` (`pageSizes.<list>`).
- Pass `CancellationToken` to the services. The review-date recompute after a committed save already ignores it (Phase 2b).
- Tests: `IClassFixture<VitalsApiFactory>`, `ApiSession.AdminAsync(factory)` or `factory.CreateUserAsync(name, Roles.Editor)` plus `ApiSession.SignInAsync`, and `factory.With(...)` for a database of your own. Reference data is not seeded until Phase 5, so tests insert the lookups and templates they need through the services (as `RecordTestBase` does in the Data tests).

**Authorization per endpoint group (spec 5):**

| Group | Read | Write |
|---|---|---|
| Systems, components, restore, template upgrade, move | CanRead | CanEdit |
| Templates | CanRead | CanAdminister |
| Field types | CanRead (done) | none |
| Knowledge entries, reviews, links | CanRead | CanEdit |
| Lookups, settings | CanRead | CanAdminister (administrators read lookups including inactive values: Phase 2a note) |
| Attachments (Phase 4) | CanRead | CanEdit |
| Secrets (Phase 4) | none | CanEdit; reveal: CanEdit (Editors and Administrators) |
| Audit (Phase 4) | CanRead for a record; CanAdminister for the global log | none |

**Routes to services:** as listed in the Phase 2b plan's "Next: Phase 3", with its corrections (409 titles from `Message`, error paths, required fields, no get-by-id for reviews and links).

**Things 3b must not forget:**
- `GET settings` and `PUT settings` never return or accept keys under `Seed:` (`SettingsService` already reads only its own keys).
- `upgrade-template` returns 200 with the record and its errors, never 400 for carried values.
- The record read model's `pinnedFields` is derived in the API from the layout (Phase 2b decision 19).
- Enums in read models are written as camelCase strings (`"system"`, `"component"`, `"template"`, `"record"`, `"certificate"`), so the generated TypeScript types are string unions.

**Later phases:**
- **Phase 4:** audit `Create`/`Update` of users and role assignments (never password hashes), the attachment endpoints with their own body limit (`Storage:MaxAttachmentBytes`, 25 MB, above the 4 MB API default), and the secret key resolved at startup before migrations (inside the `BuildTimeDocument` guard).
- **Phase 5:** reference-data and sample-data seeding go in `StartupWork.InitializeVitalsAsync` after migrations and the roles. The SpaProxy start must be skipped under `BuildTimeDocument.IsGenerating` too. The Angular client calls `GET auth/antiforgery` at startup and after sign-in and sign-out, and its `openapi-typescript` script reads `artifacts/openapi/Vitals.Api.json`.
- **Deployment (before the first server install):** persist data protection keys (`AddDataProtection().PersistKeysTo…`) so sign-in cookies survive a restart, configure forwarded headers behind a reverse proxy (the rate limiter and HTTPS redirection need the client's address and scheme), and note that SQL Server 2016 or later is required.
- **Sub-project 6 (SSO):** `Auth:Mode` `Sso` and `Hybrid` replace the startup error; SSO users become `VitalsUser` rows (with logins in `AspNetUserLogins`) mapped to the same roles.

## Status at merge (recorded after execution)

- **Final counts:** Core 423, Data 294, Api 176, with 0 warnings.
- **Changes after review:**
  - An endpoint-protection test enforces the `/api/v1` group marker plus CanRead/CanEdit/CanAdminister on every route (only three anonymous routes are allowed).
  - 413 and 429 use `TryWriteAsync`. Preferences with a duplicate key at any depth return 400 (stored rows fall back to defaults) and are stored with relaxed escaping.
  - Sign-in timing uses a dummy hash. The seed tolerates two first starts at once.
  - Passwords need at least 12 characters (Decision 12 is superseded). Echoed role values are truncated.
  - Migration failures are logged as Critical. A warning appears outside Development when the server has no HTTPS address.
  - A model test checks that foreign keys outside the AspNet tables are Restrict.
  - Typed OpenAPI responses with the `DocumentProblems` convention and a `VITALS.Auth` cookie security scheme.
  - Production EF command logging is at Warning (Decision 6 is superseded).
  - README: the https curl flow, deployment notes, signing in through Scalar.
- **Decisions 17 and 41, updated:** unknown names are timed by the dummy hash. What remains is the "locked" title after 5 failed guesses, which reveals that the account exists. This is accepted.

### More notes for Phase 3b
- **OpenAPI convention:**
  - Every endpoint declares its success type and status (`.Produces<T>(status)`), plus `ProducesValidationProblem` and `ProducesProblem(404/409)` where possible.
  - `DocumentProblems` adds 401/403, plus 400 for antiforgery and 429 on unsafe methods.
  - Extend `BuildTimeDocumentTests` for new endpoints.
- **Query integers:** `page` and `pageSize` are documented as `integer | string` (the framework's default). Add a schema transformer so the generated TypeScript client gets plain numbers, before Phase 5 generates it.
- **Accepted, recorded in the design log:**
  - an administrator can take over an account by resetting its password, until Phase 4 audit
  - user edits are last-write-wins
  - an attacker can keep a single administrator locked out
- **Deployment, deferred:**
  - security headers such as `X-Content-Type-Options: nosniff`, with Phase 5 when the SPA is served
  - forwarded headers restricted to `KnownProxies`/`KnownNetworks`, and data protection key persistence
