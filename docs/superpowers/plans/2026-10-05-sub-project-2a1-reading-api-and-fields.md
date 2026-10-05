# VITALS sub-project 2a-1: reading, the API additions, shared pieces and field displays. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The first half of sub-project 2a (reading), split as spec §9 suggests: the three small API additions, then everything the reading screens are built from.
- **API (spec §5):** `GET systems?q=` matches part of a name or any alias, ignoring case; every systems-list item carries its `aliases`, `expiringSoon` and `soonestExpiry`; `GET knowledge-entries?q=&page=&pageSize=` lists every entry on an active record, newest first, filtered by number or part of the title. Documented in OpenAPI, listed in `EndpointProtectionTests`, and the client's types regenerated.
- **Client foundations:** the 2a samples' styles ported onto the existing tokens (control borders in `--c-steel` app-wide); icons; the theme switcher (System / Light / Dark) saved to `me/preferences` with the list page sizes; a stale antiforgery token refreshed and the request retried once; shared pieces (date labels coloured by severity, the days tag, copy buttons, toasts, problem messages, the pager).
- **Field displays:** a client field-type registry mirroring the server's, with a display for each of the 17 field types (lists and tables reusing the others), an unknown-type fallback, rich text through a second sanitizer layer with `attachment:` images mapped to the API, and the URL scheme rules.

The screens that use all this (Systems list, system and component pages, reveal, Mark reviewed, Knowledge list) and the Playwright tests are in the second plan, `docs/superpowers/plans/2026-10-05-sub-project-2a2-reading-screens.md`.

**Architecture:**
- **API.** `RecordService.ListSystemsAsync` already reads the list's summary columns into memory and filters there; it now reads `Aliases` too and matches `q` in C#, then counts each listed system's expiring certificates and secrets from `ExpiryWatches` (Task 1, Task 2). `KnowledgeEntryService.ListAsync` does the same for knowledge entries (Task 3). No column, index or migration changes; nothing is queried inside JSON.
- **Client.** Global stylesheets in `client/src/styles/` carry the samples' CSS (Task 4); `PreferencesService` follows the session and applies `<html data-theme>` (Task 5); `antiforgeryRetryInterceptor` sits in front of the 401 handler (Task 6); `shared/` holds the small pieces (Task 7); `fields/` holds the registry and one display component per type, shown through `FieldValue` (Tasks 8–10).
- **Tests.** .NET: the Data tests drive the services against SQLite; the API tests check the endpoints, roles and validation. Client: Vitest in Node (jsdom), every display with empty, normal and edge values.

**Tech Stack:** unchanged from Phase 5b: .NET 10 (SDK 10.0.401), ASP.NET Core 10.0.12, EF Core with SQLite in tests; Angular 22.2.1 (standalone, zoneless, signals, `httpResource`), TypeScript 6.0.3, Vitest 5.0.3 with jsdom 30.1.2, ESLint 10.12.0 with angular-eslint 22.5.0, openapi-typescript 7.13.0. No new packages in this plan.

**Spec:** `docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md` ("spec 2"): §3 "2a", §4, §5, §6, §7, §9. **Approved samples:** `docs/design-samples/sub-project-2a/` (`systems-list.html`, `component-page.html`, `knowledge-list.html`) and the record page of `docs/design-samples/direction-a-nameplate.html`. **Foundation spec:** `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1"), §3, §4, §5, §10, §11. **Design log:** `docs/design-log.md`, especially "Phase 5b" and "The sign-in page". **Previous plan:** `docs/superpowers/plans/2026-10-04-foundation-phase-5b-client.md`, "Next: sub-project 2" (binding notes, mapped below).

**Out of scope here:** the screens and Playwright (plan 2a-2), editing (2b), knowledge-entry and attachment editing and links (2c).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| `GET systems?q=`: part of a name or any alias, ignoring case; trimmed; length capped; filtered in memory, no JSON queried in the database, no migration (spec 2 §5.1) | Task 1, Decision 1 |
| `aliases`, `expiringSoon`, `soonestExpiry` on each systems-list item; `ExpiresOn <= today + 30` on the UTC day; certificates and secrets only; components counted; archived components left out of an active system; an archived system counts its own and those archived with it (spec 2 §5.2) | Task 2, Decision 2 |
| `GET knowledge-entries?q=&page=&pageSize=` in the existing group; number in every form or part of a title; newest first by `createdAt` then number; record id, name and kind, the system's name for a component, `createdAt`; archived records left out (spec 2 §5.3) | Task 3, Decision 3 |
| The additions documented in OpenAPI by the existing conventions, open to Readers, listed in `EndpointProtectionTests`, client types regenerated (spec 2 §5) | Tasks 1–3 (`Produces`, `ProducesValidationProblem`, summaries; `npm run generate:api`) |
| .NET tests: filters and paging, aliases ignoring case, every number form, the 30-day boundary with expired items, components and archived records, roles (spec 2 §7) | Tasks 1–3 |
| Styles ported from the samples into `styles/` on the existing tokens; new size tokens in a separate block as the samples define them (spec 2 §4; the request for this plan) | Task 4, Decision 4 |
| Control borders use `--c-steel` app-wide, recorded in the design log (spec 2 §4; design log "The sign-in page"; 5b "Still open: Contrast") | Task 4 (`base.css`, `controls.css`); logged by plan 2a-2's last task |
| Theme switcher System / Light / Dark in the shell, saved to `me/preferences` (`theme`), applied as `<html data-theme>` at startup when signed in and after sign-in (spec 2 §3; 5b "Styling") | Task 5, Decision 5 |
| Preferences service: read once the session is known, changes batched briefly, last write wins, page sizes by list key, unknown keys kept (spec 2 §4; spec 1 §4.5) | Task 5, Decision 5 |
| Stale antiforgery token: a 400 whose title is exactly `AntiforgeryMiddleware.Title` refetches `GET auth/antiforgery` and retries once; unsafe methods only; a second failure is an error; a test on each side pins the title (spec 2 §3, §6; 5b Decision 13; design log "Accepted for now (client)") | Task 6, Decision 6 |
| Shared markup: date labels (age, "expires in 6 days", up to 7 days critical, 30 warning, 90 upcoming), copy buttons, banners and empty states (spec 2 §4) | Task 7, Decision 7 (dialogs and banners: plan 2a-2) |
| Network failures and 5xx say what failed and offer "Try again"; 403 says the role can't (spec 2 §6) | Task 7 (`problems.ts`); used by every screen in plan 2a-2 |
| Field-type registry mirroring the server's; one unit per type with a display component registered by the `GET field-types` key; lists and tables reuse the per-type pieces; an unknown key shows its JSON read-only with a note (spec 2 §4; spec 1 §4.4 "Unknown types") | Tasks 8–10, Decision 8 |
| Each field type's display: empty, normal and edge values (spec 2 §7) | Tasks 8–10 (all 17 keys, pinned by a test) |
| Rich text sanitized by the server, rendered through Angular's sanitizer as a second layer, nothing bypasses it; `attachment:{id}` images map to `/api/v1/attachments/{id}` (spec 2 §6; 5b "Secrets and attachments") | Task 9, Decision 9. The Phase 4 item "checking images inside rich text against the record's attachments" stays open on the server: the client shows any `attachment:` image the API serves to the reader. |
| URL fields become links only for `http`, `https` and `mailto`, `rel="noopener noreferrer"` and a new tab for web links; any other scheme is text; the link-scheme check is unit-tested (spec 2 §6, §7) | Task 8 (`links.ts`), Decision 10 |
| Readers see "Value stored" without a reveal button (spec 2 §3) | Task 10 (`SecretValue`); the reveal itself: plan 2a-2 |
| State that changes is a signal; reads use `httpResource` with relative URLs under `apiBase`; writes use `HttpClient`; types from `api/types.ts` (5b "Next: sub-project 2") | Every client task; Decision 11 |
| Content-Security-Policy unchanged: nothing from another origin, no inline script (spec 2 §6; 5b Decision 12) | Fonts and icons are local (Task 4); `npm run build`'s `index.html` check runs in Task 4 |
| `dotnet build` and `dotnet test` need no Node.js (5b Decision 9) | Unchanged: nothing in this plan touches the API project's MSBuild targets |
| 409s: reload on `currentConcurrencyStamp`/`currentVersion`, otherwise show the title and keep edits; uploads with `FormData` send the XSRF header (5b "Next: sub-project 2") | Not in 2a (no edits, no uploads); 2b and 2c. The antiforgery retry (Task 6) already covers their requests. |
| Before the first server install, and the Phase 4/5b "Left open" list (data-protection keys, forwarded headers, re-encryption, audit retention, disk quota, orphaned files, Scalar's fonts, an API-only launch profile) (5b "Next: sub-project 2") | Not in 2a; carried in plan 2a-2's "Next: 2b". The build-time OpenAPI run still writes a data-protection key to the developer's `~/.aspnet` (5b, known); the end-to-end runs of plan 2a-2 don't. |
| A 401 during the very first navigation returns to `/` (5b Decision 13) | Still open, likely harmless in practice: the screens' requests start from effects after activation, so the 401 handler should see the right return URL. Not tested. |

## Decisions this plan makes (not settled by the spec or the design log)

Plan 2a-2's last task records them in `docs/design-log.md`.

1. **`q` is validated, not cut short.** After trimming, a `q` longer than 100 characters is a 400 at `q` ("Use at most 100 characters."), for systems and knowledge entries alike. A filter silently shortened would show results for something the person didn't type. The client's inputs have `maxlength="100"`.
2. **`expiringSoon` is counted for the page's systems only**, with one query: watches of kind Certificate or Secret with `ExpiresOn <= today + 30` (today is the UTC day from `TimeProvider`, as review dates are) whose `SystemId` is on the page, joined to their record for its archive state, then filtered in C# by the archive rule. `soonestExpiry` is the minimum of the counted dates. Date-kind watches (a watched renewal date) never count.
3. **The knowledge list filters in memory**, like the systems list: its columns (never the rich text) are read for entries on active records and matched in C#, so case rules are the same on SQLite and SQL Server. A number matches exactly in the forms "KB-0031", "kb-31", "KB 31", "0031" and "31" (one regular expression, `^(?:kb\s*-?\s*)?0*(\d{1,15})$`), and the text always also matches titles, as the sample's "Looking for KB-0031 and titles that contain '31'" says. Each item carries `displayNumber` and `tags` too: the approved sample shows the tags. The operation is `ListAllKnowledgeEntries` (`ListKnowledgeEntries` is the record's list).
4. **Styles live in global stylesheets**, not component styles: `controls.css`, `components.css`, `register.css` and `record.css` next to the existing `tokens.css`, `base.css` and `forms.css`, imported by `styles.css`. They keep the samples' class names, so the built screens can be checked against the samples line by line, and they stay under the production build's per-component style budget (4 kB). The samples' sizes go into `tokens.css` as their own block, as the sign-in sizes did. The samples' `.input` (36 px) would change the sign-in page's 48 px `.input` in `forms.css`, so the compact one is a modifier, `.input--sm`. Icons are an `app-icon` component drawing the samples' SVG paths inline (no sprite file, nothing fetched); its host takes no box (`display: contents`), so the samples' two child-combinator rules on icons become `> app-icon .ico`.
5. **Preferences are saved 400 ms after the last change**, the whole object with one `PUT`, so a few clicks make one request and the last write wins. `PreferencesService` keeps what `GET me/preferences` returned (unknown keys included) in a signal. The app initializer reads them right after the session check (`startSession`), so the theme applies before the first screen; an effect on `AuthService.user()` reads them after a sign-in and forgets them at sign-out, so the sign-in page follows the system theme and a shared machine never shows the last person's choice. The shell saves a waiting change before signing out (`flush`). Changes are kept apart from what was read and laid over it (page sizes merged by list), so a change made while the preferences load, or after reading them failed, never replaces keys it hasn't seen; nothing is saved until they have been read (a save reads them first when the first read failed).
6. **The retry interceptor runs first** (`withInterceptors([antiforgeryRetryInterceptor, authErrorInterceptor])`) and acts only on unsafe requests to the app's own `/api/` (the 401 handler's `isApiRequest`, now exported). It fetches `GET auth/antiforgery` (marked as a session request, so a 401 there never redirects) and sends the request again once, with the new token set explicitly: Angular's XSRF interceptor runs before functional interceptors, so the request it receives already carries the old header (a test shows the retry would otherwise repeat the stale token). A second refusal reaches the caller as the API sent it; when the token fetch itself fails, the caller gets that failure (a test pins each).
7. **Days are counted on the UTC calendar** (`isoDay`, `daysBetween`), as the API counts review and expiry dates, and "now" comes from an injectable `CLOCK` so tests fix today. Dates are written as UTC days ("Oct 15, 2026" whatever the time zone), review and change dates included; only a knowledge entry's added date is written in local time (`formatMoment`), so near midnight it can be a day off its "3 weeks ago".
8. **The registry is a map provided through a token.** `FIELD_TYPES` (`fields/field-types.ts`) maps each `GET field-types` key to its display component, its "is empty" rule (the server's `HasValue`, mirrored) and its layout (`inline` in the record page's grid, `wide` across it, `block` on its own for servers, contacts, certificates, secrets, their lists and tables). `FieldValue` shows a value through `NgComponentOutlet`; it, lists and tables read the map from `FIELD_TYPE_REGISTRY`, provided by `provideFieldTypes()` in the app config: the map lists them, so importing it would be circular. A key the map doesn't own (`Object.hasOwn`, so `toString` and `__proto__` are unknown too) shows its JSON read-only with a note.
9. **Rich text is prepared in an inert template**, then bound with `[innerHTML]`, so Angular's sanitizer checks it again. Preparation maps `attachment:{guid}` images and links to `/api/v1/attachments/{guid}`, drops images from anywhere else, opens web links and attachment links in a new tab with `rel="noopener noreferrer"` (a file never replaces the app), and removes any other `href`. Nothing calls `bypassSecurityTrust…`.
10. **A link is followed only when `safeLink` allows it:** a parsed `http:`/`https:` URL without a user name or password (which can disguise the real host), or a `mailto:`. Phone numbers become `tel:` links of dialable characters only (an extension such as `x4412` stays a link, as in the samples); email addresses become `mailto:` only when they are plainly one address, with nothing that could add recipients, headers or a body (`,` `;` `?` `&` `%`) or break out of the address (`<` `>` `"` `#` `/` `\`).
11. **Shared lookups and names are read once.** `LookupsService` reads the four lookup lists the screens use (types, classes with their review cycles, environments, link types) together when first needed; a list asked for first inside another resource's parameters could not start its own request there. `RecordNames` finds the name and kind of a record known only by id (a "Link to a system" field), as a system and then as a component, once per id.
12. **Test helpers are called `testing.ts`** and are left out of the app build (`tsconfig.app.json`), so specs can share them without exporting from a spec file.

## Conventions for every task

- Start from `main` after PRs #14 (the spec) and #15 (the 2a samples) were merged, on a new branch `feature/2a-reading`. Both plans run on that branch: 2a-1, then 2a-2.
- Run all commands from the repo root (the folder that holds `Vitals.slnx`); client commands say `cd client` in a subshell, so the next block starts at the root again.
- Start every shell with `export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1`, and make sure `node --version` is 24.15 or later (for example `nvm use 24`). If `client/node_modules` is missing, run `(cd client && npm ci)` once.
- `TreatWarningsAsErrors` is on for .NET, and ESLint must report nothing. Fix warnings; never suppress them.
- Commit with `git add` and explicit paths. Never `git add -A` or `git add .`.
- Commit messages end with the trailer `Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>`; an agent executing the plan names its own model there, as the earlier phases did.
- No migrations. Namespaces as in the files around them. Client files: `client/src/app/<area>/`, one component per file, kebab-case names without type suffixes, standalone and OnPush, state in signals.
- When a step says "In `file`, replace", the text to find occurs exactly once in the file; "Replace the whole of `file`" means exactly that.
- **Counts at the start:** Core 429, Data 565, Api 655 tests; the client 112. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Data/Records/RecordService.Lists.cs              q, aliases, expiringSoon and soonestExpiry
src/Vitals.Data/Knowledge/KnowledgeEntryService.cs          ListAsync: the knowledge list
src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs           q on GET systems
src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs              GET knowledge-entries
src/Vitals.Api/Contracts/{RecordContracts,KnowledgeContracts}.cs
tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs, Knowledge/KnowledgeEntryListTests.cs
tests/Vitals.Api.Tests/{SystemEndpointsTests,KnowledgeEntryEndpointsTests,EndpointProtectionTests,AntiforgeryAndLimitTests}.cs
client/src/app/api/schema.d.ts (generated), api/types.ts
client/src/styles.css, styles/{tokens,base}.css, styles/{controls,components,register,record}.css
client/src/app/shared/  icon, dates, expiry-tag, copy-button, toast.service, toasts, problems, pager, lookups.service, record-names.service
client/src/app/preferences/  preferences.service, theme-switch
client/src/app/auth/antiforgery-retry.interceptor.ts, auth-error.interceptor.ts (isApiRequest exported)
client/src/app/app.config.ts (startSession, the retry, provideFieldTypes), shell/shell.ts (theme switch, toasts, flush)
client/src/app/fields/  field-type, field-types, field-value, values, links, rich-text, record-context, secret-value, testing
client/src/app/fields/types/  text, rich-text, number, date, checkbox, url, ip-address, host-name, contact, server, secret,
                              certificate, attachment, list, table, record-link, external-reference, unknown
client/tsconfig.app.json (testing.ts left out of the app)
```

---

### Task 1: `GET systems?q=`: part of a name or any alias

`ListSystemsAsync` already reads the list's summary columns into memory and filters there (the owner filter works this way). It now reads `Aliases` too (a JSON column, read whole), matches `q` against the name and every alias ignoring case, and returns each system's aliases so the list can say which one matched (Decision 1: a `q` over 100 characters after trimming is a 400).

**Files:**
- Modify: `src/Vitals.Api/Contracts/RecordContracts.cs`, `src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs`, `src/Vitals.Data/Records/RecordService.Lists.cs`
- Test: `tests/Vitals.Api.Tests/SystemEndpointsTests.cs`, `tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs`
- Regenerate: `client/src/app/api/schema.d.ts` (`npm run generate:api`)

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/SystemEndpointsTests.cs`, replace:

```csharp

    [Fact]
    public async Task Bad_paging_is_a_validation_problem_at_page_and_page_size()
    {
```

with:

```csharp

    [Fact]
    public async Task The_list_finds_a_system_by_part_of_an_alias_ignoring_case_and_names_its_aliases()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var alias = RecordApi.UniqueName("HRIS");
        var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Harbor HR"));
        body["aliases"] = new JsonArray("Harbor", alias);
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var page = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?q={Uri.EscapeDataString($"  {alias[2..].ToLowerInvariant()}  ")}");

        var item = Assert.Single(page!["items"]!.AsArray())!;
        Assert.Equal(body["name"]!.GetValue<string>(), item["name"]!.GetValue<string>());
        Assert.Equal(["Harbor", alias], item["aliases"]!.AsArray().Select(a => a!.GetValue<string>()));
    }

    [Fact]
    public async Task A_name_filter_over_100_characters_is_a_validation_problem_at_q()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync($"/api/v1/systems?q={new string('x', 101)}")).ErrorsAsync();

        Assert.Equal(["Use at most 100 characters."], errors["q"]);
    }

    [Fact]
    public async Task Bad_paging_is_a_validation_problem_at_page_and_page_size()
    {
```

In `tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs`, replace:

```csharp

    [Fact]
    public async Task Archived_systems_are_listed_only_when_asked_for()
    {
```

with:

```csharp

    [Fact]
    public async Task The_name_filter_matches_part_of_a_name_or_an_alias_ignoring_case()
    {
        await CreateSystemAsync(SystemInput("Harbor HR") with { Aliases = ["HRIS", "the HR system"] });
        await CreateSystemAsync(SystemInput("Permit Portal") with { Aliases = ["ePermits"] });
        await CreateSystemAsync(SystemInput("Keystone Access") with { Aliases = ["Badges"] });

        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery(Q: "hris"))).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(Q: "PERMIT"))).Items.Select(s => s.Name));
        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery(Q: "  harbor h  "))).Items.Select(s => s.Name));
        Assert.Equal(["Harbor HR", "Keystone Access", "Permit Portal"], (await ListAsync(new SystemListQuery(Q: "S"))).Items.Select(s => s.Name));
        Assert.Equal(["Keystone Access"], (await ListAsync(new SystemListQuery(Q: "badge"))).Items.Select(s => s.Name));
        Assert.Empty((await ListAsync(new SystemListQuery(Q: "payroll"))).Items);
        Assert.Equal(3, (await ListAsync(new SystemListQuery(Q: "   "))).Total);
    }

    [Fact]
    public async Task Listed_systems_carry_their_aliases()
    {
        await CreateSystemAsync(SystemInput("Harbor HR") with { Aliases = ["HRIS", "Harbor", "the HR system"] });
        await CreateSystemAsync(SystemInput("Keystone Access"));

        var page = await ListAsync(new SystemListQuery());

        Assert.Equal(["HRIS", "Harbor", "the HR system"], page.Items[0].Aliases);
        Assert.Empty(page.Items[1].Aliases);
    }

    [Fact]
    public async Task A_name_filter_longer_than_the_limit_is_invalid()
    {
        await using var db = Database.CreateContext();

        var result = await Records(db).ListSystemsAsync(new SystemListQuery(Q: new string('a', RecordService.MaxQueryLength + 1)));
        var trimmed = await Records(db).ListSystemsAsync(new SystemListQuery(Q: $"  {new string('a', RecordService.MaxQueryLength)}  "));

        Assert.Equal([new FieldError("q", "Use at most 100 characters.")], result.Errors);
        Assert.True(trimmed.IsOk);
    }

    [Fact]
    public async Task Archived_systems_are_listed_only_when_asked_for()
    {
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS0117: 'RecordService' does not contain a definition for 'MaxQueryLength' 
error CS1061: 'SystemSummary' does not contain a definition for 'Aliases' and no accessible extension method 'Aliases' accepting a first argument of type 'SystemSummary' could be found (are you missing a using directive or an assembly reference?) 
error CS1739: The best overload for 'SystemListQuery' does not have a parameter named 'Q' 
```

The API tests compile; they fail at run time until Step 3 (`q` is ignored and `aliases` is missing).

- [ ] **Step 3: Implement**

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp

/// <summary>A system in the systems list.</summary>
public sealed record SystemListItemResponse(
    Guid Id,
    string Name,
    string? ShortDescription,
    string? TypeCode,
    string? ClassCode,
```

with:

```csharp

/// <summary>A system in the systems list.</summary>
/// <param name="Aliases">Every alias, so the list can say which one a name filter matched.</param>
public sealed record SystemListItemResponse(
    Guid Id,
    string Name,
    string? ShortDescription,
    IReadOnlyList<string> Aliases,
    string? TypeCode,
    string? ClassCode,
```

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp
        system.Name,
        system.ShortDescription,
        system.TypeCode,
        system.ClassCode,
```

with:

```csharp
        system.Name,
        system.ShortDescription,
        system.Aliases,
        system.TypeCode,
        system.ClassCode,
```

In `src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs`, replace:

```csharp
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
```

with:

```csharp
                    string? owner = null,
                    [FromQuery(Name = "template")] Guid? templateId = null,
                    bool archived = false,
                    string? q = null) =>
                ApiResults.Ok(
                    await records.ListSystemsAsync(new SystemListQuery(page, pageSize, typeCode, classCode, owner, templateId, archived, q), cancellationToken),
                    SystemListItemResponse.Page))
            .Produces<PagedResult<SystemListItemResponse>>()
            .ProducesValidationProblem()
            .WithName("ListSystems")
            .WithSummary("Lists systems by name, one page at a time. Filters: q (part of the name or of any alias, at most 100 characters), type and class codes, part of the owner's name or email, template id, and archived (false lists active systems).");

        systems.MapGet("/{id:guid}", async (Guid id, RecordService records, CancellationToken cancellationToken) =>
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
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
```

with:

```csharp
namespace Vitals.Data.Records;

/// <summary>
/// <c>GET systems</c> (spec 5). Filters match ignoring case; <paramref name="Owner"/> matches part of the owner's name
/// or email, and <paramref name="Q"/> part of the name or of any alias (sub-project 2 spec 5). <paramref name="Archived"/>
/// false lists active systems (the default), true lists archived ones.
/// </summary>
public sealed record SystemListQuery(
    int Page = 1,
    int PageSize = 25,
    string? TypeCode = null,
    string? ClassCode = null,
    string? Owner = null,
    Guid? TemplateId = null,
    bool Archived = false,
    string? Q = null);

public sealed record SystemSummary(
    Guid Id,
    string Name,
    string? ShortDescription,
    IReadOnlyList<string> Aliases,
    string? TypeCode,
    string? ClassCode,
    string? OwnerName,
    string? OwnerEmail,
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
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
```

with:

```csharp
public sealed partial class RecordService
{
    public const int MaxPageSize = 200;

    /// <summary>The longest name filter accepted, after trimming.</summary>
    public const int MaxQueryLength = 100;

    /// <summary>
    /// Systems ordered by name. At a few hundred systems the summary columns (never the document) are read and then
    /// filtered, sorted and paged in memory, so text compares the same way on SQLite and SQL Server and nothing is
    /// queried inside JSON (the aliases are a JSON column, read whole).
    /// </summary>
    public async Task<OperationResult<PagedResult<SystemSummary>>> ListSystemsAsync(SystemListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        if (errors.Count > 0)
        {
```

with:

```csharp

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        var q = query.Q?.Trim();
        if (q?.Length > MaxQueryLength)
        {
            errors.Add(new FieldError("q", $"Use at most {MaxQueryLength} characters."));
        }

        if (errors.Count > 0)
        {
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
            {
                s.Id,
                s.Name,
                s.ShortDescription,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
```

with:

```csharp
            {
                s.Id,
                s.Name,
                s.ShortDescription,
                s.Aliases,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
        var type = query.TypeCode?.Trim();
        var systemClass = query.ClassCode?.Trim();
        var owner = query.Owner?.Trim();
        var matching = rows
            .Where(s => string.IsNullOrEmpty(type) || string.Equals(s.TypeCode, type, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(systemClass) || string.Equals(s.ClassCode, systemClass, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(owner)
                || (s.OwnerName?.Contains(owner, StringComparison.OrdinalIgnoreCase) ?? false)
```

with:

```csharp
        var type = query.TypeCode?.Trim();
        var systemClass = query.ClassCode?.Trim();
        var owner = query.Owner?.Trim();
        var matching = rows
            .Where(s => string.IsNullOrEmpty(q)
                || s.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Aliases.Any(alias => alias.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .Where(s => string.IsNullOrEmpty(type) || string.Equals(s.TypeCode, type, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(systemClass) || string.Equals(s.ClassCode, systemClass, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(owner)
                || (s.OwnerName?.Contains(owner, StringComparison.OrdinalIgnoreCase) ?? false)
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
            .Select(s => new SystemSummary(
                s.Id,
                s.Name,
                s.ShortDescription,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
```

with:

```csharp
            .Select(s => new SystemSummary(
                s.Id,
                s.Name,
                s.ShortDescription,
                s.Aliases,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test tests/Vitals.Data.Tests --no-build --filter "FullyQualifiedName~RecordServiceReadTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~SystemEndpointsTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
git diff --stat client/src/app/api/schema.d.ts | tail -1
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:    16, Skipped:     0, Total:    16
Passed!  - Failed:     0, Passed:    14, Skipped:     0, Total:    14
src/app/api/schema.d.ts matches the API.
 1 file changed, 3 insertions(+), 1 deletion(-)
```

The regenerated `schema.d.ts` gains `q` on `ListSystems` and `aliases: string[]` on `SystemListItemResponse`.

- [ ] **Step 5: Commit**

```bash
git add client/src/app/api/schema.d.ts \
  src/Vitals.Api/Contracts/RecordContracts.cs \
  src/Vitals.Api/Endpoints/SystemRecordEndpoints.cs \
  src/Vitals.Data/Records/RecordService.Lists.cs \
  tests/Vitals.Api.Tests/SystemEndpointsTests.cs \
  tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs
git commit -m "feat(api): GET systems?q= matches names and aliases; list items carry aliases

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: `expiringSoon` and `soonestExpiry` on systems-list items

For the systems on the page only, one query reads their certificate and secret watches that have expired or expire within 30 days, with each watch's record's archive state; C# then applies the archive rule (spec 2 §5.2, Decision 2). The Data tests' clock says today is 2026-10-03, so the window ends on 2026-11-02.

**Files:**
- Modify: `src/Vitals.Api/Contracts/RecordContracts.cs`, `src/Vitals.Data/Records/RecordService.Lists.cs`
- Test: `tests/Vitals.Api.Tests/SystemEndpointsTests.cs`, `tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs`
- Regenerate: `client/src/app/api/schema.d.ts` (`npm run generate:api`)

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/SystemEndpointsTests.cs`, replace:

```csharp

    [Fact]
    public async Task A_name_filter_over_100_characters_is_a_validation_problem_at_q()
    {
```

with:

```csharp

    [Fact]
    public async Task List_items_count_certificates_and_secrets_expiring_within_30_days_and_name_the_soonest_date()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Keystone Access"));
        body["extraFields"] = new JsonArray(new JsonObject
        {
            ["key"] = "certificates",
            ["section"] = "overview",
            ["label"] = "Certificates",
            ["type"] = "list",
            ["settings"] = new JsonObject { ["itemType"] = "certificate" },
        });
        body["values"] = new JsonObject
        {
            ["certificates"] = new JsonArray(
                new JsonObject { ["subject"] = "keystone-mgmt", ["expiresOn"] = today.AddDays(30).ToString("yyyy-MM-dd") },
                new JsonObject { ["subject"] = "keystone-app", ["expiresOn"] = today.AddDays(6).ToString("yyyy-MM-dd") },
                new JsonObject { ["subject"] = "keystone-int", ["expiresOn"] = today.AddDays(31).ToString("yyyy-MM-dd") }),
        };
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);

        var page = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?q={Uri.EscapeDataString(body["name"]!.GetValue<string>())}");

        var item = Assert.Single(page!["items"]!.AsArray())!;
        Assert.Equal(2, item["expiringSoon"]!.GetValue<int>());
        Assert.Equal(today.AddDays(6).ToString("yyyy-MM-dd"), item["soonestExpiry"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_name_filter_over_100_characters_is_a_validation_problem_at_q()
    {
```

In `tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs`, replace:

```csharp

    [Fact]
    public async Task Paging_outside_the_limits_is_invalid()
    {
```

with:

```csharp

    [Fact]
    public async Task Listed_systems_count_certificates_and_secrets_that_expire_within_30_days_with_their_components()
    {
        // Today is 2026-10-03, so the window ends on 2026-11-02. The renewal date is watched too, but it is not a
        // certificate or a secret; the archived component's secret no longer counts.
        var system = await CreateSystemAsync(SystemInput("Harbor HR", """
            {
              "renewalDate": "2026-10-10",
              "certificates": [
                { "subject": "harbor.riverton.example", "expiresOn": "2026-11-02" },
                { "subject": "harbor-int.riverton.example", "expiresOn": "2026-11-03" }
              ]
            }
            """));
        await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-09-30" } ] }
            """));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-09-01" } ] }
            """));
        await ArchiveDirectlyAsync(retired.Id);
        await CreateSystemAsync(SystemInput("Keystone Access"));

        var page = await ListAsync(new SystemListQuery());

        Assert.Equal((2, new DateOnly(2026, 9, 30)), (page.Items[0].ExpiringSoon, page.Items[0].SoonestExpiry));
        Assert.Equal((0, (DateOnly?)null), (page.Items[1].ExpiringSoon, page.Items[1].SoonestExpiry));
    }

    [Fact]
    public async Task An_archived_system_counts_its_own_items_and_those_of_the_components_archived_with_it()
    {
        var system = await CreateSystemAsync(SystemInput("PeopleTrack", """
            { "certificates": [ { "subject": "peopletrack.riverton.example", "expiresOn": "2026-10-20" } ] }
            """));
        var feed = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_peopletrack", "expiresOn": "2026-10-04" } ] }
            """));
        var earlier = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-09-01" } ] }
            """));
        var batch = Guid.NewGuid();
        await ArchiveDirectlyAsync(earlier.Id);
        await ArchiveDirectlyAsync(feed.Id, batch);
        await ArchiveDirectlyAsync(system.Id, batch);

        var item = Assert.Single((await ListAsync(new SystemListQuery(Archived: true))).Items);

        Assert.Equal((2, new DateOnly(2026, 10, 4)), (item.ExpiringSoon, item.SoonestExpiry));
    }

    [Fact]
    public async Task Paging_outside_the_limits_is_invalid()
    {
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS1061: 'SystemSummary' does not contain a definition for 'ExpiringSoon' and no accessible extension method 'ExpiringSoon' accepting a first argument of type 'SystemSummary' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'SystemSummary' does not contain a definition for 'SoonestExpiry' and no accessible extension method 'SoonestExpiry' accepting a first argument of type 'SystemSummary' could be found (are you missing a using directive or an assembly reference?) 
```

- [ ] **Step 3: Implement**

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp
/// <summary>A system in the systems list.</summary>
/// <param name="Aliases">Every alias, so the list can say which one a name filter matched.</param>
public sealed record SystemListItemResponse(
    Guid Id,
```

with:

```csharp
/// <summary>A system in the systems list.</summary>
/// <param name="Aliases">Every alias, so the list can say which one a name filter matched.</param>
/// <param name="ExpiringSoon">
/// Certificates and secrets of the system and its components that have expired or expire within 30 days (today is the
/// UTC day). An active system leaves out archived components; an archived one counts the components archived with it.
/// </param>
/// <param name="SoonestExpiry">The earliest expiry date among the counted items, or null when there are none.</param>
public sealed record SystemListItemResponse(
    Guid Id,
```

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt)
{
    public static SystemListItemResponse From(SystemSummary system) => new(
```

with:

```csharp
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt,
    int ExpiringSoon,
    DateOnly? SoonestExpiry)
{
    public static SystemListItemResponse From(SystemSummary system) => new(
```

In `src/Vitals.Api/Contracts/RecordContracts.cs`, replace:

```csharp
        system.LastReviewedAt,
        system.IsArchived,
        system.UpdatedAt);

    public static PagedResult<SystemListItemResponse> Page(PagedResult<SystemSummary> page) =>
```

with:

```csharp
        system.LastReviewedAt,
        system.IsArchived,
        system.UpdatedAt,
        system.ExpiringSoon,
        system.SoonestExpiry);

    public static PagedResult<SystemListItemResponse> Page(PagedResult<SystemSummary> page) =>
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt);

/// <summary>One page of a list, with the total across all pages.</summary>
```

with:

```csharp
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt,
    int ExpiringSoon,
    DateOnly? SoonestExpiry);

/// <summary>One page of a list, with the total across all pages.</summary>
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
    /// <summary>The longest name filter accepted, after trimming.</summary>
    public const int MaxQueryLength = 100;

    /// <summary>
```

with:

```csharp
    /// <summary>The longest name filter accepted, after trimming.</summary>
    public const int MaxQueryLength = 100;

    /// <summary>A certificate or secret counts as expiring soon when it expires within this many days, or already has.</summary>
    public const int ExpiringSoonDays = 30;

    /// <summary>
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
                s.LastReviewedAt,
                s.IsArchived,
                s.CreatedAt,
                s.UpdatedAt,
```

with:

```csharp
                s.LastReviewedAt,
                s.IsArchived,
                s.ArchiveBatchId,
                s.CreatedAt,
                s.UpdatedAt,
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
            .ToList();

        var page = matching
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .Select(s => new SystemSummary(
                s.Id,
```

with:

```csharp
            .ToList();

        var pageRows = matching
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .ToList();
        var expiring = await ExpiringSoonAsync(pageRows.Select(s => (s.Id, s.IsArchived, s.ArchiveBatchId)).ToList(), cancellationToken);
        var page = pageRows
            .Select(s => new SystemSummary(
                s.Id,
```

In `src/Vitals.Data/Records/RecordService.Lists.cs`, replace:

```csharp
                s.LastReviewedAt,
                s.IsArchived,
                s.UpdatedAt))
            .ToList();
        return OperationResult<PagedResult<SystemSummary>>.Ok(new PagedResult<SystemSummary>(page, matching.Count, query.Page, query.PageSize));
    }

```

with:

```csharp
                s.LastReviewedAt,
                s.IsArchived,
                s.UpdatedAt,
                expiring.TryGetValue(s.Id, out var soon) ? soon.Count : 0,
                expiring.TryGetValue(s.Id, out soon) ? soon.Soonest : null))
            .ToList();
        return OperationResult<PagedResult<SystemSummary>>.Ok(new PagedResult<SystemSummary>(page, matching.Count, query.Page, query.PageSize));
    }

    /// <summary>
    /// For each system, how many certificates and secrets have expired or expire within <see cref="ExpiringSoonDays"/>
    /// days (today is the UTC day, as for review dates), counting those of its components, and the soonest of their
    /// dates. Read from <c>ExpiryWatches</c>. An active system counts its active components only; an archived system
    /// counts its own items and those of the components archived with it (the same archive batch).
    /// </summary>
    private async Task<Dictionary<Guid, (int Count, DateOnly Soonest)>> ExpiringSoonAsync(
        IReadOnlyList<(Guid Id, bool IsArchived, Guid? ArchiveBatchId)> systems,
        CancellationToken cancellationToken)
    {
        if (systems.Count == 0)
        {
            return [];
        }

        var limit = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(ExpiringSoonDays);
        var ids = systems.Select(s => s.Id).ToList();
        var watches = await db.ExpiryWatches
            .AsNoTracking()
            .Where(w => ids.Contains(w.SystemId) && (w.Kind == WatchKind.Certificate || w.Kind == WatchKind.Secret) && w.ExpiresOn <= limit)
            .Join(db.Records, w => w.RecordId, r => r.Id, (w, r) => new { w.SystemId, w.RecordId, w.ExpiresOn, r.IsArchived, r.ArchiveBatchId })
            .ToListAsync(cancellationToken);
        var bySystem = systems.ToDictionary(s => s.Id);
        return watches
            .Where(w =>
            {
                var system = bySystem[w.SystemId];
                return w.RecordId == system.Id
                    || (system.IsArchived
                        ? w.IsArchived && w.ArchiveBatchId is not null && w.ArchiveBatchId == system.ArchiveBatchId
                        : !w.IsArchived);
            })
            .GroupBy(w => w.SystemId)
            .ToDictionary(g => g.Key, g => (g.Count(), g.Min(w => w.ExpiresOn)));
    }

```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test tests/Vitals.Data.Tests --no-build --filter "FullyQualifiedName~RecordServiceReadTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~SystemEndpointsTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
git diff --stat client/src/app/api/schema.d.ts | tail -1
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18
Passed!  - Failed:     0, Passed:    15, Skipped:     0, Total:    15
src/app/api/schema.d.ts matches the API.
 1 file changed, 4 insertions(+)
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/api/schema.d.ts \
  src/Vitals.Api/Contracts/RecordContracts.cs \
  src/Vitals.Data/Records/RecordService.Lists.cs \
  tests/Vitals.Api.Tests/SystemEndpointsTests.cs \
  tests/Vitals.Data.Tests/Records/RecordServiceReadTests.cs
git commit -m "feat(api): systems-list items count certificates and secrets expiring within 30 days

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: `GET knowledge-entries`: every entry, by number or title

`KnowledgeEntryService.ListAsync` reads the columns of every entry on an active record, with its record's name and, for a component, its system's id; filters by number or title in C#; orders newest first (by `createdAt`, then number); pages; and names each component's system (Decision 3). The endpoint joins the existing `/knowledge-entries` group, open to Readers, and `EndpointProtectionTests` lists it. This task ends the "API" checkpoint of spec 2 §9 with the whole .NET suite green.

**Files:**
- Modify: `src/Vitals.Api/Contracts/KnowledgeContracts.cs`, `src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs`, `src/Vitals.Data/Knowledge/KnowledgeEntryService.cs`
- Test: `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Api.Tests/KnowledgeEntryEndpointsTests.cs`, `tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryListTests.cs`
- Regenerate: `client/src/app/api/schema.d.ts` (`npm run generate:api`)

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

```csharp
        { "GET api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanEdit },
        { "GET api/v1/knowledge-entries/{id:guid}", Policies.CanRead },
        { "PUT api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
```

with:

```csharp
        { "GET api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanRead },
        { "POST api/v1/records/{recordId:guid}/knowledge-entries", Policies.CanEdit },
        { "GET api/v1/knowledge-entries", Policies.CanRead },
        { "GET api/v1/knowledge-entries/{id:guid}", Policies.CanRead },
        { "PUT api/v1/knowledge-entries/{id:guid}", Policies.CanEdit },
```

In `tests/Vitals.Api.Tests/KnowledgeEntryEndpointsTests.cs`, replace:

```csharp
        Assert.Equal("component", withComponents![0]!["recordKind"]!.GetValue<string>());
        Assert.Equal("Payroll export feed", withComponents[0]!["recordName"]!.GetValue<string>());
    }

```

with:

```csharp
        Assert.Equal("component", withComponents![0]!["recordKind"]!.GetValue<string>());
        Assert.Equal("Payroll export feed", withComponents[0]!["recordName"]!.GetValue<string>());
    }

    [Fact]
    public async Task Readers_list_every_entry_newest_first_with_its_record_and_system()
    {
        var (editor, system) = await SystemAsync();
        var templates = await factory.ReferenceDataAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = "Payroll export feed", templateId = templates.Component })).JsonAsync();
        var title = RecordApi.UniqueName("Export");
        var older = await CreateAsync(editor, system.Id(), $"{title} on the system");
        var newer = await CreateAsync(editor, component.Id(), $"{title} on the component");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var page = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/knowledge-entries?q={Uri.EscapeDataString(title.ToUpperInvariant())}&pageSize=10");
        var byNumber = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/knowledge-entries?q=kb-{newer["number"]!.GetValue<long>()}");

        Assert.Equal(2, page!["total"]!.GetValue<int>());
        var items = page["items"]!.AsArray();
        Assert.Equal([newer.Id(), older.Id()], items.Select(i => i!.Id()));
        Assert.Equal(newer["displayNumber"]!.GetValue<string>(), items[0]!["displayNumber"]!.GetValue<string>());
        Assert.Equal("component", items[0]!["recordKind"]!.GetValue<string>());
        Assert.Equal(component.Id(), items[0]!["recordId"]!.GetValue<Guid>());
        Assert.Equal("Payroll export feed", items[0]!["recordName"]!.GetValue<string>());
        Assert.Equal(system["name"]!.GetValue<string>(), items[0]!["systemName"]!.GetValue<string>());
        Assert.Null(items[1]!["systemName"]);
        Assert.Equal(["payroll", "sftp"], items[0]!["tags"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Contains(newer.Id(), byNumber!["items"]!.AsArray().Select(i => i!.Id()));
    }

    [Fact]
    public async Task Bad_paging_and_an_overlong_filter_are_validation_problems()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync($"/api/v1/knowledge-entries?page=0&pageSize=201&q={new string('x', 101)}")).ErrorsAsync();

        Assert.Equal(["Use a page number of 1 or more."], errors["page"]);
        Assert.Equal(["Use a page size from 1 to 200."], errors["pageSize"]);
        Assert.Equal(["Use at most 100 characters."], errors["q"]);
    }

```

Create `tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryListTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Knowledge;

public sealed class KnowledgeEntryListTests : RecordTestBase
{
    private KnowledgeEntryService Service(VitalsDbContext db) => new(db, Registry, Clock, User);

    private async Task AddAsync(Guid recordId, long number, string title, DateTime createdAt, params string[] tags)
    {
        await using var db = Database.CreateContext();
        db.KnowledgeEntries.Add(new KnowledgeEntryEntity
        {
            Number = number,
            RecordId = recordId,
            Title = title,
            Solution = "<p>Fixed.</p>",
            Tags = [.. tags],
            CreatedAt = createdAt,
            CreatedBy = "Test",
            UpdatedAt = createdAt,
            UpdatedBy = "Test",
        });
        await db.SaveChangesAsync();
    }

    private async Task<PagedResult<KnowledgeListItem>> ListAsync(KnowledgeListQuery query)
    {
        await using var db = Database.CreateContext();
        var result = await Service(db).ListAsync(query);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task ArchiveDirectlyAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        var record = await db.Records.SingleAsync(r => r.Id == id);
        record.IsArchived = true;
        record.ArchiveBatchId = Guid.NewGuid();
        await db.SaveChangesAsync();
    }

    /// <summary>Harbor HR with KB-0008 and KB-0019, its Payroll export feed with KB-0031, and Permit Portal with KB-0035.</summary>
    private async Task<(RecordDetails Harbor, RecordDetails Feed, RecordDetails Permits)> SampleAsync()
    {
        var harbor = await CreateSystemAsync();
        var feed = await CreateComponentAsync(harbor.Id);
        var permits = await CreateSystemAsync(SystemInput("Permit Portal"));
        await AddAsync(harbor.Id, 8, "Open enrollment cutover checklist", new DateTime(2025, 11, 3, 15, 0, 0, DateTimeKind.Utc), "checklist");
        await AddAsync(feed.Id, 31, "Payroll export fails with SFTP timeout", new DateTime(2026, 9, 12, 15, 0, 0, DateTimeKind.Utc), "sftp", "firewall");
        await AddAsync(harbor.Id, 19, "Benefits page loads blank in Edge", new DateTime(2026, 4, 8, 15, 0, 0, DateTimeKind.Utc));
        await AddAsync(permits.Id, 35, "Permit fee receipts are not emailed (KB 31 follow-up)", new DateTime(2026, 9, 18, 15, 0, 0, DateTimeKind.Utc), "email");
        return (harbor, feed, permits);
    }

    [Fact]
    public async Task Every_entry_is_listed_newest_first_with_the_record_it_is_filed_on()
    {
        var (harbor, feed, _) = await SampleAsync();

        var page = await ListAsync(new KnowledgeListQuery());

        Assert.Equal(4, page.Total);
        Assert.Equal(["KB-0035", "KB-0031", "KB-0019", "KB-0008"], page.Items.Select(k => k.DisplayNumber));
        var entry = page.Items[1];
        Assert.Equal((31L, "Payroll export fails with SFTP timeout"), (entry.Number, entry.Title));
        Assert.Equal((feed.Id, "Payroll export feed", RecordKind.Component, "Harbor HR"), (entry.RecordId, entry.RecordName, entry.RecordKind, entry.SystemName));
        Assert.Equal(["sftp", "firewall"], entry.Tags);
        Assert.Equal(new DateTime(2026, 9, 12, 15, 0, 0, DateTimeKind.Utc), entry.CreatedAt);
        Assert.Equal((harbor.Id, RecordKind.System, (string?)null), (page.Items[2].RecordId, page.Items[2].RecordKind, page.Items[2].SystemName));
    }

    [Fact]
    public async Task Entries_created_at_the_same_moment_are_ordered_by_number_newest_first()
    {
        var harbor = await CreateSystemAsync();
        await AddAsync(harbor.Id, 3, "Third", TestData.Now);
        await AddAsync(harbor.Id, 4, "Fourth", TestData.Now);

        Assert.Equal([4L, 3L], (await ListAsync(new KnowledgeListQuery())).Items.Select(k => k.Number));
    }

    [Theory]
    [InlineData("KB-0031")]
    [InlineData("kb-31")]
    [InlineData("KB 31")]
    [InlineData("0031")]
    [InlineData(" 31 ")]
    public async Task A_number_in_any_accepted_form_finds_that_entry_and_titles_that_contain_the_text(string q)
    {
        await SampleAsync();

        var page = await ListAsync(new KnowledgeListQuery(Q: q));

        // "31" and "KB 31" also appear in KB-0035's title; the other forms match only the number.
        var expected = q.Trim() is "31" or "KB 31" ? new[] { 35L, 31L } : [31L];
        Assert.Equal(expected, page.Items.Select(k => k.Number));
    }

    [Fact]
    public async Task A_number_matches_exactly_and_never_a_longer_number()
    {
        var harbor = await CreateSystemAsync();
        await AddAsync(harbor.Id, 3, "Three", TestData.Now);
        await AddAsync(harbor.Id, 31, "Thirty-one", TestData.Now);
        await AddAsync(harbor.Id, 310, "Three hundred and ten", TestData.Now);

        Assert.Equal([31L], (await ListAsync(new KnowledgeListQuery(Q: "kb-31"))).Items.Select(k => k.Number));
    }

    [Fact]
    public async Task Part_of_a_title_matches_ignoring_case()
    {
        await SampleAsync();

        Assert.Equal([31L], (await ListAsync(new KnowledgeListQuery(Q: "PAYROLL"))).Items.Select(k => k.Number));
        Assert.Equal([19L], (await ListAsync(new KnowledgeListQuery(Q: "blank in edge"))).Items.Select(k => k.Number));
        Assert.Empty((await ListAsync(new KnowledgeListQuery(Q: "vpn"))).Items);
    }

    [Fact]
    public async Task Entries_on_archived_records_are_left_out()
    {
        var (_, feed, permits) = await SampleAsync();
        await ArchiveDirectlyAsync(feed.Id);
        await ArchiveDirectlyAsync(permits.Id);

        Assert.Equal([19L, 8L], (await ListAsync(new KnowledgeListQuery())).Items.Select(k => k.Number));
    }

    [Fact]
    public async Task The_list_comes_one_page_at_a_time()
    {
        await SampleAsync();

        var second = await ListAsync(new KnowledgeListQuery(Page: 2, PageSize: 3));

        Assert.Equal((4, 2, 3), (second.Total, second.Page, second.PageSize));
        Assert.Equal([8L], second.Items.Select(k => k.Number));
    }

    [Fact]
    public async Task Paging_outside_the_limits_and_an_overlong_filter_are_invalid()
    {
        await using var db = Database.CreateContext();

        var result = await Service(db).ListAsync(new KnowledgeListQuery(Page: 0, PageSize: 201, Q: new string('a', 101)));

        Assert.Equal(
            [
                new FieldError("page", "Use a page number of 1 or more."),
                new FieldError("pageSize", "Use a page size from 1 to 200."),
                new FieldError("q", "Use at most 100 characters."),
            ],
            result.Errors);
    }
}
```

- [ ] **Step 2: Run them to see them fail**

```bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error CS[0-9]+: [^[]+" | sort -u
```

Expected:

```text
error CS0246: The type or namespace name 'KnowledgeListItem' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'KnowledgeListQuery' could not be found (are you missing a using directive or an assembly reference?) 
```

- [ ] **Step 3: Implement**

In `src/Vitals.Api/Contracts/KnowledgeContracts.cs`, replace:

```csharp
}

/// <summary>A new knowledge entry. Errors are keyed <c>title</c>, <c>symptoms</c>, <c>cause</c>, <c>solution</c> and <c>tags[i]</c>.</summary>
public sealed record CreateKnowledgeEntryRequest
```

with:

```csharp
}

/// <summary>An entry in the knowledge list: its number, title and tags, the record it is filed on, and when it was added.</summary>
/// <param name="DisplayNumber">How the number is shown and cited: KB-0031.</param>
/// <param name="SystemName">For an entry on a component, the name of the component's system; null for an entry on a system.</param>
public sealed record KnowledgeListItemResponse(
    Guid Id,
    long Number,
    string DisplayNumber,
    string Title,
    IReadOnlyList<string> Tags,
    Guid RecordId,
    string RecordName,
    RecordKind RecordKind,
    string? SystemName,
    DateTime CreatedAt)
{
    public static KnowledgeListItemResponse From(KnowledgeListItem k) =>
        new(k.Id, k.Number, k.DisplayNumber, k.Title, k.Tags, k.RecordId, k.RecordName, k.RecordKind, k.SystemName, k.CreatedAt);

    public static PagedResult<KnowledgeListItemResponse> Page(PagedResult<KnowledgeListItem> page) =>
        new(page.Items.Select(From).ToList(), page.Total, page.Page, page.PageSize);
}

/// <summary>A new knowledge entry. Errors are keyed <c>title</c>, <c>symptoms</c>, <c>cause</c>, <c>solution</c> and <c>tags[i]</c>.</summary>
public sealed record CreateKnowledgeEntryRequest
```

In `src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs`, replace:

```csharp
using Vitals.Api.Http;
using Vitals.Data.Knowledge;

namespace Vitals.Api.Endpoints;
```

with:

```csharp
using Vitals.Api.Http;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;
```

In `src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs`, replace:

```csharp
        var knowledge = api.MapGroup("/knowledge-entries").WithTags("Knowledge");

        knowledge.MapGet("/{id:guid}", async (Guid id, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Ok(await entries.GetAsync(id, cancellationToken), KnowledgeEntryResponse.From))
```

with:

```csharp
        var knowledge = api.MapGroup("/knowledge-entries").WithTags("Knowledge");

        knowledge.MapGet("", async (KnowledgeEntryService entries, CancellationToken cancellationToken, int page = 1, int pageSize = 25, string? q = null) =>
                ApiResults.Ok(await entries.ListAsync(new KnowledgeListQuery(page, pageSize, q), cancellationToken), KnowledgeListItemResponse.Page))
            .Produces<PagedResult<KnowledgeListItemResponse>>()
            .ProducesValidationProblem()
            .WithName("ListAllKnowledgeEntries")
            .WithSummary("Every knowledge entry on an active system or component, newest first, one page at a time. q matches a number exactly (KB-0031, kb-31 or 31) or part of a title, at most 100 characters.");

        knowledge.MapGet("/{id:guid}", async (Guid id, KnowledgeEntryService entries, CancellationToken cancellationToken) =>
                ApiResults.Ok(await entries.GetAsync(id, cancellationToken), KnowledgeEntryResponse.From))
```

In `src/Vitals.Data/Knowledge/KnowledgeEntryService.cs`, replace:

```csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
```

with:

```csharp
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
```

In `src/Vitals.Data/Knowledge/KnowledgeEntryService.cs`, replace:

```csharp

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
```

with:

```csharp

/// <summary>
/// <c>GET knowledge-entries</c> (sub-project 2 spec 5): every entry on an active record. <paramref name="Q"/> matches a
/// number exactly ("KB-0031", "kb-31", "KB 31", "0031" or "31") or part of a title ignoring case.
/// </summary>
public sealed record KnowledgeListQuery(int Page = 1, int PageSize = 25, string? Q = null);

/// <summary>An entry in the knowledge list, with the record it is filed on and, for a component, its system's name.</summary>
public sealed record KnowledgeListItem(
    Guid Id,
    long Number,
    string DisplayNumber,
    string Title,
    IReadOnlyList<string> Tags,
    Guid RecordId,
    string RecordName,
    RecordKind RecordKind,
    string? SystemName,
    DateTime CreatedAt);

/// <summary>
/// Knowledge entries (spec 4.5). They are saved on their own, so adding or editing one never touches the record or its
/// stamp. Numbers come from the <c>KnowledgeEntry</c> counter: a single-statement increment and a read inside one
/// transaction, so two saves can never take the same number. Archived records are read-only, entries included.
/// </summary>
public sealed partial class KnowledgeEntryService(VitalsDbContext db, FieldTypeRegistry registry, TimeProvider clock, ICurrentUser user)
{
    public const string CounterName = "KnowledgeEntry";
    public const int MaxTagLength = 100;

    /// <summary>The longest filter accepted by <see cref="ListAsync"/>, after trimming.</summary>
    public const int MaxQueryLength = 100;

    private const string RichTextType = "richText";
```

In `src/Vitals.Data/Knowledge/KnowledgeEntryService.cs`, replace:

```csharp
            : OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, (await RecordAsync(entry.RecordId, cancellationToken))!));
    }

    /// <summary>
```

with:

```csharp
            : OperationResult<KnowledgeEntryDetails>.Ok(ToDetails(entry, (await RecordAsync(entry.RecordId, cancellationToken))!));
    }

    /// <summary>
    /// Every entry on an active record (entries on archived records are left out), newest first: by
    /// <c>CreatedAt</c>, then by number. As for systems, the list's columns are read and then filtered, sorted and paged
    /// in memory, so text compares the same way on SQLite and SQL Server; at a department's scale that is cheap.
    /// </summary>
    public async Task<OperationResult<PagedResult<KnowledgeListItem>>> ListAsync(KnowledgeListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var q = query.Q?.Trim();
        var errors = new List<FieldError>();
        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > RecordService.MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {RecordService.MaxPageSize}."));
        }

        if (q?.Length > MaxQueryLength)
        {
            errors.Add(new FieldError("q", $"Use at most {MaxQueryLength} characters."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<KnowledgeListItem>>.Invalid(errors);
        }

        var rows = await db.KnowledgeEntries
            .AsNoTracking()
            .Join(
                db.Records.Where(r => !r.IsArchived),
                k => k.RecordId,
                r => r.Id,
                (k, r) => new
                {
                    k.Id,
                    k.Number,
                    k.Title,
                    k.Tags,
                    k.CreatedAt,
                    k.RecordId,
                    RecordName = r.Name,
                    SystemId = r is ComponentRecord ? (Guid?)((ComponentRecord)r).SystemId : null,
                })
            .ToListAsync(cancellationToken);

        var number = NumberIn(q);
        var matching = rows
            .Where(k => string.IsNullOrEmpty(q) || k.Number == number || k.Title.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(k => k.CreatedAt)
            .ThenByDescending(k => k.Number)
            .ToList();
        var page = matching
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .ToList();

        var systemIds = page.Select(k => k.SystemId).OfType<Guid>().Distinct().ToList();
        var systemNames = await db.Records
            .AsNoTracking()
            .Where(r => systemIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
        var items = page
            .Select(k => new KnowledgeListItem(
                k.Id,
                k.Number,
                FormatNumber(k.Number),
                k.Title,
                k.Tags,
                k.RecordId,
                k.RecordName,
                k.SystemId is null ? RecordKind.System : RecordKind.Component,
                k.SystemId is { } systemId ? systemNames.GetValueOrDefault(systemId) : null,
                k.CreatedAt))
            .ToList();
        return OperationResult<PagedResult<KnowledgeListItem>>.Ok(new PagedResult<KnowledgeListItem>(items, matching.Count, query.Page, query.PageSize));
    }

    /// <summary>The entry number a filter names ("KB-0031", "kb-31", "KB 31", "0031" or "31"), or null.</summary>
    private static long? NumberIn(string? q) =>
        q is not null && KnowledgeNumber().Match(q) is { Success: true } match
            ? long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            : null;

    [GeneratedRegex(@"^(?:kb\s*-?\s*)?0*(\d{1,15})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KnowledgeNumber();

    /// <summary>
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
git diff --stat client/src/app/api/schema.d.ts | tail -1
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   429, Skipped:     0, Total:   429
Passed!  - Failed:     0, Passed:   582, Skipped:     0, Total:   582
Passed!  - Failed:     0, Passed:   661, Skipped:     0, Total:   661
src/app/api/schema.d.ts matches the API.
 1 file changed, 93 insertions(+)
```

Data has 17 more tests than at the start (3 + 2 + 12) and Api 6 more (2 + 1 + 2 + 1 policy row). The types gain `ListAllKnowledgeEntries`, `KnowledgeListItemResponse` and `PagedResultOfKnowledgeListItemResponse`.

- [ ] **Step 5: Commit**

```bash
git add client/src/app/api/schema.d.ts \
  src/Vitals.Api/Contracts/KnowledgeContracts.cs \
  src/Vitals.Api/Endpoints/KnowledgeEndpoints.cs \
  src/Vitals.Data/Knowledge/KnowledgeEntryService.cs \
  tests/Vitals.Api.Tests/EndpointProtectionTests.cs \
  tests/Vitals.Api.Tests/KnowledgeEntryEndpointsTests.cs \
  tests/Vitals.Data.Tests/Knowledge/KnowledgeEntryListTests.cs
git commit -m "feat(api): GET knowledge-entries lists every entry, filtered by number or title

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: The samples' styles, steel control borders, and icons

The approved samples' CSS, ported onto the existing tokens (Decision 4): their size tokens as a separate block in `tokens.css`; their base rules and buttons in `base.css`, with every button border in `--c-steel` (spec 2 §4, WCAG 1.4.11); controls, shared pieces, the register (lists) and the record page in four new stylesheets, with a few additions the samples don't need (attachment figures, rich text, unknown values, stacked tables on a phone). `app-icon` draws the samples' icons inline.

**Files:**
- Create: `client/src/app/shared/icon.ts`, `client/src/styles/components.css`, `client/src/styles/controls.css`, `client/src/styles/record.css`, `client/src/styles/register.css`
- Modify: `client/src/styles.css`, `client/src/styles/base.css`, `client/src/styles/tokens.css`
- Test: `client/src/app/shared/icon.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/shared/icon.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { Icon } from './icon';

describe('Icon', () => {
  it('draws the named icon as decoration, at the size asked for', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'copy');
    fixture.componentRef.setInput('size', 'xs');
    await fixture.whenStable();
    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg')!;

    expect(svg.getAttribute('class')).toBe('ico ico--xs');
    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.namespaceURI).toBe('http://www.w3.org/2000/svg');
    expect(svg.querySelector('rect')?.namespaceURI).toBe('http://www.w3.org/2000/svg');
    expect(svg.querySelectorAll('rect, path')).toHaveLength(2);
  });

  it('is 16 pixels unless told otherwise', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'search');
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('svg')!.getAttribute('class')).toBe('ico');
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/shared/icon.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./icon"
```

- [ ] **Step 3: Implement**

In `client/src/styles/tokens.css`, replace:

```css
  --fs-legend-sm: 34px;
}
```

with:

```css
  --fs-legend-sm: 34px;
}

/* Sub-project 2a sizes, from the 2a samples (docs/design-samples/sub-project-2a/, approved 2026-10-05). Nothing above is
   changed. */
:root {
  --spine-w: 64px;
  --spine-w-sm: 48px;
  --fs-spine: 34px;
  --fs-spine-sm: 26px;
  --hatch: 6px;
  --lamp: 7px;
  --switch-w: 38px;
  --switch-h: 22px;
  --switch-knob: 14px;
  --tick-w: 4px;
  --tick-h: 14px;
  --dialog-w-sm: 460px;
  --empty-w: 560px;
  --qbox-w: 360px;
  --col-type: 116px;
  --col-type-sm: 100px;
  --col-owner: 176px;
  --col-owner-sm: 150px;
  --col-rev: 188px;
  --col-exp: 132px;
  --col-kb: 112px;
  --col-where: 300px;
  --col-date: 168px;
}
```

In `client/src/styles/base.css`, replace:

```css
/* Base styles shared by every screen, from the Direction A sample's BASE and button rules. */
*, *::before, *::after { box-sizing: border-box; }
[hidden] { display: none !important; }
```

with:

```css
/*
 * Base styles shared by every screen, from the Direction A sample's BASE rules and the 2a samples' buttons
 * (docs/design-samples/sub-project-2a/). Buttons and every other control border use --c-steel, which reaches 3:1
 * against every background in both themes (WCAG 1.4.11); --c-hairline-strong does not.
 */
*, *::before, *::after { box-sizing: border-box; }
[hidden] { display: none !important; }
```

In `client/src/styles/base.css`, replace:

```css
button, input, select, textarea { font: inherit; color: inherit; }
button { cursor: pointer; }
:focus-visible { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
svg { flex: none; }
.ico { width: var(--icon-sm); height: var(--icon-sm); fill: none; stroke: currentColor; stroke-width: 1.75; stroke-linecap: round; stroke-linejoin: round; }
.ico--xs { width: var(--icon-xs); height: var(--icon-xs); }
.sr-only {
  position: absolute !important; width: 1px; height: 1px; padding: 0; margin: -1px;
  overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; border: 0;
}
.label {
  font-family: var(--f-label); font-weight: 600; font-size: var(--fs-xs);
```

with:

```css
button, input, select, textarea { font: inherit; color: inherit; }
button { cursor: pointer; }
/* Focus: a real outline everywhere, so it survives Windows forced-colors mode */
:focus-visible { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
svg { flex: none; }
.ico { width: var(--icon-sm); height: var(--icon-sm); fill: none; stroke: currentColor; stroke-width: 1.75; stroke-linecap: round; stroke-linejoin: round; }
.ico--xs { width: var(--icon-xs); height: var(--icon-xs); }
.ico--md { width: var(--icon-md); height: var(--icon-md); }
.sr-only {
  position: absolute !important; width: 1px; height: 1px; padding: 0; margin: -1px;
  overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; border: 0;
}
.mono { font-family: var(--f-mono); font-size: var(--fs-mono); letter-spacing: 0; }
.muted { color: var(--c-steel); }
.nowrap { white-space: nowrap; }
.label {
  font-family: var(--f-label); font-weight: 600; font-size: var(--fs-xs);
```

In `client/src/styles/base.css`, replace:

```css
  line-height: var(--lh-tight);
}
.btn {
  display: inline-flex; align-items: center; justify-content: center; gap: var(--s-2);
  height: var(--control-h); padding: 0 var(--s-3);
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1);
  background: var(--c-raised); color: var(--c-ink);
  font-size: var(--fs-md); font-weight: 600; line-height: 1; text-decoration: none; white-space: nowrap;
  transition: border-color var(--dur) var(--ease), background var(--dur) var(--ease);
}
.btn:hover { border-color: var(--c-steel); color: var(--c-ink); }
.btn--primary { background: var(--c-link); border-color: var(--c-link); color: var(--c-on-link); }
.btn--primary:hover { background: var(--c-link-hover); border-color: var(--c-link-hover); color: var(--c-on-link); }
.btn--sm { height: var(--control-h-sm); padding: 0 var(--s-2); font-size: var(--fs-sm); gap: var(--s-1); }
.btn[disabled] { opacity: 0.6; cursor: default; }
.logo-mark {
  width: var(--logo); height: var(--logo); display: grid; place-items: center;
```

with:

```css
  line-height: var(--lh-tight);
}
.code {
  font-family: var(--f-mono); font-size: var(--fs-mono-sm);
  background: var(--c-code-bg); border: var(--line) solid var(--c-hairline);
  border-radius: var(--r-1); padding: 0 var(--s-1); white-space: nowrap;
}
mark {
  background: var(--c-mark-bg); color: var(--c-mark-ink);
  box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber);
  padding: 0 var(--s-0); border-radius: var(--r-1);
}

.btn {
  display: inline-flex; align-items: center; justify-content: center; gap: var(--s-2);
  height: var(--control-h); padding: 0 var(--s-3);
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
  background: var(--c-raised); color: var(--c-ink);
  font-size: var(--fs-md); font-weight: 600; line-height: 1; text-decoration: none; white-space: nowrap;
  transition: border-color var(--dur) var(--ease), background var(--dur) var(--ease);
}
.btn:hover { border-color: var(--c-ink); color: var(--c-ink); }
.btn--primary { background: var(--c-link); border-color: var(--c-link); color: var(--c-on-link); }
.btn--primary:hover { background: var(--c-link-hover); border-color: var(--c-link-hover); color: var(--c-on-link); }
.btn--quiet { background: transparent; border-color: transparent; color: var(--c-link); }
.btn--quiet:hover { background: var(--c-link-soft); border-color: transparent; color: var(--c-link); }
.btn--sm { height: var(--control-h-sm); padding: 0 var(--s-2); font-size: var(--fs-sm); gap: var(--s-1); }
.btn--icon { width: var(--control-h-sm); padding: 0; }
.btn[disabled] { opacity: 0.6; cursor: default; }
.btn:focus-visible { outline-offset: var(--line-2); }
.linkbtn {
  border: 0; background: none; padding: 0; color: var(--c-link); font-weight: 600; font-size: inherit;
  text-decoration: underline; text-underline-offset: 2px; text-decoration-thickness: 1px;
}
.linkbtn:hover { color: var(--c-link-hover); }

.logo-mark {
  width: var(--logo); height: var(--logo); display: grid; place-items: center;
```

Create `client/src/styles/controls.css`:

```css
/*
 * Controls of the reading screens, from the 2a samples' SHARED COMPONENTS (docs/design-samples/sub-project-2a/):
 * the compact input of a filter cell, the text area, selects with an SVG chevron, the switch, and rows per page. The
 * full-height .input of forms.css (the sign-in page) stays as it is; .input--sm makes it compact. Every border is
 * --c-steel (WCAG 1.4.11).
 */
.input--sm { height: var(--control-h); font-size: var(--fs-md); line-height: 1.4; }
.input::placeholder, .textarea::placeholder { color: var(--c-steel); }
.textarea {
  width: 100%; min-height: calc(var(--control-h) * 2.4); padding: var(--s-2) var(--s-3); resize: vertical;
  background: var(--c-raised); color: var(--c-ink); border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
  font-size: var(--fs-md); line-height: 1.45;
}
.textarea:hover { border-color: var(--c-ink); }
.textarea:focus { outline: var(--line-2) solid transparent; outline-offset: var(--s-0); border-color: var(--c-focus); box-shadow: 0 0 0 var(--line) var(--c-focus), var(--ring); }
.flabel small { font: 400 var(--fs-xs)/1 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); margin-left: var(--s-1); }
.help { font-size: var(--fs-sm); color: var(--c-steel); }

/* Select wrapper (chevron drawn with SVG, not a data URL) */
.select { position: relative; display: inline-flex; }
.select select {
  appearance: none; -webkit-appearance: none;
  height: var(--control-h); padding: 0 var(--s-7) 0 var(--s-3); width: 100%;
  background: var(--c-raised); border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
  font-size: var(--fs-md); color: var(--c-ink);
}
.select select:hover { border-color: var(--c-ink); }
.select--sm select { height: var(--control-h-sm); font-size: var(--fs-sm); padding-right: var(--s-6); }
.select .ico { position: absolute; right: var(--s-2); top: 50%; transform: translateY(-50%); pointer-events: none; color: var(--c-steel); }
.select select:focus { outline: var(--line-2) solid transparent; border-color: var(--c-focus); box-shadow: 0 0 0 var(--line) var(--c-focus), var(--ring); }
.select--block { display: flex; }
.rpp { display: inline-flex; align-items: center; gap: var(--s-2); font-size: var(--fs-sm); color: var(--c-steel); }

/* Switch */
.switch {
  display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h);
  padding: 0; border: 0; background: none; color: var(--c-ink); font-size: var(--fs-md); font-weight: 500; text-align: left;
}
.switch__track {
  position: relative; flex: none; width: var(--switch-w); height: var(--switch-h);
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised);
  transition: background var(--dur) var(--ease);
}
.switch__track::after {
  content: ""; position: absolute; top: calc((var(--switch-h) - var(--switch-knob)) / 2 - var(--line)); left: var(--s-0);
  width: var(--switch-knob); height: var(--switch-knob); border-radius: var(--r-1);
  background: var(--c-steel); transition: transform var(--dur) var(--ease), background var(--dur) var(--ease);
}
.switch[aria-checked="true"] .switch__track { background: var(--c-block); border-color: var(--c-block); }
.switch[aria-checked="true"] .switch__track::after { transform: translateX(calc(var(--switch-w) - var(--switch-knob) - var(--s-0) * 2 - var(--line) * 2)); background: var(--c-amber); }

@media (forced-colors: active) {
  .switch[aria-checked="true"] .switch__track::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
  .switch__track::after { background: CanvasText; }
  .textarea:focus, .select select:focus { outline-color: Highlight; }
}
```

Create `client/src/styles/components.css`:

```css
/*
 * Shared pieces of every reading screen, ported from the 2a samples' SHARED COMPONENTS (docs/design-samples/
 * sub-project-2a/, from Direction A): page heads, tables, the mini plates (days tag, status tag, asset tag, KB plate
 * and tag, class letter), crumbs, hatching for archived things, callouts, toasts and loading skeletons.
 */
.screen { display: flex; flex-direction: column; gap: var(--s-6); }
.screen h1:focus { outline: none; }
.page-head {
  display: flex; align-items: flex-end; justify-content: space-between; gap: var(--s-4); flex-wrap: wrap;
  padding-bottom: var(--s-4); border-bottom: var(--line) solid var(--c-hairline);
}
.eyebrow { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.page-title { margin-top: var(--s-1); font: 700 var(--fs-2xl)/1.05 var(--f-label); letter-spacing: 0.005em; }
.page-sub { margin-top: var(--s-1); color: var(--c-steel); font-size: var(--fs-md); max-width: var(--prose-w); }
.actions { display: flex; flex-wrap: wrap; gap: var(--s-2); align-items: center; }

.count {
  display: inline-block; font: 500 var(--fs-mono-sm)/1 var(--f-mono);
  padding: var(--s-1) var(--s-1); min-width: var(--s-6); text-align: center;
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised);
}
.cell-sub { display: block; font-size: var(--fs-sm); color: var(--c-steel); font-weight: 400; }
.t-right { text-align: right; }
.date { font-variant-numeric: tabular-nums; white-space: nowrap; }

/* Tables */
.tbl { width: 100%; border-collapse: collapse; font-size: var(--fs-md); }
.tbl th {
  text-align: left; white-space: nowrap; padding: var(--s-2) var(--s-3);
  font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
  color: var(--c-steel); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline);
}
.tbl td { padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); vertical-align: middle; }
.tbl th:first-child, .tbl td:first-child { padding-left: var(--s-4); }
.tbl th:last-child, .tbl td:last-child { padding-right: var(--s-4); }
.tbl tbody tr:last-child td { border-bottom: 0; }
.tbl tbody tr:hover td { background: var(--c-row-hover); }
.tbl .grp th {
  background: var(--c-raised); color: var(--c-ink); padding-top: var(--s-3);
  border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm);
}
.tbl .grp th span { color: var(--c-steel); font-weight: 500; margin-left: var(--s-2); }
.tbl .grp:hover th { background: var(--c-raised); }

/* Mini plates ------------------------------------------------------- */
.dtag {
  display: inline-grid; min-width: var(--dtag-w); vertical-align: middle; text-align: left;
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1);
  background: var(--c-raised); color: var(--c-ink); overflow: hidden;
}
.dtag__k {
  padding: var(--s-1) var(--s-2) 0;
  font: 700 var(--fs-3xs)/1.1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
  color: var(--c-steel);
}
.dtag__v { padding: 0 var(--s-2) var(--s-1); font: 700 var(--fs-xl)/1.05 var(--f-label); font-variant-numeric: tabular-nums; }
.dtag__v small { font-size: var(--fs-sm); font-weight: 600; margin-left: var(--s-0); }
.dtag--crit { background: var(--c-red); border-color: var(--c-red); color: var(--c-on-red); }
.dtag--crit .dtag__k { color: var(--c-on-red); }
.dtag--warn { background: var(--c-amber); border-color: var(--c-amber-line); color: var(--c-on-amber); }
.dtag--warn .dtag__k { color: var(--c-on-amber); }

.stag {
  display: inline-flex; align-items: stretch; vertical-align: middle; white-space: nowrap;
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden;
  font: 700 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
  background: var(--c-raised); color: var(--c-ink);
}
.stag > span { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-1) var(--s-2); }
.stag > span + span { border-left: var(--line) solid currentColor; font: 500 var(--fs-mono-sm)/1 var(--f-mono); text-transform: none; letter-spacing: 0; }
.stag--crit { background: var(--c-red); border-color: var(--c-red); color: var(--c-on-red); }
.stag--warn { background: var(--c-amber); border-color: var(--c-amber-line); color: var(--c-on-amber); }
.stag--go { background: var(--c-go-soft); border-color: var(--c-go); color: var(--c-ink); }
.stag--go > span:first-child { color: var(--c-go); }
.stag--outline-crit { color: var(--c-red); border-color: var(--c-red); background: var(--c-red-soft); }
.stag--outline-warn { color: var(--c-ink); border-color: var(--c-amber-line); background: var(--c-amber-soft); }
.stag--quiet { color: var(--c-steel); background: var(--c-panel); }

.atag {
  display: inline-flex; align-items: stretch; max-width: 100%; vertical-align: middle;
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1);
  background: var(--c-raised); overflow: hidden;
}
.atag__k {
  display: flex; align-items: center; padding: 0 var(--s-2); flex: none;
  background: var(--c-block); color: var(--c-on-block);
  font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide);
}
.atag__v { padding: var(--s-1) var(--s-2); font: 400 var(--fs-mono)/1.5 var(--f-mono); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }

.kbplate {
  display: inline-grid; justify-items: center; align-self: start; align-content: start; min-width: var(--dtag-w);
  border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-raised);
}
.kbplate__k {
  width: 100%; text-align: center; padding: var(--s-0) 0;
  background: var(--c-block); color: var(--c-on-block);
  font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide);
}
.kbplate__v { font: 500 var(--fs-md)/1 var(--f-mono); padding: var(--s-2) var(--s-2); }
.kbtag { display: inline-flex; align-items: stretch; border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; vertical-align: middle; flex: none; }
.kbtag > span:first-child { background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); padding: 0 var(--s-1); display: flex; align-items: center; }
.kbtag > span + span { font: 500 var(--fs-mono-sm)/1 var(--f-mono); padding: var(--s-1) var(--s-1); background: var(--c-raised); color: var(--c-ink); }

.cls {
  display: inline-grid; place-items: center; flex: none; vertical-align: middle;
  width: var(--cls-sm); height: var(--cls-sm);
  background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1);
  font: 700 var(--fs-lg)/1 var(--f-label);
}
.kind { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); white-space: nowrap; }
.tagchip {
  display: inline-flex; align-items: center; padding: var(--s-0) var(--s-1);
  font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel);
  border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel);
}
.crumbs { display: flex; flex-wrap: wrap; gap: var(--s-1); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
.crumbs a { color: var(--c-steel); }
.crumbs a:hover { color: var(--c-link); }
.toolbar { display: flex; align-items: center; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; }

/* Hatching marks archived things everywhere */
.hatch { background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), transparent var(--line-2) var(--hatch)); }

/* Callouts */
.callout {
  display: flex; gap: var(--s-3); align-items: flex-start;
  padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong);
  border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm);
}
.callout--crit { border-color: var(--c-red); background: var(--c-red-soft); }
.callout--crit > app-icon .ico { color: var(--c-red); }
.callout strong { display: block; font-size: var(--fs-md); }

/* Toasts */
.toasts { position: fixed; top: calc(var(--topbar-h) + var(--s-3)); right: var(--s-5); z-index: 200; display: flex; flex-direction: column; gap: var(--s-2); pointer-events: none; }
.toast {
  display: flex; align-items: center; gap: var(--s-2); max-width: var(--toast-w);
  padding: var(--s-3) var(--s-4); border-radius: var(--r-1);
  background: var(--c-block); color: var(--c-on-block); box-shadow: var(--sh-pop);
  font-size: var(--fs-md); font-weight: 500;
  animation: toast-in var(--dur-slow) var(--ease);
}
.toast.is-leaving { opacity: 0; transition: opacity var(--dur-slow) var(--ease); }
@keyframes toast-in { from { opacity: 0; transform: translateY(calc(-1 * var(--s-2))); } to { opacity: 1; transform: none; } }
.flash { animation: flash 1.4s var(--ease); }
@keyframes flash { 0%, 40% { box-shadow: 0 0 0 var(--line-3) var(--c-amber); } 100% { box-shadow: 0 0 0 var(--line-3) transparent; } }


/* Loading skeleton */
.skel { display: block; height: var(--s-3); border-radius: var(--r-1); background: var(--c-hairline); animation: skel 1.2s ease-in-out infinite alternate; }
.skel--sm { height: var(--s-2); margin-top: var(--s-2); background: var(--c-row-hover); }
@keyframes skel { from { opacity: 1; } to { opacity: 0.45; } }


/* Record-only field mark (Direction A) */
.local {
  display: inline-flex; align-items: center; gap: var(--s-1);
  font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
  color: var(--c-link); border: var(--line) dashed var(--c-link); border-radius: var(--r-1);
  padding: var(--s-0) var(--s-1); background: var(--c-link-soft);
}
.callout--warn { border-color: var(--c-amber-line); border-left-color: var(--c-amber); background: var(--c-amber-soft); }
.cls--md { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-xl); }

@media (max-width: 900px) {
  .toasts { top: calc(var(--rail-h-m) + var(--s-3)); right: var(--s-3); left: var(--s-3); align-items: flex-end; }
  .screen { gap: var(--s-5); }
}
@media (max-width: 520px) {
  :root { --fs-2xl: 28px; }
  .page-head .actions { width: 100%; }
}
@media (forced-colors: active) {
  .cls, .atag__k, .kbtag > span:first-child, .kbplate__k { border: var(--line) solid; }
  .hatch { forced-color-adjust: none; background: repeating-linear-gradient(-45deg, GrayText 0 var(--line-2), Canvas var(--line-2) var(--hatch)); }
  .skel { background: GrayText; }
}
```

Create `client/src/styles/register.css`:

```css
/*
 * The register: the plate that frames a list (strip, filter cells, status, rows, foot and pager), with its empty and
 * error bodies, then the Systems list and the Knowledge list. Ported from the 2a samples' SHARED COMPONENTS, SYSTEMS LIST
 * and KNOWLEDGE LIST rules (docs/design-samples/sub-project-2a/).
 */
/* Register: the plate that frames a list (strip, filters, rows, foot) */
.reg {
  background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge);
  border-radius: var(--r-2); box-shadow: var(--sh-1); min-width: 0;
}
.reg__strip {
  display: flex; justify-content: space-between; gap: var(--s-4); flex-wrap: wrap;
  padding: var(--s-1) var(--s-4); background: var(--c-panel);
  border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0;
  font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel);
}
.reg__filters {
  display: grid; gap: var(--line); background: var(--c-hairline);
  border-bottom: var(--line-2) solid var(--c-plate-edge);
}
.fcell { background: var(--c-raised); padding: var(--s-3) var(--s-4); min-width: 0; display: flex; flex-direction: column; gap: var(--s-1); }
.fcell > .label { display: block; }
.qbox { position: relative; }
.qbox > app-icon .ico { position: absolute; left: var(--s-3); top: 50%; transform: translateY(-50%); color: var(--c-steel); pointer-events: none; }
.qbox .input { padding-left: var(--s-8); padding-right: var(--s-8); }
.qbox .input::-webkit-search-cancel-button { -webkit-appearance: none; appearance: none; }
.qbox__clear {
  position: absolute; right: var(--s-1); top: 50%; transform: translateY(-50%);
  display: grid; place-items: center; width: var(--control-h-sm); height: var(--control-h-sm);
  border: 0; border-radius: var(--r-1); background: transparent; color: var(--c-steel);
}
.qbox__clear:hover { color: var(--c-ink); background: var(--c-row-hover); }
.reg__status {
  display: flex; align-items: center; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap;
  padding: var(--s-2) var(--s-4); font-size: var(--fs-sm); color: var(--c-steel);
  border-bottom: var(--line) solid var(--c-hairline);
}
.reg__status strong { color: var(--c-ink); font-weight: 600; }
.reg__foot {
  display: flex; align-items: center; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap;
  padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge);
  background: var(--c-panel); color: var(--c-steel); font-size: var(--fs-sm);
  border-radius: 0 0 var(--r-2) var(--r-2);
}
.pager { display: flex; align-items: center; gap: var(--s-1); flex-wrap: wrap; }
.pager__pos { margin-right: var(--s-2); font-variant-numeric: tabular-nums; }
.pager button[aria-current="page"] { background: var(--c-block); color: var(--c-on-block); border-color: var(--c-block); }
.pager .btn--sm { min-width: var(--control-h-sm); }

/* Empty / error bodies inside a register */
.regmsg { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4) var(--s-5); align-items: start; padding: var(--s-8) var(--s-6); }
.regmsg__body { display: flex; flex-direction: column; gap: var(--s-2); max-width: var(--empty-w); }
.regmsg h2, .regmsg h3 { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; }
.regmsg p { font-size: var(--fs-md); color: var(--c-steel); }
.regmsg .actions { margin-top: var(--s-2); }
.slot {
  display: grid; place-items: center; width: var(--spine-w); height: var(--spine-w);
  border: var(--line-2) dashed var(--c-hairline-strong); border-radius: var(--r-1);
  font: 700 var(--fs-spine)/1 var(--f-label); color: var(--c-hairline-strong);
}
.slot--err { border-style: solid; border-color: var(--c-red); color: var(--c-red); background: var(--c-red-soft); }
.slot--err .ico { width: var(--icon-md); height: var(--icon-md); }


.sreg .reg__filters { grid-template-columns: minmax(0, 2.4fr) minmax(0, 1fr) auto minmax(0, 1.3fr) auto; }
.fmore { display: none; }

.clsfilter { display: flex; gap: var(--s-1); }
.clsfilter button {
  display: grid; justify-items: center; align-content: center; gap: var(--s-0);
  width: var(--cls-md); height: var(--control-h); padding: 0;
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink);
  font: 700 var(--fs-lg)/1 var(--f-label);
}
.clsfilter button small { font: 400 var(--fs-3xs)/1 var(--f-mono); color: var(--c-steel); }
.clsfilter button:hover { border-color: var(--c-ink); }
.clsfilter button[aria-pressed="true"] { background: var(--c-block); color: var(--c-on-block); border-color: var(--c-block); }
.clsfilter button[aria-pressed="true"] small { color: var(--c-on-block-dim); }

.reg__status .clear { margin-left: auto; }
.archnote { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-ink); }
.archnote .hatch { width: var(--s-4); height: var(--s-4); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }

/* The rows */
.rtab { width: 100%; border-collapse: collapse; table-layout: fixed; font-size: var(--fs-md); }
.rtab col.c-cls { width: var(--spine-w); }
.rtab col.c-type { width: var(--col-type); }
.rtab col.c-owner { width: var(--col-owner); }
.rtab col.c-rev { width: var(--col-rev); }
.rtab col.c-exp { width: var(--col-exp); }
.rtab thead th {
  text-align: left; white-space: nowrap; padding: var(--s-2) var(--s-4);
  font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
  color: var(--c-steel); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline);
}
.rtab thead th.th-cls { padding: var(--s-2) 0; text-align: center; }
.rtab thead th.t-right { text-align: right; }
.rtab tbody td, .rtab tbody th { padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); vertical-align: middle; text-align: left; font-weight: 400; }
.rtab tbody tr:last-child > * { border-bottom: 0; }
.rrow { cursor: pointer; }
.rrow:hover > :not(.spine) { background: var(--c-row-hover); }

.spine {
  padding: 0 !important; text-align: center !important;
  background: var(--c-rail); color: var(--c-rail-ink-strong);
  border-right: var(--line-2) solid var(--c-plate-edge);
  border-bottom-color: var(--c-rail-line) !important;
  transition: box-shadow var(--dur) var(--ease);
}
.spine__v { display: block; font: 700 var(--fs-spine)/0.9 var(--f-label); }
.spine__k { display: block; margin-top: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-rail-ink); }
.rrow:hover .spine, .rrow:focus-within .spine { box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
.spine.hatch { background-color: var(--c-raised); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), transparent var(--line-2) var(--hatch)); color: var(--c-steel); }
.spine.hatch .spine__k { color: var(--c-steel); }
.spine.hatch .spine__v { color: var(--c-ink); }

.rrow__name a {
  font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em;
  color: var(--c-ink); text-decoration: none;
}
.rrow__name a:hover { color: var(--c-link); text-decoration: underline; text-decoration-thickness: var(--line-2); }
.rrow__desc { display: block; margin-top: var(--s-0); font-size: var(--fs-sm); color: var(--c-steel); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.aka { color: var(--c-ink); font-weight: 600; }
.rrow__type { font: 600 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.rrow__owner { overflow-wrap: anywhere; }
.rrow .stag { display: flex; width: max-content; margin-top: var(--s-1); }
.none { color: var(--c-steel); }
.noowner { color: var(--c-steel); font-style: italic; }

/* Loading rows */
.rtab .skelrow .spine { background: var(--c-hairline-strong); }
.rtab .skelrow .spine .skel { width: 50%; margin: 0 auto; height: var(--s-6); background: var(--c-hairline); }
.rtab .skelrow { cursor: default; }
.rtab .skelrow:hover > * { background: transparent; }

@media (max-width: 1180px) {
  .sreg .reg__filters { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr) auto; }
  .fcell--name { grid-column: 1 / -1; }
  .rtab col.c-owner { width: var(--col-owner-sm); }
  .rtab col.c-type { width: var(--col-type-sm); }
}
@media (max-width: 900px) {
  .rtab col.c-type { width: 0; }
  .rtab .col-type { display: none; }
}
@media (max-width: 700px) {
  .sreg .reg__filters { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
  .fcell--name { grid-column: 1 / -1; }
  .fcell--name .qrow { display: flex; gap: var(--s-2); }
  .fcell--name .qbox { flex: 1 1 auto; min-width: 0; }
  .fmore { display: inline-flex; }
  .fmore .count { padding: var(--s-0) var(--s-1); min-width: 0; }
  .sreg .reg__filters:not(.is-open) .fcell:not(.fcell--name) { display: none; }
  .fcell--class, .fcell--arch { grid-column: span 1; }
  .reg__strip span:nth-child(2) { display: none; }

  .rtab, .rtab tbody { display: block; }
  .rtab colgroup { display: none; }
  .rtab thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .rrow {
    display: grid; grid-template-columns: var(--spine-w-sm) minmax(0, 1fr) minmax(0, 1fr);
    border-bottom: var(--line) solid var(--c-hairline);
  }
  .rtab tbody tr:last-child { border-bottom: 0; }
  .rrow > * { display: block; border-bottom: 0 !important; padding: var(--s-1) var(--s-3) !important; }
  .rrow > .spine { grid-column: 1; grid-row: 1 / span 3; display: flex; flex-direction: column; justify-content: center; padding: 0 !important; border-bottom: var(--line) solid var(--c-plate-edge); }
  .spine__v { font-size: var(--fs-spine-sm); }
  .rrow__name { grid-column: 2 / 4; padding-top: var(--s-3) !important; }
  .rrow__desc { white-space: normal; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; }
  .rrow .col-type::before, .rrow .col-owner::before { display: none !important; }
  .rrow .col-type, .rrow .col-owner { padding-top: var(--s-2) !important; }
  .rtab .col-type { display: block; grid-column: 2; }
  .rrow .col-owner { grid-column: 3; }
  .rrow .col-rev { grid-column: 2; padding-bottom: var(--s-3) !important; }
  .rrow .col-exp { grid-column: 3; text-align: left; padding-bottom: var(--s-3) !important; }
  .rrow td[data-label]::before {
    content: attr(data-label); display: block; margin-bottom: var(--s-0);
    font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel);
  }
  .rrow .dtag { min-width: 0; }
  .reg__foot { flex-direction: column-reverse; align-items: stretch; }
  .reg__foot .pager { justify-content: space-between; }
}
@media (forced-colors: active) {
  .clsfilter button[aria-pressed="true"] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
  .spine { border-right: var(--line-2) solid; }
}

.kreg .reg__filters { grid-template-columns: minmax(0, 1fr); }
.kreg .fcell { flex-direction: row; align-items: center; gap: var(--s-4); flex-wrap: wrap; }
.kreg .fcell .label { flex: none; }
.kreg .qbox { flex: 0 1 var(--qbox-w); min-width: 0; }
.reading { display: inline-flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-sm); color: var(--c-steel); }
.reading .kbtag { box-shadow: 0 0 0 var(--line-2) var(--c-amber); }

.kbtag--lg > span:first-child { font-size: var(--fs-2xs); padding: 0 var(--s-2); }
.kbtag--lg > span + span { font-size: var(--fs-md); padding: var(--s-2) var(--s-2); }
.kbtag mark { padding: 0; border-radius: 0; }

.ktab { width: 100%; border-collapse: collapse; table-layout: fixed; font-size: var(--fs-md); }
.ktab col.c-kb { width: var(--col-kb); }
.ktab col.c-where { width: var(--col-where); }
.ktab col.c-date { width: var(--col-date); }
.ktab thead th {
  text-align: left; white-space: nowrap; padding: var(--s-2) var(--s-4);
  font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
  color: var(--c-steel); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline);
}
.ktab tbody td, .ktab tbody th { padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); vertical-align: top; text-align: left; font-weight: 400; }
.ktab tbody tr:last-child > * { border-bottom: 0; }
.krow { cursor: pointer; }
.krow:hover > * { background: var(--c-row-hover); }
.krow__no { border-right: var(--line) solid var(--c-hairline); }
.krow__title a { font-size: var(--fs-base); font-weight: 600; line-height: 1.35; color: var(--c-ink); text-decoration: none; }
.krow__title a:hover { color: var(--c-link); text-decoration: underline; }
.krow__tags { display: flex; flex-wrap: wrap; gap: var(--s-1); margin-top: var(--s-2); }
.where { display: flex; align-items: flex-start; gap: var(--s-2); font-size: var(--fs-sm); line-height: 1.4; }
.where .ico { margin-top: var(--s-0); color: var(--c-steel); }
.where__sys { font-weight: 600; }
.where__sep { color: var(--c-steel); margin: 0 var(--s-1); }
.krow .date { display: block; }

.kbslot { display: inline-flex; align-items: stretch; border: var(--line-2) dashed var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-steel); }
.kbslot > span:first-child { display: flex; align-items: center; padding: 0 var(--s-2); border-right: var(--line-2) dashed var(--c-hairline-strong); font: 700 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); }
.kbslot > span + span { padding: var(--s-2) var(--s-2); font: 500 var(--fs-md)/1 var(--f-mono); }
.steps { display: flex; flex-direction: column; gap: var(--s-1); margin-top: var(--s-1); counter-reset: step; }
.steps li { display: flex; gap: var(--s-2); align-items: baseline; font-size: var(--fs-md); color: var(--c-ink); }
.steps li::before { counter-increment: step; content: counter(step); flex: none; display: inline-grid; place-items: center; width: var(--s-5); height: var(--s-5); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-xs)/1 var(--f-label); }

@media (max-width: 1100px) {
  :root { --col-where: 240px; --col-date: 140px; }
}
@media (max-width: 760px) {
  .kreg .fcell { flex-direction: column; align-items: stretch; gap: var(--s-1); }
  .kreg .qbox { flex: none; }
  .reg__strip span:nth-child(2) { display: none; }
  .ktab, .ktab tbody { display: block; }
  .ktab colgroup { display: none; }
  .ktab thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .krow { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
  .ktab tbody tr:last-child { border-bottom: 0; }
  .krow > * { display: block; padding: 0 !important; border: 0 !important; }
  .krow__no { grid-column: 1; grid-row: 1; }
  .krow .col-date { grid-column: 2; grid-row: 1; align-self: center; text-align: right; }
  .krow .col-date .date { display: inline; }
  .krow .col-date .cell-sub { display: inline; margin-left: var(--s-1); }
  .krow__title, .krow .col-where { grid-column: 1 / -1; }
  .krow__title { margin-top: var(--s-1); }
}

@media (max-width: 520px) {
  .regmsg { grid-template-columns: minmax(0, 1fr); padding: var(--s-6) var(--s-4); }
}
@media (forced-colors: active) {
  .pager button[aria-current="page"] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
}
```

Create `client/src/styles/record.css`:

```css
/*
 * The record page (a system's or a component's), ported from Direction A's RECORD screen and the 2a component
 * sample's RECORD PAGE, DIALOGS, COMPONENT PAGE and RESPONSIVE rules (docs/design-samples/): the data plate, the section
 * outline and sections, fields shown by type, certificates and secrets with the reveal countdown, components, links,
 * attachments, knowledge entries, the on-call plate, the archived banner and the Mark reviewed dialog.
 */
/* The data plate */
.plate {
  background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge);
  border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden;
}
.plate__strip {
  display: flex; justify-content: space-between; gap: var(--s-4); flex-wrap: wrap;
  padding: var(--s-1) var(--s-4); background: var(--c-panel);
  border-bottom: var(--line) solid var(--c-hairline);
  font: 600 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel);
}
.plate__body { display: grid; grid-template-columns: var(--plate-block) minmax(0, 1fr); }
.plate__class {
  display: flex; flex-direction: column; justify-content: space-between; align-items: stretch;
  padding: var(--s-3); background: var(--c-block); color: var(--c-on-block);
  border-right: var(--line-2) solid var(--c-plate-edge);
}
.plate__class-k, .plate__class-f { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
.plate__class-f { text-align: center; }
.plate__class-v { font: 700 var(--fs-plate)/0.82 var(--f-label); text-align: center; padding: var(--s-2) 0 var(--s-1); }
.plate__main { min-width: 0; display: flex; flex-direction: column; }
.plate__title { padding: var(--s-4) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); display: flex; flex-direction: column; gap: var(--s-2); }
.plate__title h1 { font: 700 var(--fs-3xl)/0.95 var(--f-label); letter-spacing: 0.005em; }
.aliases { display: flex; flex-wrap: wrap; gap: var(--s-1); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
.alias { padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); color: var(--c-ink); background: var(--c-panel); }
.plate__desc { font-size: var(--fs-base); max-width: var(--prose-w); }
.plate__grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--line); background: var(--c-hairline); margin: 0; flex: 1; }
.cell { background: var(--c-raised); padding: var(--s-3) var(--s-5); min-width: 0; }
.cell dt { margin-bottom: var(--s-1); }
.cell dd { margin: 0; font-weight: 600; }
.cell .cell-sub { font-weight: 400; }
.plate__foot {
  display: flex; justify-content: space-between; align-items: center; gap: var(--s-3); flex-wrap: wrap;
  padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge);
  background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel);
}
.plate__foot .meta { display: inline-flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; }

.record { display: grid; grid-template-columns: minmax(0, 1fr) var(--oncall-w); gap: var(--s-6); align-items: start; }
.record__main { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }

.secnav {
  position: sticky; top: var(--topbar-h); z-index: 15;
  display: flex; gap: 0; overflow-x: auto; scrollbar-width: none;
  min-height: var(--secnav-h); align-items: center;
  background: var(--c-bg); border-bottom: var(--line) solid var(--c-hairline);
  margin-bottom: calc(-1 * var(--s-1));
}
.secnav a {
  display: inline-flex; align-items: center; gap: var(--s-1); white-space: nowrap;
  padding: var(--s-2) var(--s-2); color: var(--c-steel); text-decoration: none;
  font-size: var(--fs-sm); font-weight: 600;
}
.secnav a:hover { color: var(--c-ink); }
.secnav a[aria-current="true"] { color: var(--c-ink); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-ink); }
.secnav::-webkit-scrollbar { display: none; }
.secnav .count { font-size: var(--fs-3xs); padding: var(--s-0) var(--s-1); min-width: 0; }

.rsec { background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); box-shadow: var(--sh-1); scroll-margin-top: calc(var(--topbar-h) + var(--secnav-h) + var(--s-3)); }
.rsec__head { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-3) var(--s-5); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0; }
.rsec__no { font: 500 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
.rsec__title { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.rsec__end { margin-left: auto; display: flex; gap: var(--s-2); align-items: center; flex-wrap: wrap; font-size: var(--fs-sm); color: var(--c-steel); }
.rsec__body { padding: var(--s-5); display: flex; flex-direction: column; gap: var(--s-4); }
.rsec__body--flush { padding: 0; gap: 0; }

.prose { display: flex; flex-direction: column; gap: var(--s-3); max-width: var(--prose-w); }
.fields { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-4) var(--s-6); margin: 0; }
.fields > div { min-width: 0; }
.fields dt { display: flex; align-items: center; gap: var(--s-2); margin-bottom: var(--s-1); }
.fields dd { margin: 0; }
.fields .span-2 { grid-column: 1 / -1; }
.field--local { border-left: var(--line-2) dashed var(--c-link); padding-left: var(--s-3); }
.empty-line {
  display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap;
  padding-top: var(--s-3); border-top: var(--line) dashed var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel);
}
.subhead { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); display: flex; gap: var(--s-2); align-items: center; }

.hostcell { display: inline-flex; align-items: center; gap: var(--s-1); min-width: 0; max-width: 100%; }
.hostcell .atag { min-width: 0; }
.copy { border: 0; background: none; color: var(--c-steel); padding: var(--s-1); border-radius: var(--r-1); display: inline-flex; vertical-align: middle; }
.copy:hover { color: var(--c-ink); background: var(--c-row-hover); }

/* Certificates and secrets */
.cs { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-4); padding: var(--s-4) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); }
.cs:last-child { border-bottom: 0; }
.cs__icon { width: var(--cls-md); height: var(--cls-md); display: grid; place-items: center; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-ink); background: var(--c-panel); }
.cs__top { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-2); }
.cs__name { font: 500 var(--fs-mono)/1.4 var(--f-mono); word-break: break-all; }
.cs__meta { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-3) var(--s-5); margin: var(--s-3) 0 0; font-size: var(--fs-sm); }
.cs__meta dt { margin-bottom: var(--s-0); }
.cs__meta dd { margin: 0; min-width: 0; overflow-wrap: anywhere; }
.cs__meta .span-3 { grid-column: 1 / -1; }

/* Components, links */
.rel > li { display: grid; grid-template-columns: var(--outline-w) minmax(0, 1fr); gap: var(--s-3); align-items: center; padding: var(--s-3) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); }
.rel > li:last-child { border-bottom: 0; }
.rel a { font-weight: 600; }

/* Knowledge entries */
.kb { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); padding: var(--s-4) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); scroll-margin-top: calc(var(--topbar-h) + var(--secnav-h) + var(--s-3)); }
.kb:last-child { border-bottom: 0; }
.kb__title { font-size: var(--fs-base); font-weight: 600; line-height: 1.35; }
.kb__meta { display: flex; flex-wrap: wrap; gap: var(--s-2) var(--s-3); align-items: center; margin-top: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); }
.kb__comp { display: inline-flex; align-items: center; gap: var(--s-1); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); color: var(--c-ink); background: var(--c-panel); font-size: var(--fs-xs); }
.kb__body { display: grid; grid-template-columns: var(--kb-label-w) minmax(0, 1fr); gap: var(--s-2) var(--s-3); margin: var(--s-3) 0 0; font-size: var(--fs-md); }
.kb__body dt { padding-top: var(--s-0); }
.kb__body dd { margin: 0; max-width: var(--prose-w); }

/* On-call plate */
.oncall { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); max-height: calc(100vh - var(--topbar-h) - var(--s-7)); overflow-y: auto; background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
.oncall__head { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); padding: var(--s-2) var(--s-4); background: var(--c-block); color: var(--c-on-block); }
.oncall__head h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.oncall__head span { font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
.oncall__sec { padding: var(--s-3) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); display: flex; flex-direction: column; gap: var(--s-2); }
.oncall__sec:last-child { border-bottom: 0; }
.oncall__url { display: flex; align-items: center; gap: var(--s-1); font: 500 var(--fs-mono)/1.3 var(--f-mono); word-break: break-all; }
.who > li { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-0) var(--s-2); padding: var(--s-2) 0; border-top: var(--line) solid var(--c-hairline); }
.who > li:first-child { border-top: 0; padding-top: 0; }
.who__name { font-weight: 600; font-size: var(--fs-md); }
.who__role { grid-column: 1; font-size: var(--fs-xs); color: var(--c-steel); }
.who__tel { grid-column: 2; grid-row: 1 / span 2; align-self: center; font: 500 var(--fs-mono)/1 var(--f-mono); white-space: nowrap; }
.who__order { font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); color: var(--c-steel); margin-right: var(--s-1); }
.topkb > li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2); align-items: start; padding: var(--s-1) 0; }
.topkb a { font-size: var(--fs-sm); font-weight: 600; line-height: 1.35; }
.oncall__note { font-size: var(--fs-sm); }

/* =====================================================================
   DIALOGS
   ===================================================================== */
dialog { color: var(--c-ink); }
dialog::backdrop { background: var(--c-overlay); }
.modal {
  width: min(var(--dialog-w), calc(100vw - var(--s-6))); max-height: calc(100vh - var(--s-8)); padding: 0;
  background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-pop);
}
.modal--lg { width: min(var(--dialog-w-lg), calc(100vw - var(--s-6))); }
.modal form { display: flex; flex-direction: column; max-height: calc(100vh - var(--s-8)); }
.modal__head { display: flex; align-items: center; justify-content: space-between; gap: var(--s-3); padding: var(--s-3) var(--s-5); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.modal__head h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.modal__body { padding: var(--s-5); display: flex; flex-direction: column; gap: var(--s-5); overflow-y: auto; }
.modal__foot { display: flex; align-items: center; justify-content: flex-end; gap: var(--s-2); flex-wrap: wrap; padding: var(--s-3) var(--s-5); background: var(--c-panel); border-top: var(--line) solid var(--c-hairline); }
.modal__foot .help { margin-right: auto; }
.modal[open] { animation: pop var(--dur-slow) var(--ease); }
@keyframes pop { from { opacity: 0; transform: translateY(var(--s-2)); } to { opacity: 1; transform: none; } }

/* =====================================================================
   COMPONENT PAGE: what differs from a system's page
   ===================================================================== */
/* "Part of": the parent's tag above the component's name */
.parent {
  display: inline-flex; align-items: stretch; align-self: flex-start; max-width: 100%;
  border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden;
  text-decoration: none; color: var(--c-ink); background: var(--c-panel);
}
.parent__k { display: flex; align-items: center; padding: 0 var(--s-2); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.parent__v { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-2); font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.parent__v .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); }
.parent:hover { border-color: var(--c-link); color: var(--c-link); }
.parent:hover .parent__v { text-decoration: underline; }
.plate__class--inherited .plate__class-f { color: var(--c-on-block); }

/* Archived banner */
.arch {
  display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: stretch;
  border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden;
}
.arch__k {
  display: flex; align-items: center; gap: var(--s-2); padding: 0 var(--s-4);
  border-right: var(--line-2) solid var(--c-plate-edge);
  font: 700 var(--fs-lg)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-ink);
}
.arch__k span { background: var(--c-raised); padding: var(--s-1) var(--s-2); border-radius: var(--r-1); }
.arch__txt { padding: var(--s-3) var(--s-4); font-size: var(--fs-md); }
.arch__txt strong { display: block; }
.arch__txt p { color: var(--c-steel); font-size: var(--fs-sm); }
.arch__act { display: flex; align-items: center; padding: var(--s-3) var(--s-4); }

/* Fields shown by type */
.rte p + p { margin-top: var(--s-2); }
.fields dd { font-size: var(--fs-base); }
.dir { display: inline-flex; align-items: center; gap: var(--s-2); }

/* Secret value: reveal, copy, count down, hide */
.secret { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-2); }
.secret__val {
  font: 500 var(--fs-mono)/1 var(--f-mono); padding: var(--s-2) var(--s-3);
  background: var(--c-code-bg); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); letter-spacing: 0.08em;
}
.secret.is-open .secret__val { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); letter-spacing: 0.02em; user-select: all; }
.timer { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; margin-top: var(--s-2); font-size: var(--fs-sm); }
.ticks { display: inline-flex; gap: var(--line); padding: var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); }
.ticks i { width: var(--tick-w); height: var(--tick-h); background: var(--c-amber); border-radius: var(--line); }
.ticks i.off { background: var(--c-hairline); }
.timer__txt { font-variant-numeric: tabular-nums; font-weight: 600; }
.logged { display: flex; align-items: center; gap: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); margin-top: var(--s-2); }

/* Links */
.rel > li { grid-template-columns: var(--kb-label-w) minmax(0, 1fr); }
.rel__note { display: block; font-size: var(--fs-sm); color: var(--c-steel); }
.rel .cls { width: var(--icon-md); height: var(--icon-md); font-size: var(--fs-sm); margin-right: var(--s-1); }

/* Knowledge entry: the title opens and closes it */
.kb__toggle {
  display: inline-flex; align-items: flex-start; gap: var(--s-2); padding: 0; border: 0; background: none; text-align: left;
  font: inherit; color: var(--c-ink);
}
.kb__toggle .ico { margin-top: var(--s-1); color: var(--c-steel); transition: transform var(--dur) var(--ease); }
.kb__toggle[aria-expanded="true"] .ico { transform: rotate(90deg); }
.kb__toggle:hover { color: var(--c-link); }
.kb__tags { display: inline-flex; gap: var(--s-1); flex-wrap: wrap; }

/* Mark reviewed dialog */
.modal--sm { width: min(var(--dialog-w-sm), calc(100vw - var(--s-6))); }
.modal .fld { display: flex; flex-direction: column; gap: var(--s-1); }
.flabel { font: 600 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
.flabel small { font: 400 var(--fs-xs)/1 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); margin-left: var(--s-1); }
.help { font-size: var(--fs-sm); color: var(--c-steel); }
.rv-facts { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--line); background: var(--c-hairline); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); margin: 0; }
.rv-facts > div { background: var(--c-panel); padding: var(--s-2) var(--s-3); }
.rv-facts dd { margin: var(--s-1) 0 0; font-weight: 600; }

/* =====================================================================
   RESPONSIVE (as in Direction A)
   ===================================================================== */
@media (max-width: 1280px) {
  :root { --oncall-w: 296px; }
  .cs__meta { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
@media (max-width: 1100px) {
  .record { grid-template-columns: minmax(0, 1fr); }
  .oncall { position: static; order: -1; max-height: none; overflow: visible; }
  .oncall__body { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .oncall__sec { border-right: var(--line) solid var(--c-hairline); }
}
@media (max-width: 900px) {
  :root { --fs-3xl: 38px; --fs-plate: 88px; --plate-block: 120px; }
  .secnav { top: 0; }
  .record__main .rsec, .kb { scroll-margin-top: calc(var(--secnav-h) + var(--s-3)); }
}
@media (max-width: 700px) {
  .code { white-space: normal; overflow-wrap: anywhere; }
  .plate__grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .cell { padding: var(--s-2) var(--s-3); }
  .plate__title { padding: var(--s-3) var(--s-4); }
  .oncall__body { grid-template-columns: minmax(0, 1fr); }
  .oncall__sec { border-right: 0; }
  .fields, .cs__meta { grid-template-columns: minmax(0, 1fr); }
  .rsec__body { padding: var(--s-4); }
  .rsec__head { padding: var(--s-3) var(--s-4); }
  .cs { grid-template-columns: auto minmax(0, 1fr); padding: var(--s-4); }
  .cs > .cs__tag { grid-column: 2; }
  .kb { grid-template-columns: minmax(0, 1fr); padding: var(--s-4); gap: var(--s-2); }
  .kbplate { justify-self: start; grid-auto-flow: column; }
  .kbplate__k { padding: 0 var(--s-2); display: flex; align-items: center; }
  .kb__body { grid-template-columns: minmax(0, 1fr); gap: var(--s-1); }
  .kb__body dd { margin-bottom: var(--s-2); }
  .rel > li { grid-template-columns: minmax(0, 1fr); gap: var(--s-1); padding: var(--s-3) var(--s-4); }
  .arch { grid-template-columns: minmax(0, 1fr); }
  .arch__k { border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) var(--s-4); }
  .arch__act { padding-top: 0; }
  .tbl--stack thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .tbl--stack, .tbl--stack tbody, .tbl--stack tr, .tbl--stack td { display: block; width: 100%; }
  .tbl--stack tr { padding: var(--s-3) var(--s-4); }
  .tbl--stack td, .tbl--stack td:first-child, .tbl--stack td:last-child { border: 0; padding: var(--s-1) 0; }
  .tbl--stack td[data-label] { display: grid; grid-template-columns: var(--stack-label-w) minmax(0, 1fr); gap: var(--s-3); align-items: center; }
  .tbl--stack td[data-label]::before { content: attr(data-label); font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
  .tbl--stack tbody tr:hover td { background: transparent; }
  :root { --stack-label-w: 76px; }
  .tbl--stack .atag__v { white-space: normal; overflow-wrap: anywhere; }
}
@media (max-width: 520px) {
  .plate__body { grid-template-columns: minmax(0, 1fr); }
  .plate__class { flex-direction: row; align-items: center; justify-content: flex-start; gap: var(--s-3); border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) var(--s-4); }
  .plate__class-v { font-size: var(--fs-plate-sm); padding: 0; order: -1; }
  .plate__class-f { text-align: left; }
  .toolbar .actions { width: 100%; }
  .toolbar .actions .btn { flex: 1 1 auto; }
  .rv-facts { grid-template-columns: minmax(0, 1fr); }
}
@media (forced-colors: active) {
  .ticks i { forced-color-adjust: none; background: CanvasText; }
  .ticks i.off { background: Canvas; outline: var(--line) solid GrayText; }
  .secret.is-open .secret__val { border: var(--line-2) solid; }
  .plate__class, .oncall__head { border: var(--line) solid; }
}

/* =====================================================================
   ADDED FOR THE BUILT PAGE (Direction A's attachment figure; rich text and other field values the samples don't show)
   ===================================================================== */
/* Attachments: an image is shown in place with its caption, any other file is a download link */
.figure { margin: 0; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; }
.figure img { display: block; max-width: 100%; height: auto; margin: 0 auto; }
.figure figcaption { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-3); padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); background: var(--c-raised); font-size: var(--fs-sm); color: var(--c-steel); }
.figure figcaption .mono { color: var(--c-ink); }
.files { display: flex; flex-direction: column; gap: var(--s-3); }
.file { display: inline-flex; align-items: center; gap: var(--s-2); font-size: var(--fs-sm); }

/* Rich text: the sanitized subset (spec 1, 4.4) */
.rte { max-width: var(--prose-w); overflow-wrap: anywhere; }
.rte > * + * { margin-top: var(--s-2); }
.prose .rte > * + * { margin-top: var(--s-3); }
.rte h3 { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.rte h4 { font-size: var(--fs-base); font-weight: 600; }
.rte ul, .rte ol { padding-left: var(--s-5); }
.rte ul { list-style: disc; }
.rte ol { list-style: decimal; }
.rte li + li { margin-top: var(--s-1); }
.rte code { font-family: var(--f-mono); font-size: var(--fs-mono-sm); background: var(--c-code-bg); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: 0 var(--s-1); }
.rte pre { margin: 0; padding: var(--s-3); overflow-x: auto; background: var(--c-code-bg); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); font: 400 var(--fs-mono-sm)/1.6 var(--f-mono); }
.rte pre code { border: 0; padding: 0; background: none; }
.rte blockquote { margin: 0; padding-left: var(--s-3); border-left: var(--line-3) solid var(--c-hairline-strong); color: var(--c-steel); }
.rte table { border-collapse: collapse; font-size: var(--fs-sm); }
.rte th, .rte td { border: var(--line) solid var(--c-hairline); padding: var(--s-1) var(--s-2); text-align: left; vertical-align: top; }
.rte th { background: var(--c-panel); }
.rte img { max-width: 100%; height: auto; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); }
.kb__body dd.rte { max-width: var(--prose-w); }

/* A section that mixes field groups with full-width lists */
.rsec__group { padding: var(--s-5); display: flex; flex-direction: column; gap: var(--s-4); }
.rsec__group + .rsec__group, .rsec__group + .rsec__block, .rsec__block + .rsec__group, .rsec__block + .rsec__block { border-top: var(--line) solid var(--c-hairline); }
.rsec__block-head { padding: var(--s-3) var(--s-5) 0; }

/* Values the samples don't show: lists of plain values, multi-line text, booleans and unknown types */
.vlist { display: flex; flex-direction: column; gap: var(--s-1); }
.pre-line { white-space: pre-line; }
.raw { margin: var(--s-1) 0 0; padding: var(--s-2) var(--s-3); overflow-x: auto; background: var(--c-code-bg); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); white-space: pre-wrap; overflow-wrap: anywhere; }
.ext { display: inline-flex; align-items: center; gap: var(--s-1); }
.tbl-wrap { overflow-x: auto; }

.cell dd { overflow-wrap: anywhere; }

@media (max-width: 700px) {
  /* The section body has its padding here (as in the samples), so its groups don't add their own */
  .rsec__group { padding: 0; }
  .rsec__group + .rsec__group, .rsec__group + .rsec__block, .rsec__block + .rsec__group, .rsec__block + .rsec__block { margin-top: var(--s-4); padding-top: var(--s-4); }
  .rsec__block-head { padding: 0 0 var(--s-2); }
  /* Stacked tables (Direction A): group rows across the width, links that wrap */
  .tbl--stack .grp { padding: 0; }
  .tbl--stack .grp th { display: block; width: 100%; }
  .tbl--stack tr { border-bottom: var(--line) solid var(--c-hairline); }
  .tbl--stack tbody tr:last-child { border-bottom: 0; }
  .tbl--stack td > * { min-width: 0; }
  .tbl--stack a { overflow-wrap: anywhere; }
  .tbl--stack .t-right { text-align: left; }
}
```

In `client/src/styles.css`, replace:

```css
@import './styles/base.css';
@import './styles/forms.css';
```

with:

```css
@import './styles/base.css';
@import './styles/forms.css';
@import './styles/controls.css';
@import './styles/components.css';
@import './styles/register.css';
@import './styles/record.css';
```

Create `client/src/app/shared/icon.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconName =
  | 'alert' | 'archive' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'copy' | 'dash' | 'down' | 'ext'
  | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'key' | 'layers' | 'link' | 'lock' | 'monitor'
  | 'moon' | 'retry' | 'search' | 'sun' | 'systems' | 'x';

/**
 * An icon from the Direction A samples' symbol set, drawn inline (no sprite file, nothing loaded from elsewhere). It is
 * decoration: hidden from screen readers, so the control around it carries the name. The host takes no box
 * (display: contents), so the SVG sits where the sample's does.
 */
@Component({
  selector: 'app-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.class]="classes()" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (name()) {
        @case ('alert') { <svg:path d="M12 3.5L2.5 20h19z"/><svg:path d="M12 10v4.5M12 17.3v.2"/> }
        @case ('archive') { <svg:rect x="3" y="4" width="18" height="5" rx="1"/><svg:path d="M5 9v11h14V9M10 13h4"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cert') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M7 8h10M7 11.5h5"/><svg:circle cx="16" cy="14" r="2.5"/><svg:path d="M14.5 16l-.5 4.5 2-1 2 1-.5-4.5"/> }
        @case ('check') { <svg:path d="M5 12.5l4.5 4.5L19 7.5"/> }
        @case ('chev') { <svg:path d="M9 6l6 6-6 6"/> }
        @case ('chevl') { <svg:path d="M15 6l-6 6 6 6"/> }
        @case ('copy') { <svg:rect x="8" y="8" width="12" height="12" rx="1"/><svg:path d="M16 8V4H4v12h4"/> }
        @case ('dash') { <svg:rect x="3" y="3" width="7.5" height="9" rx="1"/><svg:rect x="13.5" y="3" width="7.5" height="5" rx="1"/><svg:rect x="13.5" y="11" width="7.5" height="10" rx="1"/><svg:rect x="3" y="15" width="7.5" height="6" rx="1"/> }
        @case ('down') { <svg:path d="M6 9l6 6 6-6"/> }
        @case ('ext') { <svg:path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/> }
        @case ('eye') { <svg:path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><svg:circle cx="12" cy="12" r="3"/> }
        @case ('eyeoff') { <svg:path d="M3 3l18 18"/><svg:path d="M10.6 5.1A10 10 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3 3.8M6.5 6.6A17 17 0 0 0 2 12s3.6 7 10 7a9.6 9.6 0 0 0 4.4-1.1"/> }
        @case ('file') { <svg:path d="M6 3h8l4 4v14H6z"/><svg:path d="M14 3v4h4"/> }
        @case ('filter') { <svg:path d="M4 5h16l-6 7.5V19l-4 2v-8.5z"/> }
        @case ('history') { <svg:path d="M3.5 12a8.5 8.5 0 1 0 2.6-6.1L3.5 8.5"/><svg:path d="M3.5 3.5v5h5"/><svg:path d="M12 8v4l3 2"/> }
        @case ('key') { <svg:circle cx="8" cy="15" r="4"/><svg:path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2"/> }
        @case ('layers') { <svg:path d="M12 3l9 5-9 5-9-5z"/><svg:path d="M3 13l9 5 9-5"/> }
        @case ('link') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/> }
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
        @case ('sun') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M12 2.5v2M12 19.5v2M4.6 4.6l1.4 1.4M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4L6 18M18 6l1.4-1.4"/> }
        @case ('systems') { <svg:rect x="3" y="4" width="18" height="7" rx="1"/><svg:rect x="3" y="13" width="18" height="7" rx="1"/><svg:path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/> }
        @case ('x') { <svg:path d="M6 6l12 12M18 6L6 18"/> }
      }
    </svg>
  `,
  styles: `:host { display: contents; }`,
})
export class Icon {
  readonly name = input.required<IconName>();

  /** xs 14 px, sm 16 px (the default), md 20 px. */
  readonly size = input<'xs' | 'sm' | 'md'>('sm');

  protected readonly classes = computed(() => (this.size() === 'sm' ? 'ico' : `ico ico--${this.size()}`));
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "index.html|WARNING")
```

Expected:

```text
      Tests  114 passed (114)
All files pass linting.
index.html has no inline scripts or event handlers.
```

The sign-in page keeps its own 48 px inputs: `.input--sm` is the compact one. Its buttons now have the steel borders it already used for its fields.

- [ ] **Step 5: Commit**

```bash
git add client/src/app/shared/icon.spec.ts \
  client/src/app/shared/icon.ts \
  client/src/styles.css \
  client/src/styles/base.css \
  client/src/styles/components.css \
  client/src/styles/controls.css \
  client/src/styles/record.css \
  client/src/styles/register.css \
  client/src/styles/tokens.css
git commit -m "feat(client): the 2a samples' styles on the existing tokens, control borders in --c-steel, and icons

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: Preferences and the theme switcher

`PreferencesService` follows the session, applies the theme to `<html data-theme>`, remembers page sizes by list key and saves changes together a moment later (Decision 5). `startSession` reads them before the first screen. The shell's top bar gets the samples' theme switch (a selector plate with a lamp on the chosen position), and signing out first saves a waiting change.

**Files:**
- Create: `client/src/app/preferences/preferences.service.ts`, `client/src/app/preferences/theme-switch.ts`
- Modify: `client/src/app/app.config.ts`, `client/src/app/shell/shell.ts`
- Test: `client/src/app/app.config.spec.ts`, `client/src/app/preferences/preferences.service.spec.ts`, `client/src/app/preferences/theme-switch.spec.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/app.config.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { startSession } from './app.config';
import { AuthService } from './auth/auth.service';
import { PreferencesService } from './preferences/preferences.service';

describe('startSession', () => {
  it('finds out who is signed in, then reads their preferences, before the first screen', async () => {
    const order: string[] = [];
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { initialize: vi.fn(async () => order.push('session')) } },
        { provide: PreferencesService, useValue: { load: vi.fn(async () => order.push('preferences')) } },
      ],
    });

    await TestBed.runInInjectionContext(startSession);

    expect(order).toEqual(['session', 'preferences']);
  });
});
```

Create `client/src/app/preferences/preferences.service.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService, SAVE_DELAY_MS } from './preferences.service';

const marcus: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };
const dana: MeResponse = { id: 'u-2', userName: 'dwhitfield', displayName: 'Dana Whitfield', roles: ['Reader'] };

describe('PreferencesService', () => {
  const user = signal<MeResponse | null>(null);
  let preferences: PreferencesService;
  let http: HttpTestingController;
  const root = document.documentElement;

  beforeEach(() => {
    vi.useFakeTimers();
    user.set(null);
    root.removeAttribute('data-theme');
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: AuthService, useValue: { user } }],
    });
    preferences = TestBed.inject(PreferencesService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
    root.removeAttribute('data-theme');
  });

  /** Lets the answered request's promise settle, then runs the effects. */
  async function settle(): Promise<void> {
    for (let i = 0; i < 3; i++) {
      await Promise.resolve();
    }

    TestBed.tick();
  }

  /** Signs a user in and answers the preferences request. */
  async function signIn(who: MeResponse, stored: object): Promise<void> {
    user.set(who);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush(stored);
    await settle();
  }

  it('reads the preferences when someone signs in and applies the theme to the page', async () => {
    await signIn(marcus, { theme: 'dark', pageSizes: { systems: 50 } });

    expect(preferences.theme()).toBe('dark');
    expect(root.getAttribute('data-theme')).toBe('dark');
    expect(preferences.pageSize('systems')).toBe(50);
  });

  it('follows the system theme with no attribute, and uses 25 rows when nothing is remembered', async () => {
    await signIn(marcus, { theme: 'system', pageSizes: { knowledge: 0, systems: 'many' } });

    expect(root.hasAttribute('data-theme')).toBe(false);
    expect(preferences.pageSize('systems')).toBe(25);
    expect(preferences.pageSize('knowledge')).toBe(25);
  });

  it('applies a change at once and saves it a moment later, together with the other changes and keys it doesn’t know', async () => {
    await signIn(marcus, { theme: 'system', pageSizes: { knowledge: 10 }, laterClientKey: { x: 1 } });

    preferences.setTheme('light');
    preferences.setPageSize('systems', 100);
    TestBed.tick();
    expect(root.getAttribute('data-theme')).toBe('light');
    http.expectNone({ method: 'PUT' });

    vi.advanceTimersByTime(SAVE_DELAY_MS);
    const save = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(save.request.body).toEqual({ theme: 'light', pageSizes: { knowledge: 10, systems: 100 }, laterClientKey: { x: 1 } });
    save.flush(save.request.body);
  });

  it('sends a waiting change straight away when flushed, before signing out', async () => {
    await signIn(marcus, {});
    preferences.setTheme('dark');

    const flushed = preferences.flush();
    http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' }).flush({ theme: 'dark' });
    await flushed;

    vi.advanceTimersByTime(SAVE_DELAY_MS);
    http.expectNone({ method: 'PUT' });
  });

  it('forgets the preferences at sign-out, and drops a change that was waiting', async () => {
    await signIn(marcus, { theme: 'dark', pageSizes: { systems: 50 } });
    preferences.setPageSize('systems', 10);

    user.set(null);
    TestBed.tick();
    vi.advanceTimersByTime(SAVE_DELAY_MS);

    expect(preferences.theme()).toBe('system');
    expect(root.hasAttribute('data-theme')).toBe(false);
    expect(preferences.pageSize('systems')).toBe(25);
    http.expectNone({ method: 'PUT' });
  });

  it('reads the next user’s own preferences', async () => {
    await signIn(marcus, { theme: 'dark' });
    user.set(null);
    TestBed.tick();

    await signIn(dana, { theme: 'light' });

    expect(root.getAttribute('data-theme')).toBe('light');
  });

  it('keeps a change made while the preferences were loading', async () => {
    user.set(marcus);
    TestBed.tick();
    const loading = http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' });

    preferences.setTheme('dark');
    loading.flush({ theme: 'light' });
    await settle();

    expect(preferences.theme()).toBe('dark');
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    http.expectOne({ method: 'PUT' }).flush({});
  });

  it('never saves over preferences it couldn’t read: it reads them again first, and keeps the change over them', async () => {
    user.set(marcus);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush(null, { status: 503, statusText: 'Unavailable' });
    await settle();

    preferences.setTheme('dark');
    vi.advanceTimersByTime(SAVE_DELAY_MS);
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush({ pageSizes: { knowledge: 10 }, laterClientKey: 1 });
    await settle();

    const save = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect(save.request.body).toEqual({ pageSizes: { knowledge: 10 }, laterClientKey: 1, theme: 'dark' });
    save.flush(save.request.body);
  });

  it('uses the defaults when the preferences can’t be read', async () => {
    user.set(marcus);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/v1/me/preferences' }).flush({ title: 'Server error' }, { status: 500, statusText: 'Error' });
    await settle();

    expect(preferences.theme()).toBe('system');
    expect(preferences.pageSize('knowledge')).toBe(25);
  });
});
```

Create `client/src/app/preferences/theme-switch.spec.ts`:

```ts
import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PreferencesService, type Theme } from './preferences.service';
import { ThemeSwitch } from './theme-switch';

describe('ThemeSwitch', () => {
  const theme = signal<Theme>('system');
  const setTheme = vi.fn((value: Theme) => theme.set(value));

  beforeEach(() => {
    theme.set('system');
    setTheme.mockClear();
    TestBed.configureTestingModule({
      providers: [{ provide: PreferencesService, useValue: { theme: computed(() => theme()), setTheme } }],
    });
  });

  it('offers System, Light and Dark as a group, with the current one pressed', async () => {
    const fixture = TestBed.createComponent(ThemeSwitch);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const buttons = [...page.querySelectorAll('button')];

    expect(page.querySelector('[role="group"]')?.getAttribute('aria-labelledby')).toBe('theme-k');
    expect(page.querySelector('#theme-k')?.textContent).toBe('Theme');
    expect(buttons.map((b) => b.textContent?.trim())).toEqual(['System', 'Light', 'Dark']);
    expect(buttons.map((b) => b.getAttribute('aria-pressed'))).toEqual(['true', 'false', 'false']);
  });

  it('saves the theme chosen and shows it pressed', async () => {
    const fixture = TestBed.createComponent(ThemeSwitch);
    await fixture.whenStable();
    const dark = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')][2]!;

    dark.click();
    await fixture.whenStable();

    expect(setTheme).toHaveBeenCalledWith('dark');
    expect(dark.getAttribute('aria-pressed')).toBe('true');
  });
});
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Placeholder } from './placeholder';
import { Shell } from './shell';
```

with:

```ts
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { PreferencesService, type Theme } from '../preferences/preferences.service';
import { Placeholder } from './placeholder';
import { Shell } from './shell';
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    signOut.mockClear();
    await TestBed.configureTestingModule({
      imports: [Shell],
```

with:

```ts
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);
  const flush = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    signOut.mockClear();
    flush.mockClear();
    await TestBed.configureTestingModule({
      imports: [Shell],
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
        ], withComponentInputBinding()),
        { provide: AuthService, useValue: { user, signOut } },
      ],
    }).compileComponents();
```

with:

```ts
        ], withComponentInputBinding()),
        { provide: AuthService, useValue: { user, signOut } },
        { provide: PreferencesService, useValue: { theme: signal<Theme>('system'), setTheme: vi.fn(), flush } },
      ],
    }).compileComponents();
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts
    expect(signOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
  });

```

with:

```ts
    expect(signOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
  });

  it('has the theme switch in the top bar', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar app-theme-switch [role="group"]')).not.toBeNull();
  });

  it('saves a waiting preference before signing out', async () => {
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const order: string[] = [];
    flush.mockImplementationOnce(async () => order.push('flush'));
    signOut.mockImplementationOnce(async () => order.push('signOut'));
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(order).toEqual(['flush', 'signOut']);
  });

```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/preferences --include src/app/app.config.spec.ts --include src/app/shell 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./preferences/preferences.service"
```

- [ ] **Step 3: Implement**

In `client/src/app/app.config.ts`, replace:

```ts
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { VitalsTitleStrategy } from './title-strategy';

```

with:

```ts
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { PreferencesService } from './preferences/preferences.service';
import { VitalsTitleStrategy } from './title-strategy';

```

In `client/src/app/app.config.ts`, replace:

```ts
);

/** Standalone and zoneless (the Angular 22 default). Before the first screen, the app finds out who is signed in. */
export const appConfig: ApplicationConfig = {
```

with:

```ts
);

/**
 * At startup: who is signed in, and then their preferences, so the theme applies before the first screen. Signing in
 * later reads them too (PreferencesService follows the session).
 */
export function startSession(): Promise<void> {
  const auth = inject(AuthService);
  const preferences = inject(PreferencesService);
  return auth.initialize().then(() => preferences.load());
}

/** Standalone and zoneless (the Angular 22 default). Before the first screen, the app finds out who is signed in. */
export const appConfig: ApplicationConfig = {
```

In `client/src/app/app.config.ts`, replace:

```ts
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideAppInitializer(() => inject(AuthService).initialize()),
  ],
};
```

with:

```ts
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideAppInitializer(startSession),
  ],
};
```

Create `client/src/app/preferences/preferences.service.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';

export type Theme = 'system' | 'light' | 'dark';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge';

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;

/** How long changes are collected before they are saved together. */
export const SAVE_DELAY_MS = 400;

export const DEFAULT_PAGE_SIZE = 25;

/**
 * The signed-in user's preferences (spec 4.5, sub-project 2 spec 4). They are read from `me/preferences` as soon as the
 * session is known (at startup, and after every sign-in) and forgotten at sign-out, so a shared machine never shows the
 * last user's choices. A change applies at once and is saved a moment later with any other change made meanwhile: the
 * whole object is sent with PUT, so the last write wins and keys this client doesn't know are kept as they were read.
 * Changes are kept apart from what was read until they are saved, so a change made before the preferences arrive (or
 * after reading them failed) is laid over them rather than replacing them; nothing is saved until they have been read.
 * The theme is applied to `<html data-theme>`: "light" or "dark", or no attribute for "system".
 */
@Injectable({ providedIn: 'root' })
export class PreferencesService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly document = inject(DOCUMENT);
  /** What the API last said is stored. */
  private readonly server = signal<Preferences>({});

  /** Changes made here and not saved yet. */
  private readonly local = signal<Preferences>({});

  /** The preferences as they apply now: the stored ones with this page's changes over them (page sizes merged by list). */
  private readonly stored = computed<Preferences>(() => {
    const server = this.server();
    const local = this.local();
    const pageSizes = { ...asObject(server['pageSizes']), ...asObject(local['pageSizes']) };
    return { ...server, ...local, ...(Object.keys(pageSizes).length > 0 ? { pageSizes } : {}) };
  });

  private loadedFor: string | null = null;
  private loaded = false;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private saving: Promise<void> = Promise.resolve();

  readonly theme = computed<Theme>(() => {
    const theme = this.stored()['theme'];
    return theme === 'light' || theme === 'dark' ? theme : 'system';
  });

  constructor() {
    effect(() => {
      const theme = this.theme();
      const root = this.document.documentElement;
      if (theme === 'system') {
        root.removeAttribute('data-theme');
      } else {
        root.setAttribute('data-theme', theme);
      }
    });

    // Signing in (or in as someone else) reads that user's preferences; signing out forgets them.
    effect(() => {
      const userId = this.auth.user()?.id ?? null;
      untracked(() => {
        if (userId === null) {
          this.forget();
        } else if (userId !== this.loadedFor) {
          void this.load();
        }
      });
    });
  }

  /** The remembered page size of a list, or the default when there is none (or it isn't a usable number). */
  pageSize(list: ListKey): number {
    const size = asObject(this.stored()['pageSizes'])[list];
    return typeof size === 'number' && Number.isInteger(size) && size >= 1 && size <= 200 ? size : DEFAULT_PAGE_SIZE;
  }

  setTheme(theme: Theme): void {
    this.change({ theme });
  }

  setPageSize(list: ListKey, size: number): void {
    this.change({ pageSizes: { ...asObject(this.local()['pageSizes']), [list]: size } });
  }

  /** Reads the signed-in user's preferences. Never fails: without them the defaults apply. */
  async load(): Promise<void> {
    const user = this.auth.user();
    if (!user) {
      return;
    }

    this.loadedFor = user.id;
    try {
      const preferences = await firstValueFrom(this.http.get<Preferences>(`${apiBase}/me/preferences`));
      // A different user may have signed in meanwhile. Changes made while they loaded stay laid over them.
      if (this.loadedFor === user.id) {
        this.server.set(asObject(preferences));
        this.loaded = true;
      }
    } catch {
      // The defaults apply; the next save reads them again first.
    }
  }

  /** Saves a waiting change now, and waits for any save in flight: call before signing out. */
  async flush(): Promise<void> {
    if (this.timer !== undefined) {
      clearTimeout(this.timer);
      this.timer = undefined;
      this.save();
    }

    await this.saving;
  }

  private change(patch: Preferences): void {
    this.local.update((current) => ({ ...current, ...patch }));
    clearTimeout(this.timer);
    this.timer = setTimeout(() => {
      this.timer = undefined;
      this.save();
    }, SAVE_DELAY_MS);
  }

  private save(): void {
    this.saving = this.send();
  }

  /**
   * Sends the preferences with this page's changes. When they were never read (the read failed), they are read first,
   * so a save can never replace keys it hasn't seen; if they still can't be read, the changes wait for the next save.
   * A failed save keeps the changes on this page too.
   */
  private async send(): Promise<void> {
    if (!this.loaded) {
      await this.load();
      if (!this.loaded) {
        return;
      }
    }

    const body = this.stored();
    const sent = this.local();
    try {
      await firstValueFrom(this.http.put<Preferences>(`${apiBase}/me/preferences`, body));
      if (this.loadedFor !== null) {
        this.server.set(body);
        // A change made while this one was on its way stays, for its own save.
        if (this.local() === sent) {
          this.local.set({});
        }
      }
    } catch {
      // Kept for the next save.
    }
  }

  private forget(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
    this.loadedFor = null;
    this.loaded = false;
    this.server.set({});
    this.local.set({});
  }
}

function asObject(value: unknown): Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : {};
}
```

Create `client/src/app/preferences/theme-switch.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Icon, type IconName } from '../shared/icon';
import { PreferencesService, type Theme } from './preferences.service';

/**
 * System / Light / Dark, as a selector plate with a lamp on the chosen position (the 2a samples' top bar). The choice
 * is saved to the user's preferences, so it follows them to any browser.
 */
@Component({
  selector: 'app-theme-switch',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="theme" role="group" aria-labelledby="theme-k">
      <span class="theme__k" id="theme-k">Theme</span>
      @for (option of options; track option.theme) {
        <button type="button" [attr.aria-pressed]="preferences.theme() === option.theme" (click)="preferences.setTheme(option.theme)">
          <app-icon [name]="option.icon" size="xs" /><span class="theme__txt">{{ option.label }}</span>
        </button>
      }
    </div>
  `,
  styles: `
    .theme {
      display: inline-flex; align-items: stretch; height: var(--control-h-sm);
      border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
      background: var(--c-raised); overflow: hidden;
    }
    .theme__k {
      display: flex; align-items: center; padding: 0 var(--s-2);
      background: var(--c-block); color: var(--c-on-block);
      font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    button {
      display: inline-flex; align-items: center; gap: var(--s-1);
      padding: 0 var(--s-2); border: 0; background: transparent; color: var(--c-steel);
      font-size: var(--fs-sm); font-weight: 500; white-space: nowrap;
    }
    button + button { border-left: var(--line) solid var(--c-hairline); }
    button::before {
      content: ''; width: var(--lamp); height: var(--lamp); flex: none;
      border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: transparent;
    }
    button:hover { color: var(--c-ink); background: var(--c-row-hover); }
    button[aria-pressed='true'] { color: var(--c-ink); font-weight: 600; }
    button[aria-pressed='true']::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    button:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    @media (max-width: 900px) {
      .theme__txt { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    }
    @media (max-width: 520px) {
      .theme__k { display: none; }
    }
    @media (forced-colors: active) {
      button[aria-pressed='true'] { outline: var(--line-2) solid; outline-offset: calc(-1 * var(--line-2) - var(--s-0)); }
      button[aria-pressed='true']::before { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
      .theme__k { border: var(--line) solid; }
    }
  `,
})
export class ThemeSwitch {
  protected readonly preferences = inject(PreferencesService);

  protected readonly options: readonly { theme: Theme; label: string; icon: IconName }[] = [
    { theme: 'system', label: 'System', icon: 'monitor' },
    { theme: 'light', label: 'Light', icon: 'sun' },
    { theme: 'dark', label: 'Dark', icon: 'moon' },
  ];
}
```

In `client/src/app/shell/shell.ts`, replace:

```ts
import { AuthService } from '../auth/auth.service';
import { signInReasons } from '../auth/sign-in-reason';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

with:

```ts
import { AuthService } from '../auth/auth.service';
import { signInReasons } from '../auth/sign-in-reason';
import { PreferencesService } from '../preferences/preferences.service';
import { ThemeSwitch } from '../preferences/theme-switch';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

In `client/src/app/shell/shell.ts`, replace:

```ts
        <header class="topbar">
          <div class="topbar__spacer"></div>
          @if (auth.user(); as user) {
            <div class="user">
```

with:

```ts
        <header class="topbar">
          <div class="topbar__spacer"></div>
          <app-theme-switch />
          @if (auth.user(); as user) {
            <div class="user">
```

In `client/src/app/shell/shell.ts`, replace:

```ts
      .rail { height: var(--rail-h-m); flex-direction: row; align-items: center; padding: 0 var(--s-2); border-right: 0; border-bottom: var(--line) solid var(--c-rail-line); }
      .rail__logo { flex-direction: row; padding: 0 var(--s-2) 0 0; border-bottom: 0; border-right: var(--line) solid var(--c-rail-line); gap: var(--s-2); }
      .rail__nav { flex-direction: row; padding: 0; flex: 1; justify-content: space-around; gap: 0; }
      .rail__link { padding: var(--s-1); font-size: var(--fs-2xs); }
```

with:

```ts
      .rail { height: var(--rail-h-m); flex-direction: row; align-items: center; padding: 0 var(--s-2); border-right: 0; border-bottom: var(--line) solid var(--c-rail-line); }
      .rail__logo { flex-direction: row; padding: 0 var(--s-2) 0 0; border-bottom: 0; border-right: var(--line) solid var(--c-rail-line); gap: var(--s-2); }
      .logo-mark { width: var(--avatar); height: var(--avatar); font-size: var(--fs-lg); }
      .rail__nav { flex-direction: row; padding: 0; flex: 1; justify-content: space-around; gap: 0; }
      .rail__link { padding: var(--s-1); font-size: var(--fs-2xs); }
```

In `client/src/app/shell/shell.ts`, replace:

```ts
export class Shell {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
```

with:

```ts
export class Shell {
  protected readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
```

In `client/src/app/shell/shell.ts`, replace:

```ts
    this.signingOut.set(true);
    try {
      await this.auth.signOut();
      // The sign-in page confirms it ("You're signed out.").
```

with:

```ts
    this.signingOut.set(true);
    try {
      // A preference changed a moment ago is saved while the session still exists.
      await this.preferences.flush();
      await this.auth.signOut();
      // The sign-in page confirms it ("You're signed out.").
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  128 passed (128)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.config.spec.ts \
  client/src/app/app.config.ts \
  client/src/app/preferences/preferences.service.spec.ts \
  client/src/app/preferences/preferences.service.ts \
  client/src/app/preferences/theme-switch.spec.ts \
  client/src/app/preferences/theme-switch.ts \
  client/src/app/shell/shell.spec.ts \
  client/src/app/shell/shell.ts
git commit -m "feat(client): the theme switcher, saved to the user's preferences with the page sizes

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: The antiforgery retry

A 400 whose title is exactly `AntiforgeryMiddleware.Title` makes the client fetch a fresh token and send the request once more (spec 2 §3, Decision 6). The title is the contract: `ANTIFORGERY_TITLE` pins it on the client, and a new .NET test pins `AntiforgeryMiddleware.Title`, each naming the other.

**Files:**
- Create: `client/src/app/auth/antiforgery-retry.interceptor.ts`
- Modify: `client/src/app/app.config.ts`, `client/src/app/auth/auth-error.interceptor.ts`
- Test: `client/src/app/auth/antiforgery-retry.interceptor.spec.ts`, `tests/Vitals.Api.Tests/AntiforgeryAndLimitTests.cs`

- [ ] **Step 1: Write the failing tests**

The .NET test passes as soon as it is written: it pins today's title so that changing it fails until the client changes too.

Create `client/src/app/auth/antiforgery-retry.interceptor.spec.ts`:

```ts
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';
import { ANTIFORGERY_TITLE } from './antiforgery-retry.interceptor';

const stale = { title: ANTIFORGERY_TITLE, status: 400 };

describe('antiforgeryRetryInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting()] });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    document.cookie = 'XSRF-TOKEN=old-token; path=/';
  });

  afterEach(() => {
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
    http.verify();
  });

  /** The API's answer to the token fetch: a new cookie. */
  function issueToken(value: string): void {
    const fetch = http.expectOne({ method: 'GET', url: '/api/v1/auth/antiforgery' });
    document.cookie = `XSRF-TOKEN=${value}; path=/`;
    fetch.flush(null);
  }

  it('pins the API’s title for a stale token (AntiforgeryMiddleware.Title)', () => {
    expect(ANTIFORGERY_TITLE).toBe('The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.');
  });

  it('fetches a fresh token and sends the request again with it, once', () => {
    let answer: unknown;
    client.post('/api/v1/records/r-1/reviews', { note: 'Checked' }).subscribe((body) => (answer = body));

    const first = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/reviews' });
    expect(first.request.headers.get('X-XSRF-TOKEN')).toBe('old-token');
    first.flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('new-token');
    const second = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/reviews' });
    expect(second.request.headers.get('X-XSRF-TOKEN')).toBe('new-token');
    expect(second.request.body).toEqual({ note: 'Checked' });
    second.flush({ ok: true });

    expect(answer).toEqual({ ok: true });
  });

  it('passes a second refusal on as an error, without trying a third time', () => {
    let failure: HttpErrorResponse | undefined;
    client.put('/api/v1/me/preferences', { theme: 'dark' }).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne({ method: 'PUT' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('new-token');
    http.expectOne({ method: 'PUT' }).flush(stale, { status: 400, statusText: 'Bad Request' });

    expect(failure?.status).toBe(400);
    expect((failure?.error as { title: string }).title).toBe(ANTIFORGERY_TITLE);
  });

  it('leaves other 400s alone', () => {
    let failure: HttpErrorResponse | undefined;
    client.post('/api/v1/systems', {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne({ method: 'POST' }).flush({ title: 'One or more validation errors occurred.', errors: { name: ['Enter a name.'] } }, { status: 400, statusText: 'Bad Request' });

    expect(failure?.status).toBe(400);
    http.expectNone({ method: 'GET', url: '/api/v1/auth/antiforgery' });
  });

  it('never retries reads, or requests to anywhere but the API', () => {
    client.get('/api/v1/systems').subscribe({ error: () => undefined });
    client.post('https://example.org/api/v1/collect', {}).subscribe({ error: () => undefined });

    http.expectOne({ method: 'GET', url: '/api/v1/systems' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    http.expectOne({ method: 'POST', url: 'https://example.org/api/v1/collect' }).flush(stale, { status: 400, statusText: 'Bad Request' });

    http.expectNone({ method: 'GET', url: '/api/v1/auth/antiforgery' });
  });

  it('fails with the token fetch’s error when a fresh token can’t be fetched', () => {
    let failure: HttpErrorResponse | undefined;
    client.delete('/api/v1/links/l-1').subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne({ method: 'DELETE' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    http.expectOne({ method: 'GET', url: '/api/v1/auth/antiforgery' }).error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });

    expect(failure?.status).toBe(0);
  });
});
```

In `tests/Vitals.Api.Tests/AntiforgeryAndLimitTests.cs`, replace:

```csharp
public class AntiforgeryAndLimitTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Theory]
    [InlineData("POST")]
```

with:

```csharp
public class AntiforgeryAndLimitTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void The_stale_token_title_is_the_clients_contract()
    {
        // The client fetches a fresh token and retries when a 400 carries exactly this title
        // (client/src/app/auth/antiforgery-retry.interceptor.ts, ANTIFORGERY_TITLE). Change both together.
        Assert.Equal(
            "The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.",
            AntiforgeryMiddleware.Title);
    }

    [Theory]
    [InlineData("POST")]
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/auth/antiforgery-retry.interceptor.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./antiforgery-retry.interceptor"
```

- [ ] **Step 3: Implement**

In `client/src/app/app.config.ts`, replace:

```ts
import { TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
```

with:

```ts
import { TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { antiforgeryRetryInterceptor } from './auth/antiforgery-retry.interceptor';
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
```

In `client/src/app/app.config.ts`, replace:

```ts
 * on every request that is not a GET or HEAD (POST, PUT, PATCH and DELETE) to the app's own origin, whether the URL is
 * relative or absolute; requests to other origins never get it. These are Angular's default names, stated here because
 * the API relies on them (spec 5). A 401 from the API sends the user to sign in.
 */
export const apiHttpProviders = provideHttpClient(
  withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
  withInterceptors([authErrorInterceptor]),
);

```

with:

```ts
 * on every request that is not a GET or HEAD (POST, PUT, PATCH and DELETE) to the app's own origin, whether the URL is
 * relative or absolute; requests to other origins never get it. These are Angular's default names, stated here because
 * the API relies on them (spec 5). A request refused for a stale token is retried once with a fresh one, and a 401
 * from the API sends the user to sign in.
 */
export const apiHttpProviders = provideHttpClient(
  withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
  withInterceptors([antiforgeryRetryInterceptor, authErrorInterceptor]),
);

```

Create `client/src/app/auth/antiforgery-retry.interceptor.ts`:

```ts
import { HttpClient, HttpContext, HttpErrorResponse, type HttpInterceptorFn, HttpXsrfTokenExtractor } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { apiBase } from '../api/types';
import { isApiRequest } from './auth-error.interceptor';
import { SESSION_REQUEST } from './auth.service';

/**
 * The title of the API's 400 for a missing or stale antiforgery token: `AntiforgeryMiddleware.Title` in
 * src/Vitals.Api/Auth/Antiforgery.cs. The title is the contract, so a test on each side pins it; change both together.
 */
export const ANTIFORGERY_TITLE = 'The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.';

/**
 * A token can go stale while a page is open (the server's keys changed, or another tab signed in as someone else).
 * When an unsafe request to the API (POST, PUT, PATCH or DELETE) is refused with exactly that 400, fetch a fresh token
 * and send the request once more with it. A second refusal reaches the caller like any other error.
 */
export const antiforgeryRetryInterceptor: HttpInterceptorFn = (request, next) => {
  if (['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes(request.method) || !isApiRequest(request.url)) {
    return next(request);
  }

  const http = inject(HttpClient);
  const tokens = inject(HttpXsrfTokenExtractor);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (!isStaleToken(error)) {
        return throwError(() => error);
      }

      return http.get<void>(`${apiBase}/auth/antiforgery`, { context: new HttpContext().set(SESSION_REQUEST, true) }).pipe(
        switchMap(() => {
          const token = tokens.getToken();
          return next(token ? request.clone({ setHeaders: { 'X-XSRF-TOKEN': token } }) : request);
        }),
      );
    }),
  );
};

function isStaleToken(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === 400 &&
    typeof error.error === 'object' &&
    error.error !== null &&
    (error.error as { title?: unknown }).title === ANTIFORGERY_TITLE
  );
}
```

In `client/src/app/auth/auth-error.interceptor.ts`, replace:

```ts

/** True for a URL on the app's own origin under /api/, however it is written (relative or absolute). */
function isApiRequest(url: string): boolean {
  try {
    const target = new URL(url, window.location.href);
```

with:

```ts

/** True for a URL on the app's own origin under /api/, however it is written (relative or absolute). */
export function isApiRequest(url: string): boolean {
  try {
    const target = new URL(url, window.location.href);
```

- [ ] **Step 4: Run the tests**

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~AntiforgeryAndLimitTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:    19, Skipped:     0, Total:    19
      Tests  134 passed (134)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/app.config.ts \
  client/src/app/auth/antiforgery-retry.interceptor.spec.ts \
  client/src/app/auth/antiforgery-retry.interceptor.ts \
  client/src/app/auth/auth-error.interceptor.ts \
  tests/Vitals.Api.Tests/AntiforgeryAndLimitTests.cs
git commit -m "feat(client): a stale antiforgery token is refreshed and the request retried once

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: Shared pieces: dates, the days tag, copy, toasts, problems, the pager

The small pieces every screen uses (spec 2 §4): date arithmetic on the UTC calendar with "ago" and "in 6 days" wording and the severity rule (Decision 7); `app-expiry-tag`, the stamped days tag; `app-copy-button`; toasts with an always-present polite region in the shell; `loadFailure` and `actionFailure`, the messages for failed reads and refused actions; and `app-pager`, the register's foot with rows per page.

**Files:**
- Create: `client/src/app/shared/copy-button.ts`, `client/src/app/shared/dates.ts`, `client/src/app/shared/expiry-tag.ts`, `client/src/app/shared/pager.ts`, `client/src/app/shared/problems.ts`, `client/src/app/shared/toast.service.ts`, `client/src/app/shared/toasts.ts`
- Modify: `client/src/app/shell/shell.ts`
- Test: `client/src/app/shared/copy-button.spec.ts`, `client/src/app/shared/dates.spec.ts`, `client/src/app/shared/expiry-tag.spec.ts`, `client/src/app/shared/pager.spec.ts`, `client/src/app/shared/problems.spec.ts`, `client/src/app/shared/toast.service.spec.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/shared/copy-button.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { CopyButton } from './copy-button';
import { ToastService } from './toast.service';

describe('CopyButton', () => {
  const show = vi.fn();
  const writeText = vi.fn();

  beforeEach(() => {
    show.mockClear();
    writeText.mockReset();
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    TestBed.configureTestingModule({ providers: [{ provide: ToastService, useValue: { show } }] });
  });

  async function press(value: string, label?: string): Promise<HTMLButtonElement> {
    const fixture = TestBed.createComponent(CopyButton);
    fixture.componentRef.setInput('value', value);
    if (label) {
      fixture.componentRef.setInput('label', label);
    }

    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button')!;
    button.click();
    await fixture.whenStable();
    return button;
  }

  it('copies the value and confirms it', async () => {
    writeText.mockResolvedValue(undefined);

    const button = await press('hrapp-p01.corp.riverton.example');

    expect(button.getAttribute('aria-label')).toBe('Copy hrapp-p01.corp.riverton.example');
    expect(writeText).toHaveBeenCalledWith('hrapp-p01.corp.riverton.example');
    expect(show).toHaveBeenCalledWith('Copied hrapp-p01.corp.riverton.example.');
  });

  it('names what it copies when told', async () => {
    writeText.mockResolvedValue(undefined);

    const button = await press('https://harbor.riverton.example', 'production URL');

    expect(button.getAttribute('aria-label')).toBe('Copy production URL');
    expect(show).toHaveBeenCalledWith('Copied production URL.');
  });

  it('says so when the browser refuses', async () => {
    writeText.mockRejectedValue(new Error('denied'));

    await press('10.20.4.11');

    expect(show).toHaveBeenCalledWith('Couldn’t copy. Select the text and copy it instead.');
  });
});
```

Create `client/src/app/shared/dates.spec.ts`:

```ts
import { ago, daysAgo, daysBetween, daysFrom, formatDay, formatShortDay, isoDay, relativeDays, severityOf } from './dates';

describe('dates', () => {
  const now = new Date('2026-10-03T23:30:00Z');

  it('counts days on the UTC calendar, as the API does', () => {
    expect(isoDay(now)).toBe('2026-10-03');
    expect(daysBetween('2026-10-03', '2026-10-09')).toBe(6);
    expect(daysBetween('2026-10-03', '2026-09-30')).toBe(-3);
    expect(daysBetween('2026-03-07', '2026-03-09')).toBe(2);
    expect(daysFrom(now, '2026-11-02')).toBe(30);
    expect(daysFrom(now, '2026-08-23T15:00:00Z')).toBe(-41);
  });

  it('writes calendar days the same way in every time zone', () => {
    expect(formatDay('2026-10-15')).toBe('Oct 15, 2026');
    expect(formatDay('2027-01-01')).toBe('Jan 1, 2027');
    expect(formatShortDay('2026-10-31')).toBe('Oct 31');
  });

  it('says how long ago something happened', () => {
    expect([0, 1, 41].map(daysAgo)).toEqual(['today', 'yesterday', '41 days ago']);
    expect([2, 15, 21, 44, 62, 81, 145, 334, 400, 800].map(ago)).toEqual([
      '2 days ago', '2 weeks ago', '3 weeks ago', '6 weeks ago', '2 months ago', '3 months ago', '5 months ago', '11 months ago', 'a year ago', '2 years ago',
    ]);
  });

  it('says how far a date is from today', () => {
    expect([0, 1, 6, -1, -3].map(relativeDays)).toEqual(['today', 'tomorrow', 'in 6 days', 'yesterday', '3 days ago']);
  });

  it('colours a date by how close it is: 7 days critical, 30 a warning, 90 upcoming', () => {
    expect([-5, 0, 7, 8, 30, 31, 90, 91].map(severityOf)).toEqual(['crit', 'crit', 'crit', 'warn', 'warn', 'upcoming', 'upcoming', 'ok']);
  });
});
```

Create `client/src/app/shared/expiry-tag.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { CLOCK } from './dates';
import { ExpiryTag } from './expiry-tag';

describe('ExpiryTag', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [{ provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') }] }));

  async function tag(expiresOn: string): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(ExpiryTag);
    fixture.componentRef.setInput('expiresOn', expiresOn);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it.each([
    ['2026-10-31', 'Warning28d', 'dtag dtag--warn', ', expires in 28 days'],
    ['2026-10-09', 'Critical6d', 'dtag dtag--crit', ', expires in 6 days'],
    ['2026-09-30', 'Expired3d', 'dtag dtag--crit', ', expired 3 days ago'],
    ['2026-12-01', 'Upcoming59d', 'dtag', ', expires in 59 days'],
    ['2027-02-14', 'OK134d', 'dtag', ', expires in 134 days'],
  ])('shows %s by how close it is', async (expiresOn, text, classes, spoken) => {
    const page = await tag(expiresOn);

    expect(page.querySelector('.dtag')?.textContent?.replace(/\s/g, '')).toBe(text);
    expect(page.querySelector('.dtag')?.className).toBe(classes);
    expect(page.querySelector('.sr-only')?.textContent).toBe(spoken);
  });
});
```

Create `client/src/app/shared/pager.spec.ts`:

```ts
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Pager } from './pager';

@Component({
  imports: [Pager],
  template: `<app-pager [page]="page()" [pageSize]="size()" [total]="total()" (pageChange)="page.set($event)" (pageSizeChange)="size.set($event)" />`,
})
class Host {
  readonly page = signal(1);
  readonly size = signal(10);
  readonly total = signal(11);
}

describe('Pager', () => {
  async function render(page: number, size: number, total: number) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.page.set(page);
    fixture.componentInstance.size.set(size);
    fixture.componentInstance.total.set(total);
    await fixture.whenStable();
    return fixture;
  }

  function texts(element: HTMLElement, selector: string): string[] {
    return [...element.querySelectorAll(selector)].map((e) => e.textContent?.trim() ?? '');
  }

  it('shows where the page is and a button per page, the current one marked', async () => {
    const page = (await render(1, 10, 11)).nativeElement as HTMLElement;

    expect(page.querySelector('.pager__pos')?.textContent).toBe('1–10 of 11');
    expect(texts(page, '.pager button[aria-label^="Page"]')).toEqual(['1', '2']);
    expect(page.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('1');
    expect(page.querySelector<HTMLButtonElement>('[aria-label="Previous page"]')?.disabled).toBe(true);
    expect(page.querySelector('nav')?.getAttribute('aria-label')).toBe('Pages');
  });

  it('moves to the page chosen and keeps focus on it', async () => {
    const fixture = await render(1, 10, 11);
    const page = fixture.nativeElement as HTMLElement;

    page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    await fixture.whenStable();

    expect(fixture.componentInstance.page()).toBe(2);
    expect(page.querySelector('.pager__pos')?.textContent).toBe('11–11 of 11');
    expect(document.activeElement?.textContent?.trim()).toBe('2');
  });

  it('shortens long runs of pages around the current one', async () => {
    const page = (await render(6, 10, 200)).nativeElement as HTMLElement;

    expect(texts(page, '.pager button[aria-label^="Page"], .pager__gap')).toEqual(['1', '…', '5', '6', '7', '…', '20']);
  });

  it('offers the usual rows per page, and the remembered size when it is another', async () => {
    const fixture = await render(1, 30, 11);
    const select = (fixture.nativeElement as HTMLElement).querySelector('select')!;

    expect(texts(fixture.nativeElement, 'option')).toEqual(['10', '25', '30', '50', '100']);
    expect(select.value).toBe('30');
    select.value = '50';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(fixture.componentInstance.size()).toBe(50);
  });

  it('shows no page buttons for a single page', async () => {
    const page = (await render(1, 25, 3)).nativeElement as HTMLElement;

    expect(page.querySelector('.pager__pos')?.textContent).toBe('1–3 of 3');
    expect(page.querySelectorAll('.pager button')).toHaveLength(0);
  });
});
```

Create `client/src/app/shared/problems.spec.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import { actionFailure, isNotFound, loadFailure } from './problems';

function failure(status: number, title?: string): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: title ? { title, status } : null });
}

describe('problems', () => {
  it('says what failed when a read fails', () => {
    expect(loadFailure(failure(0))).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');
    expect(loadFailure(failure(503))).toBe('The server had a problem (error 503). Try again in a moment.');
    expect(loadFailure(failure(403))).toBe('Your role can’t see this. Ask a VITALS administrator if you need it.');
    expect(loadFailure(failure(400, 'Use a page size from 1 to 200.'))).toBe('Use a page size from 1 to 200.');
    expect(loadFailure(failure(418))).toBe('Something went wrong (error 418).');
    expect(loadFailure(new Error('boom'))).toBe('Something went wrong.');
  });

  it('says the role can’t do an action the API refused, and gives the API’s reason otherwise', () => {
    expect(actionFailure(failure(403), 'mark records reviewed')).toBe('Your role can’t mark records reviewed. Ask a VITALS administrator if you need to.');
    expect(actionFailure(failure(409, 'This record is archived. Restore it before reviewing it.'), 'mark records reviewed')).toBe(
      'This record is archived. Restore it before reviewing it.',
    );
  });

  it('knows a 404', () => {
    expect(isNotFound(failure(404))).toBe(true);
    expect(isNotFound(failure(500))).toBe(false);
  });
});
```

Create `client/src/app/shared/toast.service.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { TOAST_FADE_MS, TOAST_MS, ToastService } from './toast.service';
import { Toasts } from './toasts';

describe('ToastService and the toast region', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('shows a toast in the polite status region, then fades it out and removes it', () => {
    const fixture = TestBed.createComponent(Toasts);
    const region = (fixture.nativeElement as HTMLElement).querySelector('.toasts')!;
    expect(region.getAttribute('role')).toBe('status');
    expect(region.getAttribute('aria-live')).toBe('polite');

    TestBed.inject(ToastService).show('Copied svc_harbor_sftp.');
    fixture.detectChanges();
    expect(region.querySelector('.toast')?.textContent).toBe('Copied svc_harbor_sftp.');

    vi.advanceTimersByTime(TOAST_MS);
    fixture.detectChanges();
    expect(region.querySelector('.toast')?.classList.contains('is-leaving')).toBe(true);

    vi.advanceTimersByTime(TOAST_FADE_MS);
    fixture.detectChanges();
    expect(region.querySelector('.toast')).toBeNull();
  });
});
```

In `client/src/app/shell/shell.spec.ts`, replace:

```ts

    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar app-theme-switch [role="group"]')).not.toBeNull();
  });

```

with:

```ts

    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar app-theme-switch [role="group"]')).not.toBeNull();
  });

  it('has a polite region for toasts', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('.toasts[role="status"]')).not.toBeNull();
  });

```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include "src/app/shared/*.spec.ts" 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./copy-button"
```

- [ ] **Step 3: Implement**

Create `client/src/app/shared/dates.ts`:

```ts
import { InjectionToken } from '@angular/core';

/** The current moment. A token, so tests can fix "today". */
export const CLOCK = new InjectionToken<() => Date>('CLOCK', { providedIn: 'root', factory: () => () => new Date() });

/**
 * How close a date is, as the dashboard and the record page colour it (sub-project 2 spec 4): up to 7 days (or already
 * past) is critical, up to 30 is a warning, up to 90 is upcoming, anything later is fine.
 */
export type Severity = 'crit' | 'warn' | 'upcoming' | 'ok';

const dayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' });
const momentFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
const shortDayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: 'numeric', minute: '2-digit' });

/** Today as the API counts it: the UTC day ("2026-10-03"), as review and expiry dates are. */
export function isoDay(now: Date): string {
  return now.toISOString().slice(0, 10);
}

/** Days from one calendar day to another ("2026-10-03" → "2026-10-09" is 6); negative when `to` is earlier. */
export function daysBetween(from: string, to: string): number {
  return Math.round((Date.UTC(...parts(to)) - Date.UTC(...parts(from))) / 86_400_000);
}

/** Days from today to a calendar day or a moment ("2026-10-09" or "2026-10-09T15:00:00Z"). */
export function daysFrom(now: Date, date: string): number {
  return daysBetween(isoDay(now), date.slice(0, 10));
}

/** A calendar day as people read it: "Oct 15, 2026". */
export function formatDay(day: string): string {
  return dayFormat.format(new Date(Date.UTC(...parts(day))));
}

/** A calendar day without its year: "Oct 15". */
export function formatShortDay(day: string): string {
  return shortDayFormat.format(new Date(Date.UTC(...parts(day))));
}

/** The local date of a moment: "Sep 12, 2026". */
export function formatMoment(moment: string): string {
  return momentFormat.format(new Date(moment));
}

/** The local time of a moment: "3:05 PM". */
export function formatTime(moment: Date): string {
  return timeFormat.format(moment);
}

/** How long ago, in days: "today", "yesterday", "41 days ago". */
export function daysAgo(days: number): string {
  return days <= 0 ? 'today' : days === 1 ? 'yesterday' : `${days} days ago`;
}

/** How long ago, roughly: "2 days ago", "3 weeks ago", "5 months ago", "2 years ago". */
export function ago(days: number): string {
  if (days < 14) {
    return daysAgo(days);
  }

  if (days < 60) {
    return `${Math.floor(days / 7)} weeks ago`;
  }

  if (days < 365) {
    return `${Math.round(days / 30.44)} months ago`;
  }

  const years = Math.floor(days / 365);
  return years === 1 ? 'a year ago' : `${years} years ago`;
}

/** A date relative to today: "today", "tomorrow", "in 6 days", "yesterday", "3 days ago". */
export function relativeDays(days: number): string {
  return days === 0 ? 'today' : days === 1 ? 'tomorrow' : days > 1 ? `in ${days} days` : daysAgo(-days);
}

export function severityOf(days: number): Severity {
  return days <= 7 ? 'crit' : days <= 30 ? 'warn' : days <= 90 ? 'upcoming' : 'ok';
}

function parts(day: string): [number, number, number] {
  const [year, month, date] = day.slice(0, 10).split('-').map(Number);
  return [year!, month! - 1, date!];
}
```

Create `client/src/app/shared/expiry-tag.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, relativeDays, severityOf } from './dates';

/**
 * The days tag of a certificate, secret or watched date: a small stamped plate with its rating above the days left
 * ("WARNING 28d"), red up to 7 days or when past, amber up to 30. Screen readers hear "expires in 28 days".
 */
@Component({
  selector: 'app-expiry-tag',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="dtag" [class.dtag--crit]="severity() === 'crit'" [class.dtag--warn]="severity() === 'warn'" aria-hidden="true">
      <span class="dtag__k">{{ rating() }}</span><span class="dtag__v">{{ shown() }}<small>d</small></span>
    </span>
    <span class="sr-only">{{ spoken() }}</span>
  `,
})
export class ExpiryTag {
  private readonly now = inject(CLOCK);

  /** The expiry date, "2026-10-31". */
  readonly expiresOn = input.required<string>();

  protected readonly days = computed(() => daysFrom(this.now(), this.expiresOn()));
  protected readonly severity = computed(() => severityOf(this.days()));
  protected readonly shown = computed(() => Math.abs(this.days()));
  protected readonly rating = computed(() =>
    this.days() < 0 ? 'Expired' : ({ crit: 'Critical', warn: 'Warning', upcoming: 'Upcoming', ok: 'OK' } as const)[this.severity()],
  );
  protected readonly spoken = computed(() =>
    this.days() < 0 ? `, expired ${relativeDays(this.days())}` : `, expires ${relativeDays(this.days())}`,
  );
}
```

Create `client/src/app/shared/toast.service.ts`:

```ts
import { Injectable, signal } from '@angular/core';

export interface Toast {
  readonly id: number;
  readonly text: string;
  readonly leaving: boolean;
}

/** How long a toast stays, and how long it takes to fade (the samples' timings). */
export const TOAST_MS = 3400;
export const TOAST_FADE_MS = 260;

/**
 * Short confirmations ("Copied hrapp-p01.corp.riverton.example.", "Marked reviewed."), shown at the top right and
 * announced politely by the shell's toast region. They never carry anything secret.
 */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private next = 1;
  private readonly current = signal<readonly Toast[]>([]);

  readonly toasts = this.current.asReadonly();

  show(text: string): void {
    const id = this.next++;
    this.current.update((toasts) => [...toasts, { id, text, leaving: false }]);
    setTimeout(() => {
      this.current.update((toasts) => toasts.map((toast) => (toast.id === id ? { ...toast, leaving: true } : toast)));
      setTimeout(() => this.current.update((toasts) => toasts.filter((toast) => toast.id !== id)), TOAST_FADE_MS);
    }, TOAST_MS);
  }
}
```

Create `client/src/app/shared/toasts.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from './toast.service';

/** The shell's toast region: always present, so a screen reader announces each toast as it appears. */
@Component({
  selector: 'app-toasts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toasts" role="status" aria-live="polite">
      @for (toast of toasts.toasts(); track toast.id) {
        <div class="toast" [class.is-leaving]="toast.leaving">{{ toast.text }}</div>
      }
    </div>
  `,
})
export class Toasts {
  protected readonly toasts = inject(ToastService);
}
```

Create `client/src/app/shared/copy-button.ts`:

```ts
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Icon } from './icon';
import { ToastService } from './toast.service';

/** A small icon button that copies a value (a host name, a URL) and says so in a toast. */
@Component({
  selector: 'app-copy-button',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button class="copy" type="button" [attr.aria-label]="'Copy ' + (label() ?? value())" (click)="copy()">
      <app-icon name="copy" size="xs" />
    </button>
  `,
})
export class CopyButton {
  private readonly toasts = inject(ToastService);

  readonly value = input.required<string>();

  /** What the button copies, as its name says it ("Copy production URL"); the value itself when not given. */
  readonly label = input<string>();

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.value());
      this.toasts.show(`Copied ${this.label() ?? this.value()}.`);
    } catch {
      this.toasts.show('Couldn’t copy. Select the text and copy it instead.');
    }
  }
}
```

Create `client/src/app/shared/problems.ts`:

```ts
import { HttpErrorResponse } from '@angular/common/http';
import type { ProblemDetails } from '../api/types';

/**
 * What to tell people when a read fails (sub-project 2 spec 6), in the place that failed: the page around it keeps
 * working, and a "Try again" button sits next to the message. A 404 has its own screen on the record pages.
 */
export function loadFailure(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  if (status === 0) {
    return 'VITALS couldn’t reach the server (network error). Check your connection, then try again.';
  }

  if (status === 403) {
    return 'Your role can’t see this. Ask a VITALS administrator if you need it.';
  }

  if (status >= 500) {
    return `The server had a problem (error ${status}). Try again in a moment.`;
  }

  return titleOf(error) ?? (status > 0 ? `Something went wrong (error ${status}).` : 'Something went wrong.');
}

/**
 * What to tell people when an action fails: a 403 says the role can't do it (`can` is what the action is, "mark
 * records reviewed"), a refusal with a reason (400, 409) gives the API's reason, and the rest is said as for reads.
 */
export function actionFailure(error: unknown, can: string): string {
  const status = error instanceof HttpErrorResponse ? error.status : -1;
  if (status === 403) {
    return `Your role can’t ${can}. Ask a VITALS administrator if you need to.`;
  }

  return loadFailure(error);
}

/** True for a 404. */
export function isNotFound(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 404;
}

function titleOf(error: unknown): string | null {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const title = (error.error as ProblemDetails).title;
    return typeof title === 'string' && title.length > 0 ? title : null;
  }

  return null;
}
```

Create `client/src/app/shared/pager.ts`:

```ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { Icon } from './icon';

/** Rows-per-page choices; a remembered size that isn't one of them is offered too. */
export const PAGE_SIZES: readonly number[] = [10, 25, 50, 100];

/**
 * A register's foot: rows per page on the left, the position and the page buttons on the right (the 2a samples'
 * pager). Long runs of pages are shortened to the first, the last and the ones around the current page.
 */
@Component({
  selector: 'app-pager',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="reg__foot">
      <label class="rpp">Rows per page
        <span class="select select--sm">
          <select [value]="pageSize()" (change)="changeSize($event)">
            @for (size of sizes(); track size) {
              <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </label>
      <nav class="pager" [attr.aria-label]="label()">
        <span class="pager__pos">{{ position() }}</span>
        @if (pages() > 1) {
          <button class="btn btn--sm btn--icon" type="button" aria-label="Previous page" [disabled]="page() === 1" (click)="go(page() - 1)">
            <app-icon name="chevl" size="xs" />
          </button>
          @for (item of items(); track $index) {
            @if (item === null) {
              <span class="pager__gap" aria-hidden="true">…</span>
            } @else {
              <button class="btn btn--sm" type="button" [attr.aria-label]="'Page ' + item" [attr.aria-current]="item === page() ? 'page' : null" (click)="go(item)">{{ item }}</button>
            }
          }
          <button class="btn btn--sm btn--icon" type="button" aria-label="Next page" [disabled]="page() === pages()" (click)="go(page() + 1)">
            <app-icon name="chev" size="xs" />
          </button>
        }
      </nav>
    </div>
  `,
  styles: `:host { display: block; } .pager__gap { padding: 0 var(--s-1); }`,
})
export class Pager {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly total = input.required<number>();

  /** The name of the page buttons' landmark. */
  readonly label = input('Pages');

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));

  protected readonly sizes = computed(() => [...new Set([...PAGE_SIZES, this.pageSize()])].sort((a, b) => a - b));

  protected readonly position = computed(() => {
    const from = (this.page() - 1) * this.pageSize() + 1;
    const to = Math.min(this.total(), this.page() * this.pageSize());
    return this.total() === 0 ? '0 of 0' : `${from}–${to} of ${this.total()}`;
  });

  /** Page numbers to show, with null where a run is left out. */
  protected readonly items = computed<(number | null)[]>(() => {
    const pages = this.pages();
    const page = this.page();
    if (pages <= 7) {
      return Array.from({ length: pages }, (_, i) => i + 1);
    }

    const shown = [...new Set([1, pages, page - 1, page, page + 1])].filter((n) => n >= 1 && n <= pages).sort((a, b) => a - b);
    return shown.flatMap((n, i) => (i > 0 && n - shown[i - 1]! > 1 ? [null, n] : [n]));
  });

  protected go(page: number): void {
    this.pageChange.emit(page);
    // Keep focus in the pager: on the button of the page now shown.
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('[aria-current="page"]')?.focus(), { injector: this.injector });
  }

  protected changeSize(event: Event): void {
    this.pageSizeChange.emit(Number((event.target as HTMLSelectElement).value));
  }
}
```

In `client/src/app/shell/shell.ts`, replace:

```ts
import { PreferencesService } from '../preferences/preferences.service';
import { ThemeSwitch } from '../preferences/theme-switch';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

with:

```ts
import { PreferencesService } from '../preferences/preferences.service';
import { ThemeSwitch } from '../preferences/theme-switch';
import { Toasts } from '../shared/toasts';

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch, Toasts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
```

In `client/src/app/shell/shell.ts`, replace:

```ts
      </div>
    </div>
  `,
  styles: `
```

with:

```ts
      </div>
    </div>
    <app-toasts />
  `,
  styles: `
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  157 passed (157)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/shared/copy-button.spec.ts \
  client/src/app/shared/copy-button.ts \
  client/src/app/shared/dates.spec.ts \
  client/src/app/shared/dates.ts \
  client/src/app/shared/expiry-tag.spec.ts \
  client/src/app/shared/expiry-tag.ts \
  client/src/app/shared/pager.spec.ts \
  client/src/app/shared/pager.ts \
  client/src/app/shared/problems.spec.ts \
  client/src/app/shared/problems.ts \
  client/src/app/shared/toast.service.spec.ts \
  client/src/app/shared/toast.service.ts \
  client/src/app/shared/toasts.ts \
  client/src/app/shell/shell.spec.ts \
  client/src/app/shell/shell.ts
git commit -m "feat(client): shared pieces: date labels and severity, the days tag, copy buttons, toasts, problem messages and the pager

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: The field-type registry, plain displays and the link-scheme check

The client's registry (Decision 8) with the nine types whose values are plain: text, number, date, checkbox, url, ipAddress, hostName, externalReference, recordLink, and the unknown-type fallback. `FieldValue` shows any value by its field's type. `safeLink` is the one place that decides whether an address becomes a link (Decision 10). `LookupsService` and `RecordNames` give labels and names (Decision 11). The API types used from here on get names in `api/types.ts`.

**Files:**
- Create: `client/src/app/fields/field-type.ts`, `client/src/app/fields/field-types.ts`, `client/src/app/fields/field-value.ts`, `client/src/app/fields/links.ts`, `client/src/app/fields/types/checkbox.ts`, `client/src/app/fields/types/date.ts`, `client/src/app/fields/types/external-reference.ts`, `client/src/app/fields/types/host-name.ts`, `client/src/app/fields/types/ip-address.ts`, `client/src/app/fields/types/number.ts`, `client/src/app/fields/types/record-link.ts`, `client/src/app/fields/types/text.ts`, `client/src/app/fields/types/unknown.ts`, `client/src/app/fields/types/url.ts`, `client/src/app/fields/values.ts`, `client/src/app/shared/lookups.service.ts`, `client/src/app/shared/record-names.service.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/app.config.ts`, `client/tsconfig.app.json`
- Test: `client/src/app/fields/field-types.spec.ts`, `client/src/app/fields/links.spec.ts`, `client/src/app/fields/testing.ts`, `client/src/app/shared/lookups.service.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/fields/field-types.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { RecordNames } from '../shared/record-names.service';
import { FIELD_TYPES, UNKNOWN_FIELD_TYPE, fieldType, isEmptyValue, provideFieldTypes } from './field-types';
import { renderValue, shownText } from './testing';

describe('the field-type registry', () => {
  const find = vi.fn();

  beforeEach(() => {
    find.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { label: (_category: string, code: string) => ({ 'depends-on': 'Depends on' })[code] ?? code } },
        { provide: RecordNames, useValue: { find } },
      ],
    });
  });

  it('falls back to the unknown type for a key it doesn’t know, whatever it is called', () => {
    expect(fieldType('text')).toBe(FIELD_TYPES['text']);
    expect(fieldType('hologram')).toBe(UNKNOWN_FIELD_TYPE);
    expect(fieldType('toString')).toBe(UNKNOWN_FIELD_TYPE);
    expect(fieldType('__proto__')).toBe(UNKNOWN_FIELD_TYPE);
  });

  it.each([
    ['text', '  ', 'Nightly at 01:30'],
    ['number', null, 0],
    ['date', '', '2027-06-30'],
    ['checkbox', null, false],
    ['url', { label: 'Portal' }, 'https://support.northwind.example'],
    ['ipAddress', null, '10.20.4.11'],
    ['hostName', ' ', 'sftp.northwind.example'],
    ['externalReference', { source: 'ServiceNow CI' }, { externalId: 'CI0004127' }],
    ['recordLink', { linkType: 'depends-on' }, { recordId: 'r-1' }],
    ['hologram', null, { anything: true }],
  ])('counts a %s as empty by the server’s rule', (type, empty, filled) => {
    const field = { key: 'f', label: 'F', type };

    expect(isEmptyValue(field, empty)).toBe(true);
    expect(isEmptyValue(field, undefined)).toBe(true);
    expect(isEmptyValue(field, filled)).toBe(false);
  });

  it('puts multi-line text and unknown types across the grid, the rest in it', () => {
    expect(fieldType('text').layout({ key: 'f', label: 'F', type: 'text', settings: { multiline: true } })).toBe('wide');
    expect(fieldType('text').layout({ key: 'f', label: 'F', type: 'text' })).toBe('inline');
    expect(fieldType('hologram').layout({ key: 'f', label: 'F', type: 'hologram' })).toBe('wide');
  });

  describe('displays', () => {
    it('shows text, keeping line breaks when the field is multi-line', async () => {
      expect(shownText(await renderValue('text', '  Nightly at 01:30 '))).toBe('Nightly at 01:30');
      expect((await renderValue('text', 'Tier 2\nthen Chris', { multiline: true })).querySelector('.pre-line')?.textContent).toBe('Tier 2\nthen Chris');
    });

    it('groups numbers as people read them', async () => {
      expect(shownText(await renderValue('number', 2100))).toBe('2,100');
      expect(shownText(await renderValue('number', 0.25))).toBe('0.25');
      expect(shownText(await renderValue('number', -3))).toBe('-3');
    });

    it('writes dates out, says how far a watched one is, and shows a malformed one as it is', async () => {
      expect(shownText(await renderValue('date', '2027-06-30'))).toBe('Jun 30, 2027');
      expect(shownText(await renderValue('date', '2026-10-09', { watch: true }))).toBe('Oct 9, 2026 · in 6 days');
      expect(shownText(await renderValue('date', '31/01/2027'))).toBe('31/01/2027');
    });

    it('shows a checkbox as Yes or No', async () => {
      expect(shownText(await renderValue('checkbox', true))).toBe('Yes');
      expect(shownText(await renderValue('checkbox', false))).toBe('No');
    });

    it('links web addresses in a new tab, without a referrer or a way back to this page', async () => {
      const link = (await renderValue('url', { url: 'https://support.northwind.example', label: 'support.northwind.example' })).querySelector('a')!;

      expect(link.getAttribute('href')).toBe('https://support.northwind.example/');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(shownText(link)).toBe('support.northwind.example (opens in a new tab)');
    });

    it('links a plain-string address and a mailto address, the latter in place', async () => {
      expect((await renderValue('url', 'https://harbor.riverton.example')).querySelector('a')?.textContent).toContain('https://harbor.riverton.example');
      const mail = (await renderValue('url', { url: 'mailto:hris@riverton.example', label: 'HRIS Team' })).querySelector('a')!;
      expect(mail.getAttribute('href')).toBe('mailto:hris@riverton.example');
      expect(mail.hasAttribute('target')).toBe(false);
    });

    it('shows any other address as text, never as a link', async () => {
      const page = await renderValue('url', { url: 'javascript:alert(1)', label: 'Click me' });

      expect(page.querySelector('a')).toBeNull();
      expect(shownText(page)).toBe('Click me javascript:alert(1)');
    });

    it('shows an IP address and a host name with copy buttons', async () => {
      const ip = await renderValue('ipAddress', '10.20.4.11');
      expect(ip.querySelector('.mono')?.textContent).toBe('10.20.4.11');
      expect(ip.querySelector('button')?.getAttribute('aria-label')).toBe('Copy 10.20.4.11');

      const host = await renderValue('hostName', 'sftp.northwind.example');
      expect(host.querySelector('.atag__v')?.textContent).toBe('sftp.northwind.example');
      expect(host.querySelector('button')?.getAttribute('aria-label')).toBe('Copy sftp.northwind.example');
    });

    it('shows an external reference’s ID and name, linked only to a web address', async () => {
      const plain = await renderValue('externalReference', { source: 'ServiceNow CI', externalId: 'CI0004127', name: 'Harbor HR Production' });
      expect(plain.querySelector('.mono')?.textContent).toBe('CI0004127');
      expect(plain.querySelector('.cell-sub')?.textContent).toBe('Harbor HR Production');
      expect(plain.querySelector('a')).toBeNull();

      const linked = await renderValue('externalReference', { externalId: 'CI0004127', url: 'https://riverton.service-now.example/ci/4127' });
      expect(linked.querySelector('a')?.getAttribute('rel')).toBe('noopener noreferrer');
      expect((await renderValue('externalReference', { externalId: 'CI1', url: 'javascript:alert(1)' })).querySelector('a')).toBeNull();
    });

    it('names a linked record and links to its page', async () => {
      find.mockResolvedValue({ id: 'r-1', name: 'Riverton ERP', kind: 'system' });

      const page = await renderValue('recordLink', { recordId: 'r-1', linkType: 'depends-on' });

      expect(find).toHaveBeenCalledWith('r-1');
      expect(page.querySelector('.label')?.textContent).toBe('Depends on');
      expect(page.querySelector('a')?.getAttribute('href')).toBe('/systems/r-1');
      expect(page.querySelector('a')?.textContent).toBe('Riverton ERP');
    });

    it('says when a linked record no longer exists', async () => {
      find.mockResolvedValue(null);

      expect(shownText(await renderValue('recordLink', { recordId: 'r-gone' }))).toBe('A record that no longer exists');
    });

    it('shows a value of an unknown type as stored, read-only, with a note', async () => {
      const page = await renderValue('hologram', { beam: 'blue', angle: 42 });

      expect(JSON.parse(page.querySelector('pre')!.textContent!)).toEqual({ beam: 'blue', angle: 42 });
      expect(page.querySelector('.help')?.textContent).toContain('doesn’t know the field type “hologram”');
      expect(page.querySelector('input, textarea, button')).toBeNull();
    });
  });
});
```

Create `client/src/app/fields/links.spec.ts`:

```ts
import { safeLink } from './links';

describe('safeLink', () => {
  it('links http and https addresses, which leave VITALS', () => {
    expect(safeLink('https://support.northwind.example')).toEqual({ href: 'https://support.northwind.example/', external: true });
    expect(safeLink(' http://harbor.riverton.example/saml/acs ')).toEqual({ href: 'http://harbor.riverton.example/saml/acs', external: true });
  });

  it('links mailto addresses in place', () => {
    expect(safeLink('mailto:hris@riverton.example')).toEqual({ href: 'mailto:hris@riverton.example', external: false });
  });

  it.each([
    'javascript:alert(1)',
    'JAVASCRIPT:alert(1)',
    ' javascript:alert(1)',
    'data:text/html,<script>alert(1)</script>',
    'file:///etc/passwd',
    'vbscript:msgbox(1)',
    'ftp://files.riverton.example',
    '/systems/123',
    '//evil.example',
    'support.northwind.example',
    'https://bank.example@evil.example',
    'https://user:secret@harbor.riverton.example',
    '',
    '   ',
  ])('shows %s as text', (url) => {
    expect(safeLink(url)).toBeNull();
  });

  it('shows anything that isn’t a string as text', () => {
    expect(safeLink(null)).toBeNull();
    expect(safeLink({ url: 'https://example.org' })).toBeNull();
  });
});
```

Create `client/src/app/fields/testing.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import type { FieldShape } from './field-type';
import { FieldValue } from './field-value';

/** Renders a value the way the record page does, for the field-type tests. */
export async function renderValue(type: string, value: unknown, settings: Record<string, unknown> | null = null, label = 'Field'): Promise<HTMLElement> {
  const field: FieldShape = { key: 'field', label, type, settings };
  const fixture = TestBed.createComponent(FieldValue);
  fixture.componentRef.setInput('field', field);
  fixture.componentRef.setInput('value', value);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

/** The visible text, with runs of white space made single. */
export function shownText(element: HTMLElement): string {
  return (element.textContent ?? '').replace(/\s+/g, ' ').trim();
}
```

Create `client/src/app/shared/lookups.service.spec.ts`:

```ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LookupsService } from './lookups.service';

const environments = {
  category: 'Environment',
  values: [
    { code: 'Production', label: 'Production', sortOrder: 30, isActive: true, reviewCycleDays: null, inverseLabel: null },
    { code: 'Development', label: 'Development', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: null },
  ],
  version: 1,
};

describe('LookupsService', () => {
  let lookups: LookupsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    lookups = TestBed.inject(LookupsService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => http.verify());

  /** Answers the four list requests: Environment as given, the others as failures or empty lists. */
  async function answer(environment: object | null, status = 200): Promise<void> {
    for (const category of ['SystemType', 'SystemClass', 'LinkType']) {
      http.expectOne(`/api/v1/lookups/${category}`).flush({ category, values: [], version: 1 });
    }

    const request = http.expectOne('/api/v1/lookups/Environment');
    if (status === 200) {
      request.flush(environment);
    } else {
      request.flush(null, { status, statusText: 'Error' });
    }

    await TestBed.inject(ApplicationRef).whenStable();
  }

  it('reads the lists once, sorted, and gives labels by code ignoring case', async () => {
    expect(lookups.values('Environment')).toEqual([]);
    await answer(environments);

    expect(lookups.values('Environment').map((v) => v.code)).toEqual(['Development', 'Production']);
    expect(lookups.label('Environment', 'production')).toBe('Production');
    expect(lookups.find('Environment', 'DEVELOPMENT')?.sortOrder).toBe(10);
    expect(lookups.label('Environment', 'Retired')).toBe('Retired');
  });

  it('gives codes as labels when a list can’t be read', async () => {
    await answer(null, 500);

    expect(lookups.values('Environment')).toEqual([]);
    expect(lookups.label('Environment', 'Production')).toBe('Production');
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields --include src/app/shared/lookups.service.spec.ts 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "../shared/lookups.service"
```

- [ ] **Step 3: Implement**

In `client/src/app/api/types.ts`, replace:

```ts
export type ConflictProblem = Schemas['ConflictProblem'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
```

with:

```ts
export type ConflictProblem = Schemas['ConflictProblem'];

/** A system or component as the record pages read it: columns, layout, values, components and watched dates. */
export type RecordResponse = Schemas['RecordResponse'];
export type LayoutSection = Schemas['LayoutSectionResponse'];
export type LayoutField = Schemas['LayoutFieldResponse'];
export type ComponentNode = Schemas['ComponentNodeResponse'];
export type ExpiringItem = Schemas['ExpiringItemResponse'];
export type RecordLink = Schemas['RecordLinkResponse'];
export type Attachment = Schemas['AttachmentResponse'];
export type KnowledgeEntry = Schemas['KnowledgeEntryResponse'];
export type AddedReview = Schemas['AddedReviewResponse'];
export type RevealedSecret = Schemas['RevealedSecretResponse'];
export type SystemListItem = Schemas['SystemListItemResponse'];
export type SystemListPage = Schemas['PagedResultOfSystemListItemResponse'];
export type KnowledgeListItem = Schemas['KnowledgeListItemResponse'];
export type KnowledgeListPage = Schemas['PagedResultOfKnowledgeListItemResponse'];
export type LookupList = Schemas['LookupListResponse'];
export type LookupValue = Schemas['LookupValueResponse'];
export type TemplateSummary = Schemas['TemplateSummaryResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
```

Create `client/src/app/fields/values.ts`:

```ts
/** Reading the loosely typed JSON of a record's values. Nothing here trusts the shape: every reader checks. */

export type JsonRecord = Readonly<Record<string, unknown>>;

/** The value as an object, or null. */
export function asRecord(value: unknown): JsonRecord | null {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as JsonRecord) : null;
}

/** The value as an array (an empty one when it isn't). */
export function asArray(value: unknown): readonly unknown[] {
  return Array.isArray(value) ? value : [];
}

/** A non-blank string, trimmed, or null. */
export function text(value: unknown): string | null {
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : null;
}

/** A non-blank string member of an object, or null. */
export function member(value: unknown, key: string): string | null {
  return text(asRecord(value)?.[key]);
}

/** The settings of a field as an object (never null). */
export function settingsOf(field: { settings?: Readonly<Record<string, unknown>> | null }): JsonRecord {
  return field.settings ?? {};
}
```

Create `client/src/app/fields/links.ts`:

```ts
/** A link the page may follow: where it goes, and whether it leaves VITALS (and so opens in a new tab). */
export interface SafeLink {
  readonly href: string;
  readonly external: boolean;
}

/**
 * Whether a URL from a record may become a link (sub-project 2 spec 6): only http, https and mailto addresses do, and
 * http and https ones open in a new tab with rel="noopener noreferrer". Anything else (javascript:, data:, file:, a
 * relative path, something unparseable) is shown as text. So is an address that carries a user name or password, which
 * can disguise where it really goes (https://bank.example@evil.example).
 */
export function safeLink(url: unknown): SafeLink | null {
  if (typeof url !== 'string' || url.trim().length === 0) {
    return null;
  }

  let parsed: URL;
  try {
    parsed = new URL(url.trim());
  } catch {
    return null;
  }

  if (parsed.protocol === 'mailto:') {
    return { href: parsed.href, external: false };
  }

  if ((parsed.protocol === 'http:' || parsed.protocol === 'https:') && !parsed.username && !parsed.password) {
    return { href: parsed.href, external: true };
  }

  return null;
}
```

Create `client/src/app/shared/lookups.service.ts`:

```ts
import { type HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { apiBase, type LookupList, type LookupValue } from '../api/types';

export type LookupCategory = 'SystemType' | 'SystemClass' | 'Environment' | 'LinkType';

const categories: readonly LookupCategory[] = ['SystemType', 'SystemClass', 'Environment', 'LinkType'];

/**
 * The lookup lists the reading screens use (system types, classes with their review cycles, environments, link
 * types), read once, together, when a screen first needs one, and kept for the session. Inactive values are included,
 * so old records still get their labels. They are read up front rather than one by one, because a list first asked
 * for inside another resource's parameters could not start its own request there.
 */
@Injectable({ providedIn: 'root' })
export class LookupsService {
  private readonly lists = new Map<LookupCategory, HttpResourceRef<LookupList | undefined>>(
    categories.map((category) => [category, httpResource<LookupList>(() => `${apiBase}/lookups/${category}`)]),
  );

  /** The category's values in their sort order; empty until they arrive (or when they can't be read). */
  values(category: LookupCategory): readonly LookupValue[] {
    const list = this.lists.get(category)!;
    return list.hasValue() ? [...(list.value()?.values ?? [])].sort((a, b) => a.sortOrder - b.sortOrder) : [];
  }

  /** The value with this code, compared ignoring case. */
  find(category: LookupCategory, code: string | null | undefined): LookupValue | undefined {
    const wanted = code?.toLowerCase();
    return wanted ? this.values(category).find((value) => value.code.toLowerCase() === wanted) : undefined;
  }

  /** The label for a code, or the code itself when the list doesn't have it (yet). */
  label(category: LookupCategory, code: string | null | undefined): string {
    return this.find(category, code)?.label ?? code ?? '';
  }
}
```

Create `client/src/app/shared/record-names.service.ts`:

```ts
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordResponse } from '../api/types';

export interface RecordName {
  readonly id: string;
  readonly name: string;
  readonly kind: 'system' | 'component';
}

/**
 * The name and kind of a record known only by its id (a "Link to a system" field's target), as a system first and
 * then as a component. Each id is asked about once per session.
 */
@Injectable({ providedIn: 'root' })
export class RecordNames {
  private readonly http = inject(HttpClient);
  private readonly cache = new Map<string, Promise<RecordName | null>>();

  find(id: string): Promise<RecordName | null> {
    let found = this.cache.get(id);
    if (!found) {
      found = this.read('systems', id).then((system) => system ?? this.read('components', id));
      // A failure (not a 404) is asked again next time.
      found.catch(() => this.cache.delete(id));
      this.cache.set(id, found);
    }

    return found;
  }

  private async read(kind: 'systems' | 'components', id: string): Promise<RecordName | null> {
    try {
      const record = await firstValueFrom(this.http.get<RecordResponse>(`${apiBase}/${kind}/${encodeURIComponent(id)}`));
      return { id: record.id, name: record.name, kind: record.kind };
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        return null;
      }

      throw error;
    }
  }
}
```

Create `client/src/app/fields/types/unknown.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';

/**
 * A value whose type this version of VITALS doesn't know (after a downgrade, say): shown as it is stored, read-only,
 * with a note, rather than failing the page (spec 1, 4.4).
 */
@Component({
  selector: 'app-unknown-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <pre class="raw">{{ json() }}</pre>
    <p class="help">This version of VITALS doesn’t know the field type “{{ field().type }}”, so the value is shown as it is stored.</p>
  `,
})
export class UnknownDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly json = computed(() => JSON.stringify(this.value(), null, 2));
}
```

Create `client/src/app/fields/field-type.ts`:

```ts
import { InjectionToken, type Type } from '@angular/core';
import { UnknownDisplay } from './types/unknown';

/**
 * A field as the displays need it: a template or record-only field from the record's layout, a list's item (its
 * `itemType` and `itemSettings`) or a table's column.
 */
export interface FieldShape {
  readonly key: string;
  readonly label: string;
  readonly type: string;
  readonly settings?: Readonly<Record<string, unknown>> | null;
}

/**
 * Where a field sits on the record page: `inline` in the two-column grid of labelled values, `wide` across both
 * columns with its label, or `block` on its own without the grid (servers, contacts, certificates and secrets, which
 * bring their own table or plates).
 */
export type FieldLayout = 'inline' | 'wide' | 'block';

/**
 * A field type as the client knows it, mirroring the server's registry (`GET field-types`): the component that shows a
 * value, the same "has a value" rule the server's completeness check uses, and where the field sits. The editor
 * component joins it in 2b.
 */
export interface FieldTypeEntry {
  readonly display: Type<unknown>;
  readonly isEmpty: (value: unknown, field: FieldShape) => boolean;
  readonly layout: (field: FieldShape) => FieldLayout;
}

/** The registry: field types by their key. */
export type FieldTypes = Readonly<Record<string, FieldTypeEntry>>;

/**
 * The registry as the app provides it (provideFieldTypes, in field-types.ts). FieldValue, lists and tables read it
 * from here rather than importing it, because the registry lists them: a static import would be circular.
 */
export const FIELD_TYPE_REGISTRY = new InjectionToken<FieldTypes>('FIELD_TYPE_REGISTRY');

/** A type this build doesn't know: its stored JSON, read-only, across the grid. */
export const UNKNOWN_FIELD_TYPE: FieldTypeEntry = {
  display: UnknownDisplay,
  isEmpty: (value) => value === null || value === undefined,
  layout: () => 'wide',
};

/** The entry for a type key; the unknown-type entry for a key the registry doesn't have, whatever it is called. */
export function entryOf(types: FieldTypes, type: string): FieldTypeEntry {
  return Object.hasOwn(types, type) ? types[type]! : UNKNOWN_FIELD_TYPE;
}
```

Create `client/src/app/fields/types/text.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';
import { settingsOf, text } from '../values';

/** Text. A field marked multiline keeps its line breaks. */
@Component({
  selector: 'app-text-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [class.pre-line]="multiline()">{{ shown() }}</span>`,
})
export class TextDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly shown = computed(() => text(this.value()) ?? '');
  protected readonly multiline = computed(() => settingsOf(this.field())['multiline'] === true);
}
```

Create `client/src/app/fields/types/number.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';

const format = new Intl.NumberFormat('en-US', { maximumFractionDigits: 20 });

/** A number, grouped as people read it: 2,100. */
@Component({
  selector: 'app-number-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="num">{{ shown() }}</span>`,
  styles: `.num { font-variant-numeric: tabular-nums; }`,
})
export class NumberDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly shown = computed(() => {
    const value = this.value();
    return typeof value === 'number' ? format.format(value) : String(value ?? '');
  });
}
```

Create `client/src/app/fields/types/date.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, formatDay, relativeDays } from '../../shared/dates';
import type { FieldShape } from '../field-type';
import { settingsOf, text } from '../values';

/** A calendar day: "Jun 30, 2027". A watched date also says how far away it is. */
@Component({
  selector: 'app-date-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="date">{{ shown() }}</span>
    @if (distance(); as distance) {
      <span class="muted"> · {{ distance }}</span>
    }
  `,
})
export class DateDisplay {
  private readonly now = inject(CLOCK);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  private readonly day = computed(() => {
    const value = text(this.value());
    return value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : null;
  });

  protected readonly shown = computed(() => {
    const day = this.day();
    return day ? formatDay(day) : (text(this.value()) ?? '');
  });

  protected readonly distance = computed(() => {
    const day = this.day();
    return day && settingsOf(this.field())['watch'] === true ? relativeDays(daysFrom(this.now(), day)) : null;
  });
}
```

Create `client/src/app/fields/types/checkbox.ts`:

```ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { FieldShape } from '../field-type';

/** A checkbox: Yes or No. */
@Component({
  selector: 'app-checkbox-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `{{ value() === true ? 'Yes' : 'No' }}`,
})
export class CheckboxDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();
}
```

Create `client/src/app/fields/types/url.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { safeLink } from '../links';
import { member, text } from '../values';

/**
 * A link: its label (or address). Only http, https and mailto addresses become links (safeLink); web addresses open
 * in a new tab without telling the other site where the reader came from. Any other address is shown as text.
 */
@Component({
  selector: 'app-url-display',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (link(); as link) {
      @if (link.external) {
        <a class="ext" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ label() }}<app-icon name="ext" size="xs" /><span class="sr-only"> (opens in a new tab)</span></a>
      } @else {
        <a [href]="link.href">{{ label() }}</a>
      }
    } @else {
      <span>{{ label() }}</span>
      @if (label() !== url()) {
        <span class="mono muted"> {{ url() }}</span>
      }
    }
  `,
})
export class UrlDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  /** The address: the value's url, or the value itself when it was stored as a plain string. */
  protected readonly url = computed(() => member(this.value(), 'url') ?? text(this.value()) ?? '');
  protected readonly label = computed(() => member(this.value(), 'label') ?? this.url());
  protected readonly link = computed(() => safeLink(this.url()));
}
```

Create `client/src/app/fields/types/ip-address.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import type { FieldShape } from '../field-type';
import { text } from '../values';

/** An IP address, in mono, with a copy button. */
@Component({
  selector: 'app-ip-address-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="hostcell"><span class="mono">{{ ip() }}</span><app-copy-button [value]="ip()" /></span>`,
})
export class IpAddressDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly ip = computed(() => text(this.value()) ?? '');
}
```

Create `client/src/app/fields/types/host-name.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import type { FieldShape } from '../field-type';
import { text } from '../values';

/** A host name on an asset tag ("HOST | sftp.northwind.example"), with a copy button. */
@Component({
  selector: 'app-host-name-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="hostcell">
      <span class="atag"><span class="atag__k" aria-hidden="true">HOST</span><span class="atag__v">{{ host() }}</span></span>
      <app-copy-button [value]="host()" />
    </span>
  `,
})
export class HostNameDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly host = computed(() => text(this.value()) ?? '');
}
```

Create `client/src/app/fields/types/external-reference.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';
import { safeLink } from '../links';
import { member } from '../values';

/** An ID in another system (a ServiceNow CI): the ID in mono, a link when it has a web address, and its name below. */
@Component({
  selector: 'app-external-reference-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (link(); as link) {
      <a class="mono" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ id() }}<span class="sr-only"> (opens in a new tab)</span></a>
    } @else {
      <span class="mono">{{ id() }}</span>
    }
    @if (name(); as name) {
      <span class="cell-sub">{{ name }}</span>
    }
  `,
})
export class ExternalReferenceDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly id = computed(() => member(this.value(), 'externalId') ?? '');
  protected readonly name = computed(() => member(this.value(), 'name'));
  protected readonly link = computed(() => {
    const link = safeLink(member(this.value(), 'url'));
    return link?.external ? link : null;
  });
}
```

Create `client/src/app/fields/types/record-link.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import type { FieldShape } from '../field-type';
import { member } from '../values';

/** A reference to another system or component: its link type's label, and its name as a link to its page. */
@Component({
  selector: 'app-record-link-display',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (linkType(); as linkType) {
      <span class="label">{{ linkType }}</span>{{ ' ' }}
    }
    @if (target.hasValue() && target.value(); as record) {
      <a [routerLink]="['/', record.kind === 'system' ? 'systems' : 'components', record.id]">{{ record.name }}</a>
    } @else if (target.isLoading()) {
      <span class="muted">Loading…</span>
    } @else {
      <span class="muted">A record that no longer exists</span>
    }
  `,
})
export class RecordLinkDisplay {
  private readonly lookups = inject(LookupsService);
  private readonly names = inject(RecordNames);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  private readonly recordId = computed(() => member(this.value(), 'recordId'));

  protected readonly linkType = computed(() => {
    const code = member(this.value(), 'linkType');
    return code ? this.lookups.label('LinkType', code) : null;
  });

  protected readonly target = resource({
    params: () => this.recordId() ?? undefined,
    loader: ({ params }) => this.names.find(params),
  });
}
```

Create `client/src/app/fields/field-types.ts`:

```ts
import type { Provider } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
import { CheckboxDisplay } from './types/checkbox';
import { DateDisplay } from './types/date';
import { ExternalReferenceDisplay } from './types/external-reference';
import { HostNameDisplay } from './types/host-name';
import { IpAddressDisplay } from './types/ip-address';
import { NumberDisplay } from './types/number';
import { RecordLinkDisplay } from './types/record-link';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
import { member, settingsOf, text } from './values';

const blank = (value: unknown) => text(value) === null;
const inline = (): FieldLayout => 'inline';

/**
 * The client's field-type registry, keyed by the type keys of `GET field-types` (sub-project 2 spec 4). It mirrors the
 * server's: each entry shows a value, says whether a value is empty by the server's own completeness rule, and says
 * where the field sits. A type added on the server needs one entry here (and its editor in 2b).
 */
export const FIELD_TYPES: FieldTypes = {
  text: {
    display: TextDisplay,
    isEmpty: blank,
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
  },
  number: { display: NumberDisplay, isEmpty: (value) => typeof value !== 'number', layout: inline },
  date: { display: DateDisplay, isEmpty: blank, layout: inline },
  checkbox: { display: CheckboxDisplay, isEmpty: (value) => typeof value !== 'boolean', layout: inline },
  url: { display: UrlDisplay, isEmpty: (value) => (member(value, 'url') ?? text(value)) === null, layout: inline },
  ipAddress: { display: IpAddressDisplay, isEmpty: blank, layout: inline },
  hostName: { display: HostNameDisplay, isEmpty: blank, layout: inline },
  externalReference: { display: ExternalReferenceDisplay, isEmpty: (value) => member(value, 'externalId') === null, layout: inline },
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
};

export { UNKNOWN_FIELD_TYPE };

/** Provides the registry to FieldValue, lists and tables (in the app's config, and in tests that show fields). */
export function provideFieldTypes(): Provider {
  return { provide: FIELD_TYPE_REGISTRY, useValue: FIELD_TYPES };
}

/** The entry for a type key; the unknown-type entry for a key this build doesn't know. */
export function fieldType(type: string): FieldTypeEntry {
  return entryOf(FIELD_TYPES, type);
}

/** True when a field's value counts as empty (the reading page hides it). */
export function isEmptyValue(field: FieldShape, value: unknown): boolean {
  return fieldType(field.type).isEmpty(value, field);
}
```

Create `client/src/app/fields/field-value.ts`:

```ts
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldShape, entryOf } from './field-type';

/** Shows one value by its field's type, asking the registry which component to use (unknown types included). */
@Component({
  selector: 'app-field-value',
  imports: [NgComponentOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ng-container *ngComponentOutlet="display(); inputs: inputs()" />`,
})
export class FieldValue {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  readonly field = input.required<FieldShape>();
  readonly value = input<unknown>();

  protected readonly display = computed(() => entryOf(this.registry, this.field().type).display);
  protected readonly inputs = computed(() => ({ value: this.value(), field: this.field() }));
}
```

In `client/src/app/app.config.ts`, replace:

```ts
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { PreferencesService } from './preferences/preferences.service';
import { VitalsTitleStrategy } from './title-strategy';
```

with:

```ts
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { provideFieldTypes } from './fields/field-types';
import { PreferencesService } from './preferences/preferences.service';
import { VitalsTitleStrategy } from './title-strategy';
```

In `client/src/app/app.config.ts`, replace:

```ts
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideAppInitializer(startSession),
  ],
```

with:

```ts
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideFieldTypes(),
    provideAppInitializer(startSession),
  ],
```

In `client/tsconfig.app.json`, replace:

```json
  ],
  "exclude": [
    "src/**/*.spec.ts"
  ]
}
```

with:

```json
  ],
  "exclude": [
    "src/**/*.spec.ts",
    "src/**/testing.ts"
  ]
}
```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  200 passed (200)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/api/types.ts \
  client/src/app/app.config.ts \
  client/src/app/fields/field-type.ts \
  client/src/app/fields/field-types.spec.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/fields/field-value.ts \
  client/src/app/fields/links.spec.ts \
  client/src/app/fields/links.ts \
  client/src/app/fields/testing.ts \
  client/src/app/fields/types/checkbox.ts \
  client/src/app/fields/types/date.ts \
  client/src/app/fields/types/external-reference.ts \
  client/src/app/fields/types/host-name.ts \
  client/src/app/fields/types/ip-address.ts \
  client/src/app/fields/types/number.ts \
  client/src/app/fields/types/record-link.ts \
  client/src/app/fields/types/text.ts \
  client/src/app/fields/types/unknown.ts \
  client/src/app/fields/types/url.ts \
  client/src/app/fields/values.ts \
  client/src/app/shared/lookups.service.spec.ts \
  client/src/app/shared/lookups.service.ts \
  client/src/app/shared/record-names.service.ts \
  client/tsconfig.app.json
git commit -m "feat(client): the field-type registry, the plain field displays and the link-scheme check

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 9: Rich text, `attachment:` images and attachment fields

Rich text is prepared in an inert template and then goes through Angular's sanitizer (Decision 9). An attachment field shows its files from the record's attachments: images in place with a caption and "Open full size", other files as downloads. The record page will provide those attachments through `RecordContext` (plan 2a-2); outside a record page the field says its files aren't attached.

**Files:**
- Create: `client/src/app/fields/record-context.ts`, `client/src/app/fields/rich-text.ts`, `client/src/app/fields/types/attachment.ts`, `client/src/app/fields/types/rich-text.ts`
- Modify: `client/src/app/fields/field-types.ts`
- Test: `client/src/app/fields/field-types.spec.ts`, `client/src/app/fields/rich-text.spec.ts`, `client/src/app/fields/types/attachment.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/fields/field-types.spec.ts`, replace:

```ts
    ['externalReference', { source: 'ServiceNow CI' }, { externalId: 'CI0004127' }],
    ['recordLink', { linkType: 'depends-on' }, { recordId: 'r-1' }],
    ['hologram', null, { anything: true }],
  ])('counts a %s as empty by the server’s rule', (type, empty, filled) => {
```

with:

```ts
    ['externalReference', { source: 'ServiceNow CI' }, { externalId: 'CI0004127' }],
    ['recordLink', { linkType: 'depends-on' }, { recordId: 'r-1' }],
    ['richText', '', '<p>Clock drift.</p>'],
    ['attachment', { attachmentIds: [] }, { attachmentIds: ['0199b1a0-0000-7000-8000-00000000d1a6'] }],
    ['hologram', null, { anything: true }],
  ])('counts a %s as empty by the server’s rule', (type, empty, filled) => {
```

Create `client/src/app/fields/rich-text.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideFieldTypes } from './field-types';
import { prepareRichText } from './rich-text';
import { renderValue } from './testing';

const diagram = '0199b1a0-0000-7000-8000-00000000d1a6';

describe('rich text', () => {
  const prepare = (html: string) => prepareRichText(html, document);

  it('keeps the sanitized subset as it is', () => {
    const html = '<h3>Steps</h3><ol><li>Confirm the plan year.</li></ol><p>Run <code>w32tm /resync</code>.</p><pre><code>Test-NetConnection</code></pre><blockquote>Quote</blockquote><table><thead><tr><th>A</th></tr></thead><tbody><tr><td>1</td></tr></tbody></table>';

    expect(prepare(html)).toBe(html);
  });

  it('shows attachment images from the API and drops images from anywhere else', () => {
    expect(prepare(`<p><img src="attachment:${diagram.toUpperCase()}" alt="Diagram"></p>`)).toBe(`<p><img src="/api/v1/attachments/${diagram}" alt="Diagram"></p>`);
    expect(prepare('<p>a<img src="https://tracker.example/pixel.gif">b<img src="attachment:not-a-guid">c</p>')).toBe('<p>abc</p>');
  });

  it('opens web links and attachments in a new tab without a referrer, and keeps mailto in place', () => {
    expect(prepare('<a href="https://status.northwind.example">status</a>')).toBe('<a href="https://status.northwind.example/" target="_blank" rel="noopener noreferrer">status</a>');
    expect(prepare(`<a href="attachment:${diagram}">runbook</a>`)).toBe(`<a href="/api/v1/attachments/${diagram}" target="_blank" rel="noopener noreferrer">runbook</a>`);
    expect(prepare('<a href="mailto:hris@riverton.example" target="_blank">HRIS</a>')).toBe('<a href="mailto:hris@riverton.example">HRIS</a>');
  });

  it('keeps the words of a link it won’t follow', () => {
    expect(prepare('<a href="javascript:alert(1)">click</a> <a href="https://bank.example@evil.example">bank</a>')).toBe('<a>click</a> <a>bank</a>');
  });

  it('runs nothing while preparing', () => {
    const ran = vi.fn();
    (window as unknown as { ran: () => void }).ran = ran;

    prepare('<img src="x" onerror="ran()"><script>ran()</script>');

    expect(ran).not.toHaveBeenCalled();
  });

  describe('display', () => {
    beforeEach(() => TestBed.configureTestingModule({ providers: [provideFieldTypes()] }));

    it('renders through Angular’s sanitizer, which removes anything the server should already have', async () => {
      const page = await renderValue('richText', '<p onclick="alert(1)">Clock drift<script>alert(2)</script> on <strong>hrapp-p01</strong>.</p><a href="https://example.org">x</a>');
      const rte = page.querySelector('.rte')!;

      expect(rte.innerHTML).toBe('<p>Clock drift on <strong>hrapp-p01</strong>.</p><a href="https://example.org/" target="_blank" rel="noopener noreferrer">x</a>');
    });

    it('shows nothing for a value that isn’t text', async () => {
      expect((await renderValue('richText', { html: '<p>x</p>' })).querySelector('.rte')?.innerHTML).toBe('');
    });
  });
});
```

Create `client/src/app/fields/types/attachment.spec.ts`:

```ts
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Attachment } from '../../api/types';
import { provideFieldTypes } from '../field-types';
import { RecordContext } from '../record-context';
import { renderValue, shownText } from '../testing';
import { fileKind, fileSize } from './attachment';

const diagram: Attachment = {
  id: '0199b1a0-0000-7000-8000-00000000d1a6',
  recordId: 'r-1',
  fileName: 'harbor-architecture.png',
  contentType: 'image/png',
  sizeBytes: 188_416,
  sha256: 'ab',
  inline: true,
  uploadedAt: '2026-09-30T15:00:00Z',
  uploadedBy: 'Marcus Lee',
};
const runbook: Attachment = { ...diagram, id: '0199b1a0-0000-7000-8000-0000000000f1', fileName: 'cutover runbook.docx', contentType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', sizeBytes: 2_516_582, inline: false };

describe('attachment display', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [provideFieldTypes(), { provide: RecordContext, useValue: { recordId: signal('r-1'), attachments: signal([diagram, runbook]) } }],
    }),
  );

  it('shows an image in place, with its caption and a link to open it full size', async () => {
    const page = await renderValue('attachment', { attachmentIds: [diagram.id] });
    const image = page.querySelector('figure img')!;

    expect(image.getAttribute('src')).toBe(`/api/v1/attachments/${diagram.id}`);
    expect(image.getAttribute('alt')).toBe('harbor-architecture.png');
    expect([...page.querySelectorAll('figcaption > span, figcaption > a')].map((e) => e.textContent)).toEqual([
      'harbor-architecture.png',
      'PNG · 184 KB',
      'Open full size (opens in a new tab)',
    ]);
    expect(page.querySelector('figcaption a')?.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('links any other file for download', async () => {
    const page = await renderValue('attachment', { attachmentIds: [runbook.id] });

    expect(page.querySelector('img')).toBeNull();
    expect(page.querySelector('a')?.getAttribute('href')).toBe(`/api/v1/attachments/${runbook.id}`);
    expect(page.querySelector('a')?.hasAttribute('download')).toBe(true);
    expect(page.querySelector('a')?.textContent).toBe('cutover runbook.docx');
    expect(page.querySelector('.file .muted')?.textContent).toBe('DOCX · 2.4 MB');
  });

  it('says when a file is no longer attached', async () => {
    expect(shownText(await renderValue('attachment', { attachmentIds: ['0199b1a0-0000-7000-8000-000000000000'] }))).toBe('A file that is no longer attached to this record');
  });

  it('writes sizes and kinds as people read them', () => {
    expect([500, 188_416, 2_516_582].map(fileSize)).toEqual(['1 KB', '184 KB', '2.4 MB']);
    expect(['diagram.PNG', 'notes', '.env'].map(fileKind)).toEqual(['PNG', 'File', 'File']);
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./rich-text"
```

- [ ] **Step 3: Implement**

Create `client/src/app/fields/record-context.ts`:

```ts
import type { Signal } from '@angular/core';
import type { Attachment } from '../api/types';

/**
 * What the field displays on one record page share, provided by that page: the record's id (secret values are
 * revealed by it) and its attachments (an attachment field and rich-text images name files by id). Displays outside
 * a record page get none, and say so.
 */
export abstract class RecordContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
}
```

Create `client/src/app/fields/rich-text.ts`:

```ts
import { apiBase } from '../api/types';
import { safeLink } from './links';

const attachmentUrl = /^attachment:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$/i;

/**
 * Prepares rich text for the page. The server has already sanitized it to the subset of spec 1, 4.4; this maps
 * `attachment:{id}` images and links to the attachment's address, makes web links and attachment links open in a new
 * tab without a referrer (so a file never replaces the app), and drops anything else that points somewhere (an image from elsewhere, a link with another scheme). The
 * markup is parsed in an inert template, so nothing in it runs or loads here, and Angular's sanitizer still checks the
 * result when it is bound with [innerHTML]: the second layer (sub-project 2 spec 6). Nothing bypasses it.
 */
export function prepareRichText(html: string, document: Document): string {
  const template = document.createElement('template');
  template.innerHTML = html;
  const content = template.content;

  for (const image of [...content.querySelectorAll('img')]) {
    const id = attachmentUrl.exec(image.getAttribute('src') ?? '')?.[1];
    if (id) {
      image.setAttribute('src', `${apiBase}/attachments/${id.toLowerCase()}`);
      image.setAttribute('alt', image.getAttribute('alt') ?? '');
    } else {
      image.remove();
    }
  }

  for (const anchor of [...content.querySelectorAll('a')]) {
    const href = anchor.getAttribute('href') ?? '';
    const id = attachmentUrl.exec(href)?.[1];
    const link = safeLink(href);
    anchor.removeAttribute('target');
    anchor.removeAttribute('rel');
    if (id) {
      anchor.setAttribute('href', `${apiBase}/attachments/${id.toLowerCase()}`);
      anchor.setAttribute('target', '_blank');
      anchor.setAttribute('rel', 'noopener noreferrer');
    } else if (link?.external) {
      anchor.setAttribute('href', link.href);
      anchor.setAttribute('target', '_blank');
      anchor.setAttribute('rel', 'noopener noreferrer');
    } else if (link) {
      anchor.setAttribute('href', link.href);
    } else {
      anchor.removeAttribute('href');
    }
  }

  return template.innerHTML;
}
```

Create `client/src/app/fields/types/rich-text.ts`:

```ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { FieldShape } from '../field-type';
import { prepareRichText } from '../rich-text';

/** Rich text, as the server sanitized it, with attachment images in place (prepareRichText) and Angular's sanitizer on top. */
@Component({
  selector: 'app-rich-text-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="rte" [innerHTML]="html()"></div>`,
})
export class RichTextDisplay {
  private readonly document = inject(DOCUMENT);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly html = computed(() => {
    const value = this.value();
    return typeof value === 'string' ? prepareRichText(value, this.document) : '';
  });
}
```

Create `client/src/app/fields/types/attachment.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { apiBase, type Attachment } from '../../api/types';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { RecordContext } from '../record-context';
import { asArray, asRecord, text } from '../values';

/** "184 KB", "2.4 MB". */
export function fileSize(bytes: number): string {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** "PNG" for harbor-architecture.png. */
export function fileKind(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 ? fileName.slice(dot + 1).toUpperCase() : 'File';
}

/**
 * One attached file: an image the API serves inline (PNG, JPEG, GIF, WebP) is shown in place with its caption and an
 * "Open full size" link; any other file is a download link with its kind and size.
 */
@Component({
  selector: 'app-attachment-file',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let file = attachment();
    @if (file.inline) {
      <figure class="figure">
        <img [src]="url()" [alt]="file.fileName" loading="lazy" />
        <figcaption>
          <app-icon name="file" size="xs" /><span class="mono">{{ file.fileName }}</span><span>{{ kind() }} · {{ size() }}</span>
          <a [href]="url()" target="_blank" rel="noopener noreferrer">Open full size<span class="sr-only"> (opens in a new tab)</span></a>
        </figcaption>
      </figure>
    } @else {
      <span class="file">
        <app-icon name="file" size="xs" /><a [href]="url()" download>{{ file.fileName }}</a><span class="muted">{{ kind() }} · {{ size() }}</span>
      </span>
    }
  `,
})
export class AttachmentFile {
  readonly attachment = input.required<Attachment>();

  protected readonly url = computed(() => `${apiBase}/attachments/${this.attachment().id}`);
  protected readonly kind = computed(() => fileKind(this.attachment().fileName));
  protected readonly size = computed(() => fileSize(this.attachment().sizeBytes));
}

/** An attachment field: each of its files, found among the record's attachments. */
@Component({
  selector: 'app-attachment-display',
  imports: [AttachmentFile],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="files">
      @for (file of files(); track file.id) {
        @if (file.attachment; as attachment) {
          <app-attachment-file [attachment]="attachment" />
        } @else {
          <span class="muted">A file that is no longer attached to this record</span>
        }
      }
    </div>
  `,
})
export class AttachmentDisplay {
  private readonly context = inject(RecordContext, { optional: true });

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly files = computed(() => {
    const attachments = this.context?.attachments() ?? [];
    return asArray(asRecord(this.value())?.['attachmentIds'])
      .map((id) => text(id))
      .filter((id): id is string => id !== null)
      .map((id) => ({ id, attachment: attachments.find((a) => a.id.toLowerCase() === id.toLowerCase()) }));
  });
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
import type { Provider } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
import { CheckboxDisplay } from './types/checkbox';
import { DateDisplay } from './types/date';
```

with:

```ts
import type { Provider } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CheckboxDisplay } from './types/checkbox';
import { DateDisplay } from './types/date';
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
import { NumberDisplay } from './types/number';
import { RecordLinkDisplay } from './types/record-link';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
import { member, settingsOf, text } from './values';

const blank = (value: unknown) => text(value) === null;
const inline = (): FieldLayout => 'inline';

/**
```

with:

```ts
import { NumberDisplay } from './types/number';
import { RecordLinkDisplay } from './types/record-link';
import { RichTextDisplay } from './types/rich-text';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
import { asArray, asRecord, member, settingsOf, text } from './values';

const blank = (value: unknown) => text(value) === null;
const inline = (): FieldLayout => 'inline';
const wide = (): FieldLayout => 'wide';

/**
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
  },
  number: { display: NumberDisplay, isEmpty: (value) => typeof value !== 'number', layout: inline },
  date: { display: DateDisplay, isEmpty: blank, layout: inline },
```

with:

```ts
    layout: (field) => (settingsOf(field)['multiline'] === true ? 'wide' : 'inline'),
  },
  richText: { display: RichTextDisplay, isEmpty: blank, layout: wide },
  number: { display: NumberDisplay, isEmpty: (value) => typeof value !== 'number', layout: inline },
  date: { display: DateDisplay, isEmpty: blank, layout: inline },
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  externalReference: { display: ExternalReferenceDisplay, isEmpty: (value) => member(value, 'externalId') === null, layout: inline },
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
};

```

with:

```ts
  externalReference: { display: ExternalReferenceDisplay, isEmpty: (value) => member(value, 'externalId') === null, layout: inline },
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
  attachment: { display: AttachmentDisplay, isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0, layout: wide },
};

```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  213 passed (213)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/field-types.spec.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/fields/record-context.ts \
  client/src/app/fields/rich-text.spec.ts \
  client/src/app/fields/rich-text.ts \
  client/src/app/fields/types/attachment.spec.ts \
  client/src/app/fields/types/attachment.ts \
  client/src/app/fields/types/rich-text.ts
git commit -m "feat(client): rich text through a second sanitizer layer, attachment: images, and attachment fields

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---

### Task 10: Contacts, servers, certificates, secrets, lists and tables

The composite types bring their own blocks, as the samples draw them: contacts and servers as tables (servers grouped by environment, in the order the list names them), certificates and secrets as plates with their days tags. A list of one of these shows them all together; a list of anything else is a plain list of values, each shown by its type; a table shows its columns from its settings, each cell by its column's type. `SecretValue` says whether a value is stored (Readers' view); plan 2a-2 adds the reveal. A test pins the registry's 17 keys. This task ends the "shared pieces and field displays" checkpoint of spec 2 §9.

**Files:**
- Create: `client/src/app/fields/secret-value.ts`, `client/src/app/fields/types/certificate.ts`, `client/src/app/fields/types/contact.ts`, `client/src/app/fields/types/list.ts`, `client/src/app/fields/types/secret.ts`, `client/src/app/fields/types/server.ts`, `client/src/app/fields/types/table.ts`
- Modify: `client/src/app/fields/field-types.ts`
- Test: `client/src/app/fields/field-types.spec.ts`, `client/src/app/fields/types/composite-types.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/fields/field-types.spec.ts`, replace:

```ts
    ['richText', '', '<p>Clock drift.</p>'],
    ['attachment', { attachmentIds: [] }, { attachmentIds: ['0199b1a0-0000-7000-8000-00000000d1a6'] }],
    ['hologram', null, { anything: true }],
  ])('counts a %s as empty by the server’s rule', (type, empty, filled) => {
```

with:

```ts
    ['richText', '', '<p>Clock drift.</p>'],
    ['attachment', { attachmentIds: [] }, { attachmentIds: ['0199b1a0-0000-7000-8000-00000000d1a6'] }],
    ['contact', { role: 'Owner' }, { name: 'Dana Whitfield' }],
    ['server', { ips: ['10.0.0.1'] }, { host: 'hrapp-p01' }],
    ['certificate', { issuer: 'Sectigo' }, { subject: 'harbor.riverton.example' }],
    ['secret', { location: 'kv/x' }, { name: 'svc_harbor_sftp' }],
    ['list', [], [{ host: 'hrapp-p01' }]],
    ['table', [], [{ id: 'r1' }]],
    ['hologram', null, { anything: true }],
  ])('counts a %s as empty by the server’s rule', (type, empty, filled) => {
```

In `client/src/app/fields/field-types.spec.ts`, replace:

```ts
    expect(isEmptyValue(field, undefined)).toBe(true);
    expect(isEmptyValue(field, filled)).toBe(false);
  });

```

with:

```ts
    expect(isEmptyValue(field, undefined)).toBe(true);
    expect(isEmptyValue(field, filled)).toBe(false);
  });

  it('gives servers, contacts, certificates, secrets, their lists and tables a block of their own', () => {
    const list = (itemType: string) => ({ key: 'f', label: 'F', type: 'list', settings: { itemType } });

    expect(['server', 'contact', 'certificate', 'secret'].map((itemType) => fieldType('list').layout(list(itemType)))).toEqual(['block', 'block', 'block', 'block']);
    expect(['url', 'text', 'hologram'].map((itemType) => fieldType('list').layout(list(itemType)))).toEqual(['wide', 'wide', 'wide']);
    expect(fieldType('table').layout({ key: 'f', label: 'F', type: 'table' })).toBe('block');
    expect(fieldType('secret').layout({ key: 'f', label: 'F', type: 'secret' })).toBe('block');
  });

  it('knows all 17 field types of GET field-types', () => {
    expect(Object.keys(FIELD_TYPES).sort()).toEqual([
      'attachment', 'certificate', 'checkbox', 'contact', 'date', 'externalReference', 'hostName', 'ipAddress', 'list',
      'number', 'recordLink', 'richText', 'secret', 'server', 'table', 'text', 'url',
    ]);
  });

```

Create `client/src/app/fields/types/composite-types.spec.ts`:

```ts
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CLOCK } from '../../shared/dates';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { provideFieldTypes } from '../field-types';
import { renderValue, shownText } from '../testing';
import { mailtoHref, telHref } from './contact';
import { environmentTag } from './server';

function cells(row: Element): string[] {
  return [...row.querySelectorAll('td')].map((cell) => shownText(cell as HTMLElement));
}

describe('composite field displays', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [
        provideFieldTypes(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        { provide: LookupsService, useValue: { label: (_category: string, code: string) => code } },
        { provide: RecordNames, useValue: { find: vi.fn() } },
      ],
    }),
  );

  describe('contacts', () => {
    it('shows each contact with a phone link, an email link and whether they are internal', async () => {
      const page = await renderValue('list', [
        { id: 'c1', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412', email: 'dana.whitfield@riverton.example', isInternal: true },
        { id: 'c2', name: 'Northwind Support Desk', role: 'Vendor support', phone: '1-800-555-0142', directoryUrl: 'https://support.northwind.example', isInternal: false },
        { id: 'c3', role: 'Nameless' },
      ], { itemType: 'contact' });
      const rows = page.querySelectorAll('tbody tr');

      expect(rows).toHaveLength(2);
      expect(cells(rows[0]!)).toEqual(['Dana Whitfield', 'System owner', 'x4412', 'dana.whitfield@riverton.example', 'Internal']);
      expect(rows[0]!.querySelector('a.mono')?.getAttribute('href')).toBe('tel:x4412');
      expect(rows[0]!.querySelector('a[href^="mailto:"]')?.getAttribute('href')).toBe('mailto:dana.whitfield@riverton.example');
      expect(cells(rows[1]!)).toEqual(['Northwind Support Desk', 'Vendor support', '1-800-555-0142', 'support.northwind.example (opens in a new tab)', 'External']);
      expect(rows[1]!.querySelector('a[target="_blank"]')?.getAttribute('rel')).toBe('noopener noreferrer');
    });

    it('links only phone numbers and addresses that are what they seem', () => {
      expect([telHref('x4412'), telHref('1-800-555-0142'), telHref('call me'), telHref(null)]).toEqual(['tel:x4412', 'tel:18005550142', null, null]);
      expect([mailtoHref('hris@riverton.example'), mailtoHref('not an email')]).toEqual(['mailto:hris@riverton.example', null]);
      expect(['a@b?subject=x', 'a@b,c@d', 'a@b;c@d', 'a@b%3Fbcc=x', 'a<b>@c', '"a"@b', 'a@b&cc=x'].map(mailtoHref)).toEqual([null, null, null, null, null, null, null]);
    });
  });

  describe('servers', () => {
    it('groups servers by environment, in the order the list names them, with host tags and copy buttons', async () => {
      const page = await renderValue('list', [
        { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App / SAML connector', environment: 'Production', url: 'https://harbor.riverton.example' },
        { id: 's2', host: 'hrapp-i01.corp.riverton.example', ips: ['10.30.4.11', '10.30.4.12'], role: 'All roles', environment: 'Integration', notes: 'Rebuilt monthly.' },
        { id: 's3', host: 'hrapp-p02.corp.riverton.example', ips: [], environment: 'Production', url: 'javascript:alert(1)' },
      ], { itemType: 'server' });

      expect([...page.querySelectorAll('tr.grp th')].map((th) => shownText(th as HTMLElement))).toEqual(['Production2 servers', 'Integration1 server']);
      const rows = page.querySelectorAll('tbody tr:not(.grp)');
      expect(rows[0]!.querySelector('.atag__k')?.textContent).toBe('PRD');
      expect(rows[0]!.querySelector('.atag__v')?.textContent).toBe('hrapp-p01.corp.riverton.example');
      expect(rows[0]!.querySelector('button')?.getAttribute('aria-label')).toBe('Copy hrapp-p01.corp.riverton.example');
      expect(rows[0]!.querySelector('a')?.getAttribute('href')).toBe('https://harbor.riverton.example/');
      expect(rows[1]!.querySelector('a')).toBeNull();
      expect(shownText(rows[1]!.querySelector('td[data-label="URL"]')!)).toBe('javascript:alert(1)');
      expect(cells(rows[2]!).slice(1, 3)).toEqual(['10.30.4.11, 10.30.4.12', 'All roles Rebuilt monthly.']);
    });

    it('tags environments as people abbreviate them', () => {
      expect(['Production', 'Integration', 'Development', 'Staging', 'Disaster recovery', null].map(environmentTag)).toEqual(['PRD', 'INT', 'DEV', 'STG', 'DIS', 'HOST']);
    });
  });

  describe('certificates and secrets', () => {
    it('shows a certificate’s details and how soon it expires', async () => {
      const page = await renderValue('list', [
        { id: 'k1', subject: 'harbor.riverton.example', issuer: 'Sectigo RSA OV', thumbprint: '9F:3A', expiresOn: '2026-10-15', installedOn: 'vip-harbor-443', renewalNotes: 'Request through the PKI form.' },
      ], { itemType: 'certificate' });

      expect(page.querySelector('.cs__name')?.textContent).toBe('harbor.riverton.example');
      expect([...page.querySelectorAll('.cs__meta dd')].map((dd) => dd.textContent)).toEqual(['Sectigo RSA OV', '9F:3A', 'vip-harbor-443', 'Oct 15, 2026 (12 days)', 'Request through the PKI form.']);
      expect(page.querySelector('.dtag')?.textContent?.replace(/\s/g, '')).toBe('Warning12d');
    });

    it('shows a secret’s details, never a value, and says whether one is stored', async () => {
      const page = await renderValue('list', [
        { id: 'a1', name: 'svc_harbor_sftp', usedBy: 'Payroll export feed', location: 'kv/apps/harbor/sftp', owner: 'Dana Whitfield', expiresOn: '2026-10-31', hasStoredValue: true },
        { id: 'a2', name: 'Northwind API client secret', expiresOn: '2026-09-30', hasStoredValue: false },
      ], { itemType: 'secret' });
      const cards = page.querySelectorAll('.cs');

      expect(cards[0]!.querySelector('.cs__name')?.textContent).toBe('svc_harbor_sftp');
      expect(cards[0]!.querySelector('.span-3 .stag')?.textContent?.trim()).toBe('Value stored');
      expect(cards[0]!.querySelector('.span-3 .logged')?.textContent).toBe('Editors and administrators can reveal it.');
      expect(shownText(cards[1]!.querySelector('.span-3 dd')!)).toBe('No value stored in VITALS.');
      expect(cards[1]!.querySelector('.dtag')?.textContent?.replace(/\s/g, '')).toBe('Expired3d');
      expect(cards[0]!.querySelector('app-secret-value')).not.toBeNull();
    });
  });

  describe('lists and tables', () => {
    it('lists plain values one per line, each by its type, leaving out empty ones', async () => {
      const page = await renderValue('list', [{ url: 'https://git.riverton.example/apps/permit-portal', label: 'permit-portal' }, { url: '' }], { itemType: 'url' });

      expect([...page.querySelectorAll('.vlist > li')].map((li) => shownText(li as HTMLElement))).toEqual(['permit-portal (opens in a new tab)']);
    });

    it('shows the items of a list whose item type is unknown as stored', async () => {
      const page = await renderValue('list', [{ beam: 'blue' }], { itemType: 'hologram' });

      expect(page.querySelector('.vlist pre.raw')).not.toBeNull();
    });

    it('shows a table’s columns from its settings and each cell by its column’s type', async () => {
      const page = await renderValue('table', [
        { id: 'r1', port: 22, host: 'sftp.northwind.example', open: true },
        { id: 'r2', port: 443, host: '', open: false },
      ], {
        columns: [
          { key: 'host', label: 'Host', type: 'hostName' },
          { key: 'port', label: 'Port', type: 'number' },
          { key: 'open', label: 'Open', type: 'checkbox' },
          { key: 'beam', label: 'Beam', type: 'hologram' },
        ],
      });

      expect([...page.querySelectorAll('th')].map((th) => th.textContent)).toEqual(['Host', 'Port', 'Open', 'Beam']);
      const rows = page.querySelectorAll('tbody tr');
      expect(rows[0]!.querySelector('.atag__v')?.textContent).toBe('sftp.northwind.example');
      expect(cells(rows[1]!)).toEqual(['—', '443', 'No', '—']);
    });
  });
});
```

- [ ] **Step 2: Run them to see them fail**

```bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/fields 2>&1 | grep -m1 -E "ERROR|Tests ")
```

Expected:

```text
✘ [ERROR] Could not resolve "./contact"
```

- [ ] **Step 3: Implement**

Create `client/src/app/fields/secret-value.ts`:

```ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/**
 * A secret's value. VITALS never sends a stored value with the record: the page only knows whether one is stored.
 * Readers see "Value stored"; revealing it (Editors and Administrators) comes with the record page.
 */
@Component({
  selector: 'app-secret-value',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (hasStoredValue()) {
      <span class="stag stag--quiet"><span><app-icon name="lock" size="xs" />Value stored</span></span>
      <p class="logged">Editors and administrators can reveal it.</p>
    } @else {
      <span class="muted">No value stored in VITALS.</span>
    }
  `,
})
export class SecretValue {
  /** The secret field's key and the secret's own id: the address of its stored value. */
  readonly fieldKey = input.required<string>();
  readonly valueId = input.required<string>();
  readonly name = input.required<string>();
  readonly hasStoredValue = input(false);
}
```

Create `client/src/app/fields/types/contact.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { safeLink } from '../links';
import { asArray, asRecord, member } from '../values';

/** A phone number as a tel: link, or null when it holds nothing a phone could dial. */
export function telHref(phone: string | null): string | null {
  const dialable = phone?.replace(/[^0-9+*#,;x]/gi, '') ?? '';
  return /\d/.test(dialable) ? `tel:${dialable}` : null;
}

/**
 * An email address as a mailto: link, or null when it isn't plainly one address: nothing that could add recipients,
 * headers or a body (`,` `;` `?` `&` `%`) or break out of the address (`<` `>` `"` `#` `/` `\`).
 */
export function mailtoHref(email: string | null): string | null {
  return email && /^[^\s@,;<>"%?#&/\\]+@[^\s@,;<>"%?#&/\\]+$/.test(email) ? `mailto:${email}` : null;
}

interface ContactRow {
  readonly name: string;
  readonly role: string | null;
  readonly phone: string | null;
  readonly tel: string | null;
  readonly email: string | null;
  readonly mailto: string | null;
  readonly directory: { href: string; host: string } | null;
  readonly isInternal: boolean | null;
}

/** Contacts, one row each: name, role, phone, email (or directory page), internal or external. */
@Component({
  selector: 'app-contact-display',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead><tr><th scope="col">Name</th><th scope="col">Role</th><th scope="col">Phone</th><th scope="col">Email</th><th scope="col">Internal or external</th></tr></thead>
        <tbody>
          @for (contact of rows(); track $index) {
            <tr>
              <td data-label="Name"><strong>{{ contact.name }}</strong></td>
              <td data-label="Role">{{ contact.role }}</td>
              <td data-label="Phone">
                @if (contact.tel) {
                  <a class="mono" [href]="contact.tel">{{ contact.phone }}</a>
                } @else {
                  {{ contact.phone }}
                }
              </td>
              <td data-label="Email">
                @if (contact.mailto) {
                  <a [href]="contact.mailto">{{ contact.email }}</a>
                } @else if (contact.directory; as directory) {
                  <a class="ext" [href]="directory.href" target="_blank" rel="noopener noreferrer">{{ directory.host }}<app-icon name="ext" size="xs" /><span class="sr-only"> (opens in a new tab)</span></a>
                } @else {
                  {{ contact.email }}
                }
              </td>
              <td data-label="Type">
                @if (contact.isInternal === true) {
                  <span class="stag stag--quiet"><span>Internal</span></span>
                } @else if (contact.isInternal === false) {
                  <span class="stag"><span>External</span></span>
                }
              </td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class ContactDisplay {
  /** One contact, or a list's contacts. */
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly rows = computed<ContactRow[]>(() =>
    (Array.isArray(this.value()) ? asArray(this.value()) : [this.value()])
      .filter((item) => member(item, 'name') !== null)
      .map((item) => {
        const phone = member(item, 'phone');
        const email = member(item, 'email');
        const directory = safeLink(member(item, 'directoryUrl'));
        const isInternal = asRecord(item)?.['isInternal'];
        return {
          name: member(item, 'name')!,
          role: member(item, 'role'),
          phone,
          tel: telHref(phone),
          email,
          mailto: mailtoHref(email),
          directory: directory?.external ? { href: directory.href, host: new URL(directory.href).host } : null,
          isInternal: typeof isInternal === 'boolean' ? isInternal : null,
        };
      }),
  );
}
```

Create `client/src/app/fields/types/server.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import { LookupsService } from '../../shared/lookups.service';
import type { FieldShape } from '../field-type';
import { type SafeLink, safeLink } from '../links';
import { asArray, asRecord, member, text } from '../values';

const tags: Readonly<Record<string, string>> = { production: 'PRD', integration: 'INT', development: 'DEV', test: 'TST', testing: 'TST', staging: 'STG', training: 'TRN' };

/** The short tag of an environment on a host's asset tag: PRD, INT, DEV, or the code's first three letters. */
export function environmentTag(code: string | null): string {
  return code ? (tags[code.toLowerCase()] ?? code.slice(0, 3).toUpperCase()) : 'HOST';
}

interface ServerRow {
  readonly host: string;
  readonly tag: string;
  readonly ips: string;
  readonly role: string | null;
  readonly notes: string | null;
  readonly url: string | null;
  readonly link: SafeLink | null;
}

interface ServerGroup {
  readonly name: string;
  readonly rows: readonly ServerRow[];
}

/**
 * Servers, grouped by environment in the order the list first names them (so Production, listed first, comes first):
 * host on an asset tag with a copy button, IP addresses, role (with any notes) and URL.
 */
@Component({
  selector: 'app-server-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead><tr><th scope="col">Host</th><th scope="col">IP</th><th scope="col">Role</th><th scope="col">URL</th></tr></thead>
        <tbody>
          @for (group of groups(); track group.name) {
            <tr class="grp"><th colspan="4" scope="colgroup">{{ group.name }}<span>{{ group.rows.length === 1 ? '1 server' : group.rows.length + ' servers' }}</span></th></tr>
            @for (server of group.rows; track $index) {
              <tr>
                <td data-label="Host">
                  <span class="hostcell">
                    <span class="atag"><span class="atag__k" aria-hidden="true">{{ server.tag }}</span><span class="atag__v">{{ server.host }}</span></span>
                    <app-copy-button [value]="server.host" />
                  </span>
                </td>
                <td data-label="IP"><span class="mono">{{ server.ips }}</span></td>
                <td data-label="Role">
                  {{ server.role }}
                  @if (server.notes) {
                    <span class="cell-sub">{{ server.notes }}</span>
                  }
                </td>
                <td data-label="URL">
                  @if (server.link; as link) {
                    <a class="mono" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ server.url }}<span class="sr-only"> (opens in a new tab)</span></a>
                  } @else if (server.url) {
                    <span class="mono">{{ server.url }}</span>
                  } @else {
                    <span class="muted">—</span>
                  }
                </td>
              </tr>
            }
          }
        </tbody>
      </table>
    </div>
  `,
})
export class ServerDisplay {
  private readonly lookups = inject(LookupsService);

  /** One server, or a list's servers. */
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly groups = computed<ServerGroup[]>(() => {
    const groups = new Map<string, ServerRow[]>();
    for (const item of Array.isArray(this.value()) ? asArray(this.value()) : [this.value()]) {
      const host = member(item, 'host');
      if (!host) {
        continue;
      }

      const environment = member(item, 'environment');
      const name = environment ? this.lookups.label('Environment', environment) : 'No environment';
      const url = member(item, 'url');
      const row: ServerRow = {
        host,
        tag: environmentTag(environment),
        ips: asArray(asRecord(item)?.['ips']).map(text).filter((ip) => ip !== null).join(', '),
        role: member(item, 'role'),
        notes: member(item, 'notes'),
        url,
        link: safeLink(url)?.external ? safeLink(url) : null,
      };
      groups.set(name, [...(groups.get(name) ?? []), row]);
    }

    return [...groups].map(([name, rows]) => ({ name, rows }));
  });
}
```

Create `client/src/app/fields/types/certificate.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, formatDay } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { asArray, member } from '../values';

/** "Oct 15, 2026 (12 days)", "Sep 30, 2026 (expired)". A malformed date is shown as it is. */
export function expiresText(now: Date, day: string): string {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(day)) {
    return day;
  }

  const days = daysFrom(now, day);
  return `${formatDay(day)} (${days < 0 ? 'expired' : days === 1 ? '1 day' : `${days} days`})`;
}

interface CertificateCard {
  readonly subject: string;
  readonly issuer: string | null;
  readonly thumbprint: string | null;
  readonly installedOn: string | null;
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly renewalNotes: string | null;
}

/** Certificates as plates: subject, issuer, thumbprint, where installed, expiry with its days tag, renewal notes. */
@Component({
  selector: 'app-certificate-display',
  imports: [ExpiryTag, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (cert of cards(); track $index) {
      <article class="cs">
        <span class="cs__icon" aria-hidden="true"><app-icon name="cert" size="md" /></span>
        <div>
          <div class="cs__top"><span class="kind">Certificate</span><span class="cs__name">{{ cert.subject }}</span></div>
          <dl class="cs__meta">
            @if (cert.issuer) {
              <div><dt class="label">Issuer</dt><dd>{{ cert.issuer }}</dd></div>
            }
            @if (cert.thumbprint) {
              <div><dt class="label">Thumbprint</dt><dd class="mono">{{ cert.thumbprint }}</dd></div>
            }
            @if (cert.installedOn) {
              <div><dt class="label">Installed on</dt><dd>{{ cert.installedOn }}</dd></div>
            }
            @if (cert.expires) {
              <div><dt class="label">Expires</dt><dd>{{ cert.expires }}</dd></div>
            }
            @if (cert.renewalNotes) {
              <div class="span-3"><dt class="label">Renewal</dt><dd class="pre-line">{{ cert.renewalNotes }}</dd></div>
            }
          </dl>
        </div>
        @if (cert.expiresOn) {
          <span class="cs__tag"><app-expiry-tag [expiresOn]="cert.expiresOn" /></span>
        }
      </article>
    }
  `,
  styles: `:host { display: block; }`,
})
export class CertificateDisplay {
  private readonly now = inject(CLOCK);

  /** One certificate, or a list's certificates. */
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly cards = computed<CertificateCard[]>(() =>
    (Array.isArray(this.value()) ? asArray(this.value()) : [this.value()])
      .filter((item) => member(item, 'subject') !== null)
      .map((item) => {
        const expiresOn = member(item, 'expiresOn');
        return {
          subject: member(item, 'subject')!,
          issuer: member(item, 'issuer'),
          thumbprint: member(item, 'thumbprint'),
          installedOn: member(item, 'installedOn'),
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          renewalNotes: member(item, 'renewalNotes'),
        };
      }),
  );
}
```

Create `client/src/app/fields/types/secret.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { SecretValue } from '../secret-value';
import { asArray, asRecord, member } from '../values';
import { expiresText } from './certificate';

interface SecretCard {
  readonly id: string | null;
  readonly name: string;
  readonly usedBy: string | null;
  readonly location: string | null;
  readonly owner: string | null;
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly hasStoredValue: boolean;
}

/**
 * Secrets as plates: name, used by, location, owner, expiry with its days tag, and the value. The value itself is
 * never part of the record; the plate only knows whether one is stored (SecretValue).
 */
@Component({
  selector: 'app-secret-display',
  imports: [ExpiryTag, Icon, SecretValue],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (secret of cards(); track secret.id ?? $index) {
      <article class="cs">
        <span class="cs__icon" aria-hidden="true"><app-icon name="key" size="md" /></span>
        <div>
          <div class="cs__top"><span class="kind">Secret</span><span class="cs__name">{{ secret.name }}</span></div>
          <dl class="cs__meta">
            @if (secret.usedBy) {
              <div><dt class="label">Used by</dt><dd>{{ secret.usedBy }}</dd></div>
            }
            @if (secret.location) {
              <div><dt class="label">Location</dt><dd class="mono">{{ secret.location }}</dd></div>
            }
            @if (secret.owner) {
              <div><dt class="label">Owner</dt><dd>{{ secret.owner }}</dd></div>
            }
            @if (secret.expires) {
              <div><dt class="label">Expires</dt><dd>{{ secret.expires }}</dd></div>
            }
            <div class="span-3">
              <dt class="label">Value</dt>
              <dd>
                @if (secret.id; as id) {
                  <app-secret-value [fieldKey]="field().key" [valueId]="id" [name]="secret.name" [hasStoredValue]="secret.hasStoredValue" />
                } @else {
                  <span class="muted">No value stored in VITALS.</span>
                }
              </dd>
            </div>
          </dl>
        </div>
        @if (secret.expiresOn) {
          <span class="cs__tag"><app-expiry-tag [expiresOn]="secret.expiresOn" /></span>
        }
      </article>
    }
  `,
  styles: `:host { display: block; }`,
})
export class SecretDisplay {
  private readonly now = inject(CLOCK);

  /** One secret, or a list's secrets. */
  readonly value = input<unknown>();

  /** The record's field the secrets live in: its key addresses their stored values. */
  readonly field = input.required<FieldShape>();

  protected readonly cards = computed<SecretCard[]>(() =>
    (Array.isArray(this.value()) ? asArray(this.value()) : [this.value()])
      .filter((item) => member(item, 'name') !== null)
      .map((item) => {
        const expiresOn = member(item, 'expiresOn');
        return {
          id: member(item, 'id'),
          name: member(item, 'name')!,
          usedBy: member(item, 'usedBy'),
          location: member(item, 'location'),
          owner: member(item, 'owner'),
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          hasStoredValue: asRecord(item)?.['hasStoredValue'] === true,
        };
      }),
  );
}
```

Create `client/src/app/fields/types/list.ts`:

```ts
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldShape, entryOf } from '../field-type';
import { FieldValue } from '../field-value';
import { asArray, asRecord, settingsOf, text } from '../values';

/** The shape of a list's items: its item type and item settings, under the list's own key and label. */
export function itemShape(list: FieldShape): FieldShape {
  const settings = settingsOf(list);
  return { key: list.key, label: list.label, type: text(settings['itemType']) ?? 'unknown', settings: asRecord(settings['itemSettings']) };
}

/**
 * A list. Items whose type brings its own table or plates (servers, contacts, certificates, secrets) are shown that way,
 * all together; any other item type is a plain list of values, each shown by its type.
 */
@Component({
  selector: 'app-list-display',
  imports: [FieldValue, NgComponentOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (block()) {
      <ng-container *ngComponentOutlet="itemEntry().display; inputs: { value: items(), field: item() }" />
    } @else {
      <ul class="vlist">
        @for (value of items(); track $index) {
          <li><app-field-value [field]="item()" [value]="value" /></li>
        }
      </ul>
    }
  `,
})
export class ListDisplay {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly item = computed(() => itemShape(this.field()));
  protected readonly itemEntry = computed(() => entryOf(this.registry, this.item().type));
  protected readonly block = computed(() => this.itemEntry().layout(this.item()) === 'block');
  protected readonly items = computed(() => asArray(this.value()).filter((value) => !this.itemEntry().isEmpty(value, this.item())));
}
```

Create `client/src/app/fields/types/table.ts`:

```ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FIELD_TYPE_REGISTRY, type FieldShape, entryOf } from '../field-type';
import { FieldValue } from '../field-value';
import { asArray, asRecord, settingsOf, text } from '../values';

/** A table's columns, from its settings: each a field shape for its cells. */
export function columnsOf(table: FieldShape): FieldShape[] {
  return asArray(settingsOf(table)['columns'])
    .map((column) => asRecord(column))
    .filter((column) => column !== null && text(column['key']) !== null)
    .map((column) => ({
      key: text(column!['key'])!,
      label: text(column!['label']) ?? text(column!['key'])!,
      type: text(column!['type']) ?? 'unknown',
      settings: asRecord(column!['settings']),
    }));
}

/** A table: its columns from the field's settings, each cell shown by its column's type. */
@Component({
  selector: 'app-table-display',
  imports: [FieldValue],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead>
          <tr>
            @for (column of columns(); track column.key) {
              <th scope="col">{{ column.label }}</th>
            }
          </tr>
        </thead>
        <tbody>
          @for (row of rows(); track $index) {
            <tr>
              @for (column of columns(); track column.key) {
                <td [attr.data-label]="column.label">
                  @if (empty(column, row[column.key])) {
                    <span class="muted">—</span>
                  } @else {
                    <app-field-value [field]="column" [value]="row[column.key]" />
                  }
                </td>
              }
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class TableDisplay {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly columns = computed(() => columnsOf(this.field()));
  protected readonly rows = computed(() =>
    asArray(this.value())
      .map((row) => asRecord(row))
      .filter((row): row is Readonly<Record<string, unknown>> => row !== null),
  );

  protected empty(column: FieldShape, value: unknown): boolean {
    return entryOf(this.registry, column.type).isEmpty(value, column);
  }
}
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CheckboxDisplay } from './types/checkbox';
import { DateDisplay } from './types/date';
import { ExternalReferenceDisplay } from './types/external-reference';
import { HostNameDisplay } from './types/host-name';
import { IpAddressDisplay } from './types/ip-address';
import { NumberDisplay } from './types/number';
import { RecordLinkDisplay } from './types/record-link';
import { RichTextDisplay } from './types/rich-text';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
```

with:

```ts
import { FIELD_TYPE_REGISTRY, type FieldLayout, type FieldShape, type FieldTypeEntry, type FieldTypes, UNKNOWN_FIELD_TYPE, entryOf } from './field-type';
import { AttachmentDisplay } from './types/attachment';
import { CertificateDisplay } from './types/certificate';
import { CheckboxDisplay } from './types/checkbox';
import { ContactDisplay } from './types/contact';
import { DateDisplay } from './types/date';
import { ExternalReferenceDisplay } from './types/external-reference';
import { HostNameDisplay } from './types/host-name';
import { IpAddressDisplay } from './types/ip-address';
import { ListDisplay, itemShape } from './types/list';
import { NumberDisplay } from './types/number';
import { RecordLinkDisplay } from './types/record-link';
import { RichTextDisplay } from './types/rich-text';
import { SecretDisplay } from './types/secret';
import { ServerDisplay } from './types/server';
import { TableDisplay } from './types/table';
import { TextDisplay } from './types/text';
import { UrlDisplay } from './types/url';
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
const inline = (): FieldLayout => 'inline';
const wide = (): FieldLayout => 'wide';

/**
```

with:

```ts
const inline = (): FieldLayout => 'inline';
const wide = (): FieldLayout => 'wide';
const block = (): FieldLayout => 'block';

/**
```

In `client/src/app/fields/field-types.ts`, replace:

```ts
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
  attachment: { display: AttachmentDisplay, isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0, layout: wide },
};

```

with:

```ts
  recordLink: { display: RecordLinkDisplay, isEmpty: (value) => member(value, 'recordId') === null, layout: inline },
  attachment: { display: AttachmentDisplay, isEmpty: (value) => asArray(asRecord(value)?.['attachmentIds']).length === 0, layout: wide },
  contact: { display: ContactDisplay, isEmpty: (value) => member(value, 'name') === null, layout: block },
  server: { display: ServerDisplay, isEmpty: (value) => member(value, 'host') === null, layout: block },
  certificate: { display: CertificateDisplay, isEmpty: (value) => member(value, 'subject') === null, layout: block },
  secret: { display: SecretDisplay, isEmpty: (value) => member(value, 'name') === null, layout: block },
  list: {
    display: ListDisplay,
    isEmpty: (value) => asArray(value).length === 0,
    layout: (field) => (fieldType(itemShape(field).type).layout(itemShape(field)) === 'block' ? 'block' : 'wide'),
  },
  table: { display: TableDisplay, isEmpty: (value) => asArray(value).length === 0, layout: block },
};

```

- [ ] **Step 4: Run the tests**

```bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
```

Expected:

```text
      Tests  230 passed (230)
All files pass linting.
```

- [ ] **Step 5: Commit**

```bash
git add client/src/app/fields/field-types.spec.ts \
  client/src/app/fields/field-types.ts \
  client/src/app/fields/secret-value.ts \
  client/src/app/fields/types/certificate.ts \
  client/src/app/fields/types/composite-types.spec.ts \
  client/src/app/fields/types/contact.ts \
  client/src/app/fields/types/list.ts \
  client/src/app/fields/types/secret.ts \
  client/src/app/fields/types/server.ts \
  client/src/app/fields/types/table.ts
git commit -m "feat(client): contacts, servers, certificates, secrets, lists and tables; all 17 field types have a display

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
```

---
## Plan 2a-1 exit criteria (the "API" and "shared pieces and field displays" checkpoints of spec 2 §9)

Run:

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\("
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|WARNING")
```

Expected:

```text
    0 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   429, Skipped:     0, Total:   429
Passed!  - Failed:     0, Passed:   582, Skipped:     0, Total:   582
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
      Tests  230 passed (230)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
```

- `dotnet build` reports 0 warnings; Core 429, Data 582 and Api 662 tests pass. The client has 230 tests passing, lint is clean, the generated types match the API and the production build's `index.html` has no inline script.
- The API answers `GET systems?q=`, carries `aliases`, `expiringSoon` and `soonestExpiry` on each list item, and answers `GET knowledge-entries`, all documented in `/openapi/v1.json`.
- The theme switch works and is saved; every one of the 17 field types has a display; unknown types show their JSON.
- Nothing is visible yet beyond the theme switch: the screens come with plan 2a-2. Continue there on the same branch; the pull request covers both plans.

## Next: plan 2a-2

`docs/superpowers/plans/2026-10-05-sub-project-2a2-reading-screens.md` builds the Systems list, the system and component pages with the on-call panel, revealing a secret value, Mark reviewed, the Knowledge list, and the Playwright and axe tests, on this branch.

## Status at merge (recorded after execution)

- **Final counts:** Core 429, Data 588, Api 666, with 0 warnings. The client has 258 tests, lint is clean, `check:api` is up to date, and the build's `index.html` check passes.
- **Execution:** Tasks 1–10 were run as written, with no divergences. Commit trailers name the model that wrote each commit.
- **Changes after the code and security reviews** (nothing was Critical):
  - **Knowledge filter:** it accepts only ASCII digits (`[0-9]`, `long.TryParse`). Full-width or Arabic-Indic digits used to give a 500.
  - **Preferences:** saves run one at a time, so a late response can no longer revert the theme.
  - **Rich text:** the second layer keeps only the server sanitizer's tags, plus `href` on `a` and `src`/`alt` on `img`.
  - **`mailto:` links:** they keep only the address, checked by one shared helper (`mailtoHref` in `fields/links.ts`).
  - **Aliases:** at most 50 per record, and duplicates are found with a case-insensitive set.
  - **Record names:** the cache is cleared on sign-out, and only GUIDs are looked up.
  - **Antiforgery retry:** concurrent refused requests share one token refresh.
  - **Error states:** link targets that fail to load say so; failed lookup lists can be reloaded (`LookupsService.failed()` / `reload()`).
  - **Empty rules:** they match the server, except that a malformed legacy date is shown on purpose.
  - **Small fixes:**
    - an expiry dated today says "today";
    - attachments without a record context say so;
    - images with a caption get `alt=""`;
    - certificate and secret plates get accessible names;
    - server tables get one `tbody` per environment;
    - the pager keeps focus on Previous/Next;
    - copy buttons need a label, so a copied value never reaches a toast.
  - **One registry path:** `fieldType`, `isEmptyValue` and the new `layoutOf` read the `FIELD_TYPE_REGISTRY` token. They need an injection context or an explicit registry.

## Notes for plan 2a-2 (from the 2a-1 reviews)

Plan 2a-2 was written and verified against 2a-1 as first planned. The review fixes above changed a few signatures, so when executing 2a-2, adapt its code to them and report each adaptation as a divergence:

- **Field helpers:** `fieldType(type, types?)`, `isEmptyValue(field, value, types?)` and `layoutOf(field, types?)` need an injection context, or the registry passed in. `FieldTypeEntry.layout` now takes `(field, types)`.
- **Copy buttons:** `CopyButton` needs a `label`.
- **Lookups:** the record page should call `LookupsService.reload()` when `failed()` is true. A "Try again" on the page is enough.
- **Paging:** screens must keep `page` within range when `total` shrinks, because the pager doesn't.
- **`RecordContext`** must be provided wherever attachment or rich-text fields render.

**For 2b (editors):**
- `FieldValue` uses `NgComponentOutlet`, which can't bind outputs. Mount editors with `ViewContainerRef.createComponent(type, { bindings: [...] })` or pass a form-field object as an input.
- Load editors lazily (`editor: () => import(...)`), so Tiptap stays out of the main bundle.
