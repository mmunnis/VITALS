# VITALS sub-project 4b: search, the screens. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 4b (spec 4 section 3 "4b", sections 4 to 6): the screens on the search 4a built. The top bar gets its search box: "/" or Ctrl K (⌘ K) focuses it from anywhere except while typing in a field; after 2 characters and a short pause a dropdown shows up to three systems and components, knowledge entries, hosts and attachments, grouped, each with a plate that says what it is, the match marked and why it matched; the arrow keys move through them, Enter opens the one selected, and Enter with nothing selected or the last row ("See all 22 results for “harb”") opens the Search page; on a phone the box opens as a full-screen sheet. The Search page (`/search`) has the query box, the line that says how the search was read, filters with counts on the left (kind, system type, class, template, owner, environment, archived) and the applied ones as chips, the results with their source, snippet and reason stamp (solid as typed, dashed for a close spelling, a dark "Exact" key first), pages with the size saved per user (`pageSizes.search`), and the query, filters and page in the URL; with no query it says what search understands, with no results what to try (removing a filter, with how many results each brings back; archived records; spelling), and while the index is rebuilt that results may be incomplete. The rail's Search item stops being a placeholder. Snippets are never put into the page as HTML. Three small API additions give the screens what the samples show.

**Architecture:**
- **API (Task 1):** a hit's record gains its system's type, its owner and its template (id and name); a hit gains `context` (a record's short description or an entry's first text, for a hit on its name or title); `GET search/quick` gains `total` and each group's total. Client types regenerated.
- **Client, `client/src/app/search/` (new):** `search-text.ts` (the API's query parser in TypeScript; snippets read as runs of text and marks, never HTML; close spellings told from typed words), `search-state.ts` (a search in the URL and in `GET search`'s parameters), `search-hits.ts` (a hit as the screens show it: tag, title, place, text, reason, link, what a screen reader hears), `search.service.ts` (quick results; a search's total), `quick-search.ts` (the top bar's combobox), `search-page.ts` and `.html` (the page, reading `GET search` with `httpResource`), `testing.ts` (hits for the tests).
- **Client, elsewhere:** the shell's top bar holds the box (`@defer (on immediate)`, so the first screen's bundle stays inside its 550 kB budget); `/search` routes to the page; `pageSizes.search`; the pager can leave out rows per page and the focus; `styles/search.css` (the samples' own block) and two size tokens.
- **No migration; no new package.**

**Tech Stack:** .NET 10, xUnit, Angular 22 (signals, `httpResource`, `@defer`), Vitest, Playwright with axe, as before.

**Spec:** spec 4 (`docs/superpowers/specs/2026-10-07-vitals-search-design.md`) section 3 "4b", sections 4, 5 and 6. **Samples (approved by Michael on 2026-10-07):** `docs/design-samples/sub-project-4/quick-results.html` and `search-page.html`; Direction A's Search screen and top bar search box in `docs/design-samples/direction-a-nameplate.html`. **Earlier plans:** `docs/superpowers/plans/2026-10-07-sub-project-4a-1-text-feed-index.md` and `...-4a-2-query-and-api.md` ("Next: 4b").

**Out of scope here:** sorting other than best match (the samples have none; Michael's question in 4a-2 "Next"); field prefixes, saved searches, analytics, OCR, per-record permissions (spec 4 section 7); a "Search instead for" suggestion (the API offers none; Decision 67).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Search page (`/search`) as in the approved sample: the query box; filters on the left (type, class, template, owner, environment, kind, archived) with counts; results showing source, snippet and why each ranked (spec 4 section 3 "4b"; search-page.html) | Tasks 3 and 5, Decisions 68 and 69 |
| Paged, with the page size saved per user (`pageSizes.search`) (spec 4 section 3) | Task 5, Decision 69 |
| The query and filters kept in the URL, so a search can be shared and bookmarked (spec 4 section 3) | Tasks 2 and 5, Decision 68 |
| Empty, no-results and "Search is being rebuilt; results may be incomplete" states (spec 4 sections 3 and 5) | Task 5, Decisions 69 and 70 |
| Snippet markup safe: highlighted segments rendered without innerHTML of server text (the brief; spec 4 section 5) | Tasks 2, 4 and 5, Decision 66 |
| The "Search instead for" suggestion if the API offers one (the brief) | It doesn't; close spellings are said, with "Search for exactly", Decision 67 |
| The top bar's box: "/" or Ctrl K focuses it from anywhere except while typing in a field; a dropdown after 2 characters with a short delay, grouped (systems and components, knowledge entries, hosts, attachments); arrows and Enter; Enter with nothing selected or "See all results" opens the Search page; the record picker's combobox and listbox pattern (spec 4 section 3 "4b"; quick-results.html) | Task 4, Decision 71 |
| The quick results should wait for typing to pause and drop answers to older queries (4a-2 "Next: 4b": searches' own rate limit) | Task 4, Decision 71 |
| The mobile layout as in the sample (a full-screen sheet with Cancel; the top bar's box on a row of its own; filters folded into a panel) | Tasks 4 and 5, Decisions 69 and 71 |
| The rail's Search item stops being a placeholder (spec 4 section 3) | Task 5 |
| `strength` drives the sample's meter, `reason` its words; `rebuilding` the notice (4a-2 "Next: 4b") | Tasks 3 and 5 |
| What the samples show that the 4a API didn't give: where a record sits (type, owner, template), a name hit's context, quick results' totals ("of 5", "See all 27 results") | Task 1, Decision 65 |
| Client: `search/` holds the page, the dropdown and a `SearchService`, with `httpResource` for reads; the box lives in the shell (spec 4 section 4) | Tasks 4 and 5 |
| Client tests: the page, its states, the URL, the dropdown and keyboard, "/" and Ctrl K (spec 4 section 6) | Tasks 2 to 5 |
| Playwright: Harbor HR by alias, a typo, a host name, a KB number, attachment text; filters; the dropdown by keyboard; axe in light and dark; screenshots (spec 4 section 3; the brief) | Task 6 |
| An independent review of the plan and code, with a security lens on snippet rendering, URL-carried queries and keyboard shortcuts (the brief) | Done while the plan was written; its findings are folded in (Decision 74) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 4b exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 4a-2's (58 to 64). Task 7 records Decisions 65 to 74 in `docs/design-log.md`.

65. **The API gives the screens what the samples show** (Task 1). A hit's record gains `type` (its system's type as the lookup labels it, "Vended"), `owner`, `templateId` and `template` (the name); a hit gains `context`, a system's or component's short description or a knowledge entry's first text (symptoms, cause or solution), white space collapsed and cut at a word before 180 characters with "…", null for fields and attachments; `GET search/quick` gains `total` (the records group's kind counts summed: the kind filter is left out of its own counts, so this is every active hit, as `GET search` counts them) and `recordsTotal`, `knowledgeTotal` and `attachmentsTotal`. Nothing else in the API changes; the client's types are regenerated. *Why:* the samples' "Vended system › Class A › Dana Whitfield", "Interface component", the template plates ("IFC"), a name hit's description rather than its name twice, "3 of 5" and "See all 27 results", in one request a keystroke rather than two.
66. **Snippets are never HTML in the page.** `snippetRuns` reads the API's snippet as runs: only the exact tags `<mark>` and `</mark>` and the five escapes the API writes (`&amp; &lt; &gt; &quot; &#39;`) mean anything; any other `<`, a stray closing tag or a nested opening tag stays text. Every template shows each run as interpolated text inside `<mark>` or not; there is no `innerHTML`, `[innerHTML]` or `bypassSecurityTrust…` in search. Titles, places, contexts and labels are plain text the client marks itself. *Why:* the brief; spec 4 section 5 escapes on the server, and the client is a second wall.
67. **Close spellings are told on the client, and there is no "Search instead for".** A mark is as typed when a word in it (folded as the index folds words: lower case, accents off, runs of letters and digits) starts with a word of the query; a one-word typed mark is cut to that start ("Harb" of "Harbor"); marks a separator splits are joined when the query has them together ("hrsql-p01", a quoted phrase). A hit whose marks are all close spellings gets the dashed stamp and dashed marks; when every hit on the page is one, the line under the box says "No exact match for harbr. Showing close spellings: harbor." with "Search for exactly “harbr”" (the words quoted), and the foot says "Close spellings shown with a dashed line". The API offers no suggestion, so none is made up. The line also says an exact term ("kb31 is a knowledge entry number, so KB-0031 comes first."), phrases and exclusions ("Showing results for the phrase session expired, leaving out sftp."), archived records included, and words past the sixteenth left out. *Why:* the samples' stamp, marks and line without another API field; the brief ("if the API offers one").
68. **The URL is the search.** `/search?q=…&kind=…&type=…&class=…&template=…&owner=…&environment=…&archived=true&page=2`: the API's own names and values (`kind=knowledgeEntry`, template ids), only what is set. What a URL says is only ever text: the query cut to 200 characters (never inside an emoji), each filter to 50 distinct values of at most 200 characters, a page that isn't a whole number from 1 is page 1; the API checks the rest. Every change is a navigation, so Back goes back through them; a new query keeps the filters and goes to page 1, as does a filter; Clear, the empty page's examples and "Search for exactly" start afresh; an edit in the box survives a filter change; a page past the end (an old bookmark) or past the first 1,000 results is replaced by the last page there is. The browser's title starts with the query ("payroll · Search · VITALS", the title strategy's `titleQuery`), so the query is in the browser's history, as the address already is. *Why:* spec 4 section 3 ("shared and bookmarked").
69. **The Search page, as the sample.** The query box (Enter searches; a shorter placeholder on a phone) with the line that says how the search was read, "N results" and "Show" (rows per page: 10, 25, 50 or 100, saved as `pageSizes.search`, 25 unless set). Filters on the left, folded into a panel under 900 px with "Show results": kinds, system types and environments as check boxes with counts (grey at 0), classes as plates (a plate at 0 that isn't chosen is disabled), templates and owners as selects ("Any template", then "Vended System (3)"), and Include archived as a switch ("1 more result", from the archived count; "Archived records are shown, hatched"); the applied filters are chips that remove themselves (the focus goes to the next chip, or the box), with Clear all. Each result: its tag (a field's by its type: Server, Host name, IP address, URL, Contact, Secret, Certificate, Link, Reference, else Field), the KB number or the page, sheet or slide, "Archived" hatched; its title linked to its record's page (Decision 72), host names and file names monospaced; where it sits; its text (the snippet, "Also known as" before an alias, the context for a name or title, what a file is for a file name); "Also on pages 5 and 8" for other pages of the same file on this page of results; the meter (`strength`), the reason stamp and "Listed first" for an exact match. The foot says how the results are ordered and has the pager (no rows per page there; after a page change the focus goes to the results). The pages stop where the API does: the first 1,000 results, and only whole pages of them (33 pages of 30), with "Showing the first 1,000 of 1,234. Narrow the search to see the rest." The results, their marks and the line under the box are always those of the search they answer while the next loads. While the server's index is rebuilt, the notice "Search is being rebuilt; results may be incomplete" with Search again. Left out of the samples, as the API doesn't give them: the time a search took, a sort other than best match, file sizes, "Both terms" and "2 of 3 terms", dates on quick results' entries. *Why:* spec 4 section 3; search-page.html.
70. **No search, no results.** With no query the page is the legend of what search understands, with searches to try (the sample data's words, as the sample). With no results: "Nothing matches “…”" (with "with these filters") and what to try: removing a filter, each applied filter with how many results there are without it (only the ones that bring some back), or else clearing them all, with how many results there are without any (one-hit searches, at most 9, only in this state; a count that fails is unknown, never 0, and says so); fewer words, for a query of three or more (a hit needs half of them; with one or two, one is enough, so fewer can't find more), the first three each a search; including archived records ("1 archived record matches", Show archived results, which moves the focus to the results); the spelling. *Why:* the samples' "No results", "Filtered to nothing" and "Only archived".
71. **The top bar's box** (`QuickSearch`, in the shell). A combobox and grouped listbox like the record picker's. After 2 characters and 120 ms it asks `GET search/quick`; typing again drops the answer on its way, and nothing of the last one can be chosen (by keyboard or mouse) until the new one comes. Groups: systems and components, knowledge entries, hosts (by the start of their name), attachments, each with its count and "of N" when there are more; a group with an exact match comes first. Each row has its plate (class letter, template code, KB number, file type, server), the match marked, where it is and its stamp ("Page 3" for a file's page); a screen reader hears what it is, where, why and, for text inside a body or file, that text; a host row starts with the host. The last row is always the Search page: "See all 22 results for “harb”", or "Search again, including archived records" when nothing matched. Arrows move (the last row included), Enter opens the row selected or the Search page, Escape closes the list then clears the box then leaves it, Tab closes; none of them while an input method composes. "/" and Ctrl K (⌘ K; by the key's place too, for other layouts) focus it from anywhere except while typing in a text field, a select or rich text, while composing, or with a dialog open; Ctrl Shift K and Alt / are left alone; where the box isn't shown (a phone's Search page) they go to that page's box. Under 700 px it opens as a full-screen sheet with Cancel and tips under 2 characters, the page behind not scrolling; under 520 px it has a row of its own, and on the Search page it is left out. Failures say why (a 429's own words) with Try again. The shell loads it with `@defer (on immediate)`, drawn inert until then, so the initial bundle stays inside its 550 kB warning budget (546 kB). *Why:* spec 4 sections 3 and 4; quick-results.html; searches' own rate limit (4a-2 "Next").
72. **Where a hit opens.** Its record's page (`/systems/{id}` or `/components/{id}`); a knowledge entry at its anchor (`#kb-0031`), an attachment at the record's attachments (`#sec-panel-attachments`); a field at the top of its record, which has no anchor for one field yet. *Why:* the hit carries the field's key and section title, not the section's anchor.
73. **The samples' words for two reasons.** The API's "Short description" and "Tags" read "In short description" and "In tags"; every other reason as the API gives it. *Why:* the samples.
74. **An independent review** read the plan and its code while they were written, with a security lens on snippet rendering, URL-carried queries and the keyboard shortcuts. It found the snippet path, navigation and URL handling sound. Found and fixed: a stale quick answer could be shown and opened while a newer search waited; Enter and the arrows acted during IME composition; a page past the end was empty and page sizes that don't divide 1,000 offered a page the API refuses; host rows didn't say their host to a screen reader; a failed count read as "no results without it"; the line under the box and the marks described the last answer under a new query; the focus was lost after a suggested filter's chip; a page past the first 1,000 results stayed in the address; a stale row could still be clicked; "Use fewer words" was offered where fewer can't find more; Ctrl K missed other keyboard layouts; a cut query could split an emoji; the exact group wasn't first; "Use fewer words", "Without any", the title and the phone's placeholder were missing; the quick totals' test now compares with the API's own count; the e2e file test uses a word of its own, letters only. Accepted (recorded in the design log): the phone's sheet isn't a modal dialog; pages of a file fold within a page of results only; the quick results' "nothing matches" sits outside the listbox; host rows lack environment, address and alias target.

## Conventions for every task

- Start after sub-project 4a's pull request has merged: on a new branch from `main`: `git fetch origin && git switch -c feature/4b-search-screens origin/main`. This plan is its own pull request; "Status at merge" is filled in by the last commit.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"), after `npm ci` in `client/`. Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Task 1), the client's tests (Tasks 2 to 5) and Playwright (Task 6) do.
- A test that doesn't compile fails its run, so a task's "see them fail" step shows the first compile errors.
- The client's unit tests answer each request themselves (`HttpTestingController`); a page waiting for an answer isn't stable, so the Search page's tests let a navigation or an answer take effect with a timer and `TestBed.tick()` rather than `whenStable()`.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start** (where sub-project 4a ended): Search 99, Core 565, Data 707, Api 810, Export 191 tests; the client 665; Playwright 79. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Api/Contracts/SearchContracts.cs, Search/SearchLabels.cs,   a hit's record (type, owner, template), its context; quick totals
  Endpoints/SearchEndpoints.cs
src/Vitals.Search/Query/SearchRequest.cs, Index/SearchIndex.Quick.cs   quick results' totals
client/src/app/api/schema.d.ts (regenerated), api/types.ts             the search types
client/src/app/search/ (new)                                           text and snippets, URL state, hits, the service, the box, the page
client/src/app/shell/shell.ts                                          the box in the top bar (deferred); the Search page marked
client/src/app/app.routes.ts, title-strategy.ts                       /search; the query in the browser's title
client/src/app/preferences/preferences.service.ts                      pageSizes.search
client/src/app/shared/pager.ts, icon.ts                                without rows per page or focus; the paper clip
client/src/styles/search.css (new), tokens.css, styles.css            the samples' search block; two sizes
client/e2e/search.spec.ts (new), accessibility.spec.ts, screens.spec.ts
README.md, docs/design-log.md
tests/… and client/src/**/*.spec.ts                                     the tests of each task
```

---

### Task 1: What the screens show from the API

Decision 65. A hit's record says its system's type (as the lookup labels it), its owner and its template (id and name),
for the Search page's "Vended system › Class A › Dana Whitfield" and "Harbor HR › Interface component" and the quick
results' template code; a hit says its `context` (a record's short description, an entry's first text), shown when its
name or title matched instead of repeating it; and `GET search/quick` counts every hit (the kind counts summed, as `GET
search` would have them) and each group's, for "3 of 5" and "See all 27 results".

**Files:**
- Modify: `src/Vitals.Api/Contracts/SearchContracts.cs`, `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, `src/Vitals.Api/Search/SearchLabels.cs`, `src/Vitals.Search/Index/SearchIndex.Quick.cs`, `src/Vitals.Search/Query/SearchRequest.cs`
- Generated: `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, `tests/Vitals.Search.Tests/Query/QuickTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, replace:

~~~~csharp
        Assert.Equal(["q"], (await (await reader.Client.GetAsync($"/api/v1/search/quick?q={new string('a', 201)}")).ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task While_the_index_is_rebuilt_searches_say_so()
    {
~~~~

with:

~~~~csharp
        Assert.Equal(["q"], (await (await reader.Client.GetAsync($"/api/v1/search/quick?q={new string('a', 201)}")).ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task A_hit_says_where_its_record_sits_and_quick_results_count_their_groups()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var systemHit = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=hhr"))!["hits"]![0]!;
        var system = systemHit["record"]!;
        var entry = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=kb1"))!["hits"]![0]!;
        var field = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=hrapp01"))!["hits"]![0]!;
        var component = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=export&kind=component"))!["hits"]![0]!["record"]!;
        var search = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll"))!;
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=payroll"))!;

        Assert.Equal(("Vended", "Dana Whitfield", "Vended System"), (system["type"]!.GetValue<string>(), system["owner"]!.GetValue<string>(), system["template"]!.GetValue<string>()));
        Assert.Equal(("Vended", null, "Interface"), (component["type"]!.GetValue<string>(), component["owner"]?.GetValue<string>(), component["template"]!.GetValue<string>()));
        Assert.Equal(component["templateId"]!.GetValue<Guid>(), (await host.ReferenceDataAsync()).Component);
        Assert.Equal(
            ("Payroll and HR for county staff", "Restore the RIV-HR-SFTP rule.", null),
            (systemHit["context"]!.GetValue<string>(), entry["context"]!.GetValue<string>(), field["context"]?.GetValue<string>()));
        Assert.Equal(search["total"]!.GetValue<int>(), quick["total"]!.GetValue<int>());
        Assert.Equal((3, 1, 0), (quick["recordsTotal"]!.GetValue<int>(), quick["knowledgeTotal"]!.GetValue<int>(), quick["attachmentsTotal"]!.GetValue<int>()));
    }

    [Theory]
    [InlineData("  Payroll   and HR\n for staff ", "Payroll and HR for staff")]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void A_context_is_one_line(string? text, string? context) =>
        Assert.Equal(context, Vitals.Api.Contracts.SearchHitResponse.Shorten(text));

    [Fact]
    public void A_long_context_is_cut_at_a_word()
    {
        var context = Vitals.Api.Contracts.SearchHitResponse.Shorten(string.Join(' ', Enumerable.Repeat("payroll", 40)))!;

        Assert.EndsWith("payroll…", context, StringComparison.Ordinal);
        Assert.True(context.Length <= Vitals.Api.Contracts.SearchHitResponse.ContextLength);
    }

    [Fact]
    public async Task While_the_index_is_rebuilt_searches_say_so()
    {
~~~~

In `tests/Vitals.Search.Tests/Query/QuickTests.cs`, replace:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;
~~~~

with:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;
~~~~

In `tests/Vitals.Search.Tests/Query/QuickTests.cs`, replace:

~~~~csharp
        Assert.DoesNotContain(quick.Records, h => h.Document.Record.IsArchived);
    }

    [Fact]
    public void Each_group_shows_at_most_three()
    {
~~~~

with:

~~~~csharp
        Assert.DoesNotContain(quick.Records, h => h.Document.Record.IsArchived);
    }

    [Fact]
    public void Quick_results_count_every_hit_and_each_group()
    {
        var quick = _estate.Index.Quick("payroll");
        var search = _estate.Index.Search(new SearchRequest { Query = "payroll" });

        int Of(params SearchHitKind[] kinds) => _estate.Index.Search(new SearchRequest { Query = "payroll", Kinds = kinds }).Total;

        Assert.Equal(search.Total, quick.Total);
        Assert.Equal(
            (Of(SearchHitKind.System, SearchHitKind.Component), Of(SearchHitKind.KnowledgeEntry), Of(SearchHitKind.Attachment)),
            (quick.RecordsTotal, quick.KnowledgeTotal, quick.AttachmentsTotal));
        Assert.Equal((2, 1, 0), (quick.RecordsTotal, quick.KnowledgeTotal, quick.AttachmentsTotal));
        Assert.True(quick.Total > quick.RecordsTotal + quick.KnowledgeTotal);
        Assert.Equal((0, 0, 0, 0), (QuickResults.Empty(false).Total, QuickResults.Empty(false).RecordsTotal, QuickResults.Empty(false).KnowledgeTotal, QuickResults.Empty(false).AttachmentsTotal));
    }

    [Fact]
    public void A_group_counts_past_the_three_it_shows()
    {
        using var index = Vitals.Search.Index.SearchIndex.InMemory();
        var systems = Enumerable.Range(1, 5).Select(i => Docs.System($"Payroll {i}")).ToList();
        index.Replace([.. systems.Select(s => s.SystemId)], systems.Select(s => Docs.Record(s)));
        index.Commit(new Vitals.Search.Index.IndexState(Vitals.Search.Index.ISearchIndex.FormatVersion, 0, 0, []));

        var quick = index.Quick("payroll");

        Assert.Equal((3, 5, 5), (quick.Records.Count, quick.RecordsTotal, quick.Total));
    }

    [Fact]
    public void Each_group_shows_at_most_three()
    {
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'SearchHitResponse' does not contain a definition for 'ContextLength' 
error CS0117: 'SearchHitResponse' does not contain a definition for 'Shorten' 
error CS1061: 'QuickResults' does not contain a definition for 'AttachmentsTotal' and no accessible extension method 'AttachmentsTotal' accepting a first argument of type 'QuickResults' could be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'QuickResults' does not contain a definition for 'KnowledgeTotal' and no accessible extension method 'KnowledgeTotal' accepting a first argument of type 'QuickResults' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The totals, the record's place and the context**

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp

/// <summary>
/// The record a hit belongs to (sub-project 4 spec 4a: "the record (id, name, kind, system, class)"), with its parent
/// component for a sub-component, and whether it is archived.
/// </summary>
/// <param name="ClassCode">A system's class, or a component's system's, in the lookup's spelling.</param>
public sealed record SearchRecordResponse(
    Guid Id,
    string Name,
~~~~

with:

~~~~csharp

/// <summary>
/// The record a hit belongs to (sub-project 4 spec 4a: "the record (id, name, kind, system, class)"), with its parent
/// component for a sub-component, what the Search page shows of where it sits (its system's type, its owner, its
/// template), and whether it is archived.
/// </summary>
/// <param name="ClassCode">A system's class, or a component's system's, in the lookup's spelling.</param>
/// <param name="Type">A system's type, or a component's system's, as the lookup labels it ("Vended").</param>
/// <param name="Owner">The record's own owner.</param>
/// <param name="TemplateId">The record's template, for its code on the key plate ("IFC").</param>
/// <param name="Template">The name of the record's template ("Interface").</param>
public sealed record SearchRecordResponse(
    Guid Id,
    string Name,
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? ClassCode,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type (an item's own type for a list), and the item.</summary>
~~~~

with:

~~~~csharp
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? ClassCode,
    string? Type,
    string? Owner,
    Guid TemplateId,
    string? Template,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type (an item's own type for a list), and the item.</summary>
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
/// </summary>
/// <param name="Snippet">HTML: the text is escaped, and only <c>&lt;mark&gt;</c> elements are added, around the matches.</param>
/// <param name="Reason">"Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3" and the like.</param>
public sealed record SearchHitResponse(
    string Id,
    SearchHitKind Kind,
~~~~

with:

~~~~csharp
/// </summary>
/// <param name="Snippet">HTML: the text is escaped, and only <c>&lt;mark&gt;</c> elements are added, around the matches.</param>
/// <param name="Reason">"Name", "Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page 3" and the like.</param>
/// <param name="Context">
/// Plain text that says what a system, component or knowledge entry is when the match is its name or title: a record's
/// short description, an entry's first text (symptoms, cause or solution), at most about 180 characters. Null for
/// fields and attachments.
/// </param>
public sealed record SearchHitResponse(
    string Id,
    SearchHitKind Kind,
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
    SearchAttachmentResponse? Attachment,
    string Snippet,
    string Reason,
    bool Exact,
    int Strength)
{
    public static SearchHitResponse From(SearchHit hit, SearchLabels labels)
    {
        var document = hit.Document;
~~~~

with:

~~~~csharp
    SearchAttachmentResponse? Attachment,
    string Snippet,
    string Reason,
    string? Context,
    bool Exact,
    int Strength)
{
    /// <summary>The longest context, in characters, before it is cut at a word and ends in "…".</summary>
    public const int ContextLength = 180;

    public static SearchHitResponse From(SearchHit hit, SearchLabels labels)
    {
        var document = hit.Document;
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
                record.ParentComponentId,
                record.ParentComponentName,
                labels.ClassCode(record.ClassCode),
                record.IsArchived),
            document.Field is { } field ? new SearchFieldResponse(field.Key, field.Label, field.Section, field.Type, field.ItemId) : null,
            document.Knowledge is { } entry ? new SearchKnowledgeResponse(entry.Id, entry.Number, entry.DisplayNumber) : null,
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName) : null,
            hit.Snippet,
            hit.Reason,
            hit.Exact,
            hit.Strength);
    }
}

/// <summary>A filter's value, how people read it, and how many hits have it.</summary>
~~~~

with:

~~~~csharp
                record.ParentComponentId,
                record.ParentComponentName,
                labels.ClassCode(record.ClassCode),
                labels.TypeLabel(record.TypeCode),
                record.OwnerName,
                record.TemplateId,
                labels.TemplateName(record.TemplateId),
                record.IsArchived),
            document.Field is { } field ? new SearchFieldResponse(field.Key, field.Label, field.Section, field.Type, field.ItemId) : null,
            document.Knowledge is { } entry ? new SearchKnowledgeResponse(entry.Id, entry.Number, entry.DisplayNumber) : null,
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName) : null,
            hit.Snippet,
            hit.Reason,
            Shorten(document.Kind switch
            {
                SearchHitKind.System or SearchHitKind.Component => document.Parts.FirstOrDefault(p => p is { Kind: SearchPartKind.Short, Reason: "Short description" })?.Text,
                SearchHitKind.KnowledgeEntry => document.Parts.FirstOrDefault(p => p.Kind == SearchPartKind.Long)?.Text,
                _ => null,
            }),
            hit.Exact,
            hit.Strength);
    }

    /// <summary>Text with its white space collapsed, cut at a word before <see cref="ContextLength"/> characters with "…".</summary>
    internal static string? Shorten(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (collapsed.Length <= ContextLength)
        {
            return collapsed.Length == 0 ? null : collapsed;
        }

        var cut = collapsed.LastIndexOf(' ', ContextLength - 1);
        return string.Concat(collapsed.AsSpan(0, cut > 0 ? cut : ContextLength - 1).TrimEnd(), "…");
    }
}

/// <summary>A filter's value, how people read it, and how many hits have it.</summary>
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
/// <summary>A host name or address that starts with the query, and the hit it is in.</summary>
public sealed record QuickHostResponse(string Host, SearchHitResponse Hit);

/// <summary><c>GET search/quick</c>: up to three of each group for the top bar's box.</summary>
public sealed record QuickSearchResponse(
    IReadOnlyList<SearchHitResponse> Records,
    IReadOnlyList<SearchHitResponse> Knowledge,
    IReadOnlyList<QuickHostResponse> Hosts,
    IReadOnlyList<SearchHitResponse> Attachments,
    bool Rebuilding);

/// <summary><c>POST search/rebuild</c>: the rebuild generation every server's index will be rebuilt to.</summary>
public sealed record SearchRebuildResponse(long Generation);
~~~~

with:

~~~~csharp
/// <summary>A host name or address that starts with the query, and the hit it is in.</summary>
public sealed record QuickHostResponse(string Host, SearchHitResponse Hit);

/// <summary>
/// <c>GET search/quick</c>: up to three of each group for the top bar's box, how many hits the query has in all (as
/// <c>GET search</c> would count them), and how many each group has.
/// </summary>
public sealed record QuickSearchResponse(
    IReadOnlyList<SearchHitResponse> Records,
    IReadOnlyList<SearchHitResponse> Knowledge,
    IReadOnlyList<QuickHostResponse> Hosts,
    IReadOnlyList<SearchHitResponse> Attachments,
    bool Rebuilding,
    int Total,
    int RecordsTotal,
    int KnowledgeTotal,
    int AttachmentsTotal);

/// <summary><c>POST search/rebuild</c>: the rebuild generation every server's index will be rebuilt to.</summary>
public sealed record SearchRebuildResponse(long Generation);
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
                        [.. quick.Knowledge.Select(h => SearchHitResponse.From(h, labels))],
                        [.. quick.Hosts.Select(h => new QuickHostResponse(h.Host, SearchHitResponse.From(h.Hit, labels)))],
                        [.. quick.Attachments.Select(h => SearchHitResponse.From(h, labels))],
                        quick.Rebuilding));
                })
            .WithMetadata(new SearchRateLimit())
            .Produces<QuickSearchResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("QuickSearch")
            .WithSummary("The top bar's quick results: up to 3 systems and components, knowledge entries, hosts (host names and addresses starting with a one-word q) and attachments; archived records are left out.");

        search.MapPost("/rebuild", async (SearchFeed feed, CancellationToken cancellationToken) =>
                TypedResults.Accepted((string?)null, new SearchRebuildResponse(await feed.RaiseGenerationAsync(cancellationToken))))
~~~~

with:

~~~~csharp
                        [.. quick.Knowledge.Select(h => SearchHitResponse.From(h, labels))],
                        [.. quick.Hosts.Select(h => new QuickHostResponse(h.Host, SearchHitResponse.From(h.Hit, labels)))],
                        [.. quick.Attachments.Select(h => SearchHitResponse.From(h, labels))],
                        quick.Rebuilding,
                        quick.Total,
                        quick.RecordsTotal,
                        quick.KnowledgeTotal,
                        quick.AttachmentsTotal));
                })
            .WithMetadata(new SearchRateLimit())
            .Produces<QuickSearchResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("QuickSearch")
            .WithSummary("The top bar's quick results: up to 3 systems and components, knowledge entries, hosts (host names and addresses starting with a one-word q) and attachments; archived records are left out. total is how many hits GET search has for q, and each group's total how many it has.");

        search.MapPost("/rebuild", async (SearchFeed feed, CancellationToken cancellationToken) =>
                TypedResults.Accepted((string?)null, new SearchRebuildResponse(await feed.RaiseGenerationAsync(cancellationToken))))
~~~~

In `src/Vitals.Api/Search/SearchLabels.cs`, replace:

~~~~csharp
    public string? ClassCode(string? code) =>
        code is null ? null : Find(LookupCategories.SystemClass, code)?.Code ?? code;

    public SearchCountsResponse Counts(SearchCounts counts) => new(
        [.. counts.Kinds.Select(c => new SearchCountResponse(c.Value, KindLabels[Enum.GetValues<SearchHitKind>().First(k => IndexFields.KindName(k) == c.Value)], c.Count))],
        Coded(LookupCategories.SystemType, counts.Types),
~~~~

with:

~~~~csharp
    public string? ClassCode(string? code) =>
        code is null ? null : Find(LookupCategories.SystemClass, code)?.Code ?? code;

    /// <summary>A system type's label ("vended" is "Vended"), or the code when the lookups don't have it.</summary>
    public string? TypeLabel(string? code) =>
        code is null ? null : Find(LookupCategories.SystemType, code)?.Label ?? code;

    /// <summary>A template's name, or null for one VITALS doesn't have.</summary>
    public string? TemplateName(Guid id) =>
        _templates.FirstOrDefault(t => t.Id == id).Name;

    public SearchCountsResponse Counts(SearchCounts counts) => new(
        [.. counts.Kinds.Select(c => new SearchCountResponse(c.Value, KindLabels[Enum.GetValues<SearchHitKind>().First(k => IndexFields.KindName(k) == c.Value)], c.Count))],
        Coded(LookupCategories.SystemType, counts.Types),
~~~~

In `src/Vitals.Search/Index/SearchIndex.Quick.cs`, replace:

~~~~csharp
    /// <summary>
    /// The quick results for the top bar's box: the best few systems and components, knowledge entries and attachments
    /// for the query, as a search finds them; and, for a one-word query, the field values with a host name or address
    /// starting with it (the whole name first), each with the host it matched.
    /// </summary>
    public QuickResults Quick(string? query)
    {
~~~~

with:

~~~~csharp
    /// <summary>
    /// The quick results for the top bar's box: the best few systems and components, knowledge entries and attachments
    /// for the query, as a search finds them; and, for a one-word query, the field values with a host name or address
    /// starting with it (the whole name first), each with the host it matched. It also counts every hit (each kind's
    /// count, which the kind filter leaves out of its own counting, summed) and each group's.
    /// </summary>
    public QuickResults Quick(string? query)
    {
~~~~

In `src/Vitals.Search/Index/SearchIndex.Quick.cs`, replace:

~~~~csharp
            {
                // Expanded once for the three groups.
                var expanded = searcher.Rewrite(built);
                IReadOnlyList<SearchHit> Group(params SearchHitKind[] kinds) =>
                    Search(searcher, expanded, exact, new SearchRequest { Kinds = kinds, PageSize = QuickPerGroup }).Hits;

                return new QuickResults(
                    Group(SearchHitKind.System, SearchHitKind.Component),
                    Group(SearchHitKind.KnowledgeEntry),
                    parsed is { Words.Count: 1, Phrases.Count: 0 } ? Hosts(searcher, parsed.Words[0].Trim().ToLowerInvariant()) : [],
                    Group(SearchHitKind.Attachment),
                    rebuilding);
            },
            QuickResults.Empty(rebuilding));
    }
~~~~

with:

~~~~csharp
            {
                // Expanded once for the three groups.
                var expanded = searcher.Rewrite(built);
                SearchResults Group(params SearchHitKind[] kinds) =>
                    Search(searcher, expanded, exact, new SearchRequest { Kinds = kinds, PageSize = QuickPerGroup });

                var records = Group(SearchHitKind.System, SearchHitKind.Component);
                var knowledge = Group(SearchHitKind.KnowledgeEntry);
                var attachments = Group(SearchHitKind.Attachment);
                return new QuickResults(
                    records.Hits,
                    knowledge.Hits,
                    parsed is { Words.Count: 1, Phrases.Count: 0 } ? Hosts(searcher, parsed.Words[0].Trim().ToLowerInvariant()) : [],
                    attachments.Hits,
                    rebuilding,
                    records.Counts.Kinds.Sum(c => c.Count),
                    records.Total,
                    knowledge.Total,
                    attachments.Total);
            },
            QuickResults.Empty(rebuilding));
    }
~~~~

In `src/Vitals.Search/Query/SearchRequest.cs`, replace:

~~~~csharp
/// <summary>
/// The top bar's quick results (sub-project 4 spec 4a, <c>GET search/quick</c>): at most a few of each group, archived
/// records left out: systems and components, knowledge entries, hosts (host names and addresses that start with a
/// one-word query), and attachments.
/// </summary>
public sealed record QuickResults(
    IReadOnlyList<SearchHit> Records,
    IReadOnlyList<SearchHit> Knowledge,
    IReadOnlyList<QuickHost> Hosts,
    IReadOnlyList<SearchHit> Attachments,
    bool Rebuilding)
{
    public static QuickResults Empty(bool rebuilding) => new([], [], [], [], rebuilding);
}
~~~~

with:

~~~~csharp
/// <summary>
/// The top bar's quick results (sub-project 4 spec 4a, <c>GET search/quick</c>): at most a few of each group, archived
/// records left out: systems and components, knowledge entries, hosts (host names and addresses that start with a
/// one-word query), and attachments. With them, how many hits the query has (what the Search page would show) and how
/// many each group has, for "See all 27 results" and "3 of 5".
/// </summary>
public sealed record QuickResults(
    IReadOnlyList<SearchHit> Records,
    IReadOnlyList<SearchHit> Knowledge,
    IReadOnlyList<QuickHost> Hosts,
    IReadOnlyList<SearchHit> Attachments,
    bool Rebuilding,
    int Total,
    int RecordsTotal,
    int KnowledgeTotal,
    int AttachmentsTotal)
{
    public static QuickResults Empty(bool rebuilding) => new([], [], [], [], rebuilding, 0, 0, 0, 0);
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
Passed!  - Failed:     0, Passed:   101, Skipped:     0, Total:   101
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   815, Skipped:     0, Total:   815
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
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/SearchContracts.cs src/Vitals.Api/Endpoints/SearchEndpoints.cs src/Vitals.Api/Search/SearchLabels.cs src/Vitals.Search/Index/SearchIndex.Quick.cs src/Vitals.Search/Query/SearchRequest.cs
git add tests/Vitals.Api.Tests/SearchEndpointsTests.cs tests/Vitals.Search.Tests/Query/QuickTests.cs
git commit -q -F - <<'EOF'
feat(api): what the search screens show: where a hit's record sits, a name hit's context, and quick results' totals; client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: Reading a query, the API's snippets and a search's URL

Decisions 66, 67 and 68. `parseQuery` is the API's parser in TypeScript (words, "phrases", -exclusions, the first 16).
`snippetRuns` reads a snippet as runs of text: only the exact tags `<mark>` and `</mark>` and the five escapes the API
writes mean anything, and the screens show each run as text, so nothing from the API can become markup. `markRuns`
tells a mark typed (a word that starts with a word of the query; it is cut to that start, "Harb" of "Harbor") from a
close spelling, and joins marks a separator splits when the query has them together ("hrsql-p01", a phrase).
`search-state.ts` reads a search from the URL within the API's limits and writes it back with only what is set.

**Files:**
- Create: `client/src/app/search/search-state.ts`, `client/src/app/search/search-text.ts`
- Modify: `client/src/app/api/types.ts`
- Test: `client/src/app/search/search-state.spec.ts`, `client/src/app/search/search-text.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/search/search-state.spec.ts`:

~~~~ts
import { convertToParamMap } from '@angular/router';
import { NO_FILTERS, appliedCount, lastPage, pagedTotal, queryParamsOf, replaced, requestParams, stateFrom, toggled } from './search-state';

describe('search state', () => {
  it('reads a search from the URL', () => {
    const state = stateFrom(convertToParamMap({ q: 'payroll', kind: ['knowledgeEntry', 'attachment'], class: 'A', archived: 'true', page: '2' }));

    expect(state).toEqual({
      q: 'payroll',
      filters: { kind: ['knowledgeEntry', 'attachment'], type: [], class: ['A'], template: [], owner: [], environment: [] },
      archived: true,
      page: 2,
    });
  });

  it('keeps what a URL says within the API’s limits, and only as text', () => {
    const state = stateFrom(
      convertToParamMap({
        q: 'x'.repeat(300),
        owner: ['  Dana  ', 'Dana', '', 'o'.repeat(201), ...Array.from({ length: 60 }, (_, i) => `owner ${i}`)],
        archived: 'yes',
        page: '-3',
      }),
    );

    expect(state.q).toHaveLength(200);
    expect(state.filters.owner).toHaveLength(50);
    expect(state.filters.owner[0]).toBe('Dana');
    expect(state.archived).toBe(false);
    expect(state.page).toBe(1);
    expect(stateFrom(convertToParamMap({ page: '2.5' })).page).toBe(1);
    // Never half of a character at the cut, which no URL can hold.
    const cut = stateFrom(convertToParamMap({ q: `${'x'.repeat(199)}😀` })).q;
    expect(cut).toBe('x'.repeat(199));
    expect(() => encodeURIComponent(cut)).not.toThrow();
  });

  it('writes only what is set into the URL', () => {
    expect(queryParamsOf({ q: ' payroll ', filters: NO_FILTERS, archived: false, page: 1 })).toEqual({ q: 'payroll' });
    expect(queryParamsOf({ q: 'payroll', filters: { ...NO_FILTERS, environment: ['Production'] }, archived: true, page: 3 })).toEqual({
      q: 'payroll',
      environment: ['Production'],
      archived: 'true',
      page: '3',
    });
  });

  it('asks the API for a page within the first 1,000 results', () => {
    const state = { q: 'payroll', filters: { ...NO_FILTERS, kind: ['field'] }, archived: false, page: 90 };

    expect(requestParams(state, 25)).toEqual({ q: 'payroll', kind: ['field'], page: '40', pageSize: '25' });
    expect(requestParams({ ...state, page: 2, archived: true }, 30)).toEqual({ q: 'payroll', kind: ['field'], archived: 'true', page: '2', pageSize: '30' });
    expect(lastPage(5_000, 25)).toBe(40);
    expect(lastPage(0, 25)).toBe(1);
    expect(lastPage(26, 25)).toBe(2);
    expect(lastPage(5_000, 30)).toBe(33);
    expect(pagedTotal(5_000, 30)).toBe(990);
    expect(pagedTotal(42, 30)).toBe(42);
  });

  it('adds, takes away and replaces filter values', () => {
    const one = toggled(NO_FILTERS, 'kind', 'field');
    const two = toggled(one, 'kind', 'system');

    expect(two.kind).toEqual(['field', 'system']);
    expect(toggled(two, 'kind', 'field').kind).toEqual(['system']);
    expect(replaced(two, 'owner', ['Dana']).owner).toEqual(['Dana']);
    expect(appliedCount(replaced(two, 'owner', ['Dana']))).toBe(3);
    expect(NO_FILTERS.kind).toEqual([]);
  });
});
~~~~

Create `client/src/app/search/search-text.spec.ts`:

~~~~ts
import { closeSpellings, fold, markRuns, markText, onlyClose, parseQuery, queryTokens, snippetRuns, tokens } from './search-text';

describe('search text', () => {
  describe('parseQuery', () => {
    it('takes a query apart as the API does: words, "phrases" and -exclusions', () => {
      expect(parseQuery('  payroll "session  expired" -sftp -"bank file" "unclosed quote')).toEqual({
        words: ['payroll'],
        phrases: ['session expired', 'unclosed quote'],
        excluded: ['sftp', 'bank file'],
      });
    });

    it('treats every other character as part of a word, and counts a repeated word once', () => {
      expect(parseQuery('host:hrsql* OR (a~) Payroll payroll - x-y')).toEqual({ words: ['host:hrsql*', 'OR', '(a~)', 'Payroll', 'x-y'], phrases: [], excluded: [] });
    });

    it('uses the first 16 words and phrases, as the API does', () => {
      const parsed = parseQuery(Array.from({ length: 20 }, (_, i) => `w${i}`).join(' '));

      expect(parsed.words).toHaveLength(16);
      expect(parsed.words.at(-1)).toBe('w15');
    });

    it('reads at most 200 characters', () => {
      expect(parseQuery('a'.repeat(250)).words[0]).toHaveLength(200);
    });
  });

  it('folds and splits words as the index reads them', () => {
    expect(fold('Café ÉCLAIR')).toBe('cafe eclair');
    expect(tokens('hrsql-p01.corp, Café!')).toEqual(['hrsql', 'p01', 'corp', 'cafe']);
    expect(queryTokens('Harb "Session expired" -sftp')).toEqual(['harb', 'session', 'expired']);
  });

  describe('snippetRuns', () => {
    it('reads the marks and the five escapes, and nothing else', () => {
      expect(snippetRuns('Tom &amp; Jerry &lt;b&gt; <mark>pay&#39;s</mark> &quot;x&quot; &copy;')).toEqual([
        { text: 'Tom & Jerry <b> ', mark: false },
        { text: "pay's", mark: true },
        { text: ' "x" &copy;', mark: false },
      ]);
    });

    it('keeps any other tag as text, so no snippet can become markup', () => {
      const runs = snippetRuns('<img src=x onerror=alert(1)><mark>a</mark></mark><mark><mark>b</mark><script>c</script>');

      expect(runs).toEqual([
        { text: '<img src=x onerror=alert(1)>', mark: false },
        { text: 'a', mark: true },
        { text: '</mark>', mark: false },
        { text: '<mark>b', mark: true },
        { text: '<script>c</script>', mark: false },
      ]);
    });
  });

  describe('markRuns', () => {
    it('cuts a mark to the start of the word that was typed', () => {
      expect(markRuns('from the ERP into <mark>Harbor</mark> HR', 'harb')).toEqual([
        { text: 'from the ERP into ', mark: false, close: false },
        { text: 'Harb', mark: true, close: false },
        { text: 'or', mark: false, close: false },
        { text: ' HR', mark: false, close: false },
      ]);
    });

    it('says a mark is a close spelling when no typed word starts it', () => {
      const runs = markRuns('<mark>Harbor</mark> HR', 'harbr');

      expect(runs).toEqual([
        { text: 'Harbor', mark: true, close: true },
        { text: ' HR', mark: false, close: false },
      ]);
      expect(onlyClose(runs)).toBe(true);
      expect(closeSpellings(runs)).toEqual(['harbor']);
    });

    it('joins the marks of a host name and of a phrase when the query has them together', () => {
      expect(markRuns('<mark>hrsql</mark>-<mark>p01</mark>.corp.riverton.example', 'hrsql-p01').slice(0, 2)).toEqual([
        { text: 'hrsql-p01', mark: true, close: false },
        { text: '.corp.riverton.example', mark: false, close: false },
      ]);
      expect(markRuns('“<mark>Session</mark> <mark>expired</mark>”', '"session expired"')[1]).toEqual({ text: 'Session expired', mark: true, close: false });
      expect(markRuns('<mark>hrsql</mark>-<mark>p01</mark>', 'hrsql p01')).toHaveLength(3);
    });
  });

  describe('markText', () => {
    it('marks the start of a typed word in a title, and the close spellings a snippet marked', () => {
      expect(markText('Harbor HR', 'harb')).toEqual([
        { text: 'Harb', mark: true, close: false },
        { text: 'or HR', mark: false, close: false },
      ]);
      expect(markText('Harbor HR', 'harbr', markRuns('<mark>Harbor</mark>', 'harbr'))).toEqual([
        { text: 'Harbor', mark: true, close: true },
        { text: ' HR', mark: false, close: false },
      ]);
      expect(markText('Nothing here', 'payroll')).toEqual([{ text: 'Nothing here', mark: false, close: false }]);
    });
  });

  it('says a hit with no marks, or one typed mark, is not only close spellings', () => {
    expect(onlyClose([{ text: 'a', mark: false, close: false }])).toBe(false);
    expect(onlyClose([...markRuns('<mark>Harbor</mark> <mark>payroll</mark>', 'harbr payroll')])).toBe(false);
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/search/search-state.spec.ts --include src/app/search/search-text.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS2307: Cannot find module './search-state' or its corresponding type declarations. 
TS2307: Cannot find module './search-text' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The text, the state and the types**

In `client/src/app/api/types.ts`, replace:

~~~~ts
/** One result of the record picker (`GET records/lookup`): a system or component, and what matched. */
export type RecordLookupItem = Schemas['RecordLookupItemResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
~~~~

with:

~~~~ts
/** One result of the record picker (`GET records/lookup`): a system or component, and what matched. */
export type RecordLookupItem = Schemas['RecordLookupItemResponse'];

/** Search (`GET search`, `GET search/quick`): a page of hits with the counts per filter value, and quick results. */
export type SearchResponse = Schemas['SearchResponse'];
export type SearchHit = Schemas['SearchHitResponse'];
export type SearchHitKind = Schemas['SearchHitKind'];
export type SearchCount = Schemas['SearchCountResponse'];
export type SearchCounts = Schemas['SearchCountsResponse'];
export type QuickSearchResponse = Schemas['QuickSearchResponse'];
export type QuickHost = Schemas['QuickHostResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
~~~~

Create `client/src/app/search/search-state.ts`:

~~~~ts
import type { ParamMap, Params } from '@angular/router';
import { MAX_QUERY } from './search-text';

/** The Search page's filters, by their names in the URL and the API (`GET search`). */
export const FILTER_KEYS = ['kind', 'type', 'class', 'template', 'owner', 'environment'] as const;
export type FilterKey = (typeof FILTER_KEYS)[number];
export type Filters = Readonly<Record<FilterKey, readonly string[]>>;

/** The most values one filter takes (the API's SearchEndpoints.MaxFilterValues), and the longest value. */
export const MAX_FILTER_VALUES = 50;
export const MAX_FILTER_LENGTH = 200;

/** The API pages through the first 1,000 results at most (SearchRequest.MaxResults), up to 100 a page. */
export const MAX_RESULTS = 1000;
export const MAX_PAGE_SIZE = 100;

/**
 * A search as the Search page's URL holds it (sub-project 4 spec 4b: "the query and filters kept in the URL, so a
 * search can be shared and bookmarked"): `/search?q=payroll&kind=knowledgeEntry&class=A&archived=true&page=2`.
 */
export interface SearchState {
  readonly q: string;
  readonly filters: Filters;
  readonly archived: boolean;
  readonly page: number;
}

export const NO_FILTERS: Filters = { kind: [], type: [], class: [], template: [], owner: [], environment: [] };

/**
 * Reads a search from the URL. Whatever the URL says is only ever text: the query is cut to 200 characters, each
 * filter to 50 distinct values of at most 200 characters (blanks dropped), and a page that isn't a whole number from 1
 * is page 1. The API checks the values themselves.
 */
export function stateFrom(params: ParamMap): SearchState {
  const filters = Object.fromEntries(
    FILTER_KEYS.map((key) => [
      key,
      [...new Set(params.getAll(key).map((value) => value.trim()).filter((value) => value.length > 0 && value.length <= MAX_FILTER_LENGTH))].slice(0, MAX_FILTER_VALUES),
    ]),
  ) as unknown as Filters;
  const page = Number(params.get('page'));
  return {
    // Cut at 200, but never between the two halves of a character (an emoji), which can't be put in a URL.
    q: (params.get('q') ?? '').slice(0, MAX_QUERY).replace(/[\uD800-\uDBFF]$/, ''),
    filters,
    archived: params.get('archived') === 'true',
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  };
}

/** The URL's query parameters for a search: only what is set, so a plain search reads `/search?q=payroll`. */
export function queryParamsOf(state: SearchState): Params {
  const params: Params = {};
  if (state.q.trim()) {
    params['q'] = state.q.trim();
  }

  for (const key of FILTER_KEYS) {
    if (state.filters[key].length > 0) {
      params[key] = [...state.filters[key]];
    }
  }

  if (state.archived) {
    params['archived'] = 'true';
  }

  if (state.page > 1) {
    params['page'] = String(state.page);
  }

  return params;
}

/** The last page the API serves at this page size: it pages through the first 1,000 results (33 pages of 30). */
export function lastPage(total: number, pageSize: number): number {
  return Math.max(1, Math.min(Math.ceil(Math.min(total, MAX_RESULTS) / pageSize), Math.floor(MAX_RESULTS / pageSize)));
}

/** How many results the pages reach: all of them, or as far as the last page the API serves. */
export function pagedTotal(total: number, pageSize: number): number {
  return Math.min(total, MAX_RESULTS, Math.floor(MAX_RESULTS / pageSize) * pageSize);
}

/** `GET search`'s parameters for a search and page size; a page past the first 1,000 results asks for the last one. */
export function requestParams(state: SearchState, pageSize: number): Record<string, string | string[]> {
  const params: Record<string, string | string[]> = { q: state.q.trim() };
  for (const key of FILTER_KEYS) {
    if (state.filters[key].length > 0) {
      params[key] = [...state.filters[key]];
    }
  }

  if (state.archived) {
    params['archived'] = 'true';
  }

  params['page'] = String(Math.min(state.page, Math.floor(MAX_RESULTS / pageSize)));
  params['pageSize'] = String(pageSize);
  return params;
}

/** How many filter values are applied. */
export function appliedCount(filters: Filters): number {
  return FILTER_KEYS.reduce((n, key) => n + filters[key].length, 0);
}

/** The filters with one value added or taken away. */
export function toggled(filters: Filters, key: FilterKey, value: string): Filters {
  const values = filters[key];
  return { ...filters, [key]: values.includes(value) ? values.filter((v) => v !== value) : [...values, value] };
}

/** The filters with one filter's values replaced (a select: one value, or none). */
export function replaced(filters: Filters, key: FilterKey, values: readonly string[]): Filters {
  return { ...filters, [key]: values };
}
~~~~

Create `client/src/app/search/search-text.ts`:

~~~~ts
/**
 * Reading a query and the API's snippets on the client (sub-project 4 spec 4b). A snippet is HTML the API built: its
 * text escaped, then each match wrapped in <mark>. It is never put into the page as HTML: `snippetRuns` reads it as
 * runs of text, marked or not, and the templates show each run as text, so nothing the API sends can become markup.
 */

/** The longest query the API takes (SearchQueryParser.MaxLength). */
export const MAX_QUERY = 200;

/** How many words and phrases the API uses; the rest are left out (SearchQueryParser.MaxTerms). */
export const MAX_TERMS = 16;

/** A query taken apart as the API takes it apart: plain words, "quoted phrases" and -excluded words or phrases. */
export interface ParsedQuery {
  readonly words: readonly string[];
  readonly phrases: readonly string[];
  readonly excluded: readonly string[];
}

/** A run of a snippet or title: its text, whether it is marked, and whether the mark is a close spelling. */
export interface Run {
  readonly text: string;
  readonly mark: boolean;
  readonly close: boolean;
}

/** The API's SearchQueryParser, in TypeScript: the same words, phrases and exclusions, the first 16 of them. */
export function parseQuery(query: string): ParsedQuery {
  const words: string[] = [];
  const phrases: string[] = [];
  const excluded: string[] = [];
  const seen = new Set<string>();
  const q = query.slice(0, MAX_QUERY);
  let i = 0;
  while (i < q.length) {
    if (/\s/.test(q[i]!)) {
      i++;
      continue;
    }

    const negated = q[i] === '-' && i + 1 < q.length && !/\s/.test(q[i + 1]!);
    if (negated) {
      i++;
    }

    let term: string;
    let quoted: boolean;
    if (q[i] === '"') {
      const end = q.indexOf('"', i + 1);
      term = end < 0 ? q.slice(i + 1) : q.slice(i + 1, end);
      i = end < 0 ? q.length : end + 1;
      quoted = true;
    } else {
      const start = i;
      while (i < q.length && !/\s/.test(q[i]!) && q[i] !== '"') {
        i++;
      }

      term = q.slice(start, i);
      quoted = false;
    }

    term = term.trim().replace(/\s+/g, ' ');
    const key = (negated ? '-' : quoted ? '"' : '') + term.toLowerCase();
    if (term.length === 0 || (!quoted && term === '-') || seen.has(key)) {
      continue;
    }

    seen.add(key);
    if (words.length + phrases.length + excluded.length >= MAX_TERMS) {
      continue;
    }

    (negated ? excluded : quoted ? phrases : words).push(term);
  }

  return { words, phrases, excluded };
}

/** Lower case with accents taken off, as the index reads words ("Café" is "cafe"). */
export function fold(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
}

/** The words of a text as the index reads them: runs of letters and digits, folded. */
export function tokens(text: string): string[] {
  return fold(text).match(/[\p{L}\p{N}]+/gu) ?? [];
}

/** The words a query looks for (its words and phrases, not what it leaves out), folded. */
export function queryTokens(query: string): string[] {
  const parsed = parseQuery(query);
  return [...new Set([...parsed.words, ...parsed.phrases].flatMap(tokens))];
}

const ENTITIES: Readonly<Record<string, string>> = { '&amp;': '&', '&lt;': '<', '&gt;': '>', '&quot;': '"', '&#39;': "'" };

/** Escaped text read back: the five entities the API writes, and nothing else. */
function unescape(text: string): string {
  return text.replace(/&(?:amp|lt|gt|quot|#39);/g, (entity) => ENTITIES[entity]!);
}

/**
 * The API's snippet as runs of text. Only the exact tags `<mark>` and `</mark>` mean anything; any other `<` (which the
 * API never sends, since its text is escaped) stays text, as does a stray closing tag.
 */
export function snippetRuns(html: string): { text: string; mark: boolean }[] {
  const runs: { text: string; mark: boolean }[] = [];
  let inMark = false;
  let text = '';
  const flush = () => {
    if (text.length > 0) {
      runs.push({ text: unescape(text), mark: inMark });
    }

    text = '';
  };
  let i = 0;
  while (i < html.length) {
    if (html.startsWith('<mark>', i) && !inMark) {
      flush();
      inMark = true;
      i += 6;
    } else if (html.startsWith('</mark>', i) && inMark) {
      flush();
      inMark = false;
      i += 7;
    } else {
      text += html[i];
      i++;
    }
  }

  flush();
  return runs;
}

/** Whether a marked word is one the query asked for as typed (or the start of it) rather than a close spelling. */
function asTyped(word: string, wanted: readonly string[]): boolean {
  return wanted.some((w) => word.startsWith(w));
}

/**
 * The snippet's runs with each mark said to be as typed or a close spelling, as the samples draw them (a solid mark, or
 * a dashed underline). A mark of one word that starts with a word of the query is cut to that start ("Harb" of
 * "Harbor"); marks around a separator ("hrsql", "-", "p01"; a phrase's words) are joined when the query has them together.
 */
export function markRuns(html: string, query: string): Run[] {
  const wanted = queryTokens(query);
  const joined = joinSeparated(
    snippetRuns(html).map((run) => ({ ...run, close: false })),
    fold(query),
  );
  return joined.flatMap((run): Run[] => {
    if (!run.mark) {
      return [{ text: run.text, mark: false, close: false }];
    }

    const words = tokens(run.text);
    const typed = words.some((word) => asTyped(word, wanted));
    if (typed && words.length === 1) {
      const start = wanted.filter((w) => words[0]!.startsWith(w)).sort((a, b) => b.length - a.length)[0]!;
      if (start.length < run.text.length && fold(run.text.slice(0, start.length)) === start) {
        return [
          { text: run.text.slice(0, start.length), mark: true, close: false },
          { text: run.text.slice(start.length), mark: false, close: false },
        ];
      }
    }

    return [{ text: run.text, mark: true, close: !typed }];
  });
}

/** Marks in a plain text (a title) the words a snippet marked, and the starts of words the query typed. */
export function markText(text: string, query: string, marked: readonly Run[] = []): Run[] {
  const wanted = queryTokens(query);
  const closeWords = new Set(marked.filter((run) => run.mark && run.close).flatMap((run) => tokens(run.text)));
  const runs: Run[] = [];
  let at = 0;
  for (const match of text.matchAll(/[\p{L}\p{N}]+/gu)) {
    const word = fold(match[0]);
    const start = wanted.filter((w) => word.startsWith(w)).sort((a, b) => b.length - a.length)[0];
    const close = !start && closeWords.has(word);
    if (!start && !close) {
      continue;
    }

    const from = match.index;
    const length = start && fold(match[0].slice(0, start.length)) === start ? start.length : match[0].length;
    if (from > at) {
      runs.push({ text: text.slice(at, from), mark: false, close: false });
    }

    runs.push({ text: text.slice(from, from + length), mark: true, close });
    at = from + length;
  }

  if (at < text.length) {
    runs.push({ text: text.slice(at), mark: false, close: false });
  }

  return joinSeparated(runs, fold(query));
}

/** Joins marks a separator splits ("hrsql" "-" "p01", or a phrase's "session" " " "expired") when the query has them together. */
function joinSeparated(runs: Run[], foldedQuery: string): Run[] {
  const out: Run[] = [];
  for (let i = 0; i < runs.length; i++) {
    const run = runs[i]!;
    const last = out.at(-1);
    const next = runs[i + 1];
    if (last?.mark && !last.close && !run.mark && next?.mark && !next.close && /^[^\p{L}\p{N}]{1,2}$/u.test(run.text) && foldedQuery.includes(fold(last.text + run.text + next.text))) {
      out[out.length - 1] = { ...last, text: last.text + run.text + next.text };
      i++;
      continue;
    }

    out.push(run);
  }

  return out;
}

/** True when a hit's marks are all close spellings (it has some, and none is as typed). */
export function onlyClose(runs: readonly Run[]): boolean {
  const marks = runs.filter((run) => run.mark);
  return marks.length > 0 && marks.every((run) => run.close);
}

/** The close spellings marked in some runs, folded, each once, in the order met. */
export function closeSpellings(runs: readonly Run[]): string[] {
  return [...new Set(runs.filter((run) => run.mark && run.close).flatMap((run) => tokens(run.text)))];
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  682 passed (682)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/types.ts client/src/app/search/search-state.ts client/src/app/search/search-text.ts
git add client/src/app/search/search-state.spec.ts client/src/app/search/search-text.spec.ts
git commit -q -F - <<'EOF'
feat(client): reading a query, the API's snippets and a search's URL: snippets as text and marks, never HTML; close spellings told from typed words

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: A search hit as the screens show it

Decisions 69, 72 and 73. `hitView` gives each hit its tag ("Knowledge entry", "Server", "Attachment" and its page or
sheet), its title with the matches marked, where it sits, its text (the snippet, "Also known as" before an alias, the
context for a name or title, what a file is for a file name), whether only close spellings matched, its reason in the
samples' words, the record page it opens (at the entry, or at the attachments) and what a screen reader hears.
`keyPlate` and `hostView` are the quick results' plates and host rows. The fixtures in `testing.ts` serve Tasks 3 to 5.

**Files:**
- Create: `client/src/app/search/search-hits.ts`
- Modify: `client/src/app/shared/icon.ts`
- Test: `client/src/app/search/search-hits.spec.ts`, `client/src/app/search/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/search/search-hits.spec.ts`:

~~~~ts
import { extensionOf, fileKind, hitView, hostView, keyPlate } from './search-hits';
import { FEED, FEED_ID, HARBOR, HARBOR_ALIAS, HARBOR_ID, HARBOR_TYPO, HOSTILE, KB31, PEOPLE, RUNBOOK_PAGE, SERVER, SHEET } from './testing';

const text = (runs: readonly { text: string }[]) => runs.map((run) => run.text).join('');
const marks = (runs: readonly { text: string; mark: boolean }[]) => runs.filter((run) => run.mark).map((run) => run.text);

describe('search hits', () => {
  it('shows a system found by its name with what it is and where it sits, its description as its text', () => {
    const view = hitView(HARBOR, 'harb');

    expect(view.tag).toEqual({ icon: 'systems', label: 'System' });
    expect(marks(view.title)).toEqual(['Harb']);
    expect(view.where).toEqual(['Vended system', 'Class A', 'Dana Whitfield']);
    expect(text(view.snippet)).toBe('Cloud HR and payroll platform used by all 1,900 county employees.');
    expect(view.lead).toBeNull();
    expect(view.link).toEqual({ commands: ['/systems', HARBOR_ID], fragment: undefined });
    expect(view.why).toBe('Name');
    expect(view.close).toBe(false);
    expect(view.spoken).toBe('Harbor HR, class A system. Matched: name.');
  });

  it('says what a system is also known as when its alias matched', () => {
    const view = hitView(HARBOR_ALIAS, 'hris');

    expect(view.lead).toBe('Also known as');
    expect(marks(view.snippet)).toEqual(['HRIS']);
  });

  it('places a component in its system, by its template, with the samples’ wording of the reason', () => {
    const view = hitView(FEED, 'payroll');

    expect(view.tag).toEqual({ icon: 'layers', label: 'Component' });
    expect(view.where).toEqual(['Harbor HR', 'Interface component']);
    expect(marks(view.snippet)).toEqual(['payroll']);
    expect(view.why).toBe('In short description');
    expect(view.link.commands).toEqual(['/components', FEED_ID]);
    expect(view.spoken).toBe('Payroll export feed, interface in Harbor HR. Matched: in short description. Sends the payroll file from Harbor HR to the bank every night.');
  });

  it('opens a knowledge entry at its anchor, with its number, first text and exact reason', () => {
    const view = hitView(KB31, 'kb31');

    expect(view.number).toBe('0031');
    expect(view.where).toEqual(['Harbor HR', 'Payroll export feed', 'Knowledge entry']);
    expect(text(view.snippet)).toContain('Connection timed out');
    expect(view.link).toEqual({ commands: ['/components', FEED_ID], fragment: 'kb-0031' });
    expect(view.spoken).toBe('KB-0031 Payroll export fails with SFTP timeout, on Harbor HR › Payroll export feed. Matched: exact kb number.');
  });

  it('shows a server by its host name, monospaced, with the host’s parts marked as one', () => {
    const view = hitView(SERVER, 'hrsql-p01');

    expect(view.tag).toEqual({ icon: 'server', label: 'Server' });
    expect(view.mono).toBe(true);
    expect(marks(view.snippet)).toEqual(['hrsql-p01']);
    expect(view.where).toEqual(['Harbor HR', 'Environments']);
    expect(view.link.fragment).toBeUndefined();
  });

  it('shows an attachment’s page or sheet, and opens the record at its attachments', () => {
    const page = hitView(RUNBOOK_PAGE, 'cutover');
    const sheet = hitView(SHEET, 'cutover');

    expect(page.part).toEqual({ key: 'Page', value: '3' });
    expect(page.spoken).toBe('harbor-payroll-runbook.pdf, attached to Harbor HR › Payroll export feed. Matched: in harbor-payroll-runbook.pdf, page 3. Run the cutover after the bank confirms.');
    expect(page.whyShort).toBe('Page 3');
    expect(page.why).toBe('In harbor-payroll-runbook.pdf, page 3');
    expect(page.where).toEqual(['Harbor HR', 'Payroll export feed', 'Attachments']);
    expect(page.link).toEqual({ commands: ['/components', FEED_ID], fragment: 'sec-panel-attachments' });
    expect(sheet.part).toEqual({ key: 'Sheet', value: 'Hosts' });
    expect(sheet.whyShort).toBe('Sheet Hosts');
    expect(hitView({ ...RUNBOOK_PAGE, title: 'deck.pptx', attachment: { ...RUNBOOK_PAGE.attachment!, fileName: 'deck.pptx', page: 2 } }, 'x').part).toEqual({ key: 'Slide', value: '2' });
  });

  it('says what a file is when its name matched', () => {
    const view = hitView({ ...RUNBOOK_PAGE, title: 'harbor-architecture.png', attachment: { ...RUNBOOK_PAGE.attachment!, fileName: 'harbor-architecture.png', page: null }, reason: 'File name' }, 'harb');

    expect(view.part).toBeNull();
    expect(text(view.snippet)).toBe('PNG image. Pictures are found by their file name only.');
    expect(fileKind('notes.MD')).toBe('Markdown file');
    expect(fileKind('setup.exe')).toBe('File');
    expect(extensionOf('archive.tar.GZ')).toBe('gz');
    expect(extensionOf('README')).toBe('');
  });

  it('marks a hit found only by a close spelling', () => {
    expect(hitView(HARBOR_TYPO, 'harbr').close).toBe(true);
    expect(hitView(HARBOR_TYPO, 'harbr').spoken).toBe('Harbor HR, class A system. Matched: name, close spelling.');
    expect(hitView(HARBOR, 'harb').close).toBe(false);
  });

  it('keeps hostile text as text', () => {
    const view = hitView(HOSTILE, 'payroll');

    expect(text(view.title)).toBe('<img src=x onerror=alert(1)>');
    expect(text(view.snippet)).toBe('<img src=x onerror=alert(1)> payroll <script>alert(2)</script>');
    expect(view.tag.label).toBe('Field');
  });

  it('gives each quick result its plate', () => {
    expect(keyPlate(HARBOR)).toEqual({ kind: 'sys', text: 'A' });
    expect(keyPlate(FEED)).toEqual({ kind: 'comp', text: 'IFC' });
    expect(keyPlate(KB31)).toEqual({ kind: 'kb', text: '0031' });
    expect(keyPlate(RUNBOOK_PAGE)).toEqual({ kind: 'file', text: 'pdf', picture: false });
    expect(keyPlate(SERVER, true)).toEqual({ kind: 'host', text: '' });
    expect(keyPlate(PEOPLE)).toEqual({ kind: 'sys', text: 'C' });
  });

  it('says where a host is', () => {
    const view = hostView({ host: 'hrsql-p01.corp.riverton.example', hit: { ...SERVER, record: FEED.record, snippet: '<mark>hrsql-p0</mark>1.corp.riverton.example' } }, 'hrsql-p0');

    expect(view.before).toBe('Server in');
    expect(view.spoken).toBe('hrsql-p01.corp.riverton.example, server in Harbor HR › Payroll export feed. Matched: exact host name.');
    expect(view.place).toEqual(['Harbor HR', 'Payroll export feed']);
    expect(marks(view.host)).toEqual(['hrsql-p0']);
    expect(hostView({ host: 'sqlprod', hit: { ...SERVER, field: { ...SERVER.field!, type: 'hostName', label: 'DNS aliases' } } }, 'sqlp').before).toBe('DNS aliases of');
  });
});
~~~~

Create `client/src/app/search/testing.ts`:

~~~~ts
import type { QuickSearchResponse, SearchCounts, SearchHit, SearchResponse } from '../api/types';

/** Ids the hits below use. */
export const HARBOR_ID = '11111111-1111-4111-8111-111111111111';
export const FEED_ID = '22222222-2222-4222-8222-222222222222';
export const SQL_ID = '33333333-3333-4333-8333-333333333333';
export const PEOPLE_ID = '44444444-4444-4444-8444-444444444444';
export const INTERFACE_TEMPLATE = '5eed0000-0000-7000-8000-000000000003';
export const VENDED_TEMPLATE = '5eed0000-0000-7000-8000-000000000001';

const harborRecord: SearchHit['record'] = {
  id: HARBOR_ID,
  name: 'Harbor HR',
  kind: 'system',
  systemId: HARBOR_ID,
  systemName: 'Harbor HR',
  parentComponentId: null,
  parentComponentName: null,
  classCode: 'A',
  type: 'Vended',
  owner: 'Dana Whitfield',
  templateId: VENDED_TEMPLATE,
  template: 'Vended System',
  isArchived: false,
};

const feedRecord: SearchHit['record'] = {
  ...harborRecord,
  id: FEED_ID,
  name: 'Payroll export feed',
  kind: 'component',
  owner: null,
  templateId: INTERFACE_TEMPLATE,
  template: 'Interface',
};

function hit(overrides: Partial<SearchHit>): SearchHit {
  return {
    id: `record:${HARBOR_ID}`,
    kind: 'system',
    title: 'Harbor HR',
    record: harborRecord,
    field: null,
    knowledge: null,
    attachment: null,
    snippet: '<mark>Harbor</mark> HR',
    reason: 'Name',
    context: 'Cloud HR and payroll platform used by all 1,900 county employees.',
    exact: false,
    strength: 4,
    ...overrides,
  };
}

/** Harbor HR, found by its name ("harb"). */
export const HARBOR = hit({});

/** Harbor HR, found by its alias ("hris"). */
export const HARBOR_ALIAS = hit({ snippet: '<mark>HRIS</mark>', reason: 'Alias' });

/** Its payroll export feed, found in its short description. */
export const FEED = hit({
  id: `record:${FEED_ID}`,
  kind: 'component',
  title: 'Payroll export feed',
  record: feedRecord,
  snippet: 'Sends the <mark>payroll</mark> file from Harbor HR to the bank every night.',
  reason: 'Short description',
  context: 'Sends the payroll file from Harbor HR to the bank every night.',
  strength: 3,
});

/** KB-0031 on the feed, found by its number ("kb31"). */
export const KB31 = hit({
  id: 'knowledge:31',
  kind: 'knowledgeEntry',
  title: 'Payroll export fails with SFTP timeout',
  record: feedRecord,
  knowledge: { id: '55555555-5555-4555-8555-555555555555', number: 31, displayNumber: 'KB-0031' },
  snippet: 'Payroll export fails with SFTP timeout',
  reason: 'KB number',
  context: 'The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file.',
  exact: true,
});

/** A server of Harbor HR, found exactly by its host name. */
export const SERVER = hit({
  id: `field:${HARBOR_ID}:environments:1`,
  kind: 'field',
  title: 'hrsql-p01.corp.riverton.example',
  field: { key: 'environments', label: 'Environments', section: 'Environments', type: 'server', itemId: '66666666-6666-4666-8666-666666666666' },
  snippet: '<mark>hrsql</mark>-<mark>p01</mark>.corp.riverton.example',
  reason: 'Host name',
  context: null,
  exact: true,
});

/** A host found by its start in the quick results ("harb"). */
export const QUICK_HOST = {
  host: 'harbor.riverton.example',
  hit: hit({ ...SERVER, title: 'harbor.riverton.example', snippet: '<mark>harb</mark>or.riverton.example', exact: false }),
};

/** Page 3 of the feed's runbook, found in its text ("cutover"). */
export const RUNBOOK_PAGE = hit({
  id: 'attachment:77777777-7777-4777-8777-777777777777:3',
  kind: 'attachment',
  title: 'harbor-payroll-runbook.pdf',
  record: feedRecord,
  attachment: { id: '77777777-7777-4777-8777-777777777777', fileName: 'harbor-payroll-runbook.pdf', page: 3, pageName: null },
  snippet: 'Run the <mark>cutover</mark> after the bank confirms.',
  reason: 'In harbor-payroll-runbook.pdf, page 3',
  context: null,
  strength: 2,
});

/** A sheet of a workbook. */
export const SHEET = hit({
  id: 'attachment:88888888-8888-4888-8888-888888888888:2',
  kind: 'attachment',
  title: 'sftp-cutover.xlsx',
  record: feedRecord,
  attachment: { id: '88888888-8888-4888-8888-888888888888', fileName: 'sftp-cutover.xlsx', page: 2, pageName: 'Hosts' },
  snippet: '<mark>Cutover</mark> window Mar 14',
  reason: 'In sftp-cutover.xlsx, sheet Hosts',
  context: null,
  strength: 1,
});

/** Harbor HR found by a close spelling ("harbr"). */
export const HARBOR_TYPO = hit({ snippet: '<mark>Harbor</mark> HR' });

/** PeopleTrack, archived. */
export const PEOPLE = hit({
  id: `record:${PEOPLE_ID}`,
  title: 'PeopleTrack',
  record: { ...harborRecord, id: PEOPLE_ID, systemId: PEOPLE_ID, name: 'PeopleTrack', systemName: 'PeopleTrack', classCode: 'C', isArchived: true },
  snippet: '<mark>PeopleTrack</mark>',
  context: 'Payroll before Harbor HR (retired).',
});

/** A hit whose text would be markup if it were ever put into the page as HTML. */
export const HOSTILE = hit({
  id: 'field:hostile',
  kind: 'field',
  title: '<img src=x onerror=alert(1)>',
  field: { key: 'notes', label: 'Notes', section: 'Overview', type: 'text', itemId: null },
  snippet: '&lt;img src=x onerror=alert(1)&gt; <mark>payroll</mark> <script>alert(2)</script>',
  reason: 'In Notes',
  context: null,
  strength: 1,
});

export const NO_COUNTS: SearchCounts = { kind: [], type: [], class: [], template: [], owner: [], environment: [], archived: [] };

/** Counts as the API gives them for "payroll". */
export const COUNTS: SearchCounts = {
  kind: [
    { value: 'system', label: 'System', count: 2 },
    { value: 'component', label: 'Component', count: 2 },
    { value: 'field', label: 'Field', count: 8 },
    { value: 'knowledgeEntry', label: 'Knowledge entry', count: 2 },
    { value: 'attachment', label: 'Attachment', count: 0 },
  ],
  type: [
    { value: 'Vended', label: 'Vended', count: 8 },
    { value: 'Developed', label: 'Developed', count: 0 },
  ],
  class: [
    { value: 'A', label: 'A', count: 14 },
    { value: 'B', label: 'B', count: 0 },
  ],
  template: [{ value: VENDED_TEMPLATE, label: 'Vended System', count: 3 }],
  owner: [{ value: 'Dana Whitfield', label: 'Dana Whitfield', count: 4 }],
  environment: [
    { value: 'Development', label: 'Development', count: 3 },
    { value: 'Production', label: 'Production', count: 9 },
  ],
  archived: [
    { value: 'active', label: 'Active', count: 14 },
    { value: 'archived', label: 'Archived', count: 1 },
  ],
};

export function searchResponse(hits: SearchHit[], overrides: Partial<SearchResponse> = {}): SearchResponse {
  return { hits, total: hits.length, page: 1, pageSize: 25, counts: COUNTS, rebuilding: false, ignoredWords: 0, ...overrides };
}

export function quickResponse(overrides: Partial<QuickSearchResponse> = {}): QuickSearchResponse {
  return {
    records: [HARBOR, FEED],
    knowledge: [{ ...KB31, exact: false, reason: 'KB title' }],
    hosts: [],
    attachments: [RUNBOOK_PAGE],
    rebuilding: false,
    total: 22,
    recordsTotal: 5,
    knowledgeTotal: 1,
    attachmentsTotal: 1,
    ...overrides,
  };
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/search/search-hits.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS2307: Cannot find module './search-hits' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The hit's view and the paper clip**

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'logout' | 'monitor' | 'moon' | 'olist' | 'palette' | 'plus'
  | 'retry' | 'search' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';

/**
~~~~

with:

~~~~ts
export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'logout' | 'monitor' | 'moon' | 'olist' | 'palette' | 'paper' | 'plus'
  | 'retry' | 'search' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';

/**
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
        @case ('palette') { <svg:path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><svg:circle cx="7.5" cy="11" r="1.2"/><svg:circle cx="10" cy="7" r="1.2"/><svg:circle cx="15" cy="7.5" r="1.2"/> }
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
~~~~

with:

~~~~ts
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
        @case ('palette') { <svg:path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><svg:circle cx="7.5" cy="11" r="1.2"/><svg:circle cx="10" cy="7" r="1.2"/><svg:circle cx="15" cy="7.5" r="1.2"/> }
        @case ('paper') { <svg:path d="M20 11.5l-8 8a5 5 0 0 1-7-7l8.5-8.5a3.3 3.3 0 0 1 4.7 4.7L9.7 17a1.7 1.7 0 0 1-2.4-2.4l7.5-7.5"/> }
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
~~~~

Create `client/src/app/search/search-hits.ts`:

~~~~ts
import type { QuickHost, SearchHit } from '../api/types';
import { padNumber } from '../knowledge/knowledge-number';
import type { IconName } from '../shared/icon';
import { templateCode } from '../shared/template-codes';
import { type Run, markRuns, markText, onlyClose } from './search-text';

/** Where a hit opens: its record's page, at the entry or the attachments when it is one. */
export interface HitLink {
  readonly commands: readonly string[];
  readonly fragment: string | undefined;
}

/** A hit as the Search page and the quick results show it. */
export interface HitView {
  readonly hit: SearchHit;
  /** What it is: "Knowledge entry", "Server", "Attachment". */
  readonly tag: { readonly icon: IconName; readonly label: string };
  /** A knowledge entry's number, "0031". */
  readonly number: string | null;
  /** An attachment page's place: "Page" 3, "Sheet" Checklist, "Slide" 2. */
  readonly part: { readonly key: string; readonly value: string } | null;
  readonly title: readonly Run[];
  /** A host name, a file name or another value shown in the monospaced face. */
  readonly mono: boolean;
  /** Where it sits: "Harbor HR", "Payroll export feed", "Knowledge entry". */
  readonly where: readonly string[];
  /** Text before the snippet: "Also known as". */
  readonly lead: string | null;
  readonly snippet: readonly Run[];
  /** Every match is a close spelling of what was typed. */
  readonly close: boolean;
  /** The reason, short (quick results: "Page 3") and in full ("In runbook.pdf, page 3"). */
  readonly why: string;
  readonly whyShort: string;
  readonly link: HitLink;
  /** What a screen reader hears for the hit as an option of the quick results. */
  readonly spoken: string;
}

/** The field types whose values are host names, addresses, file names and secrets' names: shown monospaced. */
const MONO_TYPES = new Set(['server', 'hostName', 'ipAddress', 'url', 'secret', 'certificate']);

/** What a field hit is, by its field's type. */
const FIELD_TAGS: Readonly<Record<string, { icon: IconName; label: string }>> = {
  server: { icon: 'server', label: 'Server' },
  hostName: { icon: 'server', label: 'Host name' },
  ipAddress: { icon: 'server', label: 'IP address' },
  url: { icon: 'server', label: 'URL' },
  contact: { icon: 'user', label: 'Contact' },
  secret: { icon: 'key', label: 'Secret' },
  certificate: { icon: 'cert', label: 'Certificate' },
  recordLink: { icon: 'link', label: 'Link' },
  externalReference: { icon: 'ext', label: 'Reference' },
};

const KIND_TAGS: Readonly<Record<SearchHit['kind'], { icon: IconName; label: string }>> = {
  system: { icon: 'systems', label: 'System' },
  component: { icon: 'layers', label: 'Component' },
  field: { icon: 'file', label: 'Field' },
  knowledgeEntry: { icon: 'book', label: 'Knowledge entry' },
  attachment: { icon: 'paper', label: 'Attachment' },
};

/** What a file is, for a hit on its name: what its extension says. */
const FILE_KINDS: Readonly<Record<string, string>> = {
  pdf: 'PDF',
  doc: 'Word document',
  docx: 'Word document',
  xls: 'Excel workbook',
  xlsx: 'Excel workbook',
  ppt: 'PowerPoint presentation',
  pptx: 'PowerPoint presentation',
  txt: 'Text file',
  log: 'Text file',
  csv: 'CSV file',
  md: 'Markdown file',
};

const PICTURES = new Set(['png', 'jpg', 'jpeg', 'gif', 'webp', 'bmp', 'tif', 'tiff']);

/** The API's reasons as the samples word them: "In short description", "In tags"; the rest as they are. */
const REASONS: Readonly<Record<string, string>> = { 'Short description': 'In short description', Tags: 'In tags' };

export function reasonOf(hit: SearchHit): string {
  return REASONS[hit.reason] ?? hit.reason;
}

/** A file name's extension, lower case ("pdf"), or "". */
export function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 ? fileName.slice(dot + 1).toLowerCase() : '';
}

/** "PDF", "Excel workbook", "PNG image. Pictures are found by their file name only." */
export function fileKind(fileName: string): string {
  const extension = extensionOf(fileName);
  if (PICTURES.has(extension)) {
    return `${extension.toUpperCase()} image. Pictures are found by their file name only.`;
  }

  return FILE_KINDS[extension] ?? 'File';
}

/** Where a record sits: "Harbor HR", or "Harbor HR", "Payroll export feed" for a component (and its parent). */
export function placeOf(record: SearchHit['record']): string[] {
  if (record.kind === 'system') {
    return [record.name];
  }

  return [record.systemName, ...(record.parentComponentName ? [record.parentComponentName] : []), record.name];
}

/** The record page a hit opens, at the knowledge entry or the attachments. */
export function linkOf(hit: SearchHit): HitLink {
  const commands = [hit.record.kind === 'system' ? '/systems' : '/components', hit.record.id];
  if (hit.knowledge) {
    // The record page's anchor of an entry (records/knowledge-entries.ts, entryAnchor): "kb-0031".
    return { commands, fragment: hit.knowledge.displayNumber.toLowerCase() };
  }

  return { commands, fragment: hit.attachment ? 'sec-panel-attachments' : undefined };
}

/** An attachment page's place, by its file's kind: "Sheet" and its name, "Slide" 2, "Page" 3. */
function partOf(hit: SearchHit): { key: string; value: string } | null {
  const file = hit.attachment;
  if (!file || file.page === null) {
    return null;
  }

  if (file.pageName) {
    return { key: 'Sheet', value: file.pageName };
  }

  return { key: ['ppt', 'pptx'].includes(extensionOf(file.fileName)) ? 'Slide' : 'Page', value: String(file.page) };
}

/** Where a hit sits, as the result's line under its title says it. */
function whereOf(hit: SearchHit): string[] {
  const record = hit.record;
  switch (hit.kind) {
    case 'system':
      return [
        ...(record.type ? [`${record.type} system`] : []),
        ...(record.classCode ? [`Class ${record.classCode}`] : []),
        record.owner ?? 'No owner set',
      ];
    case 'component':
      return [...placeOf(record).slice(0, -1), record.template ? `${record.template} component` : 'Component'];
    case 'knowledgeEntry':
      return [...placeOf(record), 'Knowledge entry'];
    case 'attachment':
      return [...placeOf(record), 'Attachments'];
    default:
      return [...placeOf(record), ...(hit.field?.section && hit.field.section !== hit.title ? [hit.field.section] : [])];
  }
}

/** The hit's text: the snippet, or what the record or entry is when the match was its name or title. */
function textOf(hit: SearchHit, query: string): { lead: string | null; runs: Run[]; matched: boolean } {
  const snippet = markRuns(hit.snippet, query);
  const onName = ['Name', 'KB title', 'KB number'].includes(hit.reason);
  if ((hit.kind === 'system' || hit.kind === 'component') && hit.reason === 'Alias') {
    return { lead: 'Also known as', runs: snippet, matched: false };
  }

  if (onName && hit.context) {
    return { lead: null, runs: markText(hit.context, query, snippet), matched: false };
  }

  if (hit.kind === 'attachment' && hit.reason === 'File name') {
    return { lead: null, runs: [{ text: fileKind(hit.title), mark: false, close: false }], matched: false };
  }

  return { lead: null, runs: snippet, matched: !onName };
}

/** A hit, read for showing: its tag, title and place, its text with the matches marked, why it is here, and its link. */
export function hitView(hit: SearchHit, query: string): HitView {
  const snippet = markRuns(hit.snippet, query);
  const title = markText(hit.title, query, snippet);
  const text = textOf(hit, query);
  const part = partOf(hit);
  const tag = hit.kind === 'field' ? (FIELD_TAGS[hit.field?.type ?? ''] ?? KIND_TAGS.field) : KIND_TAGS[hit.kind];
  const close = !hit.exact && onlyClose([...title, ...snippet]);
  const mono = hit.kind === 'attachment' || (hit.kind === 'field' && MONO_TYPES.has(hit.field?.type ?? '') && hit.title !== hit.field?.label);
  const why = reasonOf(hit);
  const whyShort = hit.kind === 'attachment' && part ? `${part.key} ${part.value}` : why;
  return {
    hit,
    tag,
    number: hit.knowledge ? padNumber(hit.knowledge.number) : null,
    part,
    title,
    mono,
    where: whereOf(hit),
    lead: text.lead,
    snippet: text.runs,
    close,
    why,
    whyShort,
    link: linkOf(hit),
    // Text that matched inside a body or a file is said too, as the sample's labels say it.
    spoken: spokenOf(hit, close) + (text.matched && (hit.kind !== 'field' || !mono) ? ` ${shortText(text.runs)}` : ''),
  };
}

/** Runs' text, at most about 120 characters. */
function shortText(runs: readonly Run[]): string {
  const text = runs.map((run) => run.text).join('').replace(/\s+/g, ' ').trim();
  return text.length <= 120 ? text : `${text.slice(0, 119).replace(/\s+\S*$/, '')}…`;
}

/** "Payroll export feed, component in Harbor HR. Matched: name." */
function spokenOf(hit: SearchHit, close: boolean): string {
  const record = hit.record;
  const where = placeOf(record).join(' › ');
  const what =
    hit.kind === 'system' ? `${hit.title}, class ${record.classCode ?? 'not set'} system`
    : hit.kind === 'component' ? `${hit.title}, ${(record.template ?? 'component').toLowerCase()} in ${placeOf(record).slice(0, -1).join(' › ')}`
    : hit.kind === 'knowledgeEntry' ? `${hit.knowledge?.displayNumber ?? ''} ${hit.title}, on ${where}`
    : hit.kind === 'attachment' ? `${hit.title}, attached to ${where}`
    : `${hit.title}, in ${where}`;
  return `${what}. Matched: ${hit.exact ? 'exact ' : ''}${reasonOf(hit).toLowerCase()}${close ? ', close spelling' : ''}.`;
}

/** The plate a quick result starts with: a class letter, a template's code, a KB number, a file type or a server. */
export type KeyPlate =
  | { readonly kind: 'sys'; readonly text: string }
  | { readonly kind: 'comp'; readonly text: string }
  | { readonly kind: 'kb'; readonly text: string }
  | { readonly kind: 'file'; readonly text: string; readonly picture: boolean }
  | { readonly kind: 'host'; readonly text: '' };

export function keyPlate(hit: SearchHit, host = false): KeyPlate {
  if (host) {
    return { kind: 'host', text: '' };
  }

  switch (hit.kind) {
    case 'knowledgeEntry':
      return { kind: 'kb', text: padNumber(hit.knowledge?.number ?? 0) };
    case 'attachment': {
      const extension = extensionOf(hit.title);
      return { kind: 'file', text: extension.slice(0, 4) || 'file', picture: PICTURES.has(extension) };
    }
    case 'system':
      return { kind: 'sys', text: hit.record.classCode ?? '–' };
    default:
      return { kind: 'comp', text: templateCode(hit.record.templateId, hit.record.template ?? '') };
  }
}

/** A quick result's host row: the host with its start marked, and where it is ("Server in Harbor HR"). */
export interface HostView {
  readonly host: readonly Run[];
  readonly before: string;
  readonly place: readonly string[];
  /** "hrsql-p01.corp.riverton.example, server in Harbor HR › Payroll export feed. Matched: host name." */
  readonly spoken: string;
}

export function hostView(found: QuickHost, query: string): HostView {
  const field = found.hit.field;
  const before = field?.type === 'server' ? 'Server in' : `${field?.label ?? 'Host'} of`;
  const place = placeOf(found.hit.record);
  return {
    host: markRuns(found.hit.snippet, query),
    before,
    place,
    spoken: `${found.host}, ${before.charAt(0).toLowerCase()}${before.slice(1)} ${place.join(' › ')}. Matched: ${found.hit.exact ? 'exact ' : ''}${reasonOf(found.hit).toLowerCase()}.`,
  };
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  693 passed (693)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/search/search-hits.ts client/src/app/shared/icon.ts
git add client/src/app/search/search-hits.spec.ts client/src/app/search/testing.ts
git commit -q -F - <<'EOF'
feat(client): a search hit as the screens show it: its tag, title, place, text, reason and link, and what a screen reader hears

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The top bar's search box and its quick results

Decision 71. `SearchService`, `QuickSearch` in the shell's top bar (loaded with `@defer`), and the samples' search
stylesheet, whole (its Search page rules serve Task 5).

**Files:**
- Create: `client/src/app/search/quick-search.ts`, `client/src/app/search/search.service.ts`, `client/src/styles/search.css`
- Modify: `client/src/app/shell/shell.ts`, `client/src/styles.css`, `client/src/styles/tokens.css`
- Test: `client/src/app/search/quick-search.spec.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
            children: [
              { path: 'systems', component: Placeholder, data: { heading: 'Systems' } },
              { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' } },
            ],
          },
        ], withComponentInputBinding()),
~~~~

with:

~~~~ts
            children: [
              { path: 'systems', component: Placeholder, data: { heading: 'Systems' } },
              { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' } },
              { path: 'search', component: Placeholder, data: { heading: 'Search' } },
            ],
          },
        ], withComponentInputBinding()),
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.click();
    await fixture.whenStable();

    expect(confirmLeave).toHaveBeenCalled();
    expect(signOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.disabled).toBe(false);
  });

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
~~~~

with:

~~~~ts
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(confirmLeave).toHaveBeenCalled();
    expect(signOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.disabled).toBe(false);
  });

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
~~~~

with:

~~~~ts
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar app-theme-switch [role="group"]')).not.toBeNull();
  });

  it('has a polite region for toasts', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
~~~~

with:

~~~~ts
    expect((fixture.nativeElement as HTMLElement).querySelector('.topbar app-theme-switch [role="group"]')).not.toBeNull();
  });

  it('has the search box in the top bar, and says when the Search page is open', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/systems');
    await harness.fixture.whenStable();
    const page = harness.fixture.nativeElement as HTMLElement;

    const box = page.querySelector<HTMLInputElement>('.topbar [role="combobox"]')!;
    expect(page.querySelector(`label[for="${box.id}"]`)?.textContent).toBe('Search VITALS');
    expect(box.getAttribute('aria-keyshortcuts')).toBe('/ Control+K');
    expect(page.querySelector('.app')!.classList).not.toContain('on-search-page');

    await harness.navigateByUrl('/search?q=payroll');
    await harness.fixture.whenStable();

    expect(page.querySelector('.app')!.classList).toContain('on-search-page');
  });

  it('has a polite region for toasts', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__txt')?.getAttribute('aria-hidden')).toBe('true');
    expect(page.querySelector('.sr-only')?.textContent).toBe('Signed in as Marcus Lee, Editor');
  });

  it('starts with a link that skips the rail and moves focus to the screen', async () => {
~~~~

with:

~~~~ts
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__txt')?.getAttribute('aria-hidden')).toBe('true');
    expect(page.querySelector('.user .sr-only')?.textContent).toBe('Signed in as Marcus Lee, Editor');
  });

  it('starts with a link that skips the rail and moves focus to the screen', async () => {
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!;

    button.click();
    button.click();
~~~~

with:

~~~~ts
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar > .btn')!;

    button.click();
    button.click();
~~~~

Create `client/src/app/search/quick-search.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { QuickSearchResponse } from '../api/types';
import { words } from '../testing';
import { QUICK_DELAY_MS, QuickSearch } from './quick-search';
import { FEED, FEED_ID, HARBOR, HARBOR_ID, HARBOR_TYPO, HOSTILE, KB31, QUICK_HOST, quickResponse } from './testing';

describe('the top bar’s quick results', () => {
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true) as unknown as ReturnType<typeof vi.fn>;
  });

  afterEach(() => {
    http.verify();
    document.body.classList.remove('is-searching');
  });

  async function render() {
    const fixture = TestBed.createComponent(QuickSearch);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const box = element.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    return { fixture, element, box };
  }

  async function type(fixture: Awaited<ReturnType<typeof render>>['fixture'], box: HTMLInputElement, q: string, answer: QuickSearchResponse | null = quickResponse()) {
    box.focus();
    box.value = q;
    box.dispatchEvent(new Event('input'));
    if (answer) {
      (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/search/quick' && r.params.get('q') === q.trim()))).flush(answer);
    }

    await fixture.whenStable();
  }

  function press(target: EventTarget, key: string, init: KeyboardEventInit = {}): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key, cancelable: true, bubbles: true, ...init });
    target.dispatchEvent(event);
    return event;
  }

  it('is a combobox for the whole of VITALS, reachable with "/" and Ctrl K', async () => {
    const { box, element } = await render();

    expect(element.querySelector('form')?.getAttribute('role')).toBe('search');
    expect(element.querySelector(`label[for="${box.id}"]`)?.textContent).toBe('Search VITALS');
    expect(box.getAttribute('aria-expanded')).toBe('false');
    expect(box.getAttribute('aria-controls')).toBe('qr-list');
    expect(box.getAttribute('maxlength')).toBe('200');
    expect(box.placeholder).toBe('Search systems, hosts, problems…');
    expect(words(element.querySelector('#gq-hint'))).toBe('Quick results appear after 2 characters. Enter opens the Search page. Slash or Control K comes back here from anywhere.');
  });

  it('groups up to three of each kind, with how many there are, and the Search page last', async () => {
    const { fixture, element, box } = await render();
    const feed = { ...FEED, snippet: 'Sends the payroll file from <mark>Harbor</mark> HR to the bank every night.' };
    await type(fixture, box, 'harb', quickResponse({ records: [HARBOR, feed], hosts: [QUICK_HOST] }));

    expect(box.getAttribute('aria-expanded')).toBe('true');
    expect(words(element.querySelector('.results__strip'))).toBe('22 results for “harb” ↑ ↓ to move · Enter to open · Esc to close');
    expect([...element.querySelectorAll('.ogroup__k')].map((k) => words(k))).toEqual(['Systems and components 2 of 5', 'Knowledge entries 1', 'Hosts 1', 'Attachments 1']);
    expect([...element.querySelectorAll('[role="option"]')].map((option) => words(option))).toEqual([
      'A Harb or HR Cloud HR and payroll platform used by all 1,900 county employees. Name',
      'IFC Payroll export feed · Harbor HR Sends the payroll file from Harb or HR to the bank every night. In short description',
      'KB 0031 Payroll export fails with SFTP timeout · Payroll export feed The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file. KB title',
      'harb or.riverton.example Server in Harbor HR Host name',
      'pdf harb or-payroll-runbook.pdf · Payroll export feed Run the cutover after the bank confirms. Page 3',
      'See all 22 results for “harb” Enter',
    ]);
    expect([...element.querySelectorAll('[role="option"]')].map((option) => option.getAttribute('aria-label')).slice(0, 5)).toEqual([
      'Harbor HR, class A system. Matched: name.',
      'Payroll export feed, interface in Harbor HR. Matched: in short description. Sends the payroll file from Harbor HR to the bank every night.',
      'KB-0031 Payroll export fails with SFTP timeout, on Harbor HR › Payroll export feed. Matched: kb title.',
      'harbor.riverton.example, server in Harbor HR. Matched: host name.',
      'harbor-payroll-runbook.pdf, attached to Harbor HR › Payroll export feed. Matched: in harbor-payroll-runbook.pdf, page 3. Run the cutover after the bank confirms.',
    ]);
    expect(words(element.querySelector('[aria-live]'))).toBe(
      '22 results: 2 systems and components, 1 knowledge entries, 1 hosts, 1 attachments. Use the up and down arrows to move through them, or press Enter for the Search page.',
    );
  });

  it('never shows or opens an answer for text since changed, even while the newer search waits', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'pay', null);
    const older = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'pay'));

    box.value = 'payroll';
    box.dispatchEvent(new Event('input'));
    older.flush(quickResponse({ total: 99 }));
    TestBed.tick();
    expect(element.querySelector('.qr')).toBeNull();

    press(box, 'ArrowDown');
    expect(box.getAttribute('aria-activedescendant')).toBeNull();
    press(box, 'Enter');
    expect(navigate).toHaveBeenCalledWith(['/search'], { queryParams: { q: 'payroll' } });
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'payroll'))).flush(quickResponse());
  });

  it('opens nothing from the last answer, by mouse either, once the box has changed', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'pay');

    box.value = 'payroll';
    box.dispatchEvent(new Event('input'));
    TestBed.tick();
    element.querySelector<HTMLElement>('#qr-records-0')!.dispatchEvent(new MouseEvent('mousemove', { bubbles: true }));
    element.querySelector<HTMLElement>('#qr-records-0')!.click();

    expect(navigate).not.toHaveBeenCalled();
    expect(box.getAttribute('aria-activedescendant')).toBeNull();
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'payroll'))).flush(quickResponse());
  });

  it('leaves Enter, the arrows and Escape to an input method while it composes', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb');

    expect(press(box, 'ArrowDown', { isComposing: true }).defaultPrevented).toBe(false);
    expect(press(box, 'Enter', { isComposing: true }).defaultPrevented).toBe(false);
    expect(press(box, 'Escape', { keyCode: 229 } as KeyboardEventInit).defaultPrevented).toBe(false);
    await fixture.whenStable();

    expect(navigate).not.toHaveBeenCalled();
    expect(box.getAttribute('aria-activedescendant')).toBeNull();
    expect(element.querySelector('.qr')).not.toBeNull();
  });

  it('waits for 2 characters and for typing to pause, and drops an answer to an older query', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'h', null);
    await new Promise((resolve) => setTimeout(resolve, QUICK_DELAY_MS + 50));
    http.expectNone('/api/v1/search/quick');

    await type(fixture, box, 'ha', null);
    const first = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'ha'));
    // The first answer is still on its way (the app isn't stable until it comes), so this types without waiting.
    box.value = 'harb';
    box.dispatchEvent(new Event('input'));
    const second = await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'harb'));
    second.flush(quickResponse({ total: 30 }));
    first.flush(quickResponse({ total: 99 }));
    await fixture.whenStable();

    expect(words(element.querySelector('.results__strip'))).toContain('30 results for “harb”');
  });

  it('moves with the arrows through the results and the Search page row, and opens the one chosen with Enter', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'kb31');

    press(box, 'ArrowUp');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe('qr-all');
    press(box, 'ArrowDown');
    press(box, 'ArrowDown');
    press(box, 'ArrowDown');
    await fixture.whenStable();
    expect(box.getAttribute('aria-activedescendant')).toBe('qr-knowledge-0');
    expect(element.querySelector('#qr-knowledge-0')?.getAttribute('aria-selected')).toBe('true');
    expect(element.querySelector('#qr-all .kbd')).toBeNull();

    press(box, 'Enter');
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/components', FEED_ID], { fragment: 'kb-0031' });
    expect(element.querySelector('.qr')).toBeNull();
    expect(words(element.querySelector('[aria-live]'))).toBe('Opening Payroll export feed.');
  });

  it('opens the Search page with Enter when nothing is selected, or from its row', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, ' payroll ');

    press(box, 'Enter');
    expect(navigate).toHaveBeenLastCalledWith(['/search'], { queryParams: { q: 'payroll' } });

    await type(fixture, box, 'harb');
    element.querySelector<HTMLElement>('#qr-all')!.click();
    expect(navigate).toHaveBeenLastCalledWith(['/search'], { queryParams: { q: 'harb' } });
  });

  it('opens a result with a click', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb');

    element.querySelector<HTMLElement>('#qr-records-0')!.click();

    expect(navigate).toHaveBeenCalledWith(['/systems', HARBOR_ID], { fragment: undefined });
  });

  it('says when nothing matches, and offers the search with archived records', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'kronos', quickResponse({ records: [], knowledge: [], attachments: [], total: 0, recordsTotal: 0, knowledgeTotal: 0, attachmentsTotal: 0 }));

    expect(words(element.querySelector('.results__strip'))).toContain('No results for “kronos”');
    expect(words(element.querySelector('.qr__empty'))).toContain('Nothing matches “kronos”');
    expect([...element.querySelectorAll('[role="option"]')].map((option) => words(option))).toEqual(['Search again, including archived records Enter']);
    expect(words(element.querySelector('[aria-live]'))).toBe('Nothing matches kronos.');

    press(box, 'Enter');
    expect(navigate).toHaveBeenCalledWith(['/search'], { queryParams: { q: 'kronos', archived: 'true' } });
  });

  it('says when the index is being rebuilt, and when only close spellings matched', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harbr', quickResponse({ records: [HARBOR_TYPO], knowledge: [], attachments: [], rebuilding: true, total: 1, recordsTotal: 1 }));

    expect(words(element.querySelector('.qr__note'))).toBe('Search is being rebuilt; results may be incomplete.');
    expect(element.querySelector('.qr__close')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('No exact match for “harbr”. Showing close spellings: harbor.');
    expect(element.querySelector('.why')?.classList).toContain('why--close');
    expect(element.querySelector('.opt mark')?.classList).toContain('is-close');
  });

  it('says when the search failed, and tries again', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb', null);
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'harb'))).flush(
      { title: 'Too many searches in a short time. Wait a moment and try again.' },
      { status: 429, statusText: 'Too Many Requests' },
    );
    await fixture.whenStable();

    expect(words(element.querySelector('.qr__empty[role="alert"]'))).toBe('The search didn’t work Too many searches in a short time. Wait a moment and try again. Try again');
    element.querySelector<HTMLButtonElement>('.qr__empty .linkbtn')!.click();
    (await vi.waitFor(() => http.expectOne((r) => r.params.get('q') === 'harb'))).flush(quickResponse());
    await fixture.whenStable();
    expect(element.querySelectorAll('.opt')).toHaveLength(4);
  });

  it('closes on Escape, then clears the box, then leaves it', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'harb');

    press(box, 'Escape');
    await fixture.whenStable();
    expect(element.querySelector('.qr')).toBeNull();
    expect(box.value).toBe('harb');

    press(box, 'Escape');
    await fixture.whenStable();
    expect(box.value).toBe('');

    press(box, 'Escape');
    await fixture.whenStable();
    expect(document.activeElement).not.toBe(box);
  });

  it('shows text from the API as text, never as markup', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'payroll', quickResponse({ records: [], knowledge: [], attachments: [HOSTILE], total: 1, recordsTotal: 0, knowledgeTotal: 0, attachmentsTotal: 1 }));

    expect(element.querySelector('.qr img, .qr script')).toBeNull();
    expect(words(element.querySelector('.opt'))).toContain('<img src=x onerror=alert(1)> payroll <script>alert(2)</script>');
  });

  describe('keyboard shortcuts', () => {
    it('focuses the box with "/" or Ctrl K (⌘ K) from the page', async () => {
      const { box } = await render();
      const event = press(document.body, '/');

      expect(event.defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(box);

      box.blur();
      press(document.body, 'k', { ctrlKey: true });
      expect(document.activeElement).toBe(box);

      box.blur();
      press(document.body, 'K', { metaKey: true });
      expect(document.activeElement).toBe(box);

      box.blur();
      press(document.body, 'л', { ctrlKey: true, code: 'KeyK' });
      expect(document.activeElement).toBe(box);
    });

    it('puts the focus in the Search page’s own box when the top bar’s is not shown', async () => {
      await render();
      const own = document.createElement('input');
      own.id = 'q';
      document.body.appendChild(own);

      // jsdom lays nothing out, so the top bar's box has no boxes: as on a phone's Search page.
      press(document.body, '/');

      expect(document.activeElement).toBe(own);
      own.remove();
    });

    it('leaves "/" and Ctrl K alone while typing in a field or with a dialog open', async () => {
      const { box } = await render();
      const field = document.createElement('textarea');
      document.body.appendChild(field);
      field.focus();

      expect(press(field, '/').defaultPrevented).toBe(false);
      expect(press(field, 'k', { ctrlKey: true }).defaultPrevented).toBe(false);
      expect(document.activeElement).toBe(field);

      const dialog = document.createElement('dialog');
      dialog.setAttribute('open', '');
      document.body.appendChild(dialog);
      field.blur();
      expect(press(document.body, '/').defaultPrevented).toBe(false);
      expect(document.activeElement).not.toBe(box);

      const rich = document.createElement('div');
      rich.contentEditable = 'true';
      Object.defineProperty(rich, 'isContentEditable', { value: true });
      const select = document.createElement('select');
      dialog.remove();
      document.body.append(rich, select);
      expect(press(rich, '/').defaultPrevented).toBe(false);
      expect(press(select, 'k', { ctrlKey: true }).defaultPrevented).toBe(false);
      expect(press(document.body, '/', { isComposing: true }).defaultPrevented).toBe(false);
      rich.remove();
      select.remove();

      const check = document.createElement('input');
      check.type = 'checkbox';
      document.body.appendChild(check);
      expect(press(check, '/').defaultPrevented).toBe(true);
      expect(document.activeElement).toBe(box);
      field.remove();
      check.remove();
    });

    it('leaves other keys and Ctrl Shift K alone', async () => {
      await render();

      expect(press(document.body, 'k').defaultPrevented).toBe(false);
      expect(press(document.body, 'k', { ctrlKey: true, shiftKey: true }).defaultPrevented).toBe(false);
      expect(press(document.body, '/', { altKey: true }).defaultPrevented).toBe(false);
    });
  });

  it('puts the group with an exact match first: KB31 by its number', async () => {
    const { fixture, element, box } = await render();
    await type(fixture, box, 'kb31', quickResponse({ records: [HARBOR], attachments: [], knowledge: [KB31], total: 2, recordsTotal: 1, attachmentsTotal: 0 }));

    expect([...element.querySelectorAll('.ogroup__k')].map((k) => words(k))).toEqual(['Knowledge entries 1', 'Systems and components 1']);
    expect(words(element.querySelector('.okey--kb'))).toBe('KB 0031');
    expect(words(element.querySelector('.why'))).toBe('Exact KB number');
    expect(element.querySelector('.why__x')).not.toBeNull();
  });

  describe('on a phone', () => {
    beforeEach(() => vi.stubGlobal('matchMedia', (query: string) => ({ matches: query === '(max-width: 700px)', addEventListener: vi.fn(), removeEventListener: vi.fn() })));
    afterEach(() => vi.unstubAllGlobals());

    it('opens as a full-screen sheet with tips, and Cancel closes it', async () => {
      const { fixture, element, box } = await render();
      expect(box.placeholder).toBe('Search');

      box.focus();
      await fixture.whenStable();

      expect(element.querySelector('form')?.classList).toContain('is-sheet');
      expect(document.body.classList).toContain('is-searching');
      expect(box.placeholder).toBe('Search systems, hosts, problems…');
      expect(words(element.querySelector('.qr__tips'))).toBe(
        'Search all of VITALS Systems and components by name or alias, host names and IP addresses, KB numbers, and the words in knowledge entries and attached files. Type at least 2 characters.',
      );
      expect(box.getAttribute('aria-expanded')).toBe('false');

      element.querySelector<HTMLButtonElement>('.gsearch__cancel')!.click();
      await fixture.whenStable();

      expect(element.querySelector('form')?.classList).not.toContain('is-sheet');
      expect(document.body.classList).not.toContain('is-searching');
      expect(document.activeElement).not.toBe(box);
    });
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/search/quick-search.spec.ts --include src/app/shell/shell.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS2307: Cannot find module './quick-search' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The service, the box, the shell and the styles**

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
import { signInReasons } from '../auth/sign-in-reason';
import { PreferencesService } from '../preferences/preferences.service';
import { ThemeSwitch } from '../preferences/theme-switch';
import { Toasts } from '../shared/toasts';
import { UnsavedChanges } from '../shared/unsaved-changes';

/**
 * The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. An
 * Administrator's name is an account menu (sub-project 3 spec 7a, the approved sample export-theme.html) holding the
 * Export theme page and Sign out, until the admin area exists; everyone else has a Sign out button.
 */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch, Toasts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'clickedOutside($event)' },
  template: `
    <div class="app">
      <a class="skip-link" href="#main" (click)="skipToContent($event)">Skip to content</a>
      <nav class="rail" aria-label="Main">
        <a class="rail__logo" routerLink="/" aria-label="VITALS home">
~~~~

with:

~~~~ts
import { signInReasons } from '../auth/sign-in-reason';
import { PreferencesService } from '../preferences/preferences.service';
import { ThemeSwitch } from '../preferences/theme-switch';
import { QuickSearch } from '../search/quick-search';
import { Icon } from '../shared/icon';
import { Toasts } from '../shared/toasts';
import { UnsavedChanges } from '../shared/unsaved-changes';

/**
 * The signed-in frame: the rail with the main screens, the top bar with the search box (sub-project 4 spec 4b) and the
 * user, and the current screen. An
 * Administrator's name is an account menu (sub-project 3 spec 7a, the approved sample export-theme.html) holding the
 * Export theme page and Sign out, until the admin area exists; everyone else has a Sign out button.
 */
@Component({
  selector: 'app-shell',
  imports: [Icon, QuickSearch, RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch, Toasts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'clickedOutside($event)' },
  template: `
    <div class="app" [class.on-search-page]="onSearchPage()">
      <a class="skip-link" href="#main" (click)="skipToContent($event)">Skip to content</a>
      <nav class="rail" aria-label="Main">
        <a class="rail__logo" routerLink="/" aria-label="VITALS home">
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
      </nav>
      <div class="main">
        <header class="topbar">
          <div class="topbar__spacer"></div>
          <app-theme-switch />
          @if (auth.user(); as user) {
~~~~

with:

~~~~ts
      </nav>
      <div class="main">
        <header class="topbar">
          <!-- The search box loads just after the frame, so the first screen's bundle stays inside its budget; until then
               the same box is drawn, inert. -->
          @defer (on immediate) {
            <app-quick-search />
          } @placeholder {
            <div class="gsearch" aria-hidden="true">
              <div class="gsearch__bar">
                <div class="gsearch__field"><app-icon name="search" /><span class="gsearch__ghost">Search systems, hosts, problems…</span><span class="kbd">/</span></div>
              </div>
            </div>
          }
          <div class="topbar__spacer"></div>
          <app-theme-switch />
          @if (auth.user(); as user) {
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
    }
    @media (max-width: 520px) {
      .rail__logo .logo-word { display: none; }
    }
  `,
})
~~~~

with:

~~~~ts
    }
    @media (max-width: 520px) {
      .rail__logo .logo-word { display: none; }
      /* On a phone the search box gets a full-width row of its own under the top bar's controls; on the Search page,
         which has its own box, it is left out until it opens as a sheet. */
      .topbar { height: auto; flex-wrap: wrap; row-gap: var(--s-2); padding-top: var(--s-2); padding-bottom: var(--s-3); }
    }
  `,
})
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts

  private readonly url = signal(this.router.url);
  protected readonly onThemePage = computed(() => pathOf(this.url()) === '/settings/export-theme');

  constructor() {
    // A screen change is silent for a screen reader user unless focus moves: put it on the new screen's heading
~~~~

with:

~~~~ts

  private readonly url = signal(this.router.url);
  protected readonly onThemePage = computed(() => pathOf(this.url()) === '/settings/export-theme');
  protected readonly onSearchPage = computed(() => pathOf(this.url()) === '/search');

  constructor() {
    // A screen change is silent for a screen reader user unless focus moves: put it on the new screen's heading
~~~~

In `client/src/styles.css`, replace:

~~~~css
@import './styles/knowledge.css';
@import './styles/exports.css';
@import './styles/settings.css';
~~~~

with:

~~~~css
@import './styles/knowledge.css';
@import './styles/exports.css';
@import './styles/settings.css';
@import './styles/search.css';
~~~~

In `client/src/styles/tokens.css`, replace:

~~~~css
  --queue-slot-w: 52px;
  --queue-slot-h: 30px;
}
~~~~

with:

~~~~css
  --queue-slot-w: 52px;
  --queue-slot-h: 30px;
}

/* Sub-project 4 sizes, from the 4 samples (docs/design-samples/sub-project-4/, approved 2026-10-07): the quick results'
   width and the empty Search page's legend column. */
:root {
  --qr-w: 640px;
  --legend-k: 232px;
}
~~~~

Create `client/src/app/search/quick-search.ts`:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, PendingTasks, afterNextRender, computed, effect, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import type { QuickSearchResponse } from '../api/types';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';
import { type HitView, type HostView, type KeyPlate, hitView, hostView, keyPlate } from './search-hits';
import { closeSpellings, MAX_QUERY } from './search-text';
import { SearchService } from './search.service';

/** Fewer characters ask for nothing (spec 4b: "after 2 characters"). */
export const MIN_QUICK = 2;

/** How long typing must pause before quick results are asked for, in milliseconds (spec 4b: "a short delay"). */
export const QUICK_DELAY_MS = 120;

/** One row of the dropdown: a hit (or a host), or the last row, which opens the Search page. */
interface Option {
  readonly id: string;
  readonly view: HitView;
  readonly plate: KeyPlate;
  readonly host: HostView | null;
  /** What a screen reader hears for the row. */
  readonly spoken: string;
}

interface Group {
  readonly key: 'records' | 'knowledge' | 'hosts' | 'attachments';
  readonly title: string;
  readonly total: number;
  readonly options: readonly Option[];
}

const ALL_ID = 'qr-all';

/** Fields where a keystroke is typing, so "/" and Ctrl K are left alone. */
function typingIn(target: EventTarget | null): boolean {
  const element = target as HTMLElement | null;
  if (!element || typeof element.tagName !== 'string') {
    return false;
  }

  const tag = element.tagName.toLowerCase();
  const type = (element as HTMLInputElement).type?.toLowerCase() ?? '';
  return (
    element.isContentEditable ||
    tag === 'textarea' ||
    tag === 'select' ||
    (tag === 'input' && !['checkbox', 'radio', 'button', 'submit', 'reset', 'range', 'color', 'file', 'image'].includes(type))
  );
}

/**
 * The top bar's search box (sub-project 4 spec 4b; the approved sample quick-results.html): a combobox whose listbox
 * holds up to three systems and components, knowledge entries, hosts and attachments, and always, last, a row that opens
 * the Search page. "/" or Ctrl K (⌘ K) focuses it from anywhere except while typing in a field or with a dialog open.
 * After 2 characters and a short pause it asks for quick results, dropping answers to older queries. The arrow keys move
 * through the rows, Enter opens the one selected, or the Search page when none is; Escape closes the list, then clears
 * the box. On a phone the box opens as a full-screen sheet with Cancel. Results' text is shown as text, never as HTML.
 */
@Component({
  selector: 'app-quick-search',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'shortcut($event)', '(document:mousedown)': 'outside($event)' },
  styles: `:host { display: contents; }`,
  template: `
    <form class="gsearch" role="search" aria-label="Search VITALS" #form [class.is-sheet]="sheet()" (submit)="$event.preventDefault()">
      <div class="gsearch__bar">
        <div class="gsearch__field">
          <app-icon name="search" />
          <label class="sr-only" for="gq">Search VITALS</label>
          <input
            #box
            id="gq"
            type="search"
            role="combobox"
            aria-autocomplete="list"
            aria-controls="qr-list"
            aria-describedby="gq-hint"
            aria-keyshortcuts="/ Control+K"
            autocomplete="off"
            spellcheck="false"
            [attr.maxlength]="maxQuery"
            [placeholder]="placeholder()"
            [value]="query()"
            [attr.aria-expanded]="expanded()"
            [attr.aria-activedescendant]="activeId()"
            (input)="typed($event)"
            (keydown)="key($event)"
            (focus)="focused()"
            (blur)="blurred($event)"
          />
          <span class="kbd" aria-hidden="true">/</span>
        </div>
        <button class="btn btn--quiet gsearch__cancel" type="button" (mousedown)="$event.preventDefault()" (click)="cancel()">Cancel</button>
      </div>
      @if (shown()) {
        <!-- A click in the list must not take focus from the box first (that would close it). -->
        <div class="qr" [class.is-close-all]="closeOnly()" (mousedown)="$event.preventDefault()">
          @if (tooShort()) {
            <div class="qr__tips">
              <strong>Search all of VITALS</strong>
              <span>Systems and components by name or alias, host names and IP addresses, KB numbers, and the words in knowledge entries and attached files.</span>
              <span>Type at least 2 characters.</span>
            </div>
          } @else {
            <div class="results__strip" aria-hidden="true">
              <span>{{ strip() }}</span>
              <span>↑ ↓ to move · Enter to open · Esc to close</span>
            </div>
            @if (answer()?.rebuilding) {
              <p class="qr__note">Search is being rebuilt; results may be incomplete.</p>
            }
            @if (closeOnly()) {
              <p class="qr__close">
                <span>No exact match for “{{ searched() }}”. Showing close spellings@if (closeWords().length > 0) {: <b>{{ closeWords().join(', ') }}</b>}.</span>
              </p>
            }
            @if (failure(); as failure) {
              <div class="qr__empty" role="alert">
                <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" /></span>
                <div><strong>The search didn’t work</strong><p>{{ failure }}</p><p><button class="linkbtn" type="button" (click)="retry()">Try again</button></p></div>
              </div>
            } @else if (total() === 0) {
              <div class="qr__empty">
                <span class="slot" aria-hidden="true">?</span>
                <div>
                  <strong>Nothing matches “{{ searched() }}”</strong>
                  <p>Check the spelling, or try part of a name: “harb” finds Harbor HR. Search looks at names and aliases, host names, IP addresses, KB numbers, knowledge entries and the text inside attached files.</p>
                  <p>Archived records aren’t included here.</p>
                </div>
              </div>
            }
            <div class="qr__list" role="listbox" id="qr-list" [attr.aria-label]="'Quick results for ' + searched()">
              @for (group of groups(); track group.key) {
                <div class="ogroup" role="group" [attr.aria-labelledby]="'qr-g-' + group.key">
                  <div class="ogroup__k" [id]="'qr-g-' + group.key">
                    {{ group.title }} <span class="count">{{ group.options.length }}</span>
                    @if (group.total > group.options.length) {
                      <span class="ogroup__of">of {{ group.total }}</span>
                    }
                  </div>
                  @for (option of group.options; track option.id) {
                    @let view = option.view;
                    <div
                      class="opt"
                      role="option"
                      tabindex="-1"
                      [id]="option.id"
                      [class.is-active]="activeId() === option.id"
                      [attr.aria-selected]="activeId() === option.id"
                      [attr.aria-label]="option.spoken"
                      (click)="choose(option)"
                      (keydown.enter)="choose(option)"
                      (mousemove)="hover(option.id)"
                    >
                      @switch (option.plate.kind) {
                        @case ('host') {
                          <span class="okey okey--host" aria-hidden="true"><app-icon name="server" /></span>
                        }
                        @case ('kb') {
                          <span class="okey okey--kb" aria-hidden="true"><span>KB</span><span>{{ option.plate.text }}</span></span>
                        }
                        @case ('file') {
                          <span class="ftype" [class.ftype--img]="option.plate.picture" aria-hidden="true">{{ option.plate.text }}</span>
                        }
                        @case ('sys') {
                          <span class="okey okey--sys" aria-hidden="true">{{ option.plate.text }}</span>
                        }
                        @default {
                          <span class="okey okey--comp" aria-hidden="true">{{ option.plate.text }}</span>
                        }
                      }
                      <span class="opt__main">
                        @if (option.host; as host) {
                          <span class="opt__host">@for (run of host.host; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}</span>
                          <span class="opt__sub">{{ host.before }} @for (name of host.place; track $index) {@if (!$first) { › }<b>{{ name }}</b>}</span>
                        } @else {
                          <span [class.opt__host]="view.mono" [class.opt__name]="!view.mono">
                            @for (run of view.title; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}
                            @if (view.hit.kind !== 'system') {
                              {{ ' ' }}<span class="sub">· {{ view.hit.record.kind === 'component' && view.hit.kind === 'component' ? (view.hit.record.parentComponentName ?? view.hit.record.systemName) : view.hit.record.name }}</span>
                            }
                          </span>
                          <span class="opt__sub">
                            @if (view.lead) {
                              {{ view.lead }}{{ ' ' }}<b>@for (run of view.snippet; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}</b>
                            } @else {
                              @for (run of view.snippet; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}
                            }
                          </span>
                        }
                      </span>
                      <span class="opt__end">
                        <span class="why" [class.why--close]="view.close">
                          @if (view.hit.exact) {
                            <span class="why__x">Exact</span>
                          }
                          <span class="why__v">{{ view.whyShort }}</span>
                        </span>
                      </span>
                    </div>
                  }
                </div>
              }
              <div
                class="qr__all"
                role="option"
                tabindex="-1"
                [id]="allId"
                [class.is-active]="activeId() === allId"
                [attr.aria-selected]="activeId() === allId"
                (click)="seeAll()"
                (keydown.enter)="seeAll()"
                (mousemove)="hover(allId)"
              >
                <app-icon name="arrow" />
                <span class="qr__all-q">{{ allText() }}</span>
                @if (activeId() === null || activeId() === allId) {
                  <span class="kbd" aria-hidden="true">Enter</span>
                }
              </div>
            </div>
          }
        </div>
      }
      <p class="sr-only" id="gq-hint">Quick results appear after 2 characters. Enter opens the Search page. Slash or Control K comes back here from anywhere.</p>
      <p class="sr-only" aria-live="polite">{{ live() }}</p>
    </form>
  `,
})
export class QuickSearch {
  private readonly search = inject(SearchService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly document = inject(DOCUMENT);
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');
  private readonly form = viewChild.required<ElementRef<HTMLFormElement>>('form');

  protected readonly maxQuery = MAX_QUERY;
  protected readonly allId = ALL_ID;

  protected readonly query = signal('');
  /** The query the answer (or failure) is for. */
  protected readonly searched = signal('');
  protected readonly answer = signal<QuickSearchResponse | null>(null);
  protected readonly failure = signal<string | null>(null);
  /** The list is open (once answered), until Escape, Tab, a choice or the focus leaving. */
  private readonly listOpen = signal(false);
  protected readonly activeId = signal<string | null>(null);
  protected readonly live = signal('');

  /** A phone (the sample's 700 px): the box opens as a full-screen sheet while it has the focus. */
  private readonly phone = signal(false);
  protected readonly sheet = signal(false);

  private timer: ReturnType<typeof setTimeout> | undefined;
  private sequence = 0;

  /** The answer shown is for what is in the box (not for text since changed). */
  private readonly current = computed(() => this.searched() === this.query().trim());

  protected readonly tooShort = computed(() => this.query().trim().length < MIN_QUICK);
  protected readonly placeholder = computed(() => (this.phone() && !this.sheet() ? 'Search' : 'Search systems, hosts, problems…'));

  protected readonly groups = computed<Group[]>(() => {
    const answer = this.answer();
    const q = this.searched();
    if (!answer) {
      return [];
    }

    const options = (key: Group['key'], hits: QuickSearchResponse['records']): Option[] =>
      hits.map((hit, index) => {
        const view = hitView(hit, q);
        return { id: `qr-${key}-${index}`, view, plate: keyPlate(hit), host: null, spoken: view.spoken };
      });
    const groups: Group[] = [
      { key: 'records', title: 'Systems and components', total: answer.recordsTotal, options: options('records', answer.records) },
      { key: 'knowledge', title: 'Knowledge entries', total: answer.knowledgeTotal, options: options('knowledge', answer.knowledge) },
      {
        key: 'hosts',
        title: 'Hosts',
        total: answer.hosts.length,
        options: answer.hosts.map((found, index) => {
          const host = hostView(found, q);
          return { id: `qr-hosts-${index}`, view: hitView(found.hit, q), plate: keyPlate(found.hit, true), host, spoken: host.spoken };
        }),
      },
      { key: 'attachments', title: 'Attachments', total: answer.attachmentsTotal, options: options('attachments', answer.attachments) },
    ];
    // A group with an exact match (a KB number, a host name) comes first, as exact matches do everywhere.
    const shown = groups.filter((group) => group.options.length > 0);
    return [...shown.filter((group) => group.options.some((option) => option.view.hit.exact)), ...shown.filter((group) => !group.options.some((option) => option.view.hit.exact))];
  });

  private readonly options = computed(() => this.groups().flatMap((group) => group.options));

  /** Every result is there; the Search page shows as many (archived ones aside). */
  protected readonly total = computed(() => {
    const answer = this.answer();
    return answer ? Math.max(answer.total, answer.records.length + answer.knowledge.length + answer.hosts.length + answer.attachments.length) : 0;
  });

  /** Every hit shown matched only a close spelling of what was typed. */
  protected readonly closeOnly = computed(() => this.options().length > 0 && this.options().every((option) => option.view.close));
  protected readonly closeWords = computed(() => closeSpellings(this.options().flatMap((option) => [...option.view.title, ...option.view.snippet])).slice(0, 3));

  protected readonly strip = computed(() => {
    const n = this.total();
    return this.failure() ? `Search for “${this.searched()}”` : n > 0 ? `${n} ${n === 1 ? 'result' : 'results'} for “${this.searched()}”` : `No results for “${this.searched()}”`;
  });

  protected readonly allText = computed(() => {
    const n = this.total();
    return n > 0 || this.failure() ? `See all ${n > 0 ? `${n} ` : ''}${n === 1 ? 'result' : 'results'} for “${this.searched()}”` : 'Search again, including archived records';
  });

  /** The dropdown shows: on a phone's sheet always (with tips under 2 characters), elsewhere once a search is answered. */
  protected readonly shown = computed(() => (this.sheet() && this.tooShort()) || (this.listOpen() && !this.tooShort() && (this.answer() !== null || this.failure() !== null)));
  protected readonly expanded = computed(() => this.shown() && !this.tooShort());

  constructor() {
    const phone = typeof matchMedia === 'function' ? matchMedia('(max-width: 700px)') : null;
    if (phone) {
      this.phone.set(phone.matches);
      const changed = (event: MediaQueryListEvent) => {
        this.phone.set(event.matches);
        this.sheet.set(event.matches && this.document.activeElement === this.box().nativeElement);
      };
      phone.addEventListener('change', changed);
      inject(DestroyRef).onDestroy(() => phone.removeEventListener('change', changed));
    }

    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      this.document.body.classList.remove('is-searching');
    });
    // The page behind a phone's sheet doesn't scroll.
    effect(() => this.document.body.classList.toggle('is-searching', this.sheet()));
  }

  /** "/" and Ctrl K (⌘ K) put the focus in the box, except while typing in a field or with a dialog open. */
  protected shortcut(event: KeyboardEvent): void {
    if (event.defaultPrevented || event.isComposing || typingIn(event.target) || this.document.querySelector('dialog[open]')) {
      return;
    }

    const slash = event.key === '/' && !event.ctrlKey && !event.metaKey && !event.altKey;
    // The key's place too, so Ctrl K works with any keyboard layout (Cyrillic, Greek).
    const k = (event.key === 'k' || event.key === 'K' || event.code === 'KeyK') && (event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey;
    if (slash || k) {
      // On a phone's Search page the top bar's box is left out; that page's own box takes the focus.
      const box = this.box().nativeElement;
      const target = box.getClientRects().length > 0 || !this.document.getElementById('q') ? box : this.document.getElementById('q') as HTMLInputElement;
      event.preventDefault();
      target.focus();
      target.select();
    }
  }

  protected outside(event: MouseEvent): void {
    if (!this.form().nativeElement.contains(event.target as Node)) {
      this.close();
    }
  }

  protected typed(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    // An answer on its way is for older text now: it is dropped, and nothing of the last one can be chosen.
    this.sequence++;
    this.activeId.set(null);
    this.schedule(QUICK_DELAY_MS);
  }

  protected focused(): void {
    this.sheet.set(this.phone());
    if (!this.tooShort()) {
      if (this.searched() === this.query().trim() && (this.answer() || this.failure())) {
        this.listOpen.set(true);
      } else {
        this.schedule(0);
      }
    }
  }

  protected blurred(event: FocusEvent): void {
    if (!this.form().nativeElement.contains(event.relatedTarget as Node | null)) {
      this.close();
      this.sheet.set(false);
    }
  }

  protected cancel(): void {
    this.close();
    this.sheet.set(false);
    this.box().nativeElement.blur();
  }

  protected key(event: KeyboardEvent): void {
    // Keys that pick and confirm a conversion (Japanese, Chinese) belong to the input method while it composes.
    if (event.isComposing || event.keyCode === 229) {
      return;
    }

    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp':
        event.preventDefault();
        if (!this.shown() && !this.tooShort()) {
          this.focused();
        }

        this.move(event.key === 'ArrowDown' ? 1 : -1);
        break;
      case 'Enter': {
        event.preventDefault();
        const active = this.activeId();
        const option = this.current() ? this.options().find((o) => o.id === active) : undefined;
        if (this.shown() && option) {
          this.choose(option);
        } else if (this.query().trim()) {
          this.seeAll();
        }

        break;
      }
      case 'Escape':
        event.preventDefault();
        event.stopPropagation();
        if (this.shown() && !this.tooShort()) {
          this.close();
        } else if (this.query()) {
          this.query.set('');
          this.schedule(0);
        } else {
          this.cancel();
        }

        break;
      case 'Tab':
        this.close();
        break;
    }
  }

  protected hover(id: string): void {
    if (this.current() && this.activeId() !== id) {
      this.activeId.set(id);
    }
  }

  protected choose(option: Option): void {
    // A row of an answer to older text (the box changed since) opens nothing; the new answer is on its way.
    if (!this.current()) {
      return;
    }

    const link = option.view.link;
    this.leave(`Opening ${option.view.hit.record.name}.`);
    void this.router.navigate([...link.commands], { fragment: link.fragment });
  }

  /** The Search page for what is in the box; with no results, the same search including archived records. */
  protected seeAll(): void {
    const q = this.query().trim();
    if (!q) {
      return;
    }

    const archived = this.searched() === q && this.answer() !== null && this.total() === 0;
    this.leave('');
    void this.router.navigate(['/search'], { queryParams: archived ? { q, archived: 'true' } : { q } });
  }

  protected retry(): void {
    this.schedule(0);
  }

  private leave(live: string): void {
    this.close();
    this.sheet.set(false);
    this.live.set(live);
    this.box().nativeElement.blur();
  }

  private close(): void {
    this.listOpen.set(false);
    this.activeId.set(null);
  }

  private schedule(ms: number): void {
    clearTimeout(this.timer);
    const q = this.query().trim();
    if (q.length < MIN_QUICK) {
      this.sequence++;
      this.answer.set(null);
      this.failure.set(null);
      this.searched.set('');
      this.close();
      this.live.set('');
      return;
    }

    this.timer = setTimeout(() => void this.pending.run(() => this.run(q)), ms);
  }

  private async run(q: string): Promise<void> {
    const ticket = ++this.sequence;
    try {
      const answer = await this.search.quick(q);
      if (ticket !== this.sequence || q !== this.query().trim()) {
        return;
      }

      this.searched.set(q);
      this.failure.set(null);
      this.answer.set(answer);
      this.activeId.set(null);
      this.listOpen.set(this.document.activeElement === this.box().nativeElement);
      const n = this.total();
      this.live.set(
        n === 0
          ? `Nothing matches ${q}.`
          : `${n} ${n === 1 ? 'result' : 'results'}: ${this.groups().map((g) => `${g.options.length} ${g.title.toLowerCase()}`).join(', ')}${answer.rebuilding ? '. Search is being rebuilt; results may be incomplete' : ''}. Use the up and down arrows to move through them, or press Enter for the Search page.`,
      );
    } catch (error) {
      if (ticket === this.sequence && q === this.query().trim()) {
        this.searched.set(q);
        this.answer.set(null);
        this.failure.set(loadFailure(error));
        this.listOpen.set(this.document.activeElement === this.box().nativeElement);
      }
    }
  }

  private move(delta: 1 | -1): void {
    const ids = [...this.options().map((option) => option.id), ALL_ID];
    if (!this.shown() || this.tooShort() || !this.current()) {
      return;
    }

    const index = ids.indexOf(this.activeId() ?? '');
    const id = ids[index < 0 ? (delta > 0 ? 0 : ids.length - 1) : (index + delta + ids.length) % ids.length]!;
    this.activeId.set(id);
    afterNextRender(() => this.document.getElementById(id)?.scrollIntoView?.({ block: 'nearest' }), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/search/search.service.ts`:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type QuickSearchResponse, type SearchResponse } from '../api/types';
import { type SearchState, requestParams } from './search-state';

/**
 * Search's reads that aren't a page's own resource (the Search page reads its results with `httpResource`): the top
 * bar's quick results, and how many results a search would have, for "2 results without it".
 */
@Injectable({ providedIn: 'root' })
export class SearchService {
  private readonly http = inject(HttpClient);

  /** `GET search/quick`: up to three of each group, and the totals. */
  quick(q: string): Promise<QuickSearchResponse> {
    return firstValueFrom(this.http.get<QuickSearchResponse>(`${apiBase}/search/quick`, { params: { q } }));
  }

  /** How many results a search has (one hit asked for). */
  async total(state: SearchState): Promise<number> {
    const response = await firstValueFrom(this.http.get<SearchResponse>(`${apiBase}/search`, { params: requestParams({ ...state, page: 1 }, 1) }));
    return response.total;
  }
}
~~~~

Create `client/src/styles/search.css`:

~~~~css
/* =====================================================================
   SUB-PROJECT 4: SEARCH (docs/design-samples/sub-project-4/quick-results.html and search-page.html, approved
   2026-10-07). The top bar's search box and its quick results, the reason stamp, and the Search page: its query bar,
   filters with counts, applied filters, results, the empty page's legend, no results and the rebuild notice. Ported
   from the samples' own block; the Search page's result list is .hits (the record picker's .results is a box of its
   own), and the samples' chrome (address bar, phone frame) is left out.
   ===================================================================== */
/* ---------------------------------------------------------------------
   THE TOP BAR'S SEARCH BOX (Direction A), now a combobox
   --------------------------------------------------------------------- */
.gsearch { position: relative; flex: 1 1 auto; max-width: var(--search-w); min-width: 0; }
.gsearch__bar { position: relative; display: flex; align-items: center; gap: var(--s-2); }
.gsearch__field { position: relative; flex: 1 1 auto; min-width: 0; }
.gsearch__field > app-icon .ico { position: absolute; left: var(--s-3); top: 50%; transform: translateY(-50%); color: var(--c-steel); pointer-events: none; }
.gsearch input {
  width: 100%; height: var(--control-h);
  padding: 0 var(--s-8) 0 var(--s-8);
  background: var(--c-raised); color: var(--c-ink);
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1);
  font-size: var(--fs-md);
}
.gsearch input::placeholder { color: var(--c-steel); }
.gsearch input::-webkit-search-cancel-button { -webkit-appearance: none; appearance: none; }
.gsearch input:hover { border-color: var(--c-ink); }
.gsearch input:focus { outline: var(--line-2) solid transparent; border-color: var(--c-focus); box-shadow: 0 0 0 var(--line) var(--c-focus), var(--ring); }
.gsearch__field > .kbd { position: absolute; right: var(--s-2); top: 50%; transform: translateY(-50%); pointer-events: none; }
.gsearch input:focus ~ .kbd { display: none; }
/* Drawn until the box itself has loaded (the shell's @defer placeholder) */
.gsearch__ghost { display: flex; align-items: center; height: var(--control-h); padding: 0 var(--s-8); background: var(--c-raised); color: var(--c-steel); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); font-size: var(--fs-md); white-space: nowrap; overflow: hidden; }
.qr .opt__sub { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.qr.is-close-all .why--close .why__v::after { content: none; }
.gsearch__cancel { display: none; }
.topbar .theme, .topbar .user, .topbar > .btn { flex: none; }
.kbd {
  display: inline-block; min-width: var(--s-6); text-align: center;
  font: 500 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel);
  padding: var(--s-1) var(--s-1); border: var(--line) solid var(--c-steel);
  border-bottom-width: var(--line-2); border-radius: var(--r-1); background: var(--c-panel);
}

/* ---------------------------------------------------------------------
   QUICK RESULTS: the record picker's register (2c), under the top bar.
   A strip, then one group per kind with its count, one row per match with
   the key plate that says what it is, and the reason it matched; the last
   row always opens the Search page.
   --------------------------------------------------------------------- */
.qr {
  position: absolute; z-index: 20; top: calc(var(--control-h) + var(--s-1)); left: 0;
  width: max(100%, min(var(--qr-w), calc(100vw - var(--rail-w) - var(--s-6) * 2)));
  max-height: calc(100vh - var(--topbar-h) - var(--s-7));
  display: flex; flex-direction: column;
  background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2);
  box-shadow: var(--sh-pop); overflow: hidden;
}
.qr[hidden] { display: none; }
.qr__note {
  display: flex; align-items: center; gap: var(--s-2); padding: var(--s-2) var(--s-4);
  background: var(--c-amber-soft); border-bottom: var(--line) solid var(--c-amber-line);
  font-size: var(--fs-sm); color: var(--c-ink);
}
.qr__note::before, .qr__close::before { content: ""; flex: none; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
.qr__close { display: flex; align-items: center; gap: var(--s-2); padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
.qr__close::before { background: transparent; border: var(--line) dashed var(--c-amber-line); }
.ogroup__of { font: 400 var(--fs-xs)/1 var(--f-body); letter-spacing: 0; text-transform: none; color: var(--c-steel); }
.ogroup:last-of-type .opt:last-child { border-bottom: 0; }
.opt__name .sub { color: var(--c-steel); font-weight: 400; }
.opt__host .sub { font: 400 var(--fs-sm)/1.3 var(--f-body); color: var(--c-steel); }
.opt__sub { font-size: var(--fs-sm); color: var(--c-steel); line-height: 1.35; overflow-wrap: anywhere; }
.opt__sub .mono { font-size: var(--fs-mono-sm); color: var(--c-ink); }

/* Key plates: what a row is, before you read it */
.okey { display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md); border-radius: var(--r-1); flex: none; }
.okey--kb { display: grid; grid-template-rows: auto 1fr; place-items: stretch; overflow: hidden; border: var(--line-2) solid var(--c-plate-edge); background: var(--c-raised); }
.okey--kb > span:first-child { display: grid; place-items: center; background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.25 var(--f-label); letter-spacing: var(--tracking-wide); }
.okey--kb > span + span { display: grid; place-items: center; font: 500 var(--fs-3xs)/1 var(--f-mono); color: var(--c-ink); }
.okey.is-archived { background-color: var(--c-raised); color: var(--c-ink); border: var(--line) solid var(--c-steel); background-image: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), transparent var(--line-2) var(--hatch)); }

/* The last row: the Search page, always one Enter away */
.qr__all {
  display: flex; align-items: center; gap: var(--s-2); flex: none;
  padding: var(--s-2) var(--s-4); min-height: var(--control-h-lg);
  background: var(--c-panel); border-top: var(--line-2) solid var(--c-plate-edge);
  font-size: var(--fs-md); font-weight: 600; color: var(--c-link); cursor: pointer;
}
.qr__all .ico { color: var(--c-link); }
.qr__all:hover { background: var(--c-row-hover); }
.qr__all.is-active { background: var(--c-link-soft); box-shadow: inset var(--s-1) 0 0 var(--c-amber); }
.qr__all .kbd { margin-left: auto; }
.qr__all-q { overflow-wrap: anywhere; }

.qr__empty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2) var(--s-4); padding: var(--s-5) var(--s-4); }
.qr__empty .slot { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-xl); }
.qr__empty strong { display: block; font-size: var(--fs-md); overflow-wrap: anywhere; }
.qr__empty p { font-size: var(--fs-sm); color: var(--c-steel); }
.qr__empty p + p { margin-top: var(--s-2); }
.qr__tips { padding: var(--s-4); display: flex; flex-direction: column; gap: var(--s-2); font-size: var(--fs-sm); color: var(--c-steel); }
.qr__tips strong { color: var(--c-ink); font-size: var(--fs-md); }

/* ---------------------------------------------------------------------
   THE REASON: why a hit is here. A stamped tag: solid when the words
   matched as typed, dashed when a close spelling matched, and a dark key
   when a host name, IP address, KB number or thumbprint matched exactly
   (those always come first). Marks follow the same rule.
   --------------------------------------------------------------------- */
.why {
  display: inline-flex; align-items: stretch; max-width: 100%; vertical-align: middle;
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden;
  font: 600 var(--fs-xs)/1.3 var(--f-body); color: var(--c-ink); text-align: left;
}
.why > span { padding: var(--s-0) var(--s-2); }
.why__x {
  display: flex; align-items: center; background: var(--c-block); color: var(--c-on-block);
  font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
}
.why__v { min-width: 0; overflow-wrap: break-word; }
.why--close { border-style: dashed; }
.why--close .why__v::after { content: " · close spelling"; font-weight: 400; color: var(--c-steel); }
mark.is-close { box-shadow: none; text-decoration: underline dashed var(--c-amber-line) var(--line-2); text-underline-offset: 3px; }
.opt mark, .why mark { padding: 0; }

/* ---------------------------------------------------------------------
   THE SEARCH PAGE (Direction A's screen 4, extended)
   --------------------------------------------------------------------- */
.qbar { display: flex; flex-direction: column; gap: var(--s-3); }
.qbar__input { position: relative; max-width: 100%; }
.qbar__input > app-icon .ico { position: absolute; left: var(--s-4); top: 50%; transform: translateY(-50%); color: var(--c-steel); width: var(--icon-md); height: var(--icon-md); pointer-events: none; }
.qbar__input input {
  width: 100%; height: var(--control-h-lg); padding: 0 var(--s-9) 0 calc(var(--s-8) + var(--s-2));
  font-size: var(--fs-lg); color: var(--c-ink);
  background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2);
}
.qbar__input input::-webkit-search-cancel-button { -webkit-appearance: none; appearance: none; }
.qbar__input input::placeholder { color: var(--c-steel); }
.qbar__input input:focus { outline: var(--line-2) solid transparent; border-color: var(--c-focus); box-shadow: var(--ring); }
.qbar__clear {
  position: absolute; right: var(--s-2); top: 50%; transform: translateY(-50%);
  display: grid; place-items: center; width: var(--control-h); height: var(--control-h);
  border: 0; border-radius: var(--r-1); background: transparent; color: var(--c-steel);
}
.qbar__clear:hover { color: var(--c-ink); background: var(--c-row-hover); }
.qbar__meta { display: flex; flex-wrap: wrap; gap: var(--s-2) var(--s-4); align-items: center; font-size: var(--fs-md); }
.qbar__meta .end { margin-left: auto; display: flex; gap: var(--s-3); align-items: center; flex-wrap: wrap; }
.qbar__said { min-width: 0; overflow-wrap: anywhere; }
.qbar__said .tok { font: 500 var(--fs-mono)/1 var(--f-mono); }

.search-layout { display: grid; grid-template-columns: var(--filters-w) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
.search-layout.is-solo { grid-template-columns: minmax(0, 1fr); }
.search-main { display: flex; flex-direction: column; gap: var(--s-3); min-width: 0; }
.filters { background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-2); min-width: 0; }
.filters > summary { display: none; }
.filters__head { display: flex; align-items: center; justify-content: space-between; padding: var(--s-3) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); border-radius: var(--r-2) var(--r-2) 0 0; }
.fgroup { padding: var(--s-3) var(--s-4) var(--s-4); border: 0; border-bottom: var(--line) solid var(--c-hairline); margin: 0; min-width: 0; display: flex; flex-direction: column; gap: var(--s-2); }
.fgroup:last-child { border-bottom: 0; }
.fgroup legend { float: left; width: 100%; padding: 0; margin-bottom: var(--s-2); }
.fgroup legend + * { clear: both; }
.fopt { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-2); align-items: center; font-size: var(--fs-md); cursor: pointer; }
.fopt input { width: var(--icon-sm); height: var(--icon-sm); margin: 0; accent-color: var(--c-link); }
.fopt .n { font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
.fopt--zero { color: var(--c-steel); }
.fgroup .switch { height: auto; align-items: flex-start; }
.fgroup .switch__txt { display: flex; flex-direction: column; gap: var(--s-0); }
.fgroup .switch__txt small { font-size: var(--fs-sm); color: var(--c-steel); font-weight: 400; }

/* Applied filters, each one a chip that removes itself */
.applied { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-sm); color: var(--c-steel); }
.fchip {
  display: inline-flex; align-items: stretch; height: var(--control-h-sm); padding: 0; overflow: hidden;
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink);
  font-size: var(--fs-sm); font-weight: 500; white-space: nowrap; max-width: 100%;
}
.fchip > span { display: flex; align-items: center; padding: 0 var(--s-2); }
.fchip__k { background: var(--c-panel); border-right: var(--line) solid var(--c-hairline); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.fchip__v { min-width: 0; overflow: hidden; text-overflow: ellipsis; }
.fchip__x { padding-left: 0 !important; color: var(--c-steel); }
.fchip:hover { border-color: var(--c-ink); }
.fchip:hover .fchip__x { color: var(--c-ink); }
.fchip:focus-visible { outline-offset: var(--line-2); }

/* The results (Direction A) */
.hits > li { position: relative; padding: var(--s-4) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-1) var(--s-4); }
.hits > li:last-child { border-bottom: 0; }
.hits > li.is-archived { padding-left: calc(var(--s-5) + var(--s-3)); }
.hits > li.is-archived::before { content: ""; position: absolute; left: 0; top: 0; bottom: 0; width: var(--s-3); border-right: var(--line) solid var(--c-hairline-strong); background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line-2), transparent var(--line-2) var(--hatch)); }
.result__kind { display: flex; gap: var(--s-2); align-items: center; flex-wrap: wrap; }
.ktag { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-2); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); }
.ptag { display: inline-flex; align-items: stretch; border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; vertical-align: middle; flex: none; }
.ptag > span:first-child { background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; padding: 0 var(--s-1); display: flex; align-items: center; }
.ptag > span + span { font: 500 var(--fs-mono-sm)/1 var(--f-mono); padding: var(--s-1) var(--s-1); background: var(--c-raised); color: var(--c-ink); }
.result__title { grid-column: 1; font-size: var(--fs-lg); font-weight: 600; line-height: 1.3; margin-top: var(--s-1); overflow-wrap: anywhere; }
.result__title a { color: var(--c-link); text-decoration: none; }
.result__title a:hover { text-decoration: underline; }
.result__title .mono { font-size: var(--fs-md); }
.result__loc { grid-column: 1; font-size: var(--fs-sm); color: var(--c-steel); display: flex; flex-wrap: wrap; gap: var(--s-1); align-items: center; }
.result__snip { grid-column: 1; font-size: var(--fs-md); max-width: var(--prose-w); margin-top: var(--s-1); overflow-wrap: anywhere; }
.result__also { grid-column: 1; font-size: var(--fs-sm); color: var(--c-steel); }
.result__why { grid-column: 2; grid-row: 1 / span 5; align-self: start; text-align: right; display: flex; flex-direction: column; gap: var(--s-1); align-items: flex-end; font-size: var(--fs-xs); color: var(--c-steel); max-width: var(--why-w); }
.rank { display: flex; gap: var(--s-0); }
.rank i { width: var(--s-2); height: var(--s-3); background: var(--c-hairline); }
.rank i.on { background: var(--c-ink); }
.arch-tag { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }

.clsfilter button:disabled { opacity: 0.5; cursor: default; }
.clsfilter button:disabled:hover { border-color: var(--c-steel); }
.hits.is-close-all .why--close .why__v::after { content: none; }

/* Panel foot: where you are, and the pages */
.sfoot { display: flex; align-items: center; justify-content: space-between; gap: var(--s-3); flex-wrap: wrap; }

/* The empty page: a legend plate of what search understands */
.legend { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); min-width: 0; }
.legend__head { display: flex; align-items: baseline; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-4) var(--s-5); border-bottom: var(--line-2) solid var(--c-plate-edge); }
.legend__head h2 { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.legend__head p { font-size: var(--fs-sm); color: var(--c-steel); }
.legend__rows > li { display: grid; grid-template-columns: var(--legend-k) minmax(0, 1fr) minmax(0, 1.1fr); gap: var(--s-2) var(--s-5); align-items: center; padding: var(--s-3) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); }
.legend__rows > li:last-child { border-bottom: 0; }
.legend__k { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.legend__ex { display: flex; gap: var(--s-2); flex-wrap: wrap; }
.legend__note { font-size: var(--fs-sm); color: var(--c-steel); }
.tryq {
  display: inline-flex; align-items: center; height: var(--control-h-sm); padding: 0 var(--s-2);
  border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-panel); color: var(--c-ink);
  font: 500 var(--fs-mono)/1 var(--f-mono); white-space: nowrap;
}
.tryq:hover { border-color: var(--c-ink); background: var(--c-row-hover); }
.legend__foot { display: flex; flex-wrap: wrap; gap: var(--s-2) var(--s-5); padding: var(--s-3) var(--s-5); background: var(--c-panel); border-top: var(--line-2) solid var(--c-plate-edge); border-radius: 0 0 var(--r-2) var(--r-2); font-size: var(--fs-sm); color: var(--c-steel); }
.legend__foot .tryq { height: auto; padding: var(--s-1) var(--s-2); margin-right: var(--s-1); }

/* No results: what to try, from what this search had */
.nores { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4) var(--s-5); align-items: start; padding: var(--s-8) var(--s-6); }
.nores__body { display: flex; flex-direction: column; gap: var(--s-3); max-width: var(--empty-w); min-width: 0; }
.nores h3 { font: 700 var(--fs-xl)/1.1 var(--f-label); letter-spacing: 0.005em; overflow-wrap: anywhere; }
.nores p { font-size: var(--fs-md); color: var(--c-steel); }
.tries { display: flex; flex-direction: column; border-top: var(--line) solid var(--c-hairline); }
.tries > li { display: grid; grid-template-columns: var(--s-2) minmax(0, 1fr); column-gap: var(--s-3) !important; gap: var(--s-2); align-items: start; padding: var(--s-2) 0; border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-md); }
.tries__n { width: var(--s-2); height: var(--s-2); margin-top: calc(var(--s-2) - var(--line)); background: var(--c-steel); }
.tries__body { display: flex; flex-direction: column; gap: var(--s-1); align-items: flex-start; min-width: 0; }
.tries__body .applied { color: var(--c-ink); }
.tries .hint { font-size: var(--fs-sm); color: var(--c-steel); }

/* Notice plate (2b) for the rebuild */
.notice__slot--sm { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-xl); }
.notice--warn .notice__slot { background: var(--c-raised); }

/* ---------------------------------------------------------------------
   RESPONSIVE
   --------------------------------------------------------------------- */
@media (max-width: 1100px) {
  .legend__rows > li { grid-template-columns: minmax(0, 1fr) minmax(0, 1.4fr); }
  .legend__note { grid-column: 1 / -1; }
}
@media (max-width: 900px) {
  .search-layout { grid-template-columns: minmax(0, 1fr); gap: var(--s-4); }
  .filters > summary { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); padding: var(--s-3) var(--s-4); cursor: pointer; font-weight: 600; list-style: none; }
  .filters > summary::-webkit-details-marker { display: none; }
  .filters > summary .ico { transition: transform var(--dur) var(--ease); }
  .filters[open] > summary .ico:last-child { transform: rotate(180deg); }
  .filters[open] > summary { border-bottom: var(--line) solid var(--c-hairline); }
  .filters__head { display: none; }
  .filters__body { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .filters__body .fgroup { border-right: var(--line) solid var(--c-hairline); }
  .filters__body .fgroup:nth-child(2n) { border-right: 0; }
  .filters__foot { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2); padding: var(--s-3) var(--s-4); background: var(--c-panel); border-top: var(--line) solid var(--c-hairline); }
}
@media (min-width: 901px) { .filters__foot { display: none; } }
@media (max-width: 700px) {
  .gsearch__field > .kbd { display: none; }
  .gsearch input { padding-right: var(--s-3); padding-left: var(--s-7); }
  .gsearch__ghost { padding-left: var(--s-7); }
  .gsearch__field > app-icon .ico { left: var(--s-2); }
  .topbar .gsearch { max-width: none; }
  .hits > li { grid-template-columns: minmax(0, 1fr); padding: var(--s-4); }
  .hits > li.is-archived { padding-left: calc(var(--s-4) + var(--s-3)); }
  .result__why { grid-column: 1; grid-row: auto; text-align: left; align-items: center; flex-direction: row; max-width: none; flex-wrap: wrap; gap: var(--s-2); }
  .result__why .rank { order: 2; }
  .qbar__meta .end { margin-left: 0; width: 100%; justify-content: space-between; }
  .legend__rows > li { grid-template-columns: minmax(0, 1fr); gap: var(--s-2); padding: var(--s-3) var(--s-4); }
  .legend__head, .legend__foot { padding-left: var(--s-4); padding-right: var(--s-4); }
  .nores { grid-template-columns: minmax(0, 1fr); padding: var(--s-6) var(--s-4); }
  .filters__body { grid-template-columns: minmax(0, 1fr); }
  .filters__body .fgroup { border-right: 0; }
  .sfoot { flex-direction: column-reverse; align-items: stretch; }
  .sfoot .pager { justify-content: space-between; }

  /* On a phone the box opens as a full-screen sheet: the field on top with
     Cancel, the results below, "See all results" fixed at the bottom. */
  .topbar:has(.gsearch.is-sheet) { z-index: 100; }
  .gsearch.is-sheet { position: fixed; inset: 0; z-index: 100; max-width: none; display: flex; flex-direction: column; background: var(--c-bg); }
  .gsearch.is-sheet .gsearch__bar { flex: none; padding: var(--s-2) var(--s-3); background: var(--c-panel); border-bottom: var(--line-2) solid var(--c-plate-edge); }
  .gsearch.is-sheet input { height: var(--control-h-lg); font-size: var(--fs-base); }
  .gsearch.is-sheet .gsearch__cancel { display: inline-flex; }
  .gsearch.is-sheet .qr, .gsearch.is-sheet .qr[hidden] { display: flex; position: static; flex: 1 1 auto; width: 100%; max-height: none; border: 0; border-radius: 0; box-shadow: none; background: var(--c-raised); }
  .gsearch.is-sheet .qr__all { padding-bottom: calc(var(--s-2) + env(safe-area-inset-bottom)); }
  .gsearch.is-sheet .qr__all .kbd { display: none; }
  .ogroup__k, .results__strip, .qr__note, .qr__close, .qr__all { padding-left: var(--s-3); padding-right: var(--s-3); }
  body.is-searching { overflow: hidden; }
}
@media (max-width: 520px) {
  .notice__k { flex-direction: row; justify-content: flex-start; border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); }
}
@media (forced-colors: active) {
  .why__x, .okey--sys, .okey--kb > span:first-child, .ptag > span:first-child, .fchip__k { forced-color-adjust: none; background: CanvasText; color: Canvas; }
  .why--close, .okey--host { border-style: dashed; }
  mark.is-close { text-decoration-color: CanvasText; }
  .opt.is-active, .qr__all.is-active { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
  .rank i { forced-color-adjust: none; background: Canvas; outline: var(--line) solid GrayText; }
  .rank i.on { background: CanvasText; outline: 0; }
  .qr__note::before, .qr__close::before { forced-color-adjust: none; background: CanvasText; }
  .hits > li.is-archived::before { forced-color-adjust: none; background: repeating-linear-gradient(-45deg, GrayText 0 var(--line-2), Canvas var(--line-2) var(--hatch)); }
}
.qr__list { display: flex; flex-direction: column; min-height: 0; flex: 1 1 auto; overflow-y: auto; overscroll-behavior: contain; scroll-padding-bottom: var(--control-h-lg); }
.qr__list > .qr__all { position: sticky; bottom: 0; margin-top: auto; z-index: 1; }
@media (max-width: 700px) {
  .qr .opt__sub { white-space: normal; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; }
}
/* On a phone the box gets its own full-width row under the top bar's controls */
@media (max-width: 520px) {
  .topbar { height: auto; flex-wrap: wrap; row-gap: var(--s-2); padding-top: var(--s-2); padding-bottom: var(--s-3); }
  .topbar .gsearch { order: 2; flex: 1 1 100%; }
  .topbar .gsearch.is-sheet { order: 0; }
  /* The Search page has its own box; the top bar's would be a second one */
  .on-search-page .topbar .gsearch:not(.is-sheet) { display: none; }
}

~~~~

- [ ] **Step 4: Run the tests, lint and the build, and see them pass**

The build's checks pass with no budget warning: the box loads just after the frame (`@defer`).

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  714 passed (714)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/search/quick-search.ts client/src/app/search/search.service.ts client/src/app/shell/shell.ts client/src/styles.css client/src/styles/search.css client/src/styles/tokens.css
git add client/src/app/search/quick-search.spec.ts client/src/app/shell/shell.spec.ts
git commit -q -F - <<'EOF'
feat(client): the top bar's search box and its quick results: "/" and Ctrl K, grouped results by keyboard, the Search page one Enter away, a sheet on a phone

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: The Search page

Decisions 68, 69 and 70. `SearchPage` at `/search` (the rail's Search item), the query in the browser's title,
`pageSizes.search`, and a pager without rows per page that leaves the focus to the page.

**Files:**
- Create: `client/src/app/search/search-page.html`, `client/src/app/search/search-page.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/preferences/preferences.service.ts`, `client/src/app/shared/pager.ts`, `client/src/app/title-strategy.ts`
- Test: `client/src/app/search/search-page.spec.ts`, `client/src/app/shared/pager.spec.ts`, `client/src/app/title-strategy.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/shared/pager.spec.ts`, replace:

~~~~ts
  readonly total = signal(11);
}

describe('Pager', () => {
  async function render(page: number, size: number, total: number) {
    const fixture = TestBed.createComponent(Host);
~~~~

with:

~~~~ts
  readonly total = signal(11);
}

@Component({
  imports: [Pager],
  template: `<app-pager label="Result pages" [sizeChoice]="false" [keepFocus]="false" [page]="page()" [pageSize]="10" [total]="30" (pageChange)="page.set($event)" />`,
})
class Bare {
  readonly page = signal(1);
}

describe('Pager', () => {
  async function render(page: number, size: number, total: number) {
    const fixture = TestBed.createComponent(Host);
~~~~

In `client/src/app/shared/pager.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('nav')?.getAttribute('aria-label')).toBe('Pages');
  });

  it('moves to the page chosen and keeps focus on it', async () => {
    const fixture = await render(1, 10, 11);
    const page = fixture.nativeElement as HTMLElement;
~~~~

with:

~~~~ts
    expect(page.querySelector('nav')?.getAttribute('aria-label')).toBe('Pages');
  });

  it('can leave out rows per page, and leave the focus to the screen', async () => {
    const fixture = TestBed.createComponent(Bare);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const next = page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!;
    next.focus();

    next.click();
    await fixture.whenStable();

    expect(page.querySelector('select, .reg__foot')).toBeNull();
    expect(page.querySelector('nav')?.getAttribute('aria-label')).toBe('Result pages');
    expect(fixture.componentInstance.page()).toBe(2);
    expect(page.querySelector('.pager__pos')?.textContent).toBe('11–20 of 30');
    expect(document.activeElement).not.toBe(page.querySelector('[aria-current="page"]'));
  });

  it('moves to the page chosen and keeps focus on it', async () => {
    const fixture = await render(1, 10, 11);
    const page = fixture.nativeElement as HTMLElement;
~~~~

In `client/src/app/title-strategy.spec.ts`, replace:

~~~~ts
        provideRouter([
          { path: 'systems', component: Blank, title: 'Systems' },
          { path: 'untitled', component: Blank },
        ]),
        { provide: TitleStrategy, useClass: VitalsTitleStrategy },
      ],
~~~~

with:

~~~~ts
        provideRouter([
          { path: 'systems', component: Blank, title: 'Systems' },
          { path: 'untitled', component: Blank },
          { path: 'search', component: Blank, title: 'Search', data: { titleQuery: 'q' } },
        ]),
        { provide: TitleStrategy, useClass: VitalsTitleStrategy },
      ],
~~~~

In `client/src/app/title-strategy.spec.ts`, replace:

~~~~ts
    expect(TestBed.inject(Title).getTitle()).toBe('Systems · VITALS');
  });

  it('is just the app’s name on a screen without one', async () => {
    const harness = await RouterTestingHarness.create();

~~~~

with:

~~~~ts
    expect(TestBed.inject(Title).getTitle()).toBe('Systems · VITALS');
  });

  it('puts what was searched for first on the Search page', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/search?q=%20payroll%20%20-sftp%20');
    expect(TestBed.inject(Title).getTitle()).toBe('payroll -sftp · Search · VITALS');

    await harness.navigateByUrl('/search');
    expect(TestBed.inject(Title).getTitle()).toBe('Search · VITALS');

    await harness.navigateByUrl('/systems?q=payroll');
    expect(TestBed.inject(Title).getTitle()).toBe('Systems · VITALS');
  });

  it('is just the app’s name on a screen without one', async () => {
    const harness = await RouterTestingHarness.create();

~~~~

Create `client/src/app/search/search-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { SearchResponse } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { SearchPage } from './search-page';
import { FEED, FEED_ID, HARBOR, HARBOR_ALIAS, HARBOR_TYPO, HOSTILE, KB31, NO_COUNTS, PEOPLE, RUNBOOK_PAGE, SERVER, VENDED_TEMPLATE, searchResponse } from './testing';

describe('the Search page', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'search', component: SearchPage }]),
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /**
   * Lets a navigation or an answer take effect. (Not whenStable: the page isn't stable while a search is on its way,
   * and these tests answer each search themselves.)
   */
  async function step(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  async function open(url: string) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    await step();
    return { harness, page: harness.fixture.nativeElement as HTMLElement };
  }

  function search(check: (request: TestRequest['request']) => boolean = (r) => r.params.get('pageSize') !== '1'): TestRequest {
    return http.expectOne((r) => r.url === '/api/v1/search' && check(r));
  }

  async function answer(harness: RouterTestingHarness, response: SearchResponse, check?: (request: TestRequest['request']) => boolean): Promise<HTMLElement> {
    search(check).flush(response);
    await step();
    return harness.fixture.nativeElement as HTMLElement;
  }

  it('says what search understands, with searches to try, before anything is searched for', async () => {
    const { page } = await open('/search');

    http.expectNone((r) => r.url === '/api/v1/search');
    expect(page.querySelector('h1')?.textContent).toBe('Search');
    expect(page.querySelector('h1')?.hasAttribute('data-focus')).toBe(true);
    expect(page.querySelector<HTMLInputElement>('#q')?.placeholder).toBe('A name, host name, IP address, KB number, or words from a problem');
    expect(words(page.querySelector('.legend__head'))).toBe('What you can search for Every system, component, knowledge entry and attached file. Archived records only when you ask.');
    expect([...page.querySelectorAll('.legend__k')].map((k) => k.textContent)).toEqual(['Names and aliases', 'Host names and IP addresses', 'KB numbers', 'Words from a problem', 'Text inside attached files']);
    expect(page.querySelector('.filters, .hits')).toBeNull();

    page.querySelector<HTMLButtonElement>('.legend__foot .tryq')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=%22session%20expired%22');
    search((r) => r.params.get('q') === '"session expired"').flush(searchResponse([]));
  });

  it('searches for what the URL says and shows each hit’s source, snippet and why it ranked', async () => {
    const { harness } = await open('/search?q=payroll&kind=knowledgeEntry&kind=component&class=A&archived=true&page=1');
    const request = search();
    expect(request.request.params.getAll('kind')).toEqual(['knowledgeEntry', 'component']);
    expect([request.request.params.get('q'), request.request.params.get('class'), request.request.params.get('archived'), request.request.params.get('page'), request.request.params.get('pageSize')]).toEqual([
      'payroll',
      'A',
      'true',
      '1',
      '25',
    ]);
    request.flush(searchResponse([FEED, KB31, RUNBOOK_PAGE, SERVER, PEOPLE]));
    await step();
    const page = harness.fixture.nativeElement as HTMLElement;

    expect(page.querySelector<HTMLInputElement>('#q')?.value).toBe('payroll');
    expect(words(page.querySelector('.qbar__meta'))).toBe('Showing results for payroll , archived records included. 5 results Show 10 25 50 100');
    const rows = [...page.querySelectorAll('.hits > li')];
    expect(rows.map((row) => words(row.querySelector('.result__kind')))).toEqual(['Component', 'Knowledge entry KB 0031', 'Attachment Page 3', 'Server', 'System Archived']);
    expect(rows.map((row) => row.querySelector('.result__title')?.textContent?.replace(/\s+/g, ' ').trim())).toEqual([
      'Payroll export feed',
      'Payroll export fails with SFTP timeout, KB-0031',
      'harbor-payroll-runbook.pdf',
      'hrsql-p01.corp.riverton.example',
      'PeopleTrack',
    ]);
    expect(rows.map((row) => row.querySelector('a')?.getAttribute('href'))).toEqual([
      `/components/${FEED_ID}`,
      `/components/${FEED_ID}#kb-0031`,
      `/components/${FEED_ID}#sec-panel-attachments`,
      `/systems/${HARBOR.record.id}`,
      `/systems/${PEOPLE.record.id}`,
    ]);
    expect(words(rows[1]!.querySelector('.result__loc'))).toBe('Harbor HR Payroll export feed Knowledge entry');
    expect(words(rows[0]!.querySelector('.result__snip'))).toBe('Sends the payroll file from Harbor HR to the bank every night.');
    expect([...rows[0]!.querySelectorAll('.result__snip mark')].map((mark) => mark.textContent)).toEqual(['payroll']);
    expect(words(rows[1]!.querySelector('.result__why'))).toBe('Matched: Exact KB number Listed first');
    expect(words(rows[0]!.querySelector('.result__why'))).toBe('Matched: In short description');
    expect(rows[0]!.querySelectorAll('.rank i.on')).toHaveLength(3);
    expect(rows[4]!.classList).toContain('is-archived');
    expect(words(page.querySelector('.sfoot'))).toBe('Exact matches first, then by relevance 1–5 of 5');
  });

  it('says how it read the search: exact terms, close spellings, phrases and left-out words', async () => {
    const { harness, page } = await open('/search?q=kb31');
    await answer(harness, searchResponse([KB31]));
    expect(words(page.querySelector('.qbar__said'))).toBe('kb31 is a knowledge entry number, so KB-0031 comes first.');
    expect(page.querySelector('.qbar__said .tok')?.textContent).toBe('kb31');

    await harness.navigateByUrl('/search?q=hrsql-p01.corp.riverton.example');
    await step();
    await answer(harness, searchResponse([SERVER]));
    expect(words(page.querySelector('.qbar__said'))).toBe('hrsql-p01.corp.riverton.example is a host name, so exact matches come first.');

    await harness.navigateByUrl('/search?q=%22session%20expired%22%20-sftp');
    await step();
    const session = { ...KB31, exact: false, reason: 'KB title', title: 'Users stuck in a “Session expired” loop', snippet: 'Users stuck in a “<mark>Session</mark> <mark>expired</mark>” loop' };
    await answer(harness, searchResponse([session], { ignoredWords: 2 }));
    expect(page.querySelector('.qbar__said')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'Showing results for the phrase session expired, leaving out sftp. 2 words were left out: a search uses the first 16.',
    );
    expect([...page.querySelectorAll('.result__title mark')].map((mark) => mark.textContent)).toEqual(['Session expired']);

    await harness.navigateByUrl('/search?q=harbr');
    await step();
    await answer(harness, searchResponse([HARBOR_TYPO]));
    expect(page.querySelector('.qbar__said')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('No exact match for harbr. Showing close spellings: harbor. Search for exactly “harbr”');
    expect(page.querySelector('.hits')?.classList).toContain('is-close-all');
    expect(page.querySelector('.why')?.classList).toContain('why--close');
    expect(words(page.querySelector('.sfoot'))).toBe('Close spellings shown with a dashed line 1–1 of 1');

    page.querySelector<HTMLButtonElement>('.qbar__said .linkbtn')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=%22harbr%22');
    await answer(harness, searchResponse([]));
  });

  it('says what a system is also known as, and shows the API’s text as text', async () => {
    const { harness, page } = await open('/search?q=hris');
    await answer(harness, searchResponse([HARBOR_ALIAS, HOSTILE]));

    const rows = page.querySelectorAll('.hits > li');
    expect(words(rows[0]!.querySelector('.result__snip'))).toBe('Also known as HRIS');
    expect(rows[1]!.querySelector('img, script')).toBeNull();
    expect(rows[1]!.querySelector('.result__title')?.textContent?.trim()).toBe('<img src=x onerror=alert(1)>');
    expect(words(rows[1]!.querySelector('.result__snip'))).toBe('<img src=x onerror=alert(1)> payroll <script>alert(2)</script>');
  });

  it('shows the pages of one file as one result', async () => {
    const { harness, page } = await open('/search?q=cutover');
    const later = { ...RUNBOOK_PAGE, id: 'attachment:runbook:5', attachment: { ...RUNBOOK_PAGE.attachment!, page: 5 } };
    const last = { ...RUNBOOK_PAGE, id: 'attachment:runbook:8', attachment: { ...RUNBOOK_PAGE.attachment!, page: 8 } };
    await answer(harness, searchResponse([RUNBOOK_PAGE, FEED, later, last]));

    expect(page.querySelectorAll('.hits > li')).toHaveLength(2);
    expect(words(page.querySelector('.result__also'))).toBe('Also on pages 5 and 8');
  });

  it('lists the filters with their counts, and keeps the ones chosen in the URL', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED]));
    const router = TestBed.inject(Router);

    expect([...page.querySelectorAll('.fgroup legend')].map((legend) => legend.textContent)).toEqual(['Kind', 'System type', 'Class', 'Template', 'Owner', 'Environment', 'Archived']);
    expect([...page.querySelectorAll('.fgroup')][0]!.querySelectorAll('.fopt').length).toBe(5);
    expect(words(page.querySelector('.fopt'))).toBe('System 2');
    expect(page.querySelector('.fopt--zero')?.textContent?.trim()).toBe('Attachment0');
    expect([...page.querySelectorAll('.clsfilter button')].map((b) => [b.getAttribute('aria-label'), (b as HTMLButtonElement).disabled])).toEqual([
      ['Class A, 14 results', false],
      ['Class B, no results', true],
    ]);
    expect([...page.querySelectorAll('select[aria-label="Template"] option')].map((o) => o.textContent)).toEqual(['Any template', 'Vended System (3)']);
    expect(words(page.querySelector('.switch'))).toBe('Include archived 1 more result');
    expect(page.querySelector('.applied')).toBeNull();

    page.querySelectorAll<HTMLInputElement>('.fopt input')[3]!.click();
    await step();
    expect(router.url).toBe('/search?q=payroll&kind=knowledgeEntry');
    await answer(harness, searchResponse([KB31]));

    page.querySelector<HTMLButtonElement>('.clsfilter button')!.click();
    await step();
    expect(router.url).toBe('/search?q=payroll&kind=knowledgeEntry&class=A');
    await answer(harness, searchResponse([KB31]));
    expect(page.querySelector('.clsfilter button')?.getAttribute('aria-pressed')).toBe('true');

    const template = page.querySelector<HTMLSelectElement>('select[aria-label="Template"]')!;
    template.value = VENDED_TEMPLATE;
    template.dispatchEvent(new Event('change'));
    await step();
    expect(router.url).toBe(`/search?q=payroll&kind=knowledgeEntry&class=A&template=${VENDED_TEMPLATE}`);
    await answer(harness, searchResponse([KB31]));

    expect(words(page.querySelector('.applied'))).toBe('Filtered by Kind Knowledge entry Class Class A Template Vended System Clear all');
    expect(words(page.querySelector('.filters summary'))).toBe('Filters · 3 applied');
    page.querySelector<HTMLButtonElement>('.applied .fchip')!.click();
    await step();
    expect(router.url).toBe(`/search?q=payroll&class=A&template=${VENDED_TEMPLATE}`);
    await answer(harness, searchResponse([KB31]));
    await step();
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Remove filter Class: Class A');

    page.querySelector<HTMLButtonElement>('.switch')!.click();
    await step();
    expect(router.url).toBe(`/search?q=payroll&class=A&template=${VENDED_TEMPLATE}&archived=true`);
    await answer(harness, searchResponse([KB31]));
    expect(words(page.querySelector('.switch'))).toBe('Include archived Archived records are shown, hatched');

    page.querySelector<HTMLButtonElement>('.applied .linkbtn')!.click();
    await step();
    expect(router.url).toBe('/search?q=payroll&archived=true');
    await answer(harness, searchResponse([KB31]));
  });

  it('searches again from the box with the filters kept, from the first page, and clears everything', async () => {
    const { harness, page } = await open('/search?q=payroll&kind=field&page=2');
    await answer(harness, searchResponse([FEED], { total: 30, page: 2 }));
    const box = page.querySelector<HTMLInputElement>('#q')!;

    box.value = 'harbor';
    box.dispatchEvent(new Event('input'));
    page.querySelector('form.qbar')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=harbor&kind=field');
    await answer(harness, searchResponse([HARBOR]));

    page.querySelector<HTMLButtonElement>('.qbar__clear')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search');
    expect(document.activeElement).toBe(box);
    expect(page.querySelector('.legend')).not.toBeNull();
  });

  it('says what to try when nothing matches', async () => {
    const { harness, page } = await open('/search?q=peopletrack');
    await answer(harness, searchResponse([], { counts: { ...NO_COUNTS, archived: [{ value: 'active', label: 'Active', count: 0 }, { value: 'archived', label: 'Archived', count: 1 }] } }));

    expect(page.querySelector('.filters')).toBeNull();
    expect(page.querySelector('.search-layout')?.classList).toContain('is-solo');
    expect(words(page.querySelector('.nores h3'))).toBe('Nothing matches “peopletrack”');
    expect([...page.querySelectorAll('.tries strong')].map((s) => s.textContent)).toEqual(['Include archived records', 'Check the spelling']);
    expect(words(page.querySelector('.tries li'))).toBe('Include archived records 1 archived record matches. Show archived results');

    page.querySelector<HTMLButtonElement>('.tries .btn')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=peopletrack&archived=true');
    await answer(harness, searchResponse([PEOPLE]));
    await step();
    expect(document.activeElement?.id).toBe('res-h');
  });

  /** The one-hit searches that count what each filter leaves out: none, then without each filter in turn. */
  function counting(...without: string[]): TestRequest[] {
    return without.map((name) =>
      search((r) => r.params.get('pageSize') === '1' && (name === 'all' ? !r.params.has('kind') && !r.params.has('class') : !r.params.has(name) && r.params.has(name === 'kind' ? 'class' : 'kind'))),
    );
  }

  it('says how many results each filter leaves out when the filters leave nothing', async () => {
    const { harness, page } = await open('/search?q=payroll&kind=knowledgeEntry&class=B');
    await answer(harness, searchResponse([], { counts: { ...NO_COUNTS, kind: [{ value: 'knowledgeEntry', label: 'Knowledge entry', count: 0 }] } }));
    expect(words(page.querySelector('.tries li'))).toBe('Remove a filter Counting what each filter leaves out…');

    const [all, withoutKind, withoutClass] = await vi.waitFor(() => counting('all', 'kind', 'class'));
    expect(withoutClass!.request.params.getAll('kind')).toEqual(['knowledgeEntry']);
    all!.flush(searchResponse([], { total: 14 }));
    withoutKind!.flush(searchResponse([], { total: 0 }));
    withoutClass!.flush(searchResponse([], { total: 2 }));
    await step();

    expect(words(page.querySelector('.nores h3'))).toBe('Nothing matches “payroll” with these filters');
    expect(words(page.querySelector('.tries li'))).toBe('Remove a filter Class Class B 2 results without it');
    expect(page.querySelector('.tries .fchip')?.getAttribute('aria-label')).toBe('Remove filter Class: Class B, 2 results without it');

    page.querySelector<HTMLButtonElement>('.tries .fchip')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll&kind=knowledgeEntry');
    await answer(harness, searchResponse([KB31]));
    await step();
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Remove filter Kind: Knowledge entry');
  });

  it('says when no single filter is the reason, and never counts a failed count as nothing', async () => {
    const { harness, page } = await open('/search?q=payroll%20export%20timeout%20bank&kind=knowledgeEntry&class=B');
    await answer(harness, searchResponse([]));
    const [all, withoutKind, withoutClass] = await vi.waitFor(() => counting('all', 'kind', 'class'));
    all!.flush(searchResponse([], { total: 14 }));
    withoutKind!.flush(searchResponse([], { total: 0 }));
    withoutClass!.flush({ title: 'Too many searches in a short time. Wait a moment and try again.' }, { status: 429, statusText: 'Too Many Requests' });
    await step();

    expect(words(page.querySelector('.tries li'))).toBe('Clear the filters VITALS couldn’t count what each filter leaves out. Without any, 14 results match. Clear all filters');
    expect(words([...page.querySelectorAll('.tries li')].find((li) => li.textContent?.includes('fewer')))).toBe(
      'Use fewer words A search of three words or more needs half of them to match, so fewer words find more. Try payroll or export or timeout .',
    );

    await harness.navigateByUrl('/search?q=payroll&kind=knowledgeEntry&class=B&page=1&owner=x');
    await step();
    await answer(harness, searchResponse([]));
    const [all2, ...rest] = await vi.waitFor(() => counting('all', 'kind', 'class'));
    all2!.flush(searchResponse([], { total: 14 }));
    rest.forEach((r) => r.flush(searchResponse([], { total: 0 })));
    search((r) => r.params.get('pageSize') === '1' && !r.params.has('owner')).flush(searchResponse([], { total: 0 }));
    await step();
    expect(words(page.querySelector('.tries li'))).toBe('Clear the filters No single filter is the reason. Without any, 14 results match. Clear all filters');
  });

  it('keeps showing what the results are for while a new search loads, and keeps an edit in the box when a filter changes', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED]));
    const box = page.querySelector<HTMLInputElement>('#q')!;

    await harness.navigateByUrl('/search?q=harbor');
    await step();
    expect(words(page.querySelector('.qbar__said'))).toBe('Showing results for payroll .');
    expect([...page.querySelectorAll('.result__snip mark')].map((mark) => mark.textContent)).toEqual(['payroll']);
    await answer(harness, searchResponse([HARBOR]));
    expect(words(page.querySelector('.qbar__said'))).toBe('Showing results for harbor .');

    box.value = 'harbor hr';
    box.dispatchEvent(new Event('input'));
    page.querySelectorAll<HTMLInputElement>('.fopt input')[0]!.click();
    await step();
    await answer(harness, searchResponse([HARBOR]));
    expect(box.value).toBe('harbor hr');
  });

  it('goes to the last page there is from a page past the end, or past the first 1,000 results', async () => {
    const { harness } = await open('/search?q=payroll&page=5');
    await answer(harness, searchResponse([], { total: 30, page: 5 }), (r) => r.params.get('page') === '5');
    await step();

    expect(TestBed.inject(Router).url).toBe('/search?q=payroll&page=2');
    await answer(harness, searchResponse([FEED], { total: 30, page: 2 }), (r) => r.params.get('page') === '2');

    await harness.navigateByUrl('/search?q=a&page=999');
    await step();
    await answer(harness, searchResponse([FEED], { total: 5_000, page: 40 }), (r) => r.params.get('page') === '40');
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=a&page=40');
    await answer(harness, searchResponse([FEED], { total: 5_000, page: 40 }), (r) => r.params.get('page') === '40');
    expect(words(harness.fixture.nativeElement.querySelector('.sfoot .pager__pos'))).toBe('976–1000 of 1000');
  });

  it('says when the index is being rebuilt, and searches again', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED], { rebuilding: true }));

    expect(words(page.querySelector('.notice'))).toBe(
      'Rebuilding Search is being rebuilt; results may be incomplete VITALS is reading every record, knowledge entry and attached file into this server’s search index again. Results fill in as it goes, usually within a few minutes. Saving and editing work as usual. Search again',
    );
    expect(page.querySelector('.notice')?.getAttribute('role')).toBe('status');
    page.querySelector<HTMLButtonElement>('.notice .btn')!.click();
    await step();
    await answer(harness, searchResponse([FEED]));
    expect(page.querySelector('.notice')).toBeNull();
  });

  it('pages through the results, the page size saved as a preference', async () => {
    const { harness, page } = await open('/search?q=payroll');
    await answer(harness, searchResponse([FEED], { total: 60 }));

    expect(words(page.querySelector('.sfoot .pager__pos'))).toBe('1–25 of 60');
    page.querySelector<HTMLButtonElement>('.sfoot [aria-label="Page 2"]')!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll&page=2');
    await answer(harness, searchResponse([HARBOR], { total: 60, page: 2 }), (r) => r.params.get('page') === '2');
    await step();
    expect(document.activeElement?.id).toBe('res-h');

    const size = page.querySelector<HTMLSelectElement>('select[aria-label="Results per page"]')!;
    size.value = '50';
    size.dispatchEvent(new Event('change'));
    await step();
    expect(setPageSize).toHaveBeenCalledWith('search', 50);
    expect(show).toHaveBeenCalledWith('Showing up to 50 results a page. Saved as your preference.');
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll');
    await answer(harness, searchResponse([HARBOR], { total: 60 }), (r) => r.params.get('pageSize') === '50' && r.params.get('page') === '1');
  });

  it('says only the first 1,000 results can be paged through', async () => {
    const { harness, page } = await open('/search?q=a');
    await answer(harness, searchResponse([FEED], { total: 1_234 }));

    expect(words(page.querySelector('.sfoot > span'))).toBe('Showing the first 1,000 of 1,234. Narrow the search to see the rest.');
    expect(words(page.querySelector('.sfoot .pager__pos'))).toBe('1–25 of 1000');
  });

  it('says when the search didn’t work, and tries again', async () => {
    const { harness, page } = await open('/search?q=payroll');
    search().flush({ title: 'Too many searches in a short time. Wait a moment and try again.' }, { status: 429, statusText: 'Too Many Requests' });
    await step();

    expect(words(page.querySelector('[role="alert"]'))).toBe('The search didn’t work Too many searches in a short time. Wait a moment and try again. Your search is kept. Try again');
    page.querySelector<HTMLButtonElement>('[role="alert"] .btn')!.click();
    await step();
    await answer(harness, searchResponse([FEED]));
    expect(page.querySelectorAll('.hits > li')).toHaveLength(1);
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/search/search-page.spec.ts --include src/app/shared/pager.spec.ts --include src/app/title-strategy.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS2307: Cannot find module './search-page' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The page, its route and title, its preference and the pager**

In `client/src/app/app.routes.ts`, replace:

~~~~ts
        loadComponent: () => import('./knowledge/knowledge-entry-link').then((m) => m.KnowledgeEntryLink),
        title: 'Knowledge entry',
      },
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
~~~~

with:

~~~~ts
        loadComponent: () => import('./knowledge/knowledge-entry-link').then((m) => m.KnowledgeEntryLink),
        title: 'Knowledge entry',
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
~~~~

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
export type Theme = 'system' | 'light' | 'dark';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge';

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;
~~~~

with:

~~~~ts
export type Theme = 'system' | 'light' | 'dark';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge' | 'search';

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;
~~~~

In `client/src/app/shared/pager.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { Icon } from './icon';

~~~~

with:

~~~~ts
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { Icon } from './icon';

~~~~

In `client/src/app/shared/pager.ts`, replace:

~~~~ts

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
~~~~

with:

~~~~ts

/**
 * A register's foot: rows per page on the left, the position and the page buttons on the right (the 2a samples'
 * pager). Long runs of pages are shortened to the first, the last and the ones around the current page. A screen that
 * offers rows per page elsewhere (the Search page) shows the position and buttons alone, and may take the focus itself.
 */
@Component({
  selector: 'app-pager',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (sizeChoice()) {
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
        <ng-container *ngTemplateOutlet="nav" />
      </div>
    } @else {
      <ng-container *ngTemplateOutlet="nav" />
    }
    <ng-template #nav>
      <nav class="pager" [attr.aria-label]="label()">
        <span class="pager__pos">{{ position() }}</span>
        @if (pages() > 1) {
~~~~

In `client/src/app/shared/pager.ts`, replace:

~~~~ts
          </button>
        }
      </nav>
    </div>
  `,
  styles: `:host { display: block; } .pager__gap { padding: 0 var(--s-1); }`,
})
~~~~

with:

~~~~ts
          </button>
        }
      </nav>
    </ng-template>
  `,
  styles: `:host { display: block; } .pager__gap { padding: 0 var(--s-1); }`,
})
~~~~

In `client/src/app/shared/pager.ts`, replace:

~~~~ts
  /** The name of the page buttons' landmark. */
  readonly label = input('Pages');

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

~~~~

with:

~~~~ts
  /** The name of the page buttons' landmark. */
  readonly label = input('Pages');

  /** Rows per page, beside the pages (the lists), or not (the Search page has its own). */
  readonly sizeChoice = input(true);

  /** The pager keeps the focus after a page change; or the screen moves it (the Search page, to its results). */
  readonly keepFocus = input(true);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

~~~~

In `client/src/app/shared/pager.ts`, replace:

~~~~ts
   */
  protected go(page: number, pressed?: 'Previous page' | 'Next page'): void {
    this.pageChange.emit(page);
    afterNextRender(
      () => {
        const host = this.host.nativeElement;
~~~~

with:

~~~~ts
   */
  protected go(page: number, pressed?: 'Previous page' | 'Next page'): void {
    this.pageChange.emit(page);
    if (!this.keepFocus()) {
      return;
    }

    afterNextRender(
      () => {
        const host = this.host.nativeElement;
~~~~

In `client/src/app/title-strategy.ts`, replace:

~~~~ts

/**
 * A route's title is the screen's name ("Systems"), which the sign-in page also uses to say where the user goes back
 * to; the browser's title adds the app's ("Systems · VITALS").
 */
@Injectable({ providedIn: 'root' })
export class VitalsTitleStrategy extends TitleStrategy {
~~~~

with:

~~~~ts

/**
 * A route's title is the screen's name ("Systems"), which the sign-in page also uses to say where the user goes back
 * to; the browser's title adds the app's ("Systems · VITALS"). A screen whose data names a query parameter
 * (`titleQuery`, the Search page's `q`) puts what it holds first: "payroll · Search · VITALS".
 */
@Injectable({ providedIn: 'root' })
export class VitalsTitleStrategy extends TitleStrategy {
~~~~

In `client/src/app/title-strategy.ts`, replace:

~~~~ts

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const screen = this.buildTitle(snapshot);
    this.title.setTitle(screen ? `${screen} · VITALS` : 'VITALS');
  }
}
~~~~

with:

~~~~ts

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const screen = this.buildTitle(snapshot);
    let route = snapshot.root;
    while (route.firstChild) {
      route = route.firstChild;
    }

    const key = route.data['titleQuery'] as string | undefined;
    const query = key ? (route.queryParamMap.get(key) ?? '').trim().replace(/\s+/g, ' ').slice(0, 60) : '';
    this.title.setTitle([query, screen, 'VITALS'].filter((part) => part).join(' · '));
  }
}
~~~~

Create `client/src/app/search/search-page.html`:

~~~~html
<section class="screen search" aria-labelledby="search-title">
  <h1 class="sr-only" id="search-title" tabindex="-1" data-focus>Search</h1>
  <form class="qbar" role="search" aria-label="Search page" (submit)="submit($event)">
    <div class="qbar__input">
      <app-icon name="search" />
      <label class="sr-only" for="q">Search for</label>
      <input
        #box
        id="q"
        type="search"
        autocomplete="off"
        spellcheck="false"
        [placeholder]="placeholder()"
        [attr.maxlength]="maxQuery"
        [attr.aria-describedby]="q() ? 'q-said' : null"
        [value]="draft()"
        (input)="typed($event)"
      />
      @if (draft()) {
        <button class="qbar__clear" type="button" aria-label="Clear the search" (click)="clear()"><app-icon name="x" /></button>
      }
    </div>
    @if (q()) {
      <div class="qbar__meta">
        <span class="qbar__said" id="q-said" aria-live="polite">
          @if (said(); as said) {
            @for (part of said.parts; track $index) {@if (part.strong) {<strong [class.tok]="part.mono">{{ part.text }}</strong>} @else {{{ part.text }}}}
            @if (said.exactly; as exactly) {
              {{ ' ' }}<button class="linkbtn" type="button" (click)="tryQuery('&quot;' + exactly + '&quot;')">Search for exactly “{{ exactly }}”</button>
            }
          }
        </span>
        <span class="end">
          <span class="mono muted">{{ total() }} {{ total() === 1 ? 'result' : 'results' }}</span>
          <label class="rpp">Show
            <span class="select select--sm">
              <select aria-label="Results per page" (change)="changeSize($event)">
                @for (size of sizeChoices(); track size) {
                  <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
                }
              </select>
              <app-icon name="down" size="xs" />
            </span>
          </label>
        </span>
      </div>
    }
  </form>

  @if (!q()) {
    <section class="legend" aria-labelledby="legend-h">
      <div class="legend__head">
        <h2 id="legend-h">What you can search for</h2>
        <p>Every system, component, knowledge entry and attached file. Archived records only when you ask.</p>
      </div>
      <ul class="legend__rows">
        <li>
          <span class="legend__k">Names and aliases</span>
          <span class="legend__ex">
            <button class="tryq" type="button" (click)="tryQuery('Harbor HR')">Harbor HR</button>
            <button class="tryq" type="button" (click)="tryQuery('hris')">HRIS</button>
            <button class="tryq" type="button" (click)="tryQuery('badges')">Badges</button>
          </span>
          <span class="legend__note">Systems and components, by name or by what people call them.</span>
        </li>
        <li>
          <span class="legend__k">Host names and IP addresses</span>
          <span class="legend__ex">
            <button class="tryq" type="button" (click)="tryQuery('hrsql-p01')">hrsql-p01</button>
            <button class="tryq" type="button" (click)="tryQuery('10.20.4.11')">10.20.4.11</button>
          </span>
          <span class="legend__note">Found exactly and listed first, DNS aliases included.</span>
        </li>
        <li>
          <span class="legend__k">KB numbers</span>
          <span class="legend__ex">
            <button class="tryq" type="button" (click)="tryQuery('KB-0031')">KB-0031</button>
            <button class="tryq" type="button" (click)="tryQuery('kb31')">kb31</button>
          </span>
          <span class="legend__note">With or without the dash and the zeros.</span>
        </li>
        <li>
          <span class="legend__k">Words from a problem</span>
          <span class="legend__ex">
            <button class="tryq" type="button" (click)="tryQuery('sftp timeout')">sftp timeout</button>
            <button class="tryq" type="button" (click)="tryQuery('failover')">failover</button>
          </span>
          <span class="legend__note">Knowledge entries’ titles, symptoms, causes and solutions, and every field.</span>
        </li>
        <li>
          <span class="legend__k">Text inside attached files</span>
          <span class="legend__ex">
            <button class="tryq" type="button" (click)="tryQuery('cutover')">cutover</button>
            <button class="tryq" type="button" (click)="tryQuery('bank routing')">bank routing</button>
          </span>
          <span class="legend__note">PDF, Word, Excel, PowerPoint, text, CSV and Markdown. Not pictures or scans.</span>
        </li>
      </ul>
      <p class="legend__foot">
        <span><button class="tryq" type="button" (click)="tryQuery('&quot;session expired&quot;')">"session expired"</button> finds the words together</span>
        <span><button class="tryq" type="button" (click)="tryQuery('payroll -sftp')">payroll -sftp</button> leaves out sftp</span>
        <span>A spelling mistake or the start of a word is enough.</span>
      </p>
    </section>
  } @else {
    @if (shown()?.rebuilding) {
      <div class="notice notice--warn" role="status">
        <div class="notice__k" aria-hidden="true"><app-icon name="retry" size="md" /><span class="notice__small">Rebuilding</span></div>
        <div class="notice__txt">
          <h2>Search is being rebuilt; results may be incomplete</h2>
          <p>VITALS is reading every record, knowledge entry and attached file into this server’s search index again. Results fill in as it goes, usually within a few minutes. Saving and editing work as usual.</p>
        </div>
        <div class="notice__act"><button class="btn" type="button" (click)="results.reload()"><app-icon name="retry" />Search again</button></div>
      </div>
    }

    <div class="search-layout" [class.is-solo]="!showFilters()">
      @if (showFilters()) {
        <details class="filters" [open]="filtersOpen()" (toggle)="toggleFilters($event)">
          <summary #summary>
            <span><app-icon name="filter" size="xs" /> Filters <span class="muted">· {{ applied() > 0 ? applied() + ' applied' : 'none applied' }}</span></span>
            <app-icon name="down" size="xs" />
          </summary>
          <div class="filters__head"><h2 class="panel__title">Filters</h2><button class="linkbtn" type="button" (click)="clearFilters()">Clear all</button></div>
          <div class="filters__body">
            @for (group of groups(); track group.key) {
              <fieldset class="fgroup">
                <legend class="label">{{ group.title }}</legend>
                @switch (group.kind) {
                  @case ('plates') {
                    <div class="clsfilter">
                      @for (value of group.values; track value.value) {
                        <button
                          type="button"
                          [attr.aria-pressed]="isOn(group, value.value)"
                          [disabled]="value.count === 0 && !isOn(group, value.value)"
                          [attr.aria-label]="'Class ' + value.label + ', ' + (value.count === 0 ? 'no results' : value.count + (value.count === 1 ? ' result' : ' results'))"
                          (click)="toggle(group.key, value.value)"
                        >
                          {{ value.label }}<small>{{ value.count }}</small>
                        </button>
                      }
                    </div>
                  }
                  @case ('select') {
                    <span class="select select--block select--sm">
                      <select [attr.aria-label]="group.title" (change)="choose(group.key, $event)">
                        <option value="" [selected]="group.selected.length === 0">{{ group.any }}</option>
                        @for (value of group.values; track value.value) {
                          <option [value]="value.value" [selected]="isOn(group, value.value)">{{ value.label }} ({{ value.count }})</option>
                        }
                      </select>
                      <app-icon name="down" size="xs" />
                    </span>
                  }
                  @default {
                    @for (value of group.values; track value.value) {
                      <label class="fopt" [class.fopt--zero]="value.count === 0">
                        <input type="checkbox" [checked]="isOn(group, value.value)" (change)="toggle(group.key, value.value)" />{{ value.label }}<span class="n">{{ value.count }}</span>
                      </label>
                    }
                  }
                }
              </fieldset>
            }
            <fieldset class="fgroup">
              <legend class="label">Archived</legend>
              <button class="switch" type="button" role="switch" [attr.aria-checked]="state().archived" (click)="setArchived(!state().archived)">
                <span class="switch__track" aria-hidden="true"></span>
                <span class="switch__txt">
                  Include archived
                  <small>{{ state().archived ? 'Archived records are shown, hatched' : archivedCount() > 0 ? archivedCount() + (archivedCount() === 1 ? ' more result' : ' more results') : 'No archived matches' }}</small>
                </span>
              </button>
            </fieldset>
          </div>
          <div class="filters__foot">
            <button class="linkbtn" type="button" (click)="clearFilters()">Clear all</button>
            <button class="btn btn--sm btn--primary" type="button" (click)="doneWithFilters(summary)">Show results</button>
          </div>
        </details>
      }

      <div class="search-main">
        @if (chips().length > 0) {
          <div class="applied">
            <span>Filtered by</span>
            @for (chip of chips(); track chip.key + ':' + chip.value) {
              <button class="fchip" type="button" [attr.aria-label]="'Remove filter ' + chip.title + ': ' + chip.label" (click)="remove(chip, true)">
                <span class="fchip__k">{{ chip.title }}</span><span class="fchip__v">{{ chip.label }}</span><span class="fchip__x"><app-icon name="x" size="xs" /></span>
              </button>
            }
            <button class="linkbtn" type="button" (click)="clearFilters()">Clear all</button>
          </div>
        }
        <section class="panel" aria-labelledby="res-h">
          <h2 class="sr-only" id="res-h" tabindex="-1" #resultsHeading>Results</h2>
          @if (failure(); as failure) {
            <div class="regmsg">
              <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
              <div class="regmsg__body" role="alert">
                <h3>The search didn’t work</h3>
                <p>{{ failure }} Your search is kept.</p>
                <div class="actions"><button class="btn" type="button" (click)="results.reload()"><app-icon name="retry" />Try again</button></div>
              </div>
            </div>
          } @else if (!shown()) {
            <ol class="hits" aria-busy="true">
              @for (width of ['62%', '48%', '70%']; track $index) {
                <li aria-hidden="true"><span class="skel" [style.width]="width"></span><span class="skel skel--sm" style="width: 40%"></span></li>
              }
            </ol>
            <p class="sr-only" role="status">Searching…</p>
          } @else if (total() === 0) {
            <div class="nores">
              <span class="slot" aria-hidden="true">?</span>
              <div class="nores__body">
                <h3>Nothing matches “{{ q() }}”{{ applied() > 0 ? ' with these filters' : '' }}</h3>
                <p>Search looked at names and aliases, host names, IP addresses, KB numbers, every field, knowledge entries and the text inside attached files.</p>
                <ul class="tries">
                  @if (applied() > 0) {
                    @if (!helped()) {
                      <li><span class="tries__n" aria-hidden="true"></span><div class="tries__body"><strong>Remove a filter</strong><span class="hint">Counting what each filter leaves out…</span></div></li>
                    } @else if (removable().length > 0) {
                      <li>
                        <span class="tries__n" aria-hidden="true"></span>
                        <div class="tries__body">
                          <strong>Remove a filter</strong>
                          <span class="applied">
                            @for (help of removable(); track help.chip.key + ':' + help.chip.value) {
                              <button
                                class="fchip"
                                type="button"
                                [attr.aria-label]="'Remove filter ' + help.chip.title + ': ' + help.chip.label + ', ' + help.total + (help.total === 1 ? ' result' : ' results') + ' without it'"
                                (click)="remove(help.chip, true)"
                              >
                                <span class="fchip__k">{{ help.chip.title }}</span><span class="fchip__v">{{ help.chip.label }}</span><span class="fchip__x"><app-icon name="x" size="xs" /></span>
                              </button>
                              <span class="hint" aria-hidden="true">{{ help.total }} {{ help.total === 1 ? 'result' : 'results' }} without it</span>
                            }
                          </span>
                        </div>
                      </li>
                    } @else {
                      <li>
                        <span class="tries__n" aria-hidden="true"></span>
                        <div class="tries__body">
                          <strong>Clear the filters</strong>
                          <span class="hint">
                            @if (uncounted()) {
                              VITALS couldn’t count what each filter leaves out.
                            } @else {
                              {{ helped()!.every ? 'No single filter is the reason.' : 'None of the first 8 filters is the reason.' }}
                            }
                            @if (helped()!.all !== null) {
                              Without any, {{ helped()!.all }} {{ helped()!.all === 1 ? 'result matches' : 'results match' }}.
                            }
                          </span>
                          <button class="btn btn--sm" type="button" (click)="clearFilters()">Clear all filters</button>
                        </div>
                      </li>
                    }
                  }
                  @if (!state().archived) {
                    <li>
                      <span class="tries__n" aria-hidden="true"></span>
                      <div class="tries__body">
                        <strong>Include archived records</strong>
                        @if (archivedCount() > 0) {
                          <span class="hint">{{ archivedCount() }} archived {{ archivedCount() === 1 ? 'record matches' : 'records match' }}.</span>
                          <button class="btn btn--sm" type="button" (click)="setArchived(true, true)"><app-icon name="archive" size="xs" />Show archived results</button>
                        } @else {
                          <span class="hint">None of them match either.</span>
                        }
                      </div>
                    </li>
                  }
                  @if (fewerWords().length > 0) {
                    <li>
                      <span class="tries__n" aria-hidden="true"></span>
                      <div class="tries__body">
                        <strong>Use fewer words</strong>
                        <span class="hint">
                          A search of three words or more needs half of them to match, so fewer words find more. Try
                          @for (word of fewerWords(); track $index) {
                            @if (!$first) {
                              or
                            }
                            <button class="linkbtn" type="button" (click)="tryQuery(word)">{{ word }}</button>
                          }.
                        </span>
                      </div>
                    </li>
                  }
                  <li>
                    <span class="tries__n" aria-hidden="true"></span>
                    <div class="tries__body">
                      <strong>Check the spelling</strong>
                      <span class="hint">Close spellings are already included, and the start of a word is enough: “harb” finds Harbor HR.</span>
                    </div>
                  </li>
                </ul>
              </div>
            </div>
          } @else {
            <ol class="hits" [class.is-close-all]="closeOnly()" [attr.start]="(state().page - 1) * pageSize() + 1" [attr.aria-busy]="results.isLoading()">
              @for (row of rows(); track row.view.hit.id) {
                @let view = row.view;
                <li [class.is-archived]="view.hit.record.isArchived">
                  <div class="result__kind">
                    <span class="ktag"><app-icon [name]="view.tag.icon" size="xs" />{{ view.tag.label }}</span>
                    @if (view.number; as number) {
                      <span class="kbtag" aria-hidden="true"><span>KB</span><span>{{ number }}</span></span>
                    }
                    @if (view.part; as part) {
                      <span class="ptag"><span>{{ part.key }}</span><span>{{ part.value }}</span></span>
                    }
                    @if (view.hit.record.isArchived) {
                      <span class="arch-tag"><app-icon name="archive" size="xs" />Archived</span>
                    }
                  </div>
                  <h3 class="result__title">
                    <!-- The entry's number is said after the title: a hidden span first would be the link's first box, empty. -->
                    <a [routerLink]="view.link.commands" [fragment]="view.link.fragment"
                      ><span [class.mono]="view.mono">@for (run of view.title; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}</span
                      >@if (view.hit.knowledge; as entry) {<span class="sr-only">, {{ entry.displayNumber }}</span>}</a
                    >
                  </h3>
                  <p class="result__loc">
                    @for (place of view.where; track $index) {
                      @if (!$first) {
                        <app-icon name="chev" size="xs" />
                      }
                      <span>{{ place }}</span>
                    }
                  </p>
                  <p class="result__snip">
                    @if (view.lead) {
                      {{ view.lead }}{{ ' ' }}
                    }
                    @for (run of view.snippet; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}
                  </p>
                  @if (row.also; as also) {
                    <p class="result__also">{{ also }}</p>
                  }
                  <div class="result__why">
                    <span class="rank" aria-hidden="true">
                      @for (n of [1, 2, 3, 4]; track n) {
                        <i [class.on]="n <= view.hit.strength"></i>
                      }
                    </span>
                    <span class="sr-only">Matched: </span>
                    <span class="why" [class.why--close]="view.close">
                      @if (view.hit.exact) {
                        <span class="why__x">Exact</span>
                      }
                      <span class="why__v">{{ view.why }}</span>
                    </span>
                    @if (view.hit.exact) {
                      <span>Listed first</span>
                    }
                  </div>
                </li>
              }
            </ol>
            <div class="panel__foot sfoot">
              <span>
                @if (total() > maxResults) {
                  Showing the first {{ maxResults.toLocaleString('en-US') }} of {{ total().toLocaleString('en-US') }}. Narrow the search to see the rest.
                } @else if (closeOnly()) {
                  Close spellings shown with a dashed line
                } @else if (anyExact()) {
                  Exact matches first, then by relevance
                } @else {
                  Best match first
                }
              </span>
              <app-pager
                label="Result pages"
                [sizeChoice]="false"
                [keepFocus]="false"
                [page]="state().page"
                [pageSize]="pageSize()"
                [total]="pagedTotal()"
                (pageChange)="goToPage($event)"
              />
            </div>
          }
        </section>
      </div>
    </div>
  }
</section>
~~~~

Create `client/src/app/search/search-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, linkedSignal, resource, signal, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { apiBase, type SearchCount, type SearchResponse } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { Icon } from '../shared/icon';
import { Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { type HitView, hitView } from './search-hits';
import {
  FILTER_KEYS,
  type FilterKey,
  type Filters,
  MAX_PAGE_SIZE,
  MAX_RESULTS,
  NO_FILTERS,
  type SearchState,
  appliedCount,
  lastPage,
  pagedTotal,
  queryParamsOf,
  replaced,
  requestParams,
  stateFrom,
  toggled,
} from './search-state';
import { MAX_QUERY, type Run, closeSpellings, parseQuery } from './search-text';
import { SearchService } from './search.service';

/** A filter's group on the left: check boxes, class plates, or a select ("Any template"). */
interface FilterGroup {
  readonly key: FilterKey;
  readonly title: string;
  readonly kind: 'checks' | 'plates' | 'select';
  readonly any: string;
  readonly values: readonly SearchCount[];
  readonly selected: readonly string[];
}

/** An applied filter, as a chip that removes itself. */
interface Chip {
  readonly key: FilterKey;
  readonly title: string;
  readonly value: string;
  readonly label: string;
}

/** A piece of the line that says how the search was read: text, or a word in bold (monospaced for a term). */
export interface SaidPart {
  readonly text: string;
  readonly strong: boolean;
  readonly mono: boolean;
}

/** How the search was read: the line's parts, and for close spellings the search for exactly what was typed. */
export interface Said {
  readonly parts: readonly SaidPart[];
  readonly exactly: string | null;
}

const plain = (text: string): SaidPart => ({ text, strong: false, mono: false });
const strong = (text: string, mono = false): SaidPart => ({ text, strong: true, mono });

/** "a and b", "a, b and c", each in bold. */
function listed(items: readonly string[]): SaidPart[] {
  return items.flatMap((item, i) => [...(i === 0 ? [] : [plain(i === items.length - 1 ? ' and ' : ', ')]), strong(item)]);
}

/**
 * The line under the box (the sample's): close spellings ("No exact match for harbr. Showing close spellings: harbor."),
 * an exact term ("kb31 is a knowledge entry number, so KB-0031 comes first."), phrases and exclusions ("Showing results
 * for the phrase session expired, leaving out sftp."), or the words ("Showing results for payroll.").
 */
export function saidOf(q: string, views: readonly HitView[], archived: boolean, ignored: number): Said {
  const parsed = parseQuery(q);
  const typed = [...parsed.words, ...parsed.phrases].join(' ');
  let parts: SaidPart[];
  let exactly: string | null = null;
  const first = views[0]?.hit;
  if (views.length > 0 && views.every((view) => view.close)) {
    const words = closeSpellings(views.flatMap((view): Run[] => [...view.title, ...view.snippet])).slice(0, 3);
    parts = [plain('No exact match for '), strong(typed), plain('. Showing close spellings'), ...(words.length > 0 ? [plain(': '), strong(words.join(', '))] : []), plain('.')];
    exactly = typed;
  } else if (first?.exact && EXACT_WHAT[first.reason]) {
    parts =
      parsed.words.length === 1 && parsed.phrases.length === 0
        ? [strong(parsed.words[0]!, true), plain(` is ${EXACT_WHAT[first.reason]}, so ${first.knowledge ? `${first.knowledge.displayNumber} comes` : 'exact matches come'} first.`)]
        : [plain('Exact matches come first.')];
  } else if (parsed.phrases.length > 0 || parsed.excluded.length > 0) {
    parts = [
      plain('Showing results for '),
      ...(parsed.phrases.length > 0 ? [plain(parsed.phrases.length === 1 ? 'the phrase ' : 'the phrases '), ...listed(parsed.phrases)] : []),
      ...(parsed.words.length > 0 ? [plain(parsed.phrases.length > 0 ? ' with ' : ''), strong(parsed.words.join(' '))] : []),
      ...(parsed.excluded.length > 0 ? [plain(', leaving out '), ...listed(parsed.excluded)] : []),
      plain('.'),
    ];
  } else {
    parts = [plain('Showing results for '), strong(q), plain(archived ? ', archived records included.' : '.')];
  }

  if (ignored > 0) {
    parts = [...parts, plain(` ${ignored === 1 ? 'One word was' : `${ignored} words were`} left out: a search uses the first 16.`)];
  }

  return { parts, exactly };
}

/** An answer, and the search it answers (the page may already show another while the next answer comes). */
interface Answer {
  readonly response: SearchResponse;
  readonly state: SearchState;
}

/** When filters leave nothing: the results without any filter, and without each of the first few. */
interface Helps {
  readonly all: number | null;
  readonly each: readonly { readonly chip: Chip; readonly total: number | null }[];
  /** Every applied filter was counted (not only the first few). */
  readonly every: boolean;
}

/** A result: the hit, and other pages of the same file found on this page of results ("Also on page 3"). */
interface Row {
  readonly view: HitView;
  readonly also: string | null;
}

const TITLES: Readonly<Record<FilterKey, string>> = {
  kind: 'Kind',
  type: 'System type',
  class: 'Class',
  template: 'Template',
  owner: 'Owner',
  environment: 'Environment',
};

/** What an exact term is, by the reason the API gives a hit on one. */
const EXACT_WHAT: Readonly<Record<string, string>> = {
  'Host name': 'a host name',
  'IP address': 'an IP address',
  'KB number': 'a knowledge entry number',
  Thumbprint: 'a certificate thumbprint',
  'External ID': 'an external ID',
};

/** The most "N results without it" counts asked for when filters leave nothing. */
const MAX_HELPS = 8;

/**
 * The Search page (/search; sub-project 4 spec 4b and the approved sample search-page.html): a query box, then the
 * results best first with their source, snippet and why each ranked, filters with counts on the left (kind, system
 * type, class, template, owner, environment, archived), the applied filters as chips, and pages of results with the
 * size saved per user (`pageSizes.search`). The query, filters and page live in the URL, so a search can be shared and
 * bookmarked. With no query it says what search understands; with no results, what to try; while the server's index is
 * rebuilt, that results may be incomplete. Snippets are shown as text runs, never as HTML.
 */
@Component({
  selector: 'app-search-page',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './search-page.html',
})
export class SearchPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly service = inject(SearchService);
  private readonly injector = inject(Injector);
  private readonly box = viewChild<ElementRef<HTMLInputElement>>('box');
  private readonly resultsHeading = viewChild<ElementRef<HTMLElement>>('resultsHeading');

  protected readonly maxQuery = MAX_QUERY;
  protected readonly maxResults = MAX_RESULTS;

  private readonly params = toSignal(this.route.queryParamMap, { initialValue: this.route.snapshot.queryParamMap });

  /** The search the URL holds. */
  protected readonly state = computed(() => stateFrom(this.params()));
  protected readonly q = computed(() => this.state().q.trim());

  /** What is in the box: the URL's query until it is edited (a filter changed meanwhile keeps the edit). */
  private readonly urlQuery = computed(() => this.state().q);
  protected readonly draft = linkedSignal(() => this.urlQuery());

  /** A phone's box has a shorter placeholder (the sample's 520 px). */
  private readonly tiny = signal(typeof matchMedia === 'function' && matchMedia('(max-width: 520px)').matches);
  protected readonly placeholder = computed(() => (this.tiny() ? 'Name, host, IP, KB number or words' : 'A name, host name, IP address, KB number, or words from a problem'));

  protected readonly pageSize = linkedSignal(() => Math.min(MAX_PAGE_SIZE, this.preferences.pageSize('search')));

  protected readonly results = httpResource<SearchResponse>(() =>
    this.q() ? { url: `${apiBase}/search`, params: requestParams(this.state(), this.pageSize()) } : undefined,
  );

  /** The last answer with the search it was for, kept while the next one loads. */
  private readonly answer = linkedSignal<Answer | undefined, Answer | undefined>({
    source: () => (this.results.hasValue() ? { response: this.results.value(), state: untracked(this.state) } : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly shown = computed(() => this.answer()?.response);
  /** The query the results shown are for: the marks and the line under the box follow it, not the URL's newer one. */
  private readonly shownQuery = computed(() => this.answer()?.state.q.trim() ?? '');

  protected readonly failure = computed(() => (this.results.error() ? loadFailure(this.results.error()) : null));
  protected readonly total = computed(() => this.shown()?.total ?? 0);
  protected readonly applied = computed(() => appliedCount(this.state().filters));

  protected readonly rows = computed<Row[]>(() => {
    const q = this.shownQuery();
    const rows: { view: HitView; also: string[]; key: string }[] = [];
    for (const hit of this.shown()?.hits ?? []) {
      const view = hitView(hit, q);
      const file = hit.attachment?.page != null ? hit.attachment.id : null;
      const first = file ? rows.find((row) => row.view.hit.attachment?.id === file && row.view.part) : undefined;
      if (first && view.part) {
        first.also.push(view.part.value);
        continue;
      }

      rows.push({ view, also: [], key: view.part?.key ?? '' });
    }

    return rows.map(({ view, also, key }) => ({
      view,
      also: also.length === 0 ? null : `Also on ${(key || 'page').toLowerCase()}${also.length > 1 ? 's' : ''} ${also.length > 1 ? `${also.slice(0, -1).join(', ')} and ${also.at(-1)}` : also[0]}`,
    }));
  });

  /** Every hit on this page matched only close spellings of what was typed. */
  protected readonly closeOnly = computed(() => this.rows().length > 0 && this.rows().every((row) => row.view.close));
  protected readonly anyExact = computed(() => this.rows().some((row) => row.view.hit.exact));

  /** How the search was read, under the box (spec 4b; the sample). */
  protected readonly said = computed<Said | null>(() =>
    this.answer() && this.total() > 0
      ? saidOf(this.shownQuery(), this.rows().map((row) => row.view), this.answer()!.state.archived, this.answer()!.response.ignoredWords)
      : null,
  );

  /** Filters: kinds, types, classes and environments with every value, templates and owners with a select. */
  protected readonly groups = computed<FilterGroup[]>(() => {
    const counts = this.shown()?.counts;
    const filters = this.state().filters;
    return FILTER_KEYS.map((key) => {
      const known = counts?.[key] ?? [];
      const unknown = filters[key].filter((value) => !known.some((count) => count.value.toLowerCase() === value.toLowerCase()));
      return {
        key,
        title: TITLES[key],
        kind: key === 'class' ? 'plates' : key === 'template' || key === 'owner' ? 'select' : 'checks',
        any: key === 'template' ? 'Any template' : 'Any owner',
        values: [...known, ...unknown.map((value) => ({ value, label: value, count: 0 }))],
        selected: filters[key],
      };
    });
  });

  protected readonly chips = computed<Chip[]>(() => this.chipsOf(this.state().filters));

  /** Archived hits, counted whether they are shown or not: "1 more result". */
  protected readonly archivedCount = computed(() => this.shown()?.counts.archived.find((count) => count.value === 'archived')?.count ?? 0);

  /** Filters show once a search has results, or filters to take off. */
  protected readonly showFilters = computed(() => this.total() > 0 || this.applied() > 0);

  /** The filters fold into a panel on a narrow screen (the sample's 900 px). */
  protected readonly filtersOpen = signal(typeof matchMedia !== 'function' || !matchMedia('(max-width: 900px)').matches);

  /**
   * When filters leave nothing: how many results there are without any filter, and without each of the first 8 (one
   * one-hit search each, only in this state). A count that fails (a 429) is unknown, never 0.
   */
  private readonly helps = resource({
    params: () => {
      const answer = this.results.hasValue() ? this.results.value() : undefined;
      return answer && answer.total === 0 && this.applied() > 0 ? this.state() : undefined;
    },
    loader: async ({ params }): Promise<Helps> => {
      const count = (filters: Filters) => this.service.total({ ...params, filters }).catch(() => null);
      const chips = this.chipsOf(params.filters);
      const checked = chips.slice(0, MAX_HELPS);
      const [all, ...each] = await Promise.all([count(NO_FILTERS), ...checked.map((chip) => count(toggled(params.filters, chip.key, chip.value)))]);
      return { all: all ?? null, each: checked.map((chip, i) => ({ chip, total: each[i] ?? null })), every: chips.length === checked.length };
    },
  });

  protected readonly helped = computed<Helps | null>(() => (this.helps.hasValue() ? (this.helps.value() ?? null) : null));
  protected readonly removable = computed(() => (this.helped()?.each ?? []).filter((help): help is { chip: Chip; total: number } => (help.total ?? 0) > 0));
  protected readonly uncounted = computed(() => (this.helped()?.each ?? []).some((help) => help.total === null));

  /**
   * "Use fewer words", for a query of three words or more, where a hit needs at least half of them (one of one or two
   * is enough, so fewer can't find more there): its first three words, each a search to try.
   */
  protected readonly fewerWords = computed(() => {
    const words = parseQuery(this.q()).words;
    return words.length > 2 ? words.slice(0, 3) : [];
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    for (const [query, set] of [
      ['(max-width: 900px)', (matches: boolean) => this.filtersOpen.set(!matches)],
      ['(max-width: 520px)', (matches: boolean) => this.tiny.set(matches)],
    ] as const) {
      const list = typeof matchMedia === 'function' ? matchMedia(query) : null;
      if (list) {
        const changed = (event: MediaQueryListEvent) => set(event.matches);
        list.addEventListener('change', changed);
        destroyRef.onDestroy(() => list.removeEventListener('change', changed));
      }
    }

    // A page past the end (a bookmark from when there were more results, or past the first 1,000) goes to the last
    // page there is.
    effect(() => {
      const answer = this.answer();
      if (answer && answer.response.total > 0) {
        const last = lastPage(answer.response.total, untracked(this.pageSize));
        if (answer.state.page > last) {
          untracked(() => this.go({ ...answer.state, page: last }, true));
        }
      }
    });
  }

  protected typed(event: Event): void {
    this.draft.set((event.target as HTMLInputElement).value);
  }

  /** Enter in the box: searches for it, with the filters kept, from the first page. */
  protected submit(event: Event): void {
    event.preventDefault();
    this.go({ ...this.state(), q: this.draft(), page: 1 });
  }

  protected clear(): void {
    this.draft.set('');
    this.go({ q: '', filters: NO_FILTERS, archived: false, page: 1 });
    this.box()?.nativeElement.focus();
  }

  /** A search to try (the empty page's examples, "harb"): only that, no filters. */
  protected tryQuery(q: string): void {
    this.draft.set(q);
    this.go({ q, filters: NO_FILTERS, archived: false, page: 1 });
    this.box()?.nativeElement.focus();
  }

  protected toggle(key: FilterKey, value: string): void {
    this.go({ ...this.state(), filters: toggled(this.state().filters, key, value), page: 1 });
  }

  protected choose(key: FilterKey, event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.go({ ...this.state(), filters: replaced(this.state().filters, key, value ? [value] : []), page: 1 });
  }

  protected remove(chip: Chip, focusNext: boolean): void {
    const index = this.chips().findIndex((c) => c.key === chip.key && c.value === chip.value);
    this.go({ ...this.state(), filters: toggled(this.state().filters, chip.key, chip.value), page: 1 });
    if (focusNext) {
      afterNextRender(
        () => {
          const chips = document.querySelectorAll<HTMLElement>('.search-main > .applied .fchip');
          (chips[Math.min(index, chips.length - 1)] ?? this.box()?.nativeElement)?.focus();
        },
        { injector: this.injector },
      );
    }
  }

  protected clearFilters(): void {
    this.go({ ...this.state(), filters: NO_FILTERS, page: 1 });
    this.box()?.nativeElement.focus();
  }

  protected setArchived(archived: boolean, focusResults = false): void {
    this.go({ ...this.state(), archived, page: 1 });
    if (focusResults) {
      this.focusResults();
    }
  }

  protected goToPage(page: number): void {
    this.go({ ...this.state(), page });
    this.focusResults();
  }

  protected setPageSize(size: number): void {
    const pageSize = Math.min(MAX_PAGE_SIZE, size);
    this.pageSize.set(pageSize);
    this.preferences.setPageSize('search', pageSize);
    this.toasts.show(`Showing up to ${pageSize} results a page. Saved as your preference.`);
    if (this.state().page > 1) {
      this.go({ ...this.state(), page: 1 });
    }
  }

  protected changeSize(event: Event): void {
    this.setPageSize(Number((event.target as HTMLSelectElement).value));
  }

  protected toggleFilters(event: Event): void {
    this.filtersOpen.set((event.target as HTMLDetailsElement).open);
  }

  protected doneWithFilters(summary: HTMLElement): void {
    this.filtersOpen.set(false);
    summary.focus();
    this.resultsHeading()?.nativeElement.closest('.panel')?.scrollIntoView?.({ block: 'start' });
  }

  protected readonly lastPage = computed(() => lastPage(this.total(), this.pageSize()));
  protected readonly pagedTotal = computed(() => pagedTotal(this.total(), this.pageSize()));

  protected readonly sizes = [10, 25, 50, 100];
  protected readonly sizeChoices = computed(() => [...new Set([...this.sizes, this.pageSize()])].sort((a, b) => a - b));

  protected isOn(group: FilterGroup, value: string): boolean {
    return group.selected.some((selected) => selected.toLowerCase() === value.toLowerCase());
  }

  private chipsOf(filters: Filters): Chip[] {
    const counts = this.shown()?.counts;
    return FILTER_KEYS.flatMap((key) =>
      filters[key].map((value) => {
        const label = counts?.[key].find((count) => count.value.toLowerCase() === value.toLowerCase())?.label ?? value;
        return { key, title: TITLES[key], value, label: key === 'class' ? `Class ${label}` : label };
      }),
    );
  }

  private go(state: SearchState, replaceUrl = false): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: queryParamsOf(state), replaceUrl });
  }

  private focusResults(): void {
    afterNextRender(() => this.resultsHeading()?.nativeElement.focus({ preventScroll: false }), { injector: this.injector });
  }
}
~~~~

- [ ] **Step 4: Run the tests, lint and the build, and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  732 passed (732)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/app.routes.ts client/src/app/preferences/preferences.service.ts client/src/app/search/search-page.html client/src/app/search/search-page.ts client/src/app/shared/pager.ts client/src/app/title-strategy.ts
git add client/src/app/search/search-page.spec.ts client/src/app/shared/pager.spec.ts client/src/app/title-strategy.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Search page: results with their source, snippet and reason, filters with counts, the search in the URL, pages, and what to try when nothing matches

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: Search end to end

Spec 4 section 3's Playwright list on the sample data: Harbor HR by its alias, a typo, a host name and a KB number
(which opens the entry on its record's page); the text inside a file just uploaded (once the index has followed the
change feed); filters kept in the URL and archived records when asked for; the top bar's dropdown by keyboard. axe
checks the Search page (before a search, with a filter, with close spellings, with no results) and the open dropdown
in light and dark, and the screenshots add the four search screens.

**Files:**
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/screens.spec.ts`, `client/e2e/search.spec.ts`

- [ ] **Step 1: The tests**

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
      await expect(page.locator('tr.krow').first()).toBeVisible();
    },
  },
];

for (const theme of ['Light', 'Dark'] as const) {
~~~~

with:

~~~~ts
      await expect(page.locator('tr.krow').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page before a search',
    open: async (page) => {
      await page.goto('/search');
      await expect(page.locator('.legend')).toBeVisible();
    },
  },
  {
    name: 'the Search page with results, a filter applied',
    open: async (page) => {
      await page.goto('/search?q=payroll&kind=knowledgeEntry');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page with close spellings',
    open: async (page) => {
      await page.goto('/search?q=harbr');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page filtered to nothing',
    open: async (page) => {
      await page.goto('/search?q=payroll&kind=knowledgeEntry&class=B');
      await expect(page.locator('.tries .fchip, .tries .btn').first()).toBeVisible();
    },
  },
  {
    name: 'the Search page with no results',
    open: async (page) => {
      await page.goto('/search?q=kronos');
      await expect(page.locator('.nores')).toBeVisible();
    },
  },
  {
    name: 'the top bar’s quick results',
    open: async (page) => {
      await page.goto('/systems');
      await page.getByRole('combobox', { name: 'Search VITALS' }).fill('harb');
      await expect(page.getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
      await page.keyboard.press('ArrowDown');
    },
  },
  {
    name: 'the top bar’s quick results on a phone',
    open: async (page) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/systems');
      await page.getByRole('combobox', { name: 'Search VITALS' }).fill('harb');
      await expect(page.locator('.gsearch.is-sheet').getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
    },
  },
];

for (const theme of ['Light', 'Dark'] as const) {
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c and 3a screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside the
 * approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/ and sub-project-3/. Nothing
 * is compared automatically.
 */
const folder = 'e2e-screenshots';

~~~~

with:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c, 3a and 4 screen, wide and on a phone, light and dark, in e2e-screenshots/, to put beside
 * the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/, sub-project-3/ and
 * sub-project-4/. Nothing is compared automatically.
 */
const folder = 'e2e-screenshots';

~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
      await expect(page.locator('.notice--sens')).toBeVisible();
    },
  },
];

const sizes = [
~~~~

with:

~~~~ts
      await expect(page.locator('.notice--sens')).toBeVisible();
    },
  },
  {
    name: 'quick-results',
    open: async (page) => {
      await page.goto('/systems');
      await page.getByRole('combobox', { name: 'Search VITALS' }).fill('harb');
      await expect(page.getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
    },
  },
  {
    name: 'search-empty',
    open: async (page) => {
      await page.goto('/search');
      await expect(page.locator('.legend')).toBeVisible();
    },
  },
  {
    name: 'search-page',
    open: async (page) => {
      await page.goto('/search?q=payroll');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'search-no-results',
    open: async (page) => {
      await page.goto('/search?q=peopletrack');
      await expect(page.locator('.nores')).toBeVisible();
    },
  },
];

const sizes = [
~~~~

Create `client/e2e/search.spec.ts`:

~~~~ts
import { type Page, expect, test } from '@playwright/test';
import { openSystem, signIn } from './support';

/**
 * Search (sub-project 4 spec 4b): the guide's searches on the sample data (Harbor HR by its alias, a typo, a host name,
 * a KB number, the text inside an attached file), filters kept in the URL, and the top bar's quick results by keyboard.
 */

/** The Search page for a query, once its results (or its "nothing matches") are there. */
async function searchFor(page: Page, q: string, more = ''): Promise<void> {
  await page.goto(`/search?q=${encodeURIComponent(q)}${more}`);
  await expect(page.locator('.hits > li, .nores').first()).toBeVisible();
}

const results = (page: Page) => page.locator('.hits > li');

test('search: Harbor HR by its alias, by a typo, a server by its host name and an entry by its number', async ({ page }) => {
  await signIn(page);

  // 1. An alias: Harbor HR first, and why.
  await searchFor(page, 'hris');
  await expect(results(page).first().locator('.result__title')).toHaveText('Harbor HR');
  await expect(results(page).first().locator('.why')).toHaveText('Alias');
  await expect(results(page).first().locator('.result__snip')).toContainText('Also known as HRIS');

  // 2. A typo: Harbor HR still first, its matches drawn as close spellings, and an exact search offered.
  await searchFor(page, 'harbr');
  await expect(results(page).first().locator('.result__title')).toHaveText('Harbor HR');
  await expect(page.locator('.qbar__said')).toContainText('No exact match for harbr. Showing close spellings: harbor.');
  await expect(results(page).first().locator('.why')).toHaveClass(/why--close/);

  // 3. A host name: the servers that have it, exactly, first.
  await searchFor(page, 'hrsql-p01.corp.riverton.example');
  await expect(page.locator('.qbar__said')).toHaveText('hrsql-p01.corp.riverton.example is a host name, so exact matches come first.');
  await expect(results(page).first().locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(results(page).first().locator('.ktag')).toHaveText('Server');

  // 4. A KB number, as people type it: the entry first, and it opens on its record's page.
  await searchFor(page, 'kb31');
  await expect(page.locator('.qbar__said')).toHaveText('kb31 is a knowledge entry number, so KB-0031 comes first.');
  const entry = results(page).first();
  await expect(entry.locator('.result__title')).toHaveText('Payroll export fails with SFTP timeout, KB-0031');
  await entry.getByRole('link').click();
  await expect(page).toHaveURL(/\/components\/[0-9a-f-]+#kb-0031$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
});

test('search: the words inside an attached file, with the page they are on', async ({ page }) => {
  // A word of this run's own (letters, so no earlier run's word is a close spelling of it), so a run against a
  // database that already has such a file still finds this one.
  const word = `zephyr${Array.from({ length: 10 }, () => String.fromCharCode(97 + Math.floor(Math.random() * 26))).join('')}`;
  await signIn(page);
  await openSystem(page, 'Permit Portal');
  await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([
    { name: 'permit-cutover-notes.txt', mimeType: 'text/plain', buffer: Buffer.from(`Inspection queue cutover: move the ${word} scheduler to the new host on Friday.`) },
  ]);
  await expect(page.getByText('Added permit-cutover-notes.txt to Permit Portal.')).toBeVisible();

  // Each server's index follows the change feed within a second or two.
  await expect(async () => {
    await searchFor(page, word);
    await expect(results(page).first().locator('.result__title')).toHaveText('permit-cutover-notes.txt', { timeout: 1_000 });
  }).toPass({ timeout: 30_000 });
  const hit = results(page).first();
  await expect(hit.locator('.result__kind')).toHaveText(/Attachment\s*Page\s*1/);
  await expect(hit.locator('.result__title')).toHaveText('permit-cutover-notes.txt');
  await expect(hit.locator('.result__snip mark')).toHaveText(word);
  await expect(hit.locator('.why')).toHaveText('In permit-cutover-notes.txt');
  await expect(hit.getByRole('link')).toHaveAttribute('href', /\/systems\/[0-9a-f-]+#sec-panel-attachments$/);
});

test('search: filters with counts narrow the results, stay in the URL, and archived records come when asked for', async ({ page }) => {
  await signIn(page);
  await searchFor(page, 'payroll');
  const kind = page.locator('.fgroup').filter({ has: page.locator('legend', { hasText: /^Kind$/ }) });
  const entries = kind.locator('.fopt').filter({ hasText: 'Knowledge entry' });
  const count = Number(await entries.locator('.n').textContent());
  expect(count).toBeGreaterThan(0);

  await entries.getByRole('checkbox').check();
  await expect(page).toHaveURL(/[?&]kind=knowledgeEntry(&|$)/);
  await expect(results(page)).toHaveCount(count);
  await expect(results(page).locator('.ktag')).toHaveText(Array(count).fill('Knowledge entry'));
  await expect(page.locator('.search-main > .applied')).toContainText('Filtered by');

  // The URL is the search: a reload shows the same.
  await page.reload();
  await expect(results(page)).toHaveCount(count);
  await expect(entries.getByRole('checkbox')).toBeChecked();

  // A chip takes its filter off again.
  await page.locator('.search-main > .applied').getByRole('button', { name: 'Remove filter Kind: Knowledge entry' }).click();
  await expect(page).not.toHaveURL(/kind=/);
  await expect(page.locator('.search-main > .applied')).toHaveCount(0);

  // An archived system is found only when asked for.
  await searchFor(page, 'peopletrack');
  await expect(page.locator('.nores h3')).toHaveText('Nothing matches “peopletrack”');
  await page.getByRole('button', { name: 'Show archived results' }).click();
  await expect(page).toHaveURL(/archived=true/);
  await expect(results(page).first().locator('.result__title')).toHaveText('PeopleTrack');
  await expect(results(page).first()).toHaveClass(/is-archived/);
  await expect(page.getByRole('switch', { name: /Include archived/ })).toHaveAttribute('aria-checked', 'true');
});

test('search: the top bar’s quick results, by keyboard', async ({ page }) => {
  await signIn(page, '/systems');
  await expect(page.locator('tr.rrow').first()).toBeVisible();
  const box = page.getByRole('combobox', { name: 'Search VITALS' });

  // "/" from the page puts the focus in the box; after 2 characters the results come, grouped.
  await page.keyboard.press('/');
  await expect(box).toBeFocused();
  await page.keyboard.type('harb');
  const list = page.getByRole('listbox', { name: 'Quick results for harb' });
  await expect(list).toBeVisible();
  await expect(box).toHaveAttribute('aria-expanded', 'true');
  await expect(list.locator('.ogroup__k').first()).toContainText('Systems and components');
  await expect(list.getByRole('option').last()).toHaveText(/See all \d+ results for “harb”/);

  // The arrows move through the rows; Enter opens the one selected.
  await page.keyboard.press('ArrowDown');
  const first = list.getByRole('option').first();
  await expect(box).toHaveAttribute('aria-activedescendant', (await first.getAttribute('id'))!);
  await expect(first).toHaveAttribute('aria-selected', 'true');
  await expect(first).toContainText('Harbor HR');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
  await expect(list).toBeHidden();

  // Ctrl K comes back to it; Escape closes the list, then clears the box.
  await page.keyboard.press('Control+k');
  await expect(box).toBeFocused();
  await box.fill('payroll');
  await expect(page.getByRole('listbox', { name: 'Quick results for payroll' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('listbox')).toHaveCount(0);
  await expect(box).toHaveValue('payroll');

  // Enter with nothing selected opens the Search page for it.
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/search\?q=payroll$/);
  await expect(results(page).first()).toBeVisible();
  await expect(page.getByRole('link', { name: 'Search', exact: true })).toHaveAttribute('aria-current', 'page');

  // While typing in a field, "/" is typed.
  const query = page.locator('#q');
  await query.click();
  await page.keyboard.press('End');
  await page.keyboard.type('/x');
  await expect(query).toHaveValue('payroll/x');
  await expect(box).not.toBeFocused();
});
~~~~

- [ ] **Step 2: Run them**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e -- e2e/search.spec.ts e2e/accessibility.spec.ts e2e/screens.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  37 passed
~~~~

- [ ] **Step 3: Compare the screenshots with the samples**

Open `client/e2e-screenshots/quick-results-*.png`, `search-page-*.png`, `search-empty-*.png` and
`search-no-results-*.png` beside `docs/design-samples/sub-project-4/quick-results.html` (states "harb" and "kronos") and
`search-page.html` ("payroll", "No search yet", "Only archived"), at 1440 and 390 px, light and dark. They match but for
what Decision 69 lists (no time, no sort, no file sizes, the sample data's own words). Nothing to commit from this step;
the folder is ignored.

- [ ] **Step 4: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/screens.spec.ts client/e2e/search.spec.ts
git commit -q -F - <<'EOF'
test(e2e): search on the sample data: an alias, a typo, a host name, a KB number and a file's text; filters in the URL; the dropdown by keyboard; axe on the search screens

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 7: The README and the design log

Records Decisions 65 to 74.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README and the design log**

In `README.md`, replace:

~~~~markdown

## Search

`GET search` searches every system, component, field value (a list's items one by one), knowledge entry and attachment, best match first; anyone who can read can search. A query is plain words, "quoted phrases" and `-excluded` words, at most 200 characters (words past the sixteenth are left out and counted in `ignoredWords`); nothing else in it means anything, so `*`, `?`, `~`, `field:` and the like are just characters. Host names, DNS aliases, IP addresses, KB numbers (`KB-0031`, `kb31`), certificate thumbprints and external ids are matched exactly and come first; otherwise a system's name or alias counts most, then a knowledge entry's title, a component's name, short values and long text. From four letters a word also matches as the start of a word and with a typo (two from eight letters). Filters (each may repeat): `kind` (`system`, `component`, `field`, `knowledgeEntry`, `attachment`), `type`, `class`, `template` (ids), `owner`, `environment`; archived records only with `archived=true`. Each hit says where it matched (a field, a knowledge entry, a file and its page or sheet), why it ranked, and has a snippet: HTML with the text escaped and the matches in `<mark>`. The counts give the hits for every value of every filter. `GET search/quick` gives up to three systems and components, knowledge entries, hosts (names and addresses starting with a one-word query) and attachments, for the top bar. Searches have a rate limit of their own (`Api:Limits:SearchRequestsPerWindow`).

```bash
curl -s -b jar "$B/search?q=hhr" | jq '.hits[] | {title, kind, reason, snippet}'
~~~~

with:

~~~~markdown

## Search

`GET search` searches every system, component, field value (a list's items one by one), knowledge entry and attachment, best match first; anyone who can read can search. A query is plain words, "quoted phrases" and `-excluded` words, at most 200 characters (words past the sixteenth are left out and counted in `ignoredWords`); nothing else in it means anything, so `*`, `?`, `~`, `field:` and the like are just characters. Host names, DNS aliases, IP addresses, KB numbers (`KB-0031`, `kb31`), certificate thumbprints and external ids are matched exactly and come first; otherwise a system's name or alias counts most, then a knowledge entry's title, a component's name, short values and long text. From four letters a word also matches as the start of a word and with a typo (two from eight letters). Filters (each may repeat): `kind` (`system`, `component`, `field`, `knowledgeEntry`, `attachment`), `type`, `class`, `template` (ids), `owner`, `environment`; archived records only with `archived=true`. Each hit says where it matched (a field, a knowledge entry, a file and its page or sheet), why it ranked, and has a snippet: HTML with the text escaped and the matches in `<mark>`; its record says its system's type, its owner and its template, and a hit on a record's name or an entry's title has `context` (the short description, or the entry's first text). The counts give the hits for every value of every filter. `GET search/quick` gives up to three systems and components, knowledge entries, hosts (names and addresses starting with a one-word query) and attachments, for the top bar, with how many hits the query has (`total`, as `GET search` counts them) and how many each group has. Searches have a rate limit of their own (`Api:Limits:SearchRequestsPerWindow`).

```bash
curl -s -b jar "$B/search?q=hhr" | jq '.hits[] | {title, kind, reason, snippet}'
~~~~

In `README.md`, replace:

~~~~markdown
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST $B/search/rebuild
```

Attachments are searched by their names and the text inside: PDF, Word, Excel, PowerPoint, text, CSV, Markdown and log files are read when they are uploaded, up to 1 MB of text a file and 15 seconds; pictures are not (there is no OCR), nor are archives, Visio drawings or older Office files. A file that can't be read is kept, and found by its name. Files uploaded before search existed are read once in the background when VITALS starts.

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database.
~~~~

with:

~~~~markdown
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST $B/search/rebuild
```

In the app, the top bar's search box (press `/` or Ctrl K, ⌘ K on a Mac, from anywhere but a text field) shows quick results after two characters: the arrow keys move through them, Enter opens one, and Enter with none chosen (or "See all results") opens the Search page. The Search page (`/search`, the rail's Search) shows the results with where each matched and why, filters with counts (kind, system type, class, template, owner, environment, archived), and pages of them, rows per page saved as your preference; the query, filters and page are in its address, so a search can be bookmarked and shared (`/search?q=payroll&kind=knowledgeEntry&class=A`). Snippets are shown as text, never as HTML.

Attachments are searched by their names and the text inside: PDF, Word, Excel, PowerPoint, text, CSV, Markdown and log files are read when they are uploaded, up to 1 MB of text a file and 15 seconds; pictures are not (there is no OCR), nor are archives, Visio drawings or older Office files. A file that can't be read is kept, and found by its name. Files uploaded before search existed are read once in the background when VITALS starts.

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database.
~~~~

In `README.md`, replace:

~~~~markdown

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

~~~~

with:

~~~~markdown

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). The Dashboard is a placeholder until sub-project 5. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- There is no sort but best match, and a host name in a snippet has each of its words marked.
- Owners are counted under the first spelling met.
- Each server trims the feed hourly without coordinating with the others; the batches keep that cheap.
~~~~

with:

~~~~markdown
- There is no sort but best match, and a host name in a snippet has each of its words marked.
- Owners are counted under the first spelling met.
- Each server trims the feed hourly without coordinating with the others; the batches keep that cheap.

## 2026-10-07: Sub-project 4b (search: the screens)

**The API gives the screens what the samples show.** A hit's record says its system's type (the lookup's label), its owner and its template (id and name); a hit says its `context`, a record's short description or a knowledge entry's first text (at most about 180 characters, cut at a word), shown when its name or title matched rather than the name again; `GET search/quick` says how many hits the query has (`total`, the kind counts summed, as `GET search` counts them) and how many each group has. *Why:* the samples' "Vended system › Class A › Dana Whitfield", "Interface component", "3 of 5" and "See all 27 results"; one request rather than a second search a keystroke.

**Snippets are never HTML in the page.** The client reads a snippet as runs of text: only the exact tags `<mark>` and `</mark>` and the five escapes the API writes mean anything; any other `<` stays text. The templates show each run as text inside `<mark>` or not; there is no `innerHTML` and no `bypassSecurityTrust…` anywhere in search. Titles, places and contexts are text the client marks itself. *Why:* spec 4 section 5 escapes on the server; the client adds a second wall, so a bug in either never becomes markup.

**Close spellings are told on the client.** A mark is "as typed" when a word in it starts with a word of the query (folded as the index folds them); it is cut to that start ("Harb" of "Harbor"), and marks a separator splits are joined when the query has them together ("hrsql-p01", a quoted phrase). A hit whose marks are all close spellings gets the dashed stamp; when every hit on the page is one, the line under the box says "No exact match for harbr. Showing close spellings: harbor." with "Search for exactly “harbr”" (the word quoted). The API has no "Search instead for" suggestion, so the page offers none. *Why:* the samples' dashed stamp and line, without another API field.

**The URL is the search.** `/search?q=…&kind=…&type=…&class=…&template=…&owner=…&environment=…&archived=true&page=2`, the API's own names and values, only what is set. What a URL says is only ever text: the query cut to 200 characters, each filter to 50 values of at most 200, a page that isn't a whole number from 1 is page 1, a page past the first 1,000 results asks for the last one there is; the API checks the rest. Every change is a navigation (Back goes back through them); a page past the end, or past the first 1,000 results, goes to the last page there is (in place of the address); an edit in the box survives a filter change; a new query keeps the filters and goes to page 1, a filter goes to page 1, Clear and the examples start afresh. *Why:* spec 4 section 3 ("shared and bookmarked").

**The Search page, as the sample.** Filters on the left (folded into a panel under 900 px): kinds, system types and environments as check boxes with counts (grey at 0), classes as plates, templates and owners as selects ("Any template"), and Include archived (a switch: "1 more result", from the archived count). Applied filters are chips that remove themselves. Each result: its tag (a field's by its type: Server, URL, Contact, Secret, Certificate), the KB number or the page or sheet, its title linked to its record's page (at the entry, at the attachments), where it sits, its text, the meter from `strength`, the reason stamp, "Listed first" for an exact match; other pages of a file on the same page of results fold into "Also on pages 5 and 8". Rows per page ("Show") with the size saved as `pageSizes.search` (25 unless set, 100 at most), the pager under the results, the focus on the results after a page change, and "Showing the first 1,000 of 1,234" past the API's limit (the pages stop where the API does: 33 pages of 30). The results and the line under the box are always for the search they answer, while the next one loads. The browser's title starts with the query ("payroll · Search · VITALS"), so it is in the browser's history as the address already is; the page's box has a shorter placeholder on a phone. Left out of the samples: the time a search took, the sort (best match only), file sizes, "both terms", and the dates on quick results' entries (none is in the API). The empty page's examples and "“harb” finds Harbor HR" are the sample data's words. *Why:* spec 4 section 3; the approved sample.

**No results says what to try.** Removing a filter, each applied filter with how many results there are without it, or else clearing them all with how many results there are without any (one-hit searches, at most 9, only in this state; a count that fails is unknown, never 0); fewer words for a query of three or more (a hit needs half of them), each a search to try; archived records, with how many match; the spelling. *Why:* the sample's "Filtered to nothing" and "Only archived".

**The top bar's box.** A combobox and grouped listbox, as the record picker: after 2 characters and 120 ms it asks `GET search/quick`, an answer to text since changed is dropped (and nothing of it can be chosen, by keyboard or mouse), a group with an exact match comes first, groups show "of N" when there are more, hosts (by the start of their name) have their own group, and the last row is always the Search page ("See all 22 results for “harb”", or "Search again, including archived records" when nothing matched). Arrows, Enter, Escape (the list, then the box), Tab; none of them while an input method composes. Each row says to a screen reader what it is, where, why it matched and, for text inside a body or file, that text; a host row starts with the host. "/" and Ctrl K (⌘ K on a Mac; the key's place too, for other keyboard layouts) focus it from anywhere, except while typing in a text field, a select or rich text, while an input method composes, or with a dialog open; Ctrl Shift K and Alt / are left alone. Where the box isn't shown (a phone's Search page) they go to the page's own box. Under 700 px it opens as a full-screen sheet with Cancel (the page behind doesn't scroll); under 520 px it has a row of its own, and on the Search page it is left out (that page has its own box). The box loads just after the frame (`@defer (on immediate)`, drawn inert until then): the initial bundle stays under its 550 kB budget (546 kB). *Why:* spec 4 sections 3 and 4; the sample; searches' own rate limit.

**Field hits open their record's page at the top.** Knowledge entries open at their anchor and attachments at the record's attachments; the record page has no anchor for a single field yet. *Why:* the hit carries the field's key and section title, not the section's anchor.

**The samples' words for two reasons.** "Short description" and "Tags" from the API read "In short description" and "In tags". *Why:* the samples.

**An independent review read the plan and code as they were written,** with a security lens on snippet rendering, URL-carried queries and the keyboard shortcuts. It found the snippet path, navigation and URL handling sound (no HTML from the API ever reaches the page; links are the app's own routes and the server's ids). Found and fixed: an answer to older text could be shown and opened while the newer search waited; Enter and the arrows acted during an input method's composition; a page past the end showed nothing, and page sizes that don't divide 1,000 offered a page the API doesn't serve; host rows didn't say their host to a screen reader; a failed count read as "no results without it"; the line under the box and the marks described the last answer under a new query; the focus was lost after a suggested filter's chip; a page past the first 1,000 results stayed in the address; "Use fewer words" was offered where fewer can't find more; Ctrl K missed other keyboard layouts; a query cut at 200 could split an emoji; the exact group wasn't first; "Use fewer words", "Without any, N results match", the browser's title and the phone's placeholder were missing; tests now cover each, the phone's sheet and the shortcut rules, and the quick totals' test compares with the API's own count. *Why:* the brief.

**Accepted for now (4b):**
- A short host name (`hrsql-p01`) is found by its words and, in the quick results, by its start; only a whole host name is an exact match (4a), so the samples' "Exact" stamp on `hrsql-p01` appears for `hrsql-p01.corp.riverton.example`.
- Close spellings are judged from the marks on the page of results, not across every result.
- The initial bundle has 4 kB left under its budget.
- The phone's sheet is a full-screen layer, not a modal dialog: a screen reader can still reach the page behind it.
- Pages of one file fold into one result only within a page of results, so a page can show fewer rows than its size.
- The quick results' "nothing matches" text sits outside the listbox (the sample has it inside), so the listbox holds only options.
- Host rows don't say the server's environment, address or a DNS alias's target, and the hosts group has no "of N": the API doesn't give them.
~~~~

- [ ] **Step 2: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README and design log for 4b: the search screens; 4b's decisions

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Sub-project 4b exit criteria

Run, with ports 5180 and 4200 free:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   101, Skipped:     0, Total:   101
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   815, Skipped:     0, Total:   815
      Tests  732 passed (732)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  97 passed
~~~~

- `dotnet build` reports 0 warnings; the five .NET test projects pass with the counts above; the client's unit tests, lint, `check:api` and the build checks pass (no budget warning); Playwright passes every test.
- A search for Harbor HR's alias, a typo, a host name, a KB number and the text inside an uploaded file finds what the guide expects, first; filters with counts narrow the results and live in the URL; the top bar's dropdown works from the keyboard; axe finds nothing in light or dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written (Decision 74).
- [ ] `docs/design-log.md` has the 4b section (Task 7) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** (filled in by the last commit: the base commit, the final counts, any divergence from this plan, reviews.)

## Next: sub-project 5 (the dashboard and reminders)

Sub-project 5 is the dashboard and reminders (the guide's "Dashboard" and review reminders): the rail's Dashboard item and the start page (the Systems list until then, `app.routes.ts`).

- **For 5:**
  - The initial bundle has 4 kB left under its 550 kB warning budget: a dashboard as the start page should load lazily, as every screen but the shell does, and anything new in the shell can follow the search box's `@defer`.
  - `search/search-hits.ts` turns any search hit into what a screen shows (tag, title, place, link), and `GET search` with `pageSize=1` counts anything search finds, should the dashboard want either.
  - The record page has no anchor for a single field; a field hit opens its record at the top (Decision 72). A field anchor would serve search and the dashboard's reminders alike.
- **For Michael:**
  - The samples' "Exact Host name" on `hrsql-p01` appears for the whole name (`hrsql-p01.corp.riverton.example`): 4a matches only whole host names exactly; `hrsql-p01` finds the servers by their words, and the quick results by the start of their name. Should a host's first label (`hrsql-p01`) count as exact too? That is a change to 4a's exact terms.
  - Left out of the samples because the API doesn't give them (Decision 69): the time a search took ("29 ms"), sorting, file sizes, "Both terms" / "2 of 3 terms", dates on quick results' entries, and hosts' environment, address and alias target. Any of them can be added to the API later.
  - The empty page's examples (Harbor HR, HRIS, hrsql-p01, KB-0031…) and "“harb” finds Harbor HR" are the sample data's words, as in the approved sample; in a real estate they search for those words. Keep them, or word them generically?
  - The phone's search sheet is a full-screen layer rather than a modal dialog (a screen reader can still reach the page behind it); making it one is a small follow-up.
  - Still open from 4a-2 "Next": Lucene.NET's licence notice (one helper class under the Microsoft Limited Public License).
