# VITALS sub-project 4b: search, the screens. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 4b (spec 4 section 3 "4b", sections 4 to 6, and section 9, Michael's decisions for 4b): the screens on the search 4a built, and what they need of the API. The top bar gets its search box: "/" or Ctrl K (⌘ K) focuses it from anywhere except while typing in a field; after 2 characters and a short pause a dropdown shows up to three systems and components, knowledge entries, hosts and attachments, grouped, each with a plate that says what it is, the match marked and why it matched (an entry's date, a file's size, a host's environment and what a DNS alias points at); the arrow keys move through them, Enter opens the one selected, and Enter with nothing selected or the last row ("See all 22 results for “harb”") opens the Search page; on a phone the box opens a full-screen search sheet that is a true modal dialog. The Search page (`/search`) has the query box, the line that says how the search was read, how many results and how long the search took, the Sort menu (best match, newest, system name), filters with counts on the left (kind, system type, class, template, owner, environment, archived) and the applied ones as chips, the results with their source, snippet, reason stamp (solid as typed, dashed for a close spelling, a dark "Exact" key first) and how many terms matched, pages with the size saved per user (`pageSizes.search`), and the query, filters, sort and page in the URL; with no query it says what search understands in general words, with no results what to try (removing a filter, with how many results each brings back; archived records; spelling), and while the index is rebuilt that results may be incomplete. A host's first label is an exact host name (`hrsql-p01`). The rail's Search item stops being a placeholder. Snippets are never put into the page as HTML.

**Architecture:**
- **Index (Tasks 2 and 3):** a host's first label with a digit is a second exact term (`ExactTerms.Hosts`); documents keep their date, a file its size and a server or host name the host it names (`SearchHostInfo`); the index sorts by best match, the newest or the system's name (`SearchSort`), and each hit says which of a server's names matched (`Host`) and how many of the query's terms (`TermsMatched` of `TermsTotal`). The index format is 2, so every server rebuilds once.
- **API (Tasks 1 and 4):** a hit's record gains its system's type, its owner and its template (id and name); a hit gains `context` (a record's short description or an entry's first text, for a hit on its name or title), `termsMatched`, `termsTotal`, `date` and `host` (`name`, `environment`, `address`, `aliasOf`), an attachment `sizeBytes`; `GET search` takes `sort` (`best`, `newest`, `system`; anything else is a validation problem); both searches say `tookMs`, and `GET search/quick` `total` and each group's total. Client types regenerated.
- **Client, `client/src/app/search/` (new):** `search-text.ts` (the API's query parser in TypeScript; snippets read as runs of text and marks, never HTML; close spellings told from typed words), `search-state.ts` (a search in the URL and in `GET search`'s parameters, the sort among them), `search-hits.ts` (a hit as the screens show it: tag, title, place, text, reason, terms, link, a host's line, what a screen reader hears), `search.service.ts` (quick results; a search's total), `quick-search.ts` (the top bar's combobox, and on a phone the modal search sheet), `search-page.ts` and `.html` (the page, reading `GET search` with `httpResource`), `testing.ts` (hits for the tests).
- **Client, elsewhere:** the shell's top bar holds the box (`@defer (on immediate)`, so the first screen's bundle stays inside its 550 kB budget); `/search` routes to the page; `pageSizes.search`; the pager can leave out rows per page and the focus; `styles/search.css` (the samples' own block, the sheet as a dialog) and two size tokens.
- **No migration; no new package.** Lucene.NET's licence is recorded as accepted.

**Tech Stack:** .NET 10, Lucene.NET 4.8, xUnit, Angular 22 (signals, `httpResource`, `@defer`, native `<dialog>`), Vitest, Playwright with axe, as before.

**Spec:** spec 4 (`docs/superpowers/specs/2026-10-07-vitals-search-design.md`) section 3 "4b", sections 4, 5 and 6, and section 9 ("Decisions for 4b", Michael, 2026-10-07). **Samples (approved by Michael on 2026-10-07):** `docs/design-samples/sub-project-4/quick-results.html` and `search-page.html`; Direction A's Search screen (its Sort menu) and top bar search box in `docs/design-samples/direction-a-nameplate.html`. **Earlier plans:** `docs/superpowers/plans/2026-10-07-sub-project-4a-1-text-feed-index.md` and `...-4a-2-query-and-api.md` ("Next: 4b").

**Out of scope here:** field prefixes, saved searches, analytics, OCR, per-record permissions (spec 4 section 7); a "Search instead for" suggestion (the API offers none; Decision 67); sorting the quick results (always best match).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| The Search page (`/search`) as in the approved sample: the query box; filters on the left (type, class, template, owner, environment, kind, archived) with counts; results showing source, snippet and why each ranked (spec 4 section 3 "4b"; search-page.html) | Tasks 6 and 8, Decisions 68 and 69 |
| Paged, with the page size saved per user (`pageSizes.search`) (spec 4 section 3) | Task 8, Decision 69 |
| The query and filters kept in the URL, so a search can be shared and bookmarked (spec 4 section 3) | Tasks 5 and 8, Decision 68 |
| Empty, no-results and "Search is being rebuilt; results may be incomplete" states (spec 4 sections 3 and 5) | Task 8, Decisions 69 and 70 |
| Snippet markup safe: highlighted segments rendered without innerHTML of server text (the brief; spec 4 section 5) | Tasks 5, 7 and 8, Decision 66 |
| The "Search instead for" suggestion if the API offers one (the brief) | It doesn't; close spellings are said, with "Search for exactly", Decision 67 |
| The top bar's box: "/" or Ctrl K focuses it from anywhere except while typing in a field; a dropdown after 2 characters with a short delay, grouped (systems and components, knowledge entries, hosts, attachments); arrows and Enter; Enter with nothing selected or "See all results" opens the Search page; the record picker's combobox and listbox pattern (spec 4 section 3 "4b"; quick-results.html) | Task 7, Decision 71 |
| The quick results should wait for typing to pause and drop answers to older queries (4a-2 "Next: 4b": searches' own rate limit) | Task 7, Decision 71 |
| The mobile layout as in the sample (a full-screen sheet with Cancel; the top bar's box on a row of its own; filters folded into a panel) | Tasks 7 and 8, Decisions 69 and 80 |
| The rail's Search item stops being a placeholder (spec 4 section 3) | Task 8 |
| `strength` drives the sample's meter, `reason` its words; `rebuilding` the notice (4a-2 "Next: 4b") | Tasks 6 and 8 |
| What the samples show that the 4a API didn't give: where a record sits (type, owner, template), a name hit's context, quick results' totals ("of 5", "See all 27 results") | Task 1, Decision 65 |
| **Exact host names:** a host's first label counts as an exact host name, `hrsql-p01` matching `hrsql-p01.corp.riverton.example` with "Exact · Host name"; a change to 4a's exact terms (spec 4 section 9) | Task 2 (code and tests), Tasks 6, 7 and 9, Decision 75 |
| **Empty-page examples** worded generically ("a system's name", "an alias", "a host name", "a KB number") (spec 4 section 9) | Task 8, Decision 79 |
| **The phone's search sheet is a true modal dialog** (spec 4 section 9): native `<dialog>` with `showModal()`, focus kept in it, Escape closes it, axe clean | Tasks 7 and 9, Decision 80 |
| **Lucene.NET's licence accepted**, recorded in the design log and the README (spec 4 section 9) | Task 10, Decision 81 |
| **The API gives what the samples show** (spec 4 section 9), in `GET search` and `GET search/quick`, with OpenAPI, tests and regenerated client types: the time a search took (`tookMs`); sorting (`sort` = `best`, `newest`, `system`, validated; a Sort menu on the Search page; in the URL when not the default); attachment file sizes (`sizeBytes`); how many of the query's terms a hit matched (`termsMatched`, `termsTotal`: "Both terms", "2 of 3 terms"); dates on quick results' knowledge entries (`date`); host hits' environment, address and, for a DNS alias, what it points at (`host`) | Tasks 3 and 4 (index and API), Tasks 5 to 9 (screens), Decisions 76 to 78 |
| Escaping and sanitising kept for the new fields; `sort` validated (400 otherwise); the URL carries `sort` when not the default (the brief) | Tasks 4, 5 and 8, Decisions 66, 68 and 77 |
| Client: `search/` holds the page, the dropdown and a `SearchService`, with `httpResource` for reads; the box lives in the shell (spec 4 section 4) | Tasks 7 and 8 |
| Client tests: the page, its states, the URL, the dropdown and keyboard, "/" and Ctrl K (spec 4 section 6) | Tasks 5 to 8 |
| Playwright: Harbor HR by alias, a typo, a host name (and `hrsql-p01` exactly), a KB number, attachment text; filters; sort; the extras; the dropdown by keyboard; the phone's modal sheet; axe in light and dark; screenshots (spec 4 sections 3 and 9; the brief) | Task 9 |
| An independent review of the plan and code, with a security lens on snippet rendering, URL-carried queries, keyboard shortcuts, the new response fields and the sort parameter (the brief) | Done while the plan was written; its findings are folded in (Decision 74) |
| Exit criteria are the plan's own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "Sub-project 4b exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 4a-2's (58 to 64). Task 10 records Decisions 65 to 81 in `docs/design-log.md`.

65. **The API gives the screens what the samples show** (Task 1). A hit's record gains `type` (its system's type as the lookup labels it, "Vended"), `owner`, `templateId` and `template` (the name); a hit gains `context`, a system's or component's short description or a knowledge entry's first text (symptoms, cause or solution), white space collapsed and cut at a word before 180 characters with "…", null for fields and attachments; `GET search/quick` gains `total` (the records group's kind counts summed: the kind filter is left out of its own counts, so this is every active hit, as `GET search` counts them) and `recordsTotal`, `knowledgeTotal` and `attachmentsTotal`. Spec 4 section 9 adds more (Decisions 75 to 78). *Why:* the samples' "Vended system › Class A › Dana Whitfield", "Interface component", the template plates ("IFC"), a name hit's description rather than its name twice, "3 of 5" and "See all 27 results", in one request a keystroke rather than two.
66. **Snippets are never HTML in the page.** `snippetRuns` reads the API's snippet as runs: only the exact tags `<mark>` and `</mark>` and the five escapes the API writes (`&amp; &lt; &gt; &quot; &#39;`) mean anything; any other `<`, a stray closing tag or a nested opening tag stays text. Every template shows each run as interpolated text inside `<mark>` or not; there is no `innerHTML`, `[innerHTML]` or `bypassSecurityTrust…` in search. Titles, places, contexts, host lines and labels are plain text the client marks itself. *Why:* the brief; spec 4 section 5 escapes on the server, and the client is a second wall.
67. **Close spellings are told on the client, and there is no "Search instead for".** A mark is as typed when a word in it (folded as the index folds words: lower case, accents off, runs of letters and digits) starts with a word of the query; a one-word typed mark is cut to that start ("Harb" of "Harbor"); marks a separator splits are joined when the query has them together ("hrsql-p01", a quoted phrase). A hit whose marks are all close spellings gets the dashed stamp and dashed marks; when every hit on the page is one, the line under the box says "No exact match for harbr. Showing close spellings: harbor." with "Search for exactly “harbr”" (the words quoted), and the foot says "Close spellings shown with a dashed line". The API offers no suggestion, so none is made up. The line also says an exact term ("kb31 is a knowledge entry number, so KB-0031 comes first.", or under another sort only "kb31 is a knowledge entry number."), phrases and exclusions ("Showing results for the phrase session expired, leaving out sftp."), archived records included, and words past the sixteenth left out. *Why:* the samples' stamp, marks and line without another API field; the brief ("if the API offers one").
68. **The URL is the search.** `/search?q=…&kind=…&type=…&class=…&template=…&owner=…&environment=…&archived=true&sort=newest&page=2`: the API's own names and values (`kind=knowledgeEntry`, template ids), only what is set (`sort` only when not best match). What a URL says is only ever text: the query cut to 200 characters (never inside an emoji), each filter to 50 distinct values of at most 200 characters, a sort the API doesn't know is best match, a page that isn't a whole number from 1 is page 1; the API checks the rest. Every change is a navigation, so Back goes back through them; a new query keeps the filters and the sort and goes to page 1, as do a filter and a sort; Clear and "Search for exactly" start afresh; an edit in the box survives a filter change; a page past the end (an old bookmark) or past the first 1,000 results is replaced by the last page there is. The browser's title starts with the query ("payroll · Search · VITALS", the title strategy's `titleQuery`), so the query is in the browser's history, as the address already is. *Why:* spec 4 sections 3 and 9 ("shared and bookmarked"; the URL carries `sort` when not the default).
69. **The Search page, as the sample.** The query box (Enter searches; a shorter placeholder on a phone) with the line that says how the search was read, "N results · 29 ms" (`tookMs`), "Sort" (Decision 78) and "Show" (rows per page: 10, 25, 50 or 100, saved as `pageSizes.search`, 25 unless set). Filters on the left, folded into a panel under 900 px with "Show results": kinds, system types and environments as check boxes with counts (grey at 0), classes as plates (a plate at 0 that isn't chosen is disabled), templates and owners as selects ("Any template", then "Vended System (3)"), and Include archived as a switch ("1 more result", from the archived count; "Archived records are shown, hatched"); the applied filters are chips that remove themselves (the focus goes to the next chip, or the box), with Clear all. Each result: its tag (a field's by its type: Server, Host name, IP address, URL, Contact, Secret, Certificate, Link, Reference, else Field; a hit on a server's DNS alias "DNS alias"), the KB number or the page, sheet or slide, "Archived" hatched; its title linked to its record's page (Decision 72), host names and file names monospaced, a DNS alias's own name when it matched; where it sits (a host's environment last); its text (the snippet, "Also known as" before an alias, the context for a name or title, a file's kind and size for a file name, and for a hit on a host's name or address what it is and where: "Server in Harbor HR · Production · 10.20.6.30", "DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01 · Production"); "Also on pages 5 and 8" for other pages of the same file on this page of results; the meter (`strength`), the reason stamp, and "Listed first" for an exact match under best match, else the terms matched ("Both terms", "All 3 terms", "2 of 3 terms", for queries of two or more). The foot says how the results are ordered and has the pager (no rows per page there; after a page change the focus goes to the results). The pages stop where the API does: the first 1,000 results, and only whole pages of them (33 pages of 30), with "Showing the first 1,000 of 1,234. Narrow the search to see the rest." The results, their marks and the line under the box are always those of the search they answer while the next loads. While the server's index is rebuilt, the notice "Search is being rebuilt; results may be incomplete" with Search again. Left out of the samples: a server's role in the host line and the address in the monospaced face (the API gives no role; the snippet shows a match in it). *Why:* spec 4 sections 3 and 9; search-page.html.
70. **No search, no results.** With no query the page is the legend of what search understands, in general words (Decision 79). With no results: "Nothing matches “…”" (with "with these filters") and what to try: removing a filter, each applied filter with how many results there are without it (only the ones that bring some back), or else clearing them all, with how many results there are without any (one-hit searches, at most 9, only in this state; a count that fails is unknown, never 0, and says so); fewer words, for a query of three or more (a hit needs half of them; with one or two, one is enough, so fewer can't find more), the first three each a search; including archived records ("1 archived record matches", Show archived results, which moves the focus to the results); the spelling ("Close spellings are already included, and the start of a word is enough."). *Why:* the samples' "No results", "Filtered to nothing" and "Only archived".
71. **The top bar's box** (`QuickSearch`, in the shell). A combobox and grouped listbox like the record picker's. After 2 characters and 120 ms it asks `GET search/quick`; typing again drops the answer on its way, and nothing of the last one can be chosen (by keyboard or mouse) until the new one comes. Groups: systems and components, knowledge entries, hosts (by the start of their name), attachments, each with its count and "of N" when there are more; a group with an exact match comes first. Each row has its plate (class letter, template code, KB number, file type, server), the match marked, a second line and its stamp ("Page 3" for a file's page): a knowledge entry found by its title or number says where it is and its date ("Harbor HR › Payroll export feed · Sep 12, 2026"), a file found by its name its kind and size ("PDF · 640 KB"), a host what it is, where, its environment, its address when that matched, and for a DNS alias the server it points at ("DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01 · Production"). A screen reader hears what it is, where, why and, for text inside a body or file, that text; a host row starts with the host. The last row is always the Search page: "See all 22 results for “harb”", or "Search again, including archived records" when nothing matched. Arrows move (the last row included), Enter opens the row selected or the Search page, Escape closes the list then clears the box then leaves it, Tab closes; none of them while an input method composes. "/" and Ctrl K (⌘ K; by the key's place too, for other layouts) focus it from anywhere except while typing in a text field, a select or rich text, while composing, or with a dialog open; Ctrl Shift K and Alt / are left alone; where the box isn't shown (a phone's Search page) they go to that page's box. On a phone it opens the search sheet (Decision 80); under 520 px it has a row of its own, and on the Search page it is left out. Failures say why (a 429's own words) with Try again. The shell loads it with `@defer (on immediate)`, drawn inert until then, so the initial bundle stays inside its 550 kB warning budget (547 kB). *Why:* spec 4 sections 3, 4 and 9; quick-results.html; searches' own rate limit (4a-2 "Next").
72. **Where a hit opens.** Its record's page (`/systems/{id}` or `/components/{id}`); a knowledge entry at its anchor (`#kb-0031`), an attachment at the record's attachments (`#sec-panel-attachments`); a field at the top of its record, which has no anchor for one field yet. *Why:* the hit carries the field's key and section title, not the section's anchor.
73. **The samples' words for two reasons.** The API's "Short description" and "Tags" read "In short description" and "In tags"; every other reason as the API gives it. *Why:* the samples.
74. **An independent review** read the plan and its code while they were written, with a security lens on snippet rendering, URL-carried queries and the keyboard shortcuts, and, for the 4b decisions, on the new response fields, the sort parameter and snippet escaping. It found the snippet path, navigation and URL handling sound. Found and fixed: a stale quick answer could be shown and opened while a newer search waited; Enter and the arrows acted during IME composition; a page past the end was empty and page sizes that don't divide 1,000 offered a page the API refuses; host rows didn't say their host to a screen reader; a failed count read as "no results without it"; the line under the box and the marks described the last answer under a new query; the focus was lost after a suggested filter's chip; a page past the first 1,000 results stayed in the address; a stale row could still be clicked; "Use fewer words" was offered where fewer can't find more; Ctrl K missed other keyboard layouts; a cut query could split an emoji; the exact group wasn't first; "Use fewer words", "Without any", the title and the phone's placeholder were missing; the quick totals' test now compares with the API's own count; the e2e file test uses a word of its own, letters only; a screen reader heard "dNS aliases of" (a label's capitals are kept); for the 4b decisions it found the new fields, the sort parameter and snippet escaping sound (a server's names, addresses and environment come with the record every reader gets, whatever columns its page shows; a secret's value never reaches them), and found and fixed: a context cut at 180 characters could split an emoji; a single-label DNS alias could be reported as the server whose first label it shares; the terms count relied silently on the query's clause order; an empty `sort` was refused; "Opening …" wasn't said after the phone's sheet closed; the sheet put the focus in its box after the tap rather than within it (a phone's keyboard may not come up); narrowing the window to a phone's left the dropdown open. Accepted (recorded in the design log): pages of a file fold within a page of results only; the quick results' "nothing matches" sits outside the listbox; a host line has no role; until a server has rebuilt its index to format 2 (seconds after it starts), results show no date or size; the system-name sort puts accented names after z; the first-label rule asks for a digit (Decision 75, "For Michael").
75. **A host's first label is an exact host name when it has a digit** (Task 2; spec 4 section 9). `ExactTerms.Hosts(host)` gives the whole name's term and, when the name has more than one label and the first has a digit, `host:<first label>` too, an `ExactTerm` that remembers its whole name (`Of`). `SearchDocumentSource` indexes every host name (a server's, its DNS aliases, a host name field, a certificate's host) that way; the query side is 4a's (`ExactTerms.Of` already makes `host:hrsql-p01` of the word `hrsql-p01`). The quick results' hosts show the whole host a label stands for, and a whole name or a first label typed in full is exact there too. The index format becomes 2, so every server rebuilds once (4a's rebuild on a format change). *Why:* spec 4 section 9. The digit rule is this plan's: a first label that is a word (`harbor` of a host `harbor.riverton.example`, a certificate's or a host name field's; `sqlprod`; `www`) would otherwise rank that host first, as exact, for a search for the word: above the system called Harbor HR for "harbor hr". It is "For Michael" below.
76. **What the index keeps and finds for the screens** (Task 3). `SearchDocument.Date` (UTC): a knowledge entry's `CreatedAt` (the record page and the Knowledge list date entries by it), an attachment's `UploadedAt`, a record's `UpdatedAt` for the record and its fields; `SearchAttachmentInfo.SizeBytes`; `SearchFieldInfo.Host` (`SearchHostInfo`: name, DNS aliases, environment and addresses, as written) for a server (with a host) or a host name field, read from the value. Two doc values sort: the date in ticks and the system's name in lower case (compared byte by byte, so an accented name sorts after z). `SearchSort.Best` is 4a's order; `Newest` and `System` sort by those, best match first among equals, then by id. `SearchHit.Host` names which of a server's names an exact host term matched (null otherwise); `TermsMatched`/`TermsTotal` count the query's words and phrases a hit matched: phrases always, and for queries of two words or more each word's own clause of the expanded query, its weight made once and its scorer advanced through the page's hits a segment at a time (one or no words: every hit matched them all). *Why:* spec 4 section 9; the same matching the search used, at little cost (the performance test still passes).
77. **The API's extras** (Task 4). `GET search` takes `sort` (`best`, the default, `newest`, `system`, any case); anything else is a validation problem ("Use best, newest or system."). Both searches say `tookMs`, the index's own time, rounded up (labels and serialisation left out). Every hit gains `termsMatched`, `termsTotal`, `date` and `host` (`name`: the alias when one matched, else the server's name; `environment` as the lookup labels it; `address`: the server's IP addresses, comma-separated; `aliasOf` for an alias); an attachment gains `sizeBytes`. Security: a server's host, DNS aliases, addresses and environment and a host name field are values every reader gets with the record (`GET` of the system or component; its page shows the columns its template chooses); secrets contribute only their name, location and owner, as in 4a; the snippet is still escaped before matches are marked, and the new strings are shown as text. `sort` is a closed set, so nothing else reaches the index. *Why:* spec 4 section 9; the brief.
78. **The Sort menu** (Tasks 5 and 8). "Sort" with Best match, Newest and System name sits between the count and "Show", as in Direction A's Search screen; a choice goes to the first page and keeps the query and filters. The foot says "Newest first" or "By system name, best match first within each"; under those an exact match says no "Listed first" (it isn't), and the line under the box no longer says it "comes first". *Why:* spec 4 section 9; Direction A.
79. **The empty page in general words** (Task 8). The legend's examples are plates to read, not searches to run: "a system’s name", "an alias", "a host name", "an IP address", "a KB number" ("KB-0042 and kb42 are the same"), "words from an error message", "words in a runbook", and `"two words"` and `word -other` for phrases and exclusions; "A server’s short name is enough." "Check the spelling" here and in the quick results names no sample record. *Why:* spec 4 section 9.
80. **The phone's search sheet is a true modal dialog** (Task 7). Under 700 px, focusing, tapping or typing in the top bar's box opens `<dialog class="gsheet" aria-label="Search VITALS">` with `showModal()` once drawn: its own combobox (`#gq-sheet`, the same query), Cancel, the same results and its own polite region. The page behind is inert and doesn't scroll (`body.is-searching`); Tab and Shift Tab go round the sheet's controls rather than out to the browser; Escape (in the box, or the dialog's own `cancel`) and Cancel close it, keeping the query, and the browser gives the focus back to the top bar's box, which doesn't reopen it until tapped or typed in; choosing a result or the Search page closes it; a window that grows wider than a phone closes it. *Why:* spec 4 section 9 (4b's earlier full-screen layer let a screen reader reach the page behind it).
81. **Lucene.NET's licence is accepted** (Task 10). The README's Layout row for `Vitals.Search` and the design log say: Apache License 2.0, plus the notices of code it includes, among them one helper class under the Microsoft Limited Public License, limited to Microsoft run-time technology such as .NET. *Why:* spec 4 section 9 (Michael, 2026-10-07).

## Conventions for every task

- Continue on `feature/4b-search-screens`, which already has the spec's section 9 and this plan's first version (commit `a728519`, from `main` with sub-project 4a merged). Commit this revised plan first: `git add docs/superpowers/plans/2026-10-07-sub-project-4b-search-screens.md && git commit -q -m "docs: the 4b plan, revised for Michael's 4b decisions (spec 4 section 9)"` (with your own `Co-Authored-By` trailer). This plan is one pull request; "Status at merge" is filled in by the last commit.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"), after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plan's show `Claude Opus 5.5`; put your own).
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 1 and 4), the client's tests (Tasks 5 to 8) and Playwright (Task 9) do.
- A test that doesn't compile fails its run, so a task's "see them fail" step shows the first compile errors.
- The client's unit tests answer each request themselves (`HttpTestingController`); a page waiting for an answer isn't stable, so the Search page's tests let a navigation or an answer take effect with a timer and `TestBed.tick()` rather than `whenStable()`.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start** (where sub-project 4a ended): Search 99, Core 565, Data 707, Api 810, Export 191 tests; the client 665; Playwright 79. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Core/Search/ExactTerms.cs, SearchDocument.cs                a host's first label; a document's date, a file's size, a host
src/Vitals.Data/Search/SearchDocumentSource.cs                         first labels, dates, sizes, hosts
src/Vitals.Search/Index/IndexFields.cs, ISearchIndex.cs,               sort keys; format 2; the sorts, terms matched, the host matched;
  SearchIndex.Query.cs, SearchIndex.Quick.cs, Query/SearchRequest.cs     quick results' totals and whole hosts
src/Vitals.Api/Contracts/SearchContracts.cs, Search/SearchLabels.cs,   a hit's record, context, terms, date, host, size; sort; tookMs;
  Endpoints/SearchEndpoints.cs                                           quick totals
client/src/app/api/schema.d.ts (regenerated), api/types.ts             the search types
client/src/app/search/ (new)                                           text and snippets, URL state, hits, the service, the box and sheet, the page
client/src/app/shell/shell.ts                                          the box in the top bar (deferred); the Search page marked
client/src/app/app.routes.ts, title-strategy.ts                       /search; the query in the browser's title
client/src/app/preferences/preferences.service.ts                      pageSizes.search
client/src/app/shared/pager.ts, icon.ts                                without rows per page or focus; the paper clip
client/src/styles/search.css (new), tokens.css, styles.css            the samples' search block, the sheet; two sizes
client/e2e/search.spec.ts (new), accessibility.spec.ts, screens.spec.ts, support.ts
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
        Assert.Equal(new string('a', 178) + "…", Vitals.Api.Contracts.SearchHitResponse.Shorten(new string('a', 178) + "😀😀"));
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

        // At the last space before the limit, or else at the limit, never between the two halves of a character (an emoji).
        var cut = collapsed.LastIndexOf(' ', ContextLength - 1);
        var end = cut > 0 ? cut : char.IsHighSurrogate(collapsed[ContextLength - 2]) ? ContextLength - 2 : ContextLength - 1;
        return string.Concat(collapsed.AsSpan(0, end).TrimEnd(), "…");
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

### Task 2: A host's first label is an exact host name

Decision 75 (spec 4 section 9). `ExactTerms.Hosts` gives a host name's exact terms as the index holds them: the whole
name and, when it has more than one label and the first has a digit, the first label too (`host:hrsql-p01`, which
remembers the whole name it is the start of). `SearchDocumentSource` indexes every host name that way, so `hrsql-p01`
finds `hrsql-p01.corp.riverton.example` exactly, first, with the "Exact · Host name" stamp; the quick results' hosts
name the whole host a first label stands for, and a first label typed in full is an exact match there too. The index's
format becomes 2, so every server rebuilds its index once (4a's rebuild on a format change).

**Files:**
- Modify: `src/Vitals.Core/Search/ExactTerms.cs`, `src/Vitals.Core/Search/SearchDocument.cs`, `src/Vitals.Data/Search/SearchDocumentSource.cs`, `src/Vitals.Search/Index/SearchIndex.Quick.cs`, `src/Vitals.Search/Index/ISearchIndex.cs`
- Test: `tests/Vitals.Core.Tests/Search/ExactTermsTests.cs`, `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, `tests/Vitals.Search.Tests/Support/Estate.cs`, `tests/Vitals.Search.Tests/Query/RankingTests.cs`, `tests/Vitals.Search.Tests/Query/QuickTests.cs`, `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`

- [ ] **Step 1: Write the failing tests**
In `tests/Vitals.Core.Tests/Search/ExactTermsTests.cs`, replace:

~~~~csharp
    [Fact]
    public void A_plain_word_is_only_a_host_name_and_an_external_id()
    {
~~~~

with:

~~~~csharp
    [Theory]
    [InlineData("HRSQL-P01.corp.riverton.example.", "host:hrsql-p01")]
    [InlineData("sqlclus01-n1.riverton.example", "host:sqlclus01-n1")]
    [InlineData("web01.riverton.example", "host:web01")]
    public void A_hosts_first_label_with_a_digit_is_a_host_name_too(string host, string label)
    {
        var whole = ExactTerms.Host(host);

        Assert.Equal([whole, new ExactTerm(label, "Host name", whole.Term["host:".Length..])], ExactTerms.Hosts(host));
        Assert.Contains(new ExactTerm(label, "Host name"), ExactTerms.Of(label["host:".Length..]));
    }

    [Theory]
    [InlineData("harbor.riverton.example")]
    [InlineData("payroll-db.corp.riverton.example")]
    [InlineData("hrsql-p01")]
    public void A_first_label_that_is_a_word_or_the_whole_name_adds_nothing(string host)
    {
        Assert.Equal([ExactTerms.Host(host)], ExactTerms.Hosts(host));
    }

    [Fact]
    public void A_plain_word_is_only_a_host_name_and_an_external_id()
    {
~~~~
In `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, replace:

~~~~csharp
            [ExactTerms.Host("hrapp01.riverton.example"), ExactTerms.Host("hr.riverton.example"), ExactTerms.Ip("10.20.30.41")],
            servers[0].Exact);
~~~~

with:

~~~~csharp
            [ExactTerms.Host("hrapp01.riverton.example"), ExactTerms.Host("hr.riverton.example"), ExactTerms.Ip("10.20.30.41"), new ExactTerm("host:hrapp01", "Host name", "hrapp01.riverton.example")],
            servers[0].Exact);
~~~~
In `tests/Vitals.Search.Tests/Support/Estate.cs`, replace:

~~~~csharp
            exact: [ExactTerms.Host("sqlclus01-n1.riverton.example"), ExactTerms.Ip("10.20.30.41")]) with
~~~~

with:

~~~~csharp
            exact: [.. ExactTerms.Hosts("sqlclus01-n1.riverton.example"), ExactTerms.Ip("10.20.30.41")]) with
~~~~
In `tests/Vitals.Search.Tests/Query/RankingTests.cs`, replace:

~~~~csharp
    [InlineData("SQLCLUS01-N1.riverton.example", "Host name")]
    [InlineData("10.20.30.41", "IP address")]
~~~~

with:

~~~~csharp
    [InlineData("SQLCLUS01-N1.riverton.example", "Host name")]
    [InlineData("sqlclus01-n1", "Host name")]
    [InlineData("10.20.30.41", "IP address")]
~~~~
In `tests/Vitals.Search.Tests/Query/QuickTests.cs`, replace:

~~~~csharp
    [InlineData("10.20", "10.20.30.41", "IP address", "<mark>10.20</mark>.30.41")]
    public void A_host_name_or_address_is_found_by_its_start(string query, string host, string reason, string snippet)
    {
        var found = Assert.Single(_estate.Index.Quick(query).Hosts);

        Assert.Equal((_estate.Server.Id, host, reason, snippet), (found.Hit.Document.Id, found.Host, found.Hit.Reason, found.Hit.Snippet));
    }
~~~~

with:

~~~~csharp
    [InlineData("sqlclus01-n", "sqlclus01-n1.riverton.example", "Host name", "<mark>sqlclus01-n</mark>1.riverton.example")]
    [InlineData("10.20", "10.20.30.41", "IP address", "<mark>10.20</mark>.30.41")]
    public void A_host_name_or_address_is_found_by_its_start(string query, string host, string reason, string snippet)
    {
        var found = Assert.Single(_estate.Index.Quick(query).Hosts);

        Assert.Equal((_estate.Server.Id, host, reason, snippet), (found.Hit.Document.Id, found.Host, found.Hit.Reason, found.Hit.Snippet));
    }

    [Theory]
    [InlineData("sqlclus01-n1.riverton.example")]
    [InlineData("SQLCLUS01-N1")]
    public void A_whole_host_name_or_its_first_label_is_an_exact_match(string query)
    {
        var found = Assert.Single(_estate.Index.Quick(query).Hosts);

        Assert.Equal(("sqlclus01-n1.riverton.example", true, 4), (found.Host, found.Hit.Exact, found.Hit.Strength));
        Assert.StartsWith("<mark>sqlclus01-n1", found.Hit.Snippet, StringComparison.Ordinal);
    }
~~~~
In `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, replace:

~~~~csharp
    [Theory]
    [InlineData("  Payroll   and HR\n for staff ", "Payroll and HR for staff")]
~~~~

with:

~~~~csharp
    [Fact]
    public async Task A_hosts_first_label_finds_it_exactly_first()
    {
        await using var host = factory.With();
        var (_, reader, harbor, _) = await EstateAsync(host);

        var hit = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=HRAPP01"))!["hits"]![0]!;
        var found = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp01"))!["hosts"]![0]!;

        Assert.Equal(("field", "Host name", true, 4), (hit["kind"]!.GetValue<string>(), hit["reason"]!.GetValue<string>(), hit["exact"]!.GetValue<bool>(), hit["strength"]!.GetValue<int>()));
        Assert.Equal(
            ("hrapp01.riverton.example", harbor.Id(), true, "<mark>hrapp01</mark>.riverton.example"),
            (found["host"]!.GetValue<string>(), found["hit"]!["record"]!.Id(), found["hit"]!["exact"]!.GetValue<bool>(), found["hit"]!["snippet"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData("  Payroll   and HR\n for staff ", "Payroll and HR for staff")]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'ExactTerms' does not contain a definition for 'Hosts' 
error CS1729: 'ExactTerm' does not contain a constructor that takes 3 arguments 
~~~~

- [ ] **Step 3: First labels as exact terms, and the quick results' whole host**

In `src/Vitals.Core/Search/SearchDocument.cs`, replace:

~~~~csharp
/// <summary>An exact term (spec 4a: hosts, DNS aliases, IP addresses, KB numbers, thumbprints) made by <see cref="ExactTerms"/>, with its reason.</summary>
public sealed record ExactTerm(string Term, string Reason);
~~~~

with:

~~~~csharp
/// <summary>An exact term (spec 4a: hosts, DNS aliases, IP addresses, KB numbers, thumbprints) made by <see cref="ExactTerms"/>, with its reason.</summary>
/// <param name="Of">For a host's first label (<c>host:hrsql-p01</c>), the whole host name it is the start of.</param>
public sealed record ExactTerm(string Term, string Reason, string? Of = null);
~~~~

In `src/Vitals.Core/Search/ExactTerms.cs`, replace:

~~~~csharp
    public const string HostReason = "Host name";
~~~~

with:

~~~~csharp
    public const string HostReason = "Host name";

    /// <summary>What a host name's terms start with.</summary>
    public const string HostPrefix = "host:";
~~~~

In `src/Vitals.Core/Search/ExactTerms.cs`, replace:

~~~~csharp
    public static ExactTerm Host(string host) => new($"host:{host.Trim().TrimEnd('.').ToLowerInvariant()}", HostReason);

~~~~

with:

~~~~csharp
    public static ExactTerm Host(string host) => new($"{HostPrefix}{host.Trim().TrimEnd('.').ToLowerInvariant()}", HostReason);

    /// <summary>
    /// A host name's exact terms as an index holds them: the whole name and, when there is more than one label and the
    /// first has a digit, the first label too, which names the whole host (sub-project 4 spec section 9: <c>hrsql-p01</c>
    /// finds <c>hrsql-p01.corp.riverton.example</c> exactly). A first label with no digit is a word (<c>harbor</c> of
    /// <c>harbor.riverton.example</c>, <c>sqlprod</c>), so a search for that word isn't put behind every host it starts.
    /// </summary>
    public static IEnumerable<ExactTerm> Hosts(string host)
    {
        var whole = Host(host);
        yield return whole;
        var name = whole.Term[HostPrefix.Length..];
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0 && name.AsSpan(0, dot).ContainsAnyInRange('0', '9'))
        {
            yield return new ExactTerm(HostPrefix + name[..dot], HostReason, name);
        }
    }

~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
        var exact = type.GetIndexTerms(value, definition)
            .Select(t => t.Kind switch
            {
                IndexTermKind.Host => ExactTerms.Host(t.Value),
                IndexTermKind.Ip => ExactTerms.Ip(t.Value),
                IndexTermKind.ExternalId => ExactTerms.External(t.Value),
                _ => null,
            })
~~~~

with:

~~~~csharp
        var exact = type.GetIndexTerms(value, definition)
            .SelectMany(t => t.Kind switch
            {
                IndexTermKind.Host => ExactTerms.Hosts(t.Value),
                IndexTermKind.Ip => [ExactTerms.Ip(t.Value)],
                IndexTermKind.ExternalId => [ExactTerms.External(t.Value)],
                _ => Enumerable.Empty<ExactTerm?>(),
            })
~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
            .OfType<ExactTerm>()
            .DistinctBy(t => t.Term)
~~~~

with:

~~~~csharp
            .OfType<ExactTerm>()
            // Whole names before first labels: a host named as one (an alias "app01") is that host, not another's start.
            .OrderBy(t => t.Of is not null)
            .DistinctBy(t => t.Term)
~~~~

In `src/Vitals.Search/Index/SearchIndex.Quick.cs`, replace:

~~~~csharp
    /// <summary>Field values whose host names or addresses start with <paramref name="start"/>, active records only.</summary>
~~~~

with:

~~~~csharp
    /// <summary>
    /// Field values whose host names or addresses start with <paramref name="start"/>, active records only, each with the
    /// whole host it matched (a first label stands for its whole name); a whole name or first label typed in full is an
    /// exact match.
    /// </summary>
~~~~

In `src/Vitals.Search/Index/SearchIndex.Quick.cs`, replace:

~~~~csharp
            var host = term.Term[(term.Term.IndexOf(':', StringComparison.Ordinal) + 1)..];
            var escape = Snippets.HtmlEscape.Instance;
            var snippet = $"<mark>{escape.EncodeText(host[..start.Length])}</mark>{escape.EncodeText(host[start.Length..])}";
            return new QuickHost(new SearchHit(document, term.Reason, snippet, host.Length == start.Length, 4), host);
~~~~

with:

~~~~csharp
            var value = term.Term[(term.Term.IndexOf(':', StringComparison.Ordinal) + 1)..];
            var host = term.Of ?? value;
            var escape = Snippets.HtmlEscape.Instance;
            var snippet = $"<mark>{escape.EncodeText(host[..start.Length])}</mark>{escape.EncodeText(host[start.Length..])}";
            return new QuickHost(new SearchHit(document, term.Reason, snippet, value.Length == start.Length, 4), host);
~~~~

In `src/Vitals.Search/Index/ISearchIndex.cs`, replace:

~~~~csharp
    /// <summary>The document format this build writes; an index committed with another is rebuilt.</summary>
    const int FormatVersion = 1;
~~~~

with:

~~~~csharp
    /// <summary>
    /// The document format this build writes; an index committed with another is rebuilt. 2 (sub-project 4b): hosts'
    /// first labels are exact terms.
    /// </summary>
    const int FormatVersion = 2;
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
Passed!  - Failed:     0, Passed:   105, Skipped:     0, Total:   105
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   571, Skipped:     0, Total:   571
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   816, Skipped:     0, Total:   816
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Core/Search/ExactTerms.cs src/Vitals.Core/Search/SearchDocument.cs src/Vitals.Data/Search/SearchDocumentSource.cs src/Vitals.Search/Index/ISearchIndex.cs src/Vitals.Search/Index/SearchIndex.Quick.cs
git add tests/Vitals.Api.Tests/SearchEndpointsTests.cs tests/Vitals.Core.Tests/Search/ExactTermsTests.cs tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs tests/Vitals.Search.Tests/Query/QuickTests.cs tests/Vitals.Search.Tests/Query/RankingTests.cs tests/Vitals.Search.Tests/Support/Estate.cs
git commit -q -F - <<'EOF'
feat(search): a host's first label with a digit is an exact host name: hrsql-p01 finds hrsql-p01.corp.riverton.example first; index format 2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: What the index keeps and finds for the screens: dates, file sizes, hosts, the sort, the terms matched

Decision 76 (spec 4 section 9). A search document keeps its date (a knowledge entry's, when it was added; an
attachment's upload; a record's last change for the record and its fields), a file its size, and a server or host name
the host it names (`SearchHostInfo`: its name, a server's DNS aliases, environment and addresses, as written). The
index sorts by them (`SearchSort`: best match, the newest, or the system's name; best match first among equals), and
each hit says which of a server's names an exact host term matched (`Host`) and how many of the query's words and
phrases it matched (`TermsMatched` of `TermsTotal`): every phrase, and each word whose own part of the expanded query
matches the hit, found by stepping one scorer a segment through the page's hits, only for queries of two words or more.

**Files:**
- Modify: `src/Vitals.Core/Search/SearchDocument.cs`, `src/Vitals.Data/Search/SearchDocumentSource.cs`, `src/Vitals.Search/Index/IndexFields.cs`, `src/Vitals.Search/Index/ISearchIndex.cs`, `src/Vitals.Search/Index/SearchIndex.Query.cs`, `src/Vitals.Search/Index/SearchIndex.Quick.cs`, `src/Vitals.Search/Query/SearchRequest.cs`
- Test: `tests/Vitals.Search.Tests/Query/HitDetailTests.cs`, `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Search.Tests/Query/HitDetailTests.cs`:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>
/// What the search screens show of a hit beyond 4a (sub-project 4 spec section 9): results sorted by best match, newest
/// or system name; how many of the query's terms each hit matched; which of a server's names a hit on a host matched;
/// and a document's date and a file's size, kept in the index.
/// </summary>
public sealed class HitDetailTests : IDisposable
{
    private static readonly DateTime Monday = new(2026, 10, 5, 9, 0, 0, DateTimeKind.Utc);

    private readonly SearchIndex _index = SearchIndex.InMemory();
    private readonly SearchDocument _server;

    public HitDetailTests()
    {
        var zephyr = Docs.System("Zephyr Payroll");
        var atlas = Docs.System("Atlas Timekeeping");
        _server = Docs.Field(atlas, "environments", "Servers", "atlas-p01.corp.example", exact: [.. ExactTerms.Hosts("atlas-p01.corp.example"), .. ExactTerms.Hosts("payroll-p09.corp.example"), ExactTerms.Ip("10.1.2.3")]) with
        {
            Title = "atlas-p01.corp.example",
            Field = new SearchFieldInfo("environments", "Servers", "Environments", "server", Guid.CreateVersion7(), "atlas-p01.corp.example", new SearchHostInfo("atlas-p01.corp.example", ["payroll-p09.corp.example"], "Production", ["10.1.2.3", "10.1.2.4"])),
            Date = Monday.AddDays(-30),
        };
        var page = Docs.Page(atlas, "atlas-runbook.pdf", 2, "Payroll cutover steps");
        _index.Replace(
            [zephyr.SystemId, atlas.SystemId],
            [
                Docs.Record(zephyr, shortDescription: "Payroll for seasonal staff") with { Date = Monday.AddDays(-10) },
                Docs.Knowledge(zephyr, 7, "Payroll export stops at midnight", "Restart the export job.") with { Date = Monday },
                Docs.Record(atlas, shortDescription: "Time entry that feeds payroll") with { Date = Monday.AddDays(-1) },
                _server,
                page with { Date = Monday.AddDays(-5), Attachment = page.Attachment! with { SizeBytes = 655_360 } },
            ]);
        _index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));
    }

    public void Dispose() => _index.Dispose();

    private IReadOnlyList<SearchHit> Hits(string query, SearchSort sort = SearchSort.Best) =>
        _index.Search(new SearchRequest { Query = query, Sort = sort }).Hits;

    [Fact]
    public void Results_are_sorted_by_best_match_newest_or_system_name()
    {
        string Titles(SearchSort sort) => string.Join(" | ", Hits("payroll", sort).Select(h => h.Document.Title));

        Assert.Equal("Zephyr Payroll | Payroll export stops at midnight | Atlas Timekeeping | atlas-runbook.pdf", Titles(SearchSort.Best));
        Assert.Equal("Payroll export stops at midnight | Atlas Timekeeping | atlas-runbook.pdf | Zephyr Payroll", Titles(SearchSort.Newest));
        Assert.Equal("Atlas Timekeeping | atlas-runbook.pdf | Zephyr Payroll | Payroll export stops at midnight", Titles(SearchSort.System));
        Assert.Equal(
            Hits("payroll", SearchSort.Newest).Skip(2).Select(h => h.Document.Id),
            _index.Search(new SearchRequest { Query = "payroll", Sort = SearchSort.Newest, Page = 2, PageSize = 2 }).Hits.Select(h => h.Document.Id));
    }

    [Fact]
    public void Each_hit_says_how_many_of_the_querys_terms_it_matched()
    {
        (int, int) Terms(SearchHit hit) => (hit.TermsMatched, hit.TermsTotal);
        var two = Hits("payroll export");
        var three = Hits("payroll export cutover");

        Assert.Equal((2, 2), Terms(two.Single(h => h.Document.Kind == SearchHitKind.KnowledgeEntry)));
        Assert.Equal((1, 2), Terms(two.Single(h => h.Document.Title == "Zephyr Payroll")));
        Assert.Equal((2, 3), Terms(three.Single(h => h.Document.Kind == SearchHitKind.Attachment)));
        Assert.Equal((2, 3), Terms(three.Single(h => h.Document.Kind == SearchHitKind.KnowledgeEntry)));
        Assert.All(Hits("payroll"), h => Assert.Equal((1, 1), Terms(h)));
        Assert.All(Hits("\"export stops\" midnight"), h => Assert.Equal((2, 2), Terms(h)));
    }

    [Theory]
    [InlineData("atlas-p01", "atlas-p01.corp.example")]
    [InlineData("PAYROLL-P09.corp.example", "payroll-p09.corp.example")]
    [InlineData("payroll-p09", "payroll-p09.corp.example")]
    public void A_hit_on_a_server_says_which_of_its_names_matched(string query, string host)
    {
        var hit = Hits(query)[0];

        Assert.Equal((_server.Id, true, host), (hit.Document.Id, hit.Exact, hit.Host));
    }

    [Fact]
    public void An_address_names_no_host_and_the_quick_results_name_the_host_found()
    {
        var byAddress = Hits("10.1.2.3")[0];
        var found = Assert.Single(_index.Quick("payroll-p").Hosts);

        Assert.Equal((_server.Id, null), (byAddress.Document.Id, byAddress.Host));
        Assert.Equal(("payroll-p09.corp.example", "payroll-p09.corp.example"), (found.Host, found.Hit.Host));
    }

    [Fact]
    public void A_hit_keeps_its_date_its_files_size_and_its_servers_names_environment_and_addresses()
    {
        var page = Hits("cutover")[0].Document;
        var host = Hits("atlas-p01")[0].Document.Field!.Host!;

        Assert.Equal((Monday.AddDays(-5), DateTimeKind.Utc, 655_360L), (page.Date, page.Date.Kind, page.Attachment!.SizeBytes));
        Assert.Equal(
            ("atlas-p01.corp.example", "payroll-p09.corp.example", "Production", "10.1.2.3, 10.1.2.4"),
            (host.Name, string.Join(", ", host.Aliases), host.Environment, string.Join(", ", host.Addresses)));
    }
}
~~~~

In `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, replace:

~~~~csharp
        Assert.Contains(new SearchPart(SearchPartKind.Short, "In Servers", "Application"), servers[0].Parts);

~~~~

with:

~~~~csharp
        Assert.Contains(new SearchPart(SearchPartKind.Short, "In Servers", "Application"), servers[0].Parts);
        Assert.Equivalent(new SearchHostInfo("hrapp01.riverton.example", ["hr.riverton.example"], "Production", ["10.20.30.41"]), servers[0].Field!.Host, strict: true);
        Assert.Equivalent(new SearchHostInfo("hrapp-dev.riverton.example", [], "Development", []), servers[1].Field!.Host, strict: true);
        Assert.All(documents, d => Assert.Equal(TestData.Now, d.Date));

~~~~

In `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, replace:

~~~~csharp
        var system = await CreateSystemAsync();
        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new()
~~~~

with:

~~~~csharp
        var system = await CreateSystemAsync();
        KnowledgeEntryDetails entry;
        Clock.Advance(TimeSpan.FromDays(2));
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new()
~~~~

In `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, replace:

~~~~csharp
        var document = Assert.Single(await DocumentsAsync(system.Id), d => d.Kind == SearchHitKind.KnowledgeEntry);

        Assert.Equal(($"kb:{entry.Id}", "Payroll export fails with SFTP timeout"), (document.Id, document.Title));
~~~~

with:

~~~~csharp
        var documents = await DocumentsAsync(system.Id);
        var document = Assert.Single(documents, d => d.Kind == SearchHitKind.KnowledgeEntry);

        Assert.Equal(($"kb:{entry.Id}", "Payroll export fails with SFTP timeout"), (document.Id, document.Title));
        Assert.Equal((TestData.Now.AddDays(2), TestData.Now), (document.Date, documents.Single(d => d.Kind == SearchHitKind.System).Date));
~~~~

In `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, replace:

~~~~csharp
        Assert.All(documents, d => Assert.Equal(d.Attachment!.FileName, d.Title));
~~~~

with:

~~~~csharp
        Assert.All(documents, d => Assert.Equal(d.Attachment!.FileName, d.Title));
        Assert.All(documents, d => Assert.Equal((TestData.Now.AddHours(1), 2048L), (d.Date, d.Attachment!.SizeBytes)));
~~~~

In `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`, replace:

~~~~csharp
            SizeBytes = 1,
            Sha256 = new string('0', 64),
            StoragePath = Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now,
~~~~

with:

~~~~csharp
            SizeBytes = 2048,
            Sha256 = new string('0', 64),
            StoragePath = Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now.AddHours(1),
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'SearchSort' does not exist in the current context 
error CS0246: The type or namespace name 'SearchHostInfo' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchSort' could not be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'SearchAttachmentInfo' does not contain a definition for 'SizeBytes' and no accessible extension method 'SizeBytes' accepting a first argument of type 'SearchAttachmentInfo' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: Dates, sizes and hosts in the documents; the sorts and the terms matched in the index**

In `src/Vitals.Core/Search/SearchDocument.cs`, replace:

~~~~csharp
/// <summary>Where a field hit is: the field, its section, its type, and for an item of a list the item.</summary>
public sealed record SearchFieldInfo(string Key, string Label, string? Section, string Type, Guid? ItemId, string? ItemTitle);
~~~~

with:

~~~~csharp
/// <summary>Where a field hit is: the field, its section, its type, for an item of a list the item, and the host it names.</summary>
/// <param name="Host">The host a server or a host name names (sub-project 4 spec section 9); null for other values.</param>
public sealed record SearchFieldInfo(string Key, string Label, string? Section, string Type, Guid? ItemId, string? ItemTitle, SearchHostInfo? Host = null);

/// <summary>
/// A host as a server or host name value names it, as written: its name, the DNS aliases that point at it (a
/// server's), its environment and its addresses. Every reader can read these with the record (its page shows the
/// columns its template chooses).
/// </summary>
public sealed record SearchHostInfo(string Name, IReadOnlyList<string> Aliases, string? Environment, IReadOnlyList<string> Addresses);
~~~~

In `src/Vitals.Core/Search/SearchDocument.cs`, replace:

~~~~csharp
/// <summary>Where an attachment hit is: the file, and its page, sheet or slide (0 for the file's name).</summary>
public sealed record SearchAttachmentInfo(Guid Id, string FileName, int Page, string? PageName);
~~~~

with:

~~~~csharp
/// <summary>Where an attachment hit is: the file, its page, sheet or slide (0 for the file's name), and the file's size.</summary>
public sealed record SearchAttachmentInfo(Guid Id, string FileName, int Page, string? PageName, long SizeBytes = 0);
~~~~

In `src/Vitals.Core/Search/SearchDocument.cs`, replace:

~~~~csharp
    public SearchAttachmentInfo? Attachment { get; init; }
}
~~~~

with:

~~~~csharp
    public SearchAttachmentInfo? Attachment { get; init; }

    /// <summary>
    /// The document's date (UTC), which "Newest" sorts by: a knowledge entry's (when it was added, as the record page
    /// dates it), an attachment's upload, and a record's last change for the record and its fields.
    /// </summary>
    public DateTime Date { get; init; }
}
~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
        return new SearchDocument
        {
            Id = $"record:{record.Id}",
            Kind = record is SystemRecord ? SearchHitKind.System : SearchHitKind.Component,
            Record = info,
            Title = record.Name,
            Parts = parts,
        };
~~~~

with:

~~~~csharp
        return new SearchDocument
        {
            Id = $"record:{record.Id}",
            Kind = record is SystemRecord ? SearchHitKind.System : SearchHitKind.Component,
            Record = info,
            Title = record.Name,
            Parts = parts,
            Date = record.UpdatedAt,
        };
~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
            Parts = parts,
            Exact = exact,
            Field = new SearchFieldInfo(field.Key, field.Label, section.Section.Title, definition.Type, itemId, itemTitle),
        };
    }
~~~~

with:

~~~~csharp
            Parts = parts,
            Exact = exact,
            Field = new SearchFieldInfo(field.Key, field.Label, section.Section.Title, definition.Type, itemId, itemTitle, HostOf(type, value)),
            Date = record.UpdatedAt,
        };
    }

    /// <summary>
    /// The host a server or host name value names: a server's host with its DNS aliases, environment and addresses as
    /// written, or the host name itself. Null for any other value, and for a server with no host.
    /// </summary>
    private static SearchHostInfo? HostOf(IFieldType type, JsonNode? value) => type switch
    {
        ServerFieldType when value is JsonObject server && Text(server["host"]) is { } host =>
            new SearchHostInfo(host, Texts(server["aliases"]), Text(server["environment"]), Texts(server["ips"])),
        HostNameFieldType when Text(value) is { } name => new SearchHostInfo(name, [], null, []),
        _ => null,
    };

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private static List<string> Texts(JsonNode? node) => node is JsonArray items ? [.. items.Select(Text).OfType<string>()] : [];
~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
            Exact = [ExactTerms.Knowledge(entry.Number)],
            Knowledge = new SearchKnowledgeInfo(entry.Id, entry.Number, number, entry.Title),
        };
~~~~

with:

~~~~csharp
            Exact = [ExactTerms.Knowledge(entry.Number)],
            Knowledge = new SearchKnowledgeInfo(entry.Id, entry.Number, number, entry.Title),
            Date = entry.CreatedAt,
        };
~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
            Parts = [new SearchPart(SearchPartKind.Short, "File name", attachment.FileName)],
            Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, 0, null),
        };
~~~~

with:

~~~~csharp
            Parts = [new SearchPart(SearchPartKind.Short, "File name", attachment.FileName)],
            Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, 0, null, attachment.SizeBytes),
            Date = attachment.UploadedAt,
        };
~~~~

In `src/Vitals.Data/Search/SearchDocumentSource.cs`, replace:

~~~~csharp
                Parts = [new SearchPart(SearchPartKind.Long, PageReason(attachment.FileName, extension, page), page.Text!)],
                Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, page.Page, page.Name),
            };
~~~~

with:

~~~~csharp
                Parts = [new SearchPart(SearchPartKind.Long, PageReason(attachment.FileName, extension, page), page.Text!)],
                Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, page.Page, page.Name, attachment.SizeBytes),
                Date = attachment.UploadedAt,
            };
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
/// text ×1); its exact terms into a keyword field; what filters it into doc values (kind, type, class, template, owner,
/// environments, archived); and the whole document, as JSON, into one stored field, which results and snippets read
~~~~

with:

~~~~csharp
/// text ×1); its exact terms into a keyword field; what filters and sorts it into doc values (kind, type, class,
/// template, owner, environments, archived; its date and its system's name); and the whole document, as JSON, into one stored field, which results and snippets read
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
    public const string Exact = "exact";
    public const string Stored = "doc";
~~~~

with:

~~~~csharp
    public const string Exact = "exact";
    public const string Stored = "doc";

    /// <summary>The document's date in ticks, which "Newest" sorts by.</summary>
    public const string Date = "date";

    /// <summary>The system's name in lower case, which "System name" sorts by.</summary>
    public const string SystemSort = "systemName";
~~~~

In `src/Vitals.Search/Index/IndexFields.cs`, replace:

~~~~csharp
            new SortedDocValuesField(Template, new BytesRef(record.TemplateId.ToString())),
            new StoredField(Stored, JsonSerializer.Serialize(Kept(document), Json)),
~~~~

with:

~~~~csharp
            new SortedDocValuesField(Template, new BytesRef(record.TemplateId.ToString())),
            new NumericDocValuesField(Date, document.Date.Ticks),
            new SortedDocValuesField(SystemSort, new BytesRef(record.SystemName.ToLowerInvariant())),
            new StoredField(Stored, JsonSerializer.Serialize(Kept(document), Json)),
~~~~

In `src/Vitals.Search/Query/SearchRequest.cs`, replace:

~~~~csharp
    public bool IncludeArchived { get; init; }

    public int Page { get; init; } = 1;
~~~~

with:

~~~~csharp
    public bool IncludeArchived { get; init; }

    public SearchSort Sort { get; init; } = SearchSort.Best;

    public int Page { get; init; } = 1;
~~~~

In `src/Vitals.Search/Query/SearchRequest.cs`, replace:

~~~~csharp
/// <summary>
/// One hit: the document, the reason it ranked ("Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page
/// 3"), a snippet of HTML-escaped text with the matches in <c>&lt;mark&gt;</c>, whether an exact term matched, and how
/// strong the match is next to the best one, from 1 to 4.
/// </summary>
public sealed record SearchHit(SearchDocument Document, string Reason, string Snippet, bool Exact, int Strength);
~~~~

with:

~~~~csharp
/// <summary>
/// How results are ordered (sub-project 4 spec section 9): best match first (exact matches first, then by score), the
/// newest first (by <see cref="SearchDocument.Date"/>), or by their system's name; the last two best match first among
/// equals.
/// </summary>
public enum SearchSort
{
    Best,
    Newest,
    System,
}

/// <summary>
/// One hit: the document, the reason it ranked ("Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page
/// 3"), a snippet of HTML-escaped text with the matches in <c>&lt;mark&gt;</c>, whether an exact term matched, and how
/// strong the match is next to the best one, from 1 to 4.
/// </summary>
public sealed record SearchHit(SearchDocument Document, string Reason, string Snippet, bool Exact, int Strength)
{
    /// <summary>
    /// For an exact match on a server's or host name's host: which of its names matched, as written (the server's own
    /// name, or one of its DNS aliases). Null for any other hit.
    /// </summary>
    public string? Host { get; init; }

    /// <summary>How many of the query's words and phrases the hit matched (every phrase, and each word it has), of <see cref="TermsTotal"/>.</summary>
    public int TermsMatched { get; init; } = 1;

    /// <summary>How many words and phrases the query looks for.</summary>
    public int TermsTotal { get; init; } = 1;
}
~~~~

In `src/Vitals.Search/Index/ISearchIndex.cs`, replace:

~~~~csharp
    /// The document format this build writes; an index committed with another is rebuilt. 2 (sub-project 4b): hosts'
    /// first labels are exact terms.
~~~~

with:

~~~~csharp
    /// The document format this build writes; an index committed with another is rebuilt. 2 (sub-project 4b): hosts'
    /// first labels are exact terms; documents keep their date, a file its size and a server its names, environment
    /// and addresses; dates and systems' names are sort keys.
~~~~

In `src/Vitals.Search/Index/SearchIndex.Query.cs`, replace:

~~~~csharp
using Lucene.Net.Search;
using Vitals.Search.Query;
~~~~

with:

~~~~csharp
using Lucene.Net.Search;
using Vitals.Core.Search;
using Vitals.Search.Query;
~~~~

In `src/Vitals.Search/Index/SearchIndex.Query.cs`, replace:

~~~~csharp
    /// <summary>Best match first; equal scores in the order of their ids, the same on every server.</summary>
    private static readonly Sort BestFirst = new(SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

~~~~

with:

~~~~csharp
    /// <summary>Best match first; equal scores in the order of their ids, the same on every server.</summary>
    private static readonly Sort BestFirst = new(SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

    /// <summary>The newest first, then best match first.</summary>
    private static readonly Sort NewestFirst = new(new SortField(IndexFields.Date, SortFieldType.INT64, true), SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

    /// <summary>By their system's name, then best match first.</summary>
    private static readonly Sort BySystem = new(new SortField(IndexFields.SystemSort, SortFieldType.STRING), SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

~~~~

In `src/Vitals.Search/Index/SearchIndex.Query.cs`, replace:

~~~~csharp
        var (query, exact) = QueryBuilder.Build(parsed);
        return Read(
            searcher => Search(searcher, searcher.Rewrite(query), exact, request) with { Rebuilding = rebuilding, IgnoredWords = parsed.IgnoredWords },
~~~~

with:

~~~~csharp
        var (query, exact) = QueryBuilder.Build(parsed);
        return Read(
            searcher => Search(searcher, searcher.Rewrite(query), exact, parsed, request) with { Rebuilding = rebuilding, IgnoredWords = parsed.IgnoredWords },
~~~~

In `src/Vitals.Search/Index/SearchIndex.Query.cs`, replace:

~~~~csharp
    private static SearchResults Search(IndexSearcher searcher, Lucene.Net.Search.Query expanded, IReadOnlySet<string> exact, SearchRequest request)
    {
        var ranked = TopFieldCollector.Create(BestFirst, Math.Max(1, request.Page * request.PageSize), true, true, true, true);
        var collector = new FilterCollector(request, ranked);
        searcher.Search(expanded, collector);
        var page = ranked.GetTopDocs((request.Page - 1) * request.PageSize, request.PageSize);
        var best = float.IsNaN(page.MaxScore) ? 0 : page.MaxScore;
        var hits = page.ScoreDocs
            .Select(scored =>
            {
                var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
                var (reason, snippet, isExact) = Snippets.For(document, expanded, exact);
                return new SearchHit(document, reason, snippet, isExact, Strength(scored.Score, best, isExact));
            })
            .ToList();
        return new SearchResults(hits, collector.Total, collector.Counts(), false, 0);
    }
~~~~

with:

~~~~csharp
    private static SearchResults Search(IndexSearcher searcher, Lucene.Net.Search.Query expanded, IReadOnlySet<string> exact, ParsedQuery parsed, SearchRequest request)
    {
        var sort = request.Sort switch
        {
            SearchSort.Newest => NewestFirst,
            SearchSort.System => BySystem,
            _ => BestFirst,
        };
        var ranked = TopFieldCollector.Create(sort, Math.Max(1, request.Page * request.PageSize), true, true, true, true);
        var collector = new FilterCollector(request, ranked);
        searcher.Search(expanded, collector);
        var page = ranked.GetTopDocs((request.Page - 1) * request.PageSize, request.PageSize);
        var best = float.IsNaN(page.MaxScore) ? 0 : page.MaxScore;
        var matched = TermsMatched(searcher, expanded, parsed, [.. page.ScoreDocs.Select(d => d.Doc)]);
        var hits = page.ScoreDocs
            .Select((scored, i) =>
            {
                var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
                var (reason, snippet, isExact) = Snippets.For(document, expanded, exact);
                return new SearchHit(document, reason, snippet, isExact, Strength(scored.Score, best, isExact))
                {
                    Host = HostNamed(document, document.Exact.FirstOrDefault(t => exact.Contains(t.Term))),
                    TermsMatched = matched[i],
                    TermsTotal = parsed.Words.Count + parsed.Phrases.Count,
                };
            })
            .ToList();
        return new SearchResults(hits, collector.Total, collector.Counts(), false, 0);
    }

    /// <summary>
    /// How many of the query's words and phrases each of <paramref name="docs"/> matched (the samples' "Both terms", "2 of
    /// 3 terms"): every phrase, since a hit must have them all, and each word whose own part of the expanded query (its
    /// exact terms, the word, its prefixes and typos) matches the hit. Asked only with two words or more, the one case
    /// where a hit may lack some (the words are the root's first clauses, as QueryBuilder adds them); each word's part
    /// is then read once a segment, stepping through the page's hits.
    /// </summary>
    private static int[] TermsMatched(IndexSearcher searcher, Lucene.Net.Search.Query expanded, ParsedQuery parsed, IReadOnlyList<int> docs)
    {
        var total = parsed.Words.Count + parsed.Phrases.Count;
        if (parsed.Words.Count < 2 || expanded is not BooleanQuery root || root.Clauses.Count < parsed.Words.Count)
        {
            return [.. docs.Select(_ => total)];
        }

        var matched = docs.Select(_ => parsed.Phrases.Count).ToArray();
        for (var word = 0; word < parsed.Words.Count; word++)
        {
            var weight = searcher.CreateNormalizedWeight(root.Clauses[word].Query);
            foreach (var leaf in searcher.IndexReader.Leaves)
            {
                var inLeaf = docs
                    .Select((doc, i) => (Doc: doc - leaf.DocBase, Index: i))
                    .Where(d => d.Doc >= 0 && d.Doc < leaf.Reader.MaxDoc)
                    .OrderBy(d => d.Doc)
                    .ToList();
                var scorer = inLeaf.Count == 0 ? null : weight.GetScorer(leaf, leaf.AtomicReader.LiveDocs);
                if (scorer is null)
                {
                    continue;
                }

                foreach (var (doc, index) in inLeaf)
                {
                    if (scorer.DocID < doc)
                    {
                        scorer.Advance(doc);
                    }

                    if (scorer.DocID == doc)
                    {
                        matched[index]++;
                    }
                }
            }
        }

        return matched;
    }

    /// <summary>Which of a server's or host name's names an exact host term matched, as written; null for any other match.</summary>
    internal static string? HostNamed(SearchDocument document, ExactTerm? term)
    {
        if (document.Field?.Host is not { } host || term is null || !term.Term.StartsWith(ExactTerms.HostPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var whole = ExactTerms.HostPrefix + (term.Of ?? term.Term[ExactTerms.HostPrefix.Length..]);
        return new[] { host.Name }.Concat(host.Aliases).FirstOrDefault(name => ExactTerms.Host(name).Term == whole);
    }
~~~~

In `src/Vitals.Search/Index/SearchIndex.Quick.cs`, replace:

~~~~csharp
                    Search(searcher, expanded, exact, new SearchRequest { Kinds = kinds, PageSize = QuickPerGroup });
~~~~

with:

~~~~csharp
                    Search(searcher, expanded, exact, parsed, new SearchRequest { Kinds = kinds, PageSize = QuickPerGroup });
~~~~

In `src/Vitals.Search/Index/SearchIndex.Quick.cs`, replace:

~~~~csharp
            return new QuickHost(new SearchHit(document, term.Reason, snippet, value.Length == start.Length, 4), host);
~~~~

with:

~~~~csharp
            return new QuickHost(new SearchHit(document, term.Reason, snippet, value.Length == start.Length, 4) { Host = HostNamed(document, term) }, host);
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
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   816, Skipped:     0, Total:   816
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Core/Search/SearchDocument.cs src/Vitals.Data/Search/SearchDocumentSource.cs src/Vitals.Search/Index/IndexFields.cs src/Vitals.Search/Index/ISearchIndex.cs src/Vitals.Search/Index/SearchIndex.Query.cs src/Vitals.Search/Index/SearchIndex.Quick.cs src/Vitals.Search/Query/SearchRequest.cs
git add tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs tests/Vitals.Search.Tests/Query/HitDetailTests.cs
git commit -q -F - <<'EOF'
feat(search): documents keep their date, a file its size and a server its names, environment and addresses; results sorted by best match, newest or system name; each hit's terms matched and the host it matched

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: The API gives the search screens' extras

Decision 77 (spec 4 section 9). `GET search` takes `sort` (`best`, the default, `newest` or `system`, any case;
anything else is a validation problem) and says how long this server's index took (`tookMs`), as `GET search/quick`
does. Every hit says how many of the query's terms it matched (`termsMatched` of `termsTotal`), its `date`, and for a
hit on a server or a host name its `host`: the name that matched (a DNS alias when one did), the server's environment
as the lookup labels it, its addresses, and for an alias the server it points at (`aliasOf`). An attachment says its
file's `sizeBytes`. All of it is what every reader already sees on the record's page; snippets are untouched. The
client's types are regenerated. The two-servers test leaves `tookMs`, each server's own, out of its comparison.

**Files:**
- Modify: `src/Vitals.Api/Contracts/SearchContracts.cs`, `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, `src/Vitals.Api/Search/SearchLabels.cs`
- Generated: `client/src/app/api/schema.d.ts`
- Test: `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, `tests/Vitals.Api.Tests/SearchServerTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, replace:

~~~~csharp
    /// <summary>A host with Harbor HR (alias HHR, class A, Production), its payroll export feed and KB-0001, Riverton ERP (class B), and a runbook.</summary>
~~~~

with:

~~~~csharp
    /// <summary>
    /// A host with Harbor HR (alias HHR, class A, Production, a server with a DNS alias), its payroll export feed and
    /// KB-0001, Riverton ERP (class B), and a runbook.
    /// </summary>
~~~~

In `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, replace:

~~~~csharp
        harbor["values"] = JsonNode.Parse("""{ "environments": [ { "host": "hrapp01.riverton.example", "ips": ["10.20.30.41"], "environment": "Production" } ] }""");
~~~~

with:

~~~~csharp
        harbor["values"] = JsonNode.Parse("""{ "environments": [ { "host": "hrapp01.riverton.example", "aliases": ["hrsql-p02.riverton.example"], "ips": ["10.20.30.41"], "environment": "Production" } ] }""");
~~~~

In `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, replace:

~~~~csharp
    [InlineData("template", "?q=harbor&template=vended", "Use the ids of templates.")]
~~~~

with:

~~~~csharp
    [InlineData("template", "?q=harbor&template=vended", "Use the ids of templates.")]
    [InlineData("sort", "?q=harbor&sort=oldest", "Use best, newest or system.")]
~~~~

In `tests/Vitals.Api.Tests/SearchEndpointsTests.cs`, replace:

~~~~csharp
    [Theory]
    [InlineData("  Payroll   and HR\n for staff ", "Payroll and HR for staff")]
~~~~

with:

~~~~csharp
    [Fact]
    public async Task Results_come_best_first_newest_first_or_by_system_and_say_how_long_they_took()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        async Task<JsonObject> Search(string sort) => (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q=payroll{sort}&pageSize=100"))!;
        var best = await Search(string.Empty);
        var newest = (await Search("&sort=newest"))["hits"]!.AsArray();
        var bySystem = (await Search("&sort=SYSTEM"))["hits"]!.AsArray();
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=payroll"))!;

        Assert.Equal(Ids(best["hits"]!.AsArray()), Ids((await Search("&sort=best"))["hits"]!.AsArray()));
        Assert.Equal(Ids(best["hits"]!.AsArray()).Order(), Ids(newest).Order());
        var dates = newest.Select(h => h!["date"]!.GetValue<DateTime>()).ToList();
        Assert.Equal(dates.OrderDescending(), dates);
        Assert.All(dates, d => Assert.Equal(DateTimeKind.Utc, d.Kind));
        var systems = bySystem.Select(h => h!["record"]!["systemName"]!.GetValue<string>()).ToList();
        Assert.Equal(systems.Order(StringComparer.OrdinalIgnoreCase), systems);
        Assert.True(best["tookMs"]!.GetValue<int>() >= 0 && quick["tookMs"]!.GetValue<int>() >= 0);

        static IEnumerable<string> Ids(JsonArray hits) => hits.Select(h => h!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_hit_says_how_many_terms_it_matched_its_date_and_a_files_size()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var hits = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll%20timeout&pageSize=100"))!["hits"]!.AsArray();
        var file = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=runbook.txt"))!["hits"]![0]!;

        (int, int) Terms(string title) => hits.Where(h => h!["title"]!.GetValue<string>() == title).Select(h => (h!["termsMatched"]!.GetValue<int>(), h["termsTotal"]!.GetValue<int>())).First();
        Assert.Equal((2, 2), Terms("Payroll export fails with SFTP timeout"));
        Assert.Equal((1, 2), Terms("Riverton ERP"));
        Assert.Equal(("File name", "Escalate the SFTP timeout to Northwind Bank."u8.Length), (file["reason"]!.GetValue<string>(), file["attachment"]!["sizeBytes"]!.GetValue<int>()));
        Assert.InRange(file["date"]!.GetValue<DateTime>(), DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task A_hit_on_a_host_says_its_environment_its_address_and_what_an_alias_points_at()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        async Task<JsonNode> First(string q) => (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q={q}"))!["hits"]![0]!;
        (string?, string?, string?, string?) Host(JsonNode hit) => (hit["host"]!["name"]!.GetValue<string>(), hit["host"]!["environment"]?.GetValue<string>(), hit["host"]!["address"]?.GetValue<string>(), hit["host"]!["aliasOf"]?.GetValue<string>());
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrsql"))!["hosts"]![0]!;

        Assert.Equal(("hrapp01.riverton.example", "Production", "10.20.30.41", null), Host(await First("hrapp01")));
        Assert.Equal(("hrsql-p02.riverton.example", "Production", "10.20.30.41", "hrapp01.riverton.example"), Host(await First("hrsql-p02")));
        Assert.Equal(("hrapp01.riverton.example", "Production", "10.20.30.41", null), Host(await First("10.20.30.41")));
        Assert.Equal(("hrsql-p02.riverton.example", "hrapp01.riverton.example"), (quick["host"]!.GetValue<string>(), quick["hit"]!["host"]!["aliasOf"]!.GetValue<string>()));
        Assert.Null((await First("KB-0001"))["host"]);
    }

    [Theory]
    [InlineData("  Payroll   and HR\n for staff ", "Payroll and HR for staff")]
~~~~

In `tests/Vitals.Api.Tests/SearchServerTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task Two_servers_on_one_database_give_the_same_answers()
~~~~

with:

~~~~csharp
    /// <summary>The quick results for "hrapp" but how long the server took, which is each server's own.</summary>
    private static async Task<string> QuickAsync(ApiSession reader)
    {
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!;
        quick.Remove("tookMs");
        return quick.ToJsonString();
    }

    [Fact]
    public async Task Two_servers_on_one_database_give_the_same_answers()
~~~~

In `tests/Vitals.Api.Tests/SearchServerTests.cs`, replace:

~~~~csharp
            Assert.Equal(
                (await onFirst.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!.ToJsonString(),
                (await onSecond.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!.ToJsonString());
~~~~

with:

~~~~csharp
            Assert.Equal(await QuickAsync(onFirst), await QuickAsync(onSecond));
~~~~

- [ ] **Step 2: Run them and see them fail**

The tests read JSON, so they build; the new ones fail.

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~Vitals.Api.Tests.Search" 2>&1 | grep -oE "Failed Vitals[^[]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Failed Vitals.Api.Tests.SearchEndpointsTests.A_hit_on_a_host_says_its_environment_its_address_and_what_an_alias_points_at 
Failed Vitals.Api.Tests.SearchEndpointsTests.A_hit_says_how_many_terms_it_matched_its_date_and_a_files_size 
Failed Vitals.Api.Tests.SearchEndpointsTests.A_search_out_of_bounds_is_a_validation_problem(path: "sort", query: "?q=harbor&sort=oldest", message: "Use best, newest or system.") 
Failed Vitals.Api.Tests.SearchEndpointsTests.Results_come_best_first_newest_first_or_by_system_and_say_how_long_they_took 
~~~~

- [ ] **Step 3: Sort, the time taken, and what a hit says of its terms, date, file and host**

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
/// <summary>Where an attachment hit is: the file, and the page, sheet or slide (none for a match on its name).</summary>
/// <param name="PageName">A sheet's name.</param>
public sealed record SearchAttachmentResponse(Guid Id, string FileName, int? Page, string? PageName);

~~~~

with:

~~~~csharp
/// <summary>Where an attachment hit is: the file, the page, sheet or slide (none for a match on its name), and the file's size.</summary>
/// <param name="PageName">A sheet's name.</param>
public sealed record SearchAttachmentResponse(Guid Id, string FileName, int? Page, string? PageName, long SizeBytes);

/// <summary>
/// The host a hit on a server or a host name is about (sub-project 4 spec section 9), as the record's page shows it to
/// every reader.
/// </summary>
/// <param name="Name">The name that matched: the server's own, or the DNS alias that matched.</param>
/// <param name="Environment">The server's environment, as the lookup labels it.</param>
/// <param name="Address">The server's IP addresses, comma-separated.</param>
/// <param name="AliasOf">For a DNS alias, the server it points at.</param>
public sealed record SearchHostResponse(string Name, string? Environment, string? Address, string? AliasOf);

~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
/// One hit (sub-project 4 spec 4a): what it is, its title, its record, where the match was, a snippet, why it ranked,
/// whether an exact term matched, and its strength next to the best hit (1 to 4).
/// </summary>
~~~~

with:

~~~~csharp
/// One hit (sub-project 4 spec 4a): what it is, its title, its record, where the match was, a snippet, why it ranked,
/// whether an exact term matched, and its strength next to the best hit (1 to 4); with what the screens show of it
/// (spec section 9): how many of the query's terms it matched, its date, and the host a hit on a host is about.
/// </summary>
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
/// fields and attachments.
/// </param>
public sealed record SearchHitResponse(
~~~~

with:

~~~~csharp
/// fields and attachments.
/// </param>
/// <param name="TermsMatched">How many of the query's words and phrases the hit matched, of <paramref name="TermsTotal"/>.</param>
/// <param name="Date">
/// The hit's date (UTC), which <c>sort=newest</c> orders by: a knowledge entry's (when it was added), an attachment's
/// upload, a record's last change for the record and its fields.
/// </param>
/// <param name="Host">The host a hit on a server or a host name is about; null for every other hit.</param>
public sealed record SearchHitResponse(
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
    string? Context,
    bool Exact,
    int Strength)
{
~~~~

with:

~~~~csharp
    string? Context,
    bool Exact,
    int Strength,
    int TermsMatched,
    int TermsTotal,
    DateTime Date,
    SearchHostResponse? Host)
{
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName) : null,
~~~~

with:

~~~~csharp
            document.Attachment is { } file ? new SearchAttachmentResponse(file.Id, file.FileName, file.Page > 0 ? file.Page : null, file.PageName, file.SizeBytes) : null,
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
            hit.Exact,
            hit.Strength);
    }
~~~~

with:

~~~~csharp
            hit.Exact,
            hit.Strength,
            hit.TermsMatched,
            hit.TermsTotal,
            document.Date,
            document.Field?.Host is { } host ? HostOf(hit.Host ?? host.Name, host, labels) : null);
    }

    private static SearchHostResponse HostOf(string name, SearchHostInfo host, SearchLabels labels) => new(
        name,
        labels.EnvironmentLabel(host.Environment),
        host.Addresses.Count > 0 ? string.Join(", ", host.Addresses) : null,
        name == host.Name ? null : host.Name);
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
/// <summary>
/// <c>GET search</c>: a page of hits, best first, the total, the counts, and whether this server's index is being
/// rebuilt (the results may then be incomplete).
/// </summary>
/// <param name="IgnoredWords">Words and phrases past the sixteenth, which the search left out.</param>
public sealed record SearchResponse(
    IReadOnlyList<SearchHitResponse> Hits,
    int Total,
    int Page,
    int PageSize,
    SearchCountsResponse Counts,
    bool Rebuilding,
    int IgnoredWords);
~~~~

with:

~~~~csharp
/// <summary>
/// <c>GET search</c>: a page of hits in the order asked for, the total, the counts, whether this server's index is being
/// rebuilt (the results may then be incomplete), and how long the search took.
/// </summary>
/// <param name="IgnoredWords">Words and phrases past the sixteenth, which the search left out.</param>
/// <param name="TookMs">How long this server's index took to answer, in milliseconds.</param>
public sealed record SearchResponse(
    IReadOnlyList<SearchHitResponse> Hits,
    int Total,
    int Page,
    int PageSize,
    SearchCountsResponse Counts,
    bool Rebuilding,
    int IgnoredWords,
    int TookMs);
~~~~

In `src/Vitals.Api/Contracts/SearchContracts.cs`, replace:

~~~~csharp
    int RecordsTotal,
    int KnowledgeTotal,
    int AttachmentsTotal);
~~~~

with:

~~~~csharp
    int RecordsTotal,
    int KnowledgeTotal,
    int AttachmentsTotal,
    int TookMs);
~~~~

In `src/Vitals.Api/Search/SearchLabels.cs`, replace:

~~~~csharp
    /// <summary>A template's name, or null for one VITALS doesn't have.</summary>
~~~~

with:

~~~~csharp
    /// <summary>An environment as the lookup labels it, or as written when the lookups don't have it.</summary>
    public string? EnvironmentLabel(string? code) =>
        code is null ? null : Find(LookupCategories.Environment, code)?.Label ?? code;

    /// <summary>A template's name, or null for one VITALS doesn't have.</summary>
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
using System.Globalization;
~~~~

with:

~~~~csharp
using System.Diagnostics;
using System.Globalization;
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
    private static readonly IReadOnlyDictionary<string, SearchHitKind> Kinds =
        Enum.GetValues<SearchHitKind>().ToDictionary(k => JsonNamingPolicy.CamelCase.ConvertName(k.ToString()), k => k, StringComparer.OrdinalIgnoreCase);
~~~~

with:

~~~~csharp
    private static readonly IReadOnlyDictionary<string, SearchHitKind> Kinds =
        Enum.GetValues<SearchHitKind>().ToDictionary(k => JsonNamingPolicy.CamelCase.ConvertName(k.ToString()), k => k, StringComparer.OrdinalIgnoreCase);

    /// <summary>The orders <c>sort</c> takes: <c>best</c> (the default), <c>newest</c> and <c>system</c>.</summary>
    private static readonly IReadOnlyDictionary<string, SearchSort> Sorts =
        Enum.GetValues<SearchSort>().ToDictionary(s => JsonNamingPolicy.CamelCase.ConvertName(s.ToString()), s => s, StringComparer.OrdinalIgnoreCase);
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
                    bool archived = false,
                    int page = 1,
                    int pageSize = 25) =>
                {
                    var errors = new List<FieldError>();
                    CheckQuery(q, errors);
~~~~

with:

~~~~csharp
                    bool archived = false,
                    string? sort = null,
                    int page = 1,
                    int pageSize = 25) =>
                {
                    var errors = new List<FieldError>();
                    CheckQuery(q, errors);
                    if (!Sorts.TryGetValue(string.IsNullOrWhiteSpace(sort) ? "best" : sort, out var order))
                    {
                        errors.Add(new FieldError("sort", $"Use {string.Join(", ", Sorts.Keys.SkipLast(1))} or {Sorts.Keys.Last()}."));
                    }

~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
                        IncludeArchived = archived,
                        Page = page,
                        PageSize = pageSize,
                    };
                    if (errors.Count > 0)
                    {
                        return ApiResults.ValidationProblem(errors);
                    }

                    var results = index.Search(request);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
~~~~

with:

~~~~csharp
                        IncludeArchived = archived,
                        Sort = order,
                        Page = page,
                        PageSize = pageSize,
                    };
                    if (errors.Count > 0)
                    {
                        return ApiResults.ValidationProblem(errors);
                    }

                    var started = Stopwatch.GetTimestamp();
                    var results = index.Search(request);
                    var tookMs = TookMs(started);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
                        labels.Counts(results.Counts),
                        results.Rebuilding,
                        results.IgnoredWords));
~~~~

with:

~~~~csharp
                        labels.Counts(results.Counts),
                        results.Rebuilding,
                        results.IgnoredWords,
                        tookMs));
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
            .WithSummary("Searches every system, component, field value, knowledge entry and attachment, best match first. q: words (typos and partial words forgiven from 4 letters), \"quoted phrases\" and -excluded words, at most 200 characters; host names, IP addresses, KB numbers and thumbprints are matched exactly, first. Filters (each may repeat; any of its values, all filters together): kind (system, component, field, knowledgeEntry, attachment), type, class, template (ids), owner, environment; archived=true includes archived records. Counts per filter value, and rebuilding when this server's index is being rebuilt.");
~~~~

with:

~~~~csharp
            .WithSummary("Searches every system, component, field value, knowledge entry and attachment, best match first. q: words (typos and partial words forgiven from 4 letters), \"quoted phrases\" and -excluded words, at most 200 characters; host names (or their first label, with a digit), IP addresses, KB numbers and thumbprints are matched exactly, first. Filters (each may repeat; any of its values, all filters together): kind (system, component, field, knowledgeEntry, attachment), type, class, template (ids), owner, environment; archived=true includes archived records. sort: best (the default), newest or system (the system's name), each best match first among equals. Counts per filter value, rebuilding when this server's index is being rebuilt, and tookMs.");
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
                    var quick = index.Quick(q);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
~~~~

with:

~~~~csharp
                    var started = Stopwatch.GetTimestamp();
                    var quick = index.Quick(q);
                    var tookMs = TookMs(started);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
                        quick.KnowledgeTotal,
                        quick.AttachmentsTotal));
~~~~

with:

~~~~csharp
                        quick.KnowledgeTotal,
                        quick.AttachmentsTotal,
                        tookMs));
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
 total is how many hits GET search has for q, and each group's total how many it has.");
~~~~

with:

~~~~csharp
 total is how many hits GET search has for q, each group's total how many it has, and tookMs how long this server's index took.");
~~~~

In `src/Vitals.Api/Endpoints/SearchEndpoints.cs`, replace:

~~~~csharp
    private static void CheckQuery(string? q, List<FieldError> errors)
~~~~

with:

~~~~csharp
    /// <summary>The milliseconds since <paramref name="started"/>, rounded up.</summary>
    private static int TookMs(long started) => (int)Math.Ceiling(Stopwatch.GetElapsedTime(started).TotalMilliseconds);

    private static void CheckQuery(string? q, List<FieldError> errors)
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
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   820, Skipped:     0, Total:   820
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
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/SearchContracts.cs src/Vitals.Api/Endpoints/SearchEndpoints.cs src/Vitals.Api/Search/SearchLabels.cs
git add tests/Vitals.Api.Tests/SearchEndpointsTests.cs tests/Vitals.Api.Tests/SearchServerTests.cs
git commit -q -F - <<'EOF'
feat(api): search's sort (best, newest, system) and time taken; each hit's terms matched, date, file size and host (environment, address, what an alias points at); client types regenerated

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: Reading a query, the API's snippets and a search's URL

Decisions 66, 67 and 68. `parseQuery` is the API's parser in TypeScript (words, "phrases", -exclusions, the first 16).
`snippetRuns` reads a snippet as runs of text: only the exact tags `<mark>` and `</mark>` and the five escapes the API
writes mean anything, and the screens show each run as text, so nothing from the API can become markup. `markRuns`
tells a mark typed (a word that starts with a word of the query; it is cut to that start, "Harb" of "Harbor") from a
close spelling, and joins marks a separator splits when the query has them together ("hrsql-p01", a phrase).
`search-state.ts` reads a search from the URL within the API's limits, the sort among them (Decision 78), and writes it
back with only what is set.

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
    const state = stateFrom(convertToParamMap({ q: 'payroll', kind: ['knowledgeEntry', 'attachment'], class: 'A', archived: 'true', sort: 'newest', page: '2' }));

    expect(state).toEqual({
      q: 'payroll',
      filters: { kind: ['knowledgeEntry', 'attachment'], type: [], class: ['A'], template: [], owner: [], environment: [] },
      archived: true,
      sort: 'newest',
      page: 2,
    });
    expect(stateFrom(convertToParamMap({ sort: 'system' })).sort).toBe('system');
  });

  it('keeps what a URL says within the API’s limits, and only as text', () => {
    const state = stateFrom(
      convertToParamMap({
        q: 'x'.repeat(300),
        owner: ['  Dana  ', 'Dana', '', 'o'.repeat(201), ...Array.from({ length: 60 }, (_, i) => `owner ${i}`)],
        archived: 'yes',
        sort: 'oldest',
        page: '-3',
      }),
    );

    expect(state.q).toHaveLength(200);
    expect(state.filters.owner).toHaveLength(50);
    expect(state.filters.owner[0]).toBe('Dana');
    expect(state.archived).toBe(false);
    expect(state.sort).toBe('best');
    expect(state.page).toBe(1);
    expect(stateFrom(convertToParamMap({ page: '2.5' })).page).toBe(1);
    // Never half of a character at the cut, which no URL can hold.
    const cut = stateFrom(convertToParamMap({ q: `${'x'.repeat(199)}😀` })).q;
    expect(cut).toBe('x'.repeat(199));
    expect(() => encodeURIComponent(cut)).not.toThrow();
  });

  it('writes only what is set into the URL', () => {
    expect(queryParamsOf({ q: ' payroll ', filters: NO_FILTERS, archived: false, sort: 'best', page: 1 })).toEqual({ q: 'payroll' });
    expect(queryParamsOf({ q: 'payroll', filters: { ...NO_FILTERS, environment: ['Production'] }, archived: true, sort: 'system', page: 3 })).toEqual({
      q: 'payroll',
      environment: ['Production'],
      archived: 'true',
      sort: 'system',
      page: '3',
    });
  });

  it('asks the API for a page within the first 1,000 results', () => {
    const state = { q: 'payroll', filters: { ...NO_FILTERS, kind: ['field'] }, archived: false, sort: 'best', page: 90 } as const;

    expect(requestParams(state, 25)).toEqual({ q: 'payroll', kind: ['field'], page: '40', pageSize: '25' });
    expect(requestParams({ ...state, page: 2, archived: true, sort: 'newest' }, 30)).toEqual({ q: 'payroll', kind: ['field'], archived: 'true', sort: 'newest', page: '2', pageSize: '30' });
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

/** How results are ordered (the API's `sort`): best match first, the newest first, or by their system's name. */
export const SORTS = ['best', 'newest', 'system'] as const;
export type SortKey = (typeof SORTS)[number];

/** The API pages through the first 1,000 results at most (SearchRequest.MaxResults), up to 100 a page. */
export const MAX_RESULTS = 1000;
export const MAX_PAGE_SIZE = 100;

/**
 * A search as the Search page's URL holds it (sub-project 4 spec 4b: "the query and filters kept in the URL, so a
 * search can be shared and bookmarked"): `/search?q=payroll&kind=knowledgeEntry&class=A&archived=true&sort=newest&page=2`.
 */
export interface SearchState {
  readonly q: string;
  readonly filters: Filters;
  readonly archived: boolean;
  readonly sort: SortKey;
  readonly page: number;
}

export const NO_FILTERS: Filters = { kind: [], type: [], class: [], template: [], owner: [], environment: [] };

/**
 * Reads a search from the URL. Whatever the URL says is only ever text: the query is cut to 200 characters, each
 * filter to 50 distinct values of at most 200 characters (blanks dropped), a sort the API doesn't know is best match,
 * and a page that isn't a whole number from 1 is page 1. The API checks the values themselves.
 */
export function stateFrom(params: ParamMap): SearchState {
  const filters = Object.fromEntries(
    FILTER_KEYS.map((key) => [
      key,
      [...new Set(params.getAll(key).map((value) => value.trim()).filter((value) => value.length > 0 && value.length <= MAX_FILTER_LENGTH))].slice(0, MAX_FILTER_VALUES),
    ]),
  ) as unknown as Filters;
  const page = Number(params.get('page'));
  const sort = SORTS.find((key) => key === params.get('sort')) ?? 'best';
  return {
    // Cut at 200, but never between the two halves of a character (an emoji), which can't be put in a URL.
    q: (params.get('q') ?? '').slice(0, MAX_QUERY).replace(/[\uD800-\uDBFF]$/, ''),
    filters,
    archived: params.get('archived') === 'true',
    sort,
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  };
}

/** The URL's query parameters for a search: only what is set, so a plain search best match first reads `/search?q=payroll`. */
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

  if (state.sort !== 'best') {
    params['sort'] = state.sort;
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

  if (state.sort !== 'best') {
    params['sort'] = state.sort;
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

### Task 6: A search hit as the screens show it

Decisions 69, 72, 73 and 77. `hitView` gives each hit its tag ("Knowledge entry", "Server", "DNS alias",
"Attachment" and its page or sheet), its title with the matches marked (a DNS alias's own name when it matched), where
it sits (a host's environment last), its text (the snippet, "Also known as" before an alias, the context for a name or
title, what a file is and its size for a file name, what a host is for a hit on its name or address: "Server in Harbor
HR · Production · 10.20.6.30", "DNS alias of sqlclus01-n1…, a server in SQLCLUS01 · Production"), the quick results'
shorter line (a knowledge entry's place and date, a file's kind and size), whether only close spellings matched, how
many terms matched ("Both terms", "2 of 3 terms"), its reason in the samples' words, the record page it opens (at the
entry, or at the attachments) and what a screen reader hears. `keyPlate` and `hostView` are the quick results' plates
and host rows (what and where a host is, its environment, its address when that matched). The fixtures in `testing.ts`
serve Tasks 6 to 8.

**Files:**
- Create: `client/src/app/search/search-hits.ts`
- Modify: `client/src/app/shared/icon.ts`
- Test: `client/src/app/search/search-hits.spec.ts`, `client/src/app/search/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/search/search-hits.spec.ts`:

~~~~ts
import { formatMoment } from '../shared/dates';
import { extensionOf, fileKind, hitView, hostView, keyPlate, termsOf } from './search-hits';
import { ALIAS, FEED, FEED_ID, HARBOR, HARBOR_ALIAS, HARBOR_ID, HARBOR_TYPO, HOSTILE, KB31, PEOPLE, QUICK_HOST, RUNBOOK_PAGE, SERVER, SHEET } from './testing';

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
    expect(view.terms).toBeNull();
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
    expect(text(view.short)).toBe(`Harbor HR › Payroll export feed · ${formatMoment('2026-09-12T15:00:00Z')}`);
    expect(view.link).toEqual({ commands: ['/components', FEED_ID], fragment: 'kb-0031' });
    expect(view.spoken).toBe('KB-0031 Payroll export fails with SFTP timeout, on Harbor HR › Payroll export feed. Matched: exact kb number.');
  });

  it('shows a server by its host name, monospaced, with the host’s parts marked as one, and what and where it is', () => {
    const view = hitView(SERVER, 'hrsql-p01');

    expect(view.tag).toEqual({ icon: 'server', label: 'Server' });
    expect(view.mono).toBe(true);
    expect(marks(view.title)).toEqual(['hrsql-p01']);
    expect(text(view.snippet)).toBe('Server in Harbor HR · Production · 10.20.6.30');
    expect(view.where).toEqual(['Harbor HR', 'Environments', 'Production']);
    expect(view.link.fragment).toBeUndefined();
    expect(view.spoken).toBe('hrsql-p01.corp.riverton.example, server in Harbor HR, Production. Matched: exact host name.');
    expect(marks(hitView({ ...SERVER, reason: 'IP address' }, '10.20.6.30').snippet)).toEqual(['10.20.6.30']);
  });

  it('shows a DNS alias by its own name, with the server it points at', () => {
    const view = hitView(ALIAS, 'hrsql-p02');

    expect(view.tag).toEqual({ icon: 'server', label: 'DNS alias' });
    expect(text(view.title)).toBe('hrsql-p02.corp.riverton.example');
    expect(marks(view.title)).toEqual(['hrsql-p02']);
    expect(text(view.snippet)).toBe('DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01 · Production');
    expect(view.spoken).toBe('hrsql-p02.corp.riverton.example, DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01, Production. Matched: exact host name.');
  });

  it('says how many of the query’s terms a hit matched, when it has two or more', () => {
    expect(termsOf({ ...FEED, termsMatched: 2, termsTotal: 2 })).toBe('Both terms');
    expect(termsOf({ ...FEED, termsMatched: 3, termsTotal: 3 })).toBe('All 3 terms');
    expect(termsOf({ ...FEED, termsMatched: 2, termsTotal: 3 })).toBe('2 of 3 terms');
    expect(termsOf({ ...FEED, termsMatched: 1, termsTotal: 1 })).toBeNull();
    expect(termsOf({ ...KB31, termsMatched: 1, termsTotal: 2 })).toBeNull();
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

  it('says what a file is and its size when its name matched', () => {
    const view = hitView({ ...RUNBOOK_PAGE, title: 'harbor-architecture.png', attachment: { ...RUNBOOK_PAGE.attachment!, fileName: 'harbor-architecture.png', page: null, sizeBytes: 188_416 }, reason: 'File name' }, 'harb');
    const pdf = hitView({ ...RUNBOOK_PAGE, attachment: { ...RUNBOOK_PAGE.attachment!, page: null }, reason: 'File name' }, 'runbook');

    expect(view.part).toBeNull();
    expect(text(view.snippet)).toBe('PNG image · 184 KB. Pictures are found by their file name only.');
    expect(text(view.short)).toBe('PNG image · 184 KB');
    expect(text(pdf.snippet)).toBe('PDF · 640 KB');
    expect(text(hitView(SHEET, 'cutover').short)).toBe('Cutover window Mar 14');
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

  it('says what and where a host is, its environment, and its address when that matched', () => {
    const view = hostView({ host: 'hrsql-p01.corp.riverton.example', hit: { ...SERVER, record: FEED.record, snippet: '<mark>hrsql-p0</mark>1.corp.riverton.example' } }, 'hrsql-p0');
    const byAddress = hostView({ host: '10.20.6.30', hit: { ...SERVER, reason: 'IP address', snippet: '<mark>10.20</mark>.6.30' } }, '10.20');
    const alias = hostView({ host: 'hrsql-p02.corp.riverton.example', hit: { ...ALIAS, snippet: '<mark>hrsql-p02</mark>.corp.riverton.example' } }, 'hrsql-p02');

    expect([view.before, view.aliasOf, view.after]).toEqual(['Server in', null, ['Production']]);
    expect(view.spoken).toBe('hrsql-p01.corp.riverton.example, server in Harbor HR › Payroll export feed, Production. Matched: exact host name.');
    expect(view.place).toEqual(['Harbor HR', 'Payroll export feed']);
    expect(marks(view.host)).toEqual(['hrsql-p0']);
    expect(byAddress.after).toEqual(['Production', '10.20.6.30']);
    expect([alias.before, alias.aliasOf, alias.place]).toEqual(['DNS alias of', 'sqlclus01-n1.corp.riverton.example', ['SQLCLUS01']]);
    expect(alias.spoken).toBe('hrsql-p02.corp.riverton.example, DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01, Production. Matched: exact host name.');
    expect(hostView({ ...QUICK_HOST, hit: { ...QUICK_HOST.hit, field: { ...SERVER.field!, type: 'hostName', label: 'DNS aliases' }, host: null } }, 'harb').before).toBe('DNS aliases of');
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
export const CLUSTER_ID = '99999999-9999-4999-8999-999999999999';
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
    termsMatched: 1,
    termsTotal: 1,
    date: '2026-09-12T15:00:00Z',
    host: null,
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
  host: { name: 'hrsql-p01.corp.riverton.example', environment: 'Production', address: '10.20.6.30', aliasOf: null },
});

/** A server's DNS alias, found exactly by its first label ("hrsql-p02"). */
export const ALIAS = hit({
  id: `field:${CLUSTER_ID}:environments:1`,
  kind: 'field',
  title: 'sqlclus01-n1.corp.riverton.example',
  record: { ...harborRecord, id: CLUSTER_ID, systemId: CLUSTER_ID, name: 'SQLCLUS01', systemName: 'SQLCLUS01', type: 'Infrastructure', owner: 'Nadia Kerr' },
  field: { key: 'environments', label: 'Environments', section: 'Environments', type: 'server', itemId: '12121212-1212-4212-8212-121212121212' },
  snippet: 'sqlclus01-n1.corp.riverton.example',
  reason: 'Host name',
  context: null,
  exact: true,
  host: { name: 'hrsql-p02.corp.riverton.example', environment: 'Production', address: null, aliasOf: 'sqlclus01-n1.corp.riverton.example' },
});

/** A host found by its start in the quick results ("harb"). */
export const QUICK_HOST = {
  host: 'harbor.riverton.example',
  hit: hit({
    ...SERVER,
    title: 'harbor.riverton.example',
    snippet: '<mark>harb</mark>or.riverton.example',
    exact: false,
    host: { name: 'harbor.riverton.example', environment: 'Production', address: null, aliasOf: null },
  }),
};

/** Page 3 of the feed's runbook, found in its text ("cutover"). */
export const RUNBOOK_PAGE = hit({
  id: 'attachment:77777777-7777-4777-8777-777777777777:3',
  kind: 'attachment',
  title: 'harbor-payroll-runbook.pdf',
  record: feedRecord,
  attachment: { id: '77777777-7777-4777-8777-777777777777', fileName: 'harbor-payroll-runbook.pdf', page: 3, pageName: null, sizeBytes: 655_360 },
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
  attachment: { id: '88888888-8888-4888-8888-888888888888', fileName: 'sftp-cutover.xlsx', page: 2, pageName: 'Hosts', sizeBytes: 49_152 },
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
  return { hits, total: hits.length, page: 1, pageSize: 25, counts: COUNTS, rebuilding: false, ignoredWords: 0, tookMs: 29, ...overrides };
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
    tookMs: 12,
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
import { fileSize } from '../fields/types/attachment';
import { padNumber } from '../knowledge/knowledge-number';
import { formatMoment } from '../shared/dates';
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
  /**
   * The quick results' shorter line under the title: where a knowledge entry found by its title or number is and its
   * date ("Harbor HR › Payroll export feed · Sep 12, 2026"), what a file found by its name is ("PDF · 640 KB"), else
   * the text.
   */
  readonly short: readonly Run[];
  /** Every match is a close spelling of what was typed. */
  readonly close: boolean;
  /** How many of the query's terms matched, when it has two or more: "Both terms", "All 3 terms", "2 of 3 terms". */
  readonly terms: string | null;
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

/** A hit on one of a server's DNS aliases. */
const DNS_ALIAS: { icon: IconName; label: string } = { icon: 'server', label: 'DNS alias' };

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

/** What a file is by its extension: "PDF", "Excel workbook", "PNG image". */
export function fileKind(fileName: string): string {
  const extension = extensionOf(fileName);
  return PICTURES.has(extension) ? `${extension.toUpperCase()} image` : (FILE_KINDS[extension] ?? 'File');
}

/** What a file is and its size: "PDF · 640 KB". */
export function fileLine(fileName: string, sizeBytes: number): string {
  return `${fileKind(fileName)} · ${fileSize(sizeBytes)}`;
}

/** The terms a hit matched, when the query has two or more and the match isn't exact (that is "Listed first"). */
export function termsOf(hit: SearchHit): string | null {
  if (hit.exact || hit.termsTotal < 2) {
    return null;
  }

  return hit.termsMatched >= hit.termsTotal ? (hit.termsTotal === 2 ? 'Both terms' : `All ${hit.termsTotal} terms`) : `${hit.termsMatched} of ${hit.termsTotal} terms`;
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

/** Where a hit sits, as the result's line under its title says it; a host's environment last. */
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
      return [
        ...placeOf(record),
        ...(hit.field?.section && hit.field.section !== hit.title ? [hit.field.section] : []),
        ...(hit.host?.environment ? [hit.host.environment] : []),
      ];
  }
}

/** What a host is and where, in parts: "Server in" Harbor HR; "DNS alias of" sqlclus01-n1…, "a server in" SQLCLUS01; "DNS aliases of" SQLCLUS01. */
export interface HostWhat {
  readonly before: string;
  /** For a DNS alias, the server it points at. */
  readonly aliasOf: string | null;
  readonly place: readonly string[];
}

export function hostWhat(hit: SearchHit): HostWhat {
  const place = placeOf(hit.record);
  if (hit.host?.aliasOf) {
    return { before: 'DNS alias of', aliasOf: hit.host.aliasOf, place };
  }

  return { before: hit.field?.type === 'server' ? 'Server in' : `${hit.field?.label ?? 'Host'} of`, aliasOf: null, place };
}

/** "Server in Harbor HR", "DNS alias of sqlclus01-n1…, a server in SQLCLUS01". */
function whatText(what: HostWhat): string {
  return `${what.before} ${what.aliasOf ? `${what.aliasOf}, a server in ` : ''}${what.place.join(' › ')}`;
}

/** A host's environment, and its address when asked for: "Production", "10.20.6.30". */
function hostAfter(hit: SearchHit, withAddress: boolean): string[] {
  return [...(hit.host?.environment ? [hit.host.environment] : []), ...(withAddress && hit.host?.address ? [hit.host.address] : [])];
}

/** "Server in Harbor HR · Production · 10.20.6.30"; "DNS alias of sqlclus01-n1…, a server in SQLCLUS01 · Production". */
function hostLine(hit: SearchHit, withAddress: boolean): string {
  return [whatText(hostWhat(hit)), ...hostAfter(hit, withAddress)].join(' · ');
}

/** A hit on a host's name or address: the host it is about says what it is better than the matched text. */
function onHost(hit: SearchHit): boolean {
  return hit.host !== null && (hit.reason === 'Host name' || hit.reason === 'IP address');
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
    const picture = PICTURES.has(extensionOf(hit.title));
    const text = `${fileLine(hit.title, hit.attachment?.sizeBytes ?? 0)}${picture ? '. Pictures are found by their file name only.' : ''}`;
    return { lead: null, runs: [{ text, mark: false, close: false }], matched: false };
  }

  if (onHost(hit)) {
    return { lead: null, runs: markText(hostLine(hit, true), query), matched: false };
  }

  return { lead: null, runs: snippet, matched: !onName };
}

/** The quick results' line under a hit's title (see HitView.short). */
function shortOf(hit: SearchHit, runs: readonly Run[]): Run[] {
  const plain = (text: string): Run[] => [{ text, mark: false, close: false }];
  if (hit.kind === 'knowledgeEntry' && ['KB title', 'KB number'].includes(hit.reason)) {
    return plain(`${placeOf(hit.record).join(' › ')} · ${formatMoment(hit.date)}`);
  }

  if (hit.kind === 'attachment' && hit.reason === 'File name') {
    return plain(fileLine(hit.title, hit.attachment?.sizeBytes ?? 0));
  }

  return [...runs];
}

/** A hit, read for showing: its tag, title and place, its text with the matches marked, why it is here, and its link. */
export function hitView(hit: SearchHit, query: string): HitView {
  const snippet = markRuns(hit.snippet, query);
  // A hit on a DNS alias is about the alias: its name is the title.
  const title = markText(onHost(hit) ? hit.host!.name : hit.title, query, snippet);
  const text = textOf(hit, query);
  const part = partOf(hit);
  const tag =
    onHost(hit) && hit.host?.aliasOf ? DNS_ALIAS
    : hit.kind === 'field' ? (FIELD_TAGS[hit.field?.type ?? ''] ?? KIND_TAGS.field)
    : KIND_TAGS[hit.kind];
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
    short: shortOf(hit, text.runs),
    close,
    terms: termsOf(hit),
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
    : onHost(hit) ? `${hit.host!.name}, ${lowerFirst([whatText(hostWhat(hit)), ...hostAfter(hit, false)].join(', '))}`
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

/** "Server in …" is "server in …" inside a sentence; "DNS alias of …" keeps its capitals. */
function lowerFirst(text: string): string {
  return /^[A-Z][a-z]/.test(text) ? text.charAt(0).toLowerCase() + text.slice(1) : text;
}

/**
 * A quick result's host row: the host with its start marked, what it is and where ("Server in Harbor HR", "DNS alias
 * of sqlclus01-n1…, a server in SQLCLUS01"), and after that its environment, and its address when that matched.
 */
export interface HostView extends HostWhat {
  readonly host: readonly Run[];
  /** "Production", "10.20.6.30". */
  readonly after: readonly string[];
  /** "hrsql-p01.corp.riverton.example, server in Harbor HR › Payroll export feed, Production. Matched: exact host name." */
  readonly spoken: string;
}

export function hostView(found: QuickHost, query: string): HostView {
  const hit = found.hit;
  const what = hostWhat(hit);
  const after = hostAfter(hit, hit.reason === 'IP address');
  return {
    ...what,
    host: markRuns(hit.snippet, query),
    after,
    spoken: `${found.host}, ${lowerFirst([whatText(what), ...after].join(', '))}. Matched: ${hit.exact ? 'exact ' : ''}${reasonOf(hit).toLowerCase()}.`,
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
      Tests  695 passed (695)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/search/search-hits.ts client/src/app/shared/icon.ts
git add client/src/app/search/search-hits.spec.ts client/src/app/search/testing.ts
git commit -q -F - <<'EOF'
feat(client): a search hit as the screens show it: its tag, title, place, text, reason, terms matched and link, a host's environment, address and alias target, and what a screen reader hears

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 7: The top bar's search box and its quick results

Decisions 71 and 80. `SearchService`, `QuickSearch` in the shell's top bar (loaded with `@defer`), and the samples'
search stylesheet, whole (its Search page rules serve Task 8). On a phone the box opens the search sheet, a native
`<dialog>` shown with `showModal()`: the page behind is inert, Tab and Shift Tab go round the sheet's own controls,
Escape and Cancel close it and the focus goes back to the top bar's box. Its rows show a knowledge entry's date, a
file's size and a host's environment and alias target.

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
import { formatMoment } from '../shared/dates';
import { supportDialogs, words } from '../testing';
import { QUICK_DELAY_MS, QuickSearch } from './quick-search';
import { ALIAS, FEED, FEED_ID, HARBOR, HARBOR_ID, HARBOR_TYPO, HOSTILE, KB31, QUICK_HOST, RUNBOOK_PAGE, quickResponse } from './testing';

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
      `KB 0031 Payroll export fails with SFTP timeout · Payroll export feed Harbor HR › Payroll export feed · ${formatMoment('2026-09-12T15:00:00Z')} KB title`,
      'harb or.riverton.example Server in Harbor HR · Production Host name',
      'pdf harb or-payroll-runbook.pdf · Payroll export feed Run the cutover after the bank confirms. Page 3',
      'See all 22 results for “harb” Enter',
    ]);
    expect([...element.querySelectorAll('[role="option"]')].map((option) => option.getAttribute('aria-label')).slice(0, 5)).toEqual([
      'Harbor HR, class A system. Matched: name.',
      'Payroll export feed, interface in Harbor HR. Matched: in short description. Sends the payroll file from Harbor HR to the bank every night.',
      'KB-0031 Payroll export fails with SFTP timeout, on Harbor HR › Payroll export feed. Matched: kb title.',
      'harbor.riverton.example, server in Harbor HR, Production. Matched: host name.',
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

  it('says what a file found by its name is, and what a DNS alias points at', async () => {
    const { fixture, element, box } = await render();
    const file = { ...RUNBOOK_PAGE, attachment: { ...RUNBOOK_PAGE.attachment!, page: null }, reason: 'File name', snippet: 'harbor-payroll-<mark>runbook</mark>.pdf' };
    const alias = { host: 'hrsql-p02.corp.riverton.example', hit: { ...ALIAS, snippet: '<mark>hrsql-p02</mark>.corp.riverton.example' } };
    const only = { records: [], knowledge: [], total: 1, recordsTotal: 0, knowledgeTotal: 0 };

    await type(fixture, box, 'runbook', quickResponse({ ...only, attachments: [file], attachmentsTotal: 1 }));
    expect(words(element.querySelector('[role="option"]'))).toBe('pdf harbor-payroll- runbook .pdf · Payroll export feed PDF · 640 KB File name');

    await type(fixture, box, 'hrsql-p02', quickResponse({ ...only, hosts: [alias], attachments: [], attachmentsTotal: 0 }));
    expect(words(element.querySelector('[role="option"]'))).toBe(
      'hrsql-p02 .corp.riverton.example DNS alias of sqlclus01-n1.corp.riverton.example , a server in SQLCLUS01 · Production Exact Host name',
    );
    expect(element.querySelector('.opt__sub .mono')?.textContent).toBe('sqlclus01-n1.corp.riverton.example');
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
    beforeEach(() => {
      supportDialogs();
      vi.stubGlobal('matchMedia', (query: string) => ({ matches: query === '(max-width: 700px)', addEventListener: vi.fn(), removeEventListener: vi.fn() }));
    });
    afterEach(() => vi.unstubAllGlobals());

    it('opens a full-screen sheet, a modal dialog with its own box and tips, and Cancel closes it', async () => {
      const { fixture, element, box } = await render();
      const sheet = element.querySelector<HTMLDialogElement>('dialog.gsheet')!;
      expect(box.placeholder).toBe('Search');
      expect(sheet.open).toBe(false);

      box.focus();
      await fixture.whenStable();

      const own = sheet.querySelector<HTMLInputElement>('input[role="combobox"]')!;
      expect(sheet.open).toBe(true);
      expect(sheet.getAttribute('aria-label')).toBe('Search VITALS');
      expect(document.activeElement).toBe(own);
      expect(sheet.querySelector(`label[for="${own.id}"]`)?.textContent).toBe('Search VITALS');
      expect(own.placeholder).toBe('Search systems, hosts, problems…');
      expect(document.body.classList).toContain('is-searching');
      expect(words(sheet.querySelector('.qr__tips'))).toBe(
        'Search all of VITALS Systems and components by name or alias, host names and IP addresses, KB numbers, and the words in knowledge entries and attached files. Type at least 2 characters.',
      );
      expect(own.getAttribute('aria-expanded')).toBe('false');
      expect(box.getAttribute('aria-controls')).toBeNull();

      sheet.querySelector<HTMLButtonElement>('.gsearch__cancel')!.click();
      await fixture.whenStable();

      expect(sheet.open).toBe(false);
      expect(sheet.querySelector('.qr')).toBeNull();
      expect(document.body.classList).not.toContain('is-searching');
    });

    it('searches in the sheet, opens a result, and closes with Escape', async () => {
      const { fixture, element, box } = await render();
      const sheet = element.querySelector<HTMLDialogElement>('dialog.gsheet')!;
      box.focus();
      await fixture.whenStable();
      const own = sheet.querySelector<HTMLInputElement>('input[role="combobox"]')!;

      await type(fixture, own, 'harb');
      expect(own.getAttribute('aria-expanded')).toBe('true');
      expect(sheet.querySelectorAll('[role="option"]')).toHaveLength(5);
      expect(element.querySelector('form:not(.is-sheet) .qr')).toBeNull();

      press(own, 'ArrowDown');
      press(own, 'Enter');
      await fixture.whenStable();
      expect(navigate).toHaveBeenCalledWith(['/systems', HARBOR_ID], { fragment: undefined });
      expect(sheet.open).toBe(false);

      // A tap a moment later opens it again.
      await new Promise((resolve) => setTimeout(resolve));
      box.dispatchEvent(new MouseEvent('click'));
      await fixture.whenStable();
      expect(sheet.open).toBe(true);
      press(sheet.querySelector('input')!, 'Escape');
      await fixture.whenStable();
      expect(sheet.open).toBe(false);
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
import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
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
 * the box. On a phone the box opens a full-screen sheet, a modal dialog with a box of its own, Cancel, and the results
 * (the page behind can't be reached; Escape or Cancel closes it). Results' text is shown as text, never as HTML.
 */
@Component({
  selector: 'app-quick-search',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'shortcut($event)', '(document:mousedown)': 'outside($event)' },
  styles: `:host { display: contents; }`,
  template: `
    <form class="gsearch" role="search" aria-label="Search VITALS" #form (submit)="$event.preventDefault()">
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
            [attr.aria-controls]="sheet() ? null : 'qr-list'"
            aria-describedby="gq-hint"
            aria-keyshortcuts="/ Control+K"
            autocomplete="off"
            spellcheck="false"
            [attr.maxlength]="maxQuery"
            [placeholder]="phone() ? 'Search' : wide"
            [value]="query()"
            [attr.aria-expanded]="!sheet() && expanded()"
            [attr.aria-activedescendant]="sheet() ? null : activeId()"
            (input)="typed($event)"
            (keydown)="key($event)"
            (focus)="focused()"
            (click)="tapped()"
            (blur)="blurred($event)"
          />
          <span class="kbd" aria-hidden="true">/</span>
        </div>
      </div>
      @if (shown() && !sheet()) {
        <ng-container *ngTemplateOutlet="results" />
      }
      <p class="sr-only" id="gq-hint">{{ hint }}</p>
      <!-- Silent while the sheet is open (the page behind it is inert); says "Opening …" once it has closed. -->
      <p class="sr-only" aria-live="polite">{{ live() }}</p>
    </form>

    <!-- On a phone the box opens this sheet: a modal dialog, so nothing behind it can be reached until it closes. It is
         always drawn (and hidden while closed), so a tap can open it and put the focus in its box at once. -->
    <dialog class="gsheet" #sheetDialog aria-label="Search VITALS" (cancel)="sheetCancel($event)" (close)="sheetClosed()">
      <form class="gsearch is-sheet" role="search" aria-label="Search VITALS" (submit)="$event.preventDefault()">
        <div class="gsearch__bar">
          <div class="gsearch__field">
            <app-icon name="search" />
            <label class="sr-only" for="gq-sheet">Search VITALS</label>
            <input
              #sheetBox
              id="gq-sheet"
              type="search"
              role="combobox"
              aria-autocomplete="list"
              aria-controls="qr-list"
              aria-describedby="gq-sheet-hint"
              autocomplete="off"
              spellcheck="false"
              [attr.maxlength]="maxQuery"
              [placeholder]="wide"
              [value]="query()"
              [attr.aria-expanded]="sheet() && expanded()"
              [attr.aria-activedescendant]="sheet() ? activeId() : null"
              (input)="typed($event)"
              (keydown)="key($event)"
            />
          </div>
          <button class="btn btn--quiet gsearch__cancel" type="button" (click)="cancel()">Cancel</button>
        </div>
        @if (shown() && sheet()) {
          <ng-container *ngTemplateOutlet="results" />
        }
        <p class="sr-only" id="gq-sheet-hint">{{ hint }}</p>
        <p class="sr-only" aria-live="polite">{{ sheet() ? live() : '' }}</p>
      </form>
    </dialog>

    <ng-template #results>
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
                <p>Check the spelling, or try the start of a name. Search looks at names and aliases, host names, IP addresses, KB numbers, knowledge entries and the text inside attached files.</p>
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
                        <span class="opt__sub"
                          >{{ host.before }} @if (host.aliasOf) {<span class="mono">{{ host.aliasOf }}</span>, a server in }@for (name of host.place; track $index) {@if (!$first) { › }<b>{{ name }}</b>}@for (part of host.after; track $index) { · {{ part }}}</span
                        >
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
                            @for (run of view.short; track $index) {@if (run.mark) {<mark [class.is-close]="run.close">{{ run.text }}</mark>} @else {{{ run.text }}}}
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
    </ng-template>
  `,
})
export class QuickSearch {
  private readonly search = inject(SearchService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly pending = inject(PendingTasks);
  private readonly document = inject(DOCUMENT);
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');
  private readonly sheetBox = viewChild.required<ElementRef<HTMLInputElement>>('sheetBox');
  private readonly sheetDialog = viewChild.required<ElementRef<HTMLDialogElement>>('sheetDialog');
  private readonly form = viewChild.required<ElementRef<HTMLFormElement>>('form');

  protected readonly maxQuery = MAX_QUERY;
  protected readonly allId = ALL_ID;
  protected readonly wide = 'Search systems, hosts, problems…';
  protected readonly hint = 'Quick results appear after 2 characters. Enter opens the Search page. Slash or Control K comes back here from anywhere.';

  protected readonly query = signal('');
  /** The query the answer (or failure) is for. */
  protected readonly searched = signal('');
  protected readonly answer = signal<QuickSearchResponse | null>(null);
  protected readonly failure = signal<string | null>(null);
  /** The list is open (once answered), until Escape, Tab, a choice or the focus leaving. */
  private readonly listOpen = signal(false);
  protected readonly activeId = signal<string | null>(null);
  protected readonly live = signal('');

  /** A phone (the sample's 700 px): the box opens the full-screen sheet. */
  protected readonly phone = signal(false);
  /** The sheet is open: a modal dialog with its own box and the results. */
  protected readonly sheet = signal(false);
  /** Set while the sheet closes, so the focus coming back to the top bar's box doesn't open it again. */
  private closing = false;

  private timer: ReturnType<typeof setTimeout> | undefined;
  private sequence = 0;

  /** The answer shown is for what is in the box (not for text since changed). */
  private readonly current = computed(() => this.searched() === this.query().trim());

  protected readonly tooShort = computed(() => this.query().trim().length < MIN_QUICK);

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
        // A window that grows wider than a phone closes the sheet; the list goes back under the top bar's box. One that
        // narrows to a phone closes the list, which the sheet shows from the next tap.
        if (!event.matches && this.sheet()) {
          this.closeSheet();
        } else if (event.matches && !this.sheet()) {
          this.close();
        }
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

  /**
   * "/" and Ctrl K (⌘ K) put the focus in the box, except while typing in a field or with a dialog open. While the
   * phone's sheet is open, Tab goes round its controls.
   */
  protected shortcut(event: KeyboardEvent): void {
    if (event.key === 'Tab' && this.sheet()) {
      this.trapTab(event);
      return;
    }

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
      if (target === box) {
        this.tapped();
      }
    }
  }

  protected outside(event: MouseEvent): void {
    const target = event.target as Node;
    if (!this.form().nativeElement.contains(target) && !this.sheetDialog().nativeElement.contains(target)) {
      this.close();
    }
  }

  protected typed(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    // An answer on its way is for older text now: it is dropped, and nothing of the last one can be chosen.
    this.sequence++;
    this.activeId.set(null);
    this.schedule(QUICK_DELAY_MS);
    // Typing in the top bar's box on a phone (after the sheet closed) opens the sheet again.
    if (this.phone() && !this.sheet()) {
      this.openSheet();
    }
  }

  protected focused(): void {
    if (this.phone()) {
      if (!this.closing) {
        this.openSheet();
      }

      return;
    }

    this.reopen();
  }

  /** A tap or click in the top bar's box, which may already have the focus: on a phone it opens the sheet. */
  protected tapped(): void {
    if (this.phone() && !this.sheet() && !this.closing) {
      this.openSheet();
    }
  }

  protected blurred(event: FocusEvent): void {
    if (!this.sheet() && !this.form().nativeElement.contains(event.relatedTarget as Node | null)) {
      this.close();
    }
  }

  /** Cancel, or Escape in the sheet: it closes, and the focus goes back to the top bar's box. */
  protected cancel(): void {
    this.closeSheet();
  }

  /** Escape on the sheet itself (not in its box, which handles its own keys). */
  protected sheetCancel(event: Event): void {
    event.preventDefault();
    this.closeSheet();
  }

  /** Tab and Shift Tab go round the sheet's own controls, never out of it to the browser. */
  private trapTab(event: KeyboardEvent): void {
    const dialog = this.sheetDialog().nativeElement;
    const controls = [...dialog.querySelectorAll<HTMLElement>('input, button, a[href], select, textarea, [tabindex]:not([tabindex="-1"])')].filter(
      (control) => !(control as HTMLButtonElement).disabled && control.getClientRects().length > 0,
    );
    const first = controls[0];
    const last = controls.at(-1);
    const backwards = event.shiftKey;
    if (first && last && this.document.activeElement === (backwards ? first : last)) {
      event.preventDefault();
      (backwards ? last : first).focus();
    }
  }

  /** The dialog closed some other way: the sheet state follows it. */
  protected sheetClosed(): void {
    if (this.sheet()) {
      this.sheet.set(false);
      this.close();
    }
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
          this.reopen();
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
        if (this.sheet()) {
          this.closeSheet();
        } else if (this.shown() && !this.tooShort()) {
          this.close();
        } else if (this.query()) {
          this.query.set('');
          this.schedule(0);
        } else {
          this.box().nativeElement.blur();
        }

        break;
      case 'Tab':
        if (!this.sheet()) {
          this.close();
        }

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

  /** Opens the list again for what is in the box: the answer already there, or a new search. */
  private reopen(): void {
    if (!this.tooShort()) {
      if (this.searched() === this.query().trim() && (this.answer() || this.failure())) {
        this.listOpen.set(true);
      } else {
        this.schedule(0);
      }
    }
  }

  /**
   * The phone's sheet: shown modal at once, within the tap that opened it (so a phone's keyboard comes up), with the
   * focus in its own box and the list for what is typed.
   */
  private openSheet(): void {
    if (this.sheet()) {
      return;
    }

    this.sheet.set(true);
    this.reopen();
    const dialog = this.sheetDialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }

    const box = this.sheetBox().nativeElement;
    box.value = this.query();
    box.focus();
    box.setSelectionRange(box.value.length, box.value.length);
  }

  /** Closes the sheet; the dialog gives the focus back to the top bar's box, which mustn't open it again. */
  private closeSheet(): void {
    this.close();
    if (!this.sheet()) {
      return;
    }

    this.closing = true;
    this.sheet.set(false);
    const dialog = this.sheetDialog().nativeElement;
    if (dialog.open) {
      dialog.close();
    }

    setTimeout(() => (this.closing = false));
  }

  private leave(live: string): void {
    this.live.set(live);
    if (this.sheet()) {
      this.closeSheet();
    } else {
      this.close();
    }

    this.box().nativeElement.blur();
  }

  private close(): void {
    this.listOpen.set(false);
    this.activeId.set(null);
  }

  /** The box the user types in: the sheet's while it is open, else the top bar's. */
  private typingBox(): HTMLInputElement {
    return (this.sheet() ? this.sheetBox() : this.box()).nativeElement;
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
      this.listOpen.set(this.sheet() || this.document.activeElement === this.typingBox());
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
        this.listOpen.set(this.sheet() || this.document.activeElement === this.typingBox());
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
/* The empty page says what to type in general words: plates to read, not buttons */
span.tryq { cursor: default; }
span.tryq:hover { border-color: var(--c-steel); background: var(--c-panel); }
.tryq--what, .tryq--what:hover { background: var(--c-raised); color: var(--c-steel); font: italic 400 var(--fs-sm)/1 var(--f-body); }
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
  .topbar .gsearch:not(.is-sheet) { max-width: none; }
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
  .ogroup__k, .results__strip, .qr__note, .qr__close, .qr__all { padding-left: var(--s-3); padding-right: var(--s-3); }
  body.is-searching { overflow: hidden; }
}

/* ---------------------------------------------------------------------
   THE PHONE'S SHEET: a modal dialog over the whole screen (the page behind
   can't be reached): its own field on top with Cancel, the results below,
   "See all results" fixed at the bottom.
   --------------------------------------------------------------------- */
.gsheet { position: fixed; inset: 0; width: 100%; height: 100%; max-width: none; max-height: none; margin: 0; padding: 0; border: 0; background: var(--c-bg); color: var(--c-ink); overflow: hidden; }
.gsheet[open] { display: flex; flex-direction: column; }
.gsheet::backdrop { background: var(--c-bg); }
.gsearch.is-sheet { position: static; flex: 1 1 auto; min-height: 0; max-width: none; display: flex; flex-direction: column; }
.gsearch.is-sheet .gsearch__bar { flex: none; padding: var(--s-2) var(--s-3); background: var(--c-panel); border-bottom: var(--line-2) solid var(--c-plate-edge); }
.gsearch.is-sheet input { height: var(--control-h-lg); font-size: var(--fs-base); padding-right: var(--s-3); padding-left: var(--s-7); }
.gsearch.is-sheet .gsearch__field > app-icon .ico { left: var(--s-2); }
.gsearch.is-sheet .gsearch__cancel { display: inline-flex; }
.gsearch.is-sheet .qr { display: flex; position: static; flex: 1 1 auto; width: 100%; max-height: none; border: 0; border-radius: 0; box-shadow: none; background: var(--c-raised); }
.gsearch.is-sheet .qr__all { padding-bottom: calc(var(--s-2) + env(safe-area-inset-bottom)); }
.gsearch.is-sheet .qr__all .kbd { display: none; }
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
  .topbar .gsearch:not(.is-sheet) { order: 2; flex: 1 1 100%; }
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
      Tests  718 passed (718)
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
feat(client): the top bar's search box and its quick results: "/" and Ctrl K, grouped results by keyboard, the Search page one Enter away, a modal sheet on a phone

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 8: The Search page

Decisions 68, 69, 70, 78 and 79. `SearchPage` at `/search` (the rail's Search item), the query in the browser's title,
`pageSizes.search`, and a pager without rows per page that leaves the focus to the page. The line over the results
says how long the search took ("14 results · 29 ms") and has the Sort menu (Best match, Newest, System name; in the
URL as `sort` when not best match); each result says how many terms matched; the empty page says what to type in
general words.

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
    expect([...page.querySelectorAll('.legend__ex .tryq')].map((example) => example.textContent)).toEqual([
      'a system’s name',
      'an alias',
      'a host name',
      'an IP address',
      'a KB number',
      'words from an error message',
      'words in a runbook',
    ]);
    expect(words(page.querySelector('.legend__foot'))).toBe('"two words" finds the words together word -other leaves out other A spelling mistake or the start of a word is enough.');
    expect(page.querySelector('.legend button')).toBeNull();
    expect(page.querySelector('.filters, .hits')).toBeNull();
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
    expect(words(page.querySelector('.qbar__meta'))).toBe('Showing results for payroll , archived records included. 5 results · 29 ms Sort Best match Newest System name Show 10 25 50 100');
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
    expect(words(rows[3]!.querySelector('.result__snip'))).toBe('Server in Harbor HR · Production · 10.20.6.30');
    expect(words(rows[3]!.querySelector('.result__loc'))).toBe('Harbor HR Environments Production');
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

  it('sorts by best match, newest or system name, kept in the URL, and says how many terms each hit matched', async () => {
    const { harness, page } = await open('/search?q=payroll%20export');
    await answer(harness, searchResponse([{ ...FEED, termsMatched: 2, termsTotal: 2 }, { ...HARBOR, termsMatched: 1, termsTotal: 2 }]));
    const sort = page.querySelector<HTMLSelectElement>('select[aria-label="Sort results"]')!;

    expect([...page.querySelectorAll('.result__why')].map((why) => words(why))).toEqual(['Matched: In short description Both terms', 'Matched: Name 1 of 2 terms']);
    expect(sort.value).toBe('best');

    sort.value = 'newest';
    sort.dispatchEvent(new Event('change'));
    await step();
    expect(TestBed.inject(Router).url).toBe('/search?q=payroll%20export&sort=newest');
    await answer(harness, searchResponse([HARBOR, FEED]), (r) => r.params.get('sort') === 'newest' && r.params.get('page') === '1');
    expect(words(page.querySelector('.sfoot > span'))).toBe('Newest first');
    expect(words(page.querySelector('.qbar__said'))).toBe('Showing results for payroll export .');

    await harness.navigateByUrl('/search?q=kb31&sort=system&page=2');
    await step();
    await answer(harness, searchResponse([KB31], { total: 30, page: 2 }), (r) => r.params.get('sort') === 'system');
    expect(sort.value).toBe('system');
    expect(words(page.querySelector('.sfoot > span'))).toBe('By system name, best match first within each');
    expect(words(page.querySelector('.qbar__said'))).toBe('kb31 is a knowledge entry number.');
    expect(words(page.querySelector('.result__why'))).toBe('Matched: Exact KB number');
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
    expect(words(page.querySelectorAll('.tries li')[1]!)).toBe('Check the spelling Close spellings are already included, and the start of a word is enough.');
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
          <span class="mono muted">{{ total() }} {{ total() === 1 ? 'result' : 'results' }}@if (shown(); as answer) { · {{ answer.tookMs }} ms}</span>
          <label class="rpp">Sort
            <span class="select select--sm">
              <select aria-label="Sort results" (change)="changeSort($event)">
                @for (sort of sorts; track sort.key) {
                  <option [value]="sort.key" [selected]="sort.key === state().sort">{{ sort.label }}</option>
                }
              </select>
              <app-icon name="down" size="xs" />
            </span>
          </label>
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
      <!-- What to type, in general words: no record of this estate is named. -->
      <ul class="legend__rows">
        <li>
          <span class="legend__k">Names and aliases</span>
          <span class="legend__ex"><span class="tryq tryq--what">a system’s name</span><span class="tryq tryq--what">an alias</span></span>
          <span class="legend__note">Systems and components, by name or by what people call them.</span>
        </li>
        <li>
          <span class="legend__k">Host names and IP addresses</span>
          <span class="legend__ex"><span class="tryq tryq--what">a host name</span><span class="tryq tryq--what">an IP address</span></span>
          <span class="legend__note">Found exactly and listed first, DNS aliases included. A server’s short name is enough.</span>
        </li>
        <li>
          <span class="legend__k">KB numbers</span>
          <span class="legend__ex"><span class="tryq tryq--what">a KB number</span></span>
          <span class="legend__note">With or without the dash and the zeros: KB-0042 and kb42 are the same.</span>
        </li>
        <li>
          <span class="legend__k">Words from a problem</span>
          <span class="legend__ex"><span class="tryq tryq--what">words from an error message</span></span>
          <span class="legend__note">Knowledge entries’ titles, symptoms, causes and solutions, and every field.</span>
        </li>
        <li>
          <span class="legend__k">Text inside attached files</span>
          <span class="legend__ex"><span class="tryq tryq--what">words in a runbook</span></span>
          <span class="legend__note">PDF, Word, Excel, PowerPoint, text, CSV and Markdown. Not pictures or scans.</span>
        </li>
      </ul>
      <p class="legend__foot">
        <span><span class="tryq">"two words"</span> finds the words together</span>
        <span><span class="tryq">word -other</span> leaves out other</span>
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
                      <span class="hint">Close spellings are already included, and the start of a word is enough.</span>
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
                    @if (view.hit.exact && shownSort() === 'best') {
                      <span>Listed first</span>
                    } @else if (view.terms) {
                      <span>{{ view.terms }}</span>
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
                } @else if (shownSort() === 'newest') {
                  Newest first
                } @else if (shownSort() === 'system') {
                  By system name, best match first within each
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
  type SortKey,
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
export function saidOf(q: string, views: readonly HitView[], archived: boolean, ignored: number, sort: SortKey = 'best'): Said {
  const parsed = parseQuery(q);
  const typed = [...parsed.words, ...parsed.phrases].join(' ');
  let parts: SaidPart[];
  let exactly: string | null = null;
  // Best match first, an exact match is the first hit; in another order, any hit may be one.
  const first = sort === 'best' ? views[0]?.hit : views.find((view) => view.hit.exact)?.hit;
  if (views.length > 0 && views.every((view) => view.close)) {
    const words = closeSpellings(views.flatMap((view): Run[] => [...view.title, ...view.snippet])).slice(0, 3);
    parts = [plain('No exact match for '), strong(typed), plain('. Showing close spellings'), ...(words.length > 0 ? [plain(': '), strong(words.join(', '))] : []), plain('.')];
    exactly = typed;
  } else if (first?.exact && EXACT_WHAT[first.reason]) {
    parts =
      parsed.words.length === 1 && parsed.phrases.length === 0
        ? [
            strong(parsed.words[0]!, true),
            plain(` is ${EXACT_WHAT[first.reason]}${sort !== 'best' ? '.' : `, so ${first.knowledge ? `${first.knowledge.displayNumber} comes` : 'exact matches come'} first.`}`),
          ]
        : [plain(sort !== 'best' ? 'Exact matches are marked “Exact”.' : 'Exact matches come first.')];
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

/** The Sort menu's choices (Direction A's Search screen). */
const SORT_CHOICES: readonly { key: SortKey; label: string }[] = [
  { key: 'best', label: 'Best match' },
  { key: 'newest', label: 'Newest' },
  { key: 'system', label: 'System name' },
];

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
  /** The order the results shown are in. */
  protected readonly shownSort = computed(() => this.answer()?.state.sort ?? 'best');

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
      ? saidOf(this.shownQuery(), this.rows().map((row) => row.view), this.answer()!.state.archived, this.answer()!.response.ignoredWords, this.shownSort())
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
    this.go({ q: '', filters: NO_FILTERS, archived: false, sort: 'best', page: 1 });
    this.box()?.nativeElement.focus();
  }

  /** A search to try ("Use fewer words", "Search for exactly"): only that, no filters, best match first. */
  protected tryQuery(q: string): void {
    this.draft.set(q);
    this.go({ q, filters: NO_FILTERS, archived: false, sort: 'best', page: 1 });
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

  /** The Sort menu: the same search in another order, from the first page. */
  protected changeSort(event: Event): void {
    const sort = SORT_CHOICES.find((choice) => choice.key === (event.target as HTMLSelectElement).value)?.key ?? 'best';
    this.go({ ...this.state(), sort, page: 1 });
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
  protected readonly sorts = SORT_CHOICES;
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
      Tests  737 passed (737)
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
feat(client): the Search page: results with their source, snippet, reason and terms matched, filters with counts, the Sort menu, the search in the URL, pages, and what to try when nothing matches

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 9: Search end to end

Spec 4 section 3's Playwright list on the sample data: Harbor HR by its alias, a typo, a host name (whole, and by its
short name, exact: section 9), a DNS alias and what it points at, a KB number (which opens the entry on its record's
page); how long a search took, the terms a hit matched and a file found by its name with its size; the text inside a
file just uploaded (once the index has followed the change feed); the Sort menu (the file just added comes first,
newest first; by system name as the API orders them; the URL keeps it); filters kept in the URL and archived records
when asked for; the top bar's dropdown by keyboard, a server by its short name and an entry's date there; on a phone,
the search sheet as a modal dialog (Tab stays in it; Escape and Cancel close it, the focus back on the box). axe checks
the Search page (before a search, with a filter, sorted, with close spellings, with no results), the open dropdown, and
the phone's sheet, in light and dark; the screenshots add six search screens. `quickSearch` in `support.ts` types into
the top bar's box, or on a phone into the sheet it opens.

**Files:**
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/screens.spec.ts`, `client/e2e/search.spec.ts`, `client/e2e/support.ts`

- [ ] **Step 1: The tests**

In `client/e2e/support.ts`, replace:

~~~~ts
/** Opens a system's edit page from its record page, as a person would. */
~~~~

with:

~~~~ts
/**
 * Types a query into the top bar's search box, as a person would: on a phone (700 px or less) the box opens the search
 * sheet, a modal dialog with a box of its own, which is typed in once it has the focus.
 */
export async function quickSearch(page: Page, q: string): Promise<void> {
  await page.locator('#gq').click();
  if (page.viewportSize()!.width <= 700) {
    await expect(page.locator('dialog.gsheet #gq-sheet')).toBeFocused();
    await page.locator('#gq-sheet').fill(q);
  } else {
    await page.locator('#gq').fill(q);
  }
}

/** Opens a system's edit page from its record page, as a person would. */
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
import { chooseTheme, expectAccessible, openHarbor, openPayrollFeed, signIn } from './support';
~~~~

with:

~~~~ts
import { chooseTheme, expectAccessible, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';
~~~~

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
    name: 'the Search page sorted newest first',
    open: async (page) => {
      await page.goto('/search?q=sftp%20timeout&sort=newest');
      await expect(page.locator('.hits > li').first()).toBeVisible();
    },
  },
  {
    name: 'the top bar’s quick results',
    open: async (page) => {
      await page.goto('/systems');
      await quickSearch(page, 'harb');
      await expect(page.getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
      await page.keyboard.press('ArrowDown');
    },
  },
  {
    name: 'the top bar’s quick results on a phone, in the modal sheet',
    open: async (page) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/systems');
      await quickSearch(page, 'hrsql');
      await expect(page.locator('dialog.gsheet').getByRole('listbox', { name: 'Quick results for hrsql' })).toBeVisible();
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
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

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
      await quickSearch(page, 'harb');
      await expect(page.getByRole('listbox', { name: 'Quick results for harb' })).toBeVisible();
    },
  },
  {
    name: 'quick-results-host',
    open: async (page) => {
      await page.goto('/systems');
      await quickSearch(page, 'hrsql');
      await expect(page.getByRole('listbox', { name: 'Quick results for hrsql' })).toBeVisible();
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
    name: 'search-host',
    open: async (page) => {
      await page.goto('/search?q=hrsql-p01');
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
 * Search (sub-project 4 spec 4b and section 9): the guide's searches on the sample data (Harbor HR by its alias, a typo,
 * a host name, whole or by its short name, a KB number, the text inside an attached file), what a hit says (how long the
 * search took, how many terms matched, a file's size, a host's environment and address, what a DNS alias points at),
 * the Sort menu and filters kept in the URL, the top bar's quick results by keyboard, and on a phone the search sheet,
 * a modal dialog.
 */

/** The Search page for a query, once its results (or its "nothing matches") are there. */
async function searchFor(page: Page, q: string, more = ''): Promise<void> {
  await page.goto(`/search?q=${encodeURIComponent(q)}${more}`);
  await expect(page.locator('.hits > li, .nores').first()).toBeVisible();
}

const results = (page: Page) => page.locator('.hits > li');

/** A word of this run's own (letters only, so no earlier run's word is a close spelling of it). */
function unique(start: string): string {
  return `${start}${Array.from({ length: 10 }, () => String.fromCharCode(97 + Math.floor(Math.random() * 26))).join('')}`;
}

/** Adds a text file to a system's attachments, as a person would. */
async function attach(page: Page, system: string, name: string, text: string): Promise<void> {
  await openSystem(page, system);
  await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([{ name, mimeType: 'text/plain', buffer: Buffer.from(text) }]);
  await expect(page.getByText(`Added ${name} to ${system}.`)).toBeVisible();
}

test('search: Harbor HR by its alias, by a typo, a server by its host name and an entry by its number', async ({ page }) => {
  await signIn(page);

  // 1. An alias: Harbor HR first, and why; how long the search took.
  await searchFor(page, 'hris');
  await expect(results(page).first().locator('.result__title')).toHaveText('Harbor HR');
  await expect(results(page).first().locator('.why')).toHaveText('Alias');
  await expect(results(page).first().locator('.result__snip')).toContainText('Also known as HRIS');
  await expect(page.locator('.qbar__meta .end > .mono')).toHaveText(/^\d+ results? · \d+ ms$/);

  // 2. A typo: Harbor HR still first, its matches drawn as close spellings, and an exact search offered.
  await searchFor(page, 'harbr');
  await expect(results(page).first().locator('.result__title')).toHaveText('Harbor HR');
  await expect(page.locator('.qbar__said')).toContainText('No exact match for harbr. Showing close spellings: harbor.');
  await expect(results(page).first().locator('.why')).toHaveClass(/why--close/);

  // 3. A host name, whole: the servers that have it, exactly, first, with their environment and address.
  await searchFor(page, 'hrsql-p01.corp.riverton.example');
  await expect(page.locator('.qbar__said')).toHaveText('hrsql-p01.corp.riverton.example is a host name, so exact matches come first.');
  await expect(results(page).first().locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(results(page).first().locator('.ktag')).toHaveText('Server');
  await expect(results(page).first().locator('.result__snip')).toHaveText(/^Server in Harbor HR.* · Production · 10\.20\.6\.30$/);

  // 4. Its short name is exact too (spec 4 section 9).
  await searchFor(page, 'hrsql-p01');
  await expect(page.locator('.qbar__said')).toHaveText('hrsql-p01 is a host name, so exact matches come first.');
  await expect(results(page).first().locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(results(page).first().locator('.result__title')).toHaveText('hrsql-p01.corp.riverton.example');
  await expect(results(page).first().locator('.result__title mark')).toHaveText('hrsql-p01');
  await expect(results(page).first().locator('.result__why')).toContainText('Listed first');

  // 5. A DNS alias by its short name: the alias, and the server it points at.
  await searchFor(page, 'hrsql-p02');
  await expect(results(page).first().locator('.ktag')).toHaveText('DNS alias');
  await expect(results(page).first().locator('.result__title')).toHaveText('hrsql-p02.corp.riverton.example');
  await expect(results(page).first().locator('.result__snip')).toHaveText('DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01 · Production');

  // 6. A KB number, as people type it: the entry first, and it opens on its record's page.
  await searchFor(page, 'kb31');
  await expect(page.locator('.qbar__said')).toHaveText('kb31 is a knowledge entry number, so KB-0031 comes first.');
  const entry = results(page).first();
  await expect(entry.locator('.result__title')).toHaveText('Payroll export fails with SFTP timeout, KB-0031');
  await entry.getByRole('link').click();
  await expect(page).toHaveURL(/\/components\/[0-9a-f-]+#kb-0031$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
});

test('search: how many terms a hit matched, and what a file found by its name is', async ({ page }) => {
  await signIn(page);

  await searchFor(page, 'sftp timeout');
  await expect(results(page).first().locator('.result__title')).toHaveText('Payroll export fails with SFTP timeout, KB-0031');
  await expect(results(page).first().locator('.result__why')).toContainText('Both terms');

  await searchFor(page, 'harbor-architecture');
  const file = results(page).first();
  await expect(file.locator('.result__title')).toHaveText('harbor-architecture.png');
  await expect(file.locator('.why')).toHaveText('File name');
  await expect(file.locator('.result__snip')).toHaveText(/^PNG image · \d+ KB\. Pictures are found by their file name only\.$/);
});

test('search: the words inside an attached file, with the page they are on', async ({ page }) => {
  const word = unique('zephyr');
  await signIn(page);
  await attach(page, 'Permit Portal', 'permit-cutover-notes.txt', `Inspection queue cutover: move the ${word} scheduler to the new host on Friday.`);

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

test('search: the Sort menu puts the newest first or orders by system name, and the URL keeps it', async ({ page }) => {
  const word = unique('quasar');
  const name = `keystone-payroll-${word}.txt`;
  await signIn(page);
  await attach(page, 'Keystone Access', name, `Payroll badge export notes, ${word}.`);
  await searchFor(page, 'payroll');
  const sort = page.getByRole('combobox', { name: 'Sort results' });
  await expect(sort).toHaveValue('best');

  // Newest first: the file just added comes first (once the index has it).
  await sort.selectOption('newest');
  await expect(page).toHaveURL(/[?&]sort=newest(&|$)/);
  await expect(page.locator('.sfoot > span')).toHaveText('Newest first');
  await expect(async () => {
    await page.reload();
    await expect(results(page).first().locator('.result__title')).toHaveText(name, { timeout: 1_000 });
  }).toPass({ timeout: 30_000 });
  await expect(sort).toHaveValue('newest');

  // By system name: the order the API gives for it, its systems' names in order.
  await sort.selectOption('system');
  await expect(page).toHaveURL(/[?&]sort=system(&|$)/);
  await expect(page.locator('.sfoot > span')).toHaveText('By system name, best match first within each');
  const api = (await (await page.request.get('/api/v1/search?q=payroll&sort=system&pageSize=25')).json()) as { hits: { record: { id: string; systemName: string } }[] };
  const systems = api.hits.map((hit) => hit.record.systemName);
  expect(systems).toEqual([...systems].sort((a, b) => a.localeCompare(b, 'en', { sensitivity: 'base' })));
  await expect(results(page)).toHaveCount(api.hits.length);
  await expect(results(page).first().getByRole('link')).toHaveAttribute('href', new RegExp(`/${api.hits[0]!.record.id}(#|$)`));

  // Best match again: the URL says nothing of the sort.
  await sort.selectOption('best');
  await expect(page).toHaveURL(/\/search\?q=payroll$/);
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

test('search: the quick results find a server by its short name exactly, and date their knowledge entries', async ({ page }) => {
  await signIn(page, '/systems');
  const box = page.getByRole('combobox', { name: 'Search VITALS' });

  // A server's short name: the hosts come first, the whole name exact, with its environment.
  await box.fill('hrsql-p01');
  const hosts = page.getByRole('listbox', { name: 'Quick results for hrsql-p01' });
  await expect(hosts.locator('.ogroup__k').first()).toContainText('Hosts');
  const server = hosts.getByRole('option').first();
  await expect(server.locator('.opt__host')).toHaveText('hrsql-p01.corp.riverton.example');
  await expect(server.locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(server.locator('.opt__sub')).toHaveText(/^Server in Harbor HR.* · Production$/);

  // A knowledge entry found by its title says where it is and when it was written.
  await box.fill('sftp timeout');
  const entries = page.getByRole('listbox', { name: 'Quick results for sftp timeout' });
  const entry = entries.locator('.ogroup').filter({ hasText: 'Knowledge entries' }).getByRole('option').first();
  await expect(entry.locator('.opt__sub')).toHaveText(/^Harbor HR › Payroll export feed · [A-Z][a-z]{2} \d{1,2}, \d{4}$/);
});

test('search: on a phone the box opens the search sheet, a modal dialog that Escape and Cancel close', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page, '/systems');
  const box = page.locator('#gq');
  await expect(box).toHaveAttribute('placeholder', 'Search');

  await box.click();
  const sheet = page.getByRole('dialog', { name: 'Search VITALS' });
  await expect(sheet).toBeVisible();
  expect(await sheet.evaluate((dialog) => dialog.matches(':modal'))).toBe(true);
  const own = sheet.getByRole('combobox', { name: 'Search VITALS' });
  await expect(own).toBeFocused();
  await expect(sheet.locator('.qr__tips')).toContainText('Type at least 2 characters.');

  await own.fill('hrsql');
  const list = sheet.getByRole('listbox', { name: 'Quick results for hrsql' });
  await expect(list).toBeVisible();
  await expect(own).toHaveAttribute('aria-expanded', 'true');

  // The page behind can't be reached: Tab and Shift Tab go round the sheet's box and Cancel.
  for (const key of ['Tab', 'Tab', 'Tab', 'Shift+Tab', 'Shift+Tab']) {
    await page.keyboard.press(key);
    expect(await page.evaluate(() => document.activeElement?.closest('dialog.gsheet') !== null)).toBe(true);
  }

  // Escape closes it, and the focus goes back to the top bar's box, with what was typed.
  await own.focus();
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  await expect(box).toBeFocused();
  await expect(box).toHaveValue('hrsql');

  // A tap opens it again, with the results; Cancel closes it.
  await box.click();
  await expect(sheet).toBeVisible();
  await expect(list).toBeVisible();
  await sheet.getByRole('button', { name: 'Cancel' }).click();
  await expect(sheet).toBeHidden();
});
~~~~

- [ ] **Step 2: Run them**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e -- e2e/search.spec.ts e2e/accessibility.spec.ts e2e/screens.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  43 passed
~~~~

- [ ] **Step 3: Compare the screenshots with the samples**

Open `client/e2e-screenshots/quick-results-*.png`, `quick-results-host-*.png`, `search-page-*.png`,
`search-host-*.png`, `search-empty-*.png` and `search-no-results-*.png` beside
`docs/design-samples/sub-project-4/quick-results.html` (states "harb", "hrsql-p01" and "kronos", and "See it at 390
px") and `search-page.html` ("payroll", "hrsql-p01", "No search yet", "Only archived"), at 1440 and 390 px, light and
dark. They match but for what Decision 69 lists (the sample data's own words, a server's role, the Sort menu from
Direction A's Search screen). Nothing to commit from this step; the folder is ignored.

- [ ] **Step 4: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/screens.spec.ts client/e2e/search.spec.ts client/e2e/support.ts
git commit -q -F - <<'EOF'
test(e2e): search on the sample data: an alias, a typo, a host name whole and short, a DNS alias, a KB number and a file's text; the Sort menu, the time taken, terms and sizes; filters in the URL; the dropdown by keyboard; the phone's modal sheet; axe on the search screens

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 10: The README and the design log

Records Decisions 65 to 81, the API's extras, the search sheet, and Lucene.NET's licence as accepted (Decision 81).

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

`GET search` searches every system, component, field value (a list's items one by one), knowledge entry and attachment, best match first; anyone who can read can search. A query is plain words, "quoted phrases" and `-excluded` words, at most 200 characters (words past the sixteenth are left out and counted in `ignoredWords`); nothing else in it means anything, so `*`, `?`, `~`, `field:` and the like are just characters. Host names, DNS aliases, IP addresses, KB numbers (`KB-0031`, `kb31`), certificate thumbprints and external ids are matched exactly and come first; a host's first label counts as its name when it has a digit (`hrsql-p01` finds `hrsql-p01.corp.riverton.example` exactly; `harbor` of `harbor.riverton.example` stays a word). Otherwise a system's name or alias counts most, then a knowledge entry's title, a component's name, short values and long text. From four letters a word also matches as the start of a word and with a typo (two from eight letters). Filters (each may repeat): `kind` (`system`, `component`, `field`, `knowledgeEntry`, `attachment`), `type`, `class`, `template` (ids), `owner`, `environment`; archived records only with `archived=true`. `sort` is `best` (the default), `newest` or `system` (by the system's name), best match first among equals. Each hit says where it matched (a field, a knowledge entry, a file, its page or sheet and its `sizeBytes`), why it ranked, how many of the query's words and phrases it matched (`termsMatched` of `termsTotal`) and its `date` (a knowledge entry's, an upload's, a record's last change), and has a snippet: HTML with the text escaped and the matches in `<mark>`; its record says its system's type, its owner and its template, a hit on a record's name or an entry's title has `context` (the short description, or the entry's first text), and a hit on a server or host name has `host` (the name that matched, the environment, the addresses, and for a DNS alias the server it points at). The counts give the hits for every value of every filter, and `tookMs` how long the server's index took. `GET search/quick` gives up to three systems and components, knowledge entries, hosts (names and addresses starting with a one-word query) and attachments, for the top bar, with how many hits the query has (`total`, as `GET search` counts them) and how many each group has. Searches have a rate limit of their own (`Api:Limits:SearchRequestsPerWindow`).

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

In the app, the top bar's search box (press `/` or Ctrl K, ⌘ K on a Mac, from anywhere but a text field) shows quick results after two characters: the arrow keys move through them, Enter opens one, and Enter with none chosen (or "See all results") opens the Search page. On a phone the box opens a full-screen search sheet, a modal dialog that Escape or Cancel closes. The Search page (`/search`, the rail's Search) shows the results with where each matched and why, how long the search took, filters with counts (kind, system type, class, template, owner, environment, archived), the Sort menu (best match, newest, system name) and pages of them, rows per page saved as your preference; the query, filters, sort and page are in its address, so a search can be bookmarked and shared (`/search?q=payroll&kind=knowledgeEntry&class=A&sort=newest`). Snippets are shown as text, never as HTML.

Attachments are searched by their names and the text inside: PDF, Word, Excel, PowerPoint, text, CSV, Markdown and log files are read when they are uploaded, up to 1 MB of text a file and 15 seconds; pictures are not (there is no OCR), nor are archives, Visio drawings or older Office files. A file that can't be read is kept, and found by its name. Files uploaded before search existed are read once in the background when VITALS starts.

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database. An index written by an older VITALS (4a's, before hosts' first labels, dates and sizes were kept) is rebuilt once when the server starts.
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

In `README.md`, replace:

~~~~markdown
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. |
~~~~

with:

~~~~markdown
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, which limits that code to Microsoft run-time technology such as .NET, which VITALS runs on (accepted on 2026-10-07). |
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

**The API gives the screens what the samples show.** A hit's record says its system's type (the lookup's label), its owner and its template (id and name); a hit says its `context`, a record's short description or a knowledge entry's first text (at most about 180 characters, cut at a word), shown when its name or title matched rather than the name again; `GET search/quick` says how many hits the query has (`total`, the kind counts summed, as `GET search` counts them) and how many each group has. With Michael's 4b decisions (spec 4 section 9) both also say how long this server's index took (`tookMs`, measured around the index alone), and every hit says how many of the query's words and phrases it matched (`termsMatched` of `termsTotal`), its `date` (a knowledge entry's, when it was added, as the record page dates it; an upload's; a record's last change for the record and its fields), a file's `sizeBytes`, and for a hit on a server or a host name its `host`: the name that matched (a DNS alias when one did), the server's environment as the lookup labels it, its addresses, and for an alias the server it points at. *Why:* the samples' "Vended system › Class A › Dana Whitfield", "3 of 5", "See all 27 results", "29 ms", "Both terms", "PDF · 640 KB", "Sep 12, 2026" and "DNS alias of sqlclus01-n1, a server in SQLCLUS01 · Production"; one request a keystroke.

**A host's first label is an exact host name when it has a digit.** `hrsql-p01` finds `hrsql-p01.corp.riverton.example` exactly and first, with the "Exact · Host name" stamp, in the Search page and the quick results (where it names the whole host). The index keeps the label as a second exact term that remembers its whole name. A first label with no digit stays a word: `harbor` of a host `harbor.riverton.example` (a certificate's or a host name field's) would otherwise put that host above Harbor HR for "harbor hr", and `sqlprod` above anything named so. The index's format is 2, so every server rebuilds its index once. *Why:* spec 4 section 9; the digit keeps machine names exact without turning words into hosts.

**Sorting: best match, newest, system name.** `sort=newest` orders by the document's date and `sort=system` by the system's name (lower case), each best match first among equals; anything else is a validation problem, and the quick results are always best match. The Search page's Sort menu (Direction A's Search screen) sits between the count and "Show"; a choice goes to the first page and keeps the filters, and the URL carries `sort` only when it isn't best match. Under another sort the foot says "Newest first" or "By system name, best match first within each", and an exact match no longer says it is listed first. *Why:* spec 4 section 9; Direction A's Sort menu.

**Each hit's terms are counted in the index, not guessed.** For a query of two words or more, each word's own part of the expanded query (its exact terms, the word, its prefixes and typos) is read once a segment and stepped through the page's hits; phrases always match. The page shows "Both terms", "All 3 terms" or "2 of 3 terms" under the stamp. *Why:* the sample's detail line; the same matching the search used, at the cost of one scorer a word a segment.

**Snippets are never HTML in the page.** The client reads a snippet as runs of text: only the exact tags `<mark>` and `</mark>` and the five escapes the API writes mean anything; any other `<` stays text. The templates show each run as text inside `<mark>` or not; there is no `innerHTML` and no `bypassSecurityTrust…` anywhere in search. Titles, places, contexts, host lines and labels are text the client marks itself. *Why:* spec 4 section 5 escapes on the server; the client adds a second wall, so a bug in either never becomes markup.

**Close spellings are told on the client.** A mark is "as typed" when a word in it starts with a word of the query (folded as the index folds them); it is cut to that start ("Harb" of "Harbor"), and marks a separator splits are joined when the query has them together ("hrsql-p01", a quoted phrase). A hit whose marks are all close spellings gets the dashed stamp; when every hit on the page is one, the line under the box says "No exact match for harbr. Showing close spellings: harbor." with "Search for exactly “harbr”" (the word quoted). The API has no "Search instead for" suggestion, so the page offers none. *Why:* the samples' dashed stamp and line, without another API field.

**The URL is the search.** `/search?q=…&kind=…&type=…&class=…&template=…&owner=…&environment=…&archived=true&sort=newest&page=2`, the API's own names and values, only what is set. What a URL says is only ever text: the query cut to 200 characters, each filter to 50 values of at most 200, a sort the API doesn't know is best match, a page that isn't a whole number from 1 is page 1, a page past the first 1,000 results asks for the last one there is; the API checks the rest. Every change is a navigation (Back goes back through them); a page past the end, or past the first 1,000 results, goes to the last page there is (in place of the address); an edit in the box survives a filter change; a new query keeps the filters and the sort and goes to page 1, a filter or a sort goes to page 1, Clear and "Search for exactly" start afresh. *Why:* spec 4 section 3 ("shared and bookmarked").

**The Search page, as the sample.** Filters on the left (folded into a panel under 900 px): kinds, system types and environments as check boxes with counts (grey at 0), classes as plates, templates and owners as selects ("Any template"), and Include archived (a switch: "1 more result", from the archived count). Applied filters are chips that remove themselves. The line over the results says how many there are and how long the search took ("14 results · 29 ms"), with Sort and Show. Each result: its tag (a field's by its type: Server, DNS alias, URL, Contact, Secret, Certificate), the KB number or the page or sheet, its title linked to its record's page (at the entry, at the attachments), where it sits (a host's environment last), its text (for a hit on a host's name or address what it is and where: "Server in Harbor HR · Production · 10.20.6.30"; for a file found by its name its kind and size), the meter from `strength`, the reason stamp, "Listed first" for an exact match or the terms matched; other pages of a file on the same page of results fold into "Also on pages 5 and 8". Rows per page ("Show") with the size saved as `pageSizes.search` (25 unless set, 100 at most), the pager under the results, the focus on the results after a page change, and "Showing the first 1,000 of 1,234" past the API's limit (the pages stop where the API does: 33 pages of 30). The results and the line under the box are always for the search they answer, while the next one loads. The browser's title starts with the query ("payroll · Search · VITALS"), so it is in the browser's history as the address already is; the page's box has a shorter placeholder on a phone. *Why:* spec 4 sections 3 and 9; the approved samples.

**The empty page says what to type in general words.** Its legend shows plates to read, not searches to run: "a system’s name", "an alias", "a host name", "an IP address", "a KB number", "words from an error message", "words in a runbook", and the syntax as `"two words"` and `word -other`; "Check the spelling" (here and in the quick results) no longer names Harbor HR. *Why:* spec 4 section 9: a real estate has none of the sample data's names.

**No results says what to try.** Removing a filter, each applied filter with how many results there are without it, or else clearing them all with how many results there are without any (one-hit searches, at most 9, only in this state; a count that fails is unknown, never 0); fewer words for a query of three or more (a hit needs half of them), each a search to try; archived records, with how many match; the spelling. *Why:* the sample's "Filtered to nothing" and "Only archived".

**The top bar's box.** A combobox and grouped listbox, as the record picker: after 2 characters and 120 ms it asks `GET search/quick`, an answer to text since changed is dropped (and nothing of it can be chosen, by keyboard or mouse), a group with an exact match comes first, groups show "of N" when there are more, hosts (by the start of their name) have their own group, and the last row is always the Search page ("See all 22 results for “harb”", or "Search again, including archived records" when nothing matched). A knowledge entry found by its title or number shows where it is and its date; a file found by its name, its kind and size; a host, what it is, where, its environment, its address when that matched, and for a DNS alias the server it points at. Arrows, Enter, Escape (the list, then the box), Tab; none of them while an input method composes. Each row says to a screen reader what it is, where, why it matched and, for text inside a body or file, that text; a host row starts with the host. "/" and Ctrl K (⌘ K on a Mac; the key's place too, for other keyboard layouts) focus it from anywhere, except while typing in a text field, a select or rich text, while an input method composes, or with a dialog open; Ctrl Shift K and Alt / are left alone. Where the box isn't shown (a phone's Search page) they go to the page's own box. The box loads just after the frame (`@defer (on immediate)`, drawn inert until then): the initial bundle stays under its 550 kB budget. *Why:* spec 4 sections 3 and 4; the sample; searches' own rate limit.

**On a phone the box opens the search sheet, a true modal dialog.** Under 700 px, focusing, tapping or typing in the top bar's box opens a native `<dialog>` shown with `showModal()`: a box of its own with Cancel, the results, and its own polite region, over the whole screen. The page behind is inert and doesn't scroll; Tab and Shift Tab go round the sheet's controls rather than out to the browser; Escape and Cancel close it, keeping what was typed, and the focus goes back to the top bar's box (which doesn't open the sheet again until it is tapped or typed in); choosing a result closes it; a window that grows wider than a phone closes it. Under 520 px the top bar's box has a row of its own, and on the Search page it is left out (that page has its own box). *Why:* spec 4 section 9; a screen reader can no longer reach the page behind it.

**Field hits open their record's page at the top.** Knowledge entries open at their anchor and attachments at the record's attachments; the record page has no anchor for a single field yet. *Why:* the hit carries the field's key and section title, not the section's anchor.

**The samples' words for two reasons.** "Short description" and "Tags" from the API read "In short description" and "In tags". *Why:* the samples.

**Lucene.NET's licence is accepted.** Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, whose platform clause limits that code to Microsoft run-time technology such as .NET, which VITALS runs on. Michael accepted it on 2026-10-07; the README's Layout says so. *Why:* spec 4 section 9; spec 4 asked for MIT or Apache-2.0 packages, and this is the one notice beyond them.

**An independent review read the plan and code as they were written,** with a security lens on snippet rendering, URL-carried queries and the keyboard shortcuts, and, for the 4b decisions, on the new response fields (host names, addresses, environments and alias targets are values every reader already reads on the record's page; a secret's value never reaches the index), the sort parameter (a closed set, refused otherwise) and the snippets (unchanged). Found and fixed while the plan was written: an answer to older text could be shown and opened while the newer search waited; Enter and the arrows acted during an input method's composition; a page past the end showed nothing, and page sizes that don't divide 1,000 offered a page the API doesn't serve; host rows didn't say their host to a screen reader; a failed count read as "no results without it"; the line under the box and the marks described the last answer under a new query; the focus was lost after a suggested filter's chip; a page past the first 1,000 results stayed in the address; "Use fewer words" was offered where fewer can't find more; Ctrl K missed other keyboard layouts; a query cut at 200 could split an emoji; the exact group wasn't first; "Use fewer words", "Without any, N results match", the browser's title and the phone's placeholder were missing; a screen reader heard "dNS aliases of"; for the 4b decisions it found the new fields, the sort parameter and snippet escaping sound (a server's names, addresses and environment come with the record every reader gets, whatever columns its page shows; a secret's value never reaches them), and found and fixed: a context cut at 180 characters could split an emoji; a single-label DNS alias could be reported as the server whose first label it shares; the terms count relied silently on the query's clause order; an empty `sort` was refused; "Opening …" wasn't said after the phone's sheet closed; the sheet put the focus in its box after the tap rather than within it (a phone's keyboard may not come up); narrowing the window to a phone's left the dropdown open. *Why:* the brief.

**Accepted for now (4b):**
- Close spellings are judged from the marks on the page of results, not across every result.
- The initial bundle has about 3 kB left under its budget.
- Pages of one file fold into one result only within a page of results, so a page can show fewer rows than its size.
- The quick results' "nothing matches" text sits outside the listbox (the sample has it inside), so the listbox holds only options.
- A host's line doesn't repeat the server's role (the sample's "Database (export staging)"), and its address isn't set in the monospaced face; a match in the role still shows in the snippet.
- The hosts group has no "of N": the quick results give the first three hosts only.
- The quick results are always best match first; only the Search page sorts.
- "Newest" mixes dates of different kinds: an entry's when it was added, a file's upload, a record's last change.
- Until a server has rebuilt its index to format 2 (seconds after it starts), results from the old index show no date or file size.
- The system-name sort compares lower-case names byte by byte, so an accented name sorts after z.
- A host's first label is exact only when it has a digit, a narrowing of spec 4 section 9 that Michael is asked to confirm.
- The phone's sheet was checked in Chromium at phone sizes, not on a phone's own browser.
~~~~

- [ ] **Step 2: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README and design log for 4b: the search screens and the API's extras; 4b's decisions; Lucene.NET's licence accepted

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
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   571, Skipped:     0, Total:   571
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   820, Skipped:     0, Total:   820
      Tests  737 passed (737)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  103 passed
~~~~

- `dotnet build` reports 0 warnings; the five .NET test projects pass with the counts above; the client's unit tests, lint, `check:api` and the build checks pass (no budget warning); Playwright passes every test.
- A search for Harbor HR's alias, a typo, a host name (whole, and `hrsql-p01` exactly, first), a KB number and the text inside an uploaded file finds what the guide expects, first; the Sort menu, filters with counts and the page live in the URL; each hit says what the samples show (the time a search took, the terms matched, a file's size, a host's environment, address and alias target, an entry's date in the quick results); the top bar's dropdown works from the keyboard; on a phone the search sheet is a modal dialog; axe finds nothing in light or dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written (Decision 74).
- [ ] `docs/design-log.md` has the 4b section (Task 10) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/4b-search-screens` from main `c810f73` (after 4a merged as PR #33). The plan was written by session vitals-41, revised for Michael's §9 decisions, and built by this session.
- **Final counts:** Search 112, Export 191, Core 571, Data 707, Api 820, with 0 warnings. The client has 737 tests, lint is clean, `check:api` is up to date, and the build checks pass within the bundle budget. Playwright passes 103 tests.
- **Divergences:** none in the code. Commit trailers name the model that wrote each commit. Task 9's screenshot comparison was skipped under Michael's no-sign-off rule (2026-10-05).
- **Michael's decisions applied:** a host's first label counts as exact only when it contains a digit (confirmed on 2026-10-07); generic empty-page examples; a modal phone sheet; Lucene.NET's licence accepted; the API extras.
- **Reviews:** none, as Michael chose on 2026-10-05.

## Next: sub-project 5 (the dashboard and reminders)

Sub-project 5 is the dashboard and reminders (the guide's "Dashboard" and review reminders): the rail's Dashboard item and the start page (the Systems list until then, `app.routes.ts`).

- **For 5:**
  - The initial bundle has about 3 kB left under its 550 kB warning budget: a dashboard as the start page should load lazily, as every screen but the shell does, and anything new in the shell can follow the search box's `@defer`.
  - `search/search-hits.ts` turns any search hit into what a screen shows (tag, title, place, link, a host's line), `GET search` with `pageSize=1` counts anything search finds, and `sort=newest` lists what changed last, should the dashboard want any of them.
  - The record page has no anchor for a single field; a field hit opens its record at the top (Decision 72). A field anchor would serve search and the dashboard's reminders alike.
- **For Michael:**
  - **Please confirm:** a host's first label is exact only when it has a digit (Decision 75), which narrows spec 4 section 9 ("a host's first label counts as an exact host name"). `hrsql-p01`, `sqlclus01-n1` and `web01` are exact; `harbor` of `harbor.riverton.example` and `sqlprod` stay words, so "harbor hr" would still find Harbor HR before a certificate installed on a host `harbor.riverton.example`. To count every first label instead, drop the digit condition in `ExactTerms.Hosts` and move `harbor.riverton.example` and `payroll-db.corp.riverton.example` to the other test in `ExactTermsTests` (the index format stays 2 within this pull request).
  - The phone's search sheet opens its box within the tap, so a phone's keyboard should come up; it was checked in Chromium at phone sizes, not on an iPhone or Android phone.
  - A host's line on the Search page leaves out the server's role (the sample's "Database (export staging)") and doesn't set the address in the monospaced face; the role would be one more field in the API.
  - "Newest" sorts by each hit's own date: a knowledge entry's when it was added (as the record page shows it), a file's upload, a record's last change. Entries' last change instead?
  - Lucene.NET's licence is recorded as accepted. A published VITALS doesn't carry Lucene.NET's licence file (NuGet packages don't copy it): a third-party notices file in the publish output could go with the deployment task.
