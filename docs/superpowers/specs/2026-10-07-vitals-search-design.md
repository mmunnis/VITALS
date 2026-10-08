# VITALS sub-project 4: search. Design spec

Date: 2026-10-07 · Status: approved in conversation · Sources:
- `docs/VITALS Build Guide.md` ("Search")
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1"; §9 records the search decisions made then)
- the sub-project 2 spec, `docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md` ("spec 2")
- the sub-project 3 spec, `docs/superpowers/specs/2026-10-06-vitals-exports-design.md` ("spec 3")
- `docs/design-log.md`
- the approved design, `docs/design-samples/direction-a-nameplate.html` (its Search screen and the top bar's search box)

## 1. Context

Sub-projects 1–3 are complete (PRs #1–#31). Records, knowledge entries, links, attachments, database platforms and exports work.

The guide: "Search is the fastest path to an answer during an incident, so it must be good." It asks for:
- a ranked list across systems, components, fields, knowledge entries, and attachments where practical;
- a name or alias hit that outranks a long-description hit, and knowledge-entry titles that rank high;
- each hit's source and a short snippet;
- filters by system type, class, template, owner and environment;
- fast results for a few hundred systems and thousands of knowledge entries;
- tolerance of typos and partial words.

Spec 1 §9 chose Lucene.NET in process, with one index document per system, component, knowledge entry, field value and attachment. It set the boosts (name and alias ×10, knowledge-entry title ×6, component name ×5, short field values ×2, long text ×1), fuzzy and prefix matching, highlighted snippets, and a single-instance assumption. This spec replaces the single-instance assumption for search (section 4).

## 2. Decisions made with the product owner (2026-10-07)

| Question | Decision |
|---|---|
| Attachments | **File names and the text inside.** Text comes from PDF, Word, Excel, PowerPoint, text, CSV and Markdown files, extracted at upload. Images and scans aren't read (no OCR). |
| The top bar's search box | **Quick results, then the page.** "/" or Ctrl K focuses it from anywhere. As you type, a dropdown shows the top few matches, grouped. Enter opens the full Search page. |
| Query syntax | **Plain words, smart matching.** Quotes find a phrase and `-word` excludes a word. Host names, IP addresses, KB numbers and certificate thumbprints are recognised and matched exactly, first. Typos and partial words are forgiven. There are no field prefixes. |
| Engine | **Lucene.NET** (Apache 2.0), in process, pinned to the newest 4.8 release. Michael asked about its beta label and accepted it. |
| More than one server | **Search is designed for load-balanced servers now.** Each server keeps its own local index, fed from a change table in the database. The other single-server pieces (bulk export queue, data-protection keys, attachments storage, rate limits) are recorded as a separate deployment task to schedule later. |

## 3. Phases

- **4a. The index and the search API (server).**
- **4b. The screens (client):** the Search page and the top bar's quick results.

Each phase is one pull request, done when its plan's own checks pass (no review rounds and no screenshot sign-off; Michael, 2026-10-05). **Samples first:** before the 4b plan, Direction A samples in `docs/design-samples/sub-project-4/` show the quick-results dropdown and any Search-page states the approved sample doesn't (attachment hits with page numbers, the empty page, no results, the "being rebuilt" notice), for Michael's approval.

### 4a. The index and the search API

- **What is indexed, one Lucene document each:**
  - each system and component: name, aliases, short description, kind, type, class, template, owner, environments, archived;
  - each field value, with its field key and label, and its record;
  - each knowledge entry: number, title, symptoms, cause, solution, tags, and its record;
  - each attachment page or sheet: file name, page or sheet number, and its record.
- **Text comes from what VITALS already computes.** Each field type's `GetSearchText` gives the words, and `GetIndexTerms` gives the exact terms (hosts, IP addresses, and so on). A new field type is therefore searchable with no change to search.
- **Never indexed:**
  - **Secret values.** Secrets and certificates are indexed by metadata only (name, location, owner, thumbprint), which every reader can already see.
- **Archived records are indexed** but left out of results unless the search asks for them.
- **Ranking:**
  - Lucene's BM25 score with the spec 1 boosts: name and alias ×10, knowledge-entry title ×6, component name ×5, short field values ×2, long text and attachment text ×1.
  - An exact match on a host name, DNS alias, IP address, KB number (`KB-0031`, `kb31`) or thumbprint ranks first.
  - Fuzzy matching (edit distance 1, or 2 for words of 8 letters or more) and prefix matching apply to words of 4 letters or more.
  - Quoted phrases and `-word` exclusions work. Everything else in Lucene's query syntax is escaped.
- **Attachment text** is extracted at upload and stored in a table (`AttachmentText`: attachment id, page or sheet, text, status, reason), so any server can index it without the file.
  - **Extractors:** PDF uses PdfPig (Apache-2.0, already used in tests). Word, Excel and PowerPoint use the Open XML SDK (MIT, already used for exports). Text, CSV and Markdown are read as UTF-8. Any new package must be MIT or Apache-2.0, and its version pinned.
  - **Caps:** 1 MB of text per file and a time limit per file. A file that fails to extract is indexed by name only, with the reason recorded.
  - **Existing attachments:** a one-off background pass extracts the text of attachments uploaded before 4a.
- **Search API:**
  - `GET search?q=&type=&class=&template=&owner=&environment=&kind=&archived=&page=&pageSize=` (Readers). It returns hits, each with:
    - the record (id, name, kind, system, class);
    - where the match was: a field (key and label), a knowledge entry (id, number, title) or an attachment (id, file name, page or sheet);
    - a highlighted snippet, with matches marked and the text escaped;
    - the reason it ranked: "Name", "Alias", "Host name", "KB title", "In <field>", "In <file>, page 3".

    It also returns counts per filter value, and a `rebuilding` flag.
  - `GET search/quick?q=` (Readers): up to 3 matches per group (systems and components, knowledge entries, hosts, attachments) for the dropdown.
  - `POST search/rebuild` (Administrators): asks every server to rebuild its index.
  - All three are listed in `EndpointProtectionTests` and documented in OpenAPI.

### 4b. The screens

- **The Search page** (`/search`), as in the approved sample:
  - the query box;
  - filters on the left (type, class, template, owner, environment, kind, archived), with counts;
  - results showing source, snippet and why each ranked;
  - paged, with the page size saved per user (`pageSizes.search`);
  - the query and filters kept in the URL, so a search can be shared and bookmarked;
  - empty, no-results and "Search is being rebuilt" states.
- **The top bar's search box:**
  - "/" or Ctrl K focuses it from anywhere, except while typing in a field.
  - As you type (after 2 characters, with a short delay), a dropdown shows quick results grouped into systems and components, knowledge entries, hosts, and attachments.
  - The arrow keys move through the results and Enter opens the selected one. Enter with nothing selected, or "See all results", opens the Search page.
  - It follows the combobox and listbox pattern used by the record picker (spec 2).
- **The Search rail item** stops being a placeholder.
- **Playwright:** a search for Harbor HR by alias, a typo, a host name, a KB number, and attachment text; filters; the dropdown by keyboard; and axe in light and dark.

## 4. Architecture

- **`Vitals.Search` (new project):** Lucene.NET and the extractors. It depends on `Vitals.Core` and is used through:
  - `ISearchIndex`: index or remove documents, rebuild, search, quick search;
  - `ITextExtractor`: one per file type;
  - `SearchQueryParser`: phrases, exclusions, recognised exact terms, escaping.
- **The change feed (multi-server ready):**
  - **Writing changes:** every save, delete, archive, restore, upload, attachment delete, knowledge-entry change and template upgrade also writes a row to `SearchChanges` (sequence, entity kind, entity id, change), in the same transaction as the change itself.
  - **Applying changes:** each server runs a hosted indexer. It polls `SearchChanges` every second or so, applies the new rows to its own local index, and records the last applied sequence in a file beside the index.
  - **Trimming:** rows older than a week are trimmed.
  - **Rebuilds:** a server rebuilds from the database, then catches up from `SearchChanges`, when its index is missing, unreadable, or of an older format version. It also rebuilds when the shared rebuild generation stored in `AppSettings` (`Search:RebuildGeneration`, raised by `POST search/rebuild`) is newer than the one its index was built from.
  - **Two or more servers:** each server has its own index folder on local disk (`Search:IndexPath`, default `App_Data/search`). Indexes converge within seconds.
  - **One migration** adds `SearchChanges` and `AttachmentText` for both providers.
- **Performance:** searches are answered from the local index. The budget is 50 ms for a typical query over 500 systems, 5,000 knowledge entries and their attachments. A performance test pins it.
- **Client:** `search/` holds the page, the quick-results dropdown, and a `SearchService` with `httpResource` for reads. The top bar's box lives in the shell.

## 5. Errors and safety

- **Saves never wait on search.** If the indexer is behind or broken, saving still works, and the change feed catches up later.
- **Rebuilding:** while an index is rebuilding, search returns what it has with `rebuilding: true`, and the page says "Search is being rebuilt; results may be incomplete". A corrupt index is rebuilt on the next start.
- **Queries:**
  - capped at 200 characters;
  - Lucene operators, wildcards and regular expressions are escaped, so a query can't run a slow or special search;
  - limits on the number of terms and on fuzzy expansions;
  - searches share the unsafe-request rate limiter's settings (a separate limit for searches) and return 429 when exceeded.
- **Snippets** are built from indexed text and HTML-escaped before matches are marked, so no stored text becomes markup.
- **Secret values never enter the index.** A test seeds a secret value and checks that it is in no index field and no search result.
- **Readers see only what they can read.** Every reader can read every record today. If per-record permissions ever arrive, search must filter by them, and this is recorded for sub-project 6.

## 6. Testing

- **Core and Search:**
  - the query parser (phrases, exclusions, exact-term recognition, escaping);
  - each extractor with real sample files (PDF, DOCX, XLSX, PPTX, TXT, CSV, MD), page and sheet numbers, caps and failures;
  - ranking cases from the guide: name beats long description; alias; knowledge-entry title high; exact host, IP and KB first;
  - fuzzy and prefix matching;
  - snippets and their escaping.
- **Data:**
  - change-feed rows written in the same transaction for every kind of change;
  - trimming;
  - the `AttachmentText` table;
  - the one-off pass over existing attachments.
- **Api:**
  - endpoints, roles, filters and counts, paging, quick results, and rebuild;
  - two indexers on one database ending up with the same results;
  - rebuild and catch-up;
  - a corrupt index recovered;
  - the secret-value test;
  - the performance budget.
- **Client:** the page, its states, the URL, the dropdown and keyboard, and the "/" and Ctrl K shortcuts.
- **Playwright:** section 3, 4b.

## 7. Out of scope

- OCR of images and scanned PDFs.
- Field prefixes in queries (`host:` and similar).
- Saved searches and search alerts.
- Search analytics.
- Per-record permissions (sub-project 6 notes the requirement).
- Moving the bulk export queue, data-protection keys, attachments storage and rate limits to shared storage. That is the separate multi-server deployment task (section 2).

## 8. Open points for the plans

- The exact Lucene.NET package versions (`Lucene.Net`, `Lucene.Net.Analysis.Common`, `Lucene.Net.QueryParser`, `Lucene.Net.Highlighter`, `Lucene.Net.Facet` if used), checked and pinned.
- Whether counts per filter use Lucene facets or a grouped count.
- The indexer's polling interval and batch size. Sequence numbers must be gap-safe across both providers.
- Index folder permissions and its place in the README's deployment notes.

## 9. Decisions for 4b (Michael, 2026-10-07)

These answer the questions left open by the 4a-2 and 4b plans.
- **Exact host names:** a host's first label counts as an exact host name. For example, `hrsql-p01` matches `hrsql-p01.corp.riverton.example` exactly, with the "Exact · Host name" stamp, as the sample shows. This changes 4a's exact terms.
- **Empty-page examples:** the empty Search page words its examples generically ("a system's name", "an alias", "a host name", "a KB number") rather than using the sample data's names.
- **The phone's search sheet** is a true modal dialog.
- **Lucene.NET's licence is accepted:** Apache 2.0, plus one helper class under the Microsoft Limited Public License, which is limited to .NET. It is recorded in the design log and the README.
- **The API gives what the samples show.** `GET search` and `GET search/quick` add, and the screens show:
  - the time a search took;
  - sorting: best match, newest, system name, with a Sort menu on the Search page;
  - attachment file sizes;
  - how many of the query's terms a hit matched ("Both terms" / "2 of 3 terms");
  - dates on quick results' knowledge entries;
  - for host hits, the host's environment, address and, for a DNS alias, what it points at.

