# VITALS sub-project 4a-1: search, the text, the change feed and the index. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The first half of sub-project 4a (spec 4 section 3 "4a", sections 4, 5, 6 and 8): everything search reads and keeps, on the server. Attachments' text is read when they are uploaded (PDF, Word, Excel, PowerPoint, text, CSV and Markdown, within caps; a file that can't be read is kept and searchable by its name) into a new `AttachmentText` table, and a one-off pass reads the files uploaded before. Every change search shows (a save, an archive or restore, a move, a template upgrade, a knowledge entry, an upload or delete) writes a row to a new `SearchChanges` table in the same transaction as the change. Each server keeps its own Lucene.NET index on its own disk, built from the database and kept up to date from that change feed by a hosted indexer, which reads the feed safely even when numbers commit out of order, trims it after a week, and rebuilds the index when it can't be used or when a rebuild is asked for. Plan 4a-2 adds the query, the ranking and the endpoints on the same branch.

**Architecture:**
- **Core:** `Search/ExtractedText` (an attachment's text, page by page, and how reading it went; `IAttachmentTextExtractor`), `Search/SearchDocument` (one index document: its record, its parts with their weight and reason, its exact terms, where it is), `Search/ExactTerms` (host names, addresses, KB numbers, thumbprints and external ids written one way for documents and queries), `Search/ChangeFeedCursor` (the last sequence applied and the gaps still waited for); `ListFieldType.ItemsOf`.
- **Search (new project, `Vitals.Search`):** `Extraction/*` (one `ITextExtractor` per type: PdfPig with capped stream filters, the Open XML SDK read as streams with byte counting, plain UTF-8; `AttachmentTextExtractor` applies the caps and the time limit, two files at a time); `Index/*` (`SearchIndex`: Lucene.NET 4.8 in a folder of its own, documents replaced a system at a time, the feed cursor committed with the index as its commit data, remade when it can't be read; `VitalsAnalyzer`; `IndexFields`).
- **Data:** the `SearchChanges` and `AttachmentText` tables (one migration, `Search`, for both providers); `Search/SearchChangeInterceptor` (the feed's writer, added to every context); text read at upload and deleted with the file (`AttachmentService`); `Search/AttachmentTextPass` (the one-off pass); `Search/SearchDocumentSource` (a system's documents from the database); `Search/SearchFeed` (reading, gaps, trimming, the rebuild generation).
- **API:** `Search/SearchSetup` (`Search:IndexPath` checked at startup, the services), `Search/SearchIndexer` (a `BackgroundService` polling the feed every second), `Search/AttachmentTextBackfill` (runs the pass once at startup).
- **No endpoint and no client change** (4a-2 adds the endpoints; 4b the screens); the end-to-end run gets an index folder of its own.

**Tech Stack:** .NET 10, EF Core 10, xUnit, as before. New packages, pinned centrally: Lucene.Net 4.8.0-beta00018 and Lucene.Net.Analysis.Common 4.8.0-beta00018 (Apache-2.0); PdfPig 0.1.16 (Apache-2.0) and DocumentFormat.OpenXml 3.5.1 (MIT) were already pinned and now ship in the app.

**Spec:** `docs/superpowers/specs/2026-10-07-vitals-search-design.md` ("spec 4"): section 3 "4a", 4, 5, 6 and 8; spec 1 (`docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`) sections 4.4 to 4.6 and 9. **Samples:** none for 4a (no screen); `docs/design-samples/sub-project-4/` is for 4b. **Next:** plan 4a-2 (`docs/superpowers/plans/2026-10-07-sub-project-4a-2-query-and-api.md`), the same branch and pull request.

**Out of scope here:** the query, ranking, snippets, counts and endpoints (4a-2); the screens (4b); OCR (spec 4 section 7).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| A new `Vitals.Search` project with Lucene.NET and the extractors, depending on `Vitals.Core`; `ITextExtractor` one per file type (spec 4 section 4) | Tasks 1 and 7, Decisions 48 and 49 |
| Lucene.NET pinned to the newest 4.8 release; any new package MIT or Apache-2.0 and pinned (spec 4 sections 2, 3 and 8) | Tasks 1 and 7, Decision 48 |
| Attachment text: PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK, text, CSV and Markdown as UTF-8; images not read; extracted at upload into `AttachmentText` (attachment id, page or sheet, text, status, reason) so any server can index it without the file (spec 4 sections 2 and 3) | Tasks 1, 2 and 4, Decision 49 |
| Caps: 1 MB of text a file and a time limit; a file that fails is indexed by name, with the reason (spec 4 section 3) | Task 1, Decisions 49 and 64 |
| A one-off background pass extracts the text of attachments uploaded before 4a (spec 4 section 3) | Task 4, Decision 50 |
| `SearchChanges` written in the same transaction as every save, delete, archive, restore, upload, attachment delete, knowledge-entry change and template upgrade (spec 4 section 4) | Tasks 2 and 3, Decision 51 |
| Sequence numbers gap-safe on SQLite and SQL Server (spec 4 section 8) | Tasks 2, 6 and 8, Decision 52 |
| Rows older than a week trimmed (spec 4 section 4) | Tasks 6 and 8, Decision 53 |
| Each server: a hosted indexer polling every second or so, its own index folder (`Search:IndexPath`, default `App_Data/search`), the last applied sequence kept beside the index; a rebuild when the index is missing, unreadable, of an older format or older than `Search:RebuildGeneration`, then catching up; indexes converge within seconds (spec 4 section 4) | Tasks 7 and 8, Decisions 54 and 55 |
| What is indexed: systems and components, field values, knowledge entries, attachment pages; words from `GetSearchText`, exact terms from `GetIndexTerms`, so a new field type needs no change (spec 4 section 3) | Task 5, Decision 56 |
| Secret values never indexed; secrets and certificates by metadata only (spec 4 sections 3 and 5) | Task 5 (and 4a-2 Task 5's end-to-end test) |
| Archived records indexed (spec 4 section 3) | Task 5 |
| Saves never wait on search; a corrupt index is rebuilt on the next start (spec 4 section 5) | Tasks 3 and 8 |
| One migration adds `SearchChanges` and `AttachmentText` for both providers (spec 4 section 4) | Task 2 |
| Tests: each extractor with real sample files, page and sheet numbers, caps and failures; feed rows in the same transaction for every kind of change; trimming; the `AttachmentText` table; the one-off pass; two indexers converging; rebuild and catch-up; a corrupt index recovered (spec 4 section 6) | Tasks 1 to 8 |
| Index folder permissions and its place in the README (spec 4 section 8) | Task 8 (folder), 4a-2 Task 6 (README) |
| An independent review of the plans and code, with a security lens on extractors, the change feed, query injection and snippets (the brief) | Done while the plans were written; findings folded in (Decision 64, plan 4a-2) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 4a-1 exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 3c-2 (Decisions 39 to 47). Plan 4a-2 continues from 58, and its last task records 4a's decisions in `docs/design-log.md`.

48. **Packages.** Lucene.Net, Lucene.Net.Analysis.Common and (4a-2) Lucene.Net.Highlighter, all 4.8.0-beta00018 (published on NuGet on 22 June 2026, the newest 4.8 release), pinned in `Directory.Packages.props`. They bring Lucene.Net.Memory and Lucene.Net.Queries at the same version and J2N 2.1.0. J2N's licence is the Apache License 2.0. Lucene.NET's `LICENSE.txt` is the Apache License 2.0 followed by the notices of code it includes: Unicode data, BSD and MIT code, and one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, whose platform clause limits that code to Microsoft run-time technology such as .NET, which VITALS runs on. The package itself is published under Apache-2.0; whether that one class meets spec 4's "MIT or Apache-2.0" is Michael's call (see "Next"). Lucene.Net.QueryParser is not used (queries are built from analyzed words, so no query syntax is ever parsed) and neither is Lucene.Net.Facet (counts are made from the values each document carries for filtering). PdfPig 0.1.16 (Apache-2.0) and DocumentFormat.OpenXml 3.5.1 (MIT), already pinned for tests and exports, now ship in `Vitals.Search`. The search tests also use PDFsharp-MigraDoc 6.2.4 (MIT, pinned in 3b) to write a PDF that needs a password.
49. **Reading attachments' text.** At upload, before the attachment's row is saved, its text is read and saved with it: a row a page (a PDF page; a Word page as Word last laid it out, `w:lastRenderedPageBreak`, else one; an Excel sheet with its name, a row a line and cells by tabs; a PowerPoint slide; a text, CSV, Markdown or log file is one page), or one row (page 0) with the reason when there is no text. Statuses: Extracted, Partial (a cap stopped it; the reason says which), Failed (damaged, a PDF that needs a password, too large once unpacked, too slow; searchable by name only), NotRead (pictures: no OCR; archives, Visio, Outlook and older Office files), Busy (two other files were being read for 20 seconds; read when VITALS next starts). Caps: 1 MB of text a file (the spec's); 15 seconds (what was read by then is kept), and a reader still going 5 seconds later is abandoned; files over 64 MB aren't read; a file may unpack to 64 MB in all (a PDF's compressed streams are sized before they are unpacked), and an Office package's content types and relationships to 1 MB each (checked before the Open XML SDK opens it); Office text is read a few thousand characters at a time, and a cell holds at most 32,767 characters; at most two files are read at once. The pages read before a cap stopped a file are kept. Reading never fails an upload. Deleting an attachment deletes its text in the same save. Text is cleaned (control characters and broken surrogate pairs become spaces).
50. **The one-off pass** (`AttachmentTextPass`, run once in the background at every start by `AttachmentTextBackfill`) reads each attachment that has no text rows, or only a Busy one, oldest first. It first claims the file with a committed Failed row ("Reading it didn't finish, so only its name is searchable.") and then replaces it with the text in one save, so a second server leaves the file alone and a file whose reading stops VITALS isn't read again at every start; stopping VITALS while a file is read gives its claim back. A file missing from storage is Failed with that reason. Once every file has text it costs one query a start.
51. **The change feed's writer** is a SaveChanges interceptor added to every context, as the audit's is: one row per thing changed per save, in the same SaveChanges, so it commits or rolls back with the change. A system or component counts when created, deleted, or changed in what search reads (name, short description, aliases, type, class, owner, template and version, document, archived, parent component): archive, restore, move and template upgrade included; a review, which changes only review dates, writes none. A knowledge entry counts when created, deleted or changed in its title, symptoms, cause, solution or tags; an attachment when uploaded or deleted, or when its text is stored (its record must be loaded then). Each row names the record whose documents change. A save that failed and is tried again drops the rows it had added, as the audit does.
52. **Gap-safe sequences.** `Sequence` is the database's own: a bigint identity on SQL Server, an AUTOINCREMENT integer on SQLite (never reused, even after trimming). Transactions commit in their own order, so a number can appear after a higher one or never (a rollback; SQL Server's identity jumping ahead after a restart). The indexer's cursor (`ChangeFeedCursor`) keeps the highest number applied and the numbers below it not seen yet (its gaps), reads those again on every poll, and gives a gap up after 10 minutes, longer than any save's transaction; past 200 gaps the two closest are joined, waited for as long as the younger (re-reading rows already applied does no harm). Applying a row means indexing its system again from the database as it is now, so late or repeated rows do no harm; only a row never seen would. After a rebuild the cursor starts at the feed's highest number, with the missing numbers among its newest 1,000 as gaps (a transaction that took a number before the rebuild read the data may not have committed yet). A counter row locked by every save would have given numbers in commit order, but every save in VITALS would then wait for every other.
53. **Trimming.** Each server's indexer trims rows older than a week once an hour, 1,000 rows at a time (so a large delete never holds up the table every save writes to). It first raises the `Search:TrimmedThrough` counter (which only rises), so a server whose index applied less than that rebuilds instead of missing what was trimmed; the indexer checks it again after reading each batch, in case another server trimmed meanwhile. The feed's highest number is the newest row's or the trimmed-through number, whichever is higher (a week with no changes trims every row).
54. **Each server's index.** `Search:IndexPath` (default `App_Data/search`, relative to the content root) is the server's own folder; the index is its `lucene` subfolder, the only thing VITALS ever deletes there. Startup creates it (for VITALS' own account only, where the system has such permissions) and refuses a folder that holds VITALS itself or is inside the web root (the index holds every record's and attachment's text), or that it can't write. The format version, the rebuild generation the index was built to and the feed cursor are written into the index itself, as the commit data Lucene saves with every commit (in its `segments_N` file, beside the index's other files), rather than in a separate state file: they can never disagree with the index, whatever moment the server stops. An index that can't be read is deleted and made again. One another process holds (two servers sharing a folder, or the old process for a moment while IIS recycles) is left alone and retried, as in Decision 55; search on that server says it is being rebuilt meanwhile, and the first failure is logged as critical.
55. **The indexer** (one per server) polls every second (`Search:PollSeconds`), applies up to 500 rows at a time (`Search:BatchSize`), and indexes each system touched again, whole, 25 systems at a time (`Search:RebuildBatchSize`): a system's documents carry its name, type and class, so a rename or class change reaches its components', entries' and files' documents. It rebuilds, 25 systems at a time, when the index has no finished build, another format, an older generation than `Search:RebuildGeneration`, applied less than the feed has trimmed, or more than the database has (another database). A rebuild empties the index and commits it unfinished first, so a server stopped halfway rebuilds again; searches answer meanwhile from what is there, and the rebuilding flag is cleared only by a poll that opened or rebuilt the index. Once an hour it trims the feed and merges away replaced documents, which Lucene otherwise keeps counting in the statistics ranking uses. A record whose values can't be read is indexed by its name and logged, and an entry or file that fails is left out and logged, so one bad row never stops indexing. Failures, and an index another process holds, are logged and retried after 2, 4, 8 seconds and so on, up to a minute. `RunOnceAsync` can be called by tests, never at the same time as the background loop.
56. **What a document holds.** One document for each system and component (name and aliases, short description, owner), each field value (a list's items one by one: a server, a contact, a secret, a certificate), each knowledge entry (title, tags, symptoms, cause and solution as plain text, its number), each attachment's name, and each page with text. Each carries its record: name, kind, system and parent; its system's type and class (the guide's "system type" and class filters, so a component and everything on it go with its system); its own template, owner and environments (the environment codes of its own servers); and whether it is archived. Codes are kept in lower case; labels are looked up when a search answers. Field labels are not searched. Secrets give only what every reader sees (name, used by, location); `SecretValues` is never read. Exact terms: host names and DNS aliases, IP addresses, external ids, thumbprints (any short value that is 40 or 64 hex digits) and KB numbers.
57. **Words.** The analyzer (what turns text into the words Lucene keeps) splits on anything that isn't a letter or digit (`sqlclus01-n1.riverton.example` is four words, `svc_harbor_sftp` three), lower-cases and folds accents; no stemming (typos and partial words are handled by fuzzy and prefix queries in 4a-2). A field's values sit 100 positions apart, so a phrase never spans two values. Besides its words, a document keeps per-document values for its filters (kind, type, class, template, owner, environments, archived) that Lucene can read quickly for every hit, and itself, as JSON, for showing.

(Decisions 58 to 64 are in plan 4a-2: the query, ranking, the results, quick results, the endpoints, the performance test and the review.)

## Conventions for every task

- Start after the pull request with spec 4 and its samples (for 4b) has merged: on a new branch from `main`: `git fetch origin && git switch -c feature/4a-search origin/main`. Commit both plans first, as 3c-1 did: `git add docs/superpowers/plans/2026-10-07-sub-project-4a-1-text-feed-index.md docs/superpowers/plans/2026-10-07-sub-project-4a-2-query-and-api.md && git commit -m "docs(plan): sub-project 4a, search: the text, the change feed, the index, the query and the API"` (with the trailer). Plans 4a-1 and 4a-2 are one pull request; 4a-2's last task fills in "Status at merge".
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; this plan changes no client code, but the exit criteria run the client's checks and Playwright, after `npm ci` in `client/`.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- The sample files the extractor tests read are written from base64 (Task 1) and checked by their SHA-256; they are committed as they are (`.gitattributes` keeps git from changing their line endings).
- Migrations are made by the pinned `dotnet-ef` tool (Task 2); the commands need no database.
- The API's tests give every host an index folder of its own under the temporary folder; Playwright's run keeps its index in its own temporary folder too (Task 8).
- **Counts at the start** (where plan 3c-2 ended): Core 549, Data 670, Api 772, Export 191 tests; the client 665; Playwright 79. Task 1 adds a fifth test project, `Vitals.Search.Tests`. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Core/Search/ExtractedText.cs, SearchDocument.cs,          what extraction returns; an index document; exact terms;
  ExactTerms.cs, ChangeFeedCursor.cs (new)                             the feed cursor
src/Vitals.Core/Fields/Types/ListFieldType.cs                        ItemsOf
src/Vitals.Search/ (new project)                                     Extraction/* (the extractors, caps), Index/* (the index)
src/Vitals.Data/Entities/SearchEntities.cs, Configurations/          the SearchChanges and AttachmentText tables
  SearchConfigurations.cs (new), VitalsDbContext.cs
src/Vitals.Data.Sqlite/Migrations, src/Vitals.Data.SqlServer/       the Search migration (made by dotnet-ef)
  Migrations
src/Vitals.Data/Search/ (new)                                        the feed's interceptor, text rows, the one-off pass, documents,
                                                                       the feed reader
src/Vitals.Data/Attachments/AttachmentService.cs                     text read at upload, deleted with the file
src/Vitals.Data/ServiceCollectionExtensions.cs                       the interceptor and services
src/Vitals.Api/Search/ (new)                                         setup, options, the indexer, the backfill
src/Vitals.Api/Program.cs, Vitals.Api.csproj, Hosting/StartupWork.cs the search services; the index folder checked at startup
client/e2e/start-vitals.mjs                                          the end-to-end run's own index folder
Directory.Packages.props, Vitals.slnx, .gitattributes
tests/Vitals.Search.Tests/ (new project), tests/…                    the tests of each task, the sample files
```

---

### Task 1: The `Vitals.Search` project, and attachments' text read within caps

Decisions 48 and 49. A new project, `Vitals.Search`, with one `ITextExtractor` per type and `AttachmentTextExtractor`,
which picks the extractor, applies the caps and the time limit and turns every failure into a reason. Core gets the
contract the data layer will call (`IAttachmentTextExtractor`) and what it returns. PDFs are read with PdfPig through a
filter provider that sizes Flate, LZW and run-length streams before they are unpacked; Office files are checked before
the Open XML SDK opens them and read as streams, a chunk of text at a time, each byte unpacked counted. A new test
project reads seven small real files, one of each type, committed under `tests/Vitals.Search.Tests/Samples/`, and
hostile ones made by the tests (bombs, a huge text node, a PDF that needs a password); two tests measure memory, alone.

**Files:**
- Create: `src/Vitals.Core/Search/ExtractedText.cs`, `src/Vitals.Search/Extraction/AttachmentTextExtractor.cs`, `src/Vitals.Search/Extraction/ExcelTextExtractor.cs`, `src/Vitals.Search/Extraction/ExtractionLimits.cs`, `src/Vitals.Search/Extraction/ITextExtractor.cs`, `src/Vitals.Search/Extraction/OfficePackage.cs`, `src/Vitals.Search/Extraction/PdfTextExtractor.cs`, `src/Vitals.Search/Extraction/PlainTextExtractor.cs`, `src/Vitals.Search/Extraction/PowerPointTextExtractor.cs`, `src/Vitals.Search/Extraction/TextBudget.cs`, `src/Vitals.Search/Extraction/WordTextExtractor.cs`, `src/Vitals.Search/Vitals.Search.csproj`
- Modify: `.gitattributes`, `Vitals.slnx`
- Test: `tests/Vitals.Search.Tests/Extraction/ExtractorTests.cs`, `tests/Vitals.Search.Tests/Extraction/MemoryTests.cs`, `tests/Vitals.Search.Tests/Support/Samples.cs`, `tests/Vitals.Search.Tests/Support/TestPdf.cs`, `tests/Vitals.Search.Tests/Vitals.Search.Tests.csproj`
- Samples (binary, written from base64): `tests/Vitals.Search.Tests/Samples/harbor-checklist.md`, `tests/Vitals.Search.Tests/Samples/harbor-failover.docx`, `tests/Vitals.Search.Tests/Samples/harbor-hosts.csv`, `tests/Vitals.Search.Tests/Samples/harbor-notes.txt`, `tests/Vitals.Search.Tests/Samples/harbor-overview.pptx`, `tests/Vitals.Search.Tests/Samples/harbor-runbook.pdf`, `tests/Vitals.Search.Tests/Samples/harbor-servers.xlsx`

- [ ] **Step 1: The empty project, the test project, the sample files and the failing tests**

In `.gitattributes`, replace:

~~~~
# The generated API types are compared byte for byte by `npm run check:api`, so they keep LF line endings everywhere.
client/src/app/api/schema.d.ts text eol=lf
~~~~

with:

~~~~
# The generated API types are compared byte for byte by `npm run check:api`, so they keep LF line endings everywhere.
client/src/app/api/schema.d.ts text eol=lf

# The search tests read their sample files byte for byte, so git never changes their line endings.
tests/Vitals.Search.Tests/Samples/* -text
~~~~

In `Vitals.slnx`, replace:

~~~~xml
    <Project Path="src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj" />
    <Project Path="src/Vitals.Data/Vitals.Data.csproj" />
    <Project Path="src/Vitals.Export/Vitals.Export.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj" />
    <Project Path="tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj" />
    <Project Path="tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj" />
    <Project Path="tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj" />
  </Folder>
</Solution>
~~~~

with:

~~~~xml
    <Project Path="src/Vitals.Data.SqlServer/Vitals.Data.SqlServer.csproj" />
    <Project Path="src/Vitals.Data/Vitals.Data.csproj" />
    <Project Path="src/Vitals.Export/Vitals.Export.csproj" />
    <Project Path="src/Vitals.Search/Vitals.Search.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj" />
    <Project Path="tests/Vitals.Core.Tests/Vitals.Core.Tests.csproj" />
    <Project Path="tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj" />
    <Project Path="tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj" />
    <Project Path="tests/Vitals.Search.Tests/Vitals.Search.Tests.csproj" />
  </Folder>
</Solution>
~~~~

Create `src/Vitals.Search/Vitals.Search.csproj`:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <!-- Attachment text (sub-project 4): PDF with PdfPig (Apache-2.0); Word, Excel and PowerPoint with the Open XML SDK (MIT). -->
    <PackageReference Include="DocumentFormat.OpenXml" />
    <PackageReference Include="PdfPig" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Search.Tests" />
  </ItemGroup>
</Project>
~~~~

Create `tests/Vitals.Search.Tests/Extraction/ExtractorTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;
using Vitals.Search.Extraction;
using Vitals.Search.Tests.Support;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Vitals.Search.Tests.Extraction;

/// <summary>Reading attachments' text (sub-project 4 spec 4a and 6): each type with a real file, its pages and sheets, the caps and failures.</summary>
public sealed class ExtractorTests
{
    private static readonly AttachmentTextExtractor Extractor = new();

    private static Task<ExtractedText> ExtractAsync(string extension, byte[] content, AttachmentTextExtractor? extractor = null) =>
        (extractor ?? Extractor).ExtractAsync(extension, new MemoryStream(content));

    private static AttachmentTextExtractor With(ExtractionLimits limits) => new(AttachmentTextExtractor.Defaults(), limits);

    [Fact]
    public async Task A_pdf_is_read_page_by_page()
    {
        var text = await ExtractAsync("pdf", Samples.Read("harbor-runbook.pdf"));

        Assert.Equal((ExtractionStatus.Extracted, (string?)null), (text.Status, text.Reason));
        Assert.Equal(
            [
                new ExtractedPage(1, null, "Harbor HR runbook Restart the payroll export service on hrapp01.riverton.example when the SFTP transfer times out."),
                new ExtractedPage(2, null, "Escalation Call Northwind Bank support on 555-0142 after two failed retries."),
            ],
            text.Pages);
    }

    [Fact]
    public async Task A_word_document_is_read_in_the_pages_word_last_laid_out()
    {
        var text = await ExtractAsync("docx", Samples.Read("harbor-failover.docx"));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal(
            [
                new ExtractedPage(1, null, "Harbor HR failover\nFail over the database to sqlclus01-n2 before patching.\tOwner: Dana Whitfield\nStep 1\nPause the payroll export job"),
                new ExtractedPage(2, null, "Rollback\nMove the listener back to sqlclus01-n1 and check the payroll queue."),
            ],
            text.Pages);
    }

    [Fact]
    public async Task A_workbook_is_read_sheet_by_sheet_with_their_names()
    {
        var text = await ExtractAsync("xlsx", Samples.Read("harbor-servers.xlsx"));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal(
            [
                new ExtractedPage(1, "Servers", "Host\tIP\tRole\nhrapp01.riverton.example\t10.20.30.41\tApplication\nhrdb01.riverton.example\t10.20.30.42\tDatabase"),
                new ExtractedPage(2, "Contacts", "Name\tExtension\nDana Whitfield\t4471"),
            ],
            text.Pages);
    }

    [Fact]
    public async Task A_presentation_is_read_slide_by_slide()
    {
        var text = await ExtractAsync("pptx", Samples.Read("harbor-overview.pptx"));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal(
            [
                new ExtractedPage(1, null, "Harbor HR architecture\nPayroll export flows to Northwind Bank over SFTP"),
                new ExtractedPage(2, null, "Support\nThe service desk escalates to the HR systems team"),
            ],
            text.Pages);
    }

    [Theory]
    [InlineData("txt", "harbor-notes.txt", "Harbor HR notes\nThe nightly payroll export runs at 02:00 and retries twice.\nCafé rota: Dana Whitfield")]
    [InlineData("csv", "harbor-hosts.csv", "host,ip,role\nhrapp01.riverton.example,10.20.30.41,application\nhrdb01.riverton.example,10.20.30.42,database")]
    [InlineData("md", "harbor-checklist.md", "# Harbor HR checklist\n\n- Confirm the **failover** window\n- Notify the payroll team")]
    public async Task Text_csv_and_markdown_files_are_read_as_utf8_on_one_page(string extension, string sample, string expected)
    {
        var text = await ExtractAsync(extension, Samples.Read(sample));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal([new ExtractedPage(1, null, expected)], text.Pages);
    }

    [Fact]
    public async Task Control_characters_and_broken_text_become_spaces()
    {
        var text = await ExtractAsync("txt", [.. "Harbor\u0001HR\r\nnotes "u8, 0xFF, .. " end"u8]);

        Assert.Equal("Harbor HR\n\nnotes � end", Assert.Single(text.Pages).Text);
    }

    [Theory]
    [InlineData("png", "Pictures aren't read for search (there is no OCR); only the file name is searchable.")]
    [InlineData("jpg", "Pictures aren't read for search (there is no OCR); only the file name is searchable.")]
    [InlineData("zip", "Archives aren't opened for search; only the file name is searchable.")]
    [InlineData("vsdx", "Visio drawings aren't read for search; only the file name is searchable.")]
    [InlineData("doc", "Older Office files aren't read for search; save it as .docx to make its text searchable.")]
    [InlineData("msg", "Outlook messages aren't read for search; only the file name is searchable.")]
    public async Task Pictures_archives_drawings_and_older_office_files_are_not_read(string extension, string reason)
    {
        var text = await ExtractAsync(extension, [1, 2, 3]);

        Assert.Equal((ExtractionStatus.NotRead, reason), (text.Status, text.Reason));
        Assert.Empty(text.Pages);
    }

    [Fact]
    public async Task Only_the_first_megabyte_of_text_is_kept()
    {
        var text = await ExtractAsync("txt", Encoding.UTF8.GetBytes(new string('a', 1_500_000)));

        Assert.Equal((ExtractionStatus.Partial, "Only the first 1 MB of its text is searchable."), (text.Status, text.Reason));
        Assert.Equal(1024 * 1024, Assert.Single(text.Pages).Text.Length);
    }

    [Fact]
    public async Task The_text_cap_stops_a_pdf_between_pages()
    {
        var text = await ExtractAsync("pdf", Samples.Read("harbor-runbook.pdf"), With(new ExtractionLimits { MaxTextCharacters = 40 }));

        Assert.Equal((ExtractionStatus.Partial, "Only the first 40 bytes of its text is searchable."), (text.Status, text.Reason));
        Assert.Equal([new ExtractedPage(1, null, "Harbor HR runbook Restart the payroll ex")], text.Pages);
    }

    [Fact]
    public async Task A_reader_still_going_at_the_time_limit_keeps_what_it_read()
    {
        var extractor = new AttachmentTextExtractor([new Slow(stops: true)], new ExtractionLimits { TimeLimit = TimeSpan.FromMilliseconds(200) });

        var text = await ExtractAsync("txt", [1], extractor);

        Assert.Equal((ExtractionStatus.Partial, "Only the text read in the first 0.2 seconds is searchable."), (text.Status, text.Reason));
        Assert.Equal([new ExtractedPage(1, null, "read before the limit")], text.Pages);
    }

    [Fact]
    public async Task A_reader_that_does_not_stop_is_abandoned_and_the_file_fails()
    {
        var extractor = new AttachmentTextExtractor(
            [new Slow(stops: false)],
            new ExtractionLimits { TimeLimit = TimeSpan.FromMilliseconds(100), Grace = TimeSpan.FromMilliseconds(100) });

        var text = await ExtractAsync("txt", [1], extractor);

        Assert.Equal((ExtractionStatus.Failed, "Reading it took longer than 0.1 seconds, so its text isn't searchable."), (text.Status, text.Reason));
    }

    [Theory]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("xlsx")]
    [InlineData("pptx")]
    public async Task A_damaged_file_fails_with_a_reason(string extension)
    {
        var text = await ExtractAsync(extension, Encoding.ASCII.GetBytes("%PDF-1.7 PK this is not a real file"));

        Assert.Equal((ExtractionStatus.Failed, "The file couldn't be read (it may be damaged), so only its name is searchable."), (text.Status, text.Reason));
        Assert.Empty(text.Pages);
    }

    [Fact]
    public async Task A_file_larger_than_the_cap_is_not_read()
    {
        var text = await ExtractAsync("txt", new byte[2048], With(new ExtractionLimits { MaxFileBytes = 1024 }));

        Assert.Equal((ExtractionStatus.NotRead, "Files larger than 1 KB aren't read for search."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task A_word_file_that_unpacks_past_the_cap_is_refused_before_it_is_read()
    {
        var bomb = WordFile(new string(' ', 3 * 1024 * 1024) + "hidden");

        var text = await ExtractAsync("docx", bomb, With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.True(bomb.Length < 64 * 1024, $"The test file should be small: {bomb.Length} bytes.");
        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 1 MB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task An_office_file_whose_package_bookkeeping_unpacks_past_its_cap_is_refused()
    {
        var bomb = WithPaddedContentTypes(WordFile("Harbor HR"), 256 * 1024);

        var text = await ExtractAsync("docx", bomb, With(new ExtractionLimits { MaxPackagePartBytes = 64 * 1024 }));

        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 64 KB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task A_pdf_stream_that_unpacks_past_the_cap_is_refused_before_it_is_unpacked()
    {
        var bomb = TestPdf.OnePage("BT /F1 12 Tf 72 720 Td (Harbor) Tj ET\n" + new string(' ', 3 * 1024 * 1024));

        var text = await ExtractAsync("pdf", bomb, With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.True(bomb.Length < 64 * 1024, $"The test file should be small: {bomb.Length} bytes.");
        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 1 MB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task A_pdf_without_text_is_read_and_says_so()
    {
        var text = await ExtractAsync("pdf", TestPdf.OnePage("0 0 m 100 100 l S"));

        Assert.Equal((ExtractionStatus.Extracted, "It has no text to search (a scan or pictures, perhaps)."), (text.Status, text.Reason));
        Assert.Empty(text.Pages);
    }

    [Fact]
    public async Task The_text_cap_stops_a_workbook_and_a_presentation()
    {
        var limits = With(new ExtractionLimits { MaxTextCharacters = 20 });

        var workbook = await ExtractAsync("xlsx", Samples.Read("harbor-servers.xlsx"), limits);
        var presentation = await ExtractAsync("pptx", Samples.Read("harbor-overview.pptx"), limits);

        Assert.Equal((ExtractionStatus.Partial, "Host\tIP\tRole\nhrapp01"), (workbook.Status, Assert.Single(workbook.Pages).Text));
        Assert.Equal((ExtractionStatus.Partial, "Harbor HR architectu"), (presentation.Status, Assert.Single(presentation.Pages).Text));
    }

    [Fact]
    public async Task A_pdf_that_needs_a_password_is_not_read()
    {
        var text = await ExtractAsync("pdf", TestPdf.Protected());

        Assert.Equal((ExtractionStatus.Failed, "The PDF is protected with a password, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task Pages_read_before_a_stream_that_unpacks_past_the_cap_are_kept()
    {
        var pdf = TestPdf.PagesOf("BT /F1 12 Tf 72 720 Td (Restart the export) Tj ET", "BT /F1 12 Tf 72 720 Td (Harbor) Tj ET\n" + new string(' ', 3 * 1024 * 1024));

        var text = await ExtractAsync("pdf", pdf, With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.Equal((ExtractionStatus.Partial, "Only the text read before it unpacked to more than 1 MB is searchable."), (text.Status, text.Reason));
        Assert.Equal([new ExtractedPage(1, null, "Restart the export")], text.Pages);
    }

    [Fact]
    public async Task An_lzw_stream_that_unpacks_past_the_cap_is_refused()
    {
        var text = await ExtractAsync("pdf", TestPdf.OneLzwPage(8 * 1024 * 1024), With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 1 MB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public void Lzw_streams_are_measured_as_pdfpig_unpacks_them()
    {
        var pdf = TestPdf.OneLzwPage(100_000);
        var data = pdf.AsSpan(pdf.AsSpan().IndexOf("stream\n"u8) + 7);
        data = data[..data.IndexOf("\nendstream"u8)];
        var empty = new UglyToad.PdfPig.Tokens.DictionaryToken(new Dictionary<UglyToad.PdfPig.Tokens.NameToken, UglyToad.PdfPig.Tokens.IToken>());

        var unpacked = new UglyToad.PdfPig.Filters.LzwFilter().Decode(data.ToArray(), empty, UglyToad.PdfPig.Filters.DefaultFilterProvider.Instance, 0);

        Assert.Equal(100_000, unpacked.Length);
        Assert.Equal(100_000, PdfTextExtractor.CappedFilters.LzwSize(data, earlyChange: true, long.MaxValue));
        Assert.InRange(PdfTextExtractor.CappedFilters.LzwSize(data, earlyChange: true, 1000), 1001, 99_999);
    }

    [Fact]
    public async Task Files_are_read_a_few_at_a_time_and_one_that_waits_too_long_is_left_for_later()
    {
        using var release = new ManualResetEventSlim();
        var extractor = new AttachmentTextExtractor(
            [new Blocking(release)],
            new ExtractionLimits { MaxConcurrent = 1, TimeLimit = TimeSpan.FromMilliseconds(200), Grace = TimeSpan.FromMilliseconds(100) });

        var first = ExtractAsync("txt", [1], extractor);
        var second = await ExtractAsync("txt", [1], extractor);
        release.Set();

        Assert.Equal((ExtractionStatus.Busy, AttachmentTextExtractor.BusyReason), (second.Status, second.Reason));
        Assert.Equal(ExtractionStatus.Failed, (await first).Status);
        await Task.Delay(100);
        Assert.Equal(ExtractionStatus.Extracted, (await ExtractAsync("txt", [1], new AttachmentTextExtractor([new Blocking(release)], ExtractionLimits.Default))).Status);
    }

    [Fact]
    public void Run_length_streams_are_measured_from_their_length_bytes()
    {
        // Three literal bytes, then 'x' repeated 128 times (257 - 129), then the end of the data.
        Assert.Equal(3 + 128, PdfTextExtractor.CappedFilters.RunLengthSize([2, 1, 2, 3, 129, (byte)'x', 128]));
    }

    private static byte[] WordFile(string text)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(new W.Paragraph(new W.Run(new W.Text(text) { Space = SpaceProcessingModeValues.Preserve }))));
            main.Document.Save();
        }

        return stream.ToArray();
    }

    /// <summary>The same package with <paramref name="padding"/> spaces after the content types' root element.</summary>
    private static byte[] WithPaddedContentTypes(byte[] package, int padding)
    {
        using var output = new MemoryStream();
        using (var source = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
        using (var target = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var read = entry.Open();
                using var copy = new MemoryStream();
                read.CopyTo(copy);
                var bytes = copy.ToArray();
                if (entry.FullName == "[Content_Types].xml")
                {
                    bytes = [.. bytes, .. Encoding.ASCII.GetBytes(new string(' ', padding))];
                }

                using var write = target.CreateEntry(entry.FullName, CompressionLevel.SmallestSize).Open();
                write.Write(bytes);
            }
        }

        return output.ToArray();
    }

    /// <summary>A reader that holds its turn until it is released, whatever the time limit says.</summary>
    private sealed class Blocking(ManualResetEventSlim release) : ITextExtractor
    {
        public IReadOnlyList<string> Extensions { get; } = ["txt"];

        public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
        {
            release.Wait(TimeSpan.FromSeconds(10));
            return [new ExtractedPage(1, null, "released")];
        }
    }

    /// <summary>A reader that keeps going until the time limit; one that stops returns what it "read" by then.</summary>
    private sealed class Slow(bool stops) : ITextExtractor
    {
        public IReadOnlyList<string> Extensions { get; } = ["txt"];

        public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
        {
            var started = DateTime.UtcNow;
            while (stops ? !budget.Stopped : DateTime.UtcNow - started < TimeSpan.FromSeconds(2))
            {
                Thread.Sleep(10);
            }

            return [new ExtractedPage(1, null, "read before the limit")];
        }
    }
}
~~~~

Create `tests/Vitals.Search.Tests/Extraction/MemoryTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using Vitals.Core.Search;
using Vitals.Search.Extraction;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Extraction;

/// <summary>Files are read alone, so the memory one uses can be measured.</summary>
[CollectionDefinition(nameof(MemoryTests), DisableParallelization = true)]
public sealed class MemoryCollection;

/// <summary>A small hostile file must not make the server use a lot of memory (sub-project 4 spec 5).</summary>
[Collection(nameof(MemoryTests))]
public sealed class MemoryTests
{
    private const long Allowed = 16 * 1024 * 1024;

    [Fact]
    public async Task An_lzw_bomb_is_refused_before_it_is_unpacked()
    {
        var bomb = TestPdf.OneLzwPage(64 * 1024 * 1024);
        var extractor = new AttachmentTextExtractor(AttachmentTextExtractor.Defaults(), new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 });

        var (text, allocated) = await MeasureAsync(() => extractor.ExtractAsync("pdf", new MemoryStream(bomb)));

        Assert.Equal(ExtractionStatus.Failed, text.Status);
        Assert.True(allocated < Allowed, $"Reading a {bomb.Length / 1024} KB PDF allocated {allocated / (1024 * 1024)} MB.");
    }

    [Fact]
    public async Task One_enormous_text_node_in_a_word_file_is_never_held_whole()
    {
        var document = WordFileWithText(new string('a', 1024 * 1024), times: 32);

        var (text, allocated) = await MeasureAsync(() => new AttachmentTextExtractor().ExtractAsync("docx", new MemoryStream(document)));

        Assert.Equal(ExtractionStatus.Partial, text.Status);
        Assert.Equal(1024 * 1024, Assert.Single(text.Pages).Text.Length);
        Assert.True(allocated < Allowed, $"Reading a {document.Length / 1024} KB Word file allocated {allocated / (1024 * 1024)} MB.");
    }

    private static async Task<(ExtractedText Text, long Allocated)> MeasureAsync(Func<Task<ExtractedText>> extract)
    {
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var text = await extract();
        return (text, GC.GetTotalAllocatedBytes(precise: true) - before - text.Pages.Sum(p => p.Text.Length * 2L));
    }

    /// <summary>A Word file whose one paragraph is <paramref name="chunk"/> repeated <paramref name="times"/> times.</summary>
    private static byte[] WordFileWithText(string chunk, int times)
    {
        using var zipped = new MemoryStream();
        using (var zip = new ZipArchive(zipped, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string text)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.SmallestSize).Open(), Encoding.UTF8);
                writer.Write(text);
            }

            Add("[Content_Types].xml", """<?xml version="1.0"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>""");
            Add("_rels/.rels", """<?xml version="1.0"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="r1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>""");
            using var body = new StreamWriter(zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize).Open(), Encoding.UTF8);
            body.Write("""<?xml version="1.0"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>""");
            for (var i = 0; i < times; i++)
            {
                body.Write(chunk);
            }

            body.Write("</w:t></w:r></w:p></w:body></w:document>");
        }

        return zipped.ToArray();
    }
}
~~~~

Create `tests/Vitals.Search.Tests/Support/Samples.cs`:

~~~~csharp
namespace Vitals.Search.Tests.Support;

/// <summary>The small real files under Samples/, one of each type the extractors read (copied beside the tests).</summary>
internal static class Samples
{
    public static byte[] Read(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", name));
}
~~~~

Create `tests/Vitals.Search.Tests/Support/TestPdf.cs`:

~~~~csharp
using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Vitals.Search.Tests.Support;

/// <summary>
/// Writes a small PDF: a page of Helvetica text per entry, each page's content a Flate stream (as most PDFs have), or
/// a raw content stream given whole (for a stream that unpacks to more than the cap).
/// </summary>
internal static class TestPdf
{
    public static byte[] Pages(params string[][] pages) =>
        Build(pages.Select(lines => Compress("BT /F1 12 Tf 72 720 Td 16 TL\n" + string.Concat(lines.Select(l => $"({Escape(l)}) Tj T*\n")) + "ET")).ToArray());

    /// <summary>One page whose content is <paramref name="content"/>, Flate compressed.</summary>
    public static byte[] OnePage(string content) => Build(Compress(content));

    /// <summary>A page for each content given whole, Flate compressed.</summary>
    public static byte[] PagesOf(params string[] contents) => Build([.. contents.Select(Compress)]);

    /// <summary>One page whose content is <paramref name="length"/> spaces, LZW compressed (each code says more than the last).</summary>
    public static byte[] OneLzwPage(int length) => Build("/LZWDecode", Lzw((byte)' ', length));

    /// <summary>A PDF that needs the password "harbor" to be opened.</summary>
    public static byte[] Protected()
    {
        var document = new PdfSharp.Pdf.PdfDocument();
        document.AddPage();
        document.SecuritySettings.UserPassword = "harbor";
        document.SecuritySettings.OwnerPassword = "harbor-owner";
        using var stream = new MemoryStream();
        document.Save(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// LZW as PDFs use it (EarlyChange 1, most significant bit first) for a run of one byte: each code names one byte
    /// more than the one before, so a few kilobytes say many megabytes. The table starts again before it is full.
    /// </summary>
    private static byte[] Lzw(byte value, int length)
    {
        var bits = new List<bool>();
        var next = 258;
        var width = 9;
        void Emit(int code)
        {
            while (next >= (1 << width) && width < 12)
            {
                width++;
            }

            for (var i = width - 1; i >= 0; i--)
            {
                bits.Add(((code >> i) & 1) == 1);
            }
        }

        Emit(256);
        var codes = new Dictionary<int, int>();
        var run = 0;
        for (var i = 0; i < length; i++)
        {
            if (run == 0 || codes.ContainsKey(run + 1))
            {
                run++;
                continue;
            }

            Emit(run == 1 ? value : codes[run]);
            codes[run + 1] = next++;
            if (next >= 4094)
            {
                Emit(256);
                codes.Clear();
                next = 258;
                width = 9;
            }

            run = 1;
        }

        Emit(run == 1 ? value : codes[run]);
        next++;
        Emit(257);
        var bytes = new byte[(bits.Count + 7) / 8];
        for (var i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                bytes[i / 8] |= (byte)(0x80 >> (i % 8));
            }
        }

        return bytes;
    }

    private static byte[] Compress(string content)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(Encoding.Latin1.GetBytes(content));
        }

        return output.ToArray();
    }

    private static byte[] Build(params byte[][] contents) => Build("/FlateDecode", contents);

    private static byte[] Build(string filter, params byte[][] contents)
    {
        var objects = new SortedDictionary<int, byte[]>
        {
            [1] = Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            [3] = Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
        };
        var kids = new List<string>();
        var number = 4;
        foreach (var content in contents)
        {
            objects[number] = Encoding.ASCII.GetBytes($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {number + 1} 0 R >>");
            objects[number + 1] = [.. Encoding.ASCII.GetBytes($"<< /Length {content.Length} /Filter {filter} >>\nstream\n"), .. content, .. "\nendstream"u8];
            kids.Add($"{number} 0 R");
            number += 2;
        }

        objects[2] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(' ', kids)}] /Count {contents.Length} >>");
        using var pdf = new MemoryStream();
        pdf.Write("%PDF-1.7\n"u8);
        var offsets = new Dictionary<int, long>();
        foreach (var (key, body) in objects)
        {
            offsets[key] = pdf.Position;
            pdf.Write(Encoding.ASCII.GetBytes($"{key} 0 obj\n"));
            pdf.Write(body);
            pdf.Write("\nendobj\n"u8);
        }

        var xref = pdf.Position;
        var size = objects.Keys.Max() + 1;
        var table = new StringBuilder($"xref\n0 {size}\n0000000000 65535 f \n");
        for (var key = 1; key < size; key++)
        {
            table.Append(CultureInfo.InvariantCulture, $"{offsets[key]:D10} 00000 n \n");
        }

        table.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {size} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        pdf.Write(Encoding.ASCII.GetBytes(table.ToString()));
        return pdf.ToArray();
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
}
~~~~

Create `tests/Vitals.Search.Tests/Vitals.Search.Tests.csproj`:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <!-- Writes a PDF that needs a password (PDFsharp, MIT, already pinned for exports). -->
    <PackageReference Include="PDFsharp-MigraDoc" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Search\Vitals.Search.csproj" />
  </ItemGroup>
  <ItemGroup>
    <!-- Small real files of each type the extractors read (sub-project 4 spec 6). -->
    <None Update="Samples\*" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
~~~~

Write the sample files (small real files of each type: the Office files made with the Open XML SDK, the PDF with
Flate-compressed pages, the text files UTF-8, the notes with a byte order mark):

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-checklist.md <<'EOF'
IyBIYXJib3IgSFIgY2hlY2tsaXN0CgotIENvbmZpcm0gdGhlICoqZmFpbG92ZXIqKiB3aW5kb3cK
LSBOb3RpZnkgdGhlIHBheXJvbGwgdGVhbQo=
EOF
~~~~

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-failover.docx <<'EOF'
UEsDBBQAAAAIACN4R12PtKJFaAEAAC0DAAARAAAAd29yZC9kb2N1bWVudC54bWydkk1rGzEQhv/K
oHssO4dQFnsDpZRcQoN76Hkkze6q0WqUkdZr//siL26akoDJ5R0hoeedr+39cQxwIMme405tVmsF
FC07H/udmkp380Xdt9u5cWynkWKB4xhibuadGkpJjdbZDjRiXnGieBxDxzJiySuWXs8sLglbytnH
fgz6dr2+0yP6qCrSsDvVmKpIlTO9yQkt7VQSyiQHUu0DimGBhz106AMfSLZ6bkpbVc6aruJ8Rx+g
focyEDgsaDATFIb8EmyY8npzE2/BUMdCkLDYwcd+9cbs4oAG9PnQ/pgjSQPfMCL8GnzpPAX3boLF
hHNYCPaqnH8WSrB5B6cviCtBTzjVWoda2Ek4BKBjYinwm83H+BqWu7Ik/+pjBOamnFJ1wZ5U7cdH
AwmYy56iIyH3hD19FcLnSwP3HIJB+/y5oT7yYSkr+FwokkBl/TfUDWB0YAeqL/+04GWiid4O+G/5
y3rq19Vv/wBQSwMEFAAAAAAAI3hHXevtMLQqAQAAKgEAAAsAAABfcmVscy8ucmVsc++7vzw/eG1s
IHZlcnNpb249IjEuMCIgZW5jb2Rpbmc9InV0Zi04Ij8+PFJlbGF0aW9uc2hpcHMgeG1sbnM9Imh0
dHA6Ly9zY2hlbWFzLm9wZW54bWxmb3JtYXRzLm9yZy9wYWNrYWdlLzIwMDYvcmVsYXRpb25zaGlw
cyI+PFJlbGF0aW9uc2hpcCBUeXBlPSJodHRwOi8vc2NoZW1hcy5vcGVueG1sZm9ybWF0cy5vcmcv
b2ZmaWNlRG9jdW1lbnQvMjAwNi9yZWxhdGlvbnNoaXBzL29mZmljZURvY3VtZW50IiBUYXJnZXQ9
Ii93b3JkL2RvY3VtZW50LnhtbCIgSWQ9IlJjMDViMTNjNzczNjU0MTI0IiAvPjwvUmVsYXRpb25z
aGlwcz5QSwMEFAAAAAAAI3hHXd8bAldaAQAAWgEAABMAAABbQ29udGVudF9UeXBlc10ueG1s77u/
PD94bWwgdmVyc2lvbj0iMS4wIiBlbmNvZGluZz0idXRmLTgiPz48VHlwZXMgeG1sbnM9Imh0dHA6
Ly9zY2hlbWFzLm9wZW54bWxmb3JtYXRzLm9yZy9wYWNrYWdlLzIwMDYvY29udGVudC10eXBlcyI+
PERlZmF1bHQgRXh0ZW5zaW9uPSJ4bWwiIENvbnRlbnRUeXBlPSJhcHBsaWNhdGlvbi92bmQub3Bl
bnhtbGZvcm1hdHMtb2ZmaWNlZG9jdW1lbnQud29yZHByb2Nlc3NpbmdtbC5kb2N1bWVudC5tYWlu
K3htbCIgLz48RGVmYXVsdCBFeHRlbnNpb249InJlbHMiIENvbnRlbnRUeXBlPSJhcHBsaWNhdGlv
bi92bmQub3BlbnhtbGZvcm1hdHMtcGFja2FnZS5yZWxhdGlvbnNoaXBzK3htbCIgLz48L1R5cGVz
PlBLAQIUAxQAAAAIACN4R12PtKJFaAEAAC0DAAARAAAAAAAAAAAAAACkgQAAAAB3b3JkL2RvY3Vt
ZW50LnhtbFBLAQIUAxQAAAAAACN4R13r7TC0KgEAACoBAAALAAAAAAAAAAAAAACkgZcBAABfcmVs
cy8ucmVsc1BLAQIUAxQAAAAAACN4R13fGwJXWgEAAFoBAAATAAAAAAAAAAAAAACkgeoCAABbQ29u
dGVudF9UeXBlc10ueG1sUEsFBgAAAAADAAMAuQAAAHUEAAAAAA==
EOF
~~~~

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-hosts.csv <<'EOF'
aG9zdCxpcCxyb2xlCmhyYXBwMDEucml2ZXJ0b24uZXhhbXBsZSwxMC4yMC4zMC40MSxhcHBsaWNh
dGlvbgpocmRiMDEucml2ZXJ0b24uZXhhbXBsZSwxMC4yMC4zMC40MixkYXRhYmFzZQo=
EOF
~~~~

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-notes.txt <<'EOF'
77u/SGFyYm9yIEhSIG5vdGVzClRoZSBuaWdodGx5IHBheXJvbGwgZXhwb3J0IHJ1bnMgYXQgMDI6
MDAgYW5kIHJldHJpZXMgdHdpY2UuCkNhZsOpIHJvdGE6IERhbmEgV2hpdGZpZWxkCg==
EOF
~~~~

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-overview.pptx <<'EOF'
UEsDBBQAAAAIACN4R10di1sqFwEAAJ0CAAAUAAAAcHB0L3ByZXNlbnRhdGlvbi54bWy1kstuwjAQ
RX/F8r7YCY5JIgKbbpDaTekPGHsMlvySbarQr68IFEGlSt10N487c49Gs1yPzqIPSNkEP+BqRjEC
L4Myfj/gY9FPLV6vlrGPCTL4IooJHo3O+tzHAR9KiT0hWR7AiTwLEfzorA7JiZJnIe3J/ZyzpKaU
EyeMx+el2apXkQukjXrJ5UcFGTXgumIL1s45azFK/bmSNqrCV4L0F4KgtZHwHOTRgS8XggR2IsoH
EzNGZLUkv9A8xhemhn/DvO04b0XX8R1nDaOV/gey+GC9uFnLumlqxRSAbti86f7tKPcn2H4iOQ64
qxijlGIkTwPmbdNOyQTrQ4F8ld06Z9ltZpIp0OJoyzuMZVtOFq529++y+gJQSwMEFAAAAAgAI3hH
XV47TLBQAQAAvgIAACEAAABwcHQvc2xpZGVNYXN0ZXJzL3NsaWRlTWFzdGVyMS54bWyNkt1uAiEQ
hV+FzH1F1tXajehNk9ZEGxP7Ariwu0T+Ami3b9/sD5p65RXDN5PD4cBq02qFrsIHaQ0FMpkCEqa0
XJqawiVWL0vYrFeuCIrvWYjCo1YrEwpHoYnRFRiHshGahYl1wrRaVdZrFsPE+ho7L4IwkUVpjVY4
m04XWDNpoFMsj4r3yu7bC9FV5vrh3dEdfN/+uh48kpwCAWSYFhQA4bEzzg170w3i9Qo/KNSpZEVb
eT0aZ88Y5579SFP/8zwecVPFd+v4fptS+T1z6FQTCioSQLElFPiZADrVWceyjmUdywCxshQmEgpj
kUiWyG1mlsgskTyRPJF5IvNEFoksADVKmjOFfgFUWfU5gFSN8QbFd+zXXuKW70J8IP2DZCR/zZez
Rf4GyBcd8VtOYAzYPxOwrSpZindbXrQwcUjZC9X/lNBIF1Lcj24GNHzF9R9QSwMEFAAAAAgAI3hH
XSttx1zgAAAAzQEAACEAAABwcHQvc2xpZGVMYXlvdXRzL3NsaWRlTGF5b3V0MS54bWytkcFOwzAM
hl8lyp2m4zChqukOO3CBMWm8gNW4WaTEiZyslLdHLR0DThy42f6t//8st7speDEiZxdJy01VS4HU
R+PIankpw92D3HVtarI3T/AeL0VMwVNukpbnUlKjVO7PGCBXMSFNwQ+RA5RcRbYqMWakAsVFCl7d
1/VWBXAkZ8f+5M3inF4Zca5ofOR0Skde5MN4ZOGMlhspCAJqKYValXXvs6d5UXWt+uVgryU008Bh
BYe/gBuGN0f2B/Ma8eWqbujqdk3v+RnSy7jEBsgFeb+MkiP7TwjfMmaI62e6D1BLAwQUAAAACAAj
eEdd2kyiH/8BAACkBwAAIQAAAHBwdC9zbGlkZU1hc3RlcnMvdGhlbWUvdGhlbWUxLnhtbNWVzW7q
MBCFXyXy/mKHJjQgQlVSoi4q3UX7AsZxwGVsI9st8PYVBvILq7ZXutlgT853ZiaehOnDXkLwyY0V
WqUoHBAUcMV0IdQqRR+u/JOgh9mUTtyaSx4oKnmK/palYDx4O4ZQsJeg7ISmaO3cdoKxZWsuqR3o
LVd7CaU2kjo70GaFC0N3Qq0k4CEhIyypUKgyXwCXXDl7DDAwr6yX0WuLTXj8sQebgQk+KaRoJ1Sh
d29871AA1LoMTIqIv1CAZ1NcUeBuwA0w99cFPBPFZuhBs1pWZJhH4/unOoNXgOsLF4tFtghrR6+g
jHF1LqcpjvIknFeuDdVp2XfPSEyiDtDIcNcDxvP5PB63Aa86LaMekJBR9DhsA151Wsb9HuaPWTZq
A151Wo56QH4/HkUdwKvWINSmJz+ebH1ElabU8HxVnxBCkmoWahluTNrJQLlbcyfpuza5Vs6fMnVC
Be6w5SVlPEUZBbE0wmegE04bt84xZrsx3PGUQv18gtoTN9vzzcqbvZYC4NUdgL9YX43VIIpcAPiN
h6pnu11nYC752sJ/RuF+yaDau2CXonE8jNE3coCqvYZxRMhPmd0l4ffNcLdpXpacuRuRevti3dnz
6u3fUONrxS1X+f83dstO0cdJvLxXftf7a9PLd87cEy/pBzh7fp/3ztDs8iWqH5qHZ19QSwMEFAAA
AAgAI3hHXScEM7ZiAQAA7QQAABUAAABwcHQvc2xpZGVzL3NsaWRlMS54bWztk9tqwkAQhl9l2fu6
HqCUkESw0HpTG6ovsGbXuHRPzI4xefuy0dTaIhXqZW9mDzP88zE/k04bo0ktIShnMzoaDCmRtnRC
2SqjO9zcPdBpnvokaEEao21IfEa3iD5hLJRbaXgYOC9tY/TGgeEYBg4q5kEGaZGjctZoNh4O75nh
ytKoVS616DT9CqSMN1s/g1/6Arr0oi6AKJHRESWWG5lRStgxc6w7vG0sZHnKvilU/ZUnzQbMEZxf
Ay6A75WtzpiPLT5VI/mh/U/kcY+8kg2S8Qn8AvVJsU9jM3OijexrJ9oCbkHPEx1wia2Wt1Hzf5WJ
Ip0/mM85rB2Q+RvhUG4VyhJ3IFMWczFCF303r342rLfgshGTMyMm/0ZUvxlR8Bac1kQ23gGSjXb7
QNCRhQPc7pUVZMbtO3G1BLJ8WhVXWdQdhzVnp80vNbxw/1p3nQ0PKOGx+/LKVjda1y89IoQW+QdQ
SwMEFAAAAAgAI3hHXZt1mMxWAQAA3wQAABUAAABwcHQvc2xpZGVzL3NsaWRlMi54bWztk8tOwzAQ
RX/F8p66DwmhKGklWMAGqEh/wMTTxMIv2dOQ/D2ym1AKqqhEl2zGHo915+iOJl91WpEWfJDWFHQ2
mVICprJCmrqgO9xe3dDVMndZUIJ0WpmQuYI2iC5jLFQNaB4m1oHptNparzmGifU1cx4CGOQordGK
zafTa6a5NDRqVaUSSdNtPEC8mfbeu9KtfSo/tWtPpCjojBLDNRSUEjZUhn/73MSPbJmzbwr1eOVZ
t/V6AOfngAvP36Wpj5iHFp+qkXzf/ifyfETeQIdkfgA/QX1QHMvY3VrRR/ZXK/q1vwQ9z1TAEnsF
l1Fzf5WJImk+uCx3zlmPOYtJjD5FlwwazWCj56edXxw5v/h3vv7N+U0DJIBvZQVEQHgjECquOEIg
aAk2QB5eSOgDgg4EgeuzZpSO/WKzw65Xyj9y99ym1poHBH+Xnpw09YUW9EuPCKHE8gNQSwMEFAAA
AAAAI3hHXfuxy7ctAQAALQEAAAsAAABfcmVscy8ucmVsc++7vzw/eG1sIHZlcnNpb249IjEuMCIg
ZW5jb2Rpbmc9InV0Zi04Ij8+PFJlbGF0aW9uc2hpcHMgeG1sbnM9Imh0dHA6Ly9zY2hlbWFzLm9w
ZW54bWxmb3JtYXRzLm9yZy9wYWNrYWdlLzIwMDYvcmVsYXRpb25zaGlwcyI+PFJlbGF0aW9uc2hp
cCBUeXBlPSJodHRwOi8vc2NoZW1hcy5vcGVueG1sZm9ybWF0cy5vcmcvb2ZmaWNlRG9jdW1lbnQv
MjAwNi9yZWxhdGlvbnNoaXBzL29mZmljZURvY3VtZW50IiBUYXJnZXQ9Ii9wcHQvcHJlc2VudGF0
aW9uLnhtbCIgSWQ9IlIyN2M5MTc1NzAwMWI0Nzg3IiAvPjwvUmVsYXRpb25zaGlwcz5QSwMEFAAA
AAgAI3hHXdm/HmrhAAAAWgIAAB8AAABwcHQvX3JlbHMvcHJlc2VudGF0aW9uLnhtbC5yZWxzxdI/
asMwFMfxq4i317Jdy8QlSpYuGbKEXECRnmwR/UNSgnu2Dj1Sr1AoHWzI0KV0/j2+fIb3+f6x3c/O
kjumbILn0FQ1EPQyKONHDreinzaw321PaEUxwefJxExmZ33mMJUSXyjNckInchUi+tlZHZITJVch
jTQKeRUj0raue5qWDVg3yfkt4m+KQWsj8TXIm0NfHoRptkbhUeSCCchZpBELBxpjWS6rs6aanQVy
UBzSQTVA6N/i4AHrZ1pQTpe+34hh6C99x7q60f/pahcu2TLWqk4hatY9s+HbRVcfsvsCUEsDBBQA
AAAIACN4R1384WCIywAAAMEBAAAsAAAAcHB0L3NsaWRlTWFzdGVycy9fcmVscy9zbGlkZU1hc3Rl
cjEueG1sLnJlbHO1kTFqAzEQRa8ips/OrgsTgmU3bgxJE3wBoZ3dFZE0QjNr1mdLkSPlCoEkhRdc
pEnzm/95PPif7x+7w5KiuVCVwNlC17RgKHvuQx4tzDo8PMJhv3ul6DRwlikUMUuKWSxMquUJUfxE
yUnDhfKS4sA1OZWG64jF+Tc3Em7adov1lgFrpjlfC/2FyMMQPB3Zz4my3gGjxNDTs7vyrGDOro6k
FrAUvW1Ws65ZUgRz6i3UU9+BwX+T04kS3dN6caJUfwc/udbafGvh6oj9F1BLAwQUAAAACAAjeEdd
wQNqJL4AAAA3AQAAIAAAAHBwdC9zbGlkZXMvX3JlbHMvc2xpZGUxLnhtbC5yZWxzjc9BasMwEIXh
q4jZ1+OEJqTFcjbdFLoKuYAijW1RSSOkcXHOlkWOlCt0G0MXXb+fD97jdu+OSwzqh0r1nDRsmhYU
JcvOp1HDLMPLAY59d6JgxHOqk89VLTGkqmESye+I1U4UTW04U1piGLhEI7XhMmI29tuMhNu23WN5
NmBtqvM1039EHgZv6YPtHCnJHzDW4B19mSvPAupsykiiAXOW52WVbZolBlCfTsOJ6OLay8GZt93u
lewWFPYdru73v1BLAwQUAAAACAAjeEddefb1QsAAAAA3AQAAIAAAAHBwdC9zbGlkZXMvX3JlbHMv
c2xpZGUyLnhtbC5yZWxzjc9BTsMwEIXhq1izJ5O2FAKK0w0bpK6qXsC1x4mF7bFsB6Vn66JH4gps
G4kF6/frk97P7d4fluDFN+XiOErYNC0IipqNi6OEudqnDg5DfyKvquNYJpeKWIKPRcJUa3pHLHqi
oErDieISvOUcVC0N5xGT0l9qJNy27QvmRwPWpjhfE/1HZGudpg/Wc6BY/4CxeGfoqK48VxBnlUeq
EjCl+rissk2zBA/i00g4mctbR2a7f73Y7rnb7UDg0OPq/vALUEsDBBQAAAAIACN4R12Q0JBsGAEA
AAwEAAATAAAAW0NvbnRlbnRfVHlwZXNdLnhtbLWTTWrDMBCFr2K0LZGSLEoptrNou+vfohcQ8tgW
kUZCMzbO2brokXqFErsUt3QR02Yj8eDxvjcD8/76lu8G77IeEtmAhdjItcgATagsNoXouF5diV2Z
vxwiUDZ4h1SIljleK0WmBa9Jhgg4eFeH5DWTDKlRUZu9bkBt1+tLZQIyIK/4mCHK/BZq3TnO7gYG
nLCDdyK7mXxHVCF0jM4azTag6rH6AVmFurYGqmA6D8gyJiBAHu3efZPSa4sXI0D9yk7gaBn8czqZ
wI0eam2kL8RTDynZCrJnnfhReyiEipEVOVvBgyaGRHOxkf88/Sz7tFL3+hA6prk4T6kpe9mmuAUP
0/v3UmPMaXyavvMsYlGF7XkrqPG2yw9QSwECFAMUAAAACAAjeEddHYtbKhcBAACdAgAAFAAAAAAA
AAAAAAAApIEAAAAAcHB0L3ByZXNlbnRhdGlvbi54bWxQSwECFAMUAAAACAAjeEddXjtMsFABAAC+
AgAAIQAAAAAAAAAAAAAApIFJAQAAcHB0L3NsaWRlTWFzdGVycy9zbGlkZU1hc3RlcjEueG1sUEsB
AhQDFAAAAAgAI3hHXSttx1zgAAAAzQEAACEAAAAAAAAAAAAAAKSB2AIAAHBwdC9zbGlkZUxheW91
dHMvc2xpZGVMYXlvdXQxLnhtbFBLAQIUAxQAAAAIACN4R13aTKIf/wEAAKQHAAAhAAAAAAAAAAAA
AACkgfcDAABwcHQvc2xpZGVNYXN0ZXJzL3RoZW1lL3RoZW1lMS54bWxQSwECFAMUAAAACAAjeEdd
JwQztmIBAADtBAAAFQAAAAAAAAAAAAAApIE1BgAAcHB0L3NsaWRlcy9zbGlkZTEueG1sUEsBAhQD
FAAAAAgAI3hHXZt1mMxWAQAA3wQAABUAAAAAAAAAAAAAAKSBygcAAHBwdC9zbGlkZXMvc2xpZGUy
LnhtbFBLAQIUAxQAAAAAACN4R137scu3LQEAAC0BAAALAAAAAAAAAAAAAACkgVMJAABfcmVscy8u
cmVsc1BLAQIUAxQAAAAIACN4R13Zvx5q4QAAAFoCAAAfAAAAAAAAAAAAAACkgakKAABwcHQvX3Jl
bHMvcHJlc2VudGF0aW9uLnhtbC5yZWxzUEsBAhQDFAAAAAgAI3hHXfzhYIjLAAAAwQEAACwAAAAA
AAAAAAAAAKSBxwsAAHBwdC9zbGlkZU1hc3RlcnMvX3JlbHMvc2xpZGVNYXN0ZXIxLnhtbC5yZWxz
UEsBAhQDFAAAAAgAI3hHXcEDaiS+AAAANwEAACAAAAAAAAAAAAAAAKSB3AwAAHBwdC9zbGlkZXMv
X3JlbHMvc2xpZGUxLnhtbC5yZWxzUEsBAhQDFAAAAAgAI3hHXXn29ULAAAAANwEAACAAAAAAAAAA
AAAAAKSB2A0AAHBwdC9zbGlkZXMvX3JlbHMvc2xpZGUyLnhtbC5yZWxzUEsBAhQDFAAAAAgAI3hH
XZDQkGwYAQAADAQAABMAAAAAAAAAAAAAAKSB1g4AAFtDb250ZW50X1R5cGVzXS54bWxQSwUGAAAA
AAwADAByAwAAHxAAAAAA
EOF
~~~~

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-runbook.pdf <<'EOF'
JVBERi0xLjcKJeLjz9MKMSAwIG9iago8PCAvVHlwZSAvQ2F0YWxvZyAvUGFnZXMgMiAwIFIgPj4K
ZW5kb2JqCjIgMCBvYmoKPDwgL1R5cGUgL1BhZ2VzIC9LaWRzIFs0IDAgUiA2IDAgUl0gL0NvdW50
IDIgPj4KZW5kb2JqCjMgMCBvYmoKPDwgL1R5cGUgL0ZvbnQgL1N1YnR5cGUgL1R5cGUxIC9CYXNl
Rm9udCAvSGVsdmV0aWNhIC9FbmNvZGluZyAvV2luQW5zaUVuY29kaW5nID4+CmVuZG9iago0IDAg
b2JqCjw8IC9UeXBlIC9QYWdlIC9QYXJlbnQgMiAwIFIgL01lZGlhQm94IFswIDAgNjEyIDc5Ml0g
L1Jlc291cmNlcyA8PCAvRm9udCA8PCAvRjEgMyAwIFIgPj4gPj4gL0NvbnRlbnRzIDUgMCBSID4+
CmVuZG9iago1IDAgb2JqCjw8IC9MZW5ndGggMTQzIC9GaWx0ZXIgL0ZsYXRlRGVjb2RlID4+CnN0
cmVhbQp42j2MsQ6CQBAFe77ilWiBHIX2JhIKC4P7A4cuAYXby96B+PcSE02mmkzmSNiVBqYAtTgU
KznoDrMHnZO0stqIoqqhk2tEnhvQA7RN0ppDtBoRO4a3b5VhAC9eVhVY5/7GEIdOrfe5ybSfWaO4
jBc7+oH/m1fH7vu4lnRBVOtCy4rYjxwgU8x+5Yk+Om417gplbmRzdHJlYW0KZW5kb2JqCjYgMCBv
YmoKPDwgL1R5cGUgL1BhZ2UgL1BhcmVudCAyIDAgUiAvTWVkaWFCb3ggWzAgMCA2MTIgNzkyXSAv
UmVzb3VyY2VzIDw8IC9Gb250IDw8IC9GMSAzIDAgUiA+PiA+PiAvQ29udGVudHMgNyAwIFIgPj4K
ZW5kb2JqCjcgMCBvYmoKPDwgL0xlbmd0aCAxMTggL0ZpbHRlciAvRmxhdGVEZWNvZGUgPj4Kc3Ry
ZWFtCnjaNcyxDoIwFEbhnaf4RzBRaWN1h8BEnO4L3Ng2VpuWtNfw+rKQnOkbzkC4zgpKgzweeq8H
Wag7aGnaqb44soScOtAHdGrakWPEMxd5byFZDJy+qL913QU5wRhz7tVNg724AtkyPIfoLIqTEly9
HKeJ/n5mJM4KZW5kc3RyZWFtCmVuZG9iagp4cmVmCjAgOAowMDAwMDAwMDAwIDY1NTM1IGYgCjAw
MDAwMDAwMTUgMDAwMDAgbiAKMDAwMDAwMDA2NCAwMDAwMCBuIAowMDAwMDAwMTI3IDAwMDAwIG4g
CjAwMDAwMDAyMjQgMDAwMDAgbiAKMDAwMDAwMDM1MCAwMDAwMCBuIAowMDAwMDAwNTY1IDAwMDAw
IG4gCjAwMDAwMDA2OTEgMDAwMDAgbiAKdHJhaWxlcgo8PCAvU2l6ZSA4IC9Sb290IDEgMCBSID4+
CnN0YXJ0eHJlZgo4ODEKJSVFT0YK
EOF
~~~~

~~~~bash
mkdir -p tests/Vitals.Search.Tests/Samples
base64 --decode > tests/Vitals.Search.Tests/Samples/harbor-servers.xlsx <<'EOF'
UEsDBBQAAAAIACN4R130HInP3AAAALMBAAAPAAAAeGwvd29ya2Jvb2sueG1stdFNTsMwEAXgq1iz
J3bSpLRR3S5gwxZO4J9xY9X2RLYLOT5qQS1ixYbd6C2ePr3ZHZYY2Dvm4ilJaBsBDJMh69NRwrm6
hw0c9rtl/KB80kQntsSQyrhImGqdR86LmTCq0tCMaYnBUY6qlobykZc5o7JlQqwx8E6INY/KJ7j0
XdNyu1hSESW8Yb5YgF3DFyuhBZZHbyW8qkdth06LldGb3m3X8E3Jf6GQc97gM5lzxFS/LBmDqp5S
mfxcgPHfmCdKVZn6U9PdNK3YolGds71W/TDof9Dw+0r8/oD9J1BLAwQUAAAACAAjeEddd5EN2c0A
AADwAQAAFAAAAHhsL3NoYXJlZFN0cmluZ3MueG1snZFBS8QwEIX/SsndJO2KSGm7CC7oRcR/MNvO
bgNJJmTGJT9fonjwkIuXN8N8j/cOMx1L8N0NMzuKs+q1VR3GlTYXr7P6lMvdozouUxmZpSvBRx7L
rHaRNBrD644BWFPCWIK/UA4grClfDaeMsPGOKMGbwdoHE8BF9R3lqsryQiyTqVvVn+sve31vkQ/y
2GJ7hpRsr7O7YRaKGguE1Pb3Vg9WH6y+71uWp5S8W0EcxXbrdv5X6dCyPIPAGbgZ8QahyU5FMNZv
/jXUwbJ8AVBLAwQUAAAACAAjeEddK9Q8Ec4AAAAjAgAAGAAAAHhsL3dvcmtzaGVldHMvc2hlZXQx
LnhtbH2R24rDIBCGX0XmfjM5bLslxJTu9kUktU1o1KA28fEXvSgZkN54GL9//GC6c1AzW6V1k9Ec
qqIEJvVgbpN+cHj5+9cJzn0X2s3Ypxul9CyoWbs2cBi9X1pEN4xSCVeYReqg5ruxSnhXGPtAt1gp
bimmZqzL8ohKTBpiw1S9Ci/ixZqNWQ5Vehni8VIB8xxcqqx92WHc4jq8mV/KVDnmjzI1YTD9vBOo
dwI1CTZZAcp8ZwUoc/gs0OwEGhI8ZgUo85MVoMwpK4BkILibd/8PUEsDBBQAAAAIACN4R12+Qwed
0wAAAHoBAAAYAAAAeGwvd29ya3NoZWV0cy9zaGVldDIueG1sbZDBbsMgDIZfBfm+EKKq26JAtapv
sMPOKCENKpgIvJTHn2DSlEi7GNv/78/CwyV7xzYTkw0oQTQtMINjmCzeJXzT/PIGFzXk/hniIy3G
EMveYeqzhIVo7TlP42K8Tk1YDWbv5hC9ptSEeOdpjUZPdcw73rXtmXttEQqwdm+adClieLIoQVRl
LOmHAEYSUu1s6n3g5Slx/PNcjx7RHky8Ynf0bkfv6qRFZ9F8UqyKTSWSumnU7GuxNFvjpsKhSiv6
cf8vcVOn06v4dzc//JPvzqh+AFBLAwQUAAAAAAAjeEdd8W2IPygBAAAoAQAACwAAAF9yZWxzLy5y
ZWxz77u/PD94bWwgdmVyc2lvbj0iMS4wIiBlbmNvZGluZz0idXRmLTgiPz48UmVsYXRpb25zaGlw
cyB4bWxucz0iaHR0cDovL3NjaGVtYXMub3BlbnhtbGZvcm1hdHMub3JnL3BhY2thZ2UvMjAwNi9y
ZWxhdGlvbnNoaXBzIj48UmVsYXRpb25zaGlwIFR5cGU9Imh0dHA6Ly9zY2hlbWFzLm9wZW54bWxm
b3JtYXRzLm9yZy9vZmZpY2VEb2N1bWVudC8yMDA2L3JlbGF0aW9uc2hpcHMvb2ZmaWNlRG9jdW1l
bnQiIFRhcmdldD0iL3hsL3dvcmtib29rLnhtbCIgSWQ9IlI0NzczZGNiNTBkYWU0ZTJlIiAvPjwv
UmVsYXRpb25zaGlwcz5QSwMEFAAAAAgAI3hHXZVwfj7zAAAAagIAABoAAAB4bC9fcmVscy93b3Jr
Ym9vay54bWwucmVsc82STU7DMBCFr2LNnjgJTtOgpt2wYVt6AcceO1b9E9kuhLOx4EhcAVWVUCKx
YIPEdp706XtP8/n+sTvMzpIXjMkE30NVlEDQiyCN1z1csrrbwmG/O6Ll2QSfRjMlMjvrUw9jztMD
pUmM6HgqwoR+dlaF6HhORYiaTlycuUZal+WGxiUD1kxyepvwN8SglBH4GMTFoc8/gGkaeUT5nKPx
OgE58agx90Bnu46K2VkgT7KHYyNY10qp2q6tGFYDEPpneq8hntOImNdq3+drAcRcLfR4O8imHsp7
MWyZ6jb/QK9e6FVlh4LXSrKBs6a5rUdXH7P/AlBLAwQUAAAACAAjeEddguQnBwUBAADvAgAAEwAA
AFtDb250ZW50X1R5cGVzXS54bWy1kkFKBDEQRa/SZCud9MxCRLpnFupWBb1ASKq7wySVkKpu49lc
eCSvINMjg4ggA+Pqb3799z/Ux9t7uy3BVzNkchE7sZKNqABNtA6HTkzc11diu2mfXxNQVYJH6sTI
nK6VIjNC0CRjAizB9zEHzSRjHlTSZqcHUOumuVQmIgNyzfsMsWlvodeT5+quMOABW4IX1c3Bt0d1
QqfkndHsIqoZ7Q9IHfveGbDRTAGQJaUM2tIIwMHLRWXQDi+WYPUrM4On06Bfq2QGv3hodImOiIcZ
cnYWqked+V4H6IQqXtGoM9gnzg4Hkuce+i37ryIvMe+WQ1KLrM5c5ph/apH1vxdRy/tuPgFQSwEC
FAMUAAAACAAjeEdd9ByJz9wAAACzAQAADwAAAAAAAAAAAAAApIEAAAAAeGwvd29ya2Jvb2sueG1s
UEsBAhQDFAAAAAgAI3hHXXeRDdnNAAAA8AEAABQAAAAAAAAAAAAAAKSBCQEAAHhsL3NoYXJlZFN0
cmluZ3MueG1sUEsBAhQDFAAAAAgAI3hHXSvUPBHOAAAAIwIAABgAAAAAAAAAAAAAAKSBCAIAAHhs
L3dvcmtzaGVldHMvc2hlZXQxLnhtbFBLAQIUAxQAAAAIACN4R12+Qwed0wAAAHoBAAAYAAAAAAAA
AAAAAACkgQwDAAB4bC93b3Jrc2hlZXRzL3NoZWV0Mi54bWxQSwECFAMUAAAAAAAjeEdd8W2IPygB
AAAoAQAACwAAAAAAAAAAAAAApIEVBAAAX3JlbHMvLnJlbHNQSwECFAMUAAAACAAjeEddlXB+PvMA
AABqAgAAGgAAAAAAAAAAAAAApIFmBQAAeGwvX3JlbHMvd29ya2Jvb2sueG1sLnJlbHNQSwECFAMU
AAAACAAjeEddguQnBwUBAADvAgAAEwAAAAAAAAAAAAAApIGRBgAAW0NvbnRlbnRfVHlwZXNdLnht
bFBLBQYAAAAABwAHAM0BAADHBwAAAAA=
EOF
~~~~

Run:

~~~~bash
shasum -a 256 tests/Vitals.Search.Tests/Samples/*
~~~~

Expected:

~~~~text
92ccd026eec04e4c03f1a4e9518b52006e07dbbdb518969a21d03cd49320d86a  tests/Vitals.Search.Tests/Samples/harbor-checklist.md
86a8baceaa41446feedb09207d3c92c2b4cb0a20e37245213574bbecf23391be  tests/Vitals.Search.Tests/Samples/harbor-failover.docx
5b675fb46723c7a6de92a946442c5c5e5deafb7923907ecabd1b1ec57107f408  tests/Vitals.Search.Tests/Samples/harbor-hosts.csv
7962b592811b9b565282d71a02e9df26f8784b3d1238c640fdf8dc29594722ef  tests/Vitals.Search.Tests/Samples/harbor-notes.txt
c64a1d9694af957ba7a17517a3b8b51b36aaa0da1a0a4e5fb00d23fb38180764  tests/Vitals.Search.Tests/Samples/harbor-overview.pptx
3f6caacc4914f2e2330bacf01a81e3b8d166d01d4e30c840be586ec6041ab61f  tests/Vitals.Search.Tests/Samples/harbor-runbook.pdf
8802418fc3a8ce99446f89423b16e7335009c818ca8b7dc17240c9b7ead15df5  tests/Vitals.Search.Tests/Samples/harbor-servers.xlsx
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Extraction' does not exist in the namespace 'Vitals.Search' (are you missing an assembly reference?) 
error CS0234: The type or namespace name 'Search' does not exist in the namespace 'Vitals.Core' (are you missing an assembly reference?) 
error CS0246: The type or namespace name 'AttachmentTextExtractor' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ExtractedPage' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The contract and the extractors**

Create `src/Vitals.Core/Search/ExtractedText.cs`:

~~~~csharp
namespace Vitals.Core.Search;

/// <summary>How reading an attachment's text went (sub-project 4 spec 4a, "Attachment text").</summary>
public enum ExtractionStatus
{
    /// <summary>Every page's text was read.</summary>
    Extracted,

    /// <summary>Some text was read, then a cap stopped it (1 MB of text, or the time limit); the reason says which.</summary>
    Partial,

    /// <summary>The file couldn't be read (damaged, protected, or too large once unpacked); it is searchable by name only.</summary>
    Failed,

    /// <summary>VITALS doesn't read text from this type of file (images, archives, drawings); it is searchable by name only.</summary>
    NotRead,

    /// <summary>VITALS was too busy reading other files; the file is read when VITALS next starts (the one-off pass).</summary>
    Busy,
}

/// <summary>
/// One page of a PDF or Word document, one sheet of a workbook or one slide of a presentation (numbered from 1, a sheet
/// with its name). A text, CSV or Markdown file is one page.
/// </summary>
public sealed record ExtractedPage(int Number, string? Name, string Text);

/// <summary>An attachment's text, page by page, and how reading it went.</summary>
public sealed record ExtractedText(ExtractionStatus Status, string? Reason, IReadOnlyList<ExtractedPage> Pages)
{
    public static ExtractedText NotRead(string reason) => new(ExtractionStatus.NotRead, reason, []);

    public static ExtractedText Failed(string reason) => new(ExtractionStatus.Failed, reason, []);

    public static ExtractedText Busy(string reason) => new(ExtractionStatus.Busy, reason, []);
}

/// <summary>
/// Reads the text of an attachment for search (spec 4a): PDF, Word, Excel, PowerPoint, text, CSV and Markdown files.
/// Never throws for a file it can't read: the result says why instead.
/// </summary>
public interface IAttachmentTextExtractor
{
    /// <summary>Reads <paramref name="content"/>, a file with the extension <paramref name="extension"/> (lower case, no dot).</summary>
    Task<ExtractedText> ExtractAsync(string extension, Stream content, CancellationToken cancellationToken = default);
}
~~~~

Create `src/Vitals.Search/Extraction/AttachmentTextExtractor.cs`:

~~~~csharp
using System.Globalization;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Reads an attachment's text for search (sub-project 4 spec 4a) with the extractor for its type, within the caps:
/// at most 1 MB of text (the rest is left out and the file is Partial), the time limit (what was read by then is kept;
/// a reader that hasn't stopped soon after is abandoned and the file Failed), files of at most
/// <see cref="ExtractionLimits.MaxFileBytes"/>, and what a file may unpack to (the pages read before are kept). At most
/// <see cref="ExtractionLimits.MaxConcurrent"/> files are read at once, a reader keeping its turn until it has really
/// stopped (even one abandoned at the time limit); a file that can't get a turn in time is Busy, and read when VITALS
/// next starts. Images, archives, drawings and older Office files aren't read (NotRead). Any other problem makes the file
/// Failed, with a reason a person can read; the file is then searchable by its name only.
/// </summary>
public sealed class AttachmentTextExtractor : IAttachmentTextExtractor
{
    public const string BusyReason = "VITALS was busy reading other files; its text is read when VITALS next starts.";

    private static readonly string[] Images = ["png", "jpg", "jpeg", "gif", "webp", "bmp", "tif", "tiff"];

    private readonly Dictionary<string, ITextExtractor> _extractors;
    private readonly ExtractionLimits _limits;
    private readonly SemaphoreSlim _turns;

    public AttachmentTextExtractor()
        : this(Defaults(), ExtractionLimits.Default)
    {
    }

    public AttachmentTextExtractor(IEnumerable<ITextExtractor> extractors, ExtractionLimits limits)
    {
        _extractors = extractors.SelectMany(e => e.Extensions.Select(x => (Extension: x, Extractor: e))).ToDictionary(p => p.Extension, p => p.Extractor, StringComparer.Ordinal);
        _limits = limits;
        _turns = new SemaphoreSlim(limits.MaxConcurrent, limits.MaxConcurrent);
    }

    /// <summary>The extractors VITALS uses: PDF, Word, Excel, PowerPoint, and text, CSV, Markdown and log files.</summary>
    public static IReadOnlyList<ITextExtractor> Defaults() =>
        [new PdfTextExtractor(), new WordTextExtractor(), new ExcelTextExtractor(), new PowerPointTextExtractor(), new PlainTextExtractor()];

    public async Task<ExtractedText> ExtractAsync(string extension, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!_extractors.TryGetValue(extension, out var extractor))
        {
            return ExtractedText.NotRead(NotReadReason(extension));
        }

        if (await ReadAllAsync(content, cancellationToken) is not { } bytes)
        {
            return ExtractedText.NotRead(TooLargeReason());
        }

        if (!await _turns.WaitAsync(_limits.TimeLimit + _limits.Grace, cancellationToken))
        {
            return ExtractedText.Busy(BusyReason);
        }

        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_limits.TimeLimit);
        var budget = new TextBudget(_limits, deadline.Token);
        var work = Task.Run(() => extractor.Extract(bytes, budget), CancellationToken.None);

        // The turn is given back when the reader has really stopped, even after it was abandoned.
        _ = work.ContinueWith(
            t =>
            {
                _ = t.Exception;
                deadline.Dispose();
                _turns.Release();
            },
            TaskScheduler.Default);
        IReadOnlyList<ExtractedPage> pages;
        try
        {
            pages = await work.WaitAsync(_limits.TimeLimit + _limits.Grace, cancellationToken);
        }
        catch (TimeoutException)
        {
            return ExtractedText.Failed($"Reading it took longer than {Seconds(_limits.TimeLimit)}, so its text isn't searchable.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ExtractedText.Failed(FailureReason(ex));
        }

        if (budget.Cut)
        {
            return new ExtractedText(ExtractionStatus.Partial, $"Only the first {TextBudget.Size(_limits.MaxTextCharacters)} of its text is searchable.", pages);
        }

        if (budget.OverUnpacked)
        {
            return pages.Count == 0
                ? ExtractedText.Failed(TextBudget.TooLarge(_limits.MaxUnpackedBytes))
                : new ExtractedText(ExtractionStatus.Partial, $"Only the text read before it unpacked to more than {TextBudget.Size(_limits.MaxUnpackedBytes)} is searchable.", pages);
        }

        if (budget.WasStopped && !cancellationToken.IsCancellationRequested)
        {
            return pages.Count == 0
                ? ExtractedText.Failed($"Reading it took longer than {Seconds(_limits.TimeLimit)}, so its text isn't searchable.")
                : new ExtractedText(ExtractionStatus.Partial, $"Only the text read in the first {Seconds(_limits.TimeLimit)} is searchable.", pages);
        }

        return new ExtractedText(ExtractionStatus.Extracted, pages.Count == 0 ? "It has no text to search (a scan or pictures, perhaps)." : null, pages);
    }

    /// <summary>The whole file, read once; null when it is larger than <see cref="ExtractionLimits.MaxFileBytes"/>.</summary>
    private async Task<byte[]?> ReadAllAsync(Stream content, CancellationToken cancellationToken)
    {
        if (content.CanSeek)
        {
            var length = content.Length - content.Position;
            if (length > _limits.MaxFileBytes)
            {
                return null;
            }

            var bytes = new byte[length];
            await content.ReadExactlyAsync(bytes, cancellationToken);
            return bytes;
        }

        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        return copy.Length > _limits.MaxFileBytes ? null : copy.ToArray();
    }

    private string TooLargeReason() => $"Files larger than {TextBudget.Size(_limits.MaxFileBytes)} aren't read for search.";

    private static string NotReadReason(string extension) => extension switch
    {
        _ when Images.Contains(extension, StringComparer.Ordinal) => "Pictures aren't read for search (there is no OCR); only the file name is searchable.",
        "zip" => "Archives aren't opened for search; only the file name is searchable.",
        "vsdx" => "Visio drawings aren't read for search; only the file name is searchable.",
        "doc" or "xls" or "ppt" => $"Older Office files aren't read for search; save it as .{extension}x to make its text searchable.",
        "msg" => "Outlook messages aren't read for search; only the file name is searchable.",
        _ => $".{extension} files aren't read for search; only the file name is searchable.",
    };

    private static string FailureReason(Exception ex) => ex switch
    {
        TooLargeWhenUnpackedException or UnreadableFileException => ex.Message,
        _ => "The file couldn't be read (it may be damaged), so only its name is searchable.",
    };

    private static string Seconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.#} seconds");

}
~~~~

Create `src/Vitals.Search/Extraction/ExcelTextExtractor.cs`:

~~~~csharp
using System.Globalization;
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Excel workbooks: each sheet, in the workbook's order and with its name, a row a line and its cells separated by
/// tabs. Cells hold shared strings, inline strings, formula results or numbers as stored (dates are serial numbers).
/// A cell holds at most Excel's own 32,767 characters, and the shared strings at most four times the text cap; past
/// either the file is reported as cut. A sheet that unpacks past the cap keeps the sheets read before.
/// </summary>
public sealed class ExcelTextExtractor : ITextExtractor
{
    /// <summary>The most characters Excel itself puts in a cell.</summary>
    public const int MaxCell = 32_767;

    private const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public IReadOnlyList<string> Extensions { get; } = ["xlsx"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        OfficePackage.Check(content, budget);
        using var document = SpreadsheetDocument.Open(new MemoryStream(content, writable: false), isEditable: false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("The workbook has no sheets.");
        var buffer = new char[4096];
        var strings = SharedStrings(workbook, budget, buffer);
        var pages = new List<ExtractedPage>();
        var number = 0;
        foreach (var (name, id) in Sheets(workbook, budget))
        {
            number++;
            if (budget.Full || budget.Stopped)
            {
                break;
            }

            if (workbook.TryGetPartById(id, out var part) && part is WorksheetPart sheet)
            {
                var page = new StringBuilder();
                try
                {
                    ReadSheet(sheet, strings, page, budget, buffer);
                }
                catch (TooLargeWhenUnpackedException) when (pages.Count > 0 || page.Length > 0)
                {
                    WordTextExtractor.Finish(pages, page, number, name);
                    break;
                }

                WordTextExtractor.Finish(pages, page, number, name);
            }
        }

        return pages;
    }

    /// <summary>The sheets in the workbook's order: their names and relationship ids.</summary>
    private static List<(string Name, string Id)> Sheets(WorkbookPart workbook, TextBudget budget)
    {
        var sheets = new List<(string, string)>();
        var nodes = 0;
        using var reader = OfficePackage.Read(workbook, budget);
        while (reader.Read() && !OfficePackage.TimeUp(ref nodes, budget))
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == S && reader.LocalName == "sheet"
                && reader.GetAttribute("id", R) is { Length: > 0 } id)
            {
                sheets.Add((reader.GetAttribute("name") ?? string.Empty, id));
            }
        }

        return sheets;
    }

    /// <summary>
    /// The shared strings, in order (phonetic guides left out). At most four times the text cap is held: a string past
    /// that reads as empty, and the file is reported as cut.
    /// </summary>
    private static List<string> SharedStrings(WorkbookPart workbook, TextBudget budget, char[] buffer)
    {
        var strings = new List<string>();
        if (workbook.SharedStringTablePart is not { } part)
        {
            return strings;
        }

        long room = (long)budget.Limits.MaxTextCharacters * 4;
        var current = new StringBuilder();
        var inText = false;
        var phonetic = 0;
        var nodes = 0;
        using var reader = OfficePackage.Read(part, budget);
        while (reader.Read() && !OfficePackage.TimeUp(ref nodes, budget))
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.NamespaceURI == S:
                    if (reader.LocalName == "rPh" && !reader.IsEmptyElement)
                    {
                        phonetic++;
                    }
                    else if (reader.LocalName == "t")
                    {
                        inText = !reader.IsEmptyElement && phonetic == 0;
                    }

                    break;
                case XmlNodeType.EndElement when reader.NamespaceURI == S:
                    switch (reader.LocalName)
                    {
                        case "rPh":
                            phonetic--;
                            break;
                        case "t":
                            inText = false;
                            break;
                        case "si":
                            room -= current.Length;
                            strings.Add(room >= 0 ? current.ToString() : string.Empty);
                            if (room < 0)
                            {
                                budget.MarkCut();
                            }

                            current.Clear();
                            break;
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inText:
                    OfficePackage.AppendValue(reader, current, room > 0 ? MaxCell : 0, budget, buffer);
                    break;
            }
        }

        return strings;
    }

    private static void ReadSheet(WorksheetPart sheet, List<string> strings, StringBuilder page, TextBudget budget, char[] buffer)
    {
        string? type = null;
        var value = new StringBuilder();
        var inValue = false;
        var cellsInRow = 0;
        var nodes = 0;
        using var reader = OfficePackage.Read(sheet, budget);
        while (reader.Read() && !budget.Full && !OfficePackage.TimeUp(ref nodes, budget))
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.NamespaceURI == S:
                    switch (reader.LocalName)
                    {
                        case "c":
                            type = reader.GetAttribute("t");
                            value.Clear();
                            break;
                        case "v" or "t":
                            inValue = !reader.IsEmptyElement;
                            break;
                    }

                    break;
                case XmlNodeType.EndElement when reader.NamespaceURI == S:
                    switch (reader.LocalName)
                    {
                        case "v" or "t":
                            inValue = false;
                            break;
                        case "c":
                            var text = type == "s"
                                ? int.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < strings.Count ? strings[index] : string.Empty
                                : value.ToString();
                            if (text.Length > 0)
                            {
                                budget.Append(page, cellsInRow++ > 0 ? "\t" : string.Empty);
                                budget.Append(page, text);
                            }

                            break;
                        case "row":
                            if (cellsInRow > 0)
                            {
                                budget.Append(page, "\n");
                            }

                            cellsInRow = 0;
                            break;
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inValue:
                    OfficePackage.AppendValue(reader, value, MaxCell, budget, buffer);
                    break;
            }
        }
    }
}
~~~~

Create `src/Vitals.Search/Extraction/ExtractionLimits.cs`:

~~~~csharp
namespace Vitals.Search.Extraction;

/// <summary>
/// The caps on reading one attachment's text (sub-project 4 spec 4a, "Caps"): 1 MB of text, a time limit, the size of
/// file read at all, and how much a file may unpack to (an Office file's parts, a PDF's compressed streams), so a small
/// hostile file can't use gigabytes of memory.
/// </summary>
public sealed record ExtractionLimits
{
    public static ExtractionLimits Default { get; } = new();

    /// <summary>The text kept from one file: 1 MB of characters (spec 4a).</summary>
    public int MaxTextCharacters { get; init; } = 1024 * 1024;

    /// <summary>How long reading one file may take; what was read by then is kept.</summary>
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>How much longer a reader that hasn't stopped at the time limit is waited for before it is abandoned.</summary>
    public TimeSpan Grace { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Larger files aren't read at all (the default upload limit is 25 MB).</summary>
    public long MaxFileBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>All that one file's parts or streams may unpack to, together (a 1 MB text cap needs far less).</summary>
    public long MaxUnpackedBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>How many files are read at once on this server; others wait their turn.</summary>
    public int MaxConcurrent { get; init; } = 2;

    /// <summary>What an Office file's package bookkeeping (its content types and relationships) may unpack to, each.</summary>
    public long MaxPackagePartBytes { get; init; } = 1024 * 1024;
}
~~~~

Create `src/Vitals.Search/Extraction/ITextExtractor.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Reads the text of one type of file (spec 4: "ITextExtractor, one per file type"). It returns the pages it read,
/// stopping when the budget is full or stopped; it may throw for a file it can't read (the caller says why).
/// </summary>
public interface ITextExtractor
{
    /// <summary>The extensions it reads, lower case and without a dot.</summary>
    IReadOnlyList<string> Extensions { get; }

    IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget);
}
~~~~

Create `src/Vitals.Search/Extraction/OfficePackage.cs`:

~~~~csharp
using System.IO.Compression;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;

namespace Vitals.Search.Extraction;

/// <summary>
/// Reading Word, Excel and PowerPoint files safely. Before the Open XML SDK opens a package, <see cref="Check"/> reads
/// its zip directory: no part may say it unpacks to more than the file's whole unpack cap, and the package's own
/// bookkeeping (<c>[Content_Types].xml</c> and the relationships, which the SDK reads as it opens the file) must really
/// unpack to at most <see cref="ExtractionLimits.MaxPackagePartBytes"/> each. Parts are then read as a stream through
/// an <see cref="XmlReader"/> that refuses DTDs, while every byte unpacked counts against the budget, so a zip bomb
/// stops at the cap instead of filling memory. Text is taken from the reader a few thousand characters at a time
/// (<see cref="AppendValue"/>), so one enormous text node is never held whole.
/// </summary>
internal static class OfficePackage
{
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        CloseInput = true,
    };

    public static void Check(byte[] content, TextBudget budget)
    {
        var limits = budget.Limits;
        using var zip = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            if (budget.Stopped)
            {
                return;
            }

            if (entry.Length > limits.MaxUnpackedBytes)
            {
                throw new TooLargeWhenUnpackedException(TextBudget.TooLarge(limits.MaxUnpackedBytes));
            }

            if (entry.FullName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
                || entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))
            {
                using var stream = entry.Open();
                var buffer = new byte[64 * 1024];
                long total = 0;
                int read;
                while ((read = stream.Read(buffer)) > 0)
                {
                    total += read;
                    if (total > limits.MaxPackagePartBytes)
                    {
                        throw new TooLargeWhenUnpackedException(TextBudget.TooLarge(limits.MaxPackagePartBytes));
                    }
                }
            }
        }
    }

    /// <summary>A part's XML, read as it unpacks; each byte counts against the budget.</summary>
    public static XmlReader Read(OpenXmlPart part, TextBudget budget) =>
        XmlReader.Create(new CountingStream(part.GetStream(FileMode.Open, FileAccess.Read), budget), Settings);

    /// <summary>True every 1,024 nodes once the time limit has passed, so readers stop between nodes.</summary>
    public static bool TimeUp(ref int nodes, TextBudget budget) => (++nodes & 1023) == 0 && budget.Stopped;

    /// <summary>A text node's value, a chunk at a time, into the page through the budget. False once the budget is full.</summary>
    public static bool AppendValue(XmlReader reader, System.Text.StringBuilder page, TextBudget budget, char[] buffer)
    {
        int read;
        while (!budget.Full && (read = reader.ReadValueChunk(buffer, 0, buffer.Length)) > 0)
        {
            budget.Append(page, buffer.AsSpan(0, read));
        }

        return !budget.Full;
    }

    /// <summary>
    /// A text node's value, a chunk at a time, into <paramref name="value"/> up to <paramref name="max"/> characters; the
    /// rest is skipped and the file reported as cut.
    /// </summary>
    public static void AppendValue(XmlReader reader, System.Text.StringBuilder value, int max, TextBudget budget, char[] buffer)
    {
        int read;
        while ((read = reader.ReadValueChunk(buffer, 0, buffer.Length)) > 0)
        {
            var room = max - value.Length;
            if (read > room)
            {
                budget.MarkCut();
            }

            value.Append(buffer, 0, Math.Max(0, Math.Min(read, room)));
        }
    }

    /// <summary>A part's stream that counts what it unpacks against the budget.</summary>
    private sealed class CountingStream(Stream inner, TextBudget budget) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var read = inner.Read(buffer);
            budget.Unpacked(read);
            return read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
~~~~

Create `src/Vitals.Search/Extraction/PdfTextExtractor.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Filters;
using UglyToad.PdfPig.Tokens;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>A file VITALS can't read, with the reason a person is told.</summary>
public sealed class UnreadableFileException(string message) : Exception(message);

/// <summary>
/// PDFs, with PdfPig: each page's words, in reading order, joined by spaces. Its streams are unpacked through
/// <see cref="CappedFilters"/>, so a compressed stream that would unpack past the file's cap stops the file before it
/// is unpacked; the pages read until then are kept. A PDF that needs a password isn't read.
/// </summary>
public sealed class PdfTextExtractor : ITextExtractor
{
    public IReadOnlyList<string> Extensions { get; } = ["pdf"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        var options = new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true, FilterProvider = new CappedFilters(budget) };
        PdfDocument pdf;
        try
        {
            pdf = PdfDocument.Open(content, options);
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new UnreadableFileException("The PDF is protected with a password, so its text isn't read.");
        }

        using (pdf)
        {
            var pages = new List<ExtractedPage>();
            var text = new StringBuilder();
            for (var number = 1; number <= pdf.NumberOfPages && !budget.Full && !budget.Stopped && !budget.OverUnpacked; number++)
            {
                try
                {
                    budget.Append(text, string.Join(' ', pdf.GetPage(number).GetWords().Select(w => w.Text)));
                }
                catch (TooLargeWhenUnpackedException) when (pages.Count > 0)
                {
                    // Keep the pages read before this one.
                    break;
                }

                WordTextExtractor.Finish(pages, text, number);
            }

            return pages;
        }
    }

    /// <summary>
    /// PdfPig's own filters, with the size of what Flate, LZW and run-length streams unpack to counted before they are
    /// unpacked (Flate by inflating into nothing, LZW by following its codes' lengths only, both up to what the budget
    /// has left; run-length from its length bytes), and checked again after. Every other filter (ASCII hex and 85,
    /// which only shrink, and pictures' filters, which reading text doesn't use) is counted after. Past the budget's cap
    /// the file stops.
    /// </summary>
    internal sealed class CappedFilters(TextBudget budget) : IFilterProvider
    {
        private static readonly IFilterProvider Inner = DefaultFilterProvider.Instance;

        public IReadOnlyList<IFilter> GetFilters(DictionaryToken dictionary) => Wrap(Inner.GetFilters(dictionary));

        public IReadOnlyList<IFilter> GetNamedFilters(IReadOnlyList<NameToken> names) => Wrap(Inner.GetNamedFilters(names));

        public IReadOnlyList<IFilter> GetAllFilters() => Wrap(Inner.GetAllFilters());

        private List<IFilter> Wrap(IReadOnlyList<IFilter> filters) => [.. filters.Select(f => (IFilter)new Capped(f, budget))];

        private sealed class Capped(IFilter inner, TextBudget budget) : IFilter
        {
            public bool IsSupported => inner.IsSupported;

            public Memory<byte> Decode(Memory<byte> input, DictionaryToken streamDictionary, IFilterProvider filterProvider, int filterIndex)
            {
                var measured = inner switch
                {
                    FlateFilter => FlateSize(input, budget.UnpackedLeft),
                    LzwFilter => LzwSize(input.Span, EarlyChange(streamDictionary, filterIndex), budget.UnpackedLeft),
                    RunLengthFilter => RunLengthSize(input.Span),
                    _ => 0,
                };
                budget.Unpacked(measured);
                var output = inner.Decode(input, streamDictionary, filterProvider, filterIndex);
                budget.Unpacked(Math.Max(0, output.Length - measured));
                return output;
            }
        }

        /// <summary>
        /// What a Flate stream inflates to, up to one byte past <paramref name="left"/>. Read as PdfPig reads it: the
        /// two-byte zlib header skipped. Broken data stops the count; PdfPig's own filter then decides.
        /// </summary>
        internal static long FlateSize(Memory<byte> input, long left)
        {
            if (input.Length <= 2)
            {
                return 0;
            }

            using var inflate = new DeflateStream(new MemoryStream(input[2..].ToArray(), writable: false), CompressionMode.Decompress);
            var buffer = new byte[64 * 1024];
            long total = 0;
            try
            {
                int read;
                while (total <= left && (read = inflate.Read(buffer)) > 0)
                {
                    total += read;
                }
            }
            catch (InvalidDataException)
            {
                // Counted as far as it goes.
            }

            return total;
        }

        /// <summary>
        /// What an LZW stream unpacks to, up to one byte past <paramref name="left"/>, following PdfPig's decoder code by
        /// code but keeping only each table entry's length (an entry is the one before it and one more byte), never the
        /// bytes themselves. Codes are 9 to 12 bits, so the first 4,096 entries are all a code can name.
        /// </summary>
        internal static long LzwSize(ReadOnlySpan<byte> input, bool earlyChange, long left)
        {
            const int Clear = 256;
            const int End = 257;
            var lengths = new long[4096];
            for (var i = 0; i < Clear; i++)
            {
                lengths[i] = 1;
            }

            var count = 258L;
            var codeBits = 9;
            var previous = -1;
            long total = 0;
            long bit = 0;
            var offset = earlyChange ? 0 : 1;
            while (total <= left)
            {
                if (bit + codeBits > input.Length * 8L)
                {
                    break;
                }

                var next = 0;
                for (var i = 0; i < codeBits; i++, bit++)
                {
                    next = (next << 1) | ((input[(int)(bit / 8)] >> (7 - (int)(bit % 8))) & 1);
                }

                if (next == End)
                {
                    break;
                }

                if (next == Clear)
                {
                    count = 258;
                    previous = -1;
                    codeBits = 9;
                    continue;
                }

                long length;
                if (next < count)
                {
                    length = lengths[next];
                    if (previous >= 0)
                    {
                        Add(lengths[previous] + 1);
                    }
                }
                else if (previous >= 0)
                {
                    length = lengths[previous] + 1;
                    Add(length);
                }
                else
                {
                    break;
                }

                total += length;
                previous = next;
                codeBits = count >= 2047 + offset ? 12 : count >= 1023 + offset ? 11 : count >= 511 + offset ? 10 : 9;
            }

            return total;

            void Add(long length)
            {
                if (count < lengths.Length)
                {
                    lengths[count] = length;
                }

                count++;
            }
        }

        /// <summary>The stream's LZW EarlyChange (1 unless it says otherwise).</summary>
        private static bool EarlyChange(DictionaryToken streamDictionary, int filterIndex) =>
            !(DecodeParameterResolver.GetFilterParameters(streamDictionary, filterIndex).TryGet(NameToken.EarlyChange, out var token)
                && token is NumericToken { Int: 0 });

        /// <summary>What a run-length stream unpacks to, from its length bytes alone.</summary>
        internal static long RunLengthSize(ReadOnlySpan<byte> input)
        {
            long total = 0;
            var i = 0;
            while (i < input.Length && input[i] != 128)
            {
                var length = input[i];
                if (length < 128)
                {
                    total += length + 1;
                    i += length + 2;
                }
                else
                {
                    total += 257 - length;
                    i += 2;
                }
            }

            return total;
        }
    }
}
~~~~

Create `src/Vitals.Search/Extraction/PlainTextExtractor.cs`:

~~~~csharp
using System.Text;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>Text, CSV, Markdown and log files, read as UTF-8 (a byte order mark is skipped; bytes that aren't UTF-8 become U+FFFD), as one page.</summary>
public sealed class PlainTextExtractor : ITextExtractor
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    public IReadOnlyList<string> Extensions { get; } = ["txt", "csv", "md", "log"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        var start = content.AsSpan().StartsWith("﻿"u8) ? 3 : 0;

        // No more bytes than can hold the characters kept: four bytes always decode to at least one character, so a
        // longer file still fills the budget, and is reported as cut.
        var length = (int)Math.Min(content.Length - start, (long)budget.Limits.MaxTextCharacters * 4);
        var page = new StringBuilder();
        budget.Append(page, Utf8.GetString(content, start, length));
        var pages = new List<ExtractedPage>();
        WordTextExtractor.Finish(pages, page, 1);
        return pages;
    }
}
~~~~

Create `src/Vitals.Search/Extraction/PowerPointTextExtractor.cs`:

~~~~csharp
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// PowerPoint presentations: each slide's text, in the presentation's order, a paragraph a line. A slide that unpacks
/// past the cap keeps the slides read before.
/// </summary>
public sealed class PowerPointTextExtractor : ITextExtractor
{
    private const string P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public IReadOnlyList<string> Extensions { get; } = ["pptx"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        OfficePackage.Check(content, budget);
        using var document = PresentationDocument.Open(new MemoryStream(content, writable: false), isEditable: false);
        var presentation = document.PresentationPart ?? throw new InvalidDataException("The presentation has no slides.");
        var pages = new List<ExtractedPage>();
        var buffer = new char[4096];
        var number = 0;
        foreach (var id in SlideIds(presentation, budget))
        {
            number++;
            if (budget.Full || budget.Stopped)
            {
                break;
            }

            if (presentation.TryGetPartById(id, out var part) && part is SlidePart slide)
            {
                var page = new StringBuilder();
                try
                {
                    ReadSlide(slide, page, budget, buffer);
                }
                catch (TooLargeWhenUnpackedException) when (pages.Count > 0 || page.Length > 0)
                {
                    WordTextExtractor.Finish(pages, page, number);
                    break;
                }

                WordTextExtractor.Finish(pages, page, number);
            }
        }

        return pages;
    }

    private static List<string> SlideIds(PresentationPart presentation, TextBudget budget)
    {
        var ids = new List<string>();
        var nodes = 0;
        using var reader = OfficePackage.Read(presentation, budget);
        while (reader.Read() && !OfficePackage.TimeUp(ref nodes, budget))
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == P && reader.LocalName == "sldId"
                && reader.GetAttribute("id", R) is { Length: > 0 } id)
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private static void ReadSlide(SlidePart slide, StringBuilder page, TextBudget budget, char[] buffer)
    {
        var inText = false;
        var nodes = 0;
        using var reader = OfficePackage.Read(slide, budget);
        while (reader.Read() && !budget.Full && !OfficePackage.TimeUp(ref nodes, budget))
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.NamespaceURI == A:
                    if (reader.LocalName == "t")
                    {
                        inText = !reader.IsEmptyElement;
                    }
                    else if (reader.LocalName == "br")
                    {
                        budget.Append(page, "\n");
                    }

                    break;
                case XmlNodeType.EndElement when reader.NamespaceURI == A:
                    if (reader.LocalName == "t")
                    {
                        inText = false;
                    }
                    else if (reader.LocalName == "p")
                    {
                        budget.Append(page, "\n");
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inText:
                    OfficePackage.AppendValue(reader, page, budget, buffer);
                    break;
            }
        }
    }
}
~~~~

Create `src/Vitals.Search/Extraction/TextBudget.cs`:

~~~~csharp
using System.Globalization;
using System.Text;

namespace Vitals.Search.Extraction;

/// <summary>A file that unpacks to more than <see cref="ExtractionLimits.MaxUnpackedBytes"/> (or a package part past its own cap).</summary>
public sealed class TooLargeWhenUnpackedException(string message) : Exception(message);

/// <summary>
/// What one file's reading may still use: characters of text, bytes unpacked, and time (a token cancelled at the time
/// limit). Readers add text a piece at a time and stop when <see cref="Full"/> or <see cref="Stopped"/>; text is kept
/// clean (control characters and broken surrogate pairs become spaces).
/// </summary>
public sealed class TextBudget(ExtractionLimits limits, CancellationToken token)
{
    private int _characters = limits.MaxTextCharacters;
    private long _unpacked = limits.MaxUnpackedBytes;

    public ExtractionLimits Limits => limits;

    private bool _overflowed;
    private bool _dropped;

    /// <summary>True once text past the cap has been offered: the reader stops, and the file is Partial.</summary>
    public bool Full => _overflowed;

    /// <summary>True once the time limit has passed: the reader stops, and keeps what it has.</summary>
    public bool Stopped
    {
        get
        {
            WasStopped |= token.IsCancellationRequested;
            return WasStopped;
        }
    }

    /// <summary>True when a reader was told to stop (it then returned early), as opposed to finishing in time.</summary>
    public bool WasStopped { get; private set; }

    /// <summary>True when some text was left out: past the text cap, or held back by a reader's own cap.</summary>
    public bool Cut => _overflowed || _dropped;

    /// <summary>Appends <paramref name="text"/> to <paramref name="page"/>, cleaned and cut at the cap. False once text past the cap was offered.</summary>
    public bool Append(StringBuilder page, ReadOnlySpan<char> text)
    {
        if (_characters <= 0)
        {
            _overflowed |= !text.IsEmpty;
            return !_overflowed;
        }

        var take = Math.Min(text.Length, _characters);
        for (var i = 0; i < take; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                if (i + 1 >= take)
                {
                    // A pair cut by the cap is dropped whole.
                    take = i;
                    break;
                }

                page.Append(c).Append(text[i + 1]);
                i++;
                continue;
            }

            page.Append(c switch
            {
                '\n' or '\t' => c,
                '\r' => '\n',
                _ when char.IsSurrogate(c) => ' ',
                _ when char.GetUnicodeCategory(c) is UnicodeCategory.Control => ' ',
                _ => c,
            });
        }

        _characters -= take;
        if (take < text.Length)
        {
            _overflowed = true;
        }

        return !_overflowed;
    }

    /// <summary>Records that text was left out by a reader's own cap (a cell, the shared strings); reading goes on.</summary>
    public void MarkCut() => _dropped = true;

    /// <summary>What may still be unpacked.</summary>
    public long UnpackedLeft => _unpacked;

    /// <summary>True once the file has unpacked to more than its cap: readers stop, keeping the pages read before.</summary>
    public bool OverUnpacked { get; private set; }

    /// <summary>Counts bytes a reader has unpacked; past the cap it throws <see cref="TooLargeWhenUnpackedException"/>.</summary>
    public void Unpacked(long bytes)
    {
        _unpacked -= bytes;
        if (_unpacked < 0)
        {
            OverUnpacked = true;
            throw new TooLargeWhenUnpackedException(TooLarge(limits.MaxUnpackedBytes));
        }
    }

    public static string TooLarge(long bytes) => $"The file unpacks to more than {Size(bytes)}, so its text isn't read.";

    /// <summary>A size as people read it: "1 MB", "64 KB" or "100 bytes".</summary>
    public static string Size(long bytes) => bytes switch
    {
        >= 1024 * 1024 when bytes % (1024 * 1024) == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024 * 1024)} MB"),
        >= 1024 when bytes % 1024 == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes:N0} bytes"),
    };
}
~~~~

Create `src/Vitals.Search/Extraction/WordTextExtractor.cs`:

~~~~csharp
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Word documents: the body's text, paragraph by paragraph. Word records where its pages broke when it last laid the
/// document out (<c>w:lastRenderedPageBreak</c>), so the text is split into those pages; a document without them is
/// one page. A body that unpacks past the cap keeps the pages read before.
/// </summary>
public sealed class WordTextExtractor : ITextExtractor
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public IReadOnlyList<string> Extensions { get; } = ["docx"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        OfficePackage.Check(content, budget);
        using var document = WordprocessingDocument.Open(new MemoryStream(content, writable: false), isEditable: false);
        var body = document.MainDocumentPart ?? throw new InvalidDataException("The document has no body.");
        var pages = new List<ExtractedPage>();
        var page = new StringBuilder();
        var buffer = new char[4096];
        var number = 1;
        var inText = false;
        var nodes = 0;
        try
        {
            using var reader = OfficePackage.Read(body, budget);
            while (reader.Read() && !budget.Full && !OfficePackage.TimeUp(ref nodes, budget))
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element when reader.NamespaceURI == W:
                        switch (reader.LocalName)
                        {
                            case "t":
                                inText = !reader.IsEmptyElement;
                                break;
                            case "tab":
                                budget.Append(page, "\t");
                                break;
                            case "br" or "cr":
                                budget.Append(page, "\n");
                                break;
                            case "lastRenderedPageBreak":
                                Finish(pages, page, number++);
                                break;
                        }

                        break;
                    case XmlNodeType.EndElement when reader.NamespaceURI == W:
                        if (reader.LocalName == "t")
                        {
                            inText = false;
                        }
                        else if (reader.LocalName == "p")
                        {
                            budget.Append(page, "\n");
                        }

                        break;
                    case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inText:
                        OfficePackage.AppendValue(reader, page, budget, buffer);
                        break;
                }
            }
        }
        catch (TooLargeWhenUnpackedException) when (pages.Count > 0 || page.Length > 0)
        {
            // Keep what was read before the cap.
        }

        Finish(pages, page, number);
        return pages;
    }

    /// <summary>Ends a page: kept when it has text (a page of pictures only is skipped but still counted).</summary>
    internal static void Finish(List<ExtractedPage> pages, StringBuilder page, int number, string? name = null)
    {
        var text = page.ToString().Trim();
        if (text.Length > 0)
        {
            pages.Add(new ExtractedPage(number, name, text));
        }

        page.Clear();
    }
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
Passed!  - Failed:     0, Passed:    36, Skipped:     0, Total:    36
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   670, Skipped:     0, Total:   670
Passed!  - Failed:     0, Passed:   772, Skipped:     0, Total:   772
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add .gitattributes Vitals.slnx src/Vitals.Core/Search/ExtractedText.cs src/Vitals.Search/Extraction/AttachmentTextExtractor.cs src/Vitals.Search/Extraction/ExcelTextExtractor.cs src/Vitals.Search/Extraction/ExtractionLimits.cs src/Vitals.Search/Extraction/ITextExtractor.cs src/Vitals.Search/Extraction/OfficePackage.cs src/Vitals.Search/Extraction/PdfTextExtractor.cs src/Vitals.Search/Extraction/PlainTextExtractor.cs src/Vitals.Search/Extraction/PowerPointTextExtractor.cs src/Vitals.Search/Extraction/TextBudget.cs src/Vitals.Search/Extraction/WordTextExtractor.cs src/Vitals.Search/Vitals.Search.csproj
git add tests/Vitals.Search.Tests/Extraction/ExtractorTests.cs tests/Vitals.Search.Tests/Extraction/MemoryTests.cs tests/Vitals.Search.Tests/Samples/harbor-checklist.md tests/Vitals.Search.Tests/Samples/harbor-failover.docx tests/Vitals.Search.Tests/Samples/harbor-hosts.csv tests/Vitals.Search.Tests/Samples/harbor-notes.txt tests/Vitals.Search.Tests/Samples/harbor-overview.pptx tests/Vitals.Search.Tests/Samples/harbor-runbook.pdf tests/Vitals.Search.Tests/Samples/harbor-servers.xlsx tests/Vitals.Search.Tests/Support/Samples.cs tests/Vitals.Search.Tests/Support/TestPdf.cs tests/Vitals.Search.Tests/Vitals.Search.Tests.csproj
git commit -q -F - <<'EOF'
feat(search): read attachments' text for search: PDF, Word, Excel, PowerPoint, text, CSV and Markdown, within caps

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The `SearchChanges` and `AttachmentText` tables

Decisions 51 and 52. The two tables and the `Search` migration for both providers. `SearchChanges.Sequence` is the
database's own number (an identity on SQL Server, AUTOINCREMENT on SQLite, never reused); `AttachmentText` is keyed by
attachment and page, its attachment required. Neither is audited: an upload is audited already, and the feed is
bookkeeping.

**Files:**
- Create: `src/Vitals.Data/Configurations/SearchConfigurations.cs`, `src/Vitals.Data/Entities/SearchEntities.cs`
- Modify: `src/Vitals.Data/VitalsDbContext.cs`
- Generated: `src/Vitals.Data.SqlServer/Migrations/<timestamp>_Search.Designer.cs`, `src/Vitals.Data.SqlServer/Migrations/<timestamp>_Search.cs`, `src/Vitals.Data.SqlServer/Migrations/VitalsDbContextModelSnapshot.cs`, `src/Vitals.Data.Sqlite/Migrations/<timestamp>_Search.Designer.cs`, `src/Vitals.Data.Sqlite/Migrations/<timestamp>_Search.cs`, `src/Vitals.Data.Sqlite/Migrations/VitalsDbContextModelSnapshot.cs`
- Test: `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, `tests/Vitals.Data.Tests/Model/SearchModelTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs`, replace:

~~~~csharp
        [
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(IdentityRole<Guid>), typeof(IdentityRoleClaim<Guid>), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>), typeof(IdentityUserToken<Guid>),
        ];
        using var db = Database.CreateContext();
~~~~

with:

~~~~csharp
        [
            typeof(RecordEntity), // the abstract base: systems and components are audited as themselves
            typeof(CounterEntity), typeof(ExpiryWatchEntity), typeof(FieldIndexEntity), typeof(UserPreferencesEntity), typeof(AuditEventEntity),
            typeof(AttachmentTextEntity), typeof(SearchChangeEntity), // search's own: the file's upload is audited, and the feed is bookkeeping
            typeof(IdentityRole<Guid>), typeof(IdentityRoleClaim<Guid>), typeof(IdentityUserClaim<Guid>), typeof(IdentityUserLogin<Guid>), typeof(IdentityUserToken<Guid>),
        ];
        using var db = Database.CreateContext();
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
{
    private static readonly string[] Tables =
    [
        "AppSettings", "Attachments", "AuditEvents", "Counters", "ExpiryWatches", "FieldIndex", "KnowledgeEntries",
        "LookupValues", "RecordLinks", "Records", "Reviews", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
    ];
~~~~

with:

~~~~csharp
{
    private static readonly string[] Tables =
    [
        "AppSettings", "AttachmentText", "Attachments", "AuditEvents", "Counters", "ExpiryWatches", "FieldIndex", "KnowledgeEntries",
        "LookupValues", "RecordLinks", "Records", "Reviews", "SearchChanges", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
    ];
~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

~~~~

with:

~~~~csharp
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

~~~~

In `tests/Vitals.Data.Tests/Migrations/MigrationTests.cs`, replace:

~~~~csharp
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }
~~~~

with:

~~~~csharp
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }
~~~~

Create `tests/Vitals.Data.Tests/Model/SearchModelTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

/// <summary>The search tables (sub-project 4 spec 4): the change feed and attachments' text.</summary>
public sealed class SearchModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Change_sequences_come_from_the_database_in_order_and_are_never_reused()
    {
        await using (var db = _database.CreateContext())
        {
            db.SearchChanges.AddRange(Change(), Change(), Change());
            await db.SaveChangesAsync();
            Assert.Equal([1L, 2L, 3L], db.SearchChanges.Local.Select(c => c.Sequence).Order());

            // Trimming deletes from the start; even the newest row deleted leaves its number used.
            await db.SearchChanges.ExecuteDeleteAsync();
            db.SearchChanges.Add(Change());
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal(4, (await read.SearchChanges.SingleAsync()).Sequence);
    }

    [Fact]
    public async Task An_attachments_text_is_one_row_a_page_and_needs_its_attachment()
    {
        Guid attachmentId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            var attachment = new AttachmentEntity
            {
                RecordId = system.Id,
                FileName = "runbook.pdf",
                ContentType = "application/pdf",
                SizeBytes = 1,
                Sha256 = new string('0', 64),
                StoragePath = "x",
                UploadedAt = TestData.Now,
                UploadedBy = "Test",
            };
            db.Attachments.Add(attachment);
            db.AttachmentText.AddRange(Page(attachment.Id, 1, "Restart the payroll export"), Page(attachment.Id, 2, "Escalate"));
            await db.SaveChangesAsync();
            attachmentId = attachment.Id;
        }

        await using (var db = _database.CreateContext())
        {
            db.AttachmentText.Add(Page(attachmentId, 2, "Again"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using (var db = _database.CreateContext())
        {
            db.AttachmentText.Add(Page(Guid.NewGuid(), 1, "Nobody's"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    private static SearchChangeEntity Change() => new()
    {
        EntityKind = SearchEntityKind.Record,
        EntityId = Guid.NewGuid(),
        RecordId = Guid.NewGuid(),
        Change = SearchChangeKind.Updated,
        At = TestData.Now,
    };

    private static AttachmentTextEntity Page(Guid attachmentId, int page, string text) => new()
    {
        AttachmentId = attachmentId,
        Page = page,
        Text = text,
        Status = ExtractionStatus.Extracted,
        ExtractedAt = TestData.Now,
    };
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'AttachmentTextEntity' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchChangeEntity' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The entities and their configuration**

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp

    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

~~~~

with:

~~~~csharp

    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();

    public DbSet<AttachmentTextEntity> AttachmentText => Set<AttachmentTextEntity>();

    public DbSet<SearchChangeEntity> SearchChanges => Set<SearchChangeEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

~~~~

Create `src/Vitals.Data/Configurations/SearchConfigurations.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class AttachmentTextConfiguration : IEntityTypeConfiguration<AttachmentTextEntity>
{
    public void Configure(EntityTypeBuilder<AttachmentTextEntity> builder)
    {
        builder.ToTable("AttachmentText");
        builder.HasKey(t => new { t.AttachmentId, t.Page });
        builder.Property(t => t.Name).HasMaxLength(ColumnLengths.Label);
        builder.Property(t => t.Reason).HasMaxLength(ColumnLengths.ShortDescription);
        builder.HasOne<AttachmentEntity>()
            .WithMany()
            .HasForeignKey(t => t.AttachmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SearchChangeConfiguration : IEntityTypeConfiguration<SearchChangeEntity>
{
    public void Configure(EntityTypeBuilder<SearchChangeEntity> builder)
    {
        builder.ToTable("SearchChanges");
        builder.HasKey(c => c.Sequence);

        // Given by the database: IDENTITY on SQL Server, AUTOINCREMENT on SQLite (never reused, even after trimming).
        builder.Property(c => c.Sequence).ValueGeneratedOnAdd();
        builder.HasIndex(c => c.At);
    }
}
~~~~

Create `src/Vitals.Data/Entities/SearchEntities.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Data.Entities;

/// <summary>
/// The text of one page, sheet or slide of an attachment (sub-project 4 spec 4a), read when the file was uploaded, so
/// any server can index it without the file. A file with no text to keep (it failed, isn't read, or has no text) has
/// one row, page 0, with no text and the reason. Every row of a file has the file's status.
/// </summary>
public sealed class AttachmentTextEntity
{
    public Guid AttachmentId { get; set; }

    /// <summary>From 1 (a PDF or Word page, a sheet, a slide); 0 for a file with no text kept.</summary>
    public int Page { get; set; }

    /// <summary>A sheet's name; null otherwise.</summary>
    public string? Name { get; set; }

    public string? Text { get; set; }

    public ExtractionStatus Status { get; set; }

    /// <summary>Why the file is Partial, Failed or NotRead, or has no text, in words a person reads.</summary>
    public string? Reason { get; set; }

    public DateTime ExtractedAt { get; set; }
}

/// <summary>What a row of the change feed is about (sub-project 4 spec 4).</summary>
public enum SearchEntityKind
{
    Record,
    KnowledgeEntry,
    Attachment,
}

public enum SearchChangeKind
{
    Created,
    Updated,
    Deleted,
}

/// <summary>
/// One change that search must apply, written in the same transaction as the change itself (sub-project 4 spec 4,
/// "The change feed"). <see cref="Sequence"/> is given by the database (an identity on SQL Server, an autoincrement on
/// SQLite), so it only ever grows; readers allow for numbers that commit out of order or never (see
/// <c>ChangeFeedCursor</c>). Rows older than a week are trimmed.
/// </summary>
public sealed class SearchChangeEntity
{
    public long Sequence { get; set; }

    public SearchEntityKind EntityKind { get; set; }

    public Guid EntityId { get; set; }

    /// <summary>The system or component whose search documents change (an entry's or a file's record).</summary>
    public Guid RecordId { get; set; }

    public SearchChangeKind Change { get; set; }

    public DateTime At { get; set; }
}
~~~~

- [ ] **Step 4: The migration, for both providers**

Run:

~~~~bash
dotnet tool restore > /dev/null
dotnet tool run dotnet-ef migrations add Search --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations 2>&1 | tail -1
dotnet tool run dotnet-ef migrations add Search --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations 2>&1 | tail -1
grep -c "CreateTable\|CreateIndex" src/Vitals.Data.Sqlite/Migrations/*_Search.cs src/Vitals.Data.SqlServer/Migrations/*_Search.cs | sed -E "s/[0-9]{14}_//"
grep -h "SqlServer:Identity\|Sqlite:Autoincrement\|onDelete: ReferentialAction" src/Vitals.Data.Sqlite/Migrations/*_Search.cs src/Vitals.Data.SqlServer/Migrations/*_Search.cs | sed -E 's/^ +//'
~~~~

Expected (each provider gets `<timestamp>_Search.cs` and `<timestamp>_Search.Designer.cs`, and its `VitalsDbContextModelSnapshot.cs` gains the two entities; `Up` creates `AttachmentText`, with `FK_AttachmentText_Attachments_AttachmentId` restricting deletes, and `SearchChanges`, with its sequence generated by the database, and the index `IX_SearchChanges_At`; `Down` drops both):

~~~~text
Done. To undo this action, use 'ef migrations remove'
Done. To undo this action, use 'ef migrations remove'
src/Vitals.Data.Sqlite/Migrations/Search.cs:3
src/Vitals.Data.SqlServer/Migrations/Search.cs:3
onDelete: ReferentialAction.Restrict);
.Annotation("Sqlite:Autoincrement", true),
onDelete: ReferentialAction.Restrict);
.Annotation("SqlServer:Identity", "1, 1"),
~~~~

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    36, Skipped:     0, Total:    36
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   672, Skipped:     0, Total:   672
Passed!  - Failed:     0, Passed:   772, Skipped:     0, Total:   772
~~~~

- [ ] **Step 6: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data.SqlServer/Migrations src/Vitals.Data.Sqlite/Migrations src/Vitals.Data/Configurations/SearchConfigurations.cs src/Vitals.Data/Entities/SearchEntities.cs src/Vitals.Data/VitalsDbContext.cs
git add tests/Vitals.Data.Tests/Audit/AuditInterceptorTests.cs tests/Vitals.Data.Tests/Migrations/MigrationTests.cs tests/Vitals.Data.Tests/Model/SearchModelTests.cs
git commit -q -F - <<'EOF'
feat(data): the SearchChanges and AttachmentText tables (Search migration, both providers)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 3: The change feed, written in the same save as every change

Decision 51. `SearchChangeInterceptor` adds a `SearchChangeEntity` to every SaveChanges that changes what search shows,
and `AddVitalsData` adds it to every context, beside the audit interceptor. The record tests' contexts get it too, so the
tests can watch the feed through the services: creating and saving systems and components, archiving and restoring,
moving, upgrading a template, knowledge entries, uploads and deletes, a review (no row), a rolled-back change (no row),
a save tried again after a failure (one row), the database refusing a knowledge entry's number inside its transaction
(one row), and an attachment's text saved without its attachment (refused).

**Files:**
- Create: `src/Vitals.Data/Search/SearchChangeInterceptor.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data/VitalsDbContext.cs`
- Test: `tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs`, `tests/Vitals.Data.Tests/Support/FailFirstSave.cs`, `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core;
using Vitals.Core.Fields;
~~~~

with:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core;
using Vitals.Core.Fields;
~~~~

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

~~~~csharp
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Support;
~~~~

with:

~~~~csharp
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Search;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Support;
~~~~

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

~~~~csharp
        return Task.CompletedTask;
    }

    /// <summary>A context that writes audit events as the app's do: the acting user is <see cref="User"/> and the time is <see cref="Clock"/>'s.</summary>
    protected VitalsDbContext Context() => Database.CreateContext(new AuditInterceptor(User, Clock));

    /// <summary>Every audit event stored so far.</summary>
    protected async Task<List<AuditEventEntity>> AuditEventsAsync()
~~~~

with:

~~~~csharp
        return Task.CompletedTask;
    }

    /// <summary>
    /// A context that writes audit events and change feed rows as the app's do: the acting user is <see cref="User"/>
    /// and the time is <see cref="Clock"/>'s.
    /// </summary>
    protected VitalsDbContext Context(params IInterceptor[] more) => Database.CreateContext([new AuditInterceptor(User, Clock), new SearchChangeInterceptor(Clock), .. more]);

    /// <summary>Every audit event stored so far.</summary>
    protected async Task<List<AuditEventEntity>> AuditEventsAsync()
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
~~~~

with:

~~~~csharp
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
        Assert.Same(provider.GetRequiredService<AuditInterceptor>(), Assert.Single(interceptors.OfType<AuditInterceptor>()));
    }

    [Fact]
    public void Secret_values_use_the_configured_keys()
    {
~~~~

with:

~~~~csharp
        Assert.Same(provider.GetRequiredService<AuditInterceptor>(), Assert.Single(interceptors.OfType<AuditInterceptor>()));
    }

    [Fact]
    public void Every_context_writes_the_search_change_feed()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var options = scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>();

        var interceptors = options.FindExtension<CoreOptionsExtension>()!.Interceptors!;
        Assert.Same(provider.GetRequiredService<SearchChangeInterceptor>(), Assert.Single(interceptors.OfType<SearchChangeInterceptor>()));
    }

    [Fact]
    public void Secret_values_use_the_configured_keys()
    {
~~~~

Create `tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>
/// The change feed (sub-project 4 spec 4 and 6): every change search shows writes a row in the same save, so it commits
/// or rolls back with the change.
/// </summary>
public sealed class ChangeFeedTests : RecordTestBase, IDisposable
{
    private readonly string _attachments = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_attachments))
        {
            Directory.Delete(_attachments, recursive: true);
        }
    }

    private async Task<List<(SearchEntityKind Kind, Guid EntityId, Guid RecordId, SearchChangeKind Change)>> ChangesAsync(long after = 0)
    {
        await using var db = Database.CreateContext();
        var rows = await db.SearchChanges.AsNoTracking().Where(c => c.Sequence > after).OrderBy(c => c.Sequence).ToListAsync();
        Assert.All(rows, r => Assert.Equal(TestData.Now, r.At));
        return [.. rows.Select(r => (r.EntityKind, r.EntityId, r.RecordId, r.Change))];
    }

    private async Task<long> LastSequenceAsync()
    {
        await using var db = Database.CreateContext();
        return await db.SearchChanges.MaxAsync(c => (long?)c.Sequence) ?? 0;
    }

    [Fact]
    public async Task Creating_and_saving_systems_and_components_write_a_row_each()
    {
        var system = await CreateSystemAsync();
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, SystemInput("Harbor HR Cloud") with { ConcurrencyStamp = system.ConcurrencyStamp })).IsOk);
        }

        var component = await CreateComponentAsync(system.Id);

        Assert.Equal(
            [
                (SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Created),
                (SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Updated),
                (SearchEntityKind.Record, component.Id, component.Id, SearchChangeKind.Created),
            ],
            await ChangesAsync());
    }

    [Fact]
    public async Task Archiving_and_restoring_write_a_row_for_the_system_and_each_component()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);
        var before = await LastSequenceAsync();

        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).RestoreAsync(system.Id)).IsOk);
        }

        var changes = await ChangesAsync(before);
        Assert.Equal(4, changes.Count);
        Assert.Equal(
            [(system.Id, SearchChangeKind.Updated), (component.Id, SearchChangeKind.Updated)],
            changes.Take(2).Select(c => (c.EntityId, c.Change)).OrderBy(c => c.EntityId == component.Id));
        Assert.Equal(changes.Take(2).ToHashSet(), changes.Skip(2).ToHashSet());
    }

    [Fact]
    public async Task Moving_a_component_and_upgrading_a_template_write_a_row()
    {
        var system = await CreateSystemAsync();
        var parent = await CreateComponentAsync(system.Id, ComponentInput("Interfaces"));
        var component = await CreateComponentAsync(system.Id);
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, Definition(SystemDefinition))).IsOk);
        }

        var before = await LastSequenceAsync();
        await using (var db = Context())
        {
            Assert.True((await Records(db).MoveAsync(component.Id, parent.Id, 0, component.ConcurrencyStamp)).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp)).IsOk);
        }

        Assert.Equal(
            [
                (SearchEntityKind.Record, component.Id, component.Id, SearchChangeKind.Updated),
                (SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Updated),
            ],
            await ChangesAsync(before));
    }

    [Fact]
    public async Task A_review_changes_nothing_search_shows_and_writes_no_row()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();

        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(system.Id, "Checked contacts.")).IsOk);
        }

        Assert.Empty(await ChangesAsync(before));
    }

    [Fact]
    public async Task Knowledge_entries_write_rows_with_their_record_when_created_changed_and_deleted()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);
        var before = await LastSequenceAsync();

        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(component.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" })).Value!;
        }

        await using (var db = Context())
        {
            Assert.True((await new KnowledgeEntryService(db, Registry, Clock, User).UpdateAsync(entry.Id, new() { Title = "Export fails at 02:00", Solution = "<p>Restart it.</p>", ConcurrencyStamp = entry.ConcurrencyStamp })).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await new KnowledgeEntryService(db, Registry, Clock, User).DeleteAsync(entry.Id)).IsOk);
        }

        Assert.Equal(
            [
                (SearchEntityKind.KnowledgeEntry, entry.Id, component.Id, SearchChangeKind.Created),
                (SearchEntityKind.KnowledgeEntry, entry.Id, component.Id, SearchChangeKind.Updated),
                (SearchEntityKind.KnowledgeEntry, entry.Id, component.Id, SearchChangeKind.Deleted),
            ],
            await ChangesAsync(before));
    }

    [Fact]
    public async Task Attachments_write_rows_when_uploaded_and_deleted()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();
        var storage = Options.Create(new StorageOptions { AttachmentsPath = _attachments });

        AttachmentDetails attachment;
        await using (var db = Context())
        {
            var uploaded = await Attachments(db, storage).UploadAsync(system.Id, "notes.txt", new MemoryStream("Harbor HR notes"u8.ToArray()));
            Assert.True(uploaded.IsOk, Describe(uploaded));
            attachment = uploaded.Value;
        }

        await using (var db = Context())
        {
            Assert.True((await Attachments(db, storage).DeleteAsync(attachment.Id)).IsOk);
        }

        Assert.Equal(
            [
                (SearchEntityKind.Attachment, attachment.Id, system.Id, SearchChangeKind.Created),
                (SearchEntityKind.Attachment, attachment.Id, system.Id, SearchChangeKind.Deleted),
            ],
            await ChangesAsync(before));
    }

    [Fact]
    public async Task A_change_rolled_back_takes_its_row_with_it()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();

        await using (var db = Context())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
            stored.Name = "Harbor HR Cloud";
            await db.SaveChangesAsync();
            Assert.Single(await db.SearchChanges.Where(c => c.Sequence > before).ToListAsync());
            await transaction.RollbackAsync();
        }

        Assert.Empty(await ChangesAsync(before));
    }

    [Fact]
    public async Task A_save_tried_again_after_a_failure_writes_one_row()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();

        await using (var db = Context(new FailFirstSave()))
        {
            var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
            stored.Name = "Harbor HR Cloud";
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            await db.SaveChangesAsync();
        }

        Assert.Equal([(SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Updated)], await ChangesAsync(before));
    }

    [Fact]
    public async Task A_knowledge_entry_saved_again_after_the_database_refused_its_number_writes_one_row()
    {
        var system = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            // The counter is behind the stored numbers (hand-edited data), so the first save collides on KB-0001 and is tried again.
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = 0 });
            db.KnowledgeEntries.Add(new KnowledgeEntryEntity
            {
                RecordId = system.Id,
                Number = 1,
                Title = "Taken",
                Solution = "<p>Already here.</p>",
                CreatedAt = TestData.Now,
                CreatedBy = "Test",
                UpdatedAt = TestData.Now,
                UpdatedBy = "Test",
            });
            await db.SaveChangesAsync();
        }

        var before = await LastSequenceAsync();
        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" })).Value!;
        }

        Assert.Equal(2, entry.Number);
        Assert.Equal([(SearchEntityKind.KnowledgeEntry, entry.Id, system.Id, SearchChangeKind.Created)], await ChangesAsync(before));
    }

    [Fact]
    public async Task Text_for_an_attachment_that_is_not_loaded_is_refused()
    {
        var system = await CreateSystemAsync();
        await using var db = Context();
        var attachment = new AttachmentEntity
        {
            RecordId = system.Id,
            FileName = "notes.txt",
            ContentType = "text/plain",
            SizeBytes = 1,
            Sha256 = new string('0', 64),
            StoragePath = "x",
            UploadedAt = TestData.Now,
            UploadedBy = "Test",
        };
        db.Attachments.Add(attachment);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        db.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = attachment.Id, Page = 1, Text = "Harbor", Status = ExtractionStatus.Extracted, ExtractedAt = TestData.Now });

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("must be loaded before its text is saved", refused.Message, StringComparison.Ordinal);
    }

    private AttachmentService Attachments(VitalsDbContext db, IOptions<StorageOptions> storage) =>
        new(db, new DiskAttachmentStore(storage), storage, Clock, User, NullLogger<AttachmentService>.Instance);
}
~~~~

Create `tests/Vitals.Data.Tests/Support/FailFirstSave.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>Fails the first save it sees with a <see cref="DbUpdateException"/>, as a database error would, and lets the rest through.</summary>
internal sealed class FailFirstSave : SaveChangesInterceptor
{
    private bool _failed;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (_failed)
        {
            return ValueTask.FromResult(result);
        }

        _failed = true;
        throw new DbUpdateException("A deadlock, this once.");
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Search' does not exist in the namespace 'Vitals.Data' (are you missing an assembly reference?) 
~~~~

- [ ] **Step 3: The interceptor**

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
~~~~

with:

~~~~csharp
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
    /// <summary>
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event. The secret
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored on disk
    /// as <see cref="StorageOptions"/> says; the API binds those options from the Storage section and checks them at startup.
~~~~

with:

~~~~csharp
    /// <summary>
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event, and the
    /// <see cref="SearchChangeInterceptor"/>, so every change search shows writes a change feed row. The secret
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored on disk
    /// as <see cref="StorageOptions"/> says; the API binds those options from the Storage section and checks them at startup.
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
                options,
                VitalsDbOptions.ReadProvider(configuration),
                VitalsDbOptions.ReadConnectionString(configuration))
            .AddInterceptors(provider.GetRequiredService<AuditInterceptor>()));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
        services.TryAddSingleton<TemplateDefinitionValidator>();
~~~~

with:

~~~~csharp
                options,
                VitalsDbOptions.ReadProvider(configuration),
                VitalsDbOptions.ReadConnectionString(configuration))
            .AddInterceptors(provider.GetRequiredService<AuditInterceptor>(), provider.GetRequiredService<SearchChangeInterceptor>()));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
        services.TryAddSingleton<TemplateDefinitionValidator>();
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.TryAddSingleton<AuditInterceptor>();
        services.TryAddSingleton(_ => SecretKeyRing.FromConfiguration(configuration));
        services.TryAddSingleton<SecretProtector>();
        services.TryAddSingleton<IAttachmentStore, DiskAttachmentStore>();
~~~~

with:

~~~~csharp
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.TryAddSingleton<AuditInterceptor>();
        services.TryAddSingleton<SearchChangeInterceptor>();
        services.TryAddSingleton(_ => SecretKeyRing.FromConfiguration(configuration));
        services.TryAddSingleton<SecretProtector>();
        services.TryAddSingleton<IAttachmentStore, DiskAttachmentStore>();
~~~~

In `src/Vitals.Data/VitalsDbContext.cs`, replace:

~~~~csharp
    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
~~~~

with:

~~~~csharp
    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

    /// <summary>Change feed rows added for the next save that have not been saved yet (see <see cref="Search.SearchChangeInterceptor"/>).</summary>
    internal List<SearchChangeEntity> PendingSearchChanges { get; } = [];

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
~~~~

Create `src/Vitals.Data/Search/SearchChangeInterceptor.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>
/// The change feed's writer (sub-project 4 spec 4): every save that changes what search shows adds a
/// <see cref="SearchChangeEntity"/> to the same SaveChanges, so it commits or rolls back with the change itself.
/// <see cref="ServiceCollectionExtensions.AddVitalsData"/> adds it to every context the app creates, as it does the
/// audit interceptor. One row per thing changed per save:
/// <list type="bullet">
/// <item>a system or component created, deleted, or changed in what search reads (name, short description, aliases,
/// type, class, owner, template and version, document, archived, parent component): archive, restore, template
/// upgrade and move included; a review, which changes only review dates, writes none;</item>
/// <item>a knowledge entry created, deleted, or changed in its title, symptoms, cause, solution or tags;</item>
/// <item>an attachment uploaded or deleted, or its text stored (the attachment must be tracked by then, so its record is known).</item>
/// </list>
/// A save that failed and is tried again drops the rows it added before, as the audit does.
/// </summary>
public sealed class SearchChangeInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> RecordProperties = new(StringComparer.Ordinal)
    {
        nameof(RecordEntity.Name), nameof(RecordEntity.ShortDescription), nameof(RecordEntity.Aliases), nameof(RecordEntity.TypeCode),
        nameof(SystemRecord.ClassCode), nameof(RecordEntity.OwnerName), nameof(RecordEntity.OwnerEmail), nameof(RecordEntity.TemplateId),
        nameof(RecordEntity.TemplateVersion), nameof(RecordEntity.Document), nameof(RecordEntity.IsArchived), nameof(ComponentRecord.ParentComponentId),
    };

    private static readonly HashSet<string> EntryProperties = new(StringComparer.Ordinal)
    {
        nameof(KnowledgeEntryEntity.Title), nameof(KnowledgeEntryEntity.Symptoms), nameof(KnowledgeEntryEntity.Cause),
        nameof(KnowledgeEntryEntity.Solution), nameof(KnowledgeEntryEntity.Tags),
    };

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

    private void Capture(DbContext? context)
    {
        if (context is not VitalsDbContext db)
        {
            return;
        }

        // A save that failed and is being retried still holds the rows added for it: drop them and start again.
        foreach (var stale in db.PendingSearchChanges)
        {
            var entry = db.Entry(stale);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }

        db.PendingSearchChanges.Clear();
        db.ChangeTracker.DetectChanges();
        var at = clock.GetUtcNow().UtcDateTime;
        var changes = new Dictionary<(SearchEntityKind, Guid), SearchChangeEntity>();
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList())
        {
            if (Subject(db, entry) is not { } subject)
            {
                continue;
            }

            var change = entry.State switch
            {
                EntityState.Added when entry.Entity is not AttachmentTextEntity => SearchChangeKind.Created,
                EntityState.Deleted when entry.Entity is not AttachmentTextEntity => SearchChangeKind.Deleted,
                _ => SearchChangeKind.Updated,
            };

            // The attachment's own creation or deletion says more than its text's.
            var key = (subject.Kind, subject.Id);
            if (changes.TryGetValue(key, out var existing))
            {
                if (change != SearchChangeKind.Updated)
                {
                    existing.Change = change;
                }

                continue;
            }

            changes[key] = new SearchChangeEntity { EntityKind = subject.Kind, EntityId = subject.Id, RecordId = subject.RecordId, Change = change, At = at };
        }

        foreach (var row in changes.Values)
        {
            db.SearchChanges.Add(row);
            db.PendingSearchChanges.Add(row);
        }
    }

    private static void Saved(DbContext? context)
    {
        if (context is VitalsDbContext db)
        {
            db.PendingSearchChanges.Clear();
        }
    }

    private static (SearchEntityKind Kind, Guid Id, Guid RecordId)? Subject(VitalsDbContext db, EntityEntry entry) => entry.Entity switch
    {
        RecordEntity record when Relevant(entry, RecordProperties) => (SearchEntityKind.Record, record.Id, record.Id),
        KnowledgeEntryEntity knowledge when Relevant(entry, EntryProperties) => (SearchEntityKind.KnowledgeEntry, knowledge.Id, knowledge.RecordId),
        AttachmentEntity attachment => (SearchEntityKind.Attachment, attachment.Id, attachment.RecordId),
        AttachmentTextEntity text => (SearchEntityKind.Attachment, text.AttachmentId, RecordOf(db, text.AttachmentId)),
        _ => null,
    };

    /// <summary>Created and deleted always count; a change only when a property search reads changed.</summary>
    private static bool Relevant(EntityEntry entry, HashSet<string> properties) =>
        entry.State != EntityState.Modified || entry.Properties.Any(p => p.IsModified && properties.Contains(p.Metadata.Name));

    private static Guid RecordOf(VitalsDbContext db, Guid attachmentId) =>
        db.ChangeTracker.Entries<AttachmentEntity>().FirstOrDefault(a => a.Entity.Id == attachmentId)?.Entity.RecordId
        ?? throw new InvalidOperationException($"Attachment {attachmentId} must be loaded before its text is saved: the search feed needs its record.");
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
Passed!  - Failed:     0, Passed:    36, Skipped:     0, Total:    36
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   683, Skipped:     0, Total:   683
Passed!  - Failed:     0, Passed:   772, Skipped:     0, Total:   772
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Data/Search/SearchChangeInterceptor.cs src/Vitals.Data/ServiceCollectionExtensions.cs src/Vitals.Data/VitalsDbContext.cs
git add tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs tests/Vitals.Data.Tests/Support/FailFirstSave.cs tests/Vitals.Data.Tests/Support/RecordTestBase.cs tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs
git commit -q -F - <<'EOF'
feat(data): the search change feed, a row in the same save as every change search shows

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 4: Attachments' text read at upload, and the one-off pass

Decisions 49 and 50. `AttachmentService` reads a stored upload's text with the host's `IAttachmentTextExtractor` and
saves it with the attachment's row (and deletes it with the attachment); `AttachmentTextPass` reads the files that have
no text, each claimed first (and given back if VITALS stops while it is read); the API registers the extractor (`AddVitalsSearch`) and runs the pass once in the
background at startup. `AddVitalsData` doesn't register an extractor (it lives in `Vitals.Search`, which the data layer
doesn't reference): every host that resolves `AttachmentService` registers one, so the test hosts that build the domain
services register the real one too.

**Files:**
- Create: `src/Vitals.Api/Search/AttachmentTextBackfill.cs`, `src/Vitals.Api/Search/SearchSetup.cs`, `src/Vitals.Data/Search/AttachmentTextPass.cs`, `src/Vitals.Data/Search/AttachmentTextRows.cs`
- Modify: `src/Vitals.Api/Program.cs`, `src/Vitals.Api/Vitals.Api.csproj`, `src/Vitals.Data/Attachments/AttachmentService.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Api.Tests/AttachmentTextTests.cs`, `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`, `tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs`, `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, `tests/Vitals.Data.Tests/Support/SeedingHost.cs`, `tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj`, `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, `tests/Vitals.Export.Tests/Support/SampleExports.cs`, `tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
    private AttachmentService Attachments(VitalsDbContext db)
    {
        Storage.AttachmentsPath = _root;
        return new(db, new DiskAttachmentStore(Options.Create(Storage)), Options.Create(Storage), Clock, User, NullLogger<AttachmentService>.Instance);
    }

    private async Task<OperationResult<AttachmentDetails>> UploadAsync(Guid recordId, string? fileName, byte[] content)
~~~~

with:

~~~~csharp
    private AttachmentService Attachments(VitalsDbContext db)
    {
        Storage.AttachmentsPath = _root;
        return new(db, new DiskAttachmentStore(Options.Create(Storage)), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
    }

    private async Task<OperationResult<AttachmentDetails>> UploadAsync(Guid recordId, string? fileName, byte[] content)
~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        await using var db = Context();
        var service = new AttachmentService(db, new UnreadableStore(new DiskAttachmentStore(Options.Create(Storage))), Options.Create(Storage), Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

~~~~

with:

~~~~csharp
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        await using var db = Context();
        var service = new AttachmentService(db, new UnreadableStore(new DiskAttachmentStore(Options.Create(Storage))), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        var log = new TestLogger<AttachmentService>();
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { FailToRead = true, FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), Clock, User, log);

        var error = await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

~~~~

with:

~~~~csharp
        var log = new TestLogger<AttachmentService>();
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { FailToRead = true, FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);

        var error = await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        var log = new TestLogger<AttachmentService>();
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), Clock, User, log);

        var result = await service.UploadAsync(system.Id, "contract.pdf", new MemoryStream(PngBytes));

~~~~

with:

~~~~csharp
        var log = new TestLogger<AttachmentService>();
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);

        var result = await service.UploadAsync(system.Id, "contract.pdf", new MemoryStream(PngBytes));

~~~~

In `tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs`, replace:

~~~~csharp
        using var cancel = new CancellationTokenSource();
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { OnRead = cancel.Cancel };
        var service = new AttachmentService(db, store, Options.Create(Storage), Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes), cancel.Token));

~~~~

with:

~~~~csharp
        using var cancel = new CancellationTokenSource();
        await using var db = Context();
        var store = new FlakyStore(new DiskAttachmentStore(Options.Create(Storage))) { OnRead = cancel.Cancel };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes), cancel.Token));

~~~~

In `tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs`, replace:

~~~~csharp
    }

    private AttachmentService Attachments(VitalsDbContext db, IOptions<StorageOptions> storage) =>
        new(db, new DiskAttachmentStore(storage), storage, Clock, User, NullLogger<AttachmentService>.Instance);
}
~~~~

with:

~~~~csharp
    }

    private AttachmentService Attachments(VitalsDbContext db, IOptions<StorageOptions> storage) =>
        new(db, new DiskAttachmentStore(storage), storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
}
~~~~

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

~~~~csharp
using Vitals.Core;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Search;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Support;

~~~~

with:

~~~~csharp
using Vitals.Core;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Search;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Search;
using Vitals.Data.Templates;
using Vitals.Search.Extraction;

namespace Vitals.Data.Tests.Support;

~~~~

In `tests/Vitals.Data.Tests/Support/RecordTestBase.cs`, replace:

~~~~csharp

    protected static readonly FieldTypeRegistry Registry = FieldTypeRegistry.CreateDefault();

    protected static readonly DateOnly Today = DateOnly.FromDateTime(TestData.Now);

    protected RecordTestBase()
~~~~

with:

~~~~csharp

    protected static readonly FieldTypeRegistry Registry = FieldTypeRegistry.CreateDefault();

    /// <summary>Reads uploads' text for search, as the API's does.</summary>
    protected static readonly IAttachmentTextExtractor TextExtractor = new AttachmentTextExtractor();

    protected static readonly DateOnly Today = DateOnly.FromDateTime(TestData.Now);

    protected RecordTestBase()
~~~~

In `tests/Vitals.Data.Tests/Support/SeedingHost.cs`, replace:

~~~~csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Vitals.Data.Attachments;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Support;

~~~~

with:

~~~~csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Secrets;
using Vitals.Search.Extraction;

namespace Vitals.Data.Tests.Support;

~~~~

In `tests/Vitals.Data.Tests/Support/SeedingHost.cs`, replace:

~~~~csharp
        services.AddSingleton<TimeProvider>(Clock);
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(Logs));
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = _provider.CreateScope();
~~~~

with:

~~~~csharp
        services.AddSingleton<TimeProvider>(Clock);
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(Logs));
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = _provider.CreateScope();
~~~~

In `tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj`, replace:

~~~~xml
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
  </ItemGroup>
</Project>
~~~~

with:

~~~~xml
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Search\Vitals.Search.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
  </ItemGroup>
</Project>
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
~~~~

with:

~~~~csharp
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Users;

namespace Vitals.Data.Tests.Wiring;

~~~~

with:

~~~~csharp
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Users;
using Vitals.Search.Extraction;

namespace Vitals.Data.Tests.Wiring;

~~~~

In `tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs`, replace:

~~~~csharp
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        return new ServiceCollection()
            .AddVitalsData(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
~~~~

with:

~~~~csharp
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        return new ServiceCollection()
            .AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>()
            .AddVitalsData(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
~~~~

In `tests/Vitals.Export.Tests/Support/SampleExports.cs`, replace:

~~~~csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Export;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;

namespace Vitals.Export.Tests.Support;

~~~~

with:

~~~~csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Export;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Export;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Search.Extraction;

namespace Vitals.Export.Tests.Support;

~~~~

In `tests/Vitals.Export.Tests/Support/SampleExports.cs`, replace:

~~~~csharp
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        services.AddSingleton<ICurrentUser>(new ExportingUser());
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
~~~~

with:

~~~~csharp
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        services.AddSingleton<ICurrentUser>(new ExportingUser());
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
~~~~

In `tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj`, replace:

~~~~xml
    <ProjectReference Include="..\..\src\Vitals.Export\Vitals.Export.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
  </ItemGroup>
</Project>
~~~~

with:

~~~~xml
    <ProjectReference Include="..\..\src\Vitals.Export\Vitals.Export.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Search\Vitals.Search.csproj" />
  </ItemGroup>
</Project>
~~~~

Create `tests/Vitals.Api.Tests/AttachmentTextTests.cs`:

~~~~csharp
using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Core.Search;
using Vitals.Data;

namespace Vitals.Api.Tests;

/// <summary>Attachments' text for search through the API (sub-project 4 spec 4a): read at upload, and the one-off pass at startup.</summary>
public class AttachmentTextTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_uploaded_files_text_is_stored_for_search()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var system = await editor.CreateSystemAsync(templates.System);

        var attachment = await UploadAsync(editor, system.Id(), "notes.txt", "Restart the payroll export on hrapp01."u8.ToArray());

        using var scope = factory.Services.CreateScope();
        var text = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AttachmentText.SingleAsync(t => t.AttachmentId == attachment);
        Assert.Equal((1, "Restart the payroll export on hrapp01.", ExtractionStatus.Extracted), (text.Page, text.Text, text.Status));
    }

    [Fact]
    public async Task Files_uploaded_before_search_get_their_text_when_vitals_starts()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            Guid attachment;
            await using (var before = factory.With(database))
            {
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                var system = await editor.CreateSystemAsync(templates.System);
                attachment = await UploadAsync(editor, system.Id(), "notes.txt", "Northwind Bank escalation"u8.ToArray());

                // As if the file came before search: its text was never read.
                using var scope = before.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AttachmentText.Where(t => t.AttachmentId == attachment).ExecuteDeleteAsync();
            }

            await using var after = factory.With(database);
            using var read = after.Services.CreateScope();
            var db = read.ServiceProvider.GetRequiredService<VitalsDbContext>();
            var deadline = DateTime.UtcNow.AddSeconds(15);

            // The pass first claims the file with a row of its own; the text replaces the claim when it has been read.
            while (!await db.AttachmentText.AnyAsync(t => t.AttachmentId == attachment && t.Status == ExtractionStatus.Extracted) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }

            Assert.Equal("Northwind Bank escalation", (await db.AttachmentText.SingleAsync(t => t.AttachmentId == attachment)).Text);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task<Guid> UploadAsync(ApiSession editor, Guid recordId, string fileName, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        using var form = new MultipartFormDataContent { { file, "file", fileName } };
        var response = await editor.Client.PostAsync($"/api/v1/records/{recordId}/attachments", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).Id();
    }
}
~~~~

Create `tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Search;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>
/// Attachments' text for search (sub-project 4 spec 4a and 6): read at upload into the AttachmentText table, a row a
/// page or the reason it wasn't read; deleted with the file; and a one-off pass for files uploaded before.
/// </summary>
public sealed class AttachmentTextTests : RecordTestBase, IDisposable
{
    private readonly IOptions<StorageOptions> _storage = Options.Create(new StorageOptions
    {
        AttachmentsPath = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}"),
    });

    public void Dispose()
    {
        if (Directory.Exists(_storage.Value.AttachmentsPath))
        {
            Directory.Delete(_storage.Value.AttachmentsPath, recursive: true);
        }
    }

    private AttachmentService Attachments(VitalsDbContext db) =>
        new(db, new DiskAttachmentStore(_storage), _storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

    private AttachmentTextPass Pass(VitalsDbContext db) =>
        new(db, new DiskAttachmentStore(_storage), TextExtractor, Clock, NullLogger<AttachmentTextPass>.Instance);

    private async Task<AttachmentDetails> UploadAsync(Guid recordId, string fileName, byte[] content)
    {
        await using var db = Context();
        var result = await Attachments(db).UploadAsync(recordId, fileName, new MemoryStream(content));
        Assert.True(result.IsOk, Describe(result));
        return result.Value;
    }

    private async Task<List<(int Page, string? Name, string? Text, ExtractionStatus Status, string? Reason)>> TextOfAsync(Guid attachmentId)
    {
        await using var db = Database.CreateContext();
        var rows = await db.AttachmentText.AsNoTracking().Where(t => t.AttachmentId == attachmentId).OrderBy(t => t.Page).ToListAsync();
        Assert.All(rows, r => Assert.Equal(TestData.Now, r.ExtractedAt));
        return [.. rows.Select(r => (r.Page, r.Name, r.Text, r.Status, r.Reason))];
    }

    [Fact]
    public async Task An_uploaded_files_text_is_stored_with_it()
    {
        var system = await CreateSystemAsync();

        var attachment = await UploadAsync(system.Id, "notes.txt", "Harbor HR notes\nRestart the payroll export.\n"u8.ToArray());

        Assert.Equal([(1, null, "Harbor HR notes\nRestart the payroll export.", ExtractionStatus.Extracted, null)], await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task A_file_whose_text_is_not_read_is_kept_with_the_reason()
    {
        var system = await CreateSystemAsync();
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];

        var attachment = await UploadAsync(system.Id, "diagram.png", png);

        Assert.Equal(
            [(0, null, null, ExtractionStatus.NotRead, "Pictures aren't read for search (there is no OCR); only the file name is searchable.")],
            await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task A_file_whose_text_cannot_be_read_is_still_kept()
    {
        var system = await CreateSystemAsync();

        var attachment = await UploadAsync(system.Id, "contract.pdf", "%PDF-1.7 not really a PDF"u8.ToArray());

        Assert.Equal(
            [(0, null, null, ExtractionStatus.Failed, "The file couldn't be read (it may be damaged), so only its name is searchable.")],
            await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task Deleting_an_attachment_deletes_its_text()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());

        await using (var db = Context())
        {
            Assert.True((await Attachments(db).DeleteAsync(attachment.Id)).IsOk);
        }

        Assert.Empty(await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task The_pass_reads_the_text_of_files_uploaded_before_search_and_then_finds_nothing_to_do()
    {
        var system = await CreateSystemAsync();
        var first = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        var second = await AddWithoutTextAsync(system.Id, "hosts.csv", "host,ip\nhrapp01,10.20.30.41"u8.ToArray());
        long before;
        await using (var db = Database.CreateContext())
        {
            before = await db.SearchChanges.MaxAsync(c => c.Sequence);
        }

        await using (var db = Context())
        {
            Assert.Equal(2, await Pass(db).RunAsync());
            Assert.Equal(0, await Pass(db).RunAsync());
        }

        Assert.Equal([(1, null, "Harbor HR notes", ExtractionStatus.Extracted, null)], await TextOfAsync(first));
        Assert.Equal([(1, null, "host,ip\nhrapp01,10.20.30.41", ExtractionStatus.Extracted, null)], await TextOfAsync(second));
        // Each file: its claim, then its text.
        await using var read = Database.CreateContext();
        Assert.Equal(
            [
                (first, system.Id, SearchChangeKind.Updated), (first, system.Id, SearchChangeKind.Updated),
                (second, system.Id, SearchChangeKind.Updated), (second, system.Id, SearchChangeKind.Updated),
            ],
            (await read.SearchChanges.Where(c => c.Sequence > before).OrderBy(c => c.Sequence).ToListAsync()).Select(c => (c.EntityId, c.RecordId, c.Change)));
    }

    [Fact]
    public async Task The_pass_records_a_file_missing_from_storage()
    {
        var system = await CreateSystemAsync();
        var missing = await AddWithoutTextAsync(system.Id, "notes.txt", content: null);

        await using (var db = Context())
        {
            Assert.Equal(1, await Pass(db).RunAsync());
        }

        Assert.Equal([(0, null, null, ExtractionStatus.Failed, AttachmentTextPass.MissingFileReason)], await TextOfAsync(missing));
    }

    [Fact]
    public async Task The_pass_leaves_a_file_another_server_claimed_first_and_carries_on()
    {
        var system = await CreateSystemAsync();
        var taken = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        var next = await AddWithoutTextAsync(system.Id, "hosts.csv", "host,ip"u8.ToArray());
        var rival = new BeforeEachSave(async () =>
        {
            await using var other = Database.CreateContext();
            if (!await other.AttachmentText.AnyAsync(t => t.AttachmentId == taken))
            {
                other.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = taken, Page = 0, Status = ExtractionStatus.Failed, Reason = AttachmentTextPass.UnfinishedReason, ExtractedAt = TestData.Now });
                await other.SaveChangesAsync();
            }
        });

        await using (var db = Context(rival))
        {
            Assert.Equal(1, await Pass(db).RunAsync());
        }

        Assert.Equal([(0, null, null, ExtractionStatus.Failed, AttachmentTextPass.UnfinishedReason)], await TextOfAsync(taken));
        Assert.Equal([(1, null, "host,ip", ExtractionStatus.Extracted, null)], await TextOfAsync(next));
    }

    [Fact]
    public async Task A_file_whose_reading_never_finished_is_not_read_again()
    {
        var system = await CreateSystemAsync();
        var stuck = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        await using (var db = Database.CreateContext())
        {
            db.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = stuck, Page = 0, Status = ExtractionStatus.Failed, Reason = AttachmentTextPass.UnfinishedReason, ExtractedAt = TestData.Now });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            Assert.Equal(0, await Pass(db).RunAsync());
        }

        Assert.Equal([(0, null, null, ExtractionStatus.Failed, AttachmentTextPass.UnfinishedReason)], await TextOfAsync(stuck));
    }

    [Fact]
    public async Task A_file_left_busy_at_upload_is_read_by_the_next_pass()
    {
        var system = await CreateSystemAsync();
        var busy = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        await using (var db = Database.CreateContext())
        {
            db.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = busy, Page = 0, Status = ExtractionStatus.Busy, Reason = "Busy", ExtractedAt = TestData.Now });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            Assert.Equal(1, await Pass(db).RunAsync());
        }

        Assert.Equal([(1, null, "Harbor HR notes", ExtractionStatus.Extracted, null)], await TextOfAsync(busy));
    }

    [Fact]
    public async Task Stopping_while_a_file_is_read_gives_its_claim_back()
    {
        var system = await CreateSystemAsync();
        var file = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        using var stopping = new CancellationTokenSource();

        await using (var db = Context())
        {
            var pass = new AttachmentTextPass(db, new DiskAttachmentStore(_storage), new StopsVitals(stopping), Clock, NullLogger<AttachmentTextPass>.Instance);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pass.RunAsync(stopping.Token));
        }

        Assert.Empty(await TextOfAsync(file));
    }

    /// <summary>An extractor during which VITALS is told to stop.</summary>
    private sealed class StopsVitals(CancellationTokenSource stopping) : IAttachmentTextExtractor
    {
        public Task<ExtractedText> ExtractAsync(string extension, Stream content, CancellationToken cancellationToken = default)
        {
            stopping.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ExtractedText.NotRead("never"));
        }
    }

    /// <summary>An attachment as one uploaded before search existed: its file stored, its row saved, no text.</summary>
    private async Task<Guid> AddWithoutTextAsync(Guid recordId, string fileName, byte[]? content)
    {
        var store = new DiskAttachmentStore(_storage);
        var stored = content is null ? null : await store.SaveAsync(new MemoryStream(content), _storage.Value.MaxAttachmentBytes, CancellationToken.None);
        await using var db = Context();
        var attachment = new AttachmentEntity
        {
            RecordId = recordId,
            FileName = fileName,
            ContentType = "text/plain",
            SizeBytes = content?.Length ?? 1,
            Sha256 = stored?.Sha256 ?? new string('0', 64),
            StoragePath = stored?.StoragePath ?? Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now.AddDays(-30),
            UploadedBy = "Test",
        };
        db.Attachments.Add(attachment);
        await db.SaveChangesAsync();
        return attachment.Id;
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'AttachmentTextPass' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: Text at upload, the pass, and the API's registration**

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;
using Vitals.Export;
~~~~

with:

~~~~csharp
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Api.Users;
using Vitals.Core;
using Vitals.Export;
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.AddVitalsAuth();
builder.AddVitalsDatabase();
builder.AddVitalsStorage();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddVitalsOpenApi();
~~~~

with:

~~~~csharp
builder.AddVitalsAuth();
builder.AddVitalsDatabase();
builder.AddVitalsStorage();
builder.AddVitalsSearch();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(VitalsJson.CreateEnumConverter()));
builder.Services.AddVitalsOpenApi();
~~~~

In `src/Vitals.Api/Vitals.Api.csproj`, replace:

~~~~xml
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\Vitals.Export\Vitals.Export.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
~~~~

with:

~~~~xml
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\Vitals.Export\Vitals.Export.csproj" />
    <ProjectReference Include="..\Vitals.Search\Vitals.Search.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Attachments;

~~~~

with:

~~~~csharp
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Core.Records;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Search;

namespace Vitals.Data.Attachments;

~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
/// <summary>
/// Files attached to a system or component (spec 4.5). An upload is checked before it is kept: an allowed extension, the
/// size limit, and content that matches the extension. The content type comes from the extension, never from the
/// upload. The file is stored under a generated name, then its row is saved (and audited); if that save fails the file
/// is removed again. Archived records are read-only: their attachments can be listed and downloaded, not added or
/// deleted. None of this touches the record itself (its stamp, UpdatedAt and archive batch stay as they are).
/// </summary>
public sealed class AttachmentService(
    VitalsDbContext db,
    IAttachmentStore store,
    IOptions<StorageOptions> options,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<AttachmentService> logger)
~~~~

with:

~~~~csharp
/// <summary>
/// Files attached to a system or component (spec 4.5). An upload is checked before it is kept: an allowed extension, the
/// size limit, and content that matches the extension. The content type comes from the extension, never from the
/// upload. The file is stored under a generated name, its text is read for search (sub-project 4 spec 4a: a row a page
/// in AttachmentText, or the reason it wasn't read; a file whose text can't be read is still kept), then its row and
/// its text are saved together (and audited); if that save fails the file is removed again. Deleting an attachment
/// deletes its text with it. Archived records are read-only: their attachments can be listed and downloaded, not added
/// or deleted. None of this touches the record itself (its stamp, UpdatedAt and archive batch stay as they are).
/// </summary>
public sealed class AttachmentService(
    VitalsDbContext db,
    IAttachmentStore store,
    IOptions<StorageOptions> options,
    IAttachmentTextExtractor extractor,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<AttachmentService> logger)
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
                return OperationResult<AttachmentDetails>.Invalid(FilePath, refusal);
            }

            attachment = new AttachmentEntity
            {
                RecordId = recordId,
~~~~

with:

~~~~csharp
                return OperationResult<AttachmentDetails>.Invalid(FilePath, refusal);
            }

            var text = await ReadTextAsync(stored.StoragePath, extension, cancellationToken);
            var now = clock.GetUtcNow().UtcDateTime;
            attachment = new AttachmentEntity
            {
                RecordId = recordId,
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
                SizeBytes = stored.SizeBytes,
                Sha256 = stored.Sha256,
                StoragePath = stored.StoragePath,
                UploadedAt = clock.GetUtcNow().UtcDateTime,
                UploadedBy = UserStamp.Name(user),
            };
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
~~~~

with:

~~~~csharp
                SizeBytes = stored.SizeBytes,
                Sha256 = stored.Sha256,
                StoragePath = stored.StoragePath,
                UploadedAt = now,
                UploadedBy = UserStamp.Name(user),
            };
            db.Attachments.Add(attachment);
            db.AttachmentText.AddRange(AttachmentTextRows.For(attachment.Id, text, now));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
            return OperationResult<Guid>.Conflict(InUseMessage);
        }

        db.Attachments.Remove(attachment);
        try
        {
~~~~

with:

~~~~csharp
            return OperationResult<Guid>.Conflict(InUseMessage);
        }

        db.AttachmentText.RemoveRange(await db.AttachmentText.Where(t => t.AttachmentId == id).ToListAsync(cancellationToken));
        db.Attachments.Remove(attachment);
        try
        {
~~~~

In `src/Vitals.Data/Attachments/AttachmentService.cs`, replace:

~~~~csharp
        return OperationResult<Guid>.Ok(id);
    }

    /// <summary>
    /// Removes a file that must not be kept. A failure is logged and swallowed: it must not replace the refusal or the
    /// error that made the file unwanted.
~~~~

with:

~~~~csharp
        return OperationResult<Guid>.Ok(id);
    }

    /// <summary>
    /// The text of a stored file, for search. Reading it never stops an upload: anything but a cancelled request that
    /// goes wrong is logged and kept as the reason the file's text isn't searchable.
    /// </summary>
    private async Task<ExtractedText> ReadTextAsync(string storagePath, string extension, CancellationToken cancellationToken)
    {
        await using var content = store.OpenRead(storagePath) ?? throw new IOException("A file that was just stored could not be read back.");
        try
        {
            return await extractor.ExtractAsync(extension, content, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The text of an uploaded .{Extension} file could not be read for search.", extension);
            return ExtractedText.Failed("The file couldn't be read (it may be damaged), so only its name is searchable.");
        }
    }

    /// <summary>
    /// Removes a file that must not be kept. A failure is logged and swallowed: it must not replace the refusal or the
    /// error that made the file unwanted.
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored on disk
    /// as <see cref="StorageOptions"/> says; the API binds those options from the Storage section and checks them at startup.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
    /// Domain services are scoped, so the services of one request share one DbContext. Logging is added if the host has
~~~~

with:

~~~~csharp
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored on disk
    /// as <see cref="StorageOptions"/> says; the API binds those options from the Storage section and checks them at startup.
    /// The host registers the <see cref="Core.Search.IAttachmentTextExtractor"/> that reads uploads' text for search.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
    /// Domain services are scoped, so the services of one request share one DbContext. Logging is added if the host has
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<AttachmentTextPass>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

Create `src/Vitals.Api/Search/AttachmentTextBackfill.cs`:

~~~~csharp
using Vitals.Data.Search;

namespace Vitals.Api.Search;

/// <summary>
/// Runs the one-off pass over attachments uploaded before search existed (sub-project 4 spec 4a), once, in the
/// background after startup (<see cref="AttachmentTextPass"/>). Once every attachment has its text it finds nothing to
/// do. A pass that fails is logged and runs again at the next start.
/// </summary>
public sealed class AttachmentTextBackfill(IServiceScopeFactory scopes, ILogger<AttachmentTextBackfill> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<AttachmentTextPass>().RunAsync(stoppingToken) is > 0 and var read)
            {
                logger.LogInformation("Read the text of {Count} attachments uploaded before search, for search.", read);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping: the rest is read at the next start.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The text of attachments uploaded before search could not be read; it is tried again at the next start.");
        }
    }
}
~~~~

Create `src/Vitals.Api/Search/SearchSetup.cs`:

~~~~csharp
using Vitals.Api.Hosting;
using Vitals.Core.Search;
using Vitals.Search.Extraction;

namespace Vitals.Api.Search;

/// <summary>Search (sub-project 4): attachments' text read at upload with the extractors, and the one-off pass over older files.</summary>
public static class SearchSetup
{
    public static WebApplicationBuilder AddVitalsSearch(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        if (!BuildTimeDocument.IsGenerating)
        {
            builder.Services.AddHostedService<AttachmentTextBackfill>();
        }

        return builder;
    }
}
~~~~

Create `src/Vitals.Data/Search/AttachmentTextPass.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>
/// The one-off pass over attachments uploaded before search existed (sub-project 4 spec 4a, "Existing attachments"):
/// it reads the text of every attachment that has no AttachmentText rows (or only a Busy one: VITALS was reading two
/// other files when it was uploaded), oldest first, one at a time. Each file is
/// first claimed with a row that says reading didn't finish (Failed, <see cref="UnfinishedReason"/>), committed on its
/// own: another server running the same pass can't claim it too, and a file whose reading stops VITALS (or never
/// ends) isn't read again at every start; stopping VITALS while a file is read gives the claim back. The text then
/// replaces the claim, in one save with its change feed row, so
/// the index picks it up. A file missing from storage is recorded as Failed with the reason. The attachment deleted
/// meanwhile makes that one save fail, and the pass goes on. Once every attachment has text it finds nothing to do,
/// so running it at every start costs one query.
/// </summary>
public sealed class AttachmentTextPass(
    VitalsDbContext db,
    IAttachmentStore store,
    IAttachmentTextExtractor extractor,
    TimeProvider clock,
    ILogger<AttachmentTextPass> logger)
{
    public const string MissingFileReason = "The file is missing from storage, so its text isn't searchable.";

    public const string UnopenedFileReason = "The file couldn't be opened, so its text isn't searchable.";

    public const string UnfinishedReason = "Reading it didn't finish, so only its name is searchable.";

    /// <summary>Reads the text of every attachment that has none. Returns how many it stored.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var ids = await db.Attachments
            .AsNoTracking()
            .Where(a => !db.AttachmentText.Any(t => t.AttachmentId == a.Id && t.Status != ExtractionStatus.Busy))
            .OrderBy(a => a.UploadedAt)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        var stored = 0;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
            var rows = await db.AttachmentText.Where(t => t.AttachmentId == id).ToListAsync(cancellationToken);
            if (attachment is null || rows.Any(t => t.Status != ExtractionStatus.Busy))
            {
                continue;
            }

            // A file left Busy (VITALS was reading two others when it came) is claimed by its own row.
            var busy = rows.SingleOrDefault();
            var claim = busy ?? new AttachmentTextEntity { AttachmentId = id, Page = 0 };
            (claim.Status, claim.Reason, claim.ExtractedAt) = (ExtractionStatus.Failed, UnfinishedReason, clock.GetUtcNow().UtcDateTime);
            if (busy is null)
            {
                db.AttachmentText.Add(claim);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                logger.LogInformation(ex, "Attachment {AttachmentId} is being read by another server, or was deleted.", id);
                continue;
            }

            ExtractedText text;
            try
            {
                text = await ReadAsync(attachment, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // VITALS is stopping: give the file back, so the next start reads it.
                db.AttachmentText.Remove(claim);
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            var pages = AttachmentTextRows.For(attachment.Id, text, clock.GetUtcNow().UtcDateTime).ToList();
            if (pages.SingleOrDefault(r => r.Page == 0) is { } whole)
            {
                (claim.Status, claim.Reason, claim.ExtractedAt) = (whole.Status, whole.Reason, whole.ExtractedAt);
            }
            else
            {
                db.AttachmentText.Remove(claim);
                db.AttachmentText.AddRange(pages);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                stored++;
            }
            catch (DbUpdateException ex)
            {
                logger.LogInformation(ex, "The text of attachment {AttachmentId} was not stored: the attachment was deleted meanwhile.", id);
            }
        }

        db.ChangeTracker.Clear();
        return stored;
    }

    private async Task<ExtractedText> ReadAsync(AttachmentEntity attachment, CancellationToken cancellationToken)
    {
        Stream? opened;
        try
        {
            opened = store.OpenRead(attachment.StoragePath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file of attachment {AttachmentId} could not be opened, so its text can't be read.", attachment.Id);
            return ExtractedText.Failed(UnopenedFileReason);
        }

        await using var content = opened;
        if (content is null)
        {
            logger.LogWarning("The file of attachment {AttachmentId} ({StoragePath}) is missing from storage, so its text can't be read.", attachment.Id, attachment.StoragePath);
            return ExtractedText.Failed(MissingFileReason);
        }

        try
        {
            return await extractor.ExtractAsync(FileTypes.ExtensionOf(attachment.FileName), content, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The text of attachment {AttachmentId} could not be read for search.", attachment.Id);
            return ExtractedText.Failed("The file couldn't be read (it may be damaged), so only its name is searchable.");
        }
    }
}
~~~~

Create `src/Vitals.Data/Search/AttachmentTextRows.cs`:

~~~~csharp
using Vitals.Core.Search;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>An attachment's text as rows of the AttachmentText table: a row a page, or one row (page 0) with the reason when there are none.</summary>
public static class AttachmentTextRows
{
    public static IEnumerable<AttachmentTextEntity> For(Guid attachmentId, ExtractedText text, DateTime at)
    {
        ArgumentNullException.ThrowIfNull(text);
        var reason = text.Reason is null ? null : Text.Truncate(text.Reason, ColumnLengths.ShortDescription);
        var pages = text.Pages.DistinctBy(p => p.Number).Where(p => p.Number > 0).ToList();
        if (pages.Count == 0)
        {
            yield return new AttachmentTextEntity { AttachmentId = attachmentId, Page = 0, Status = text.Status, Reason = reason, ExtractedAt = at };
            yield break;
        }

        foreach (var page in pages)
        {
            yield return new AttachmentTextEntity
            {
                AttachmentId = attachmentId,
                Page = page.Number,
                Name = page.Name is null ? null : Text.Truncate(page.Name, ColumnLengths.Label),
                Text = page.Text,
                Status = text.Status,
                Reason = reason,
                ExtractedAt = at,
            };
        }
    }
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
Passed!  - Failed:     0, Passed:    36, Skipped:     0, Total:    36
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   693, Skipped:     0, Total:   693
Passed!  - Failed:     0, Passed:   774, Skipped:     0, Total:   774
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Api/Program.cs src/Vitals.Api/Search/AttachmentTextBackfill.cs src/Vitals.Api/Search/SearchSetup.cs src/Vitals.Api/Vitals.Api.csproj src/Vitals.Data/Attachments/AttachmentService.cs src/Vitals.Data/Search/AttachmentTextPass.cs src/Vitals.Data/Search/AttachmentTextRows.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Api.Tests/AttachmentTextTests.cs tests/Vitals.Data.Tests/Attachments/AttachmentServiceTests.cs tests/Vitals.Data.Tests/Search/AttachmentTextTests.cs tests/Vitals.Data.Tests/Search/ChangeFeedTests.cs tests/Vitals.Data.Tests/Support/RecordTestBase.cs tests/Vitals.Data.Tests/Support/SeedingHost.cs tests/Vitals.Data.Tests/Vitals.Data.Tests.csproj tests/Vitals.Data.Tests/Wiring/DomainServiceRegistrationTests.cs tests/Vitals.Export.Tests/Support/SampleExports.cs tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj
git commit -q -F - <<'EOF'
feat(data,api): attachments' text read at upload into AttachmentText; a one-off pass reads the files uploaded before

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 5: What is indexed: a system's documents from the database

Decision 56. `SearchDocument` and `ExactTerms` in Core; `ListFieldType.ItemsOf` so a list's items are indexed one by
one; `SearchDocumentSource`, which reads systems with their components, knowledge entries, attachments and attachment
text, and makes their documents from each field type's `GetSearchText` and `GetIndexTerms`. Secret values are never
read. A record whose values can't be read is still found by its name (and logged), so one bad row never stops indexing.

**Files:**
- Create: `src/Vitals.Core/Search/ExactTerms.cs`, `src/Vitals.Core/Search/SearchDocument.cs`, `src/Vitals.Data/Search/SearchDocumentSource.cs`
- Modify: `src/Vitals.Core/Fields/Types/ListFieldType.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Core.Tests/Fields/Types/RepeatingTypesTests.cs`, `tests/Vitals.Core.Tests/Search/ExactTermsTests.cs`, `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Core.Tests/Fields/Types/RepeatingTypesTests.cs`, replace:

~~~~csharp
    private readonly IFieldType _type = F.Registry.Get("list");
    private readonly FieldDefinition _servers = F.Def("list", """{"itemType":"server"}""", key: "environments");

    [Fact]
    public void Items_are_normalized_and_empty_items_dropped()
    {
~~~~

with:

~~~~csharp
    private readonly IFieldType _type = F.Registry.Get("list");
    private readonly FieldDefinition _servers = F.Def("list", """{"itemType":"server"}""", key: "environments");

    [Fact]
    public void A_lists_items_come_one_by_one_with_their_type_and_definition()
    {
        var list = Assert.IsType<ListFieldType>(_type);
        var value = _type.Normalize(F.J("""[{"host":"hrapp01"},{"host":"hrdb01"}]"""), _servers);

        var items = list.ItemsOf(value, _servers).ToList();

        Assert.Equal(["hrapp01", "hrdb01"], items.Select(i => i.Value!["host"]!.GetValue<string>()));
        Assert.All(items, i => Assert.Equal(("server", "server", "environments"), (i.Type.Key, i.Definition.Type, i.Definition.Key)));
        Assert.Empty(list.ItemsOf(F.J("\"not a list\""), _servers));
        Assert.Empty(list.ItemsOf(value, F.Def("list", """{"itemType":"hologram"}""")));
    }

    [Fact]
    public void Items_are_normalized_and_empty_items_dropped()
    {
~~~~

Create `tests/Vitals.Core.Tests/Search/ExactTermsTests.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Core.Tests.Search;

/// <summary>Exact terms are written the same way when indexed and when read from a query (sub-project 4 spec 4a).</summary>
public class ExactTermsTests
{
    [Theory]
    [InlineData("SQLCLUS01-N1.riverton.example.", "host:sqlclus01-n1.riverton.example")]
    [InlineData("10.020.30.4", "ip:10.20.30.4")]
    [InlineData("FE80:0:0::1", "ip:fe80::1")]
    public void Hosts_and_addresses_are_written_one_way(string written, string term)
    {
        Assert.Contains(term, ExactTerms.Of(written).Select(t => t.Term));
    }

    [Theory]
    [InlineData("KB-0031")]
    [InlineData("kb31")]
    [InlineData("Kb-31")]
    public void Knowledge_numbers_are_recognised_however_they_are_typed(string written)
    {
        Assert.Contains(ExactTerms.Knowledge(31), ExactTerms.Of(written));
        Assert.Equal(new ExactTerm("kb:31", "KB number"), ExactTerms.Knowledge(31));
    }

    [Theory]
    [InlineData("3A:7F:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:01:02")]
    [InlineData("3a7f00112233445566778899aabbccddeeff0102")]
    public void Thumbprints_are_recognised_with_or_without_separators(string written)
    {
        Assert.Contains(new ExactTerm("thumb:3a7f00112233445566778899aabbccddeeff0102", "Thumbprint"), ExactTerms.Of(written));
    }

    [Fact]
    public void A_plain_word_is_only_a_host_name_and_an_external_id()
    {
        Assert.Equal(
            [new ExactTerm("host:harbor", "Host name"), new ExactTerm("ext:harbor", "External ID")],
            ExactTerms.Of("Harbor"));
        Assert.Equal([new ExactTerm("ext:c#", "External ID")], ExactTerms.Of("C#"));
        Assert.Null(ExactTerms.Thumbprint("not a thumbprint"));
    }
}
~~~~

Create `tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Search;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>What is indexed (sub-project 4 spec 4a): records, field values and list items, knowledge entries and attachments' pages.</summary>
public sealed class SearchDocumentSourceTests : RecordTestBase
{
    private const string Thumbprint = "3A:7F:00:11:22:33:44:55:66:77:88:99:AA:BB:CC:DD:EE:FF:01:02";

    private static readonly string HarborValues = $$"""
        {
          "vendorName": "Northwind Payroll Services",
          "longDescription": "<p>Harbor HR runs payroll for <strong>Riverton County</strong>.</p>",
          "environments": [
            { "host": "hrapp01.riverton.example", "aliases": ["hr.riverton.example"], "ips": ["10.20.30.41"], "role": "Application", "environment": "Production" },
            { "host": "hrapp-dev.riverton.example", "environment": "Development" }
          ],
          "certificates": [ { "subject": "CN=hr.riverton.example", "issuer": "Riverton CA", "thumbprint": "{{Thumbprint}}", "expiresOn": "2027-01-01" } ]
        }
        """;

    private async Task<IReadOnlyList<SearchDocument>> DocumentsAsync(params Guid[] systems)
    {
        await using var db = Database.CreateContext();
        return await new SearchDocumentSource(db, Registry, NullLogger<SearchDocumentSource>.Instance).ForSystemsAsync(systems);
    }

    [Fact]
    public async Task A_system_is_indexed_by_its_name_aliases_short_description_and_owner()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: HarborValues) with
        {
            Aliases = ["HHR", "Harbor"],
            ShortDescription = "Payroll and HR for county staff",
            OwnerName = "Dana Whitfield",
        });

        var document = Assert.Single(await DocumentsAsync(system.Id), d => d.Kind == SearchHitKind.System);

        Assert.Equal(($"record:{system.Id}", "Harbor HR"), (document.Id, document.Title));
        Assert.Equal(
            [
                new SearchPart(SearchPartKind.SystemName, "Name", "Harbor HR"),
                new SearchPart(SearchPartKind.SystemName, "Alias", "HHR"),
                new SearchPart(SearchPartKind.SystemName, "Alias", "Harbor"),
                new SearchPart(SearchPartKind.Short, "Short description", "Payroll and HR for county staff"),
                new SearchPart(SearchPartKind.Short, "Owner", "Dana Whitfield"),
            ],
            document.Parts);
        Assert.Equal(["development", "production"], document.Record.Environments);
        Assert.Equal(
            new SearchRecord(system.Id, "Harbor HR", true, system.Id, "Harbor HR", null, null, "vended", "a", SystemTemplateId, "Dana Whitfield", document.Record.Environments, false),
            document.Record);
    }

    [Fact]
    public async Task A_component_carries_its_systems_name_type_and_class_and_ranks_as_a_component()
    {
        var system = await CreateSystemAsync(SystemInput(classCode: "B"));
        var parent = await CreateComponentAsync(system.Id, ComponentInput("Interfaces"));
        var component = await CreateComponentAsync(system.Id, ComponentInput("Payroll export feed", parentComponentId: parent.Id));

        var document = Assert.Single(await DocumentsAsync(system.Id), d => d.Id == $"record:{component.Id}");

        Assert.Equal(SearchHitKind.Component, document.Kind);
        Assert.Equal([new SearchPart(SearchPartKind.ComponentName, "Name", "Payroll export feed")], document.Parts);
        Assert.Equal(
            (component.Id, false, system.Id, "Harbor HR", (Guid?)parent.Id, "Interfaces", "vended", "b"),
            (document.Record.Id, document.Record.IsSystem, document.Record.SystemId, document.Record.SystemName, document.Record.ParentComponentId, document.Record.ParentComponentName, document.Record.TypeCode, document.Record.ClassCode));
    }

    [Fact]
    public async Task Field_values_are_indexed_one_by_one_and_a_lists_items_each_with_their_exact_terms()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: HarborValues));

        var documents = (await DocumentsAsync(system.Id)).Where(d => d.Kind == SearchHitKind.Field).ToList();

        var vendor = Assert.Single(documents, d => d.Field!.Key == "vendorName");
        Assert.Equal(($"field:{system.Id}:vendorName", "Vendor name"), (vendor.Id, vendor.Title));
        Assert.Equal([new SearchPart(SearchPartKind.Short, "In Vendor name", "Northwind Payroll Services")], vendor.Parts);
        Assert.Equal(new SearchFieldInfo("vendorName", "Vendor name", "Vendor", "text", null, null), vendor.Field);

        var description = Assert.Single(documents, d => d.Field!.Key == "longDescription");
        Assert.Equal(SearchPartKind.Long, Assert.Single(description.Parts).Kind);
        Assert.Contains("Riverton County", description.Parts[0].Text, StringComparison.Ordinal);

        var servers = documents.Where(d => d.Field!.Key == "environments").ToList();
        Assert.Equal(["hrapp01.riverton.example", "hrapp-dev.riverton.example"], servers.Select(s => s.Title));
        Assert.Equal(("Servers", "Environments", "server"), (servers[0].Field!.Label, servers[0].Field!.Section, servers[0].Field!.Type));
        Assert.NotNull(servers[0].Field!.ItemId);
        Assert.Equal(
            [ExactTerms.Host("hrapp01.riverton.example"), ExactTerms.Host("hr.riverton.example"), ExactTerms.Ip("10.20.30.41")],
            servers[0].Exact);
        Assert.Contains(new SearchPart(SearchPartKind.Short, "In Servers", "Application"), servers[0].Parts);

        var certificate = Assert.Single(documents, d => d.Field!.Key == "certificates");
        Assert.Equal("CN=hr.riverton.example", certificate.Title);
        Assert.Contains(ExactTerms.Thumbprint(Thumbprint), certificate.Exact);
    }

    [Fact]
    public async Task A_secret_is_indexed_by_what_every_reader_sees_and_never_its_value()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "usedBy": "Payroll export feed", "location": "kv/apps/harbor/sftp", "owner": "Dana Whitfield" } ] }
            """));
        await using (var db = Context())
        {
            var record = await db.Records.SingleAsync(r => r.Id == component.Id);
            var secretId = Core.Records.RecordDocument.FromJson(record.Document).Values["secrets"]![0]!["id"]!.GetValue<string>();
            db.SecretValues.Add(new SecretValueEntity
            {
                RecordId = component.Id,
                FieldKey = "secrets",
                ItemId = Guid.Parse(secretId),
                Ciphertext = "S3cret-Value-Never-Indexed"u8.ToArray(),
                Nonce = new byte[12],
                Tag = new byte[16],
                KeyId = "k1",
                UpdatedAt = TestData.Now,
                UpdatedBy = "Test",
            });
            await db.SaveChangesAsync();
        }

        var documents = await DocumentsAsync(system.Id);

        var secret = Assert.Single(documents, d => d.Field?.Key == "secrets");
        Assert.Equal(("svc_harbor_sftp", "secret"), (secret.Title, secret.Field!.Type));
        Assert.Equal(["svc_harbor_sftp", "Payroll export feed", "kv/apps/harbor/sftp"], secret.Parts.Select(p => p.Text));
        Assert.DoesNotContain(documents, d => System.Text.Json.JsonSerializer.Serialize(d).Contains("S3cret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_knowledge_entry_is_indexed_by_its_title_tags_text_and_number()
    {
        var system = await CreateSystemAsync();
        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new()
            {
                Title = "Payroll export fails with SFTP timeout",
                Symptoms = "<p>The nightly export logs <em>Connection timed out</em> at 02:00.</p>",
                Cause = "<p>A firewall rule was reset.</p>",
                Solution = "<p>Restore rule RIV-HR-SFTP.</p>",
                Tags = ["payroll", "sftp"],
            })).Value!;
        }

        var document = Assert.Single(await DocumentsAsync(system.Id), d => d.Kind == SearchHitKind.KnowledgeEntry);

        Assert.Equal(($"kb:{entry.Id}", "Payroll export fails with SFTP timeout"), (document.Id, document.Title));
        Assert.Equal(new SearchKnowledgeInfo(entry.Id, entry.Number, entry.DisplayNumber, entry.Title), document.Knowledge);
        Assert.Equal([ExactTerms.Knowledge(entry.Number)], document.Exact);
        Assert.Equal(
            [
                (SearchPartKind.KnowledgeTitle, "KB title", "Payroll export fails with SFTP timeout"),
                (SearchPartKind.Short, "Tags", "payroll, sftp"),
                (SearchPartKind.Long, "In symptoms", "The nightly export logs Connection timed out at 02:00."),
                (SearchPartKind.Long, "In cause", "A firewall rule was reset."),
                (SearchPartKind.Long, "In solution", "Restore rule RIV-HR-SFTP."),
            ],
            document.Parts.Select(p => (p.Kind, p.Reason, p.Text.Trim())));
    }

    [Fact]
    public async Task An_attachment_is_indexed_by_its_name_and_each_page_sheet_or_slide()
    {
        var system = await CreateSystemAsync();
        var runbook = await AddAttachmentAsync(system.Id, "runbook.pdf", (1, null, "Restart the export"), (2, null, "Escalate to Northwind"));
        var servers = await AddAttachmentAsync(system.Id, "servers.xlsx", (1, "Servers", "hrapp01"));
        var picture = await AddAttachmentAsync(system.Id, "diagram.png", (0, null, null));

        var documents = (await DocumentsAsync(system.Id)).Where(d => d.Kind == SearchHitKind.Attachment).ToList();

        Assert.Equal(
            [
                ($"file:{runbook}", "File name", "runbook.pdf", 0),
                ($"file:{runbook}:1", "In runbook.pdf, page 1", "Restart the export", 1),
                ($"file:{runbook}:2", "In runbook.pdf, page 2", "Escalate to Northwind", 2),
                ($"file:{servers}", "File name", "servers.xlsx", 0),
                ($"file:{servers}:1", "In servers.xlsx, sheet Servers", "hrapp01", 1),
                ($"file:{picture}", "File name", "diagram.png", 0),
            ],
            documents.Select(d => (d.Id, Assert.Single(d.Parts).Reason, d.Parts[0].Text, d.Attachment!.Page)));
        Assert.All(documents, d => Assert.Equal(d.Attachment!.FileName, d.Title));
    }

    [Fact]
    public async Task Archived_records_are_indexed_as_archived_and_records_lead_to_their_systems()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);
        var other = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using var read = Database.CreateContext();
        var source = new SearchDocumentSource(read, Registry, NullLogger<SearchDocumentSource>.Instance);
        Assert.All(await source.ForSystemsAsync([system.Id]), d => Assert.True(d.Record.IsArchived));
        Assert.Equal(new[] { system.Id, other.Id }.Order(), await source.SystemIdsAsync());
        Assert.Equal([system.Id], await source.SystemsOfAsync([component.Id, system.Id]));
        Assert.Empty(await source.ForSystemsAsync([Guid.NewGuid()]));
    }

    [Fact]
    public async Task A_record_whose_values_cannot_be_read_is_still_found_by_its_name_and_logged()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: HarborValues));
        var other = await CreateSystemAsync(SystemInput("Riverton ERP", valuesJson: """{ "vendorName": "Contoso" }"""));
        await using (var db = Database.CreateContext())
        {
            await db.Records.Where(r => r.Id == system.Id).ExecuteUpdateAsync(u => u.SetProperty(r => r.Document, "{ not json"));
        }

        var log = new TestLogger<SearchDocumentSource>();
        await using var read = Database.CreateContext();
        var documents = await new SearchDocumentSource(read, Registry, log).ForSystemsAsync([system.Id, other.Id]);

        Assert.Equal([$"record:{system.Id}"], documents.Where(d => d.Record.Id == system.Id).Select(d => d.Id));
        Assert.Contains(documents, d => d.Field?.Key == "vendorName" && d.Record.Id == other.Id);
        Assert.Single(log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains(system.Id.ToString(), StringComparison.Ordinal));
    }

    private async Task<Guid> AddAttachmentAsync(Guid recordId, string fileName, params (int Page, string? Name, string? Text)[] pages)
    {
        await using var db = Context();
        var attachment = new AttachmentEntity
        {
            RecordId = recordId,
            FileName = fileName,
            ContentType = "application/octet-stream",
            SizeBytes = 1,
            Sha256 = new string('0', 64),
            StoragePath = Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now,
            UploadedBy = "Test",
        };
        db.Attachments.Add(attachment);
        db.AttachmentText.AddRange(pages.Select(p => new AttachmentTextEntity
        {
            AttachmentId = attachment.Id,
            Page = p.Page,
            Name = p.Name,
            Text = p.Text,
            Status = p.Text is null ? Core.Search.ExtractionStatus.NotRead : Core.Search.ExtractionStatus.Extracted,
            ExtractedAt = TestData.Now,
        }));
        await db.SaveChangesAsync();
        return attachment.Id;
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'ExactTerms' does not exist in the current context 
error CS0246: The type or namespace name 'ExactTerm' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchDocument' could not be found (are you missing a using directive or an assembly reference?) 
error CS1061: 'ListFieldType' does not contain a definition for 'ItemsOf' and no accessible extension method 'ItemsOf' accepting a first argument of type 'ListFieldType' could be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The documents**

In `src/Vitals.Core/Fields/Types/ListFieldType.cs`, replace:

~~~~csharp
    /// <summary>The type of the list's items, or null when it is missing, unknown to this build, or not allowed in a list.</summary>
    public IFieldType? ItemTypeOf(FieldDefinition definition) => Item(definition)?.Type;

    /// <summary>An unregistered item type makes the list read-only; a missing, list or table item type is a configuration error instead.</summary>
    public override bool Understands(FieldDefinition definition) => !HasUnknownItemType(definition);

~~~~

with:

~~~~csharp
    /// <summary>The type of the list's items, or null when it is missing, unknown to this build, or not allowed in a list.</summary>
    public IFieldType? ItemTypeOf(FieldDefinition definition) => Item(definition)?.Type;

    /// <summary>
    /// Each item of a list value with its type and its definition (search indexes a list's items one by one); none when
    /// the value isn't a list or the item type isn't usable.
    /// </summary>
    public IEnumerable<(JsonNode? Value, IFieldType Type, FieldDefinition Definition)> ItemsOf(JsonNode? value, FieldDefinition definition) =>
        value is JsonArray array && Item(definition) is { } item
            ? array.Select(element => (element, item.Type, item.Definition))
            : [];

    /// <summary>An unregistered item type makes the list read-only; a missing, list or table item type is a configuration error instead.</summary>
    public override bool Understands(FieldDefinition definition) => !HasUnknownItemType(definition);

~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<AttachmentTextPass>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<AttachmentTextPass>();
        services.TryAddScoped<SearchDocumentSource>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

Create `src/Vitals.Core/Search/ExactTerms.cs`:

~~~~csharp
using System.Globalization;
using System.Text.RegularExpressions;
using Vitals.Core.Fields;

namespace Vitals.Core.Search;

/// <summary>
/// Exact terms, written the same way when a document is indexed and when a query is read (spec 4a: "Host names, IP
/// addresses, KB numbers and certificate thumbprints are recognised and matched exactly, first"), each with a prefix
/// naming its kind: <c>host:</c> (host names and DNS aliases, lower case), <c>ip:</c> (the canonical address),
/// <c>kb:</c> (the number, "KB-0031" and "kb31" alike), <c>thumb:</c> (40 or 64 hex digits, lower case, separators
/// dropped) and <c>ext:</c> (an external reference's id, lower case).
/// </summary>
public static partial class ExactTerms
{
    public const string HostReason = "Host name";
    public const string IpReason = "IP address";
    public const string KnowledgeReason = "KB number";
    public const string ThumbprintReason = "Thumbprint";
    public const string ExternalReason = "External ID";

    public static ExactTerm Host(string host) => new($"host:{host.Trim().TrimEnd('.').ToLowerInvariant()}", HostReason);

    public static ExactTerm Ip(string ip) => new($"ip:{Validators.CanonicalIp(ip)}", IpReason);

    public static ExactTerm Knowledge(long number) => new(string.Create(CultureInfo.InvariantCulture, $"kb:{number}"), KnowledgeReason);

    public static ExactTerm External(string id) => new($"ext:{id.Trim().ToLowerInvariant()}", ExternalReason);

    /// <summary>A thumbprint's term when <paramref name="text"/> is one (40 or 64 hex digits, with or without colons, spaces or dashes).</summary>
    public static ExactTerm? Thumbprint(string text)
    {
        var hex = text.Trim().Replace(":", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        return hex.Length is 40 or 64 && hex.All(char.IsAsciiHexDigit) ? new ExactTerm($"thumb:{hex.ToLowerInvariant()}", ThumbprintReason) : null;
    }

    /// <summary>The exact terms one word of a query may be: a host name, an IP address, a KB number, a thumbprint, an external id.</summary>
    public static IReadOnlyList<ExactTerm> Of(string word)
    {
        var terms = new List<ExactTerm>();
        var trimmed = word.Trim();
        if (trimmed.Length == 0)
        {
            return terms;
        }

        if (Validators.IsIpAddress(trimmed))
        {
            terms.Add(Ip(trimmed));
        }
        else if (Validators.IsHostName(trimmed.TrimEnd('.')))
        {
            terms.Add(Host(trimmed));
        }

        if (KnowledgeNumber().Match(trimmed) is { Success: true } match
            && long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            terms.Add(Knowledge(number));
        }

        if (Thumbprint(trimmed) is { } thumbprint)
        {
            terms.Add(thumbprint);
        }

        terms.Add(External(trimmed));
        return terms;
    }

    [GeneratedRegex(@"^kb-?0*([0-9]{1,9})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KnowledgeNumber();
}
~~~~

Create `src/Vitals.Core/Search/SearchDocument.cs`:

~~~~csharp
namespace Vitals.Core.Search;

/// <summary>What a search hit is (sub-project 4 spec 4a): the Search page's "Kind" filter.</summary>
public enum SearchHitKind
{
    System,
    Component,
    Field,
    KnowledgeEntry,
    Attachment,
}

/// <summary>
/// How much a match in a part of a document counts (spec 1 §9, spec 4a "Ranking"): a system's name or alias ×10, a
/// knowledge entry's title ×6, a component's name or alias ×5, short values ×2, long text and attachment text ×1.
/// </summary>
public enum SearchPartKind
{
    SystemName,
    ComponentName,
    KnowledgeTitle,
    Short,
    Long,
}

/// <summary>A piece of a document's text: how it ranks, and the reason a hit in it gives ("Alias", "In Servers", "In runbook.pdf, page 3").</summary>
public sealed record SearchPart(SearchPartKind Kind, string Reason, string Text);

/// <summary>An exact term (spec 4a: hosts, DNS aliases, IP addresses, KB numbers, thumbprints) made by <see cref="ExactTerms"/>, with its reason.</summary>
public sealed record ExactTerm(string Term, string Reason);

/// <summary>
/// The record a document belongs to, as the Search page shows and filters it: its name and where it sits; its system's
/// type and class (the guide's "system type" and class filters: a component and everything on it have its system's);
/// its own template, owner and environments (lower-case codes); and whether it is archived.
/// </summary>
public sealed record SearchRecord(
    Guid Id,
    string Name,
    bool IsSystem,
    Guid SystemId,
    string SystemName,
    Guid? ParentComponentId,
    string? ParentComponentName,
    string? TypeCode,
    string? ClassCode,
    Guid TemplateId,
    string? OwnerName,
    IReadOnlyList<string> Environments,
    bool IsArchived);

/// <summary>Where a field hit is: the field, its section, its type, and for an item of a list the item.</summary>
public sealed record SearchFieldInfo(string Key, string Label, string? Section, string Type, Guid? ItemId, string? ItemTitle);

public sealed record SearchKnowledgeInfo(Guid Id, long Number, string DisplayNumber, string Title);

/// <summary>Where an attachment hit is: the file, and its page, sheet or slide (0 for the file's name).</summary>
public sealed record SearchAttachmentInfo(Guid Id, string FileName, int Page, string? PageName);

/// <summary>
/// One document of the search index (spec 4a): a system or component, a field value (a list's items one by one), a
/// knowledge entry, an attachment's name or one of its pages. <see cref="Parts"/> come in the order a hit's reason is
/// chosen; secret values are never among them.
/// </summary>
public sealed record SearchDocument
{
    public required string Id { get; init; }

    public required SearchHitKind Kind { get; init; }

    public required SearchRecord Record { get; init; }

    public required string Title { get; init; }

    public IReadOnlyList<SearchPart> Parts { get; init; } = [];

    public IReadOnlyList<ExactTerm> Exact { get; init; } = [];

    public SearchFieldInfo? Field { get; init; }

    public SearchKnowledgeInfo? Knowledge { get; init; }

    public SearchAttachmentInfo? Attachment { get; init; }
}
~~~~

Create `src/Vitals.Data/Search/SearchDocumentSource.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Core.RichText;
using Vitals.Core.Search;
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Templates;

namespace Vitals.Data.Search;

/// <summary>
/// The search documents of systems, read from the database (sub-project 4 spec 4a, "What is indexed"): for each
/// system and each of its components, the record itself (name, aliases, short description, owner), every field value
/// (a list's items one by one), every knowledge entry, and every attachment (its name, and each page of its text).
/// The words come from each field type's <c>GetSearchText</c> and the exact terms from its <c>GetIndexTerms</c>, so a
/// new field type is searchable with no change here. Secret values are never read: a secret contributes only what
/// every reader sees (its name, what uses it, where it lives). A record whose values can't be read is still indexed
/// by its name, and an entry or file that fails is left out, each logged, so one bad row never stops indexing.
/// </summary>
public sealed class SearchDocumentSource(VitalsDbContext db, FieldTypeRegistry registry, ILogger<SearchDocumentSource> logger)
{
    /// <summary>Every system's id, in a fixed order, for a rebuild.</summary>
    public async Task<IReadOnlyList<Guid>> SystemIdsAsync(CancellationToken cancellationToken = default) =>
        await db.Records.OfType<SystemRecord>().AsNoTracking().OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(cancellationToken);

    /// <summary>The systems the given records belong to: a system's own id, a component's system.</summary>
    public async Task<IReadOnlyList<Guid>> SystemsOfAsync(IReadOnlyCollection<Guid> recordIds, CancellationToken cancellationToken = default)
    {
        var ids = recordIds.Distinct().ToList();
        var rows = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id)
            .ToListAsync(cancellationToken);
        return [.. rows.Distinct()];
    }

    /// <summary>Every document of these systems and their components. A system that doesn't exist has none.</summary>
    public async Task<IReadOnlyList<SearchDocument>> ForSystemsAsync(IReadOnlyCollection<Guid> systemIds, CancellationToken cancellationToken = default)
    {
        var ids = systemIds.Distinct().ToList();
        var records = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id) || (r is ComponentRecord && ids.Contains(((ComponentRecord)r).SystemId)))
            .ToListAsync(cancellationToken);
        if (records.Count == 0)
        {
            return [];
        }

        var byId = records.ToDictionary(r => r.Id);
        var recordIds = byId.Keys.ToList();
        var templateIds = records.Select(r => r.TemplateId).Distinct().ToList();
        var definitions = (await db.TemplateVersions
                .AsNoTracking()
                .Where(v => templateIds.Contains(v.TemplateId))
                .Select(v => new { v.TemplateId, v.Version, v.Definition })
                .ToListAsync(cancellationToken))
            .ToDictionary(v => (v.TemplateId, v.Version), v => v.Definition);
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => recordIds.Contains(k.RecordId)).ToListAsync(cancellationToken);
        var attachments = await db.Attachments.AsNoTracking().Where(a => recordIds.Contains(a.RecordId)).ToListAsync(cancellationToken);
        var attachmentIds = attachments.Select(a => a.Id).ToList();
        var texts = (await db.AttachmentText.AsNoTracking().Where(t => attachmentIds.Contains(t.AttachmentId) && t.Text != null).ToListAsync(cancellationToken))
            .ToLookup(t => t.AttachmentId);

        var documents = new List<SearchDocument>();
        var infos = new Dictionary<Guid, SearchRecord>();
        foreach (var record in records)
        {
            try
            {
                var definition = definitions.TryGetValue((record.TemplateId, record.TemplateVersion), out var json)
                    ? TemplateDefinitionJson.Deserialize(json)
                    : new TemplateDefinition();
                var document = RecordDocument.FromJson(record.Document);
                var layout = EffectiveLayout.Build(definition, document);
                var info = infos[record.Id] = Info(record, byId, layout, document);
                var made = new List<SearchDocument> { RecordDocumentOf(record, info) };
                made.AddRange(FieldDocuments(record, info, layout, document));
                documents.AddRange(made);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One record that can't be read (a document or template hand-edited badly, a field type that fails)
                // must not stop every other change from being indexed: it is searchable by its name only.
                logger.LogWarning(ex, "The search documents of record {RecordId} could not be made from its values; it is searchable by its name only.", record.Id);
                var info = infos[record.Id] = Info(record, byId, null, null);
                documents.Add(RecordDocumentOf(record, info));
            }
        }

        documents.AddRange(entries.SelectMany(entry => Safely(entry.Id, () => [KnowledgeDocument(entry, infos[entry.RecordId])])));
        documents.AddRange(attachments.SelectMany(attachment => Safely(attachment.Id, () => [.. AttachmentDocuments(attachment, infos[attachment.RecordId], texts[attachment.Id])])));
        return documents;
    }

    /// <summary>The documents <paramref name="make"/> makes, or none (logged) when it fails.</summary>
    private IEnumerable<SearchDocument> Safely(Guid id, Func<List<SearchDocument>> make)
    {
        try
        {
            return make();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The search document of {Id} could not be made; it is left out of search until it changes.", id);
            return [];
        }
    }

    /// <summary>The record as documents carry it; its environments are the environment codes of its own servers.</summary>
    private SearchRecord Info(RecordEntity record, Dictionary<Guid, RecordEntity> byId, EffectiveLayout? layout, RecordDocument? document)
    {
        var component = record as ComponentRecord;
        var system = component is null ? (SystemRecord)record : byId.GetValueOrDefault(component.SystemId) as SystemRecord;
        var parent = component?.ParentComponentId is { } parentId ? byId.GetValueOrDefault(parentId) : null;
        var environments = layout is null || document is null ? [] : layout.AllFields
            .Where(f => document.Values[f.Definition.Key] is not null && registry.TryGet(f.Definition.Type, out _))
            .SelectMany(f => registry.Get(f.Definition.Type).GetIndexTerms(document.Values[f.Definition.Key], f.Definition))
            .Where(t => t.Kind == IndexTermKind.Environment)
            .Select(t => t.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
        return new SearchRecord(
            record.Id,
            record.Name,
            component is null,
            system?.Id ?? component!.SystemId,
            system?.Name ?? string.Empty,
            parent?.Id,
            parent?.Name,
            system?.TypeCode?.ToLowerInvariant(),
            system?.ClassCode?.ToLowerInvariant(),
            record.TemplateId,
            record.OwnerName,
            environments,
            record.IsArchived);
    }

    private static SearchDocument RecordDocumentOf(RecordEntity record, SearchRecord info)
    {
        var kind = record is SystemRecord ? SearchPartKind.SystemName : SearchPartKind.ComponentName;
        var parts = new List<SearchPart> { new(kind, "Name", record.Name) };
        parts.AddRange(record.Aliases.Select(alias => new SearchPart(kind, "Alias", alias)));
        if (record.ShortDescription is { Length: > 0 } shortDescription)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Short description", shortDescription));
        }

        if (record.OwnerName is { Length: > 0 } owner)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Owner", owner));
        }

        return new SearchDocument
        {
            Id = $"record:{record.Id}",
            Kind = record is SystemRecord ? SearchHitKind.System : SearchHitKind.Component,
            Record = info,
            Title = record.Name,
            Parts = parts,
        };
    }

    /// <summary>A document for each field value, and for each item of a list; values with no words and no exact terms have none.</summary>
    private IEnumerable<SearchDocument> FieldDocuments(RecordEntity record, SearchRecord info, EffectiveLayout layout, RecordDocument document)
    {
        foreach (var section in layout.Sections)
        {
            foreach (var field in section.Fields)
            {
                var definition = field.Definition;
                var value = document.Values[definition.Key];
                if (value is null || !registry.TryGet(definition.Type, out var type))
                {
                    continue;
                }

                if (type is ListFieldType list && list.ItemTypeOf(definition) is not null)
                {
                    var index = 0;
                    foreach (var (item, itemType, itemDefinition) in list.ItemsOf(value, definition))
                    {
                        var itemId = item is JsonObject itemObject && itemObject["id"] is JsonValue idValue && idValue.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id) ? id : (Guid?)null;
                        if (FieldDocument(record, info, section, definition, itemType, itemDefinition, item, itemId, $"{itemId?.ToString() ?? index.ToString(System.Globalization.CultureInfo.InvariantCulture)}") is { } itemDocument)
                        {
                            yield return itemDocument;
                        }

                        index++;
                    }
                }
                else if (FieldDocument(record, info, section, definition, type, definition, value, null, null) is { } fieldDocument)
                {
                    yield return fieldDocument;
                }
            }
        }
    }

    private static SearchDocument? FieldDocument(
        RecordEntity record,
        SearchRecord info,
        EffectiveSection section,
        FieldDefinition field,
        IFieldType type,
        FieldDefinition definition,
        JsonNode? value,
        Guid? itemId,
        string? itemKey)
    {
        var texts = type.GetSearchText(value, definition).Where(t => !string.IsNullOrWhiteSpace(t.Text)).ToList();
        var reason = $"In {field.Label}";
        var parts = texts.Select(t => new SearchPart(t.Weight == SearchWeight.Short ? SearchPartKind.Short : SearchPartKind.Long, reason, t.Text)).ToList();
        var exact = type.GetIndexTerms(value, definition)
            .Select(t => t.Kind switch
            {
                IndexTermKind.Host => ExactTerms.Host(t.Value),
                IndexTermKind.Ip => ExactTerms.Ip(t.Value),
                IndexTermKind.ExternalId => ExactTerms.External(t.Value),
                _ => null,
            })
            .Concat(texts.Where(t => t.Weight == SearchWeight.Short).Select(t => ExactTerms.Thumbprint(t.Text)))
            .OfType<ExactTerm>()
            .DistinctBy(t => t.Term)
            .ToList();
        if (parts.Count == 0 && exact.Count == 0)
        {
            return null;
        }

        var itemTitle = itemKey is null ? null : texts.FirstOrDefault(t => t.Weight == SearchWeight.Short)?.Text;
        return new SearchDocument
        {
            Id = itemKey is null ? $"field:{record.Id}:{field.Key}" : $"field:{record.Id}:{field.Key}:{itemKey}",
            Kind = SearchHitKind.Field,
            Record = info,
            Title = itemTitle ?? field.Label,
            Parts = parts,
            Exact = exact,
            Field = new SearchFieldInfo(field.Key, field.Label, section.Section.Title, definition.Type, itemId, itemTitle),
        };
    }

    private static SearchDocument KnowledgeDocument(KnowledgeEntryEntity entry, SearchRecord info)
    {
        var parts = new List<SearchPart> { new(SearchPartKind.KnowledgeTitle, "KB title", entry.Title) };
        if (entry.Tags.Count > 0)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Tags", string.Join(", ", entry.Tags)));
        }

        foreach (var (label, html) in new[] { ("Symptoms", entry.Symptoms), ("Cause", entry.Cause), ("Solution", entry.Solution) })
        {
            if (html is { Length: > 0 } && RichTextSanitizer.ToPlainText(html) is { Length: > 0 } text)
            {
                parts.Add(new SearchPart(SearchPartKind.Long, $"In {label.ToLowerInvariant()}", text));
            }
        }

        var number = KnowledgeEntryService.FormatNumber(entry.Number);
        return new SearchDocument
        {
            Id = $"kb:{entry.Id}",
            Kind = SearchHitKind.KnowledgeEntry,
            Record = info,
            Title = entry.Title,
            Parts = parts,
            Exact = [ExactTerms.Knowledge(entry.Number)],
            Knowledge = new SearchKnowledgeInfo(entry.Id, entry.Number, number, entry.Title),
        };
    }

    /// <summary>The file's name, then each page, sheet or slide with text.</summary>
    private static IEnumerable<SearchDocument> AttachmentDocuments(AttachmentEntity attachment, SearchRecord info, IEnumerable<AttachmentTextEntity> pages)
    {
        yield return new SearchDocument
        {
            Id = $"file:{attachment.Id}",
            Kind = SearchHitKind.Attachment,
            Record = info,
            Title = attachment.FileName,
            Parts = [new SearchPart(SearchPartKind.Short, "File name", attachment.FileName)],
            Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, 0, null),
        };

        var extension = FileTypes.ExtensionOf(attachment.FileName);
        foreach (var page in pages.Where(p => p.Page > 0 && !string.IsNullOrWhiteSpace(p.Text)).OrderBy(p => p.Page))
        {
            yield return new SearchDocument
            {
                Id = $"file:{attachment.Id}:{page.Page}",
                Kind = SearchHitKind.Attachment,
                Record = info,
                Title = attachment.FileName,
                Parts = [new SearchPart(SearchPartKind.Long, PageReason(attachment.FileName, extension, page), page.Text!)],
                Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, page.Page, page.Name),
            };
        }
    }

    /// <summary>"In runbook.pdf, page 3", "In servers.xlsx, sheet Contacts", "In overview.pptx, slide 2", or "In notes.txt".</summary>
    private static string PageReason(string fileName, string extension, AttachmentTextEntity page) => extension switch
    {
        "pdf" or "docx" => $"In {fileName}, page {page.Page}",
        "xlsx" => page.Name is { Length: > 0 } name ? $"In {fileName}, sheet {name}" : $"In {fileName}, sheet {page.Page}",
        "pptx" => $"In {fileName}, slide {page.Page}",
        _ => $"In {fileName}",
    };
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
Passed!  - Failed:     0, Passed:    36, Skipped:     0, Total:    36
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   559, Skipped:     0, Total:   559
Passed!  - Failed:     0, Passed:   701, Skipped:     0, Total:   701
Passed!  - Failed:     0, Passed:   774, Skipped:     0, Total:   774
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Core/Fields/Types/ListFieldType.cs src/Vitals.Core/Search/ExactTerms.cs src/Vitals.Core/Search/SearchDocument.cs src/Vitals.Data/Search/SearchDocumentSource.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Core.Tests/Fields/Types/RepeatingTypesTests.cs tests/Vitals.Core.Tests/Search/ExactTermsTests.cs tests/Vitals.Data.Tests/Search/SearchDocumentSourceTests.cs
git commit -q -F - <<'EOF'
feat(core,data): search documents from the database: records, field values and list items, knowledge entries and attachments' pages; exact terms

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 6: Reading the feed safely, trimming it, and the rebuild generation

Decisions 52 and 53. `ChangeFeedCursor` (Core) and `SearchFeed` (Data): rows after a sequence, rows that turned up in
gaps (one parameterised range, then picked out; past 200 gaps the closest are joined, waited for as long as the younger),
the gaps near the feed's end, the highest number given out, trimming a
week's rows a batch at a time after raising the trimmed-through counter, and the rebuild generation, raised as an
audited setting.

**Files:**
- Create: `src/Vitals.Core/Search/ChangeFeedCursor.cs`, `src/Vitals.Data/Search/SearchFeed.cs`
- Modify: `src/Vitals.Data/ServiceCollectionExtensions.cs`
- Test: `tests/Vitals.Core.Tests/Search/ChangeFeedCursorTests.cs`, `tests/Vitals.Data.Tests/Search/SearchFeedTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Search/ChangeFeedCursorTests.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Core.Tests.Search;

/// <summary>A server's place in the change feed, safe against numbers that commit out of order or never (sub-project 4 spec 4).</summary>
public class ChangeFeedCursorTests
{
    private static readonly DateTime Now = new(2026, 10, 7, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Numbers_seen_in_order_move_the_cursor_on()
    {
        var cursor = new ChangeFeedCursor(0);

        cursor.Saw([1, 2, 3], Now);

        Assert.Equal((3L, 0), (cursor.Last, cursor.Gaps.Count));
    }

    [Fact]
    public void A_number_skipped_is_a_gap_until_it_turns_up()
    {
        var cursor = new ChangeFeedCursor(0);

        cursor.Saw([1, 4, 7], Now);
        Assert.Equal([new FeedGap(2, 3, Now), new FeedGap(5, 6, Now)], cursor.Gaps);
        Assert.Equal(7, cursor.Last);

        cursor.Saw([2, 6], Now.AddSeconds(1));
        Assert.Equal([new FeedGap(3, 3, Now), new FeedGap(5, 5, Now)], cursor.Gaps);

        cursor.Saw([3, 5, 8], Now.AddSeconds(2));
        Assert.Empty(cursor.Gaps);
        Assert.Equal(8, cursor.Last);
    }

    [Fact]
    public void A_gap_open_longer_than_any_transaction_is_given_up()
    {
        var cursor = new ChangeFeedCursor(0);
        cursor.Saw([2], Now);
        cursor.Saw([5], Now.AddMinutes(5));

        Assert.Equal(1, cursor.Expire(Now + ChangeFeedCursor.GapWindow + TimeSpan.FromSeconds(1)));

        Assert.Equal([new FeedGap(3, 4, Now.AddMinutes(5))], cursor.Gaps);
    }

    [Fact]
    public void Past_so_many_gaps_the_closest_are_joined_and_none_is_given_up()
    {
        var cursor = new ChangeFeedCursor(0);
        var seen = Enumerable.Range(1, ChangeFeedCursor.MaxGaps + 5).Select(i => (long)i * 2).ToList();

        cursor.Saw(seen, Now);

        Assert.Equal(ChangeFeedCursor.MaxGaps, cursor.Gaps.Count);
        Assert.All(Enumerable.Range(0, seen.Count).Select(i => (long)i * 2 + 1), missing => Assert.Contains(cursor.Gaps, g => g.From <= missing && missing <= g.To));
        Assert.Equal(new FeedGap(1, 11, Now), cursor.Gaps[0]);
    }

    [Fact]
    public void Joined_gaps_are_waited_for_as_long_as_the_younger()
    {
        var cursor = new ChangeFeedCursor(0);

        // 199 gaps, three apart (two numbers seen between each), then one more, then one closer than any: 201.
        cursor.Saw(Enumerable.Range(1, ChangeFeedCursor.MaxGaps - 1).SelectMany(i => new[] { i * 10L, i * 10L + 1 }), Now);
        cursor.Saw([1993], Now);
        cursor.Saw([1995], Now.AddMinutes(5));

        Assert.Equal(ChangeFeedCursor.MaxGaps, cursor.Gaps.Count);
        Assert.Equal(new FeedGap(1992, 1994, Now.AddMinutes(5)), cursor.Gaps[^1]);
    }

    [Fact]
    public void A_cursor_read_back_keeps_only_gaps_below_its_last_number()
    {
        var cursor = new ChangeFeedCursor(10, [new FeedGap(8, 8, Now), new FeedGap(12, 13, Now), new FeedGap(3, 4, Now)]);

        Assert.Equal([new FeedGap(3, 4, Now), new FeedGap(8, 8, Now)], cursor.Gaps);
    }
}
~~~~

Create `tests/Vitals.Data.Tests/Search/SearchFeedTests.cs`:

~~~~csharp
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Search;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>Reading the change feed, its gaps, trimming a week's rows, and the shared rebuild generation (sub-project 4 spec 4 and 6).</summary>
public sealed class SearchFeedTests : RecordTestBase
{
    private SearchFeed Feed(VitalsDbContext db) => new(db, Clock);

    private async Task<List<long>> AddChangesAsync(params int[] daysAgo)
    {
        await using var db = Database.CreateContext();
        var rows = daysAgo.Select(days => new SearchChangeEntity
        {
            EntityKind = SearchEntityKind.Record,
            EntityId = Guid.NewGuid(),
            RecordId = Guid.NewGuid(),
            Change = SearchChangeKind.Updated,
            At = TestData.Now.AddDays(-days),
        }).ToList();
        db.SearchChanges.AddRange(rows);
        await db.SaveChangesAsync();
        return [.. rows.Select(r => r.Sequence)];
    }

    [Fact]
    public async Task Rows_are_read_in_order_after_a_sequence_and_from_gaps()
    {
        var sequences = await AddChangesAsync(0, 0, 0, 0, 0, 0);
        await using var db = Database.CreateContext();

        Assert.Equal(sequences[2..5], (await Feed(db).AfterAsync(sequences[1], 3)).Select(c => c.Sequence));
        Assert.Equal(sequences[5], await Feed(db).LastSequenceAsync());
        Assert.Equal(
            [sequences[1], sequences[3], sequences[4]],
            (await Feed(db).InAsync([new FeedGap(sequences[1], sequences[1], TestData.Now), new FeedGap(sequences[3], sequences[4], TestData.Now)])).Select(c => c.Sequence));
        Assert.Empty(await Feed(db).InAsync([]));
    }

    [Fact]
    public async Task Numbers_missing_near_the_end_are_gaps_to_wait_for()
    {
        var sequences = await AddChangesAsync(0, 0, 0, 0, 0);
        await using var db = Database.CreateContext();
        await db.SearchChanges.Where(c => c.Sequence == sequences[1] || c.Sequence == sequences[2]).ExecuteDeleteAsync();

        Assert.Equal([new FeedGap(sequences[1], sequences[2], TestData.Now)], await Feed(db).RecentGapsAsync(sequences[4]));
        Assert.Equal(
            [new FeedGap(sequences[1], sequences[2], TestData.Now), new FeedGap(sequences[4] + 1, sequences[4] + 2, TestData.Now)],
            await Feed(db).RecentGapsAsync(sequences[4] + 2));
    }

    [Fact]
    public async Task Rows_older_than_a_week_are_trimmed_and_how_far_is_recorded()
    {
        var sequences = await AddChangesAsync(9, 8, 1, 0);
        await using var db = Database.CreateContext();
        Assert.Equal(0, await Feed(db).TrimmedThroughAsync());

        Assert.Equal(2, await Feed(db).TrimAsync());

        Assert.Equal(sequences[2..], await db.SearchChanges.OrderBy(c => c.Sequence).Select(c => c.Sequence).ToListAsync());
        Assert.Equal(sequences[1], await Feed(db).TrimmedThroughAsync());
        Assert.Equal(0, await Feed(db).TrimAsync());
        Assert.Equal(sequences[1], await Feed(db).TrimmedThroughAsync());
        Assert.Equal(sequences[3], await Feed(db).HighestAsync());
    }

    [Fact]
    public async Task A_feed_trimmed_empty_still_knows_the_highest_number_it_gave()
    {
        var sequences = await AddChangesAsync(9, 8);
        await using var db = Database.CreateContext();

        await Feed(db).TrimAsync();

        Assert.Equal((0L, sequences[1]), (await Feed(db).LastSequenceAsync(), await Feed(db).HighestAsync()));
    }

    [Fact]
    public async Task Many_rows_are_trimmed_a_batch_at_a_time()
    {
        var sequences = await AddChangesAsync([.. Enumerable.Repeat(8, SearchFeed.TrimBatch * 2 + 500), 0]);
        await using var db = Database.CreateContext();

        Assert.Equal(SearchFeed.TrimBatch * 2 + 500, await Feed(db).TrimAsync());

        Assert.Equal([sequences[^1]], await db.SearchChanges.Select(c => c.Sequence).ToListAsync());
    }

    [Fact]
    public async Task The_rebuild_generation_starts_at_zero_and_each_raise_is_audited()
    {
        await using (var db = Context())
        {
            Assert.Equal(0, await Feed(db).GenerationAsync());
            Assert.Equal(1, await Feed(db).RaiseGenerationAsync());
            Assert.Equal(2, await Feed(db).RaiseGenerationAsync());
            Assert.Equal(2, await Feed(db).GenerationAsync());
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityId == SearchFeed.GenerationKey).OrderBy(e => e.At).ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Update], events.Select(e => e.Action));
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'ChangeFeedCursor' does not exist in the current context 
error CS0246: The type or namespace name 'ChangeFeedCursor' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'FeedGap' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchFeed' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The cursor and the feed**

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<AttachmentTextPass>();
        services.TryAddScoped<SearchDocumentSource>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<AttachmentTextPass>();
        services.TryAddScoped<SearchDocumentSource>();
        services.TryAddScoped<SearchFeed>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

Create `src/Vitals.Core/Search/ChangeFeedCursor.cs`:

~~~~csharp
namespace Vitals.Core.Search;

/// <summary>Sequence numbers <see cref="From"/> to <see cref="To"/> of the change feed, not seen yet, since <see cref="Since"/> (this server's clock).</summary>
public sealed record FeedGap(long From, long To, DateTime Since);

/// <summary>
/// Where a server is in the change feed (sub-project 4 spec 4, "gap-safe on both SQLite and SQL Server"). The database
/// gives each row its sequence number as the row is inserted, but transactions commit in their own order: a number
/// can be seen after a higher one, or never (a transaction rolled back, or SQL Server's identity skipping ahead). So
/// the cursor holds the highest number applied (<see cref="Last"/>) and the numbers below it not seen yet
/// (<see cref="Gaps"/>), which are read again on every poll until they turn up or have been open for
/// <see cref="GapWindow"/>, longer than any save's transaction lasts. Applying a row means indexing its system again
/// from the database as it is now, so rows applied late or twice do no harm; only a row never seen would.
/// </summary>
public sealed class ChangeFeedCursor
{
    /// <summary>How long a gap is waited for.</summary>
    public static readonly TimeSpan GapWindow = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The most gaps held; past it the two closest together are joined into one, waited for as long as the younger
    /// (numbers already applied between them are read again, which does no harm).
    /// </summary>
    public const int MaxGaps = 200;

    private readonly List<FeedGap> _gaps;

    public ChangeFeedCursor(long last, IEnumerable<FeedGap>? gaps = null)
    {
        Last = last;
        _gaps = [.. (gaps ?? []).Where(g => g.From <= g.To && g.To <= last).OrderBy(g => g.From)];
    }

    public long Last { get; private set; }

    public IReadOnlyList<FeedGap> Gaps => _gaps;

    /// <summary>Records rows read after <see cref="Last"/> (or out of a gap): numbers skipped become gaps seen <paramref name="now"/>.</summary>
    public void Saw(IEnumerable<long> sequences, DateTime now)
    {
        foreach (var sequence in sequences.Distinct().Order())
        {
            if (sequence <= Last)
            {
                Fill(sequence);
                continue;
            }

            if (sequence > Last + 1)
            {
                _gaps.Add(new FeedGap(Last + 1, sequence - 1, now));
            }

            Last = sequence;
        }

        while (_gaps.Count > MaxGaps)
        {
            var closest = Enumerable.Range(0, _gaps.Count - 1).MinBy(i => _gaps[i + 1].From - _gaps[i].To);
            var (first, second) = (_gaps[closest], _gaps[closest + 1]);
            _gaps[closest] = new FeedGap(first.From, second.To, first.Since > second.Since ? first.Since : second.Since);
            _gaps.RemoveAt(closest + 1);
        }
    }

    /// <summary>Gives up the gaps open longer than <see cref="GapWindow"/>. Returns how many.</summary>
    public int Expire(DateTime now) => _gaps.RemoveAll(g => now - g.Since > GapWindow);

    private void Fill(long sequence)
    {
        var index = _gaps.FindIndex(g => g.From <= sequence && sequence <= g.To);
        if (index < 0)
        {
            return;
        }

        var gap = _gaps[index];
        _gaps.RemoveAt(index);
        if (sequence < gap.To)
        {
            _gaps.Insert(index, gap with { From = sequence + 1 });
        }

        if (gap.From < sequence)
        {
            _gaps.Insert(index, gap with { To = sequence - 1 });
        }
    }
}
~~~~

Create `src/Vitals.Data/Search/SearchFeed.cs`:

~~~~csharp
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Search;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>
/// Reading and keeping the change feed (sub-project 4 spec 4): the rows after a sequence, the rows in a cursor's gaps,
/// trimming rows older than a week, and the shared rebuild generation (<c>Search:RebuildGeneration</c> in AppSettings,
/// raised by <c>POST search/rebuild</c>, audited as a setting change). Trimming first records how far the feed has
/// been trimmed (the <c>Search:TrimmedThrough</c> counter, which only ever rises), so a server whose index is further
/// behind than that rebuilds rather than missing what was trimmed.
/// </summary>
public sealed class SearchFeed(VitalsDbContext db, TimeProvider clock)
{
    public const string GenerationKey = "Search:RebuildGeneration";
    public const string TrimmedThroughName = "Search:TrimmedThrough";

    /// <summary>How long rows are kept (spec 4: "rows older than a week are trimmed").</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    /// <summary>How many of the newest numbers are checked for gaps when a server starts from the feed's end (after a rebuild).</summary>
    public const int RecentWindow = 1000;

    /// <summary>How many rows a trim deletes at a time.</summary>
    public const int TrimBatch = 1000;

    public async Task<long> LastSequenceAsync(CancellationToken cancellationToken = default) =>
        await db.SearchChanges.MaxAsync(c => (long?)c.Sequence, cancellationToken) ?? 0;

    /// <summary>
    /// The highest sequence the feed has given out: its newest row's, or how far it has been trimmed when that is higher
    /// (a week without changes trims every row, and the numbers go on from there).
    /// </summary>
    public async Task<long> HighestAsync(CancellationToken cancellationToken = default) =>
        Math.Max(await LastSequenceAsync(cancellationToken), await TrimmedThroughAsync(cancellationToken));

    /// <summary>At most <paramref name="take"/> rows after <paramref name="sequence"/>, in order.</summary>
    public async Task<IReadOnlyList<SearchChangeEntity>> AfterAsync(long sequence, int take, CancellationToken cancellationToken = default) =>
        await db.SearchChanges.AsNoTracking().Where(c => c.Sequence > sequence).OrderBy(c => c.Sequence).Take(take).ToListAsync(cancellationToken);

    /// <summary>The rows that have turned up in <paramref name="gaps"/> (read as one range from the first gap to the last, then picked out).</summary>
    public async Task<IReadOnlyList<SearchChangeEntity>> InAsync(IReadOnlyList<FeedGap> gaps, CancellationToken cancellationToken = default)
    {
        if (gaps.Count == 0)
        {
            return [];
        }

        var from = gaps.Min(g => g.From);
        var to = gaps.Max(g => g.To);
        var rows = await db.SearchChanges
            .AsNoTracking()
            .Where(c => c.Sequence >= from && c.Sequence <= to)
            .OrderBy(c => c.Sequence)
            .ToListAsync(cancellationToken);
        return [.. rows.Where(r => gaps.Any(g => g.From <= r.Sequence && r.Sequence <= g.To))];
    }

    /// <summary>
    /// The numbers missing among the newest <see cref="RecentWindow"/> up to <paramref name="last"/>, as gaps seen now:
    /// a transaction that took its number before <paramref name="last"/> may not have committed yet.
    /// </summary>
    public async Task<IReadOnlyList<FeedGap>> RecentGapsAsync(long last, CancellationToken cancellationToken = default)
    {
        var from = Math.Max(1, last - RecentWindow + 1);
        var seen = await db.SearchChanges
            .Where(c => c.Sequence >= from && c.Sequence <= last)
            .OrderBy(c => c.Sequence)
            .Select(c => c.Sequence)
            .ToListAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var gaps = new List<FeedGap>();
        var expected = from;
        foreach (var sequence in seen.Append(last + 1))
        {
            if (sequence > expected)
            {
                gaps.Add(new FeedGap(expected, sequence - 1, now));
            }

            expected = sequence + 1;
        }

        return gaps;
    }

    /// <summary>The shared rebuild generation: 0 until a rebuild is first asked for.</summary>
    public async Task<long> GenerationAsync(CancellationToken cancellationToken = default)
    {
        var value = await db.AppSettings.AsNoTracking().Where(s => s.Key == GenerationKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var generation) ? generation : 0;
    }

    /// <summary>Raises the rebuild generation by one, so every server rebuilds its index. Returns the new generation.</summary>
    public async Task<long> RaiseGenerationAsync(CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            var setting = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == GenerationKey, cancellationToken);
            var next = (long.TryParse(setting?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var current) ? current : 0) + 1;
            var value = next.ToString(CultureInfo.InvariantCulture);
            if (setting is null)
            {
                db.AppSettings.Add(new AppSettingEntity { Key = GenerationKey, Value = value });
            }
            else
            {
                setting.Value = value;
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return next;
            }
            catch (DbUpdateException) when (attempt < ServerWrites.Attempts)
            {
                // Two first requests both added the setting: read the winner's and raise it again.
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>The highest sequence trimmed so far: a server whose index has applied less must rebuild.</summary>
    public async Task<long> TrimmedThroughAsync(CancellationToken cancellationToken = default) =>
        await db.Counters.AsNoTracking().Where(c => c.Name == TrimmedThroughName).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken) ?? 0;

    /// <summary>Deletes the rows older than <see cref="Retention"/>, having first recorded how far that trims. Returns how many it deleted.</summary>
    public async Task<int> TrimAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = clock.GetUtcNow().UtcDateTime - Retention;
        if (await db.SearchChanges.Where(c => c.At < cutoff).MaxAsync(c => (long?)c.Sequence, cancellationToken) is not { } through)
        {
            return 0;
        }

        if (!await db.Counters.AnyAsync(c => c.Name == TrimmedThroughName, cancellationToken))
        {
            var counter = new CounterEntity { Name = TrimmedThroughName, Value = 0 };
            db.Counters.Add(counter);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another server made it first.
            }

            db.ChangeTracker.Clear();
        }

        await db.Counters
            .Where(c => c.Name == TrimmedThroughName && c.Value < through)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, through), cancellationToken);

        // A batch at a time, so a large delete never holds the table (every save writes to it) for long.
        var deleted = 0;
        while (true)
        {
            var upTo = await db.SearchChanges
                .Where(c => c.Sequence <= through)
                .OrderBy(c => c.Sequence)
                .Skip(TrimBatch - 1)
                .Select(c => (long?)c.Sequence)
                .FirstOrDefaultAsync(cancellationToken) ?? through;
            deleted += await db.SearchChanges.Where(c => c.Sequence <= upTo).ExecuteDeleteAsync(cancellationToken);
            if (upTo >= through)
            {
                return deleted;
            }
        }
    }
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
Passed!  - Failed:     0, Passed:    36, Skipped:     0, Total:    36
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   774, Skipped:     0, Total:   774
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add src/Vitals.Core/Search/ChangeFeedCursor.cs src/Vitals.Data/Search/SearchFeed.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Core.Tests/Search/ChangeFeedCursorTests.cs tests/Vitals.Data.Tests/Search/SearchFeedTests.cs
git commit -q -F - <<'EOF'
feat(core,data): reading the change feed safely: a cursor that waits for numbers committed out of order, a week's trimming, the rebuild generation

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 7: The Lucene.NET index

Decisions 48, 54 and 57. The packages; `VitalsAnalyzer`; `IndexFields` (five weighted text fields, an exact-term field,
doc values for the filters, the document as JSON); `IndexState` (the format, generation and cursor, as commit data);
`ISearchIndex` and `SearchIndex`: opened in its `lucene` folder (made again when it can't be read, left alone when
another process holds it), documents replaced a system at a time, cleared for a rebuild, shown to searches before they
are committed, committed with their state, and replaced ones merged away.

**Files:**
- Create: `src/Vitals.Search/Index/ISearchIndex.cs`, `src/Vitals.Search/Index/IndexFields.cs`, `src/Vitals.Search/Index/IndexState.cs`, `src/Vitals.Search/Index/SearchIndex.cs`, `src/Vitals.Search/Index/VitalsAnalyzer.cs`
- Modify: `Directory.Packages.props`, `src/Vitals.Search/Vitals.Search.csproj`
- Test: `tests/Vitals.Search.Tests/Index/SearchIndexTests.cs`, `tests/Vitals.Search.Tests/Support/Docs.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Search.Tests/Index/SearchIndexTests.cs`:

~~~~csharp
using System.Text.Json;
using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Index;

/// <summary>The index on disk (sub-project 4 spec 4): replaced a system at a time, its state committed with it, and remade when it can't be read.</summary>
public sealed class SearchIndexTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"vitals-search-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, recursive: true);
        }
    }

    private static readonly IndexState Built = new(ISearchIndex.FormatVersion, 3, 42, [new FeedGap(40, 41, new DateTime(2026, 10, 7, 9, 0, 0, DateTimeKind.Utc))]);

    [Fact]
    public void Replacing_a_system_replaces_only_its_documents()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        var erp = Docs.System("Riverton ERP");
        index.Replace([harbor.SystemId, erp.SystemId], [Docs.Record(harbor), Docs.Field(harbor, "vendor", "Vendor", "Northwind"), Docs.Record(erp)]);
        index.Commit(Built);

        index.Replace([harbor.SystemId], [Docs.Record(harbor with { Name = "Harbor HR Cloud" })]);
        index.Commit(Built);

        Assert.Equal(["Harbor HR Cloud", "Riverton ERP"], index.Documents().Select(d => d.Record.Name).Order());
    }

    [Fact]
    public void Replaced_documents_can_be_merged_away_and_the_state_stays()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        for (var i = 0; i < 5; i++)
        {
            index.Replace([harbor.SystemId], [Docs.Record(harbor), Docs.Field(harbor, "vendor", "Vendor", $"Northwind {i}")]);
            index.Commit(Built);
        }

        index.MergeDeletes();

        Assert.Equal(2, index.Count);
        Assert.Equal(Built.LastSequence, index.State!.LastSequence);
    }

    [Fact]
    public void Documents_are_kept_whole()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR", owner: "Dana Whitfield", environments: ["production"]);
        var document = Docs.Field(harbor, "servers", "Servers", "hrapp01.riverton.example", exact: ExactTerms.Host("hrapp01.riverton.example"));

        index.Replace([harbor.SystemId], [document]);
        index.Commit(Built);

        Assert.Equal(JsonSerializer.Serialize(document), JsonSerializer.Serialize(Assert.Single(index.Documents())));
    }

    [Fact]
    public void Clearing_and_refreshing_show_a_rebuild_as_it_goes_and_its_commits_have_no_state()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
        index.Commit(Built);

        index.Clear();
        index.Refresh();
        Assert.Equal(0, index.Count);
        index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
        index.Refresh();
        Assert.Equal(1, index.Count);
        index.Commit(null);

        Assert.Null(index.State);
    }

    [Fact]
    public void The_state_is_committed_with_the_index_and_read_back_when_it_opens()
    {
        var harbor = Docs.System("Harbor HR");
        using (var index = new SearchIndex(_path))
        {
            Assert.Equal(IndexOpening.Opened, index.Open());
            Assert.Null(index.State);
            index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
            index.Commit(Built);

            // Not committed: dropped when the index closes.
            index.Replace([harbor.SystemId], []);
        }

        using var reopened = new SearchIndex(_path);
        Assert.Equal(IndexOpening.Opened, reopened.Open());
        var state = reopened.State!;
        Assert.Equal((Built.Format, Built.Generation, Built.LastSequence), (state.Format, state.Generation, state.LastSequence));
        Assert.Equal(Built.Gaps, state.Gaps);
        Assert.Equal(1, reopened.Count);
    }

    [Fact]
    public void An_index_that_cannot_be_read_is_made_again_empty_and_nothing_beside_it_is_touched()
    {
        var harbor = Docs.System("Harbor HR");
        using (var index = new SearchIndex(_path))
        {
            index.Open();
            index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
            index.Commit(Built);
        }

        File.WriteAllText(Path.Combine(_path, "keep.txt"), "not the index's");
        foreach (var file in Directory.GetFiles(Path.Combine(_path, SearchIndex.LuceneFolder), "segments_*"))
        {
            File.WriteAllBytes(file, [1, 2, 3, 4, 5, 6, 7, 8]);
        }

        using var damaged = new SearchIndex(_path);
        Assert.Equal(IndexOpening.Reset, damaged.Open());

        Assert.True(damaged.IsOpen);
        Assert.Equal((0, (IndexState?)null), (damaged.Count, damaged.State));
        Assert.True(File.Exists(Path.Combine(_path, "keep.txt")));
    }

    [Fact]
    public void An_index_another_process_holds_is_left_alone()
    {
        var harbor = Docs.System("Harbor HR");
        using var first = new SearchIndex(_path);
        first.Open();
        first.Replace([harbor.SystemId], [Docs.Record(harbor)]);
        first.Commit(Built);

        using var second = new SearchIndex(_path);
        Assert.Equal(IndexOpening.Locked, second.Open());

        Assert.False(second.IsOpen);
        Assert.Equal(0, second.Count);
        Assert.Equal(1, first.Count);
    }

    [Fact]
    public void Text_becomes_lower_case_words_of_letters_and_digits_without_accents()
    {
        Assert.Equal(
            ["sqlclus01", "n1", "riverton", "example", "cafe", "svc", "harbor", "sftp", "10", "20", "30", "41"],
            VitalsAnalyzer.Words("SQLCLUS01-N1.riverton.example Café svc_harbor_sftp 10.20.30.41"));
    }
}
~~~~

Create `tests/Vitals.Search.Tests/Support/Docs.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Search.Tests.Support;

/// <summary>Search documents as <c>SearchDocumentSource</c> makes them, built by hand so index tests need no database.</summary>
internal static class Docs
{
    public static readonly Guid Template = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    public static SearchRecord System(
        string name,
        string? type = "vended",
        string? classCode = "a",
        string? owner = null,
        string[]? environments = null,
        bool archived = false,
        Guid? template = null)
    {
        var id = Guid.CreateVersion7();
        return new SearchRecord(id, name, true, id, name, null, null, type, classCode, template ?? Template, owner, environments ?? [], archived);
    }

    public static SearchRecord Component(SearchRecord system, string name, string? owner = null, string[]? environments = null) =>
        new(Guid.CreateVersion7(), name, false, system.SystemId, system.Name, null, null, system.TypeCode, system.ClassCode, Template, owner, environments ?? [], system.IsArchived);

    /// <summary>A system or component's own document: its name and aliases, its short description.</summary>
    public static SearchDocument Record(SearchRecord record, string[]? aliases = null, string? shortDescription = null)
    {
        var kind = record.IsSystem ? SearchPartKind.SystemName : SearchPartKind.ComponentName;
        List<SearchPart> parts = [new(kind, "Name", record.Name), .. (aliases ?? []).Select(a => new SearchPart(kind, "Alias", a))];
        if (shortDescription is not null)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Short description", shortDescription));
        }

        return new SearchDocument
        {
            Id = $"record:{record.Id}",
            Kind = record.IsSystem ? SearchHitKind.System : SearchHitKind.Component,
            Record = record,
            Title = record.Name,
            Parts = parts,
        };
    }

    public static SearchDocument Field(SearchRecord record, string key, string label, string text, SearchPartKind kind = SearchPartKind.Short, params ExactTerm[] exact) => new()
    {
        Id = $"field:{record.Id}:{key}",
        Kind = SearchHitKind.Field,
        Record = record,
        Title = label,
        Parts = [new SearchPart(kind, $"In {label}", text)],
        Exact = exact,
        Field = new SearchFieldInfo(key, label, "Overview", "text", null, null),
    };

    public static SearchDocument Knowledge(SearchRecord record, long number, string title, string? solution = null)
    {
        var id = Guid.CreateVersion7();
        List<SearchPart> parts = [new(SearchPartKind.KnowledgeTitle, "KB title", title)];
        if (solution is not null)
        {
            parts.Add(new SearchPart(SearchPartKind.Long, "In solution", solution));
        }

        return new SearchDocument
        {
            Id = $"kb:{id}",
            Kind = SearchHitKind.KnowledgeEntry,
            Record = record,
            Title = title,
            Parts = parts,
            Exact = [ExactTerms.Knowledge(number)],
            Knowledge = new SearchKnowledgeInfo(id, number, $"KB-{number:D4}", title),
        };
    }

    public static SearchDocument Page(SearchRecord record, string fileName, int page, string text)
    {
        var id = Guid.CreateVersion7();
        return new SearchDocument
        {
            Id = $"file:{id}:{page}",
            Kind = SearchHitKind.Attachment,
            Record = record,
            Title = fileName,
            Parts = [new SearchPart(SearchPartKind.Long, $"In {fileName}, page {page}", text)],
            Attachment = new SearchAttachmentInfo(id, fileName, page, null),
        };
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Index' does not exist in the namespace 'Vitals.Search' (are you missing an assembly reference?) 
error CS0246: The type or namespace name 'IndexState' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The packages and the index**

In `Directory.Packages.props`, replace:

~~~~xml
  <ItemGroup>
    <PackageVersion Include="DocumentFormat.OpenXml" Version="3.5.1" />
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.SpaProxy" Version="10.0.12" />
~~~~

with:

~~~~xml
  <ItemGroup>
    <PackageVersion Include="DocumentFormat.OpenXml" Version="3.5.1" />
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
    <PackageVersion Include="Lucene.Net" Version="4.8.0-beta00018" />
    <PackageVersion Include="Lucene.Net.Analysis.Common" Version="4.8.0-beta00018" />
    <PackageVersion Include="Microsoft.AspNetCore.Identity.EntityFrameworkCore" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.12" />
    <PackageVersion Include="Microsoft.AspNetCore.SpaProxy" Version="10.0.12" />
~~~~

In `src/Vitals.Search/Vitals.Search.csproj`, replace:

~~~~xml
    <!-- Attachment text (sub-project 4): PDF with PdfPig (Apache-2.0); Word, Excel and PowerPoint with the Open XML SDK (MIT). -->
    <PackageReference Include="DocumentFormat.OpenXml" />
    <PackageReference Include="PdfPig" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
~~~~

with:

~~~~xml
    <!-- Attachment text (sub-project 4): PDF with PdfPig (Apache-2.0); Word, Excel and PowerPoint with the Open XML SDK (MIT). -->
    <PackageReference Include="DocumentFormat.OpenXml" />
    <PackageReference Include="PdfPig" />
    <!-- The index (spec 1 section 9, sub-project 4 spec 2): Lucene.NET, Apache-2.0, in process. -->
    <PackageReference Include="Lucene.Net" />
    <PackageReference Include="Lucene.Net.Analysis.Common" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
~~~~

Create `src/Vitals.Search/Index/ISearchIndex.cs`:

~~~~csharp
using Vitals.Core.Search;

namespace Vitals.Search.Index;

/// <summary>How opening an index went.</summary>
public enum IndexOpening
{
    /// <summary>The index was opened as it was (its <see cref="ISearchIndex.State"/> says what it holds).</summary>
    Opened,

    /// <summary>The index couldn't be read (damaged, or a format this Lucene can't read), so it was deleted and made again, empty.</summary>
    Reset,

    /// <summary>Another process has the index open: two servers must not share an index folder. Nothing was changed.</summary>
    Locked,
}

/// <summary>
/// The search index of one server (sub-project 4 spec 4): documents added and replaced a system at a time, cleared for
/// a rebuild, committed with the state they were built to, and searched. One writer (the indexer) and any number of
/// readers at once.
/// </summary>
public interface ISearchIndex
{
    /// <summary>The document format this build writes; an index committed with another is rebuilt.</summary>
    const int FormatVersion = 1;

    bool IsOpen { get; }

    /// <summary>Set while the index is being rebuilt: searches still answer, from what it holds, and say so.</summary>
    bool Rebuilding { get; set; }

    /// <summary>The state of the last commit, or null when the index has none (new, reset, or stopped mid-rebuild).</summary>
    IndexState? State { get; }

    /// <summary>How many documents searches see.</summary>
    int Count { get; }

    /// <summary>Deletes every document of <paramref name="systemIds"/>, then adds <paramref name="documents"/> (which must belong to them).</summary>
    void Replace(IReadOnlyCollection<Guid> systemIds, IEnumerable<SearchDocument> documents);

    /// <summary>Deletes every document, to rebuild.</summary>
    void Clear();

    /// <summary>Makes what was written so far visible to searches without committing it (a rebuild in progress).</summary>
    void Refresh();

    /// <summary>Commits what was written, with <paramref name="state"/>; null marks the commit as not a finished index (a rebuild in progress).</summary>
    void Commit(IndexState? state);

    /// <summary>
    /// Merges away the documents replaced since the last merge, so they stop counting in the statistics ranking uses
    /// (two servers that applied the same changes in different ways then rank alike again).
    /// </summary>
    void MergeDeletes();

    /// <summary>Every document searches see, in no particular order.</summary>
    IReadOnlyList<SearchDocument> Documents();
}
~~~~

Create `src/Vitals.Search/Index/IndexFields.cs`:

~~~~csharp
using System.Text.Json;
using Lucene.Net.Documents;
using Lucene.Net.Util;
using Vitals.Core.Search;

namespace Vitals.Search.Index;

/// <summary>
/// How a <see cref="SearchDocument"/> is held in Lucene. Its text goes into five analyzed fields, one per weight, which
/// queries boost (a system's name or alias ×10, a component's ×5, a knowledge entry's title ×6, short values ×2, long
/// text ×1); its exact terms into a keyword field; what filters it into doc values (kind, type, class, template, owner,
/// environments, archived); and the whole document, as JSON, into one stored field, which results and snippets read.
/// </summary>
public static class IndexFields
{
    public const string Id = "id";
    public const string System = "system";
    public const string Kind = "kind";
    public const string Type = "type";
    public const string Class = "class";
    public const string Template = "template";
    public const string Owner = "owner";
    public const string Environment = "environment";
    public const string Archived = "archived";
    public const string Exact = "exact";
    public const string Stored = "doc";

    public const string SystemName = "name10";
    public const string ComponentName = "name5";
    public const string KnowledgeTitle = "title6";
    public const string Short = "short2";
    public const string Long = "long1";

    /// <summary>The analyzed fields, with their boosts, strongest first.</summary>
    public static IReadOnlyList<(string Field, float Boost)> Weighted { get; } =
        [(SystemName, 10f), (KnowledgeTitle, 6f), (ComponentName, 5f), (Short, 2f), (Long, 1f)];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string FieldOf(SearchPartKind kind) => kind switch
    {
        SearchPartKind.SystemName => SystemName,
        SearchPartKind.ComponentName => ComponentName,
        SearchPartKind.KnowledgeTitle => KnowledgeTitle,
        SearchPartKind.Short => Short,
        _ => Long,
    };

    public static string KindName(SearchHitKind kind) => kind switch
    {
        SearchHitKind.System => "system",
        SearchHitKind.Component => "component",
        SearchHitKind.Field => "field",
        SearchHitKind.KnowledgeEntry => "knowledgeEntry",
        _ => "attachment",
    };

    public static Document ToLucene(SearchDocument document)
    {
        var record = document.Record;
        var lucene = new Document
        {
            new StringField(Id, document.Id, Field.Store.YES),
            new StringField(System, record.SystemId.ToString(), Field.Store.NO),
            new StringField(Kind, KindName(document.Kind), Field.Store.NO),
            new SortedDocValuesField(Kind, new BytesRef(KindName(document.Kind))),
            new StringField(Archived, record.IsArchived ? "true" : "false", Field.Store.NO),
            new SortedDocValuesField(Archived, new BytesRef(record.IsArchived ? "true" : "false")),
            new SortedDocValuesField(Template, new BytesRef(record.TemplateId.ToString())),
            new StoredField(Stored, JsonSerializer.Serialize(document, Json)),
        };
        AddValue(lucene, Type, record.TypeCode);
        AddValue(lucene, Class, record.ClassCode);
        AddValue(lucene, Owner, record.OwnerName?.Trim());
        foreach (var environment in record.Environments.Distinct(StringComparer.Ordinal))
        {
            lucene.Add(new SortedSetDocValuesField(Environment, new BytesRef(environment)));
        }

        foreach (var part in document.Parts)
        {
            lucene.Add(new TextField(FieldOf(part.Kind), part.Text, Field.Store.NO));
        }

        foreach (var term in document.Exact.Select(t => t.Term).Distinct(StringComparer.Ordinal))
        {
            lucene.Add(new StringField(Exact, term, Field.Store.NO));
        }

        return lucene;
    }

    public static SearchDocument FromLucene(Document document) =>
        JsonSerializer.Deserialize<SearchDocument>(document.Get(Stored), Json)
        ?? throw new InvalidDataException($"The stored search document {document.Get(Id)} is empty.");

    private static void AddValue(Document document, string field, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            document.Add(new SortedDocValuesField(field, new BytesRef(value)));
        }
    }
}
~~~~

Create `src/Vitals.Search/Index/IndexState.cs`:

~~~~csharp
using System.Globalization;
using System.Text.Json;
using Vitals.Core.Search;

namespace Vitals.Search.Index;

/// <summary>
/// What an index was built from and how far it has applied the change feed: its document format, the shared rebuild
/// generation it was built for, and the feed cursor (the last sequence applied and the gaps still waited for). It is
/// committed with the index itself (Lucene's commit data), so the two can never disagree; an index whose last commit
/// has none (new, damaged and remade, or stopped in the middle of a rebuild) has no state, and is rebuilt.
/// </summary>
public sealed record IndexState(int Format, long Generation, long LastSequence, IReadOnlyList<FeedGap> Gaps)
{
    private const string FormatKey = "vitals.format";
    private const string GenerationKey = "vitals.generation";
    private const string LastKey = "vitals.last";
    private const string GapsKey = "vitals.gaps";

    public Dictionary<string, string> ToCommitData() => new(StringComparer.Ordinal)
    {
        [FormatKey] = Format.ToString(CultureInfo.InvariantCulture),
        [GenerationKey] = Generation.ToString(CultureInfo.InvariantCulture),
        [LastKey] = LastSequence.ToString(CultureInfo.InvariantCulture),
        [GapsKey] = JsonSerializer.Serialize(Gaps),
    };

    /// <summary>The state in a commit's data, or null when there is none or it can't be read.</summary>
    public static IndexState? From(IDictionary<string, string>? data)
    {
        if (data is null
            || !data.TryGetValue(FormatKey, out var format) || !int.TryParse(format, NumberStyles.None, CultureInfo.InvariantCulture, out var formatVersion)
            || !data.TryGetValue(GenerationKey, out var generation) || !long.TryParse(generation, NumberStyles.None, CultureInfo.InvariantCulture, out var generationNumber)
            || !data.TryGetValue(LastKey, out var last) || !long.TryParse(last, NumberStyles.None, CultureInfo.InvariantCulture, out var lastSequence)
            || !data.TryGetValue(GapsKey, out var gapsJson))
        {
            return null;
        }

        try
        {
            return new IndexState(formatVersion, generationNumber, lastSequence, JsonSerializer.Deserialize<List<FeedGap>>(gapsJson) ?? []);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
~~~~

Create `src/Vitals.Search/Index/SearchIndex.cs`:

~~~~csharp
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Search.Similarities;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Vitals.Core.Search;
using LuceneDirectory = Lucene.Net.Store.Directory;

namespace Vitals.Search.Index;

/// <summary>
/// The Lucene.NET index in a folder of its own on the server's disk (<c>Search:IndexPath</c>, the index itself in its
/// <c>lucene</c> folder, which is the only thing ever deleted). Scored with BM25. <see cref="Open"/> must be called
/// before anything else; until it succeeds the index is empty and searches say it is being rebuilt. Closing it drops
/// whatever wasn't committed: the indexer commits after each batch, with the state that batch reached.
/// </summary>
public sealed partial class SearchIndex : ISearchIndex, IDisposable
{
    public const string LuceneFolder = "lucene";

    private static readonly IDictionary<string, string> Unfinished = new Dictionary<string, string>(StringComparer.Ordinal) { ["vitals.unfinished"] = "true" };

    private readonly Func<LuceneDirectory> _directory;
    private readonly string? _folder;
    private readonly object _gate = new();
    private LuceneDirectory? _open;
    private IndexWriter? _writer;
    private SearcherManager? _searchers;

    /// <summary>An index under <paramref name="indexPath"/> (in its <see cref="LuceneFolder"/> folder).</summary>
    public SearchIndex(string indexPath)
    {
        _folder = Path.Combine(indexPath, LuceneFolder);
        _directory = () => FSDirectory.Open(new DirectoryInfo(_folder));
    }

    private SearchIndex(Func<LuceneDirectory> directory) => _directory = directory;

    /// <summary>An index in memory, for tests.</summary>
    public static SearchIndex InMemory()
    {
        var directory = new RAMDirectory();
        var index = new SearchIndex(() => directory);
        index.Open();
        return index;
    }

    public bool IsOpen => _searchers is not null;

    public bool Rebuilding { get; set; }

    public IndexState? State { get; private set; }

    public int Count => Read(searcher => searcher.IndexReader.NumDocs, 0);

    /// <summary>
    /// Opens the index, creating it when there is none; an index already open stays as it is. An index that can't be
    /// read is deleted and made again (<see cref="IndexOpening.Reset"/>); one another process holds is left alone
    /// (<see cref="IndexOpening.Locked"/>).
    /// </summary>
    public IndexOpening Open()
    {
        lock (_gate)
        {
            if (IsOpen)
            {
                return IndexOpening.Opened;
            }

            try
            {
                OpenCore();
                return IndexOpening.Opened;
            }
            catch (LockObtainFailedException)
            {
                Close(rollback: true);
                return IndexOpening.Locked;
            }
            catch (Exception) when (_folder is not null)
            {
                Close(rollback: true);
                if (System.IO.Directory.Exists(_folder))
                {
                    System.IO.Directory.Delete(_folder, recursive: true);
                }

                OpenCore();
                return IndexOpening.Reset;
            }
        }
    }

    public void Replace(IReadOnlyCollection<Guid> systemIds, IEnumerable<SearchDocument> documents)
    {
        var writer = Writer();
        foreach (var id in systemIds)
        {
            writer.DeleteDocuments(new Term(IndexFields.System, id.ToString()));
        }

        foreach (var document in documents)
        {
            writer.AddDocument(IndexFields.ToLucene(document));
        }
    }

    public void Clear() => Writer().DeleteAll();

    public void Refresh() => _searchers?.MaybeRefreshBlocking();

    public void Commit(IndexState? state)
    {
        var writer = Writer();
        writer.SetCommitData(state?.ToCommitData() ?? Unfinished);
        writer.Commit();
        State = state;
        _searchers!.MaybeRefreshBlocking();
    }

    public void MergeDeletes()
    {
        var writer = Writer();
        writer.ForceMergeDeletes();
        writer.Commit();
        _searchers!.MaybeRefreshBlocking();
    }

    public IReadOnlyList<SearchDocument> Documents() => Read(
        searcher =>
        {
            var documents = new List<SearchDocument>();
            var reader = searcher.IndexReader;
            var live = MultiFields.GetLiveDocs(reader);
            for (var i = 0; i < reader.MaxDoc; i++)
            {
                if (live is null || live.Get(i))
                {
                    documents.Add(IndexFields.FromLucene(reader.Document(i)));
                }
            }

            return (IReadOnlyList<SearchDocument>)documents;
        },
        []);

    /// <summary>Every word and term in every field of the index (the secret-value test reads them all).</summary>
    internal IReadOnlyList<string> Terms() => Read(
        searcher =>
        {
            var terms = new List<string>();
            var fields = MultiFields.GetFields(searcher.IndexReader);
            foreach (var field in fields ?? Enumerable.Empty<string>())
            {
                var termsEnum = fields!.GetTerms(field).GetEnumerator();
                while (termsEnum.MoveNext())
                {
                    terms.Add($"{field}:{termsEnum.Term.Utf8ToString()}");
                }
            }

            return (IReadOnlyList<string>)terms;
        },
        []);

    public void Dispose()
    {
        lock (_gate)
        {
            Close(rollback: true);
        }
    }

    /// <summary>Runs <paramref name="read"/> with a searcher; <paramref name="closed"/> when the index isn't open.</summary>
    private T Read<T>(Func<IndexSearcher, T> read, T closed)
    {
        if (_searchers is not { } searchers)
        {
            return closed;
        }

        var searcher = searchers.Acquire();
        try
        {
            return read(searcher);
        }
        finally
        {
            searchers.Release(searcher);
        }
    }

    private IndexWriter Writer() => _writer ?? throw new InvalidOperationException("The search index isn't open.");

    private void OpenCore()
    {
        _open = _directory();
        var config = new IndexWriterConfig(LuceneVersion.LUCENE_48, VitalsAnalyzer.Instance)
        {
            OpenMode = OpenMode.CREATE_OR_APPEND,
            Similarity = new BM25Similarity(),
        };
        _writer = new IndexWriter(_open, config);
        State = IndexState.From(_writer.CommitData);
        _searchers = new SearcherManager(_writer, true, new Bm25Searchers());

        // Read something, so an index that opens but can't be read is found now rather than by the first search.
        Read(searcher => searcher.Search(new MatchAllDocsQuery(), 1).ScoreDocs.Select(d => searcher.Doc(d.Doc).Get(IndexFields.Stored)).ToList(), []);
    }

    private void Close(bool rollback)
    {
        _searchers?.Dispose();
        _searchers = null;
        if (_writer is { } writer)
        {
            if (rollback)
            {
                writer.Rollback();
            }
            else
            {
                writer.Dispose();
            }
        }

        _writer = null;
        if (_folder is not null)
        {
            _open?.Dispose();
        }

        _open = null;
        State = null;
    }

    private sealed class Bm25Searchers : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader reader) => new(reader) { Similarity = new BM25Similarity() };
    }
}
~~~~

Create `src/Vitals.Search/Index/VitalsAnalyzer.cs`:

~~~~csharp
using Lucene.Net.Analysis;
using Lucene.Net.Analysis.Core;
using Lucene.Net.Analysis.Miscellaneous;
using Lucene.Net.Analysis.Util;
using Lucene.Net.Util;

namespace Vitals.Search.Index;

/// <summary>
/// How text becomes words, the same way for documents and queries: runs of letters and digits (so
/// <c>sqlclus01-n1.riverton.example</c> is <c>sqlclus01</c>, <c>n1</c>, <c>riverton</c>, <c>example</c>, and
/// <c>svc_harbor_sftp</c> is <c>svc</c>, <c>harbor</c>, <c>sftp</c>), lower case, accents folded (<c>café</c> is
/// <c>cafe</c>). No stemming: partial words and typos are matched by prefix and fuzzy queries instead. A field's values
/// sit 100 positions apart, so a phrase never spans two values.
/// </summary>
public sealed class VitalsAnalyzer : Analyzer
{
    public static VitalsAnalyzer Instance { get; } = new();

    protected override TokenStreamComponents CreateComponents(string fieldName, TextReader reader)
    {
        var words = new WordTokenizer(reader);
        TokenStream stream = new LowerCaseFilter(LuceneVersion.LUCENE_48, words);
        stream = new ASCIIFoldingFilter(stream);
        return new TokenStreamComponents(words, stream);
    }

    public override int GetPositionIncrementGap(string fieldName) => 100;

    /// <summary>The words of <paramref name="text"/>, as the index holds them.</summary>
    public static List<string> Words(string text)
    {
        var words = new List<string>();
        using var stream = Instance.GetTokenStream(string.Empty, text);
        var term = stream.AddAttribute<Lucene.Net.Analysis.TokenAttributes.ICharTermAttribute>();
        stream.Reset();
        while (stream.IncrementToken())
        {
            words.Add(term.ToString());
        }

        stream.End();
        return words;
    }

    private sealed class WordTokenizer(TextReader reader) : CharTokenizer(LuceneVersion.LUCENE_48, reader)
    {
        protected override bool IsTokenChar(int c) => System.Text.Rune.TryCreate(c, out var rune) && System.Text.Rune.IsLetterOrDigit(rune);
    }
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
Passed!  - Failed:     0, Passed:    44, Skipped:     0, Total:    44
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   774, Skipped:     0, Total:   774
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add Directory.Packages.props src/Vitals.Search/Index/ISearchIndex.cs src/Vitals.Search/Index/IndexFields.cs src/Vitals.Search/Index/IndexState.cs src/Vitals.Search/Index/SearchIndex.cs src/Vitals.Search/Index/VitalsAnalyzer.cs src/Vitals.Search/Vitals.Search.csproj
git add tests/Vitals.Search.Tests/Index/SearchIndexTests.cs tests/Vitals.Search.Tests/Support/Docs.cs
git commit -q -F - <<'EOF'
feat(search): the Lucene.NET index: documents a system at a time, its state committed with it, remade when it can't be read

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 8: Each server's indexer

Decisions 53, 54 and 55. `SearchOptions` (`Search:IndexPath`, `PollSeconds`, `BatchSize`, `RebuildBatchSize`),
`SearchIndexer` (open, rebuild when needed, catch up, trim hourly, back off after failures), the index folder checked at
startup, the API's test hosts each with an index folder of their own, and the end-to-end run's own folder. The tests
drive the indexer with `RunOnceAsync`, beside its background loop: a save reaches the index; two servers on one file
database end up with the same documents; a rebuild asked for, an index of another format, one further behind than the
feed keeps and one ahead of its database are rebuilt; a damaged index is rebuilt when VITALS starts; an index another
process holds is opened once it is let go; a change committed
after a later one is still applied, across a restart; a feed trimmed empty makes one rebuild, not one a poll; old rows
are trimmed; and a folder inside the web root stops startup.

**Files:**
- Create: `src/Vitals.Api/Search/SearchIndexer.cs`, `src/Vitals.Api/Search/SearchOptions.cs`
- Modify: `client/e2e/start-vitals.mjs`, `src/Vitals.Api/Hosting/StartupWork.cs`, `src/Vitals.Api/Search/SearchSetup.cs`
- Test: `tests/Vitals.Api.Tests/SearchIndexerTests.cs`, `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

~~~~csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), attachments in a temporary folder that is
/// deleted with the factory (and bulk exports in another), and a rate limit high enough never to get in a test's way. Neither reference data nor
/// sample data is seeded, even when a test switches to the Development environment, so tests never depend on their
/// content: they add what they need (<see cref="ReferenceData"/>), and seeding tests turn them on
/// (<c>Seed:ReferenceData</c>, <c>Seed:SampleData</c>). No hosting startup assembly runs, so SpaProxy never starts the
~~~~

with:

~~~~csharp
/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), attachments in a temporary folder that is
/// deleted with the factory (and bulk exports in another, and each host's search index in one of its own), and a rate
/// limit high enough never to get in a test's way. Neither reference data nor
/// sample data is seeded, even when a test switches to the Development environment, so tests never depend on their
/// content: they add what they need (<see cref="ReferenceData"/>), and seeding tests turn them on
/// (<c>Seed:ReferenceData</c>, <c>Seed:SampleData</c>). No hosting startup assembly runs, so SpaProxy never starts the
~~~~

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

~~~~csharp
    /// <summary>Where this factory's hosts keep bulk exports' files (deleted with the factory).</summary>
    public string BulkExportsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:AttachmentsPath", AttachmentsPath);
        builder.UseSetting("Storage:BulkExportsPath", BulkExportsPath);
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:ReferenceData", "false");
~~~~

with:

~~~~csharp
    /// <summary>Where this factory's hosts keep bulk exports' files (deleted with the factory).</summary>
    public string BulkExportsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");

    /// <summary>
    /// The search index folders of this factory's hosts: one each, as each server has its own (a host made with
    /// <c>With</c> gets another). Deleted with the factory.
    /// </summary>
    public List<string> IndexPaths { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:AttachmentsPath", AttachmentsPath);
        builder.UseSetting("Storage:BulkExportsPath", BulkExportsPath);
        var indexPath = Path.Combine(Path.GetTempPath(), $"vitals-test-search-{Guid.CreateVersion7():N}");
        lock (IndexPaths)
        {
            IndexPaths.Add(indexPath);
        }

        builder.UseSetting("Search:IndexPath", indexPath);
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:ReferenceData", "false");
~~~~

In `tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs`, replace:

~~~~csharp
        {
            Directory.Delete(BulkExportsPath, recursive: true);
        }
    }
}

~~~~

with:

~~~~csharp
        {
            Directory.Delete(BulkExportsPath, recursive: true);
        }

        foreach (var indexPath in disposing ? IndexPaths : [])
        {
            if (Directory.Exists(indexPath))
            {
                Directory.Delete(indexPath, recursive: true);
            }
        }
    }
}

~~~~

Create `tests/Vitals.Api.Tests/SearchIndexerTests.cs`:

~~~~csharp
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Api.Auth;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Search;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// Each server's indexer (sub-project 4 spec 4 and 6): it builds its index from the database, follows the change feed,
/// rebuilds when asked or when its index can't be used, and two servers on one database end up with the same index.
/// </summary>
public class SearchIndexerTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static async Task<IReadOnlyList<SearchDocument>> CaughtUpAsync(WebApplicationFactory<Program> host)
    {
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        return host.Services.GetRequiredService<ISearchIndex>().Documents();
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    [Fact]
    public async Task The_index_follows_every_save()
    {
        await using var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var system = await editor.CreateSystemAsync(templates.System, "Harbor HR");

        Assert.Contains(await CaughtUpAsync(host), d => d.Id == $"record:{system.Id()}" && d.Title == "Harbor HR");

        var update = RecordApi.UpdateOf(system);
        update["name"] = "Harbor HR Cloud";
        Assert.True((await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).IsSuccessStatusCode);

        Assert.Equal("Harbor HR Cloud", Assert.Single(await CaughtUpAsync(host), d => d.Id == $"record:{system.Id()}").Title);
        var index = host.Services.GetRequiredService<ISearchIndex>();
        Assert.Equal(await InScopeAsync(host, s => s.GetRequiredService<SearchFeed>().LastSequenceAsync()), index.State!.LastSequence);
        Assert.False(index.Rebuilding);
    }

    [Fact]
    public async Task Two_servers_on_one_database_end_up_with_the_same_index()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            await using var first = factory.With(database);
            await using var second = factory.With(database);
            var templates = await first.ReferenceDataAsync();
            var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
            var harbor = await editor.CreateSystemAsync(templates.System, "Harbor HR");
            await editor.CreateSystemAsync(templates.System, "Riverton ERP");
            Assert.True((await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/knowledge-entries", new { title = "Payroll export fails", solution = "<p>Restart it.</p>" })).IsSuccessStatusCode);

            var onFirst = await CaughtUpAsync(first);
            var onSecond = await CaughtUpAsync(second);

            Assert.Equal(3, onFirst.Count);
            Assert.Equal(Json(onFirst), Json(onSecond));
            Assert.NotEqual(
                first.Services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath,
                second.Services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_rebuild_asked_for_rebuilds_the_index_then_it_catches_up()
    {
        await using var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var before = await CaughtUpAsync(host);

        var generation = await InScopeAsync(host, s => s.GetRequiredService<SearchFeed>().RaiseGenerationAsync());
        await editor.CreateSystemAsync(templates.System, "Riverton ERP");

        var after = await CaughtUpAsync(host);
        Assert.Equal(generation, host.Services.GetRequiredService<ISearchIndex>().State!.Generation);
        Assert.Equal(before.Count + 1, after.Count);
        Assert.Contains(after, d => d.Title == "Riverton ERP");
    }

    [Theory]
    [InlineData("format")]
    [InlineData("trimmed")]
    [InlineData("ahead")]
    public async Task An_index_built_by_another_version_too_far_behind_or_from_another_database_is_rebuilt(string why)
    {
        await using var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var expected = Json(await CaughtUpAsync(host));
        var index = host.Services.GetRequiredService<ISearchIndex>();
        var state = index.State!;
        index.Clear();
        switch (why)
        {
            case "format":
                index.Commit(state with { Format = ISearchIndex.FormatVersion + 1 });
                break;
            case "trimmed":
                index.Commit(state);
                await InScopeAsync(host, async s =>
                {
                    var db = s.GetRequiredService<VitalsDbContext>();
                    db.Counters.Add(new CounterEntity { Name = SearchFeed.TrimmedThroughName, Value = state.LastSequence + 1 });
                    return await db.SaveChangesAsync();
                });
                break;
            default:
                index.Commit(state with { LastSequence = state.LastSequence + 1000 });
                break;
        }

        Assert.Equal(expected, Json(await CaughtUpAsync(host)));
        Assert.Equal(ISearchIndex.FormatVersion, index.State!.Format);
    }

    [Fact]
    public async Task A_damaged_index_is_rebuilt_when_vitals_starts()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        var indexPath = ("Search:IndexPath", (string?)Path.Combine(folder, "search"));
        try
        {
            string expected;
            await using (var before = factory.With(database, indexPath))
            {
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                await editor.CreateSystemAsync(templates.System, "Harbor HR");
                expected = Json(await CaughtUpAsync(before));
            }

            foreach (var file in Directory.GetFiles(Path.Combine(folder, "search", SearchIndex.LuceneFolder), "segments_*"))
            {
                File.WriteAllBytes(file, [1, 2, 3, 4, 5, 6, 7, 8]);
            }

            var logs = new LogCollector();
            await using var after = factory.With(database, indexPath).WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
            Assert.Equal(expected, Json(await CaughtUpAsync(after)));
            Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("could not be read, so it was deleted and is being rebuilt", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_change_committed_after_a_later_one_is_still_applied_even_across_a_restart()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        var indexPath = ("Search:IndexPath", (string?)Path.Combine(folder, "search"));
        try
        {
            Guid harbor;
            long last;
            await using (var before = factory.With(database, indexPath))
            {
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                harbor = (await editor.CreateSystemAsync(templates.System, "Harbor HR")).Id();
                var erp = (await editor.CreateSystemAsync(templates.System, "Riverton ERP")).Id();
                await CaughtUpAsync(before);
                last = before.Services.GetRequiredService<ISearchIndex>().State!.LastSequence;

                // Two saves: Harbor HR's takes number last + 1 but hasn't committed yet; Riverton ERP's, last + 2, has.
                await RenameAsync(before, harbor, "Harbor HR Cloud");
                await RenameAsync(before, erp, "Riverton ERP 2");
                await AddChangeAsync(before, last + 2, erp);

                var documents = await CaughtUpAsync(before);
                Assert.Contains(documents, d => d.Title == "Riverton ERP 2");
                Assert.Contains(documents, d => d.Title == "Harbor HR");
                Assert.Equal([new FeedGap(last + 1, last + 1, before.Services.GetRequiredService<ISearchIndex>().State!.Gaps[0].Since)], before.Services.GetRequiredService<ISearchIndex>().State!.Gaps);
            }

            await using var after = factory.With(database, indexPath);
            await AddChangeAsync(after, last + 1, harbor);

            Assert.Contains(await CaughtUpAsync(after), d => d.Title == "Harbor HR Cloud");
            Assert.Empty(after.Services.GetRequiredService<ISearchIndex>().State!.Gaps);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        static Task<int> RenameAsync(WebApplicationFactory<Program> host, Guid id, string name) =>
            InScopeAsync(host, s => s.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Id == id).ExecuteUpdateAsync(u => u.SetProperty(r => r.Name, name)));

        static Task<int> AddChangeAsync(WebApplicationFactory<Program> host, long sequence, Guid recordId) =>
            InScopeAsync(host, async s =>
            {
                var db = s.GetRequiredService<VitalsDbContext>();
                db.SearchChanges.Add(new SearchChangeEntity { Sequence = sequence, EntityKind = SearchEntityKind.Record, EntityId = recordId, RecordId = recordId, Change = SearchChangeKind.Updated, At = DateTime.UtcNow });
                return await db.SaveChangesAsync();
            });
    }

    [Fact]
    public async Task A_feed_trimmed_empty_makes_one_rebuild_not_one_a_poll()
    {
        var logs = new LogCollector();
        await using var host = factory.With().WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        await editor.CreateSystemAsync(templates.System, "Harbor HR");
        await CaughtUpAsync(host);

        // A week without changes: every row is trimmed.
        await InScopeAsync(host, async s =>
        {
            var db = s.GetRequiredService<VitalsDbContext>();
            await db.SearchChanges.ExecuteUpdateAsync(u => u.SetProperty(c => c.At, DateTime.UtcNow.AddDays(-8)));
            return await s.GetRequiredService<SearchFeed>().TrimAsync();
        });
        var rebuildsBefore = logs.Entries.Count(e => e.Message.StartsWith("Rebuilding the search index", StringComparison.Ordinal));
        await CaughtUpAsync(host);
        await CaughtUpAsync(host);
        await CaughtUpAsync(host);

        Assert.Equal(rebuildsBefore, logs.Entries.Count(e => e.Message.StartsWith("Rebuilding the search index", StringComparison.Ordinal)));
        Assert.Contains(await CaughtUpAsync(host), d => d.Title == "Harbor HR");
    }

    [Fact]
    public async Task An_index_another_process_holds_is_opened_once_it_is_let_go()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        try
        {
            var holder = new SearchIndex(folder);
            Assert.Equal(IndexOpening.Opened, holder.Open());
            var logs = new LogCollector();
            await using var host = factory.With(("Search:IndexPath", folder)).WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
            var templates = await host.ReferenceDataAsync();
            var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
            await editor.CreateSystemAsync(templates.System, "Harbor HR");
            var indexer = host.Services.GetRequiredService<SearchIndexer>();

            Assert.False(await indexer.RunOnceAsync());
            Assert.True(host.Services.GetRequiredService<ISearchIndex>().Rebuilding);
            Assert.Contains(logs.Entries, e => e.Level == LogLevel.Critical && e.Message.Contains("is in use by another process", StringComparison.Ordinal));

            holder.Dispose();

            Assert.True(await indexer.RunOnceAsync());
            Assert.False(host.Services.GetRequiredService<ISearchIndex>().Rebuilding);
            Assert.Contains(host.Services.GetRequiredService<ISearchIndex>().Documents(), d => d.Title == "Harbor HR");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Changes_older_than_a_week_are_trimmed()
    {
        await using var host = factory.With();
        await InScopeAsync(host, async s =>
        {
            var db = s.GetRequiredService<VitalsDbContext>();
            db.SearchChanges.Add(new SearchChangeEntity { EntityKind = SearchEntityKind.Record, EntityId = Guid.NewGuid(), RecordId = Guid.NewGuid(), Change = SearchChangeKind.Updated, At = DateTime.UtcNow.AddDays(-8) });
            return await db.SaveChangesAsync();
        });

        host.Services.GetRequiredService<SearchIndexer>().TrimNext();
        await CaughtUpAsync(host);

        Assert.False(await InScopeAsync(host, s => s.GetRequiredService<VitalsDbContext>().SearchChanges.AnyAsync(c => c.At < DateTime.UtcNow.AddDays(-7))));
    }

    [Fact]
    public void An_index_folder_inside_the_web_root_stops_startup()
    {
        var environment = factory.Services.GetRequiredService<IWebHostEnvironment>();
        var folder = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "search");
        var host = factory.With(("Search:IndexPath", folder));

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal($"VITALS cannot keep its search index in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch it. Set Search:IndexPath to a folder of its own on this server's disk, such as App_Data/search.", error.Message);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void Test_hosts_keep_their_index_in_a_temporary_folder_of_their_own()
    {
        var path = factory.Services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath;

        Assert.Contains(path, factory.IndexPaths);
        Assert.StartsWith(Path.GetTempPath(), path, StringComparison.Ordinal);
    }

    private static string Json(IEnumerable<SearchDocument> documents) =>
        JsonSerializer.Serialize(documents.OrderBy(d => d.Id, StringComparer.Ordinal));
}
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0246: The type or namespace name 'SearchIndexer' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'SearchOptions' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The options, the indexer, the startup check and the end-to-end folder**

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
// Starts VITALS for the end-to-end tests the way a developer does, with `dotnet run` (the API and, through SpaProxy,
// the Angular dev server on http://localhost:4200), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, the bulk exports' files, a secret key made for this run and the home folder
// (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or ~/.aspnet. The
// development environment adds the sample data and the admin account. Playwright starts this script and stops it after
// the run; the folder is removed then.
~~~~

with:

~~~~js
// Starts VITALS for the end-to-end tests the way a developer does, with `dotnet run` (the API and, through SpaProxy,
// the Angular dev server on http://localhost:4200), but on data of its own: a new temporary folder holds the SQLite
// database, the attachments, the bulk exports' files, the search index, a secret key made for this run and the home folder
// (data-protection keys, user-secrets), so nothing touches the developer's database, user-secrets or ~/.aspnet. The
// development environment adds the sample data and the admin account. Playwright starts this script and stops it after
// the run; the folder is removed then.
~~~~

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  Storage__AttachmentsPath: join(run, 'attachments'),
  Storage__BulkExportsPath: join(run, 'bulk-exports'),
  Secrets__ActiveKeyId: 'e2e',
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
};
~~~~

with:

~~~~js
  ConnectionStrings__Vitals: `Data Source=${join(run, 'vitals.db')}`,
  Storage__AttachmentsPath: join(run, 'attachments'),
  Storage__BulkExportsPath: join(run, 'bulk-exports'),
  Search__IndexPath: join(run, 'search'),
  Secrets__ActiveKeyId: 'e2e',
  Secrets__Keys__e2e: randomBytes(32).toString('base64'),
};
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Data;
using Vitals.Data.Seeding;

~~~~

with:

~~~~csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Search;
using Vitals.Data;
using Vitals.Data.Seeding;

~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
    public const string SampleDataOutsideDevelopmentKey = "Seed:SampleDataOutsideDevelopment";

    /// <summary>
    /// The startup order of spec 3: the secret key (created in Development when there is none), the attachments folder
    /// and the bulk exports folder (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
    /// secret value, so the key comes first), then a warning about stored secret values whose key is gone.
    /// </summary>
~~~~

with:

~~~~csharp
    public const string SampleDataOutsideDevelopmentKey = "Seed:SampleDataOutsideDevelopment";

    /// <summary>
    /// The startup order of spec 3: the secret key (created in Development when there is none), the attachments folder,
    /// the bulk exports folder and the search index folder (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
    /// secret value, so the key comes first), then a warning about stored secret values whose key is gone.
    /// </summary>
~~~~

In `src/Vitals.Api/Hosting/StartupWork.cs`, replace:

~~~~csharp
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);
~~~~

with:

~~~~csharp
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);
        SearchSetup.CheckIndexFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);
~~~~

In `src/Vitals.Api/Search/SearchSetup.cs`, replace:

~~~~csharp
using Vitals.Api.Hosting;
using Vitals.Core.Search;
using Vitals.Search.Extraction;

namespace Vitals.Api.Search;

/// <summary>Search (sub-project 4): attachments' text read at upload with the extractors, and the one-off pass over older files.</summary>
public static class SearchSetup
{
    public static WebApplicationBuilder AddVitalsSearch(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        if (!BuildTimeDocument.IsGenerating)
        {
            builder.Services.AddHostedService<AttachmentTextBackfill>();
        }

        return builder;
    }
}
~~~~

with:

~~~~csharp
using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Core.Search;
using Vitals.Search.Extraction;
using Vitals.Search.Index;

namespace Vitals.Api.Search;

/// <summary>
/// Search (sub-project 4): attachments' text read at upload with the extractors, the one-off pass over older files,
/// this server's index (<see cref="SearchOptions.IndexPath"/>, resolved against the content root as the database is)
/// and its indexer.
/// </summary>
public static class SearchSetup
{
    public static WebApplicationBuilder AddVitalsSearch(this WebApplicationBuilder builder)
    {
        var contentRoot = builder.Environment.ContentRootPath;
        builder.Services.AddOptions<SearchOptions>()
            .BindConfiguration(SearchOptions.Section)
            .PostConfigure(options =>
            {
                if (!string.IsNullOrWhiteSpace(options.IndexPath) && !Path.IsPathRooted(options.IndexPath))
                {
                    options.IndexPath = Path.GetFullPath(Path.Combine(contentRoot, options.IndexPath));
                }
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<SearchOptions>, SearchOptionsValidation>();
        builder.Services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        builder.Services.AddSingleton(services => new SearchIndex(services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath));
        builder.Services.AddSingleton<ISearchIndex>(services => services.GetRequiredService<SearchIndex>());
        builder.Services.AddSingleton<SearchIndexer>();
        if (!BuildTimeDocument.IsGenerating)
        {
            builder.Services.AddHostedService<AttachmentTextBackfill>();
            builder.Services.AddHostedService(services => services.GetRequiredService<SearchIndexer>());
        }

        return builder;
    }

    /// <summary>
    /// Creates the index folder when it is missing (for VITALS' own account only, where the system has such
    /// permissions) and checks it before anything is indexed: never the folder that holds VITALS itself, never inside
    /// the web root (whose files are served to anyone, and the index holds every record's and attachment's text), and
    /// writable. A folder that fails stops startup (logged as Critical).
    /// </summary>
    public static void CheckIndexFolder(IServiceProvider services, string contentRoot, string webRoot, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath;
        var own = $"Set {SearchOptions.Section}:IndexPath to a folder of its own on this server's disk, such as App_Data/search.";
        string? problem = null;
        Exception? error = null;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot)) + Path.DirectorySeparatorChar;
            var web = Path.TrimEndingDirectorySeparator(Path.GetFullPath(webRoot)) + Path.DirectorySeparatorChar;
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (root.StartsWith(full, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep its search index in {folder}: it holds VITALS itself. {own}";
            }
            else if (full.StartsWith(web, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep its search index in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch it. {own}";
            }
            else
            {
                if (OperatingSystem.IsWindows())
                {
                    Directory.CreateDirectory(folder);
                }
                else
                {
                    Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }

                var probe = Path.Combine(folder, $".write-check-{Guid.NewGuid():N}");
                File.WriteAllBytes(probe, []);
                File.Delete(probe);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex;
            problem = $"VITALS cannot write its search index to {folder}. {own}";
        }

        if (problem is not null)
        {
            logger.LogCritical(error, "{Problem} VITALS cannot start.", problem);
            throw new InvalidOperationException(problem, error);
        }
    }

    private sealed class SearchOptionsValidation : IValidateOptions<SearchOptions>
    {
        public ValidateOptionsResult Validate(string? name, SearchOptions options) =>
            options.Problems() is { Count: > 0 } problems ? ValidateOptionsResult.Fail(problems) : ValidateOptionsResult.Success;
    }
}
~~~~

Create `src/Vitals.Api/Search/SearchIndexer.cs`:

~~~~csharp
using Microsoft.Extensions.Options;
using Vitals.Core.Search;
using Vitals.Data.Search;
using Vitals.Search.Index;

namespace Vitals.Api.Search;

/// <summary>
/// This server's indexer (sub-project 4 spec 4, "Applying changes"). It opens the index (an index that can't be read
/// is remade empty), then every <see cref="SearchOptions.PollSeconds"/>:
/// <list type="bullet">
/// <item>rebuilds the index from the database when it has no finished build, was built by another version of VITALS,
/// is older than the shared rebuild generation (<c>POST search/rebuild</c>), is further behind than the change feed
/// has been trimmed, or is ahead of the database (pointed at another one); while it rebuilds, searches answer from
/// what it has so far and say so;</item>
/// <item>otherwise applies the change feed's new rows, and the rows that have turned up in its gaps: each system
/// they touch is indexed again, whole, from the database as it is now, then the index is committed with the cursor
/// it reached;</item>
/// <item>and once an hour trims the feed's rows older than a week and merges away replaced documents (so they stop
/// counting in ranking).</item>
/// </list>
/// A poll that fails, or an index that can't be opened (another process holds it for a moment), is logged and tried
/// again, waiting longer each time (up to a minute); saves never wait on it.
/// </summary>
public sealed class SearchIndexer(
    SearchIndex index,
    IServiceScopeFactory scopes,
    IOptions<SearchOptions> options,
    TimeProvider clock,
    ILogger<SearchIndexer> logger) : BackgroundService
{
    public static readonly TimeSpan TrimEvery = TimeSpan.FromHours(1);

    private static readonly TimeSpan MaxBackOff = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _running = new(1, 1);
    private ChangeFeedCursor? _cursor;
    private int _openFailures;
    private DateTime _nextTrim = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = TimeSpan.FromSeconds(options.Value.PollSeconds);
            try
            {
                if (await RunOnceAsync(stoppingToken))
                {
                    failures = 0;
                }
                else
                {
                    // The index couldn't be opened (another process holds it, as for a moment while IIS recycles):
                    // try again, waiting longer each time.
                    failures++;
                    wait = TimeSpan.FromSeconds(Math.Min(MaxBackOff.TotalSeconds, Math.Pow(2, failures)));
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                failures++;
                wait = TimeSpan.FromSeconds(Math.Min(MaxBackOff.TotalSeconds, Math.Pow(2, failures)));
                logger.LogError(ex, "The search index could not be brought up to date; trying again in {Seconds} seconds. Saves go on meanwhile.", wait.TotalSeconds);
            }

            try
            {
                await Task.Delay(wait, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// One poll: the index opened the first time, a rebuild when one is needed, otherwise the feed's new rows (all of
    /// them, a batch at a time), then, once an hour, trimming the feed and merging away replaced documents. Polls never
    /// overlap. False when the index can't be opened (it is tried again on the next poll; searches meanwhile say it is
    /// being rebuilt). The rebuilding flag is cleared only by a poll that opened the index or rebuilt it.
    /// </summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await _running.WaitAsync(cancellationToken);
        try
        {
            var settled = false;
            if (!index.IsOpen)
            {
                if (!OpenIndex())
                {
                    return false;
                }

                settled = true;
            }

            await using var scope = scopes.CreateAsyncScope();
            var feed = scope.ServiceProvider.GetRequiredService<SearchFeed>();
            var source = scope.ServiceProvider.GetRequiredService<SearchDocumentSource>();
            var generation = await feed.GenerationAsync(cancellationToken);
            if (await RebuildReasonAsync(feed, generation, cancellationToken) is { } reason)
            {
                await RebuildAsync(feed, source, generation, reason, cancellationToken);
                settled = true;
            }

            while (await CatchUpAsync(feed, source, cancellationToken) is var step and not CatchUp.Done)
            {
                if (step == CatchUp.Behind)
                {
                    await RebuildAsync(feed, source, generation, "it is further behind than the change feed keeps", cancellationToken);
                    settled = true;
                }
            }

            if (settled)
            {
                index.Rebuilding = false;
            }

            var now = clock.GetUtcNow().UtcDateTime;
            if (now >= _nextTrim)
            {
                _nextTrim = now + TrimEvery;
                if (await feed.TrimAsync(cancellationToken) is > 0 and var trimmed)
                {
                    logger.LogInformation("Trimmed {Count} search changes older than a week.", trimmed);
                }

                index.MergeDeletes();
            }

            return true;
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>Makes the next poll trim the feed, whenever it last did (for tests).</summary>
    internal void TrimNext() => _nextTrim = DateTime.MinValue;

    private bool OpenIndex()
    {
        IndexOpening opening;
        try
        {
            opening = index.Open();
        }
        catch (Exception ex)
        {
            index.Rebuilding = true;
            logger.Log(_openFailures++ == 0 ? LogLevel.Critical : LogLevel.Warning, ex, "The search index at {IndexPath} could not be opened or made, so search is not available; trying again. Check that VITALS can write there.", options.Value.IndexPath);
            return false;
        }

        switch (opening)
        {
            case IndexOpening.Locked:
                index.Rebuilding = true;
                logger.Log(
                    _openFailures++ == 0 ? LogLevel.Critical : LogLevel.Warning,
                    "The search index at {IndexPath} is in use by another process, so search is not available; trying again. Each VITALS server needs an index folder of its own on its own disk ({Setting}).",
                    options.Value.IndexPath,
                    $"{SearchOptions.Section}:IndexPath");
                return false;
            case IndexOpening.Reset:
                logger.LogWarning("The search index at {IndexPath} could not be read, so it was deleted and is being rebuilt.", options.Value.IndexPath);
                break;
        }

        _cursor = null;
        _openFailures = 0;
        return true;
    }

    private async Task<string?> RebuildReasonAsync(SearchFeed feed, long generation, CancellationToken cancellationToken)
    {
        if (index.State is not { } state)
        {
            return "it has no finished build";
        }

        if (state.Format != ISearchIndex.FormatVersion)
        {
            return "it was built by another version of VITALS";
        }

        if (state.Generation < generation)
        {
            return "a rebuild was asked for";
        }

        if (state.LastSequence < await feed.TrimmedThroughAsync(cancellationToken))
        {
            return "it is further behind than the change feed keeps";
        }

        if (state.LastSequence > await feed.HighestAsync(cancellationToken))
        {
            return "it is ahead of the database (it was built from another one)";
        }

        return null;
    }

    /// <summary>
    /// Empties the index and fills it again from the database, a few systems at a time, showing each batch to searches
    /// as it goes, then commits it with the cursor read before it started (so every change made meanwhile is applied
    /// after). Until that commit the index has no finished build, so a server stopped halfway rebuilds again.
    /// </summary>
    private async Task RebuildAsync(SearchFeed feed, SearchDocumentSource source, long generation, string reason, CancellationToken cancellationToken)
    {
        index.Rebuilding = true;
        logger.LogInformation("Rebuilding the search index because {Reason}.", reason);
        var last = await feed.HighestAsync(cancellationToken);
        var gaps = await feed.RecentGapsAsync(last, cancellationToken);
        index.Clear();
        index.Commit(null);
        var systems = await source.SystemIdsAsync(cancellationToken);
        foreach (var batch in systems.Chunk(options.Value.RebuildBatchSize))
        {
            index.Replace(batch, await source.ForSystemsAsync(batch, cancellationToken));
            index.Refresh();
        }

        _cursor = new ChangeFeedCursor(last, gaps);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, generation, last, gaps));
        logger.LogInformation("Rebuilt the search index: {Systems} systems, {Documents} documents.", systems.Count, index.Count);
    }

    private enum CatchUp
    {
        /// <summary>Nothing more to apply for now.</summary>
        Done,

        /// <summary>A full batch was applied: there may be more.</summary>
        More,

        /// <summary>Rows not applied yet were trimmed meanwhile (by another server): the index must be rebuilt.</summary>
        Behind,
    }

    /// <summary>
    /// Applies one batch of the feed. How far the feed was trimmed is checked once the rows are read, so a trim by another
    /// server in between can't make rows go missing unnoticed.
    /// </summary>
    private async Task<CatchUp> CatchUpAsync(SearchFeed feed, SearchDocumentSource source, CancellationToken cancellationToken)
    {
        var state = index.State!;
        var cursor = _cursor ??= new ChangeFeedCursor(state.LastSequence, state.Gaps);
        var now = clock.GetUtcNow().UtcDateTime;
        var late = await feed.InAsync(cursor.Gaps, cancellationToken);
        var next = await feed.AfterAsync(cursor.Last, options.Value.BatchSize, cancellationToken);
        if (cursor.Last < await feed.TrimmedThroughAsync(cancellationToken))
        {
            return CatchUp.Behind;
        }

        var expired = cursor.Expire(now);
        if (late.Count == 0 && next.Count == 0)
        {
            if (expired > 0)
            {
                index.Commit(state with { Gaps = cursor.Gaps });
            }

            return CatchUp.Done;
        }

        var rows = late.Concat(next).ToList();
        var systems = await source.SystemsOfAsync([.. rows.Select(r => r.RecordId).Distinct()], cancellationToken);
        foreach (var batch in systems.Chunk(options.Value.RebuildBatchSize))
        {
            index.Replace(batch, await source.ForSystemsAsync(batch, cancellationToken));
        }

        cursor.Saw(rows.Select(r => r.Sequence), now);
        index.Commit(state with { LastSequence = cursor.Last, Gaps = cursor.Gaps });
        return next.Count == options.Value.BatchSize ? CatchUp.More : CatchUp.Done;
    }

    public override void Dispose()
    {
        _running.Dispose();
        base.Dispose();
    }
}
~~~~

Create `src/Vitals.Api/Search/SearchOptions.cs`:

~~~~csharp
using System.Globalization;

namespace Vitals.Api.Search;

/// <summary>
/// Search (sub-project 4): where this server keeps its index, how often its indexer polls the change feed, and how
/// much it reads at a time. Each server has an index of its own on local disk; they converge from the change feed.
/// </summary>
public sealed class SearchOptions
{
    public const string Section = "Search";

    /// <summary>A folder of this server's own, on local disk, never inside the web root. Relative to the content root, as the database is.</summary>
    public string IndexPath { get; set; } = "App_Data/search";

    /// <summary>How often the indexer polls the change feed (spec 4: "every second or so").</summary>
    public double PollSeconds { get; set; } = 1;

    /// <summary>The most change feed rows applied at a time.</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>How many systems a rebuild reads at a time.</summary>
    public int RebuildBatchSize { get; set; } = 25;

    /// <summary>What is wrong with these settings, if anything.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(IndexPath))
        {
            problems.Add($"{Section}:IndexPath must name a folder.");
        }

        if (PollSeconds is < 0.1 or > 60)
        {
            problems.Add($"{Section}:PollSeconds must be from 0.1 to 60.");
        }

        if (BatchSize is < 1 or > 10_000)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Section}:BatchSize must be from 1 to {10_000:N0}."));
        }

        if (RebuildBatchSize is < 1 or > 1_000)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Section}:RebuildBatchSize must be from 1 to {1_000:N0}."));
        }

        return problems;
    }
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
Passed!  - Failed:     0, Passed:    44, Skipped:     0, Total:    44
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   787, Skipped:     0, Total:   787
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/start-vitals.mjs src/Vitals.Api/Hosting/StartupWork.cs src/Vitals.Api/Search/SearchIndexer.cs src/Vitals.Api/Search/SearchOptions.cs src/Vitals.Api/Search/SearchSetup.cs
git add tests/Vitals.Api.Tests/SearchIndexerTests.cs tests/Vitals.Api.Tests/Support/VitalsApiFactory.cs
git commit -q -F - <<'EOF'
feat(api): each server's search indexer: builds its index, follows the change feed, rebuilds when asked or when the index can't be used; trims a week's changes

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Sub-project 4a-1 exit criteria

Run, with ports 5180 and 4200 free:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && npm ci > /dev/null 2>&1; NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    44, Skipped:     0, Total:    44
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   565, Skipped:     0, Total:   565
Passed!  - Failed:     0, Passed:   707, Skipped:     0, Total:   707
Passed!  - Failed:     0, Passed:   787, Skipped:     0, Total:   787
      Tests  665 passed (665)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  79 passed
~~~~

- `dotnet build` reports 0 warnings; the five .NET test projects pass with the counts above; the client's tests, lint, `check:api` (no API change yet) and the build checks pass; Playwright passes every test (nothing on screen changed; the run keeps its index in its own folder).
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The code was reviewed while the plans were written (Decision 64).

## Status after 4a-1 (recorded after execution)

- **Delivery:** (filled in when the tasks are done: the base commit, the counts, any divergence.)

## Next: 4a-2 (the query, ranking and the API)

Plan 4a-2 (`docs/superpowers/plans/2026-10-07-sub-project-4a-2-query-and-api.md`) continues on `feature/4a-search`:
the query parser, ranking with the spec 1 boosts and exact terms first, typos and partial words, filters with counts,
snippets and reasons, quick results, the three endpoints, the end-to-end tests on real servers, the performance budget,
and the README and design log for all of 4a.

- **For 4a-2:** `ISearchIndex` gets `Search` and `Quick`; documents already carry their parts with weight and reason, exact terms, filters as doc values and themselves as JSON. `SearchIndex` is partial for the query files. The indexer is reachable from tests (`SearchIndexer.RunOnceAsync`).
