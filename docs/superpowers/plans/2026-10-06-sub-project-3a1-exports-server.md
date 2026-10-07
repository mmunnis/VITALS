# VITALS sub-project 3a-1: the export document, JSON, Markdown, HTML and the export endpoint. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The server side of sub-project 3a (spec 3 section 3 "3a", sections 4 to 7a), the first of two plans:
- **The export document** (`Vitals.Core/Export`): one neutral model built from the stored record, with rich text turned into blocks.
- **Field-type exports:** each `IFieldType` gains `Export`, so renderers never see field types.
- **`ExportBuilder`** (`Vitals.Data/Export`): the record, its template snapshot, the chosen components, knowledge entries, links and attachments, sensitive fields in or out, image caps, and the `Export` audit event. It never reads a secret's value.
- **`Vitals.Export`**, a new project: the JSON exporter and its JSON Schema (v1), the Markdown renderer (a `.zip` with attachments), and the HTML renderer (one stand-alone file in the approved sample's look, the app's fonts embedded, a no-script Content-Security-Policy).
- **The API:** `POST records/{id}/export` and `GET exports/schema/v1`.

Plan 3a-2 (`docs/superpowers/plans/2026-10-06-sub-project-3a2-export-dialog.md`) builds the export dialog on this, with the end-to-end tests, the README and the design log.

**Architecture:**
- **Core** (`src/Vitals.Core/Export/`): `ExportDocument` (a title block, then `ExportSection`s of `ExportBlock`s), `ExportContext` (the day, the options, the record's own attachments, record names, link type labels), `ExportValues` and `ExportText` (shared builders and formats), `RichTextBlocks` (sanitized rich text to blocks), `SensitiveFields`, `ExportFormats`, and `ExportData`/`ExportBundle` (the stored data JSON writes). `IFieldType.Export(value, definition, context)` is implemented by every field type.
- **Data:** `ExportBuilder` (scoped) reads through `RecordService`, `KnowledgeEntryService`, `LinkService` and `AttachmentService` and writes `AuditAction.Export` events.
- **Export** (`src/Vitals.Export/`, references Core only): `IExportRenderer`/`ExportRenderer` (one renderer per format), `JsonExporter` with `Json/vitals.export.v1.schema.json`, `MarkdownRenderer`/`MarkdownText`, `HtmlRenderer`/`HtmlStyles` with `Html/export.css` (from the approved sample) and `Fonts/*.woff2` (from @fontsource), `ExportTheme` (Direction A by default), `ExportFileNames`, `ExportWording`.
- **API:** `ExportEndpoints` (`POST records/{id}/export` for Readers; `GET exports/schema/v1`), `IExportRenderer` registered as a singleton, the client's types regenerated.
- **No migration.** `AuditAction` is stored as text, so `Export` needs none.

**Tech Stack:** .NET 10, EF Core (SQLite and SQL Server), xUnit, AngleSharp (already in Core, through HtmlSanitizer). One new package, for tests only: **NJsonSchema 11.6.1** (MIT), to check JSON exports against the schema. The fonts come from the client's `@fontsource` packages (SIL Open Font License 1.1).

**Spec:** spec 3 (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) §2, §3 "3a", §4, §5, §6, §7a, §8; spec 1 (`docs/superpowers/specs/2026-10-03-vitals-foundation-design.md`) §4.4 (field types, rich-text subset), §4.5 (attachments), §4.7 (secrets), §4.8 (audit), §9 (exports); spec 2 (`docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md`) §3a (database platforms), §6 (link schemes). **Approved samples:** `docs/design-samples/sub-project-3/exported-system.html` (the HTML export's look, print rules, sensitive notice, "Value stored in VITALS") and `export-dialog.html` (what the dialog says each format holds).

**Out of scope here:** the export dialog and its end-to-end tests (plan 3a-2); Word and PDF (3b); the on-call summary, bulk export and the Export theme page (3c).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| One server-side export document from the stored record: a title block (name, kind, system, type, class, owner, template, last and next review, pinned fields, archived marker), then the template's sections in order, record-only fields, components, knowledge entries, links, attachments; empty fields and sections left out (spec 3 §3a) | Tasks 1 to 3, Decisions 1 and 2 |
| Blocks: heading, paragraph, rich text, key/value, table, list, image, notice, page-break hint (spec 3 §4) | Task 1, Decision 1 (the sensitive notice comes from the export's facts and the "left out" plate is a section, so neither is a block; no page-break block: none is forced, spec 3 §7a) |
| Each `IFieldType` gains `Export(definition, value, context)` returning blocks; renderers never see field types (spec 3 §4) | Task 2, Decision 2 |
| A converter turns the sanitized rich-text subset into blocks; rich text is sanitized again when converted; links keep http, https and mailto (spec 3 §4, §5; spec 2 §6) | Task 1, Decision 3 |
| `ExportBuilder` loads the record, template snapshot and chosen parts; reads attachment bytes through the attachment store, capped per image and per export; never reads `SecretValues` (spec 3 §4) | Task 3, Decisions 4 and 5 |
| Secret values never; sensitive fields (secrets and certificates, metadata only) left out unless chosen, with a notice when included and `containsSensitive` in JSON (spec 3 §2, §5) | Tasks 2, 3, 5, 6, Decision 4 |
| Images: PNG, JPEG, GIF, WebP from the record's own attachments; about 5 MB per image and 25 MB per export; past a cap "See attachment …"; SVG never embedded (spec 3 §5) | Tasks 1, 3, 6, Decision 5 |
| JSON from the stored record, envelope `{ schema, exportedAt, exportedBy, options, containsSensitive, record, components?, knowledgeEntries?, links, attachments? }`, attachments as metadata with SHA-256, a JSON Schema kept in the repository and served at `GET exports/schema/v1` (spec 3 §3a) | Tasks 3, 4, 7, Decision 6 |
| Markdown: a `.md`, or with attachments a `.zip` with an `attachments/` folder and images referenced relatively; non-rich text escaped; rich text as Markdown (spec 3 §3a, §5) | Task 5, Decision 8 |
| HTML: one stand-alone file, theme CSS inline, images as `data:` URIs, readable offline and printable with page-break rules, its own no-script Content-Security-Policy (spec 3 §3a, §5) | Task 6, Decision 7 |
| The theme (organization, logo, accent, fonts, footer line, Letter or A4) with a Direction A default, so 3c only adds editing; Letter by default; HTML embeds the app's fonts (spec 3 §3c, §7a; the 3a brief) | Tasks 4 and 6, Decision 7 |
| Safe file names such as `Harbor-HR-2026-10-06.html`, sent as `Content-Disposition: attachment`, `nosniff`, `no-store` (spec 3 §3a, §4, §5) | Tasks 4 and 7, Decision 9 |
| `POST records/{id}/export` for Readers (antiforgery, OpenAPI, `EndpointProtectionTests`); 404 for an unknown record; 400 at the field for an unknown format or option; a render failure logged and answered with a plain 500; the unsafe-request rate limit (spec 3 §4, §5) | Task 7, Decision 10 |
| Every export writes an `Export` audit event: record, format, options, whether sensitive fields were included (spec 3 §3a) | Tasks 3 and 7, Decision 11 |
| Tests: each field type's `Export` (empty, normal, edge) and the converter; the builder's options, empty fields left out, section order, archived records, image caps, no secret read; Markdown and HTML golden files for Harbor HR and SQLCLUS01; JSON checked against the schema; the secret test across every format (spec 3 §6) | Tasks 1 to 7, Decision 12 |
| An independent review of the plan and code, with a security lens on rich text in HTML and Markdown, secrets, file names and images (the 3a brief) | Done while the plans were written; its findings are folded in (Decisions 3, 5, 7, 8 and 10: code fences longer than any backtick run in the code, anchors encoded and `sec-panel-…` anchors that no section key can produce, `form-action` and `base-uri` in the file's policy, file names in the zip with a capped extension, a file not the size its row says left out, each knowledge entry with its own record's files, a nested rich-text table read with its cell, a strict accent pattern, and an unknown option a 400 at its name) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 3a-1 exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered for sub-project 3. Plan 3a-2's last task records Decisions 1 to 15 in `docs/design-log.md`.

1. **Layers and the document.** The model is in `Vitals.Core/Export` so Word and PDF (3b) render the same document; `ExportBuilder` is in `Vitals.Data`; every renderer, HTML and Markdown included, is in the new `Vitals.Export` project, which references Core only (spec 3 §4 puts them there). The document is a title block (`ExportTitle`), the facts of the export (`ExportFacts`: when, by whom, the options, the record's last change), and sections. Blocks: paragraphs (runs of text, links and line breaks, each run bold, italic, code, mono or muted), rich-text headings, lists, code, quotes, label-and-value rows, tables (with group rows), certificate and secret cards (with expiry tags and a value slot), images, file lists, components (with their own parts) and knowledge entries. There is no page-break block: spec 3 §7a forces none, and each renderer keeps a heading with what follows. Anchors are the record page's: `sec-{key}` for a template's or record's section, `sec-panel-components`, `-knowledge`, `-links`, `-attachments` and `-left-out` for the export's own, which no key can produce. Times are UTC: the server doesn't know the reader's time zone.
2. **`IFieldType.Export(value, definition, context)`** (in the order of `Validate`, `GetSearchText` and the rest) returns blocks; `FieldTypeBase` gives a label and the value's text. Dates read "Jun 30, 2027", numbers "2,100", checkboxes Yes or No, host names and IP addresses mono; a link shows its label then its address (a label that is just the address without its scheme names the link); a contact its name, role, phone and email; an external reference its ID with its name under it; a record link the record's name and the link type; an attachment field its files' names. A list of servers is the sample's table, grouped by environment in the order they first appear, with the template's chosen columns that any server fills (URL always, "None" when empty); a list of contacts the sample's table; certificates and secrets cards; other lists one item a line; a table field its table under its label. Pinned fields go in the title block (on a component, in their sections), a section that is just one rich text reads as prose, and consecutive rows merge into one table.
3. **Rich text to blocks.** The stored HTML is sanitized again through `RichTextSanitizer.Process` with the save's limits; markup it refuses reads "This text couldn’t be exported. It is in VITALS." p, h3/h4 (the text's own heading levels 1 and 2), ul/ol, pre, blockquote, table (its own rows only; a nested table becomes lines of its cell), strong, em, code, a and br become blocks and runs; white space collapses as a browser's would. Links keep http, https (with a host and no user name) and mailto; an `attachment:` link becomes its text and " (attachment name)"; an `attachment:` image shows only when it is a PNG, JPEG, GIF or WebP attachment of the record whose text it is, otherwise "Image: alt text".
4. **Sensitive fields** are secrets and certificates, alone or in a list (`SensitiveFields.Holds`). Left out, they are in no format (removed from JSON values too), the main record's first section of them becomes the sample's "left out" plate, and the contents end "Certificates and secrets left out". Included, a card says "Value stored in VITALS" or "No value stored" from the read model's `hasStoredValue` (JSON keeps that name, the API's, rather than the sample note's `valueStored`), and an expiry within 30 days or past gets the app's tag and "12 days after this export". `containsSensitive` is the choice itself. The builder reads secrets only as `RecordService` does (field key and item id), and its constructor takes no secret service, protector or key ring.
5. **Attachments and caps** (`ExportImages`): HTML carries PNG, JPEG, GIF and WebP images up to 5 MB each and 25 MB in all, the record's newest first, then each component's; Markdown carries every file up to 25 MB in all (the per-image cap is about embedding); JSON carries none. A file past a cap is listed "Too large for this file; in VITALS"; a file that is missing, or not the size its row says, is listed "In VITALS, not in this file". Images in rich text are shown in place only when attachments are included (otherwise "See attachment …"). Each component's files are in its own Attachments part. Files are read with `AttachmentService.OpenAsync`, which reads the attachment store (spec 3 §4 names `IAttachmentStore`) and logs a file that has gone.
6. **JSON.** The envelope of spec 3 §3a, written with indentation and readable Unicode; the record as stored (columns, `template` `{ id, name, version }`, values with `hasStoredValue`, record-only sections and fields, review and audit columns); `components` (tree order) only for a system with components chosen; `knowledgeEntries` and `attachments` only when chosen; `links` always, as stored (from, to, type code, note), each once. The schema is draft-07 (`$id` `urn:vitals:export:v1`), strict (`additionalProperties: false`) except for values and field definitions, and uses `enum` rather than `const` so NJsonSchema enforces it. NJsonSchema (MIT) checks it in the tests; JsonSchema.Net was not taken (its licence is the Open Source Maintenance Fee EULA).
7. **HTML.** The sample's export theme stylesheet, as `Html/export.css` (the on-call styles wait for 3c; a few rules for rich text's lists, code, quotes and headings are added in its terms), after `@font-face` rules for the nine latin WOFF2 faces the app uses (about 145 KB, about 195 KB as base64 in the file, below spec 3 §7a's estimate of 250 KB; only the theme's families and Martian Mono), then the theme's values and `@page` rules written for the export (the record and organization from page 2, "Exported … by …" and the footer line, page x of y, and the sensitive notice on every page when it applies); text in a CSS string is escaped as `\HEX `. The file's policy is `default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'`, links carry `rel="noreferrer"` and the file `<meta name="referrer" content="no-referrer">`. `ExportTheme.Default`: no organization ("VITALS" in its place), the accent `#111B27`, Barlow Condensed and Public Sans, no footer line, Letter; an accent that isn't `#RRGGBB`, a font VITALS doesn't ship or a logo that isn't PNG or JPEG falls back. The markup is the sample's, section by section.
8. **Markdown.** Headings: `#` the record, `##` sections, `###` components, knowledge entries and cards, `####` a component's parts (cards there `#####`), rich text's own `#####`/`######`. The title block is a list; label-and-value rows are paragraphs (`**Label:** value`, or the label above several blocks); tables are GFM, a group row a bold first cell, a line break `<br>`. Text is escaped: the backslash, the backtick and `* _ [ ] < > | ~ & ! $ #` with a backslash, and at a line start leading spaces, `- + =` and `1.`/`1)`; code spans and fences are longer than any backtick run inside; link targets are the checked address with spaces, parentheses and angle brackets percent-encoded. With attachments chosen and a file carried, the file is a `.zip` of the `.md` and `attachments/` (names of letters, digits, `.`, `-` and `_`, at most 100 characters, extension at most 16, unique ignoring case), its entries dated the export.
9. **File names** (`ExportFileNames`): the record's name with accents dropped, ASCII letters and digits kept, anything else one hyphen, at most 80 characters, "export" when nothing is left; then the UTC day and the extension (`html`, `md`, `zip`, `json`).
10. **The endpoint.** `POST records/{id}/export` (Readers; a POST, so antiforgery and the unsafe-request rate limit apply) takes `{ format, includeComponents, includeKnowledge, includeAttachments, includeSensitive }`; left out, the parts start as the dialog does (all in but sensitive fields). A missing or unknown format is a 400 at `format` ("Choose a format: html, md, json."), any other member a 400 at its name (a known member of the wrong type, `"includeSensitive": "yes"`, gets the framework's plain 400 for a body it can't read); an unknown record a 404; a renderer that throws is logged and answered with a 500 titled "The export couldn’t be made. Try again; if it fails again, try another format." and writes no audit event. The file is `TypedResults.File` (attachment, `filename*`), `Cache-Control: no-store`, `Cross-Origin-Resource-Policy: same-origin`, with the API's `nosniff` and no-load policy. `GET exports/schema/v1` (anyone signed in: every role holds CanRead) sends the schema as `application/schema+json`. Renderers are behind `IExportRenderer` (a singleton), and every export uses `ExportTheme.Default` until 3c stores one.
11. **The `Export` audit event** (`AuditAction.Export`): entity type System or Component, entity and record the exported record, changes `{ format, fileName, includeComponents, includeKnowledge, includeAttachments, includeSensitive }`, written after the file is made.
12. **Golden files and the secret test.** `tests/Vitals.Export.Tests` seeds the sample data once per class on the brief's day (October 3, 2026, 14:32 UTC) as Marcus Lee, so every date is the sample's. The Markdown golden files are the `.md` text; the HTML ones the markup with the stylesheet left out (the stylesheet has tests of its own). `VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden` writes them again for review. The sample secret (`not-a-real-password (VITALS sample data)`) is looked for in every format, with and without sensitive fields, in the builder's output, in each renderer's file and through the API.

## Conventions for every task

- Start from `main` after PR #25 merged (`d856fc0`, the sub-project 3 spec and samples), on a new branch `feature/3a-exports`: `git switch -c feature/3a-exports origin/main`. This plan ships as its own pull request from that branch; plan 3a-2 starts a branch of its own from `main` once this one has merged.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 3 and 7) and copying the fonts (Task 6) do, after `npm ci` in `client/`. NuGet needs the network once, for NJsonSchema (Task 4).
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- **Counts at the start:** Core 444, Data 604, Api 674 tests; the client 578; Playwright 63. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Core/Export/ (new)                           the export document, context, values, rich text to blocks,
                                                        sensitive fields, formats, the stored data JSON writes
src/Vitals.Core/Fields/IFieldType.cs, FieldTypeBase.cs  Export
src/Vitals.Core/Fields/Types/*.cs                       each type's Export
src/Vitals.Data/Export/ExportBuilder.cs (new)           the export, from the stored record; the Export audit event
src/Vitals.Data/Entities/SecretAndAuditEntities.cs      AuditAction.Export
src/Vitals.Data/ServiceCollectionExtensions.cs          ExportBuilder
src/Vitals.Export/ (new)                                renderers, theme, file names, JSON Schema, export.css, fonts
src/Vitals.Api/Contracts/ExportContracts.cs (new)       ExportRequest
src/Vitals.Api/Endpoints/ExportEndpoints.cs (new)       POST records/{id}/export, GET exports/schema/v1
src/Vitals.Api/Program.cs, Vitals.Api.csproj            the renderer, the endpoints, the project reference
Directory.Packages.props, Vitals.slnx                   NJsonSchema; the two new projects
client/src/app/api/schema.d.ts                          regenerated
tests/Vitals.Export.Tests/ (new)                        renderer tests, golden files, the sample-data fixture
tests/…                                                 the tests of each task
```

---
### Task 1: The export document and rich text as blocks

Decisions 1, 3 and 5. The neutral model every format renders, the context a field type exports with, the shared
builders and formats, and the converter that turns stored rich text into blocks. Nothing uses them yet.

**Files:**
- Create: `src/Vitals.Core/Export/ExportDocument.cs`, `src/Vitals.Core/Export/ExportBlocks.cs`, `src/Vitals.Core/Export/ExportContext.cs`, `src/Vitals.Core/Export/ExportValues.cs`, `src/Vitals.Core/Export/RichTextBlocks.cs`
- Test: `tests/Vitals.Core.Tests/Export/ExportTextTests.cs`, `tests/Vitals.Core.Tests/Export/RichTextBlocksTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Export/ExportTextTests.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>How exports write dates, numbers, sizes and expiry tags, and how neighbouring rows merge.</summary>
public class ExportTextTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);

    private static KeyValueBlock Row(string label, string text) => new([new KeyValueRow(label, [new ParagraphBlock([new TextRun(text)])])]);

    [Theory]
    [InlineData("2026-10-03", ExpirySeverity.Critical, 0)]
    [InlineData("2026-10-10", ExpirySeverity.Critical, 7)]
    [InlineData("2026-10-11", ExpirySeverity.Warning, 8)]
    [InlineData("2026-11-02", ExpirySeverity.Warning, 30)]
    [InlineData("2026-09-30", ExpirySeverity.Expired, 3)]
    public void Expiry_tags_are_red_within_7_days_or_past_and_amber_within_30(string expiresOn, ExpirySeverity severity, int days)
    {
        Assert.Equal(new ExpiryTag(severity, days), ExpiryTag.For(DateOnly.Parse(expiresOn), Today));
        Assert.Null(ExpiryTag.For(new DateOnly(2026, 11, 3), Today));
    }

    [Fact]
    public void Merge_joins_neighbouring_rows_into_one_block()
    {
        var merged = ExportValues.Merge([Row("A", "a"), Row("B", "b"), new ParagraphBlock([new TextRun("c")]), Row("D", "d")]);

        Assert.Equal(3, merged.Count);
        Assert.Equal(["A", "B"], Assert.IsType<KeyValueBlock>(merged[0]).Rows.Select(r => r.Label));
    }

    [Theory]
    [InlineData(900L, "900 bytes")]
    [InlineData(2039L, "2 KB")]
    [InlineData(188_416L, "184 KB")]
    [InlineData(1_258_291L, "1.2 MB")]
    [InlineData(26_214_400L, "25 MB")]
    public void Sizes_read_as_people_say_them(long bytes, string expected) => Assert.Equal(expected, ExportText.Size(bytes));

    [Fact]
    public void Times_are_written_in_utc_and_the_same_in_every_culture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            Assert.Equal("Oct 3, 2026 at 14:32 UTC", ExportText.Moment(new DateTime(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc)));
            Assert.Equal("1,900", ExportText.Number(1900));
            Assert.Equal("-1,234.5", ExportText.Number(-1234.5m));
            Assert.Equal("-0.5", ExportText.Number(-0.5m));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("https://harbor.riverton.example", "https://harbor.riverton.example/")]
    [InlineData("mailto:dana@riverton.example", "mailto:dana@riverton.example")]
    [InlineData("http://user:pw@example.org", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("ftp://files.example.org", null)]
    [InlineData("/relative", null)]
    public void Only_web_and_mail_addresses_may_be_links(string href, string? expected) => Assert.Equal(expected, ExportValues.SafeHref(href));
}
~~~~

Create `tests/Vitals.Core.Tests/Export/RichTextBlocksTests.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>The rich-text-to-blocks converter (sub-project 3 spec 6): the subset, safe links, and the record's own images only.</summary>
public class RichTextBlocksTests
{
    private static readonly Guid Diagram = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly Guid Runbook = Guid.Parse("01900000-0000-7000-8000-000000000002");

    private static readonly ExportContext Context = new()
    {
        Today = new DateOnly(2026, 10, 3),
        IncludeAttachments = true,
        Attachments = new Dictionary<Guid, ExportAttachment>
        {
            [Diagram] = new(Diagram, "harbor-architecture.png", "image/png", 2039, "ab", new DateTime(2026, 9, 2), "Dana Whitfield") { Content = [1, 2, 3] },
            [Runbook] = new(Runbook, "harbor-dr-runbook.pdf", "application/pdf", 1200, "cd", new DateTime(2026, 9, 30), "Marcus Lee"),
        },
    };

    private static IReadOnlyList<ExportBlock> Convert(string html, ExportContext? context = null) => RichTextBlocks.Convert(html, context ?? Context);

    [Fact]
    public void Paragraphs_keep_bold_italic_code_and_line_breaks()
    {
        var paragraph = Assert.IsType<ParagraphBlock>(Assert.Single(Convert("<p>Run <code>w32tm /resync</code> on <strong>hrapp-p01</strong>,<br><em>then</em> check.</p>")));

        Assert.Equal(
            [new TextRun("Run "), new TextRun("w32tm /resync", TextStyle.Code), new TextRun(" on "), new TextRun("hrapp-p01", TextStyle.Bold), new TextRun(","), LineBreak.Instance, new TextRun("then", TextStyle.Italic), new TextRun(" check.")],
            paragraph.Inlines);
    }

    [Fact]
    public void Headings_lists_code_quotes_and_tables_become_their_blocks()
    {
        var blocks = Convert(
            "<h3>Restore</h3><h4>First</h4><ol><li>Tell Payroll.</li><li><p>Restore the backup.</p></li></ol><ul><li>One</li></ul>"
            + "<pre><code>DBCC CHECKDB (HarborPayroll)\n</code></pre><blockquote><p>Careful.</p></blockquote>"
            + "<table><tbody><tr><th>Instance</th><th>Port</th></tr><tr><td>MSSQLSERVER</td><td>1433</td></tr></tbody></table>");

        Assert.Equal(new HeadingBlock(1, "Restore"), blocks[0]);
        Assert.Equal(new HeadingBlock(2, "First"), blocks[1]);
        var ordered = Assert.IsType<ListBlock>(blocks[2]);
        Assert.True(ordered.Ordered);
        Assert.Equal(2, ordered.Items.Count);
        Assert.False(Assert.IsType<ListBlock>(blocks[3]).Ordered);
        Assert.Equal(new CodeBlock("DBCC CHECKDB (HarborPayroll)"), blocks[4]);
        Assert.IsType<QuoteBlock>(blocks[5]);
        var table = Assert.IsType<TableBlock>(blocks[6]);
        Assert.Equal(["Instance", "Port"], table.Columns.Select(c => c.Header));
        Assert.Equal([new TextRun("1433")], Assert.IsType<ExportDataRow>(Assert.Single(table.Rows)).Cells[1]);
    }

    [Fact]
    public void A_table_in_a_cell_is_read_with_its_cell_not_as_rows_of_the_outer_table()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Convert("<table><tbody><tr><td>Outer</td><td><table><tbody><tr><td>Inner</td></tr></tbody></table></td></tr></tbody></table>")));

        Assert.Equal([new TextRun("Inner")], Assert.IsType<ExportDataRow>(Assert.Single(table.Rows)).Cells[1]);
    }

    [Fact]
    public void Links_keep_web_and_mail_addresses_only()
    {
        var inlines = Assert.IsType<ParagraphBlock>(Assert.Single(Convert("<p><a href=\"https://status.northwind.example\">status</a> <a href=\"mailto:hris@riverton.example\">mail</a> <a href=\"javascript:alert(1)\">bad</a></p>"))).Inlines;

        Assert.Equal(new LinkRun("https://status.northwind.example/", "status"), inlines[0]);
        Assert.Equal(new LinkRun("mailto:hris@riverton.example", "mail"), inlines[2]);
        Assert.Equal(new TextRun(" bad"), inlines[3]);
    }

    [Fact]
    public void Markup_outside_the_subset_is_sanitized_again_before_it_is_converted()
    {
        var blocks = Convert("<p onclick=\"x()\">Hi<script>alert(1)</script><style>p{}</style><iframe src=\"https://evil.example\"></iframe></p><svg><text>x</text></svg>");

        Assert.Equal([new TextRun("Hi")], Assert.IsType<ParagraphBlock>(Assert.Single(blocks)).Inlines);
    }

    [Fact]
    public void A_records_own_image_shows_in_place_and_others_leave_only_their_alt_text()
    {
        var blocks = Convert($"<p>Before</p><p><img src=\"attachment:{Diagram}\" alt=\"Architecture\"></p><p><img src=\"attachment:{Guid.CreateVersion7()}\" alt=\"Elsewhere\"></p><p><img src=\"attachment:{Runbook}\" alt=\"Not an image\"></p>");

        var image = Assert.IsType<ImageBlock>(blocks[1]);
        Assert.Equal(("harbor-architecture.png", "Architecture", 3), (image.Attachment.FileName, image.Alt, image.Attachment.Content!.Length));
        Assert.Equal([new TextRun("Image: Elsewhere", TextStyle.Muted)], Assert.IsType<ParagraphBlock>(blocks[2]).Inlines);
        Assert.Equal([new TextRun("Image: Not an image", TextStyle.Muted)], Assert.IsType<ParagraphBlock>(blocks[3]).Inlines);
    }

    [Fact]
    public void Without_attachments_an_image_keeps_its_place_but_not_its_content()
    {
        var image = Assert.IsType<ImageBlock>(Assert.Single(Convert($"<p><img src=\"attachment:{Diagram}\" alt=\"Architecture\"></p>", new ExportContext { Today = Context.Today, Attachments = Context.Attachments })));

        Assert.Null(image.Attachment.Content);
    }

    [Fact]
    public void An_attachment_link_becomes_its_text_and_the_files_name()
    {
        var inlines = Assert.IsType<ParagraphBlock>(Assert.Single(Convert($"<p>See <a href=\"attachment:{Runbook}\">the runbook</a>.</p>"))).Inlines;

        Assert.Equal([new TextRun("See the runbook"), new TextRun(" (attachment harbor-dr-runbook.pdf)", TextStyle.Muted), new TextRun(".")], inlines);
    }

    [Fact]
    public void Empty_or_unreadable_text_says_so_instead_of_failing()
    {
        Assert.Empty(Convert("   "));
        Assert.Empty(Convert("<p> </p>"));
        Assert.Equal(RichTextBlocks.UnreadableText, ExportValues.PlainText(Assert.IsType<ParagraphBlock>(Assert.Single(Convert(new string('<', 10) + string.Concat(Enumerable.Repeat("<ul><li>", 120))))).Inlines));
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
error CS0103: The name 'ExpirySeverity' does not exist in the current context
error CS0234: The type or namespace name 'Export' does not exist in the namespace 'Vitals.Core' (are you missing an assembly reference?)
error CS0246: The type or namespace name 'ExpirySeverity' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'ExportBlock' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: Write the export document**

Create `src/Vitals.Core/Export/ExportDocument.cs`:

~~~~csharp
namespace Vitals.Core.Export;

/// <summary>
/// The formats a record can be exported in (sub-project 3 spec 3a). Word and PDF follow in 3b. The names are what a
/// client sends: <c>html</c>, <c>md</c> and <c>json</c>.
/// </summary>
public enum ExportFormat
{
    Html,
    Markdown,
    Json,
}

/// <summary>What the person chose in the export dialog. Components apply to systems only.</summary>
public sealed record ExportOptions(
    ExportFormat Format,
    bool IncludeComponents = true,
    bool IncludeKnowledge = true,
    bool IncludeAttachments = true,
    bool IncludeSensitive = false);

/// <summary>Who exported what, and when: the export record at the end of every format, and the JSON envelope.</summary>
public sealed record ExportFacts(
    DateTime ExportedAt,
    string ExportedBy,
    ExportOptions Options,
    DateTime RecordUpdatedAt,
    string RecordUpdatedBy)
{
    /// <summary>Sensitive fields (secrets and certificates, metadata only) were chosen.</summary>
    public bool ContainsSensitive => Options.IncludeSensitive;

    /// <summary>The export's day, in UTC: file names, "Exported Oct 3, 2026" and the expiry tags count from it.</summary>
    public DateOnly Day => DateOnly.FromDateTime(ExportedAt);
}

/// <summary>
/// The neutral document every format but JSON renders (sub-project 3 spec 4): a title block, then sections in order.
/// Built from the stored record by <c>ExportBuilder</c>; renderers never see field types.
/// </summary>
public sealed record ExportDocument(ExportTitle Title, ExportFacts Facts, IReadOnlyList<ExportSection> Sections)
{
    /// <summary>The numbered sections, in order (a "left out" plate has no number).</summary>
    public IEnumerable<ExportSection> Numbered => Sections.Where(s => !s.IsLeftOut);

    /// <summary>True when something sensitive was left out of the export (the contents say so).</summary>
    public bool SensitiveLeftOut { get; init; }
}

/// <summary>
/// The title block: the plate's facts. <see cref="Pinned"/> holds the template's pinned fields, which show here and not
/// in their sections, as on the record page.
/// </summary>
public sealed record ExportTitle
{
    public required bool IsSystem { get; init; }

    public required string Name { get; init; }

    /// <summary>A component's system.</summary>
    public string? SystemName { get; init; }

    /// <summary>A sub-component's parent component.</summary>
    public string? ParentName { get; init; }

    public IReadOnlyList<string> Aliases { get; init; } = [];

    public string? ShortDescription { get; init; }

    /// <summary>The system's class (a component's system's).</summary>
    public string? ClassCode { get; init; }

    public int? ReviewCycleDays { get; init; }

    public string? TypeLabel { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    public required string TemplateName { get; init; }

    public required int TemplateVersion { get; init; }

    public DateTime? LastReviewedAt { get; init; }

    public string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public bool IsArchived { get; init; }

    public IReadOnlyList<KeyValueRow> Pinned { get; init; } = [];

    /// <summary>"System record" or "Component record".</summary>
    public string KindText => IsSystem ? "System record" : "Component record";
}

/// <summary>
/// The anchors of an export's sections, as on the record page: a template's or record's section is <c>sec-{key}</c>, the
/// export's own are <c>sec-panel-…</c>, which no section key can produce (keys have no hyphen).
/// </summary>
public static class ExportAnchors
{
    public const string Components = "sec-panel-components";
    public const string Knowledge = "sec-panel-knowledge";
    public const string Links = "sec-panel-links";
    public const string Attachments = "sec-panel-attachments";
    public const string LeftOut = "sec-panel-left-out";

    public static string ForSection(string key) => $"sec-{key}";
}

/// <summary>
/// One section: a template section, a record-only section, or one of the export's own (components, knowledge entries,
/// links, attachments). <see cref="Anchor"/> is unique in the document; <see cref="EndNote"/> is the small text beside the
/// heading ("5 servers"). A "left out" section is the plate that says sensitive fields were left out.
/// </summary>
public sealed record ExportSection(string Anchor, string Title, IReadOnlyList<ExportBlock> Blocks)
{
    public string? EndNote { get; init; }

    /// <summary>A section added to this record only (not in its template).</summary>
    public bool RecordOnly { get; init; }

    public bool IsLeftOut { get; init; }
}
~~~~

Create `src/Vitals.Core/Export/ExportBlocks.cs`:

~~~~csharp
namespace Vitals.Core.Export;

/// <summary>How a run of text looks. Renderers map each flag to their own markup.</summary>
[Flags]
public enum TextStyle
{
    None = 0,
    Bold = 1,
    Italic = 2,

    /// <summary>Code from rich text (a shaded run).</summary>
    Code = 4,

    /// <summary>Data set in the monospaced font: host names, IP addresses, IDs.</summary>
    Mono = 8,

    /// <summary>Secondary text, smaller and grey.</summary>
    Muted = 16,
}

/// <summary>Text inside a block.</summary>
public abstract record ExportInline;

public sealed record TextRun(string Text, TextStyle Style = TextStyle.None) : ExportInline;

/// <summary>A link. <see cref="Href"/> is always http, https or mailto (spec 2 section 6); anything else is plain text.</summary>
public sealed record LinkRun(string Href, string Text, TextStyle Style = TextStyle.None) : ExportInline;

public sealed record LineBreak : ExportInline
{
    public static LineBreak Instance { get; } = new();
}

/// <summary>A block of content.</summary>
public abstract record ExportBlock;

public sealed record ParagraphBlock(IReadOnlyList<ExportInline> Inlines) : ExportBlock;

/// <summary>A heading inside rich text (its h3 and h4): level 1 or 2 within the text it belongs to.</summary>
public sealed record HeadingBlock(int Level, string Text) : ExportBlock;

public sealed record ListBlock(bool Ordered, IReadOnlyList<IReadOnlyList<ExportBlock>> Items) : ExportBlock;

public sealed record CodeBlock(string Text) : ExportBlock;

public sealed record QuoteBlock(IReadOnlyList<ExportBlock> Blocks) : ExportBlock;

/// <summary>A field's label beside its value; <see cref="Note"/> is a small remark after it ("12 days after this export").</summary>
public sealed record KeyValueRow(string Label, IReadOnlyList<ExportBlock> Value, string? Note = null);

/// <summary>Fields as label and value, one row each. Consecutive fields of a section share one block.</summary>
public sealed record KeyValueBlock(IReadOnlyList<KeyValueRow> Rows) : ExportBlock;

/// <summary>A column's width hint, from the approved sample (an IP, a phone number, a link's type).</summary>
public enum ColumnWidth
{
    Auto,
    Ip,
    Phone,
    Link,
}

public sealed record ExportColumn(string Header, ColumnWidth Width = ColumnWidth.Auto);

public abstract record ExportRow;

/// <summary>A row of cells, one list of inlines per column.</summary>
public sealed record ExportDataRow(IReadOnlyList<IReadOnlyList<ExportInline>> Cells) : ExportRow;

/// <summary>A row that heads the rows after it ("Production · 3 servers").</summary>
public sealed record ExportGroupRow(string Label, string? Note = null) : ExportRow;

/// <summary>A table: servers, contacts, links, a table field, or a table in rich text.</summary>
public sealed record TableBlock(IReadOnlyList<ExportColumn> Columns, IReadOnlyList<ExportRow> Rows) : ExportBlock;

/// <summary>An attachment as an export shows it: metadata, and the content when the export carries it.</summary>
public sealed record ExportAttachment(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DateTime UploadedAt,
    string UploadedBy)
{
    /// <summary>The system or component the file is attached to.</summary>
    public Guid RecordId { get; init; }

    /// <summary>The file's bytes when this export carries them (an image within the caps, or a file for the Markdown zip).</summary>
    public byte[]? Content { get; init; }

    /// <summary>A PNG, JPEG, GIF or WebP image, the only types an export ever shows in place. SVG never is.</summary>
    public bool IsImage => ExportImages.IsImageType(ContentType);

    /// <summary>Over the per-image or per-export cap: shown as "See attachment …" instead.</summary>
    public bool OverCap { get; init; }
}

/// <summary>
/// An image in place: an image attachment, or an <c>attachment:</c> image in rich text. Without content (attachments left
/// out, over a cap) it reads "See attachment …".
/// </summary>
public sealed record ImageBlock(ExportAttachment Attachment, string Alt) : ExportBlock
{
    /// <summary>Under the figure: in the Attachments section, but not in rich text.</summary>
    public bool Captioned { get; init; }
}

/// <summary>Attachments listed by name (the ones not shown in place).</summary>
public sealed record FileListBlock(IReadOnlyList<ExportAttachment> Files) : ExportBlock;

public enum ExpirySeverity
{
    Warning,
    Critical,
    Expired,
}

/// <summary>The expiry tag of a certificate or secret: within 30 days amber, within 7 days or past red (as the app).</summary>
public sealed record ExpiryTag(ExpirySeverity Severity, int Days)
{
    public static ExpiryTag? For(DateOnly expiresOn, DateOnly today)
    {
        var days = expiresOn.DayNumber - today.DayNumber;
        return days switch
        {
            < 0 => new ExpiryTag(ExpirySeverity.Expired, -days),
            <= 7 => new ExpiryTag(ExpirySeverity.Critical, days),
            <= 30 => new ExpiryTag(ExpirySeverity.Warning, days),
            _ => null,
        };
    }

    /// <summary>"Expires in" or "Expired".</summary>
    public string Label => Severity == ExpirySeverity.Expired ? "Expired" : "Expires in";

    /// <summary>"12 d", or for an expired one "3 d ago".</summary>
    public string DaysText => Severity == ExpirySeverity.Expired ? $"{Days} d ago" : $"{Days} d";
}

public enum CardKind
{
    Certificate,
    Secret,
}

/// <summary>A certificate or a secret: metadata only. A secret's value is never in an export.</summary>
public sealed record CardBlock(CardKind Kind, string Title, IReadOnlyList<KeyValueRow> Rows) : ExportBlock
{
    public ExpiryTag? Tag { get; init; }
}

/// <summary>Whether a secret has a value stored in VITALS; its "Value" row shows this, never the value.</summary>
public sealed record ValueSlotBlock(bool Stored) : ExportBlock
{
    public string Text => Stored ? "Value stored in VITALS" : "No value stored";
}

/// <summary>One part of a component: one of its sections, its links or its attachments.</summary>
public sealed record ExportPart(string Title, IReadOnlyList<ExportBlock> Blocks);

/// <summary>A component of the exported system, with its own sections.</summary>
public sealed record ComponentBlock(string Anchor, string Name, string Kicker, IReadOnlyList<string> Kinds, IReadOnlyList<ExportPart> Parts) : ExportBlock
{
    public string? ShortDescription { get; init; }

    public bool IsArchived { get; init; }
}

/// <summary>A knowledge entry: its number, title, record, date, author, tags, and symptoms, cause and solution.</summary>
public sealed record KnowledgeEntryBlock(
    string Number,
    string Title,
    DateTime CreatedAt,
    string CreatedBy,
    IReadOnlyList<string> Tags,
    IReadOnlyList<KeyValueRow> Body) : ExportBlock
{
    /// <summary>The component it is filed on, when that isn't the exported record.</summary>
    public string? RecordName { get; init; }

    /// <summary>"kb-0031", as on the record page.</summary>
    public string Anchor => Number.ToLowerInvariant();
}
~~~~

Create `src/Vitals.Core/Export/ExportContext.cs`:

~~~~csharp
using System.Globalization;

namespace Vitals.Core.Export;

/// <summary>
/// What a field type needs to export a value (<see cref="Fields.IFieldType.Export"/>): the day the export is made (for
/// expiry tags), whether sensitive fields are wanted, and the exported record's own attachments, record names and link
/// type labels. A secret value's <c>hasStoredValue</c> comes with the value itself (the record's read values).
/// </summary>
public sealed class ExportContext
{
    public required DateOnly Today { get; init; }

    /// <summary>Secrets and certificates are exported (metadata only) only when this is true.</summary>
    public bool IncludeSensitive { get; init; }

    /// <summary>Images in rich text and attachment fields show in place only when attachments are included.</summary>
    public bool IncludeAttachments { get; init; }

    /// <summary>The record's own attachments by id. An <c>attachment:</c> image that isn't one of them is never shown.</summary>
    public IReadOnlyDictionary<Guid, ExportAttachment> Attachments { get; init; } = new Dictionary<Guid, ExportAttachment>();

    /// <summary>Names of the records that link fields point at.</summary>
    public IReadOnlyDictionary<Guid, string> RecordNames { get; init; } = new Dictionary<Guid, string>();

    /// <summary>Link type labels by code, ignoring case.</summary>
    public IReadOnlyDictionary<string, string> LinkTypeLabels { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>A context for tests and for values that need nothing from the record.</summary>
    public static ExportContext For(DateOnly today, bool includeSensitive = false) => new() { Today = today, IncludeSensitive = includeSensitive };
}

/// <summary>How exports write dates, numbers and sizes: always the same, whatever the server's culture.</summary>
public static class ExportText
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>"Oct 3, 2026".</summary>
    public static string Day(DateOnly day) => day.ToString("MMM d, yyyy", Culture);

    /// <summary>"Oct 3, 2026", from a UTC time.</summary>
    public static string Day(DateTime utc) => Day(DateOnly.FromDateTime(utc));

    /// <summary>"Oct 3, 2026 at 14:32 UTC".</summary>
    public static string Moment(DateTime utc) => $"{Day(utc)} at {utc.ToString("HH:mm", Culture)} UTC";

    /// <summary>"12 days", "1 day".</summary>
    public static string Days(int days) => days == 1 ? "1 day" : $"{days.ToString("N0", Culture)} days";

    /// <summary>"2,100", "12.5": numbers with a thousands separator, decimals as stored.</summary>
    public static string Number(decimal number)
    {
        var whole = decimal.Truncate(number);
        var fraction = number - whole;
        var text = whole.ToString("N0", Culture);
        if (fraction != 0)
        {
            var digits = number.ToString(Culture);
            text += digits[digits.IndexOf('.', StringComparison.Ordinal)..];
        }

        return number < 0 && whole == 0 ? "-" + text : text;
    }

    /// <summary>"184 KB", "1.2 MB", "900 bytes".</summary>
    public static string Size(long bytes) => bytes switch
    {
        >= 1024 * 1024 => (bytes / (1024d * 1024)).ToString(bytes >= 10 * 1024 * 1024 ? "0" : "0.#", Culture) + " MB",
        >= 1024 => (bytes / 1024d).ToString("0", Culture) + " KB",
        _ => $"{bytes.ToString(Culture)} bytes",
    };

    /// <summary>A count with its noun: "1 server", "5 servers".</summary>
    public static string Count(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count.ToString("N0", Culture)} {many}";
}

/// <summary>
/// Which attachments an export shows in place (sub-project 3 spec 5): PNG, JPEG, GIF and WebP images only, never SVG,
/// within <see cref="MaxImageBytes"/> each and <see cref="MaxExportBytes"/> for the whole export.
/// </summary>
public static class ExportImages
{
    public const long MaxImageBytes = 5L * 1024 * 1024;

    public const long MaxExportBytes = 25L * 1024 * 1024;

    private static readonly HashSet<string> ImageTypes = new(StringComparer.OrdinalIgnoreCase) { "image/png", "image/jpeg", "image/gif", "image/webp" };

    public static bool IsImageType(string contentType) => ImageTypes.Contains(contentType);

    /// <summary>The kind of file people read: "PNG image", "PDF", "Word document".</summary>
    public static string Describe(string fileName, string contentType)
    {
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        return extension switch
        {
            "png" or "gif" or "bmp" or "webp" => $"{extension.ToUpperInvariant()} image",
            "jpg" or "jpeg" => "JPEG image",
            "tif" or "tiff" => "TIFF image",
            "pdf" => "PDF",
            "docx" or "doc" => "Word document",
            "xlsx" or "xls" => "Excel workbook",
            "pptx" or "ppt" => "PowerPoint presentation",
            "vsdx" => "Visio drawing",
            "zip" => "Zip archive",
            "csv" => "CSV file",
            "txt" or "log" => "Text file",
            "md" => "Markdown file",
            "msg" => "Outlook message",
            _ => contentType,
        };
    }

    /// <summary>The short type on a file's plate: "png", "pdf", or "file".</summary>
    public static string Extension(string fileName)
    {
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        return extension.Length is > 0 and <= 4 && extension.All(char.IsAsciiLetterOrDigit) ? extension : "file";
    }
}
~~~~

Create `src/Vitals.Core/Export/ExportValues.cs`:

~~~~csharp
namespace Vitals.Core.Export;

/// <summary>Small builders the field types share when they export a value.</summary>
public static class ExportValues
{
    /// <summary>One field as a label and its value, or nothing when the value says nothing.</summary>
    public static IReadOnlyList<ExportBlock> Row(string label, IReadOnlyList<ExportInline> value, string? note = null) =>
        value.Count == 0 ? [] : [new KeyValueBlock([new KeyValueRow(label, [new ParagraphBlock(value)], note)])];

    /// <summary>Plain text, kept as typed: each line break of a multi-line value stays a line break.</summary>
    public static IReadOnlyList<ExportInline> Text(string? text, TextStyle style = TextStyle.None)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var lines = text.Trim().ReplaceLineEndings("\n").Split('\n');
        var inlines = new List<ExportInline>();
        foreach (var line in lines)
        {
            if (inlines.Count > 0)
            {
                inlines.Add(LineBreak.Instance);
            }

            inlines.Add(new TextRun(line.TrimEnd(), style));
        }

        return inlines;
    }

    /// <summary>A link when the address is http, https or mailto; otherwise the address as plain text (spec 2 section 6).</summary>
    public static ExportInline Link(string href, string? text = null, TextStyle style = TextStyle.None) =>
        SafeHref(href) is { } safe ? new LinkRun(safe, string.IsNullOrWhiteSpace(text) ? href : text.Trim(), style) : new TextRun(string.IsNullOrWhiteSpace(text) ? href : text.Trim(), style);

    /// <summary>The address when it may be a link in an export (http, https with a host and no user name, or mailto), else null.</summary>
    public static string? SafeHref(string? href)
    {
        var value = href?.Trim();
        if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Scheme == Uri.UriSchemeMailto)
        {
            return uri.AbsoluteUri;
        }

        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.Host.Length > 0 && uri.UserInfo.Length == 0
            ? uri.AbsoluteUri
            : null;
    }

    /// <summary>The inline content of a scalar value's export (its first row's first paragraph), for a table cell.</summary>
    public static IReadOnlyList<ExportInline> InlinesOf(IReadOnlyList<ExportBlock> blocks)
    {
        foreach (var block in blocks)
        {
            if (block is KeyValueBlock { Rows: [var row, ..] } && row.Value is [ParagraphBlock paragraph, ..])
            {
                return paragraph.Inlines;
            }

            if (block is ParagraphBlock own)
            {
                return own.Inlines;
            }
        }

        return [];
    }

    /// <summary>Inline lists joined by line breaks.</summary>
    public static IReadOnlyList<ExportInline> Lines(IEnumerable<IReadOnlyList<ExportInline>> lines)
    {
        var joined = new List<ExportInline>();
        foreach (var line in lines.Where(l => l.Count > 0))
        {
            if (joined.Count > 0)
            {
                joined.Add(LineBreak.Instance);
            }

            joined.AddRange(line);
        }

        return joined;
    }

    /// <summary>Consecutive label-and-value blocks merged into one, so a section's simple fields read as one table.</summary>
    public static IReadOnlyList<ExportBlock> Merge(IEnumerable<ExportBlock> blocks)
    {
        var merged = new List<ExportBlock>();
        foreach (var block in blocks)
        {
            if (block is KeyValueBlock next && merged.Count > 0 && merged[^1] is KeyValueBlock previous)
            {
                merged[^1] = new KeyValueBlock([.. previous.Rows, .. next.Rows]);
            }
            else
            {
                merged.Add(block);
            }
        }

        return merged;
    }

    /// <summary>The plain text of inlines, for headings, alt text and the like.</summary>
    public static string PlainText(IEnumerable<ExportInline> inlines) =>
        string.Concat(inlines.Select(i => i switch
        {
            TextRun t => t.Text,
            LinkRun l => l.Text,
            LineBreak => " ",
            _ => string.Empty,
        }));
}
~~~~

- [ ] **Step 4: Write the rich-text converter**

Create `src/Vitals.Core/Export/RichTextBlocks.cs`:

~~~~csharp
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Vitals.Core.Fields.Types;
using Vitals.Core.RichText;

namespace Vitals.Core.Export;

/// <summary>
/// Turns stored rich text into export blocks (sub-project 3 spec 4). The markup is sanitized again first, through the
/// same sanitizer and limits as a save (spec 1 section 4.4), so nothing outside the subset reaches a renderer: only
/// paragraphs, the two heading levels, lists, code, quotes, tables, bold, italic, links and images remain, and
/// renderers escape every piece of text they write. Links keep http, https and mailto only; an <c>attachment:</c> link
/// becomes its text and the file's name. An <c>attachment:</c> image shows only when it is one of the record's own
/// attachments; any other image is left out, with its alt text.
/// </summary>
public static partial class RichTextBlocks
{
    public const string UnreadableText = "This text couldn’t be exported. It is in VITALS.";

    private static readonly HashSet<string> BlockTags = ["p", "h3", "h4", "ul", "ol", "li", "pre", "blockquote", "table", "thead", "tbody", "tr", "th", "td"];

    public static IReadOnlyList<ExportBlock> Convert(string? html, ExportContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }

        var sanitized = RichTextSanitizer.Process(html, RichTextFieldType.MaxLength, RichTextFieldType.MaxDepth);
        if (sanitized.Problem != RichTextProblem.None)
        {
            return [new ParagraphBlock([new TextRun(UnreadableText, TextStyle.Muted)])];
        }

        var body = new HtmlParser().ParseDocument(sanitized.Html).Body;
        var blocks = new List<ExportBlock>();
        if (body is not null)
        {
            Flow(body.ChildNodes, blocks, context);
        }

        return blocks;
    }

    /// <summary>Block content: inline runs between blocks become paragraphs.</summary>
    private static void Flow(INodeList nodes, List<ExportBlock> blocks, ExportContext context)
    {
        var inlines = new List<ExportInline>();
        foreach (var node in nodes)
        {
            if (node is IElement element && BlockTags.Contains(element.LocalName))
            {
                Flush(inlines, blocks);
                Block(element, blocks, context);
            }
            else
            {
                Inline(node, TextStyle.None, inlines, blocks, context);
            }
        }

        Flush(inlines, blocks);
    }

    private static void Block(IElement element, List<ExportBlock> blocks, ExportContext context)
    {
        switch (element.LocalName)
        {
            case "h3":
            case "h4":
                if (Collapse(element.TextContent).Trim() is { Length: > 0 } heading)
                {
                    blocks.Add(new HeadingBlock(element.LocalName == "h3" ? 1 : 2, heading));
                }

                break;
            case "ul":
            case "ol":
                var items = new List<IReadOnlyList<ExportBlock>>();
                foreach (var item in element.Children)
                {
                    var itemBlocks = new List<ExportBlock>();
                    Flow(item.ChildNodes, itemBlocks, context);
                    if (itemBlocks.Count > 0)
                    {
                        items.Add(itemBlocks);
                    }
                }

                if (items.Count > 0)
                {
                    blocks.Add(new ListBlock(element.LocalName == "ol", items));
                }

                break;
            case "pre":
                var code = element.TextContent.ReplaceLineEndings("\n").TrimEnd('\n');
                if (code.Trim().Length > 0)
                {
                    blocks.Add(new CodeBlock(code));
                }

                break;
            case "blockquote":
                var quoted = new List<ExportBlock>();
                Flow(element.ChildNodes, quoted, context);
                if (quoted.Count > 0)
                {
                    blocks.Add(new QuoteBlock(quoted));
                }

                break;
            case "table":
                if (Table(element, context) is { } table)
                {
                    blocks.Add(table);
                }

                break;
            default:
                // p, and a stray li, tr or cell: its content as a paragraph (images inside it become their own blocks).
                Flow(element.ChildNodes, blocks, context);
                break;
        }
    }

    private static void Inline(INode node, TextStyle style, List<ExportInline> inlines, List<ExportBlock> blocks, ExportContext context)
    {
        switch (node)
        {
            case IText text:
                inlines.Add(new TextRun(Collapse(text.Data), style));
                break;
            case IElement { LocalName: "br" }:
                inlines.Add(LineBreak.Instance);
                break;
            case IElement { LocalName: "img" } image:
                Flush(inlines, blocks);
                if (Image(image, context) is { } imageBlock)
                {
                    blocks.Add(imageBlock);
                }

                break;
            case IElement { LocalName: "a" } anchor:
                var label = Collapse(anchor.TextContent).Trim();
                var href = anchor.GetAttribute("href") ?? string.Empty;
                if (AttachmentId(href) is { } id)
                {
                    var file = context.Attachments.GetValueOrDefault(id);
                    inlines.Add(new TextRun(label.Length > 0 ? label : file?.FileName ?? string.Empty, style));
                    if (file is not null && !string.Equals(label, file.FileName, StringComparison.Ordinal))
                    {
                        inlines.Add(new TextRun($" (attachment {file.FileName})", style | TextStyle.Muted));
                    }
                }
                else if (ExportValues.SafeHref(href) is { } safe)
                {
                    inlines.Add(new LinkRun(safe, label.Length > 0 ? label : href, style));
                }
                else
                {
                    inlines.Add(new TextRun(label, style));
                }

                break;
            case IElement element:
                var inner = style | element.LocalName switch
                {
                    "strong" => TextStyle.Bold,
                    "em" => TextStyle.Italic,
                    "code" => TextStyle.Code,
                    _ => TextStyle.None,
                };
                foreach (var child in element.ChildNodes)
                {
                    if (child is IElement block && BlockTags.Contains(block.LocalName))
                    {
                        Flush(inlines, blocks);
                        Block(block, blocks, context);
                    }
                    else
                    {
                        Inline(child, inner, inlines, blocks, context);
                    }
                }

                break;
        }
    }

    /// <summary>A record's own image, or nothing (another record's file, or not an image) but its alt text.</summary>
    private static ExportBlock? Image(IElement image, ExportContext context)
    {
        var alt = Collapse(image.GetAttribute("alt") ?? string.Empty).Trim();
        if (AttachmentId(image.GetAttribute("src")) is { } id && context.Attachments.TryGetValue(id, out var file) && file.IsImage)
        {
            return new ImageBlock(context.IncludeAttachments ? file : file with { Content = null }, alt);
        }

        return alt.Length > 0 ? new ParagraphBlock([new TextRun($"Image: {alt}", TextStyle.Muted)]) : null;
    }

    private static TableBlock? Table(IElement table, ExportContext context)
    {
        // This table's own rows: a table in a cell has its rows read with that cell.
        var rows = table.QuerySelectorAll("tr").Where(r => r.Closest("table") == table).ToList();
        if (rows.Count == 0)
        {
            return null;
        }

        var header = rows[0].Children.All(c => c.LocalName == "th") ? rows[0] : null;
        var width = rows.Max(r => r.Children.Length);
        var columns = Enumerable.Range(0, width)
            .Select(i => new ExportColumn(header is not null && i < header.Children.Length ? Collapse(header.Children[i].TextContent).Trim() : string.Empty))
            .ToList();
        var data = rows
            .Where(r => r != header)
            .Select(r => (ExportRow)new ExportDataRow(Enumerable.Range(0, width)
                .Select(i => i < r.Children.Length ? Cell(r.Children[i], context) : (IReadOnlyList<ExportInline>)[])
                .ToList()))
            .ToList();
        return new TableBlock(columns, data);
    }

    /// <summary>A cell's content as one run of inlines: its paragraphs and a table's rows become lines, and images their file names.</summary>
    private static IReadOnlyList<ExportInline> Cell(IElement cell, ExportContext context)
    {
        var blocks = new List<ExportBlock>();
        Flow(cell.ChildNodes, blocks, context);
        return ExportValues.Lines(blocks.Select(b => b switch
        {
            ParagraphBlock p => p.Inlines,
            ImageBlock i => (IReadOnlyList<ExportInline>)[new TextRun(i.Attachment.FileName, TextStyle.Muted)],
            HeadingBlock h => [new TextRun(h.Text, TextStyle.Bold)],
            CodeBlock c => [new TextRun(c.Text, TextStyle.Code)],
            TableBlock t => ExportValues.Lines(t.Rows.OfType<ExportDataRow>().Select(r => (IReadOnlyList<ExportInline>)[.. r.Cells.Where(c => c.Count > 0).SelectMany((c, i) => i == 0 ? c : c.Prepend(new TextRun(" · ")))])),
            _ => [],
        }));
    }

    /// <summary>The runs so far as a paragraph: white space trimmed at both ends, neighbours of one style joined.</summary>
    private static void Flush(List<ExportInline> inlines, List<ExportBlock> blocks)
    {
        var tidy = new List<ExportInline>();
        foreach (var inline in inlines)
        {
            if (inline is TextRun run && tidy.Count > 0 && tidy[^1] is TextRun last && last.Style == run.Style)
            {
                tidy[^1] = last with { Text = last.Text + run.Text };
            }
            else
            {
                tidy.Add(inline);
            }
        }

        inlines.Clear();
        while (tidy.Count > 0 && tidy[0] is LineBreak)
        {
            tidy.RemoveAt(0);
        }

        while (tidy.Count > 0 && tidy[^1] is LineBreak)
        {
            tidy.RemoveAt(tidy.Count - 1);
        }

        if (tidy.Count > 0 && tidy[0] is TextRun first)
        {
            tidy[0] = first with { Text = first.Text.TrimStart() };
        }

        if (tidy.Count > 0 && tidy[^1] is TextRun end)
        {
            tidy[^1] = end with { Text = end.Text.TrimEnd() };
        }

        tidy.RemoveAll(i => i is TextRun { Text.Length: 0 });
        if (tidy.Any(i => i is not LineBreak))
        {
            blocks.Add(new ParagraphBlock(tidy));
        }
    }

    private static Guid? AttachmentId(string? href) =>
        href is not null
        && href.StartsWith(RichTextSanitizer.AttachmentScheme + ":", StringComparison.OrdinalIgnoreCase)
        && Guid.TryParse(href[(RichTextSanitizer.AttachmentScheme.Length + 1)..], out var id)
            ? id
            : null;

    private static string Collapse(string text) => WhiteSpace().Replace(text, " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
~~~~

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Core.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   471, Skipped:     0, Total:   471
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add src/Vitals.Core/Export/ExportDocument.cs src/Vitals.Core/Export/ExportBlocks.cs src/Vitals.Core/Export/ExportContext.cs src/Vitals.Core/Export/ExportValues.cs src/Vitals.Core/Export/RichTextBlocks.cs
git add tests/Vitals.Core.Tests/Export/ExportTextTests.cs tests/Vitals.Core.Tests/Export/RichTextBlocksTests.cs
git commit -m "feat(core): the export document, and rich text as export blocks

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 2: Each field type exports its own values

Decision 2 and 4. `IFieldType` gains `Export`; `FieldTypeBase` gives a label and the value's text, and every type that
holds more than text says how it reads: tables for servers and contacts, cards for certificates and secrets (only
with sensitive fields), and so on. `SensitiveFields` says which fields are sensitive.

**Files:**
- Create: `src/Vitals.Core/Export/SensitiveFields.cs`
- Modify: `src/Vitals.Core/Fields/IFieldType.cs`, `src/Vitals.Core/Fields/FieldTypeBase.cs`, and in `src/Vitals.Core/Fields/Types/`: `NumberFieldType.cs`, `DateFieldType.cs`, `CheckboxFieldType.cs`, `HostNameFieldType.cs`, `IpAddressFieldType.cs`, `UrlFieldType.cs`, `RichTextFieldType.cs`, `ContactFieldType.cs`, `ExternalReferenceFieldType.cs`, `RecordLinkFieldType.cs`, `AttachmentFieldType.cs`, `SecretFieldType.cs`, `CertificateFieldType.cs`, `ServerFieldType.cs`, `ListFieldType.cs`, `TableFieldType.cs`
- Test: `tests/Vitals.Core.Tests/Export/FieldExportTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Export/FieldExportTests.cs`:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Export;

/// <summary>Each field type's Export (sub-project 3 spec 6): empty, normal and edge values.</summary>
public class FieldExportTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);

    private static ExportContext Context(bool sensitive = false) => ExportContext.For(Today, sensitive);

    private static IReadOnlyList<ExportBlock> Export(string type, string? json, string? settings = null, ExportContext? context = null) =>
        F.Registry.Get(type).Export(json is null ? null : F.J(json), F.Def(type, settings, label: "Field"), context ?? Context());

    /// <summary>The single row a scalar value exports to, as its label and plain text.</summary>
    private static (string Label, string Text) Row(IReadOnlyList<ExportBlock> blocks)
    {
        var row = Assert.Single(Assert.IsType<KeyValueBlock>(Assert.Single(blocks)).Rows);
        return (row.Label, ExportValues.PlainText(Assert.IsType<ParagraphBlock>(Assert.Single(row.Value)).Inlines));
    }

    [Theory]
    [InlineData("text")]
    [InlineData("number")]
    [InlineData("date")]
    [InlineData("checkbox")]
    [InlineData("url")]
    [InlineData("ipAddress")]
    [InlineData("hostName")]
    [InlineData("richText")]
    [InlineData("contact")]
    [InlineData("server")]
    [InlineData("secret")]
    [InlineData("certificate")]
    [InlineData("attachment")]
    [InlineData("recordLink")]
    [InlineData("externalReference")]
    [InlineData("list")]
    [InlineData("table")]
    public void No_value_exports_nothing(string type)
    {
        var settings = type switch
        {
            "list" => """{"itemType":"text"}""",
            "table" => """{"columns":[{"key":"a","label":"A","type":"text"}]}""",
            _ => null,
        };

        Assert.Empty(Export(type, null, settings, Context(sensitive: true)));
    }

    [Fact]
    public void Text_keeps_its_line_breaks_and_numbers_read_with_separators()
    {
        var lines = Assert.IsType<ParagraphBlock>(Assert.Single(Assert.IsType<KeyValueBlock>(Assert.Single(Export("text", "\"Tier 2\\nthen the account manager\""))).Rows[0].Value)).Inlines;

        Assert.Equal([new TextRun("Tier 2"), LineBreak.Instance, new TextRun("then the account manager")], lines);
        Assert.Equal(("Field", "2,100"), Row(Export("number", "2100")));
        Assert.Equal(("Field", "12.5"), Row(Export("number", "12.5")));
    }

    [Fact]
    public void Dates_checkboxes_and_hosts_read_as_people_write_them()
    {
        Assert.Equal(("Field", "Jun 30, 2027"), Row(Export("date", "\"2027-06-30\"")));
        Assert.Equal(("Field", "Yes"), Row(Export("checkbox", "true")));
        Assert.Equal(("Field", "No"), Row(Export("checkbox", "false")));
        Assert.Empty(Export("date", "\"30/06/2027\""));
        var host = Assert.IsType<ParagraphBlock>(Assert.IsType<KeyValueBlock>(Assert.Single(Export("hostName", "\"hrapp-p01.corp.riverton.example\""))).Rows[0].Value[0]).Inlines;
        Assert.Equal([new TextRun("hrapp-p01.corp.riverton.example", TextStyle.Mono)], host);
    }

    [Fact]
    public void A_link_shows_its_label_then_its_address_and_only_web_and_mail_addresses_become_links()
    {
        var inlines = ExportValues.InlinesOf(Export("url", """{"url":"https://harbor.riverton.example/saml/acs","label":"Assertion consumer service"}"""));

        Assert.Equal(new TextRun("Assertion consumer service"), inlines[0]);
        Assert.Equal(new LinkRun("https://harbor.riverton.example/saml/acs", "https://harbor.riverton.example/saml/acs", TextStyle.Mono), inlines[2]);
        Assert.Equal([new TextRun("javascript:alert(1)", TextStyle.Mono)], ExportValues.InlinesOf(Export("url", """{"url":"javascript:alert(1)"}""")));
    }

    [Fact]
    public void Secrets_and_certificates_export_nothing_unless_sensitive_fields_are_included()
    {
        const string Secret = """{"id":"5eed0000-0000-7000-8000-0000000000a1","name":"svc_harbor_sftp","location":"kv/apps/harbor/sftp","expiresOn":"2026-10-31","hasStoredValue":true}""";
        const string Certificate = """{"subject":"harbor.riverton.example","issuer":"Sectigo RSA OV","expiresOn":"2026-10-15"}""";

        Assert.Empty(Export("secret", Secret));
        Assert.Empty(Export("certificate", Certificate));
        Assert.Empty(Export("list", $"[{Secret}]", """{"itemType":"secret"}"""));

        var secret = Assert.IsType<CardBlock>(Assert.Single(Export("secret", Secret, context: Context(sensitive: true))));
        Assert.Equal((CardKind.Secret, "svc_harbor_sftp", new ExpiryTag(ExpirySeverity.Warning, 28)), (secret.Kind, secret.Title, secret.Tag));
        Assert.Equal(["Location", "Expires", "Value"], secret.Rows.Select(r => r.Label));
        Assert.Equal("28 days after this export", secret.Rows[1].Note);
        Assert.Equal("Value stored in VITALS", Assert.IsType<ValueSlotBlock>(Assert.Single(secret.Rows[2].Value)).Text);

        var certificate = Assert.IsType<CardBlock>(Assert.Single(Export("certificate", Certificate, context: Context(sensitive: true))));
        Assert.Equal((CardKind.Certificate, "harbor.riverton.example", ExpirySeverity.Warning, 12), (certificate.Kind, certificate.Title, certificate.Tag!.Severity, certificate.Tag.Days));
    }

    [Fact]
    public void A_secret_without_a_stored_value_says_so_and_never_carries_a_value()
    {
        var card = Assert.IsType<CardBlock>(Assert.Single(Export("secret", """{"name":"api","value":"hunter2"}""", context: Context(sensitive: true))));

        Assert.Equal("No value stored", Assert.IsType<ValueSlotBlock>(card.Rows.Single(r => r.Label == "Value").Value[0]).Text);
        Assert.DoesNotContain("hunter2", string.Join(" ", card.Rows.SelectMany(r => r.Value).OfType<ParagraphBlock>().Select(p => ExportValues.PlainText(p.Inlines))), StringComparison.Ordinal);
    }

    [Fact]
    public void Servers_are_a_table_grouped_by_environment_with_the_templates_columns_that_have_values()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Export(
            "list",
            """
            [
              { "host": "hrapp-p01.corp.riverton.example", "ips": ["10.20.4.11"], "role": "App", "environment": "Production", "url": "https://harbor.riverton.example" },
              { "host": "hrapp-p02.corp.riverton.example", "ips": ["10.20.4.12"], "role": "Sync", "environment": "Production" },
              { "host": "hrapp-d01.corp.riverton.example", "environment": "Development" }
            ]
            """,
            """{"itemType":"server"}""")));

        Assert.Equal(["Host", "IP", "Role", "URL"], table.Columns.Select(c => c.Header));
        Assert.Equal(new ExportGroupRow("Production", "2 servers"), table.Rows[0]);
        Assert.Equal(new ExportGroupRow("Development", "1 server"), table.Rows[3]);
        var first = Assert.IsType<ExportDataRow>(table.Rows[1]);
        Assert.Equal(new LinkRun("https://harbor.riverton.example/", "harbor.riverton.example"), Assert.Single(first.Cells[3]));
        Assert.Equal(new TextRun("None", TextStyle.Muted), Assert.Single(Assert.IsType<ExportDataRow>(table.Rows[2]).Cells[3]));
    }

    [Fact]
    public void A_template_that_chooses_server_columns_gets_those_columns()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Export(
            "list",
            """[{ "host": "sqlclus01-n1.corp.riverton.example", "aliases": ["hrsql-p02.corp.riverton.example"], "platform": "virtual", "ips": ["10.0.0.1"], "environment": "Production" }]""",
            """{"itemType":"server","itemSettings":{"columns":["host","aliases","platform","environment"]}}""")));

        Assert.Equal(["Host", "DNS aliases", "Platform"], table.Columns.Select(c => c.Header));
        Assert.Equal(new TextRun("Virtual"), Assert.Single(Assert.IsType<ExportDataRow>(table.Rows[1]).Cells[2]));
    }

    [Fact]
    public void Contacts_are_a_table_with_internal_or_external_under_each_name()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Export(
            "list",
            """
            [
              { "name": "Dana Whitfield", "role": "System owner", "phone": "x4412", "email": "dana.whitfield@riverton.example", "isInternal": true },
              { "name": "Northwind Support Desk", "role": "Vendor support", "directoryUrl": "https://support.northwind.example" }
            ]
            """,
            """{"itemType":"contact"}""")));

        Assert.Equal(["Name", "Role", "Phone", "Email or portal"], table.Columns.Select(c => c.Header));
        var vendor = Assert.IsType<ExportDataRow>(table.Rows[1]);
        Assert.Equal(new TextRun("External", TextStyle.Muted), vendor.Cells[0][2]);
        Assert.Equal(new LinkRun("https://support.northwind.example/", "support.northwind.example"), Assert.Single(vendor.Cells[3]));
        Assert.Equal(new LinkRun("mailto:dana.whitfield@riverton.example", "dana.whitfield@riverton.example"), Assert.Single(Assert.IsType<ExportDataRow>(table.Rows[0]).Cells[3]));
    }

    [Fact]
    public void Other_lists_read_one_item_a_line_and_tables_keep_their_label_and_columns()
    {
        Assert.Equal(("Field", "sqlprod.corp.riverton.example payroll-db.corp.riverton.example"), Row(Export("list", """["sqlprod.corp.riverton.example","payroll-db.corp.riverton.example"]""", """{"itemType":"hostName"}""")));

        var row = Assert.Single(Assert.IsType<KeyValueBlock>(Assert.Single(Export(
            "table",
            """[{"id":"5eed0000-0000-7000-8000-0000000000b1","instance":"MSSQLSERVER","port":"1433"}]""",
            """{"columns":[{"key":"instance","label":"Instance","type":"text"},{"key":"port","label":"Port","type":"text"}]}"""))).Rows);
        Assert.Equal("Field", row.Label);
        var table = Assert.IsType<TableBlock>(Assert.Single(row.Value));
        Assert.Equal(["Instance", "Port"], table.Columns.Select(c => c.Header));
        Assert.Equal([[new TextRun("MSSQLSERVER")], [new TextRun("1433")]], Assert.IsType<ExportDataRow>(Assert.Single(table.Rows)).Cells);
    }

    [Fact]
    public void Links_attachments_and_external_references_name_what_they_point_at()
    {
        var erp = Guid.CreateVersion7();
        var file = Guid.CreateVersion7();
        var context = new ExportContext
        {
            Today = Today,
            RecordNames = new Dictionary<Guid, string> { [erp] = "Riverton ERP" },
            LinkTypeLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["depends-on"] = "Depends on" },
            Attachments = new Dictionary<Guid, ExportAttachment> { [file] = new(file, "harbor-dr-runbook.pdf", "application/pdf", 1200, "ab", new DateTime(2026, 9, 30), "Marcus Lee") },
        };

        Assert.Equal(("Field", "Riverton ERP · Depends on"), Row(Export("recordLink", $$"""{"recordId":"{{erp}}","linkType":"depends-on"}""", context: context)));
        Assert.Equal(("Field", "A record that no longer exists"), Row(Export("recordLink", $$"""{"recordId":"{{Guid.CreateVersion7()}}"}""", context: context)));
        Assert.Equal(("Field", "harbor-dr-runbook.pdf"), Row(Export("attachment", $$"""{"attachmentIds":["{{file}}"]}""", context: context)));
        Assert.Equal(("Field", "CI0004127 Harbor HR Production"), Row(Export("externalReference", """{"externalId":"CI0004127","name":"Harbor HR Production"}""")));
    }

    [Fact]
    public void A_contact_field_reads_name_and_role_then_how_to_reach_them()
    {
        Assert.Equal(("Field", "Priya Raman · Payroll lead x4471 · priya.raman@riverton.example"), Row(Export("contact", """{"name":"Priya Raman","role":"Payroll lead","phone":"x4471","email":"priya.raman@riverton.example"}""")));
    }

    [Fact]
    public void Sensitive_fields_are_secrets_certificates_and_lists_of_them()
    {
        Assert.True(SensitiveFields.Holds(F.Registry.Get("secret"), F.Def("secret")));
        Assert.True(SensitiveFields.Holds(F.Registry.Get("certificate"), F.Def("certificate")));
        Assert.True(SensitiveFields.Holds(F.Registry.Get("list"), F.Def("list", """{"itemType":"certificate"}""")));
        Assert.False(SensitiveFields.Holds(F.Registry.Get("list"), F.Def("list", """{"itemType":"server"}""")));
        Assert.False(SensitiveFields.Holds(F.Registry.Get("text"), F.Def("text")));
    }

    [Fact]
    public void A_value_the_type_cannot_read_is_left_out_rather_than_guessed()
    {
        Assert.Empty(Export("number", "\"many\""));
        Assert.Empty(Export("contact", "\"Dana\""));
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
error CS0103: The name 'SensitiveFields' does not exist in the current context
error CS1061: 'IFieldType' does not contain a definition for 'Export' and no accessible extension method 'Export' accepting a first argument of type 'IFieldType' could be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: Add `Export` to the field type contract**

In `src/Vitals.Core/Fields/IFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields;
~~~~

In `src/Vitals.Core/Fields/IFieldType.cs`, replace:

~~~~csharp
    IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition);

    IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition);
}
~~~~

with:

~~~~csharp
    IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition);

    IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition);

    /// <summary>
    /// The value as export blocks (sub-project 3 spec 4): usually one label-and-value row, a table for lists of servers
    /// and contacts, a card for a certificate or secret (only when <see cref="ExportContext.IncludeSensitive"/>), and
    /// nothing for no value. Renderers only ever see these blocks.
    /// </summary>
    IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context);
}
~~~~

In `src/Vitals.Core/Fields/FieldTypeBase.cs`, replace:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Vitals.Core.Fields;
~~~~

with:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Vitals.Core.Export;

namespace Vitals.Core.Fields;
~~~~

In `src/Vitals.Core/Fields/FieldTypeBase.cs`, replace:

~~~~csharp
    public virtual IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) => [];

    protected virtual IEnumerable<FieldError> ValidateParsedSettings(TSettings settings, FieldPath path) => [];
~~~~

with:

~~~~csharp
    public virtual IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) => [];

    /// <summary>By default the value's text beside the field's label.</summary>
    public virtual IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, ExportValues.Text(JsonRead.String(value)));

    protected virtual IEnumerable<FieldError> ValidateParsedSettings(TSettings settings, FieldPath path) => [];
~~~~

Create `src/Vitals.Core/Export/SensitiveFields.cs`:

~~~~csharp
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Export;

/// <summary>
/// The fields an export calls sensitive (sub-project 3 spec 2): secrets and certificates, alone or in a list. They are
/// exported, as metadata only, when the person chooses "Sensitive fields"; otherwise they are left out and the export
/// says so.
/// </summary>
public static class SensitiveFields
{
    public static bool Holds(IFieldType type, FieldDefinition definition) => type switch
    {
        SecretFieldType or CertificateFieldType => true,
        ListFieldType list => list.ItemTypeOf(definition) is SecretFieldType or CertificateFieldType,
        _ => false,
    };
}
~~~~

- [ ] **Step 4: Each type's export**

In `src/Vitals.Core/Fields/Types/NumberFieldType.cs`, replace:

~~~~csharp
using System.Globalization;
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Globalization;
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/NumberFieldType.cs`, replace:

~~~~csharp
            yield return Error(path.Property("min"), "The minimum must not be greater than the maximum.");
        }
    }
}
~~~~

with:

~~~~csharp
            yield return Error(path.Property("min"), "The minimum must not be greater than the maximum.");
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        JsonRead.Decimal(value) is { } number ? ExportValues.Row(definition.Label, [new TextRun(ExportText.Number(number))]) : [];
}
~~~~

In `src/Vitals.Core/Fields/Types/DateFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/DateFieldType.cs`, replace:

~~~~csharp
            yield return new WatchedDate(definition.Key, null, WatchKind.Date, definition.Label, date);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return new WatchedDate(definition.Key, null, WatchKind.Date, definition.Label, date);
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        Validators.TryParseDate(JsonRead.String(value), out var date) ? ExportValues.Row(definition.Label, [new TextRun(ExportText.Day(date))]) : [];
}
~~~~

In `src/Vitals.Core/Fields/Types/CheckboxFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/CheckboxFieldType.cs`, replace:

~~~~csharp
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.IsBoolean(value);
}
~~~~

with:

~~~~csharp
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.IsBoolean(value);

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        JsonRead.IsBoolean(value) ? ExportValues.Row(definition.Label, [new TextRun(value!.GetValue<bool>() ? "Yes" : "No")]) : [];
}
~~~~

In `src/Vitals.Core/Fields/Types/HostNameFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/HostNameFieldType.cs`, replace:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.Host, s);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.Host, s);
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, ExportValues.Text(JsonRead.String(value), TextStyle.Mono));
}
~~~~

In `src/Vitals.Core/Fields/Types/IpAddressFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/IpAddressFieldType.cs`, replace:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.Ip, Validators.CanonicalIp(s));
        }
    }
}
~~~~

with:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.Ip, Validators.CanonicalIp(s));
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, ExportValues.Text(JsonRead.String(value), TextStyle.Mono));
}
~~~~

In `src/Vitals.Core/Fields/Types/UrlFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/UrlFieldType.cs`, replace:

~~~~csharp
    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "url"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "label", "url");
}
~~~~

with:

~~~~csharp
    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "url"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "label", "url");

    /// <summary>
    /// The label, then the address as a link (an address that isn't http or https stays text); a label that is the address
    /// without its scheme is the link's text.
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, Inlines(value));

    internal static IReadOnlyList<ExportInline> Inlines(JsonNode? value)
    {
        if (ObjectValue.Str(value, "url") is not { Length: > 0 } url)
        {
            return [];
        }

        // A label that is just the address without its scheme (support.northwind.example) names the link itself.
        var label = ObjectValue.Str(value, "label")?.Trim();
        var bare = url.Trim();
        bare = bare[(bare.IndexOf("://", StringComparison.Ordinal) is var at and >= 0 ? at + 3 : 0)..].TrimEnd('/');
        if (string.IsNullOrEmpty(label) || string.Equals(label, url.Trim(), StringComparison.Ordinal))
        {
            return [ExportValues.Link(url, url, TextStyle.Mono)];
        }

        return string.Equals(label, bare, StringComparison.OrdinalIgnoreCase)
            ? [ExportValues.Link(url, label)]
            : [new TextRun(label), LineBreak.Instance, ExportValues.Link(url, url, TextStyle.Mono)];
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/RichTextFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.RichText;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;
using Vitals.Core.RichText;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/RichTextFieldType.cs`, replace:

~~~~csharp
            yield return new SearchText(text, SearchWeight.Long);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return new SearchText(text, SearchWeight.Long);
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        RichTextBlocks.Convert(JsonRead.String(value), context) is { Count: > 0 } blocks ? [new KeyValueBlock([new KeyValueRow(definition.Label, blocks)])] : [];
}
~~~~

In `src/Vitals.Core/Fields/Types/ContactFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/ContactFieldType.cs`, replace:

~~~~csharp
    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "name"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "name", "role", "email");
}
~~~~

with:

~~~~csharp
    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "name"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "name", "role", "email");

    /// <summary>One contact: the name and role, then phone, email and directory link.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (ObjectValue.Str(value, "name") is not { Length: > 0 } name)
        {
            return [];
        }

        List<ExportInline> who = [new TextRun(name, TextStyle.Bold)];
        if (ObjectValue.Str(value, "role") is { Length: > 0 } role)
        {
            who.Add(new TextRun($" · {role}", TextStyle.Muted));
        }

        var reach = new List<ExportInline>();
        foreach (var part in new[] { Phone(value), Reach(value) }.Where(p => p is not null))
        {
            if (reach.Count > 0)
            {
                reach.Add(new TextRun(" · "));
            }

            reach.Add(part!);
        }

        return ExportValues.Row(definition.Label, ExportValues.Lines([who, reach]));
    }

    /// <summary>A list of contacts as the sample's table: name (internal or external), role, phone, and email or portal.</summary>
    public static TableBlock Table(IEnumerable<JsonNode?> contacts) => new(
        [new ExportColumn("Name"), new ExportColumn("Role"), new ExportColumn("Phone", ColumnWidth.Phone), new ExportColumn("Email or portal")],
        contacts
            .Where(c => ObjectValue.Str(c, "name") is { Length: > 0 })
            .Select(c => (ExportRow)new ExportDataRow(
            [
                [new TextRun(ObjectValue.Str(c, "name")!, TextStyle.Bold), LineBreak.Instance, new TextRun(IsInternal(c) ? "Internal" : "External", TextStyle.Muted)],
                ExportValues.Text(ObjectValue.Str(c, "role")),
                Phone(c) is { } phone ? [phone] : [],
                Reach(c) is { } reach ? [reach] : [],
            ]))
            .ToList());

    private static bool IsInternal(JsonNode? contact) => contact is JsonObject o && o["isInternal"] is JsonValue flag && JsonRead.IsBoolean(flag) && flag.GetValue<bool>();

    private static TextRun? Phone(JsonNode? contact) => ObjectValue.Str(contact, "phone") is { Length: > 0 } phone ? new TextRun(phone, TextStyle.Mono) : null;

    /// <summary>The email as a mailto link, or else the directory or portal address as a link named by its host.</summary>
    private static ExportInline? Reach(JsonNode? contact)
    {
        if (ObjectValue.Str(contact, "email") is { Length: > 0 } email)
        {
            return ExportValues.Link($"mailto:{email}", email);
        }

        if (ObjectValue.Str(contact, "directoryUrl") is { Length: > 0 } url)
        {
            var text = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.AbsolutePath == "/" && uri.Query.Length == 0 ? uri.Host : url;
            return ExportValues.Link(url, text);
        }

        return null;
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/ExternalReferenceFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/ExternalReferenceFieldType.cs`, replace:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.ExternalId, id);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.ExternalId, id);
        }
    }

    /// <summary>The ID, its name under it, and its address.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (ObjectValue.Str(value, "externalId") is not { Length: > 0 } id)
        {
            return [];
        }

        List<ExportInline> inlines = [new TextRun(id, TextStyle.Mono)];
        if (ObjectValue.Str(value, "name") is { Length: > 0 } name)
        {
            inlines.AddRange([LineBreak.Instance, new TextRun(name, TextStyle.Muted)]);
        }

        if (ObjectValue.Str(value, "url") is { Length: > 0 } url)
        {
            inlines.AddRange([LineBreak.Instance, ExportValues.Link(url, url, TextStyle.Mono)]);
        }

        return ExportValues.Row(definition.Label, inlines);
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs`, replace:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.LinkType, linkType);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.LinkType, linkType);
        }
    }

    /// <summary>The linked record's name and the link's type ("Riverton ERP · Depends on").</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonObject link || JsonRead.Guid(link["recordId"]) is not { } recordId)
        {
            return [];
        }

        List<ExportInline> inlines = context.RecordNames.TryGetValue(recordId, out var name)
            ? [new TextRun(name, TextStyle.Bold)]
            : [new TextRun("A record that no longer exists", TextStyle.Muted)];
        if (JsonRead.String(link["linkType"]) is { Length: > 0 } code)
        {
            inlines.Add(new TextRun($" · {context.LinkTypeLabels.GetValueOrDefault(code) ?? code}", TextStyle.Muted));
        }

        return ExportValues.Row(definition.Label, inlines);
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/AttachmentFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/AttachmentFieldType.cs`, replace:

~~~~csharp

    public override bool HasValue(JsonNode? value, FieldDefinition definition) =>
        value is JsonObject attachment && attachment["attachmentIds"] is JsonArray { Count: > 0 };
}
~~~~

with:

~~~~csharp

    public override bool HasValue(JsonNode? value, FieldDefinition definition) =>
        value is JsonObject attachment && attachment["attachmentIds"] is JsonArray { Count: > 0 };

    /// <summary>The files' names; the files themselves are in the Attachments section when attachments are included.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonObject attachment || attachment["attachmentIds"] is not JsonArray ids)
        {
            return [];
        }

        var names = ids
            .Select(JsonRead.Guid)
            .OfType<Guid>()
            .Select(id => context.Attachments.TryGetValue(id, out var file)
                ? (IReadOnlyList<ExportInline>)[new TextRun(file.FileName, TextStyle.Mono)]
                : [new TextRun("A file that is no longer attached", TextStyle.Muted)]);
        return ExportValues.Row(definition.Label, ExportValues.Lines(names));
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/SecretFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/SecretFieldType.cs`, replace:

~~~~csharp
            yield return new WatchedDate(definition.Key, ObjectValue.IdOf(value), WatchKind.Secret, ObjectValue.Str(value, "name") ?? definition.Label, date);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return new WatchedDate(definition.Key, ObjectValue.IdOf(value), WatchKind.Secret, ObjectValue.Str(value, "name") ?? definition.Label, date);
        }
    }

    /// <summary>
    /// A card of the secret's metadata, only when sensitive fields are included. The value is never read: the
    /// <c>Value</c> row says whether one is stored (<c>hasStoredValue</c> in the record's read values).
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (!context.IncludeSensitive || ObjectValue.Str(value, "name") is not { Length: > 0 } name)
        {
            return [];
        }

        var rows = new List<KeyValueRow>();
        AddRow(rows, "Used by", ObjectValue.Str(value, "usedBy"), TextStyle.None);
        AddRow(rows, "Location", ObjectValue.Str(value, "location"), TextStyle.Mono);
        AddRow(rows, "Owner", ObjectValue.Str(value, "owner"), TextStyle.None);
        var expires = ExpiryRow(ObjectValue.Str(value, "expiresOn"), context.Today, rows);
        var stored = value is JsonObject secret && secret[Records.SecretSlots.HasStoredValueProperty] is JsonValue flag && JsonRead.IsBoolean(flag) && flag.GetValue<bool>();
        rows.Add(new KeyValueRow("Value", [new ValueSlotBlock(stored)]));
        return [new CardBlock(CardKind.Secret, name, rows) { Tag = expires is { } day ? ExpiryTag.For(day, context.Today) : null }];
    }

    internal static void AddRow(List<KeyValueRow> rows, string label, string? text, TextStyle style)
    {
        if (ExportValues.Text(text, style) is { Count: > 0 } inlines)
        {
            rows.Add(new KeyValueRow(label, [new ParagraphBlock(inlines)]));
        }
    }

    /// <summary>Adds "Expires: Oct 15, 2026", with "12 days after this export" when that is within 30 days or past, and returns the date.</summary>
    internal static DateOnly? ExpiryRow(string? expiresOn, DateOnly today, List<KeyValueRow> rows)
    {
        if (!Validators.TryParseDate(expiresOn, out var date))
        {
            return null;
        }

        var days = date.DayNumber - today.DayNumber;
        var note = days switch
        {
            0 => "the day of this export",
            > 30 => null,
            > 0 => $"{ExportText.Days(days)} after this export",
            _ => $"{ExportText.Days(-days)} before this export",
        };
        rows.Add(new KeyValueRow("Expires", [new ParagraphBlock([new TextRun(ExportText.Day(date))])], note));
        return date;
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/CertificateFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/CertificateFieldType.cs`, replace:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.Host, host);
        }
    }
}
~~~~

with:

~~~~csharp
            yield return IndexTerm.Of(IndexTermKind.Host, host);
        }
    }

    /// <summary>A card of the certificate, only when sensitive fields are included.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (!context.IncludeSensitive || ObjectValue.Str(value, "subject") is not { Length: > 0 } subject)
        {
            return [];
        }

        var rows = new List<KeyValueRow>();
        SecretFieldType.AddRow(rows, "Issuer", ObjectValue.Str(value, "issuer"), TextStyle.None);
        SecretFieldType.AddRow(rows, "Thumbprint", ObjectValue.Str(value, "thumbprint"), TextStyle.Mono);
        SecretFieldType.AddRow(rows, "Installed on", ObjectValue.Str(value, "installedOn"), TextStyle.Mono);
        var expires = SecretFieldType.ExpiryRow(ObjectValue.Str(value, "expiresOn"), context.Today, rows);
        SecretFieldType.AddRow(rows, "Renewal", ObjectValue.Str(value, "renewalNotes"), TextStyle.None);
        return [new CardBlock(CardKind.Certificate, subject, rows) { Tag = expires is { } day ? ExpiryTag.For(day, context.Today) : null }];
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/ServerFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/ServerFieldType.cs`, replace:

~~~~csharp
        result[part] = list;
        return true;
    }
}
~~~~

with:

~~~~csharp
        result[part] = list;
        return true;
    }

    /// <summary>One server: its host, then its other parts on a line.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (ObjectValue.Str(value, "host") is not { Length: > 0 } host)
        {
            return [];
        }

        var details = new[] { "environment", "role", "platform" }
            .Select(part => ObjectValue.Str(value, part))
            .Concat(ListPart(value, "ips"))
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToList();
        List<ExportInline> inlines = [new TextRun(host, TextStyle.Mono)];
        if (details.Count > 0)
        {
            inlines.Add(new TextRun($" · {string.Join(" · ", details)}", TextStyle.Muted));
        }

        return ExportValues.Row(definition.Label, inlines);
    }

    private static readonly Dictionary<string, ExportColumn> ExportColumns = new(StringComparer.Ordinal)
    {
        ["host"] = new("Host"),
        ["aliases"] = new("DNS aliases"),
        ["platform"] = new("Platform"),
        ["ips"] = new("IP", ColumnWidth.Ip),
        ["role"] = new("Role"),
        ["url"] = new("URL"),
        ["notes"] = new("Notes"),
    };

    /// <summary>
    /// A list of servers as the sample's table: the template's columns (<see cref="ColumnsOf"/>) that any server fills,
    /// with a row per environment heading its servers ("Production · 3 servers"), environments in the order they first
    /// appear. An empty URL reads "None".
    /// </summary>
    public static TableBlock Table(IReadOnlyList<JsonNode?> servers, FieldDefinition itemDefinition)
    {
        var present = servers.Where(s => ObjectValue.Str(s, "host") is { Length: > 0 }).ToList();
        var columns = ColumnsOf(itemDefinition)
            .Where(c => c != "environment" && (c is "host" or "url" || present.Any(s => Cell(s, c).Count > 0)))
            .ToList();
        var rows = new List<ExportRow>();
        foreach (var group in present.GroupBy(s => ObjectValue.Str(s, "environment") ?? string.Empty))
        {
            var count = group.Count();
            rows.Add(new ExportGroupRow(group.Key.Length > 0 ? group.Key : "No environment", ExportText.Count(count, "server", "servers")));
            rows.AddRange(group.Select(server => new ExportDataRow(columns.Select(c => Shown(server, c)).ToList())));
        }

        if (!present.Any(s => Cell(s, "url").Count > 0))
        {
            var url = columns.IndexOf("url");
            columns.Remove("url");
            rows = rows.Select(r => r is ExportDataRow data && url >= 0 ? new ExportDataRow(data.Cells.Where((_, i) => i != url).ToList()) : r).ToList();
        }

        return new TableBlock(columns.Select(c => ExportColumns[c]).ToList(), rows);
    }

    private static IReadOnlyList<ExportInline> Shown(JsonNode? server, string column) =>
        Cell(server, column) is { Count: 0 } && column == "url" ? [new TextRun("None", TextStyle.Muted)] : Cell(server, column);

    private static IReadOnlyList<ExportInline> Cell(JsonNode? server, string column) => column switch
    {
        "host" => ExportValues.Text(ObjectValue.Str(server, "host"), TextStyle.Mono),
        "aliases" or "ips" => ExportValues.Lines(ListPart(server, column).Select(text => ExportValues.Text(text, TextStyle.Mono))),
        "platform" => ObjectValue.Str(server, "platform") is { Length: > 0 } platform ? [new TextRun(char.ToUpperInvariant(platform[0]) + platform[1..])] : [],
        "url" => ObjectValue.Str(server, "url") is { Length: > 0 } url
            ? [ExportValues.Link(url, Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.AbsolutePath == "/" && uri.Query.Length == 0 ? uri.Host : url)]
            : [],
        _ => ExportValues.Text(ObjectValue.Str(server, column)),
    };
}
~~~~

In `src/Vitals.Core/Fields/Types/ListFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/ListFieldType.cs`, replace:

~~~~csharp
        value is JsonArray array && Item(definition) is { } item
            ? array.SelectMany(element => select(item.Type, element, item.Definition))
            : [];
}
~~~~

with:

~~~~csharp
        value is JsonArray array && Item(definition) is { } item
            ? array.SelectMany(element => select(item.Type, element, item.Definition))
            : [];

    /// <summary>
    /// Servers and contacts as tables, certificates and secrets as cards (when sensitive fields are included), and any
    /// other items as one label with a line per item. Items of a type this build does not know are shown as their JSON.
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonArray array || array.Count == 0)
        {
            return [];
        }

        if (Item(definition) is not { } item)
        {
            return ExportValues.Row(definition.Label, ExportValues.Text(value.ToJsonString(), TextStyle.Mono));
        }

        return item.Type switch
        {
            ServerFieldType => [ServerFieldType.Table([.. array], item.Definition)],
            ContactFieldType => [ContactFieldType.Table(array)],
            SecretFieldType or CertificateFieldType => [.. array.SelectMany(element => item.Type.Export(element, item.Definition, context))],
            _ => ExportValues.Row(definition.Label, ExportValues.Lines(array.Select(element => ExportValues.InlinesOf(item.Type.Export(element, item.Definition, context))))),
        };
    }
}
~~~~

In `src/Vitals.Core/Fields/Types/TableFieldType.cs`, replace:

~~~~csharp
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;
~~~~

with:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;
~~~~

In `src/Vitals.Core/Fields/Types/TableFieldType.cs`, replace:

~~~~csharp
            }
        }
    }
}
~~~~

with:

~~~~csharp
            }
        }
    }

    /// <summary>
    /// The field's label with its rows as a table under it, the column labels as headers; a column of a type this build
    /// doesn't know shows its JSON.
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonArray array || Columns(definition) is not { } columns)
        {
            return [];
        }

        var rows = array
            .OfType<JsonObject>()
            .Select(row => (ExportRow)new ExportDataRow(columns
                .Select(column => column.Type is { } type
                    ? ExportValues.InlinesOf(type.Export(row[column.Column.Key], column.Definition, context))
                    : row[column.Column.Key] is { } raw ? ExportValues.Text(raw.ToJsonString(), TextStyle.Mono) : [])
                .ToList()))
            .ToList();
        return rows.Count == 0 ? [] : [new KeyValueBlock([new KeyValueRow(definition.Label, [new TableBlock(columns.Select(c => new ExportColumn(c.Column.Label)).ToList(), rows)])])];
    }
}
~~~~

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Core.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   501, Skipped:     0, Total:   501
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add src/Vitals.Core/Fields/IFieldType.cs src/Vitals.Core/Fields/FieldTypeBase.cs src/Vitals.Core/Export/SensitiveFields.cs
git add src/Vitals.Core/Fields/Types/NumberFieldType.cs src/Vitals.Core/Fields/Types/DateFieldType.cs src/Vitals.Core/Fields/Types/CheckboxFieldType.cs src/Vitals.Core/Fields/Types/HostNameFieldType.cs src/Vitals.Core/Fields/Types/IpAddressFieldType.cs src/Vitals.Core/Fields/Types/UrlFieldType.cs src/Vitals.Core/Fields/Types/RichTextFieldType.cs src/Vitals.Core/Fields/Types/ContactFieldType.cs src/Vitals.Core/Fields/Types/ExternalReferenceFieldType.cs src/Vitals.Core/Fields/Types/RecordLinkFieldType.cs src/Vitals.Core/Fields/Types/AttachmentFieldType.cs src/Vitals.Core/Fields/Types/SecretFieldType.cs src/Vitals.Core/Fields/Types/CertificateFieldType.cs src/Vitals.Core/Fields/Types/ServerFieldType.cs src/Vitals.Core/Fields/Types/ListFieldType.cs src/Vitals.Core/Fields/Types/TableFieldType.cs
git add tests/Vitals.Core.Tests/Export/FieldExportTests.cs
git commit -m "feat(core): each field type exports its values as blocks

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 3: ExportBuilder and the Export audit event

Decisions 4, 5, 6 and 11. The export of a system or component, built from the stored record through the record,
knowledge, link and attachment services: the document every format but JSON renders, and the stored data JSON
writes. A new audit action, `Export`, records each export once its file is made. The audit filters and the OpenAPI
document list the new action, so two API tests and the client's types change with it.

**Files:**
- Create: `src/Vitals.Core/Export/ExportData.cs`, `src/Vitals.Core/Export/ExportFormats.cs`, `src/Vitals.Data/Export/ExportBuilder.cs`
- Modify: `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `client/src/app/api/schema.d.ts` (regenerated)
- Test: `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`, `tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs`, `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`:

~~~~csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core;
using Vitals.Core.Export;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Export;

/// <summary>
/// The export document and data built from the sample data (sub-project 3 spec 6): the options, empty fields and sections
/// left out, section order, archived records, image caps, and that no secret value is ever read.
/// </summary>
public sealed class ExportBuilderTests : IAsyncLifetime
{
    private readonly SeedingHost _host = new();

    public async Task InitializeAsync()
    {
        await _host.RunAsync<ReferenceDataSeeder, ReferenceDataResult>(seeder => seeder.SeedAsync());
        await _host.RunAsync<SampleDataSeeder, bool>(seeder => seeder.SeedAsync());
    }

    public Task DisposeAsync()
    {
        _host.Dispose();
        return Task.CompletedTask;
    }

    private Task<Guid> IdAsync(string name) => _host.ReadAsync(db => db.Records.Where(r => r.Name == name).Select(r => r.Id).SingleAsync());

    private async Task<ExportBundle> BuildAsync(string name, ExportOptions options)
    {
        var id = await IdAsync(name);
        var result = await _host.RunAsync<ExportBuilder, OperationResult<ExportBundle>>(builder => builder.BuildAsync(id, options));
        Assert.True(result.IsOk, result.Message);
        return result.Value!;
    }

    /// <summary>Everything a renderer or the JSON exporter could write, as one text.</summary>
    private static string Everything(ExportBundle bundle) =>
        JsonSerializer.Serialize<object>(bundle.Document, VitalsJson.Options) + JsonSerializer.Serialize<object>(bundle.Data, VitalsJson.Options) + string.Join(" ", Texts(bundle.Document));

    private static IEnumerable<string> Texts(ExportDocument document) =>
        document.Sections.SelectMany(s => Flatten(s.Blocks)).Concat(document.Title.Pinned.SelectMany(r => Flatten(r.Value)));

    private static IEnumerable<string> Flatten(IEnumerable<ExportBlock> blocks) => blocks.SelectMany(b => b switch
    {
        ParagraphBlock p => [ExportValues.PlainText(p.Inlines)],
        KeyValueBlock kv => kv.Rows.SelectMany(r => Flatten(r.Value).Prepend(r.Label).Append(r.Note ?? string.Empty)),
        CardBlock c => c.Rows.SelectMany(r => Flatten(r.Value)).Prepend(c.Title),
        ValueSlotBlock v => [v.Text],
        TableBlock t => t.Rows.OfType<ExportDataRow>().SelectMany(r => r.Cells.Select(ExportValues.PlainText)),
        ComponentBlock c => c.Parts.SelectMany(p => Flatten(p.Blocks)).Prepend(c.Name),
        KnowledgeEntryBlock k => k.Body.SelectMany(r => Flatten(r.Value)).Prepend(k.Title),
        ListBlock l => l.Items.SelectMany(Flatten),
        _ => [],
    });

    [Fact]
    public async Task Harbor_HR_reads_in_template_order_then_components_knowledge_links_and_attachments()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html));

        Assert.Equal(
            ["Overview", "Environments", "Support contacts", "Vendor", "License and contract", "Certificates and secrets", "Operations", "Components", "Common problems and solutions", "Links", "Attachments"],
            bundle.Document.Sections.Select(s => s.Title));
        Assert.True(bundle.Document.Sections.Single(s => s.Title == "Certificates and secrets").IsLeftOut);
        Assert.True(bundle.Document.SensitiveLeftOut);
        Assert.True(bundle.Document.Sections.Single(s => s.Title == "Operations").RecordOnly);
        Assert.Equal("5 servers", bundle.Document.Sections.Single(s => s.Title == "Environments").EndNote);
        Assert.Equal("6 entries, newest first", bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Knowledge).EndNote);
        Assert.Equal("1 image in this file", bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments).EndNote);

        var overview = bundle.Document.Sections[0];
        Assert.All(overview.Blocks, b => Assert.IsType<ParagraphBlock>(b));
        Assert.Equal(["Nightly roster sync", "Payroll export feed", "SAML sign-in connector"], bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Components).Blocks.Cast<ComponentBlock>().Select(c => c.Name));
        Assert.Equal(["KB-0031", "KB-0027", "KB-0024", "KB-0019", "KB-0012", "KB-0008"], bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Knowledge).Blocks.Cast<KnowledgeEntryBlock>().Select(k => k.Number));
        var links = Assert.IsType<TableBlock>(Assert.Single(bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Links).Blocks));
        Assert.Equal(4, links.Rows.Count);
        var image = Assert.IsType<ImageBlock>(Assert.Single(bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments).Blocks));
        Assert.Equal(("harbor-architecture.png", 2039), (image.Attachment.FileName, image.Attachment.Content!.Length));
    }

    [Fact]
    public async Task The_title_block_holds_the_plates_facts_and_the_pinned_fields()
    {
        var title = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Title;

        Assert.Equal(("Harbor HR", "A", 90, "Vended", "Dana Whitfield", "Vended System", 1), (title.Name, title.ClassCode, title.ReviewCycleDays, title.TypeLabel, title.OwnerName, title.TemplateName, title.TemplateVersion));
        Assert.Equal(["HRIS", "Harbor", "the HR system"], title.Aliases);
        Assert.Equal("ServiceNow CI", Assert.Single(title.Pinned).Label);
        Assert.Equal(new DateOnly(2026, 11, 21), title.NextReviewDue);
    }

    [Fact]
    public async Task With_sensitive_fields_secrets_and_certificates_come_as_metadata_and_say_whether_a_value_is_stored()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html, IncludeSensitive: true));

        var section = bundle.Document.Sections.Single(s => s.Title == "Certificates and secrets");
        Assert.False(section.IsLeftOut);
        Assert.Equal("Metadata only", section.EndNote);
        Assert.Equal(["harbor.riverton.example", "Northwind API client secret"], section.Blocks.Cast<CardBlock>().Select(c => c.Title));
        Assert.False(bundle.Document.SensitiveLeftOut);
        var feed = bundle.Document.Sections.Single(s => s.Anchor == ExportAnchors.Components).Blocks.Cast<ComponentBlock>().Single(c => c.Name == SampleData.PayrollExportFeed);
        var sftp = feed.Parts.Single(p => p.Title == "Certificates and secrets").Blocks.OfType<CardBlock>().Single();
        Assert.Equal("Value stored in VITALS", Assert.IsType<ValueSlotBlock>(sftp.Rows.Single(r => r.Label == "Value").Value[0]).Text);
        Assert.True(bundle.Facts.ContainsSensitive);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_secret_value_reaches_an_export(bool includeSensitive)
    {
        foreach (var format in Enum.GetValues<ExportFormat>())
        {
            var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(format, IncludeSensitive: includeSensitive));

            Assert.DoesNotContain(SampleData.SftpSecretValue, Everything(bundle), StringComparison.Ordinal);
        }

        // The value is still stored: it is the exporter that never reads it.
        var feed = await IdAsync(SampleData.PayrollExportFeed);
        var revealed = await _host.RunAsync<SecretValueService, OperationResult<RevealedSecret>>(s => s.RevealAsync(feed, "secrets", SampleData.SftpSecretId));
        Assert.Equal(SampleData.SftpSecretValue, revealed.Value!.Value);
    }

    [Fact]
    public void The_builder_cannot_read_secret_values()
    {
        var dependencies = typeof(ExportBuilder).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();

        Assert.DoesNotContain(typeof(SecretValueService), dependencies);
        Assert.DoesNotContain(typeof(SecretProtector), dependencies);
        Assert.DoesNotContain(typeof(SecretKeyRing), dependencies);
    }

    [Fact]
    public async Task Without_sensitive_fields_the_json_values_have_no_secrets_or_certificates()
    {
        var data = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json))).Data;

        Assert.False(data.Record.Values.ContainsKey("secrets"));
        Assert.False(data.Record.Values.ContainsKey("certificates"));
        Assert.True(data.Record.Values.ContainsKey("vendorName"));
        Assert.All(data.Components, c => Assert.False(c.Values.ContainsKey("secrets")));

        var withSensitive = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeSensitive: true))).Data;
        var sftp = withSensitive.Components.Single(c => c.Name == SampleData.PayrollExportFeed).Values["secrets"]![0]!;
        Assert.True(sftp["hasStoredValue"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Options_leave_out_components_knowledge_entries_and_attachments()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeComponents: false, IncludeKnowledge: false, IncludeAttachments: false));

        Assert.DoesNotContain(bundle.Document.Sections, s => s.Anchor is ExportAnchors.Components or ExportAnchors.Knowledge or ExportAnchors.Attachments);
        Assert.Contains(bundle.Document.Sections, s => s.Anchor == ExportAnchors.Links);
        Assert.Empty(bundle.Data.Components);
        Assert.Empty(bundle.Data.KnowledgeEntries);
        Assert.Empty(bundle.Data.Attachments);
        Assert.Equal(4, bundle.Data.Links.Count);
    }

    [Fact]
    public async Task Json_attachments_are_metadata_with_their_sha256_and_never_content()
    {
        var file = Assert.Single((await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json))).Data.Attachments);

        Assert.Equal(("harbor-architecture.png", 2039L, 64), (file.FileName, file.SizeBytes, file.Sha256.Length));
        Assert.Null(file.Content);
    }

    [Fact]
    public async Task Empty_fields_and_sections_are_left_out()
    {
        var bundle = await BuildAsync(SampleData.RivertonErp, new ExportOptions(ExportFormat.Html));

        Assert.Equal(["Links"], bundle.Document.Sections.Select(s => s.Title));
        Assert.Empty(bundle.Document.Title.Pinned);
    }

    [Fact]
    public async Task An_archived_record_can_be_exported_and_says_so()
    {
        var bundle = await BuildAsync(SampleData.PeopleTrack, new ExportOptions(ExportFormat.Markdown));

        Assert.True(bundle.Document.Title.IsArchived);
        Assert.True(bundle.Data.Record.IsArchived);
    }

    [Fact]
    public async Task A_component_carries_its_systems_name_and_class_and_never_components()
    {
        var bundle = await BuildAsync(SampleData.PayrollDatabase, new ExportOptions(ExportFormat.Html, IncludeComponents: true));

        Assert.Equal((false, "SQLCLUS01", "A", "Component record"), (bundle.Document.Title.IsSystem, bundle.Document.Title.SystemName, bundle.Document.Title.ClassCode, bundle.Document.Title.KindText));
        Assert.Equal(["Database name", "Data owner"], bundle.Document.Title.Pinned.Select(p => p.Label));
        Assert.Equal(["Database", "Restore procedure", "Common problems and solutions", "Links"], bundle.Document.Sections.Where(s => !s.IsLeftOut).Select(s => s.Title));
        Assert.DoesNotContain(bundle.Document.Sections, s => s.Anchor == ExportAnchors.Components);
    }

    [Fact]
    public async Task Links_say_what_the_other_record_is()
    {
        var links = (TableBlock)(await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Links).Blocks[0];

        var described = links.Rows.Cast<ExportDataRow>().Select(r => (ExportValues.PlainText(r.Cells[0]), ExportValues.PlainText(r.Cells[1]))).ToList();
        Assert.Contains(("Depends on", "Riverton ERP System · Vended · class C"), described);
        Assert.Contains(("Depends on", "Payroll database Database on SQLCLUS01"), described);
        Assert.Contains(("Replaces", "PeopleTrack System · archived"), described);
    }

    [Fact]
    public async Task An_image_over_the_per_image_cap_is_listed_instead_of_carried()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        var large = new byte[ExportImages.MaxImageBytes + 1];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(large, 0);
        var uploaded = await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(harbor, "large-diagram.png", new MemoryStream(large)));
        Assert.True(uploaded.IsOk, uploaded.Message);

        var section = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        Assert.Equal("1 image in this file · 1 file in VITALS", section.EndNote);
        var listed = Assert.Single(Assert.IsType<FileListBlock>(section.Blocks[^1]).Files);
        Assert.Equal(("large-diagram.png", true), (listed.FileName, listed.OverCap));
        Assert.Null(listed.Content);
    }

    [Fact]
    public async Task A_file_that_is_not_the_size_its_row_says_is_not_carried()
    {
        File.WriteAllBytes(Assert.Single(Directory.GetFiles(_host.AttachmentsPath)), [0x89, 0x50, 0x4E, 0x47]);

        var section = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        var listed = Assert.Single(Assert.IsType<FileListBlock>(Assert.Single(section.Blocks)).Files);
        Assert.Equal(("harbor-architecture.png", false, null), (listed.FileName, listed.OverCap, listed.Content));
        Assert.Equal("1 file in VITALS", section.EndNote);
    }

    [Fact]
    public async Task Markdown_carries_every_file_and_html_only_images()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(harbor, "notes.txt", new MemoryStream("Call the vendor first."u8.ToArray())));

        var markdown = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);
        var html = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        Assert.Equal("2 files in attachments/", markdown.EndNote);
        Assert.Equal("1 image in this file · 1 file in VITALS", html.EndNote);
        Assert.NotNull(Assert.Single(Assert.IsType<FileListBlock>(markdown.Blocks[^1]).Files).Content);
        Assert.Null(Assert.Single(Assert.IsType<FileListBlock>(html.Blocks[^1]).Files).Content);
    }

    [Fact]
    public async Task A_knowledge_entry_on_a_component_shows_that_components_own_image()
    {
        var feed = await IdAsync(SampleData.PayrollExportFeed);
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };
        var image = (await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(feed, "sftp-rule.png", new MemoryStream(png)))).Value!;
        var entry = await _host.RunAsync<KnowledgeEntryService, OperationResult<KnowledgeEntryDetails>>(k =>
            k.CreateAsync(feed, new KnowledgeEntryInput { Title = "The firewall rule", Solution = $"<p><img src=\"attachment:{image.Id}\" alt=\"The rule\"></p>" }));
        Assert.True(entry.IsOk, entry.Message);

        var knowledge = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Knowledge);

        var block = knowledge.Blocks.Cast<KnowledgeEntryBlock>().Single(k => k.Title == "The firewall rule");
        var shown = Assert.IsType<ImageBlock>(Assert.Single(block.Body.Single(r => r.Label == "Solution").Value));
        Assert.Equal(("sftp-rule.png", 11), (shown.Attachment.FileName, shown.Attachment.Content!.Length));
    }

    [Fact]
    public async Task An_unknown_record_is_not_found()
    {
        var result = await _host.RunAsync<ExportBuilder, OperationResult<ExportBundle>>(b => b.BuildAsync(Guid.CreateVersion7(), new ExportOptions(ExportFormat.Html)));

        Assert.Equal(OperationStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task The_export_audit_event_records_the_format_options_and_file_name()
    {
        var bundle = await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown, IncludeKnowledge: false, IncludeSensitive: true));

        await _host.RunAsync<ExportBuilder, bool>(async b =>
        {
            await b.AuditAsync(bundle, "Harbor-HR-2026-10-03.zip");
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.Export));
        Assert.Equal((AuditEntityTypes.System, bundle.Data.Record.Id), (audit.EntityType, audit.RecordId!.Value));
        Assert.Equal(
            """{"format":"md","fileName":"Harbor-HR-2026-10-03.zip","includeComponents":true,"includeKnowledge":false,"includeAttachments":true,"includeSensitive":true}""",
            audit.Changes);
    }
}
~~~~

In `tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs`, replace:

~~~~csharp
        var result = await new AuditService(db).SearchAsync(new AuditQuery(Page: 0, PageSize: 201, EntityType: "Widget", Action: "Peek", From: TestData.Now, To: TestData.Now));

        Assert.Equal(["page", "pageSize", "entityType", "action", "to"], result.Errors.Select(e => e.Path));
        Assert.Contains(new FieldError("action", "Use one of: create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset."), result.Errors);
    }
}
~~~~

with:

~~~~csharp
        var result = await new AuditService(db).SearchAsync(new AuditQuery(Page: 0, PageSize: 201, EntityType: "Widget", Action: "Peek", From: TestData.Now, To: TestData.Now));

        Assert.Equal(["page", "pageSize", "entityType", "action", "to"], result.Errors.Select(e => e.Path));
        Assert.Contains(new FieldError("action", "Use one of: create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export."), result.Errors);
    }
}
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    public void The_audit_filters_list_the_values_they_accept()
    {
        Assert.Equal(
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole" },
~~~~

with:

~~~~csharp
    public void The_audit_filters_list_the_values_they_accept()
    {
        Assert.Equal(
            new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export" },
            QueryParameter("action")["schema"]!["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
        Assert.Equal(
            new[] { "System", "Component", "Template", "TemplateVersion", "KnowledgeEntry", "Review", "Link", "Attachment", "SecretValue", "LookupValue", "Setting", "User", "UserRole" },
~~~~

In `tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs`, replace:

~~~~csharp
    [InlineData("WatchKind", new[] { "certificate", "secret", "date" })]
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    [InlineData("AuditAction", new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
    {
        Assert.Equal(values, Schema(schema)["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

with:

~~~~csharp
    [InlineData("WatchKind", new[] { "certificate", "secret", "date" })]
    [InlineData("TemplateAppliesTo", new[] { "system", "component" })]
    [InlineData("LinkDirection", new[] { "outgoing", "incoming" })]
    [InlineData("AuditAction", new[] { "create", "update", "delete", "reveal", "review", "upgradeTemplate", "archive", "restore", "passwordReset", "export" })]
    public void Enums_are_camel_case_strings(string schema, string[] values)
    {
        Assert.Equal(values, Schema(schema)["enum"]!.AsArray().Select(v => v!.GetValue<string>()));
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Export' does not exist in the namespace 'Vitals.Data' (are you missing an assembly reference?)
error CS0246: The type or namespace name 'ExportBundle' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The stored data and the formats**

Create `src/Vitals.Core/Export/ExportData.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Export;

/// <summary>
/// A system or component as stored, for the JSON export (sub-project 3 spec 3a): its columns and its document, with each
/// secret's <c>hasStoredValue</c> and never a value. Without sensitive fields, secrets and certificates are taken out.
/// </summary>
public sealed record ExportedRecord
{
    public required Guid Id { get; init; }

    /// <summary>"system" or "component".</summary>
    public required string Kind { get; init; }

    public Guid? SystemId { get; init; }

    public Guid? ParentComponentId { get; init; }

    public int SortOrder { get; init; }

    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public required IReadOnlyList<string> Aliases { get; init; }

    public string? TypeCode { get; init; }

    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    public required Guid TemplateId { get; init; }

    public required string TemplateName { get; init; }

    public required int TemplateVersion { get; init; }

    public required JsonObject Values { get; init; }

    public required IReadOnlyList<SectionDefinition> ExtraSections { get; init; }

    public required IReadOnlyList<FieldDefinition> ExtraFields { get; init; }

    public DateTime? LastReviewedAt { get; init; }

    public string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public required bool IsArchived { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required string UpdatedBy { get; init; }
}

/// <summary>A knowledge entry as stored; symptoms, cause and solution are the sanitized rich text.</summary>
public sealed record ExportedKnowledgeEntry(
    Guid Id,
    long Number,
    string DisplayNumber,
    Guid RecordId,
    string Title,
    string? Symptoms,
    string? Cause,
    string Solution,
    IReadOnlyList<string> Tags,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy);

/// <summary>A link as stored: from one record to another, with its type's code and its note.</summary>
public sealed record ExportedLink(Guid Id, Guid FromRecordId, Guid ToRecordId, string LinkTypeCode, string? Note);

/// <summary>What the JSON export writes, besides its envelope.</summary>
public sealed record ExportData(
    ExportedRecord Record,
    IReadOnlyList<ExportedRecord> Components,
    IReadOnlyList<ExportedKnowledgeEntry> KnowledgeEntries,
    IReadOnlyList<ExportedLink> Links,
    IReadOnlyList<ExportAttachment> Attachments);

/// <summary>One export, ready for a renderer: the document every format but JSON renders, and the stored data JSON writes.</summary>
public sealed record ExportBundle(ExportDocument Document, ExportData Data)
{
    public ExportFacts Facts => Document.Facts;
}
~~~~

Create `src/Vitals.Core/Export/ExportFormats.cs`:

~~~~csharp
namespace Vitals.Core.Export;

/// <summary>The names, file extensions and content types of the export formats.</summary>
public static class ExportFormats
{
    /// <summary>The names a client sends, in the order the dialog offers them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["html", "md", "json"];

    public static string Name(ExportFormat format) => format switch
    {
        ExportFormat.Html => "html",
        ExportFormat.Markdown => "md",
        ExportFormat.Json => "json",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>A format by its name, ignoring case and surrounding spaces; null when there is no such format.</summary>
    public static ExportFormat? Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "html" => ExportFormat.Html,
        "md" => ExportFormat.Markdown,
        "json" => ExportFormat.Json,
        _ => null,
    };

    /// <summary>"HTML", "Markdown", "JSON".</summary>
    public static string Label(ExportFormat format) => format switch
    {
        ExportFormat.Html => "HTML",
        ExportFormat.Markdown => "Markdown",
        ExportFormat.Json => "JSON",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
~~~~

- [ ] **Step 4: The Export audit action**

In `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`, replace:

~~~~csharp
    Archive,
    Restore,
    PasswordReset,
}

/// <summary>
~~~~

with:

~~~~csharp
    Archive,
    Restore,
    PasswordReset,

    /// <summary>A record was exported (sub-project 3): the format, the options and the file name are in the event.</summary>
    Export,
}

/// <summary>
~~~~

In `src/Vitals.Data/Entities/SecretAndAuditEntities.cs`, replace:

~~~~csharp
    /// A JSON object. For changes: each audited property with its <c>old</c> and <c>new</c> value (only <c>new</c> on
    /// Create, only <c>old</c> on Delete, only the changed properties on Update), <c>{ "redacted": true }</c> for a
    /// property whose value is never recorded (a password, a secret value), and for a record's document the changed
    /// field keys with their old and new values. For Reveal: the secret's field key, item id and name.
    /// </summary>
    public required string Changes { get; set; }
}
~~~~

with:

~~~~csharp
    /// A JSON object. For changes: each audited property with its <c>old</c> and <c>new</c> value (only <c>new</c> on
    /// Create, only <c>old</c> on Delete, only the changed properties on Update), <c>{ "redacted": true }</c> for a
    /// property whose value is never recorded (a password, a secret value), and for a record's document the changed
    /// field keys with their old and new values. For Reveal: the secret's field key, item id and name. For Export: the
    /// format, the file name and the options (components, knowledge entries, attachments, sensitive fields).
    /// </summary>
    public required string Changes { get; set; }
}
~~~~

- [ ] **Step 5: The builder, registered with the other domain services**

Create `src/Vitals.Data/Export/ExportBuilder.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;

namespace Vitals.Data.Export;

/// <summary>
/// Builds one export of a system or component from the stored record (sub-project 3 spec 4): the
/// <see cref="ExportDocument"/> every format but JSON renders, and the <see cref="ExportData"/> JSON writes. It reads the
/// record through <see cref="RecordService"/>, the chosen components, knowledge entries, links and attachments through
/// their services, and attachment files through <see cref="AttachmentService"/> (the attachment store), images capped
/// per image and per export. It never reads a secret's value: a secret only says whether a value is stored, as every
/// record read does. Sensitive fields (secrets and certificates) are left out unless chosen, and the document then says
/// so. <see cref="AuditAsync"/> writes the <c>Export</c> audit event once the file is made.
/// </summary>
public sealed class ExportBuilder(
    VitalsDbContext db,
    RecordService records,
    KnowledgeEntryService knowledge,
    LinkService links,
    AttachmentService attachments,
    FieldTypeRegistry registry,
    ReviewScheduleService reviewSchedule,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<ExportBuilder> logger)
{
    public const string LeftOutTitle = "Certificates and secrets were left out of this export.";

    public async Task<OperationResult<ExportBundle>> BuildAsync(Guid recordId, ExportOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var read = await records.GetAsync(recordId, null, cancellationToken);
        if (!read.IsOk)
        {
            return OperationResult<ExportBundle>.NotFound(read.Message!);
        }

        var record = read.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var isSystem = record.Kind == RecordKind.System;
        var includeComponents = isSystem && options.IncludeComponents;

        var components = new List<RecordDetails>();
        foreach (var node in includeComponents ? InTreeOrder(record.Components) : [])
        {
            if ((await records.GetAsync(node.Id, RecordKind.Component, cancellationToken)) is { IsOk: true } component)
            {
                components.Add(component.Value);
            }
        }

        var lookups = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemType || l.Category == LookupCategories.LinkType)
            .ToListAsync(cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var classCode = isSystem
            ? record.ClassCode
            : await db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => s.Id == record.SystemId).Select(s => s.ClassCode).SingleOrDefaultAsync(cancellationToken);

        var entries = options.IncludeKnowledge
            ? (await knowledge.ListForRecordAsync(record.Id, includeComponents: true, cancellationToken)).Value ?? []
            : [];
        var linkViews = (await links.ListForRecordAsync(record.Id, includeComponents, cancellationToken)).Value ?? [];
        var others = await OthersAsync(linkViews, cancellationToken);

        var exported = new[] { record }.Concat(components).ToList();
        var files = await AttachmentsAsync(exported, options, cancellationToken);
        var names = await RecordNamesAsync(exported, cancellationToken);
        var linkTypes = LinkService.ByCode(lookups.Where(l => l.Category == LookupCategories.LinkType)).ToDictionary(t => t.Key, t => t.Value.Label, StringComparer.OrdinalIgnoreCase);
        ExportContext ContextFor(RecordDetails r) => new()
        {
            Today = today,
            IncludeSensitive = options.IncludeSensitive,
            IncludeAttachments = options.IncludeAttachments,
            Attachments = files.Where(f => f.RecordId == r.Id).ToDictionary(f => f.Id),
            RecordNames = names,
            LinkTypeLabels = linkTypes,
        };

        var leftOut = false;
        var sections = new List<ExportSection>();
        foreach (var section in Sections(record, ContextFor(record), options, pinnedInTitle: true))
        {
            leftOut |= section.LeftOut;
            if (section.Section is { } shown)
            {
                sections.Add(shown);
            }
            else if (section.LeftOut && !sections.Any(s => s.IsLeftOut))
            {
                sections.Add(new ExportSection(ExportAnchors.LeftOut, "Certificates and secrets", []) { IsLeftOut = true });
            }
        }

        if (components.Count > 0)
        {
            var blocks = new List<ExportBlock>();
            foreach (var (component, index) in components.Select((c, i) => (c, i)))
            {
                var parts = new List<ExportPart>();
                foreach (var section in Sections(component, ContextFor(component), options, pinnedInTitle: false))
                {
                    leftOut |= section.LeftOut;
                    if (section.Section is { } shown)
                    {
                        parts.Add(new ExportPart(shown.Title, shown.Blocks));
                    }
                }

                if (LinksTable(linkViews.Where(l => l.RecordId == component.Id), others) is { } componentLinks)
                {
                    parts.Add(new ExportPart("Links", [componentLinks]));
                }

                if (options.IncludeAttachments && AttachmentBlocks(files.Where(f => f.RecordId == component.Id).ToList()) is { Count: > 0 } componentFiles)
                {
                    parts.Add(new ExportPart("Attachments", componentFiles));
                }

                var parent = component.ParentComponentId is { } parentId ? components.FirstOrDefault(c => c.Id == parentId)?.Name ?? record.Name : record.Name;
                blocks.Add(new ComponentBlock(
                    $"c-{index + 1}",
                    component.Name,
                    $"Component of {parent} · {component.TemplateName} template v{component.TemplateVersion}",
                    new[] { component.TemplateName, TypeLabel(lookups, component.TypeCode) }.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    parts)
                {
                    ShortDescription = component.ShortDescription,
                    IsArchived = component.IsArchived,
                });
            }

            sections.Add(new ExportSection(ExportAnchors.Components, "Components", blocks) { EndNote = ExportText.Count(components.Count, "component", "components") });
        }

        if (entries.Count > 0)
        {
            // Each entry's rich text with its own record's files (an entry on a component that isn't exported has none here).
            ExportContext EntryContext(Guid id) => ContextFor(exported.FirstOrDefault(r => r.Id == id) ?? record);
            sections.Add(new ExportSection(
                ExportAnchors.Knowledge,
                "Common problems and solutions",
                entries.Select(e => (ExportBlock)new KnowledgeEntryBlock(
                    e.DisplayNumber,
                    e.Title,
                    e.CreatedAt,
                    e.CreatedBy,
                    e.Tags,
                    new[] { ("Symptoms", e.Symptoms), ("Cause", e.Cause), ("Solution", (string?)e.Solution) }
                        .Select(part => new KeyValueRow(part.Item1, RichTextBlocks.Convert(part.Item2, EntryContext(e.RecordId))))
                        .Where(row => row.Value.Count > 0)
                        .ToList())
                {
                    RecordName = e.RecordId == record.Id ? null : e.RecordName,
                }).ToList())
            {
                EndNote = $"{ExportText.Count(entries.Count, "entry", "entries")}, newest first",
            });
        }

        if (LinksTable(linkViews.Where(l => l.RecordId == record.Id), others) is { } ownLinks)
        {
            sections.Add(new ExportSection(ExportAnchors.Links, "Links", [ownLinks]));
        }

        var ownFiles = files.Where(f => f.RecordId == record.Id).ToList();
        if (options.IncludeAttachments && ownFiles.Count > 0)
        {
            sections.Add(new ExportSection(ExportAnchors.Attachments, "Attachments", AttachmentBlocks(ownFiles)) { EndNote = FilesNote(ownFiles, options) });
        }

        var title = new ExportTitle
        {
            IsSystem = isSystem,
            Name = record.Name,
            SystemName = record.SystemName,
            ParentName = record.ParentComponentId is { } parentComponent ? await db.Records.AsNoTracking().Where(r => r.Id == parentComponent).Select(r => r.Name).SingleOrDefaultAsync(cancellationToken) : null,
            Aliases = record.Aliases,
            ShortDescription = record.ShortDescription,
            ClassCode = classCode,
            ReviewCycleDays = cycles.ForClass(classCode) ?? cycles.DefaultCycleDays,
            TypeLabel = TypeLabel(lookups, record.TypeCode),
            OwnerName = record.OwnerName,
            OwnerEmail = record.OwnerEmail,
            TemplateName = record.TemplateName,
            TemplateVersion = record.TemplateVersion,
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            Pinned = Pinned(record, ContextFor(record), options),
        };
        var facts = new ExportFacts(now, UserStamp.Name(user), options, record.UpdatedAt, record.UpdatedBy);
        var document = new ExportDocument(title, facts, sections) { SensitiveLeftOut = leftOut };

        var data = new ExportData(
            Stored(record, options),
            [.. components.Select(c => Stored(c, options))],
            [.. entries.Select(e => new ExportedKnowledgeEntry(e.Id, e.Number, e.DisplayNumber, e.RecordId, e.Title, e.Symptoms, e.Cause, e.Solution, e.Tags, e.CreatedAt, e.CreatedBy, e.UpdatedAt, e.UpdatedBy))],
            [.. linkViews
                .Select(l => l.Direction == LinkDirection.Outgoing
                    ? new ExportedLink(l.Id, l.RecordId, l.OtherRecordId, l.LinkTypeCode, l.Note)
                    : new ExportedLink(l.Id, l.OtherRecordId, l.RecordId, l.LinkTypeCode, l.Note))
                .DistinctBy(l => l.Id)],
            options.IncludeAttachments ? [.. files.Select(f => f with { Content = null })] : []);
        return OperationResult<ExportBundle>.Ok(new ExportBundle(document, data));
    }

    /// <summary>
    /// The Export audit event (sub-project 3 spec 3a): who exported which record, in which format, with which options and
    /// under which file name, and whether sensitive fields were included. Written once the file has been made.
    /// </summary>
    public async Task AuditAsync(ExportBundle bundle, string fileName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var record = bundle.Data.Record;
        var options = bundle.Facts.Options;
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = record.Kind == "system" ? AuditEntityTypes.System : AuditEntityTypes.Component,
            EntityId = record.Id.ToString(),
            RecordId = record.Id,
            Action = AuditAction.Export,
            Changes = new JsonObject
            {
                ["format"] = ExportFormats.Name(options.Format),
                ["fileName"] = fileName,
                ["includeComponents"] = options.IncludeComponents && record.Kind == "system",
                ["includeKnowledge"] = options.IncludeKnowledge,
                ["includeAttachments"] = options.IncludeAttachments,
                ["includeSensitive"] = options.IncludeSensitive,
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A record's sections as the export shows them, each with whether something sensitive was left out of it.</summary>
    private IEnumerable<(ExportSection? Section, bool LeftOut)> Sections(RecordDetails record, ExportContext context, ExportOptions options, bool pinnedInTitle)
    {
        foreach (var section in record.Layout.Sections)
        {
            var fields = section.Fields
                .Where(f => !(pinnedInTitle && f.Definition.Pinned) && HasValue(f.Definition, record.ReadValues[f.Definition.Key]))
                .ToList();
            if (fields.Count == 0)
            {
                continue;
            }

            var blocks = new List<ExportBlock>();
            var leftOut = false;
            foreach (var field in fields)
            {
                var definition = field.Definition;
                var value = record.ReadValues[definition.Key];
                if (!registry.TryGet(definition.Type, out var type))
                {
                    blocks.AddRange(ExportValues.Row(definition.Label, ExportValues.Text(value?.ToJsonString(), TextStyle.Mono)));
                }
                else if (SensitiveFields.Holds(type, definition) && !options.IncludeSensitive)
                {
                    leftOut = true;
                }
                else if (fields.Count == 1 && type is RichTextFieldType)
                {
                    // A section that is just its text reads as prose, without a label (as on the record page).
                    blocks.AddRange(RichTextBlocks.Convert(JsonValueText(value), context));
                }
                else
                {
                    blocks.AddRange(type.Export(value, definition, context));
                }
            }

            var shown = blocks.Count == 0
                ? null
                : new ExportSection(ExportAnchors.ForSection(section.Section.Key), section.Section.Title, ExportValues.Merge(blocks))
                {
                    RecordOnly = section.Source == FieldSource.Record,
                    EndNote = EndNote(fields, record),
                };
            yield return (shown, leftOut);
        }
    }

    /// <summary>"5 servers" beside a section that is its servers; "Metadata only" beside one of certificates and secrets.</summary>
    private string? EndNote(List<EffectiveField> fields, RecordDetails record)
    {
        if (fields.Count == 1 && registry.TryGet(fields[0].Definition.Type, out var type) && type is ListFieldType list && list.ItemTypeOf(fields[0].Definition) is ServerFieldType
            && record.ReadValues[fields[0].Definition.Key] is JsonArray servers)
        {
            return ExportText.Count(servers.Count, "server", "servers");
        }

        return fields.All(f => registry.TryGet(f.Definition.Type, out var t) && SensitiveFields.Holds(t, f.Definition)) ? "Metadata only" : null;
    }

    private List<KeyValueRow> Pinned(RecordDetails record, ExportContext context, ExportOptions options) =>
        record.Layout.AllFields
            .Where(f => f.Definition.Pinned && HasValue(f.Definition, record.ReadValues[f.Definition.Key]))
            .Where(f => registry.TryGet(f.Definition.Type, out var type) && !(SensitiveFields.Holds(type, f.Definition) && !options.IncludeSensitive))
            .SelectMany(f => registry.Get(f.Definition.Type).Export(record.ReadValues[f.Definition.Key], f.Definition, context))
            .OfType<KeyValueBlock>()
            .SelectMany(b => b.Rows)
            .ToList();

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;

    private static string? JsonValueText(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var text) ? text : null;

    /// <summary>A system's components as its page lists them: each top-level component, then its own components.</summary>
    private static IEnumerable<ComponentNode> InTreeOrder(IReadOnlyList<ComponentNode> nodes) =>
        nodes.SelectMany(n => new[] { n }.Concat(InTreeOrder(n.Children)));

    private static string? TypeLabel(List<LookupValueEntity> lookups, string? code) =>
        code is null ? null : lookups.FirstOrDefault(l => l.Category == LookupCategories.SystemType && string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))?.Label ?? code;

    /// <summary>What the links table says about each other record: "System · Vended · class C", "Database on SQLCLUS01".</summary>
    private async Task<Dictionary<Guid, string>> OthersAsync(IReadOnlyList<RecordLinkView> views, CancellationToken cancellationToken)
    {
        var ids = views.Select(v => v.OtherRecordId).Distinct().ToList();
        var types = await db.Records.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => new { r.Id, r.TypeCode }).ToDictionaryAsync(r => r.Id, r => r.TypeCode, cancellationToken);
        var templateIds = views.Select(v => v.OtherRecordTemplateId).Distinct().ToList();
        var templates = await db.Templates.AsNoTracking().Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        return views
            .DistinctBy(v => v.OtherRecordId)
            .ToDictionary(
                v => v.OtherRecordId,
                v => v.OtherRecordKind == RecordKind.System
                    ? string.Join(" · ", new[] { "System", v.OtherRecordIsArchived ? "archived" : types.GetValueOrDefault(v.OtherRecordId), v.OtherRecordIsArchived || v.OtherRecordClassCode is null ? null : $"class {v.OtherRecordClassCode}" }.OfType<string>())
                    : $"{templates.GetValueOrDefault(v.OtherRecordTemplateId) ?? "Component"} on {v.OtherRecordSystemName}{(v.OtherRecordIsArchived ? " · archived" : string.Empty)}");
    }

    private static TableBlock? LinksTable(IEnumerable<RecordLinkView> views, Dictionary<Guid, string> others)
    {
        var rows = views
            .Select(v => (ExportRow)new ExportDataRow(
            [
                [new TextRun(v.Label)],
                [new TextRun(v.OtherRecordName, TextStyle.Bold), LineBreak.Instance, new TextRun(others.GetValueOrDefault(v.OtherRecordId) ?? string.Empty, TextStyle.Muted)],
                ExportValues.Text(v.Note),
            ]))
            .ToList();
        return rows.Count == 0 ? null : new TableBlock([new ExportColumn("Link", ColumnWidth.Link), new ExportColumn("Record"), new ExportColumn("Note")], rows);
    }

    /// <summary>
    /// Every exported record's attachments, newest first, the record's own first. When attachments are included, the
    /// content an export carries is read: for HTML the PNG, JPEG, GIF and WebP images, each up to
    /// <see cref="ExportImages.MaxImageBytes"/>; for the Markdown zip every file. Either way, at most
    /// <see cref="ExportImages.MaxExportBytes"/> in all; past a cap a file is marked <see cref="ExportAttachment.OverCap"/>.
    /// </summary>
    private async Task<List<ExportAttachment>> AttachmentsAsync(List<RecordDetails> exported, ExportOptions options, CancellationToken cancellationToken)
    {
        var result = new List<ExportAttachment>();
        var budget = ExportImages.MaxExportBytes;
        foreach (var record in exported)
        {
            foreach (var file in (await attachments.ListAsync(record.Id, cancellationToken)).Value ?? [])
            {
                var attachment = new ExportAttachment(file.Id, file.FileName, file.ContentType, file.SizeBytes, file.Sha256, file.UploadedAt, file.UploadedBy) { RecordId = record.Id };
                var wanted = options.IncludeAttachments && options.Format switch
                {
                    ExportFormat.Html => attachment.IsImage,
                    ExportFormat.Markdown => true,
                    _ => false,
                };
                if (wanted && ((options.Format == ExportFormat.Html && file.SizeBytes > ExportImages.MaxImageBytes) || file.SizeBytes > budget))
                {
                    attachment = attachment with { OverCap = true };
                }
                else if (wanted && await ReadAsync(file.Id, file.SizeBytes, cancellationToken) is { } content)
                {
                    attachment = attachment with { Content = content };
                    budget -= content.Length;
                }

                result.Add(attachment);
            }
        }

        return result;
    }

    /// <summary>A file's bytes, or null when its file is missing (the service logs it) or not the size its row says.</summary>
    private async Task<byte[]?> ReadAsync(Guid id, long size, CancellationToken cancellationToken)
    {
        var opened = await attachments.OpenAsync(id, cancellationToken);
        if (!opened.IsOk)
        {
            return null;
        }

        await using var stream = opened.Value.Content;
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (copy.Length + read > size)
            {
                logger.LogWarning("The file of attachment {AttachmentId} is larger than its recorded size; it was left out of an export.", id);
                return null;
            }

            copy.Write(buffer, 0, read);
        }

        if (copy.Length != size)
        {
            logger.LogWarning("The file of attachment {AttachmentId} is smaller than its recorded size; it was left out of an export.", id);
            return null;
        }

        return copy.ToArray();
    }

    /// <summary>The Attachments section: images the file carries in place, then the rest by name.</summary>
    private static List<ExportBlock> AttachmentBlocks(List<ExportAttachment> files)
    {
        var blocks = new List<ExportBlock>();
        var images = files.Where(f => f.IsImage && f.Content is not null).ToList();
        blocks.AddRange(images.Select(f => new ImageBlock(f, f.FileName) { Captioned = true }));
        var rest = files.Except(images).ToList();
        if (rest.Count > 0)
        {
            blocks.Add(new FileListBlock(rest));
        }

        return blocks;
    }

    /// <summary>"1 image in this file · 3 files in VITALS", or for the Markdown zip "4 files in attachments/".</summary>
    private static string FilesNote(List<ExportAttachment> files, ExportOptions options)
    {
        var carried = files.Count(f => f.Content is not null);
        var notCarried = files.Count - carried;
        var parts = new List<string>();
        if (carried > 0)
        {
            parts.Add(options.Format == ExportFormat.Markdown
                ? $"{ExportText.Count(carried, "file", "files")} in attachments/"
                : $"{ExportText.Count(carried, "image", "images")} in this file");
        }

        if (notCarried > 0)
        {
            parts.Add($"{ExportText.Count(notCarried, "file", "files")} in VITALS");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The names of the records that link fields in these records point at.</summary>
    private async Task<Dictionary<Guid, string>> RecordNamesAsync(List<RecordDetails> exported, CancellationToken cancellationToken)
    {
        var ids = exported.SelectMany(r => r.Layout.AllFields
                .Where(f => registry.TryGet(f.Definition.Type, out var type) && (type is RecordLinkFieldType || (type is ListFieldType list && list.ItemTypeOf(f.Definition) is RecordLinkFieldType)))
                .SelectMany(f => r.ReadValues[f.Definition.Key] switch
                {
                    JsonObject link => [link],
                    JsonArray items => items.OfType<JsonObject>(),
                    _ => [],
                }))
            .Select(link => Guid.TryParse(link["recordId"] is JsonValue v && v.TryGetValue<string>(out var text) ? text : null, out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        return ids.Count == 0
            ? []
            : await db.Records.AsNoTracking().Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
    }

    /// <summary>The record as stored, for JSON; without sensitive fields, secrets and certificates are taken out of its values.</summary>
    private ExportedRecord Stored(RecordDetails record, ExportOptions options)
    {
        var values = (JsonObject)record.ReadValues.DeepClone();
        if (!options.IncludeSensitive)
        {
            foreach (var field in record.Layout.AllFields.Where(f => registry.TryGet(f.Definition.Type, out var type) && SensitiveFields.Holds(type, f.Definition)))
            {
                values.Remove(field.Definition.Key);
            }
        }

        return new ExportedRecord
        {
            Id = record.Id,
            Kind = record.Kind == RecordKind.System ? "system" : "component",
            SystemId = record.SystemId,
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
            Values = values,
            ExtraSections = record.Document.ExtraSections,
            ExtraFields = record.Document.ExtraFields,
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            CreatedAt = record.CreatedAt,
            CreatedBy = record.CreatedBy,
            UpdatedAt = record.UpdatedAt,
            UpdatedBy = record.UpdatedBy,
        };
    }
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
~~~~

with:

~~~~csharp
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Export;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

with:

~~~~csharp
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
~~~~

- [ ] **Step 6: Run the tests and see them pass; regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Core.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
dotnet test tests/Vitals.Data.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
dotnet test tests/Vitals.Api.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
(cd client && npm run check:api 2>&1 | tail -1; npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   501, Skipped:     0, Total:   501
Passed!  - Failed:     0, Passed:   623, Skipped:     0, Total:   623
Passed!  - Failed:     0, Passed:   674, Skipped:     0, Total:   674
src/app/api/schema.d.ts is out of date with the API. Run: npm run generate:api
src/app/api/schema.d.ts matches the API.
~~~~

The first `check:api` says the types are out of date (the API gained an audit action); after `generate:api` the client's `AuditAction` has `"export"` (two places in `schema.d.ts`) and they match.

- [ ] **Step 7: Commit**

Commit:

~~~~bash
git add src/Vitals.Core/Export/ExportData.cs src/Vitals.Core/Export/ExportFormats.cs src/Vitals.Data/Export/ExportBuilder.cs
git add src/Vitals.Data/Entities/SecretAndAuditEntities.cs src/Vitals.Data/ServiceCollectionExtensions.cs client/src/app/api/schema.d.ts
git add tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs tests/Vitals.Data.Tests/Audit/AuditServiceTests.cs tests/Vitals.Api.Tests/BuildTimeDocumentTests.cs
git commit -m "feat(data): ExportBuilder, and an Export audit event

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 4: The Vitals.Export project, the JSON export and its schema

Decisions 6, 7 and 9. A new project for the renderers, with the theme, file names and the first renderer: JSON, from
the stored data, in the v1 envelope. Its JSON Schema is kept in the repository and embedded, and every test export is
checked against it with NJsonSchema. The test project seeds the sample data once per class on the brief's day.

**Files:**
- Create: `src/Vitals.Export/Vitals.Export.csproj`, `src/Vitals.Export/ExportTheme.cs`, `src/Vitals.Export/ExportFileNames.cs`, `src/Vitals.Export/ExportRenderer.cs`, `src/Vitals.Export/Json/JsonExporter.cs`, `src/Vitals.Export/Json/vitals.export.v1.schema.json`, `tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj`, `tests/Vitals.Export.Tests/Support/SampleExports.cs`
- Modify: `Directory.Packages.props`, `Vitals.slnx`
- Test: `tests/Vitals.Export.Tests/JsonExporterTests.cs`, `tests/Vitals.Export.Tests/ExportFileNamesTests.cs`, `tests/Vitals.Export.Tests/ExportThemeTests.cs`

- [ ] **Step 1: The test project and the failing tests**

In `Directory.Packages.props`, replace:

~~~~xml
    <PackageVersion Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.10.0" />
    <PackageVersion Include="coverlet.collector" Version="6.0.4" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageVersion Include="xunit" Version="2.9.3" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.4" />
  </ItemGroup>
~~~~

with:

~~~~xml
    <PackageVersion Include="Microsoft.Extensions.TimeProvider.Testing" Version="10.10.0" />
    <PackageVersion Include="coverlet.collector" Version="6.0.4" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageVersion Include="NJsonSchema" Version="11.6.1" />
    <PackageVersion Include="xunit" Version="2.9.3" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.4" />
  </ItemGroup>
~~~~

In `Vitals.slnx`, replace:

~~~~xml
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
~~~~

with:

~~~~xml
    <Project Path="src/Vitals.Data.Sqlite/Vitals.Data.Sqlite.csproj" />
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

Create `tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj`:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="coverlet.collector" />
    <PackageReference Include="Microsoft.Extensions.Configuration" />
    <PackageReference Include="Microsoft.Extensions.TimeProvider.Testing" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="NJsonSchema" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\Vitals.Export\Vitals.Export.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\..\src\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
  </ItemGroup>
</Project>
~~~~

Create `tests/Vitals.Export.Tests/Support/SampleExports.cs`:

~~~~csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Export;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;

namespace Vitals.Export.Tests.Support;

/// <summary>
/// The sample data (Harbor HR, SQLCLUS01 and the rest), seeded once for a test class on the brief's day, October 3,
/// 2026 at 14:32 UTC, so every sample date is the one the approved samples show. Exports are built by the real
/// <see cref="ExportBuilder"/> as Marcus Lee, over a migrated in-memory SQLite database and a temporary attachments folder.
/// </summary>
public sealed class SampleExports : IAsyncLifetime
{
    public static readonly DateTimeOffset Now = new(2026, 10, 3, 14, 32, 0, TimeSpan.Zero);

    private readonly SqliteConnection _keepAlive;
    private readonly ServiceProvider _provider;

    public SampleExports()
    {
        var connectionString = $"Data Source=vitals-export-{Guid.CreateVersion7():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Vitals"] = connectionString,
                [SecretKeyRing.ActiveKeyIdKey] = "test",
                [$"{SecretKeyRing.KeysSection}:test"] = SecretKeyRing.NewKey(),
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        services.AddSingleton<ICurrentUser>(new ExportingUser());
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public string AttachmentsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-export-test-{Guid.CreateVersion7():N}");

    public async Task InitializeAsync()
    {
        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>().SeedAsync();
        Assert.True(await scope.ServiceProvider.GetRequiredService<SampleDataSeeder>().SeedAsync());
    }

    public Task DisposeAsync()
    {
        _provider.Dispose();
        SqliteConnection.ClearPool(_keepAlive);
        _keepAlive.Dispose();
        if (Directory.Exists(AttachmentsPath))
        {
            Directory.Delete(AttachmentsPath, recursive: true);
        }

        return Task.CompletedTask;
    }

    /// <summary>The export of the named record with these options, as the API builds it.</summary>
    public async Task<ExportBundle> BuildAsync(string recordName, ExportOptions options)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        var id = await db.Records.Where(r => r.Name == recordName).Select(r => r.Id).SingleAsync();
        var built = await scope.ServiceProvider.GetRequiredService<ExportBuilder>().BuildAsync(id, options);
        Assert.True(built.IsOk, built.Message);
        return built.Value!;
    }

    private sealed class ExportingUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.Parse("01900000-0000-7000-8000-00000000ee01");

        public string DisplayName => "Marcus Lee";
    }
}
~~~~

Create `tests/Vitals.Export.Tests/JsonExporterTests.cs`:

~~~~csharp
using System.Text;
using System.Text.Json.Nodes;
using NJsonSchema;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Json;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The JSON export (sub-project 3 spec 3a): its envelope, checked against the v1 schema, and what it leaves out.</summary>
public sealed class JsonExporterTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly Lazy<JsonSchema> Schema = new(() => JsonSchema.FromJsonAsync(JsonExporter.Schema).GetAwaiter().GetResult());

    private static string Text(RenderedExport file) => Encoding.UTF8.GetString(file.Content);

    private static void AssertValid(string json)
    {
        var errors = Schema.Value.Validate(json);
        Assert.True(errors.Count == 0, string.Join("\n", errors.Select(e => $"{e.Path}: {e.Kind}")));
    }

    [Theory]
    [InlineData(SampleData.HarborHr, true, true, true, true)]
    [InlineData(SampleData.HarborHr, false, false, false, false)]
    [InlineData(SampleData.SqlClus01, true, true, true, false)]
    [InlineData(SampleData.PayrollDatabase, true, true, true, true)]
    [InlineData(SampleData.PeopleTrack, true, true, true, false)]
    public async Task Every_export_matches_the_v1_schema(string record, bool components, bool knowledge, bool attachments, bool sensitive)
    {
        var bundle = await samples.BuildAsync(record, new ExportOptions(ExportFormat.Json, components, knowledge, attachments, sensitive));

        AssertValid(Text(JsonExporter.Render(bundle)));
    }

    [Fact]
    public async Task The_envelope_names_its_schema_who_exported_it_when_and_how()
    {
        var file = JsonExporter.Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeSensitive: true)));
        var json = JsonNode.Parse(Text(file))!;

        Assert.Equal(("Harbor-HR-2026-10-03.json", "application/json; charset=utf-8"), (file.FileName, file.ContentType));
        Assert.Equal(("vitals.export/v1", "2026-10-03T14:32:00Z", "Marcus Lee", true), (json["schema"]!.GetValue<string>(), json["exportedAt"]!.GetValue<string>(), json["exportedBy"]!.GetValue<string>(), json["containsSensitive"]!.GetValue<bool>()));
        Assert.Equal("""{"format":"json","includeComponents":true,"includeKnowledge":true,"includeAttachments":true,"includeSensitive":true}""", json["options"]!.ToJsonString());
        Assert.Equal(("Harbor HR", "Vended System", 1), (json["record"]!["name"]!.GetValue<string>(), json["record"]!["template"]!["name"]!.GetValue<string>(), json["record"]!["template"]!["version"]!.GetValue<int>()));
        Assert.Equal(3, json["components"]!.AsArray().Count);
        Assert.Equal(6, json["knowledgeEntries"]!.AsArray().Count);
        Assert.Equal("operations", json["record"]!["extraSections"]![0]!["key"]!.GetValue<string>());
    }

    [Fact]
    public async Task Parts_left_out_are_absent_and_links_are_always_there()
    {
        var json = JsonNode.Parse(Text(JsonExporter.Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, false, false, false, false)))))!.AsObject();

        Assert.False(json.ContainsKey("components"));
        Assert.False(json.ContainsKey("knowledgeEntries"));
        Assert.False(json.ContainsKey("attachments"));
        Assert.False(json["containsSensitive"]!.GetValue<bool>());
        Assert.Equal(4, json["links"]!.AsArray().Count);
        Assert.False(json["record"]!["values"]!.AsObject().ContainsKey("secrets"));
    }

    [Fact]
    public async Task A_components_export_has_no_components_member()
    {
        var json = JsonNode.Parse(Text(JsonExporter.Render(await samples.BuildAsync(SampleData.PayrollExportFeed, new ExportOptions(ExportFormat.Json)))))!.AsObject();

        Assert.False(json.ContainsKey("components"));
        Assert.False(json["options"]!["includeComponents"]!.GetValue<bool>());
        Assert.Equal("component", json["record"]!["kind"]!.GetValue<string>());
    }

    [Fact]
    public async Task Attachments_are_metadata_with_their_sha256_and_secrets_say_only_whether_a_value_is_stored()
    {
        var text = Text(JsonExporter.Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeSensitive: true))));
        var json = JsonNode.Parse(text)!;

        var file = json["attachments"]![0]!;
        Assert.Equal(("harbor-architecture.png", 2039L), (file["fileName"]!.GetValue<string>(), file["sizeBytes"]!.GetValue<long>()));
        Assert.Matches("^[0-9a-f]{64}$", file["sha256"]!.GetValue<string>());
        Assert.DoesNotContain("iVBOR", text, StringComparison.Ordinal);
        var feed = json["components"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == SampleData.PayrollExportFeed)!;
        Assert.True(feed["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("schema", "\"vitals.export/v2\"")]
    [InlineData("exportedAt", "\"yesterday\"")]
    [InlineData("secretValues", "[\"hunter2\"]")]
    [InlineData("containsSensitive", "\"no\"")]
    public async Task A_document_that_breaks_the_schema_is_caught(string member, string value)
    {
        var json = JsonExporter.Envelope(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json)));
        json[member] = JsonNode.Parse(value);

        Assert.NotEmpty(Schema.Value.Validate(json.ToJsonString()));
    }

    [Fact]
    public async Task A_template_version_below_1_is_caught()
    {
        var json = JsonExporter.Envelope(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json)));
        json["record"]!["template"]!["version"] = 0;

        Assert.NotEmpty(Schema.Value.Validate(json.ToJsonString()));
    }

    [Fact]
    public void The_schema_kept_in_the_repository_is_the_one_served()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Vitals.Export", "Json", "vitals.export.v1.schema.json");

        Assert.Equal(File.ReadAllText(file).ReplaceLineEndings("\n"), JsonExporter.Schema.ReplaceLineEndings("\n"));
        Assert.Equal("vitals.export/v1", JsonNode.Parse(JsonExporter.Schema)!["properties"]!["schema"]!["enum"]![0]!.GetValue<string>());
    }
}
~~~~

Create `tests/Vitals.Export.Tests/ExportFileNamesTests.cs`:

~~~~csharp
namespace Vitals.Export.Tests;

/// <summary>Safe download names (sub-project 3 spec 5).</summary>
public class ExportFileNamesTests
{
    private static readonly DateOnly Day = new(2026, 10, 6);

    [Theory]
    [InlineData("Harbor HR", "Harbor-HR-2026-10-06.html")]
    [InlineData("SQLCLUS01", "SQLCLUS01-2026-10-06.html")]
    [InlineData("  Payroll / export: feed?  ", "Payroll-export-feed-2026-10-06.html")]
    [InlineData("Café Système", "Cafe-Systeme-2026-10-06.html")]
    [InlineData("../../etc/passwd", "etc-passwd-2026-10-06.html")]
    [InlineData("<script>alert(1)</script>", "script-alert-1-script-2026-10-06.html")]
    [InlineData("\"quoted\"\r\nname", "quoted-name-2026-10-06.html")]
    [InlineData("日本語", "export-2026-10-06.html")]
    [InlineData("", "export-2026-10-06.html")]
    public void Names_keep_letters_and_digits_only(string name, string expected) => Assert.Equal(expected, ExportFileNames.For(name, Day, "html"));

    [Fact]
    public void Long_names_are_cut_at_80_characters()
    {
        var name = ExportFileNames.For(new string('a', 200), Day, "md");

        Assert.Equal(80 + "-2026-10-06.md".Length, name.Length);
    }
}
~~~~

Create `tests/Vitals.Export.Tests/ExportThemeTests.cs`:

~~~~csharp
namespace Vitals.Export.Tests;

/// <summary>The theme's default, and how a theme that holds something unexpected is made safe.</summary>
public class ExportThemeTests
{
    [Fact]
    public void The_default_is_direction_a_on_letter_paper_with_no_organization()
    {
        var theme = ExportTheme.Default;

        Assert.Equal(("#111B27", "Barlow Condensed", "Public Sans", PaperSize.Letter, "VITALS"), (theme.SafeAccent, theme.SafeHeadingFont, theme.SafeBodyFont, theme.Paper, theme.OrganizationText));
    }

    [Theory]
    [InlineData("#1d4e89", "#1D4E89")]
    [InlineData("red", "#111B27")]
    [InlineData("#111B27; } body { display: none", "#111B27")]
    [InlineData("", "#111B27")]
    public void Only_a_hex_colour_is_an_accent(string accent, string expected) => Assert.Equal(expected, (ExportTheme.Default with { Accent = accent }).SafeAccent);

    [Fact]
    public void Fonts_and_logos_outside_what_vitals_ships_fall_back()
    {
        var theme = ExportTheme.Default with { HeadingFont = "Comic Sans\"; }", BodyFont = "Barlow Condensed", Logo = new ExportLogo([1, 2], "image/svg+xml") };

        Assert.Equal(("Barlow Condensed", "Barlow Condensed", null), (theme.SafeHeadingFont, theme.SafeBodyFont, theme.SafeLogo));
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
error MSB3202: The project file "…/src/Vitals.Export/Vitals.Export.csproj" was not found.
~~~~

- [ ] **Step 3: The project, the theme and file names**

Create `src/Vitals.Export/Vitals.Export.csproj`:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="Vitals.Export.Tests" />
  </ItemGroup>
  <ItemGroup>
    <!-- The JSON Schema of the JSON export, served at GET exports/schema/v1 (sub-project 3 spec 3a). -->
    <EmbeddedResource Include="Json\vitals.export.v1.schema.json" LogicalName="Vitals.Export.vitals.export.v1.schema.json" />
  </ItemGroup>
</Project>
~~~~

Create `src/Vitals.Export/ExportTheme.cs`:

~~~~csharp
using System.Text.RegularExpressions;

namespace Vitals.Export;

public enum PaperSize
{
    Letter,
    A4,
}

/// <summary>A logo for the running head: a PNG or JPEG image (sub-project 3 spec 7a: at most 1 MB, set in 3c).</summary>
public sealed record ExportLogo(byte[] Content, string ContentType);

/// <summary>
/// How HTML (and, from 3b, Word and PDF) exports look (sub-project 3 spec 3c): the organization, an optional logo, the
/// accent (the fill behind white text), the heading and body fonts from those VITALS ships, a footer line and the paper
/// size. <see cref="Default"/> is Direction A with no organization, on Letter paper. The Export theme page (3c) stores
/// one; until then every export uses the default. Renderers never trust it: an accent that isn't <c>#RRGGBB</c> or a
/// font VITALS doesn't ship falls back to the default.
/// </summary>
public sealed partial record ExportTheme
{
    public const string DefaultAccent = "#111B27";

    public static ExportTheme Default { get; } = new();

    public string? OrganizationName { get; init; }

    public ExportLogo? Logo { get; init; }

    public string Accent { get; init; } = DefaultAccent;

    public string HeadingFont { get; init; } = ExportFonts.BarlowCondensed;

    public string BodyFont { get; init; } = ExportFonts.PublicSans;

    public string? FooterLine { get; init; }

    public PaperSize Paper { get; init; } = PaperSize.Letter;

    /// <summary>The accent when it is a <c>#RRGGBB</c> colour, else the default.</summary>
    public string SafeAccent => HexColour().IsMatch(Accent ?? string.Empty) ? Accent!.ToUpperInvariant() : DefaultAccent;

    public string SafeHeadingFont => ExportFonts.Families.Contains(HeadingFont) ? HeadingFont : ExportFonts.BarlowCondensed;

    public string SafeBodyFont => ExportFonts.Families.Contains(BodyFont) ? BodyFont : ExportFonts.PublicSans;

    /// <summary>The organization, or "VITALS" when the theme names none.</summary>
    public string OrganizationText => string.IsNullOrWhiteSpace(OrganizationName) ? "VITALS" : OrganizationName.Trim();

    /// <summary>A PNG or JPEG logo, or null.</summary>
    public ExportLogo? SafeLogo => Logo is { Content.Length: > 0 } logo && logo.ContentType is "image/png" or "image/jpeg" ? logo : null;

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColour();
}

/// <summary>The fonts VITALS ships (the app's own, from @fontsource, under the SIL Open Font License 1.1).</summary>
public static class ExportFonts
{
    public const string BarlowCondensed = "Barlow Condensed";
    public const string PublicSans = "Public Sans";
    public const string MartianMono = "Martian Mono";

    /// <summary>The families a theme may choose for headings and body text.</summary>
    public static IReadOnlyList<string> Families { get; } = [BarlowCondensed, PublicSans];

    /// <summary>The fallbacks after each family, as the app's tokens have them.</summary>
    public static string Stack(string family) => family switch
    {
        BarlowCondensed => "\"Barlow Condensed\", \"Arial Narrow\", \"Roboto Condensed\", sans-serif",
        MartianMono => "\"Martian Mono\", ui-monospace, \"SF Mono\", Menlo, Consolas, monospace",
        _ => "\"Public Sans\", system-ui, -apple-system, \"Segoe UI\", Roboto, Arial, sans-serif",
    };
}
~~~~

Create `src/Vitals.Export/ExportFileNames.cs`:

~~~~csharp
using System.Globalization;
using System.Text;

namespace Vitals.Export;

/// <summary>
/// The name an export is downloaded under (sub-project 3 spec 5): the record's name with only letters and digits kept
/// (accents dropped, anything else a hyphen), then the export's date and the extension, as in
/// <c>Harbor-HR-2026-10-06.html</c>. The name is at most 80 characters before the date; a name with nothing left is
/// "export".
/// </summary>
public static class ExportFileNames
{
    public const int MaxStemLength = 80;

    public static string For(string recordName, DateOnly day, string extension) =>
        $"{Stem(recordName)}-{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.{extension}";

    public static string Stem(string? name)
    {
        var builder = new StringBuilder();
        foreach (var c in (name ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var stem = builder.ToString().Trim('-');
        if (stem.Length > MaxStemLength)
        {
            stem = stem[..MaxStemLength].TrimEnd('-');
        }

        return stem.Length == 0 ? "export" : stem;
    }
}
~~~~

Create `src/Vitals.Export/ExportRenderer.cs`:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Json;

namespace Vitals.Export;

/// <summary>A finished export: the file's name, its content type and its bytes.</summary>
public sealed record RenderedExport(string FileName, string ContentType, byte[] Content);

/// <summary>Makes the file of an export in the format its options name.</summary>
public interface IExportRenderer
{
    RenderedExport Render(ExportBundle bundle, ExportTheme theme);
}

/// <summary>One renderer per format (sub-project 3 spec 4); HTML takes the theme.</summary>
public sealed class ExportRenderer : IExportRenderer
{
    public RenderedExport Render(ExportBundle bundle, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(theme);
        return bundle.Facts.Options.Format switch
        {
            ExportFormat.Json => JsonExporter.Render(bundle),
            _ => throw new NotSupportedException($"There is no renderer for {bundle.Facts.Options.Format} exports yet."),
        };
    }
}
~~~~

- [ ] **Step 4: The JSON export and its schema**

Create `src/Vitals.Export/Json/JsonExporter.cs`:

~~~~csharp
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Vitals.Core;
using Vitals.Core.Export;

namespace Vitals.Export.Json;

/// <summary>
/// The JSON export (sub-project 3 spec 3a): the record written directly from the stored data, in an envelope that names
/// its schema, <see cref="SchemaId"/>, so it stays complete and can be imported later. Components, knowledge entries
/// and attachments appear only when chosen; attachments are metadata with their SHA-256, never file contents; secrets
/// carry <c>hasStoredValue</c>, never a value. The JSON Schema is <see cref="Schema"/>; changing the format means a new
/// version.
/// </summary>
public static class JsonExporter
{
    public const string SchemaId = "vitals.export/v1";

    public const string ContentType = "application/json; charset=utf-8";

    private const string SchemaResource = "Vitals.Export.vitals.export.v1.schema.json";

    /// <summary>Letters of every language stay readable; quotes, angle brackets and control characters are escaped.</summary>
    private static readonly JsonSerializerOptions Written = new(VitalsJson.Options)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private static readonly Lazy<string> SchemaText = new(() =>
    {
        using var stream = typeof(JsonExporter).Assembly.GetManifestResourceStream(SchemaResource)
            ?? throw new InvalidOperationException("The JSON export's schema is missing from the Vitals.Export assembly.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    });

    /// <summary>The JSON Schema of version 1 (draft-07), as it is kept in the repository.</summary>
    public static string Schema => SchemaText.Value;

    public static RenderedExport Render(ExportBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var json = Envelope(bundle).ToJsonString(Written);
        return new RenderedExport(
            ExportFileNames.For(bundle.Data.Record.Name, bundle.Facts.Day, "json"),
            ContentType,
            Encoding.UTF8.GetBytes(json + "\n"));
    }

    /// <summary>The envelope: schema, when, by whom, the options, whether it holds sensitive fields, then the content.</summary>
    public static JsonObject Envelope(ExportBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var facts = bundle.Facts;
        var options = facts.Options;
        var data = bundle.Data;
        var isSystem = data.Record.Kind == "system";
        var envelope = new JsonObject
        {
            ["schema"] = SchemaId,
            ["exportedAt"] = facts.ExportedAt,
            ["exportedBy"] = facts.ExportedBy,
            ["options"] = new JsonObject
            {
                ["format"] = ExportFormats.Name(options.Format),
                ["includeComponents"] = isSystem && options.IncludeComponents,
                ["includeKnowledge"] = options.IncludeKnowledge,
                ["includeAttachments"] = options.IncludeAttachments,
                ["includeSensitive"] = options.IncludeSensitive,
            },
            ["containsSensitive"] = facts.ContainsSensitive,
            ["record"] = Record(data.Record),
        };

        if (isSystem && options.IncludeComponents)
        {
            envelope["components"] = new JsonArray([.. data.Components.Select(c => (JsonNode)Record(c))]);
        }

        if (options.IncludeKnowledge)
        {
            envelope["knowledgeEntries"] = new JsonArray([.. data.KnowledgeEntries.Select(k => (JsonNode)Knowledge(k))]);
        }

        envelope["links"] = new JsonArray([.. data.Links.Select(l => (JsonNode)Link(l))]);
        if (options.IncludeAttachments)
        {
            envelope["attachments"] = new JsonArray([.. data.Attachments.Select(a => (JsonNode)Attachment(a))]);
        }

        return envelope;
    }

    private static JsonObject Record(ExportedRecord record)
    {
        var json = new JsonObject
        {
            ["id"] = record.Id,
            ["kind"] = record.Kind,
        };
        Add(json, "systemId", record.SystemId);
        Add(json, "parentComponentId", record.ParentComponentId);
        if (record.Kind == "component")
        {
            json["sortOrder"] = record.SortOrder;
        }

        json["name"] = record.Name;
        Add(json, "shortDescription", record.ShortDescription);
        json["aliases"] = new JsonArray([.. record.Aliases.Select(a => (JsonNode?)a)]);
        Add(json, "typeCode", record.TypeCode);
        Add(json, "classCode", record.ClassCode);
        Add(json, "ownerName", record.OwnerName);
        Add(json, "ownerEmail", record.OwnerEmail);
        json["template"] = new JsonObject { ["id"] = record.TemplateId, ["name"] = record.TemplateName, ["version"] = record.TemplateVersion };
        json["values"] = record.Values.DeepClone();
        json["extraSections"] = JsonSerializer.SerializeToNode(record.ExtraSections, VitalsJson.Options);
        json["extraFields"] = JsonSerializer.SerializeToNode(record.ExtraFields, VitalsJson.Options);
        Add(json, "lastReviewedAt", record.LastReviewedAt);
        Add(json, "lastReviewedBy", record.LastReviewedBy);
        json["nextReviewDue"] = record.NextReviewDue.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        json["isArchived"] = record.IsArchived;
        json["createdAt"] = record.CreatedAt;
        json["createdBy"] = record.CreatedBy;
        json["updatedAt"] = record.UpdatedAt;
        json["updatedBy"] = record.UpdatedBy;
        return json;
    }

    private static JsonObject Knowledge(ExportedKnowledgeEntry entry)
    {
        var json = new JsonObject
        {
            ["id"] = entry.Id,
            ["number"] = entry.Number,
            ["displayNumber"] = entry.DisplayNumber,
            ["recordId"] = entry.RecordId,
            ["title"] = entry.Title,
        };
        Add(json, "symptoms", entry.Symptoms);
        Add(json, "cause", entry.Cause);
        json["solution"] = entry.Solution;
        json["tags"] = new JsonArray([.. entry.Tags.Select(t => (JsonNode?)t)]);
        json["createdAt"] = entry.CreatedAt;
        json["createdBy"] = entry.CreatedBy;
        json["updatedAt"] = entry.UpdatedAt;
        json["updatedBy"] = entry.UpdatedBy;
        return json;
    }

    private static JsonObject Link(ExportedLink link)
    {
        var json = new JsonObject
        {
            ["id"] = link.Id,
            ["fromRecordId"] = link.FromRecordId,
            ["toRecordId"] = link.ToRecordId,
            ["linkTypeCode"] = link.LinkTypeCode,
        };
        Add(json, "note", link.Note);
        return json;
    }

    private static JsonObject Attachment(ExportAttachment attachment) => new()
    {
        ["id"] = attachment.Id,
        ["recordId"] = attachment.RecordId,
        ["fileName"] = attachment.FileName,
        ["contentType"] = attachment.ContentType,
        ["sizeBytes"] = attachment.SizeBytes,
        ["sha256"] = attachment.Sha256,
        ["uploadedAt"] = attachment.UploadedAt,
        ["uploadedBy"] = attachment.UploadedBy,
    };

    private static void Add<T>(JsonObject json, string name, T? value)
    {
        if (value is not null)
        {
            json[name] = JsonValue.Create(value);
        }
    }
}
~~~~

Create `src/Vitals.Export/Json/vitals.export.v1.schema.json`:

~~~~json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "$id": "urn:vitals:export:v1",
  "title": "VITALS export, version 1",
  "description": "A system or component exported from VITALS as JSON (schema id vitals.export/v1), written from the stored record. Secret values are never included: a secret says only whether a value is stored (hasStoredValue). Attachments are metadata with their SHA-256; file contents are never included. A change to this format is a new version.",
  "type": "object",
  "additionalProperties": false,
  "required": ["schema", "exportedAt", "exportedBy", "options", "containsSensitive", "record", "links"],
  "properties": {
    "schema": { "enum": ["vitals.export/v1"] },
    "exportedAt": { "$ref": "#/definitions/dateTime" },
    "exportedBy": { "type": "string" },
    "options": {
      "type": "object",
      "additionalProperties": false,
      "required": ["format", "includeComponents", "includeKnowledge", "includeAttachments", "includeSensitive"],
      "properties": {
        "format": { "enum": ["json"] },
        "includeComponents": { "type": "boolean" },
        "includeKnowledge": { "type": "boolean" },
        "includeAttachments": { "type": "boolean" },
        "includeSensitive": { "type": "boolean" }
      }
    },
    "containsSensitive": { "type": "boolean", "description": "True when secrets and certificates are included (metadata only)." },
    "record": { "$ref": "#/definitions/record" },
    "components": { "type": "array", "items": { "$ref": "#/definitions/record" }, "description": "A system's components, when chosen: each top-level component, then its own components." },
    "knowledgeEntries": { "type": "array", "items": { "$ref": "#/definitions/knowledgeEntry" }, "description": "Newest first, including those on the system's components." },
    "links": { "type": "array", "items": { "$ref": "#/definitions/link" } },
    "attachments": { "type": "array", "items": { "$ref": "#/definitions/attachment" } }
  },
  "definitions": {
    "uuid": { "type": "string", "pattern": "^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$" },
    "dateTime": { "type": "string", "pattern": "^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}(\\.\\d+)?Z$" },
    "date": { "type": "string", "pattern": "^\\d{4}-\\d{2}-\\d{2}$" },
    "record": {
      "type": "object",
      "additionalProperties": false,
      "required": ["id", "kind", "name", "aliases", "template", "values", "extraSections", "extraFields", "nextReviewDue", "isArchived", "createdAt", "createdBy", "updatedAt", "updatedBy"],
      "properties": {
        "id": { "$ref": "#/definitions/uuid" },
        "kind": { "enum": ["system", "component"] },
        "systemId": { "$ref": "#/definitions/uuid" },
        "parentComponentId": { "$ref": "#/definitions/uuid" },
        "sortOrder": { "type": "integer" },
        "name": { "type": "string" },
        "shortDescription": { "type": "string" },
        "aliases": { "type": "array", "items": { "type": "string" } },
        "typeCode": { "type": "string" },
        "classCode": { "type": "string" },
        "ownerName": { "type": "string" },
        "ownerEmail": { "type": "string" },
        "template": {
          "type": "object",
          "additionalProperties": false,
          "required": ["id", "name", "version"],
          "properties": {
            "id": { "$ref": "#/definitions/uuid" },
            "name": { "type": "string" },
            "version": { "type": "integer", "minimum": 1 }
          }
        },
        "values": { "type": "object", "description": "The record document's values by field key, as stored (spec 1 section 4.3), each secret with hasStoredValue." },
        "extraSections": { "type": "array", "items": { "$ref": "#/definitions/sectionDefinition" } },
        "extraFields": { "type": "array", "items": { "$ref": "#/definitions/fieldDefinition" } },
        "lastReviewedAt": { "$ref": "#/definitions/dateTime" },
        "lastReviewedBy": { "type": "string" },
        "nextReviewDue": { "$ref": "#/definitions/date" },
        "isArchived": { "type": "boolean" },
        "createdAt": { "$ref": "#/definitions/dateTime" },
        "createdBy": { "type": "string" },
        "updatedAt": { "$ref": "#/definitions/dateTime" },
        "updatedBy": { "type": "string" }
      }
    },
    "sectionDefinition": {
      "type": "object",
      "required": ["key", "title"],
      "properties": {
        "key": { "type": "string" },
        "title": { "type": "string" },
        "order": { "type": "integer" }
      }
    },
    "fieldDefinition": {
      "type": "object",
      "required": ["key", "section", "label", "type"],
      "properties": {
        "key": { "type": "string" },
        "section": { "type": "string" },
        "label": { "type": "string" },
        "type": { "type": "string" },
        "settings": { "type": "object" },
        "help": { "type": "string" },
        "required": { "type": "boolean" },
        "order": { "type": "integer" },
        "pinned": { "type": "boolean" }
      }
    },
    "knowledgeEntry": {
      "type": "object",
      "additionalProperties": false,
      "required": ["id", "number", "displayNumber", "recordId", "title", "solution", "tags", "createdAt", "createdBy", "updatedAt", "updatedBy"],
      "properties": {
        "id": { "$ref": "#/definitions/uuid" },
        "number": { "type": "integer", "minimum": 1 },
        "displayNumber": { "type": "string", "pattern": "^KB-\\d{4,}$" },
        "recordId": { "$ref": "#/definitions/uuid" },
        "title": { "type": "string" },
        "symptoms": { "type": "string", "description": "Rich text: the sanitized HTML subset of spec 1 section 4.4." },
        "cause": { "type": "string" },
        "solution": { "type": "string" },
        "tags": { "type": "array", "items": { "type": "string" } },
        "createdAt": { "$ref": "#/definitions/dateTime" },
        "createdBy": { "type": "string" },
        "updatedAt": { "$ref": "#/definitions/dateTime" },
        "updatedBy": { "type": "string" }
      }
    },
    "link": {
      "type": "object",
      "additionalProperties": false,
      "required": ["id", "fromRecordId", "toRecordId", "linkTypeCode"],
      "properties": {
        "id": { "$ref": "#/definitions/uuid" },
        "fromRecordId": { "$ref": "#/definitions/uuid" },
        "toRecordId": { "$ref": "#/definitions/uuid" },
        "linkTypeCode": { "type": "string" },
        "note": { "type": "string" }
      }
    },
    "attachment": {
      "type": "object",
      "additionalProperties": false,
      "required": ["id", "recordId", "fileName", "contentType", "sizeBytes", "sha256", "uploadedAt", "uploadedBy"],
      "properties": {
        "id": { "$ref": "#/definitions/uuid" },
        "recordId": { "$ref": "#/definitions/uuid" },
        "fileName": { "type": "string" },
        "contentType": { "type": "string" },
        "sizeBytes": { "type": "integer", "minimum": 0 },
        "sha256": { "type": "string", "pattern": "^[0-9a-f]{64}$" },
        "uploadedAt": { "$ref": "#/definitions/dateTime" },
        "uploadedBy": { "type": "string" }
      }
    }
  }
}
~~~~

- [ ] **Step 5: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Export.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    31, Skipped:     0, Total:    31
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add Directory.Packages.props Vitals.slnx src/Vitals.Export/Vitals.Export.csproj src/Vitals.Export/ExportTheme.cs src/Vitals.Export/ExportFileNames.cs src/Vitals.Export/ExportRenderer.cs
git add src/Vitals.Export/Json/JsonExporter.cs src/Vitals.Export/Json/vitals.export.v1.schema.json
git add tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj tests/Vitals.Export.Tests/Support/SampleExports.cs tests/Vitals.Export.Tests/JsonExporterTests.cs tests/Vitals.Export.Tests/ExportFileNamesTests.cs tests/Vitals.Export.Tests/ExportThemeTests.cs
git commit -m "feat(export): the Vitals.Export project, and the JSON export with its v1 schema

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 5: The Markdown export

Decisions 4, 5, 8 and 12. Markdown in the order and with the headings of every format, every piece of text escaped,
rich text as Markdown's own headings, lists, links, code, bold and italic; with attachments, a `.zip` of the `.md`
and an `attachments/` folder. `ExportWording` holds the sentences HTML says the same way. The golden files are the
Markdown of Harbor HR (with sensitive fields) and SQLCLUS01 (without).

**Files:**
- Create: `src/Vitals.Export/ExportWording.cs`, `src/Vitals.Export/Markdown/MarkdownText.cs`, `src/Vitals.Export/Markdown/MarkdownRenderer.cs`, `tests/Vitals.Export.Tests/Support/Golden.cs`, `tests/Vitals.Export.Tests/Golden/harbor-hr.md`, `tests/Vitals.Export.Tests/Golden/sqlclus01.md`
- Modify: `src/Vitals.Export/ExportRenderer.cs`
- Test: `tests/Vitals.Export.Tests/MarkdownTextTests.cs`, `tests/Vitals.Export.Tests/MarkdownRendererTests.cs`

- [ ] **Step 1: Write the failing tests and the golden files**

Create `tests/Vitals.Export.Tests/Support/Golden.cs`:

~~~~csharp
using System.Runtime.CompilerServices;

namespace Vitals.Export.Tests.Support;

/// <summary>
/// Golden files (sub-project 3 spec 6): an export of the sample data compared with the file kept in
/// <c>tests/Vitals.Export.Tests/Golden/</c>. When a change to an export is meant, regenerate them and review the diff:
/// <c>VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden</c>.
/// </summary>
internal static class Golden
{
    public const string UpdateVariable = "VITALS_UPDATE_GOLDEN";

    public static void Matches(string fileName, string actual)
    {
        var path = Path.Combine(Path.GetDirectoryName(Here())!, "..", "Golden", fileName);
        var text = actual.ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(path, text);
            return;
        }

        Assert.True(File.Exists(path), $"{fileName} is missing. Run the golden tests with {UpdateVariable}=1 to write it, then review it.");
        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        if (expected != text)
        {
            var at = Enumerable.Range(0, Math.Min(expected.Length, text.Length)).FirstOrDefault(i => expected[i] != text[i], Math.Min(expected.Length, text.Length));
            var line = expected[..Math.Min(at, expected.Length)].Count(c => c == '\n') + 1;
            Assert.Fail($"{fileName} differs from the export at line {line}:\n  golden: {Excerpt(expected, at)}\n  export: {Excerpt(text, at)}\nIf the change is meant, run the golden tests with {UpdateVariable}=1 and review the diff.");
        }
    }

    /// <summary>This file's path in the source tree, so the golden files are found and written there.</summary>
    private static string Here([CallerFilePath] string path = "") => path;

    private static string Excerpt(string text, int at) => text.Substring(Math.Max(0, at - 40), Math.Min(120, text.Length - Math.Max(0, at - 40))).ReplaceLineEndings("⏎");
}
~~~~

Create `tests/Vitals.Export.Tests/MarkdownTextTests.cs`:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Markdown;

namespace Vitals.Export.Tests;

/// <summary>Text that isn't rich text is escaped in Markdown (sub-project 3 spec 5).</summary>
public class MarkdownTextTests
{
    [Theory]
    [InlineData("svc_harbor_sftp", "svc\\_harbor\\_sftp")]
    [InlineData("**bold** and `code`", "\\*\\*bold\\*\\* and \\`code\\`")]
    [InlineData("[click](javascript:alert(1))", "\\[click\\](javascript:alert(1))")]
    [InlineData("<img src=x onerror=alert(1)>", "\\<img src=x onerror=alert(1)\\>")]
    [InlineData("a | b", "a \\| b")]
    [InlineData("![x](https://evil.example/t.png)", "\\!\\[x\\](https://evil.example/t.png)")]
    [InlineData("&lt; ~~gone~~ $x$", "\\&lt; \\~\\~gone\\~\\~ \\$x\\$")]
    [InlineData("C# 12", "C\\# 12")]
    [InlineData("hrapp-p01.corp.riverton.example", "hrapp-p01.corp.riverton.example")]
    public void Specials_are_escaped_anywhere(string text, string expected) => Assert.Equal(expected, MarkdownText.Escape(text));

    [Theory]
    [InlineData("# Not a heading", "\\# Not a heading")]
    [InlineData("- not a list", "\\- not a list")]
    [InlineData("+ not a list", "\\+ not a list")]
    [InlineData("2026. A year", "2026\\. A year")]
    [InlineData("1) first", "1\\) first")]
    [InlineData("    not code", "not code")]
    [InlineData("=====", "\\=====")]
    [InlineData("> quote", "\\> quote")]
    public void Line_starts_cannot_become_markup(string text, string expected) => Assert.Equal(expected, MarkdownText.Escape(text, lineStart: true));

    [Theory]
    [InlineData("w32tm /resync", "`w32tm /resync`")]
    [InlineData("a`b", "``a`b``")]
    [InlineData("`edge`", "`` `edge` ``")]
    public void Code_spans_hold_any_text(string text, string expected) => Assert.Equal(expected, MarkdownText.Code(text));

    [Fact]
    public void Runs_become_markdown_and_links_keep_their_checked_address()
    {
        var text = MarkdownText.Inlines(
        [
            new TextRun("Run "),
            new TextRun("Test-NetConnection", TextStyle.Code),
            new TextRun(" now ", TextStyle.Bold),
            LineBreak.Instance,
            new TextRun("- then "),
            new LinkRun("https://status.northwind.example/a(b)", "status page"),
        ]);

        Assert.Equal("Run `Test-NetConnection` **now** \\\n\\- then [status page](https://status.northwind.example/a%28b%29)", text);
    }

    [Fact]
    public void In_a_table_a_line_break_is_br_and_pipes_never_split_a_cell()
    {
        Assert.Equal("**Dana**<br>a\\|b `x\\|y`", MarkdownText.Inlines([new TextRun("Dana", TextStyle.Bold), LineBreak.Instance, new TextRun("a|b "), new TextRun("x|y", TextStyle.Mono)], inTable: true));
    }
}
~~~~

Create `tests/Vitals.Export.Tests/MarkdownRendererTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Markdown;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The Markdown export (sub-project 3 spec 3a, 6), with golden files for Harbor HR and SQLCLUS01.</summary>
public sealed class MarkdownRendererTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private static ExportDocument Document(IReadOnlyList<ExportSection> sections, ExportOptions? options = null) => new(
        new ExportTitle { IsSystem = true, Name = "Test system", TemplateName = "Vended System", TemplateVersion = 1, NextReviewDue = new DateOnly(2027, 1, 1) },
        new ExportFacts(At, "Marcus Lee", options ?? new ExportOptions(ExportFormat.Markdown), At, "Dana Whitfield"),
        sections);

    [Fact]
    public async Task Golden_harbor_hr_with_sensitive_fields()
    {
        var bundle = await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown, IncludeSensitive: true));

        Golden.Matches("harbor-hr.md", MarkdownRenderer.Text(bundle.Document));
    }

    [Fact]
    public async Task Golden_sqlclus01()
    {
        var bundle = await samples.BuildAsync(SampleData.SqlClus01, new ExportOptions(ExportFormat.Markdown));

        Golden.Matches("sqlclus01.md", MarkdownRenderer.Text(bundle.Document));
    }

    [Fact]
    public async Task With_attachments_it_is_a_zip_of_the_markdown_and_an_attachments_folder()
    {
        var file = MarkdownRenderer.Render((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown))).Document);

        Assert.Equal(("Harbor-HR-2026-10-03.zip", "application/zip"), (file.FileName, file.ContentType));
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        Assert.Equal(["Harbor-HR-2026-10-03.md", "attachments/harbor-architecture.png"], zip.Entries.Select(e => e.FullName));
        using var markdown = new StreamReader(zip.Entries[0].Open(), Encoding.UTF8);
        Assert.Contains("![harbor-architecture.png](attachments/harbor-architecture.png)", await markdown.ReadToEndAsync(), StringComparison.Ordinal);
        Assert.Equal(2039, zip.Entries[1].Length);
    }

    [Fact]
    public async Task Without_attachments_it_is_one_markdown_file()
    {
        var file = MarkdownRenderer.Render((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown, IncludeAttachments: false))).Document);

        Assert.Equal(("Harbor-HR-2026-10-03.md", "text/markdown; charset=utf-8"), (file.FileName, file.ContentType));
        Assert.DoesNotContain("## Attachments", Encoding.UTF8.GetString(file.Content), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_secret_value_is_in_the_markdown_or_its_zip(bool includeSensitive)
    {
        var file = MarkdownRenderer.Render((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Markdown, IncludeSensitive: includeSensitive))).Document);

        using var zip = new ZipArchive(new MemoryStream(file.Content));
        foreach (var entry in zip.Entries)
        {
            using var reader = new StreamReader(entry.Open(), Encoding.Latin1);
            Assert.DoesNotContain(SampleData.SftpSecretValue, await reader.ReadToEndAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Sensitive_exports_say_so_at_the_top_and_others_say_what_was_left_out()
    {
        var sensitive = MarkdownRenderer.Text(Document([], new ExportOptions(ExportFormat.Markdown, IncludeSensitive: true)));
        var left = MarkdownRenderer.Text(Document([new ExportSection(ExportAnchors.LeftOut, "Certificates and secrets", []) { IsLeftOut = true }]) with { SensitiveLeftOut = true });

        Assert.Contains("> **Contains sensitive fields: secrets and certificates (metadata only)**", sensitive, StringComparison.Ordinal);
        Assert.True(sensitive.IndexOf("Contains sensitive", StringComparison.Ordinal) < sensitive.IndexOf("**Contents:**", StringComparison.Ordinal));
        Assert.Contains("> **Certificates and secrets were left out of this export.** Their details are in VITALS, on Test system’s page.", left, StringComparison.Ordinal);
        Assert.Contains("*Certificates and secrets left out*", left, StringComparison.Ordinal);
        Assert.DoesNotContain("Contains sensitive", left, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_from_the_record_never_becomes_markup()
    {
        var hostile = "<script>alert(1)</script> [x](javascript:alert(1)) # heading";
        var text = MarkdownRenderer.Text(Document(
        [
            new ExportSection("sec-a", "Notes ## <b>", [new KeyValueBlock([new KeyValueRow("Label **", [new ParagraphBlock([new TextRun(hostile)])])])]),
        ]) with { Title = new ExportTitle { IsSystem = true, Name = "# Evil | name", TemplateName = "T", TemplateVersion = 1, NextReviewDue = new DateOnly(2027, 1, 1), ShortDescription = "- item" } });

        Assert.Contains("# \\# Evil \\| name", text, StringComparison.Ordinal);
        Assert.Contains("## Notes \\#\\# \\<b\\>", text, StringComparison.Ordinal);
        Assert.Contains("**Label \\*\\*:** \\<script\\>alert(1)\\</script\\> \\[x\\](javascript:alert(1)) \\# heading", text, StringComparison.Ordinal);
        Assert.Contains("\n\\- item\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Rich_text_becomes_markdown_headings_lists_links_and_code()
    {
        var blocks = RichTextBlocks.Convert(
            "<h3>Restore</h3><ol><li>Tell <strong>Payroll</strong>.</li><li>Run <code>DBCC CHECKDB</code>.</li></ol><pre><code>restore --all\n</code></pre><p><a href=\"https://status.northwind.example\">status</a> <em>now</em></p>",
            ExportContext.For(new DateOnly(2026, 10, 3)));
        var text = MarkdownRenderer.Text(Document([new ExportSection("sec-a", "Restore procedure", blocks)]));

        Assert.Contains("##### Restore\n\n1. Tell **Payroll**.\n2. Run `DBCC CHECKDB`.\n\n```\nrestore --all\n```\n\n[status](https://status.northwind.example/) *now*", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_code_block_cannot_be_closed_by_its_own_text()
    {
        var text = MarkdownRenderer.Text(Document([new ExportSection("sec-a", "Notes", [new CodeBlock("x\n   ```\n<img src=x onerror=alert(1)>\n````")])]));

        Assert.Contains("`````\nx\n   ```\n<img src=x onerror=alert(1)>\n````\n`````", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_files_with_one_name_get_their_own_paths_in_the_zip()
    {
        ExportAttachment File(string name) => new(Guid.CreateVersion7(), name, "image/png", 3, new string('a', 64), At, "Dana Whitfield") { Content = [1, 2, 3] };
        var document = Document([new ExportSection(ExportAnchors.Attachments, "Attachments", [new FileListBlock([File("a.png"), File("A.png"), File("a b.png")])])]);

        using var zip = new ZipArchive(new MemoryStream(MarkdownRenderer.Render(document).Content));

        Assert.Equal(["Test-system-2026-10-03.md", "attachments/a.png", "attachments/A-2.png", "attachments/a-b.png"], zip.Entries.Select(e => e.FullName));
    }

    [Fact]
    public void Zip_paths_are_safe_and_unique()
    {
        Assert.Equal("report.pdf", MarkdownRenderer.SafeName(new string('a', 0) + "report.pdf"));
        Assert.True(MarkdownRenderer.SafeName(new string('a', 90) + "." + new string('b', 120)).Length <= 100);
        Assert.Equal("etc-passwd", MarkdownRenderer.SafeName("../../etc/passwd"));
        Assert.Equal("my-file--1-.png", MarkdownRenderer.SafeName("my file (1).png"));
        Assert.Equal("file", MarkdownRenderer.SafeName("..."));
    }
}
~~~~

Create `tests/Vitals.Export.Tests/Golden/harbor-hr.md`:

~~~~markdown
# Harbor HR

*System record · Vended System template v1 · Exported Oct 3, 2026 at 14:32 UTC*

Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.

- **Also known as:** HRIS, Harbor, the HR system
- **Class:** A, 90-day review
- **ServiceNow CI:** `CI0004127` · Harbor HR Production
- **Type:** Vended
- **Owner:** Dana Whitfield · dana.whitfield@riverton.example
- **Template:** Vended System (v1)
- **Last reviewed:** Aug 23, 2026 by Dana Whitfield, 41 days before this export
- **Next review due:** Nov 21, 2026 · Class A: every 90 days
- **In this file:** Components, knowledge entries, attachments, sensitive fields (metadata only)

> **Contains sensitive fields: secrets and certificates (metadata only)**\
> Their names, where they’re used, vault locations, owners and expiry dates are included. Secret values never leave VITALS: each secret says “Value stored in VITALS” or “No value stored”. Keep this file where only the people who need it can read it.

**Contents:** Overview · Environments · Support contacts · Vendor · License and contract · Certificates and secrets · Operations · Components · Common problems and solutions · Links · Attachments

## Overview

Northwind hosts the application. Riverton runs the SAML sign-in connector, the nightly roster sync from the ERP, and the payroll export feed to the bank.

Most outages that are “ours” involve one of these three components. Vendor-side outages are posted at status.northwind.example.

## Environments

*5 servers*

| Host | IP | Role | URL |
| --- | --- | --- | --- |
| **Production** · 3 servers |   |   |   |
| `hrapp-p01.corp.riverton.example` | `10.20.4.11` | App / SAML connector | [harbor.riverton.example](https://harbor.riverton.example/) |
| `hrapp-p02.corp.riverton.example` | `10.20.4.12` | App / roster sync | None |
| `hrsql-p01.corp.riverton.example` | `10.20.6.30` | Database (export staging) | None |
| **Integration** · 1 server |   |   |   |
| `hrapp-i01.corp.riverton.example` | `10.30.4.11` | All roles | [harbor-int.riverton.example](https://harbor-int.riverton.example/) |
| **Development** · 1 server |   |   |   |
| `hrapp-d01.corp.riverton.example` | `10.40.4.11` | All roles | None |

## Support contacts

| Name | Role | Phone | Email or portal |
| --- | --- | --- | --- |
| **Dana Whitfield**<br>Internal | System owner | `x4412` | [dana.whitfield@riverton.example](mailto:dana.whitfield@riverton.example) |
| **HRIS Team**<br>Internal | Primary support (team) | `x4400` | [hris@riverton.example](mailto:hris@riverton.example) |
| **Priya Raman**<br>Internal | Payroll lead (business) | `x4471` | [priya.raman@riverton.example](mailto:priya.raman@riverton.example) |
| **Northwind Support Desk**<br>External | Vendor support | `1-800-555-0142` | [support.northwind.example](https://support.northwind.example/) |

## Vendor

**Vendor name:** Northwind Cloud Systems

**Support portal:** [support.northwind.example](https://support.northwind.example/)

**Contract number:** NW-22-0193

**Renewal date:** Jun 30, 2027

**Escalation notes:** Tier 2 through the support portal, then the account manager, Chris Delgado.

## License and contract

**License count:** 2,100

**License model:** Named users, annual subscription

## Certificates and secrets

*Metadata only*

### Certificate: harbor.riverton.example

**Expires in 12 d**

**Issuer:** Sectigo RSA OV

**Thumbprint:** `9F:3A:61:0B:7E:44:D2:19:8C:5A:E3:27:B0:6F:91:D4:3E:88:2A:C1`

**Installed on:** `vip-harbor-443`

**Expires:** Oct 15, 2026 · *12 days after this export*

**Renewal:** Request through the PKI form. The F5 team installs it on the virtual server vip-harbor-443.

### Secret: Northwind API client secret

**Used by:** Nightly roster sync

**Location:** `kv/apps/harbor/northwind-api`

**Owner:** Dana Whitfield

**Expires:** Feb 14, 2027

**Value:** No value stored

## Operations

*Added to this record*

**Maintenance window:** Sundays 02:00–04:00 Central (vendor-managed)

## Components

*3 components*

### Nightly roster sync

*Component of Harbor HR · Scheduled Job template v1 · Scheduled Job · Developed*

Copies new hires, transfers and leavers from the ERP into Harbor HR every night.

#### Overview

Reads employee records from Riverton ERP and sends the changes to Harbor HR through the Northwind API.

#### Job

**Schedule:** Nightly at 23:00

**Host:** `hrapp-p02.corp.riverton.example`

**Run account:** svc\_harbor\_roster

**Failure handling:** The job emails the HRIS Team when it fails. Re-run it from the job console once the ERP is reachable; it picks up every change since the last good run.

### Payroll export feed

*Component of Harbor HR · Interface template v1 · Interface · Developed*

Sends the payroll file from Harbor HR to the bank every night.

#### Overview

Exports the closed payroll from the staging database and sends it to the bank over SFTP. The bank expects the file by 03:00.

#### Environments

| Host | IP | Role |
| --- | --- | --- |
| **Production** · 1 server |   |   |
| `hrsql-p01.corp.riverton.example` | `10.20.6.30` | Export staging |

#### Interface

**Direction:** Outbound

**Protocol:** SFTP

**Endpoint host:** `sftp.northwind.example`

**Schedule:** Nightly at 01:30

**Transfer settings:**

Transfer method: SFTP to sftp.northwind.example, 30 s timeout.

The outbound firewall rule RIV-HR-SFTP on fw-edge-02 allows port 22.

#### Certificates and secrets

##### Secret: svc\_harbor\_sftp

**Expires in 28 d**

**Used by:** Payroll export feed

**Location:** `kv/apps/harbor/sftp`

**Owner:** Dana Whitfield

**Expires:** Oct 31, 2026 · *28 days after this export*

**Value:** Value stored in VITALS

#### Links

| Link | Record | Note |
| --- | --- | --- |
| Depends on | **Payroll database**<br>Database on SQLCLUS01 | Reads the closed payroll every night at 01:30. |

### SAML sign-in connector

*Component of Harbor HR · Integration template v1 · Integration · Vended*

Signs county staff in to Harbor HR with their network accounts.

#### Overview

Northwind's SAML connector, installed on hrapp-p01. It trusts the county's sign-in service and passes the user on to Harbor HR.

#### Integration

**Integrated product:** Riverton sign-in (Active Directory)

**Protocol:** SAML

**Endpoint URL:** Assertion consumer service\
[`https://harbor.riverton.example/saml/acs`](https://harbor.riverton.example/saml/acs)

**Configuration notes:** The connector rejects sign-ins when the server clock is more than 2 seconds off. See KB-0027.

## Common problems and solutions

*6 entries, newest first*

### KB-0031 Payroll export fails with SFTP timeout

*Payroll export feed · Sep 12, 2026 · Marcus Lee · Tags: sftp, firewall*

**Symptoms:** The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file.

**Cause:** A firmware update on fw-edge-02 reset the outbound rule RIV-HR-SFTP.

**Solution:** Re-apply rule RIV-HR-SFTP, then run `Test-NetConnection sftp.northwind.example -Port 22` and re-run the export from the job console.

### KB-0027 Users stuck in a “Session expired” loop after sign-in

*SAML sign-in connector · Aug 2, 2026 · Dana Whitfield · Tags: saml, sign-in*

**Symptoms:** Users sign in, see Harbor HR for a moment, and land back on the sign-in page with “Session expired”.

**Cause:** Clock drift on hrapp-p01.

**Solution:** Run `w32tm /resync` on hrapp-p01 and confirm the offset is under 2 seconds.

### KB-0024 Timecards missing for new hires

*Nightly roster sync · Jun 20, 2026 · Dana Whitfield · Tags: roster, payroll*

**Symptoms:** A new hire can sign in but has no timecard.

**Cause:** The ERP record has a blank cost center, so the sync skips it.

**Solution:** Ask Payroll to fill the cost center; the next sync picks it up.

### KB-0019 Benefits page loads blank in Edge

*Apr 8, 2026 · Marcus Lee · Tags: browser*

**Symptoms:** The Benefits page shows an empty frame in Microsoft Edge.

**Cause:** Stale site data after a vendor release.

**Solution:** Clear site data for harbor.riverton.example.

### KB-0012 Pay stubs show the prior period

*Jan 15, 2026 · Dana Whitfield · Tags: vendor*

**Cause:** A vendor cache.

**Solution:** Open a Northwind ticket and reference “cache flush”.

### KB-0008 Open enrollment cutover checklist

*Nov 3, 2025 · Dana Whitfield · Tags: checklist*

**Solution:**

1. Confirm the new plan year with Benefits.
2. Freeze benefit changes in Harbor HR at 17:00 on the last day.
3. Ask Northwind to run the cutover job.
4. Check five employees' elections the next morning.

## Links

| Link | Record | Note |
| --- | --- | --- |
| Depends on | **Payroll database**<br>Database on SQLCLUS01 | Pay runs, pay history and deductions live here. |
| Depends on | **Riverton ERP**<br>System · Vended · class C | The nightly roster sync reads employee records from the ERP. |
| Integrates with | **Active Directory**<br>System · Vended · class C | Staff sign in through the SAML sign-in connector. |
| Replaces | **PeopleTrack**<br>System · archived | Retired 2022. |

## Attachments

*1 file in attachments/*

![harbor-architecture.png](attachments/harbor-architecture.png)

`harbor-architecture.png` · PNG image · 2 KB · Added Oct 3, 2026 by Marcus Lee

---

**Export record** · vitals.export/v1

- **Exported:** Oct 3, 2026 at 14:32 UTC
- **By:** Marcus Lee
- **Format:** Markdown, in a .zip with its attachments
- **Included:** Components, knowledge entries, attachments, sensitive fields (metadata only)
- **Record last changed:** Oct 3, 2026 by Marcus Lee

A copy of Harbor HR as it was when it was exported. The record in VITALS is the one to trust; it may have changed since.
~~~~

Create `tests/Vitals.Export.Tests/Golden/sqlclus01.md`:

~~~~markdown
# SQLCLUS01

*System record · Database server template v1 · Exported Oct 3, 2026 at 14:32 UTC*

Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants.

- **Also known as:** Production SQL cluster
- **Class:** A, 90-day review
- **Clustered:** Yes
- **Generic host name:** `sqlclus01.corp.riverton.example`
- **Type:** Infrastructure
- **Owner:** Nadia Kerr · nadia.kerr@riverton.example
- **Template:** Database server (v1)
- **Last reviewed:** Sep 8, 2026 by Nadia Kerr, 25 days before this export
- **Next review due:** Dec 7, 2026 · Class A: every 90 days
- **In this file:** Components, knowledge entries, attachments. Sensitive fields left out.

**Contents:** Overview · Database server · Environments · Support contacts · Components · Common problems and solutions · Links · *Certificates and secrets left out*

## Overview

Applications connect to the generic host name `sqlclus01.corp.riverton.example` or one of its DNS aliases, never to a node, so a failover doesn’t change their connection strings.

Patching: one node at a time on the second Sunday of the month, after failing the databases over to the other node.

## Database server

**DNS aliases:** `sqlprod.corp.riverton.example`\
`payroll-db.corp.riverton.example`

**Engine and version:** SQL Server 2022 Enterprise, CU 14

**Instances:**

| Instance | Port |
| --- | --- |
| MSSQLSERVER | 1433 |
| REPORTING | 14333 |

## Environments

*2 servers*

| Host | DNS aliases | Platform |
| --- | --- | --- |
| **Production** · 2 servers |   |   |
| `sqlclus01-n1.corp.riverton.example` | `hrsql-p02.corp.riverton.example` | Virtual |
| `sqlclus01-n2.corp.riverton.example` |   | Virtual |

## Support contacts

| Name | Role | Phone | Email or portal |
| --- | --- | --- | --- |
| **DBA Team**<br>Internal | Primary support (team) | `x4700` | [dba@riverton.example](mailto:dba@riverton.example) |
| **Nadia Kerr**<br>Internal | Database administrator | `x4721` | [nadia.kerr@riverton.example](mailto:nadia.kerr@riverton.example) |
| **Server Team**<br>Internal | Virtual hosts and storage | `x4650` | [servers@riverton.example](mailto:servers@riverton.example) |

> **Certificates and secrets were left out of this export.** Their details are in VITALS, on SQLCLUS01’s page.

## Components

*1 component*

### Payroll database

*Component of SQLCLUS01 · Database template v1 · Database · Infrastructure*

Pay runs, pay history and deductions for Harbor HR.

#### Database

**Database name:** HarborPayroll

**Instance:** MSSQLSERVER

**Data owner:** **Priya Raman** · Payroll lead\
`x4471` · [priya.raman@riverton.example](mailto:priya.raman@riverton.example)

**Purpose:** Pay runs, pay history and deductions for Harbor HR. The Payroll export feed reads the closed payroll from it every night.

**Backup schedule:** Full nightly at 01:00; log every 15 minutes

**Retention:** Full backups 35 days, log backups 7 days. Year-end copies 7 years.

**Maintenance window:** Second Sunday of the month, 02:00–04:00 Central, with SQLCLUS01’s patching

#### Restore procedure

1. Tell Payroll (Priya Raman, x4471), then pause the Payroll export feed in the job console.
2. Restore the last full backup from `\\bkp01\sql\HarborPayroll` with `NORECOVERY`.
3. Apply the log backups up to the chosen time; the last one `WITH RECOVERY`.
4. Run `DBCC CHECKDB (HarborPayroll)`, and check last night’s pay run totals with Payroll.
5. Resume the export feed.

#### Links

| Link | Record | Note |
| --- | --- | --- |
| Required by | **Harbor HR**<br>System · Vended · class A | Pay runs, pay history and deductions live here. |
| Required by | **Payroll export feed**<br>Interface on Harbor HR | Reads the closed payroll every night at 01:30. |

## Common problems and solutions

*3 entries, newest first*

### KB-0045 Applications lose their connection after a failover

*Sep 21, 2026 · Nadia Kerr · Tags: failover*

**Symptoms:** Right after the cluster fails over, some applications report “A network-related error occurred” for about a minute.

**Cause:** They connect to a node’s own name instead of the generic host name, so they follow the old node.

**Solution:** Change the connection string to `sqlclus01.corp.riverton.example` or one of its DNS aliases, then restart the application.

### KB-0041 Year-end pay run fills the log drive

*Payroll database · Sep 17, 2026 · Nadia Kerr · Tags: year-end, disk*

**Symptoms:** The year-end pay run stops with “The transaction log for database HarborPayroll is full”.

**Cause:** The year-end run writes far more than a normal night, and the log backups can’t keep up.

**Solution:** Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.

### KB-0039 Backups fail on the node that just became active

*Sep 15, 2026 · Nadia Kerr · Tags: backup*

**Symptoms:** The first nightly backup after a failover fails with “Cannot open backup device”.

**Cause:** The backup share’s permissions name each node, and only the old one was added.

**Solution:** Give both nodes’ computer accounts write access to `\\bkp01\sql`, then run the backup job again.

## Links

| Link | Record | Note |
| --- | --- | --- |
| Depends on | **Active Directory**<br>System · Vended · class C | Service accounts and the failover cluster’s sign-in. |

---

**Export record** · vitals.export/v1

- **Exported:** Oct 3, 2026 at 14:32 UTC
- **By:** Marcus Lee
- **Format:** Markdown
- **Included:** Components, knowledge entries, attachments. Sensitive fields left out.
- **Record last changed:** Oct 3, 2026 by Marcus Lee

A copy of SQLCLUS01 as it was when it was exported. The record in VITALS is the one to trust; it may have changed since.
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Markdown' does not exist in the namespace 'Vitals.Export' (are you missing an assembly reference?)
~~~~

- [ ] **Step 3: The shared wording, the escaping and the renderer**

Create `src/Vitals.Export/ExportWording.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Export;

/// <summary>The sentences every format says the same way: the notices, the title block's small print and the export record.</summary>
internal static class ExportWording
{
    public const string SensitiveTitle = "Contains sensitive fields: secrets and certificates (metadata only)";

    public const string LeftOutTitle = "Certificates and secrets were left out of this export.";

    public static string SensitiveText(ExportTheme? theme) =>
        "Their names, where they’re used, vault locations, owners and expiry dates are included. Secret values never leave VITALS: "
        + "each secret says “Value stored in VITALS” or “No value stored”. "
        + (string.IsNullOrWhiteSpace(theme?.OrganizationName) ? "Keep this file where only the people who need it can read it." : $"Keep this file inside {theme.OrganizationName.Trim()}.");

    public static string LeftOutText(ExportDocument document) => $"Their details are in VITALS, on {document.Title.Name}’s page.";

    /// <summary>"A copy of Harbor HR as it was when it was exported…"</summary>
    public static string CopyNote(ExportDocument document) =>
        $"A copy of {document.Title.Name} as it was when it was exported. The record in VITALS is the one to trust; it may have changed since.";

    /// <summary>What the person chose to include, each with whether it is in: the plate's lamps and the export record.</summary>
    public static IReadOnlyList<(string Text, bool On)> InThisFile(ExportDocument document)
    {
        var options = document.Facts.Options;
        var parts = new List<(string, bool)>();
        if (document.Title.IsSystem)
        {
            parts.Add(("Components", options.IncludeComponents));
        }

        parts.Add(("Knowledge entries", options.IncludeKnowledge));
        parts.Add(("Attachments", options.IncludeAttachments));
        parts.Add((options.IncludeSensitive ? "Sensitive fields (metadata only)" : "Sensitive fields left out", options.IncludeSensitive));
        return parts;
    }

    /// <summary>"Components, knowledge entries, attachments. Sensitive fields left out."</summary>
    public static string Included(ExportDocument document)
    {
        var parts = InThisFile(document);
        var included = parts.Where(p => p.On).Select(p => p.Text).ToList();
        var text = included.Count == 0 ? "The record only" : string.Join(", ", included.Select((p, i) => i == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
        return document.Facts.Options.IncludeSensitive ? text : $"{text}. Sensitive fields left out.";
    }

    /// <summary>"90-day review" under the class letter.</summary>
    public static string ReviewCycle(ExportTitle title) => title.ReviewCycleDays is { } days ? $"{days}-day review" : "Review cycle";

    /// <summary>"by Dana Whitfield, 41 days before this export", or that it hasn't been reviewed.</summary>
    public static string LastReviewed(ExportTitle title, DateOnly day) =>
        title.LastReviewedAt is { } at
            ? $"by {title.LastReviewedBy ?? "someone"}, {ExportText.Days(Math.Max(0, day.DayNumber - DateOnly.FromDateTime(at).DayNumber))} before this export"
            : "Not reviewed yet";

    /// <summary>"Class A: every 90 days".</summary>
    public static string NextReviewNote(ExportTitle title) =>
        title.ClassCode is { } code && title.ReviewCycleDays is { } days ? $"Class {code}: every {ExportText.Days(days)}" : string.Empty;

    /// <summary>"System record · Exported Oct 3, 2026".</summary>
    public static string RunningHead(ExportDocument document) => $"{document.Title.KindText} · Exported {ExportText.Day(document.Facts.ExportedAt)}";

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee".</summary>
    public static string ExportedBy(ExportDocument document) => $"Exported {ExportText.Day(document.Facts.ExportedAt)} by {document.Facts.ExportedBy}";

    /// <summary>"Sep 30, 2026 by Marcus Lee".</summary>
    public static string LastChanged(ExportDocument document) => $"{ExportText.Day(document.Facts.RecordUpdatedAt)} by {document.Facts.RecordUpdatedBy}";

    /// <summary>A file's facts: "PDF · 1.2 MB · Added Sep 30, 2026 by Marcus Lee".</summary>
    public static string FileFacts(ExportAttachment file) =>
        $"{ExportImages.Describe(file.FileName, file.ContentType)} · {ExportText.Size(file.SizeBytes)} · Added {ExportText.Day(file.UploadedAt)} by {file.UploadedBy}";

    /// <summary>Where a file is when this export doesn't carry it.</summary>
    public static string NotCarried(ExportAttachment file) => file.OverCap ? "Too large for this file; in VITALS" : "In VITALS, not in this file";

    /// <summary>"Sep 12, 2026 · Marcus Lee".</summary>
    public static string EntryDate(KnowledgeEntryBlock entry) => $"{ExportText.Day(entry.CreatedAt)} · {entry.CreatedBy}";
}
~~~~

Create `src/Vitals.Export/Markdown/MarkdownText.cs`:

~~~~csharp
using System.Text;
using System.Text.RegularExpressions;
using Vitals.Core.Export;

namespace Vitals.Export.Markdown;

/// <summary>
/// Writes text into Markdown so that it reads as the same text, never as markup (sub-project 3 spec 5): every character
/// that can start or end formatting, a link, an image, raw HTML, a table cell, strikethrough or maths is escaped with a
/// backslash, and so is anything that would make the start of a line a heading, a list item, a quote or code. Rich text
/// arrives as blocks whose runs say what they are (bold, a link…), so the only markup in a file is the markup written here.
/// </summary>
internal static partial class MarkdownText
{
    private const string Specials = "\\`*_[]<>|~&!$#";

    /// <summary>Text with every special character escaped; at the start of a line, list and heading markers too.</summary>
    public static string Escape(string text, bool lineStart = false)
    {
        var builder = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (Specials.Contains(c, StringComparison.Ordinal))
            {
                builder.Append('\\');
            }

            builder.Append(c is '\r' or '\n' or '\t' ? ' ' : c);
        }

        var escaped = builder.ToString();
        if (!lineStart)
        {
            return escaped;
        }

        // Leading spaces would make an indented code block; a leading marker a list item, a heading or a setext line.
        escaped = escaped.TrimStart(' ');
        var marker = LineStartMarker().Match(escaped);
        if (!marker.Success)
        {
            return escaped;
        }

        var at = marker.Groups[1].Success ? marker.Groups[1].Index : marker.Groups[2].Index;
        return escaped.Insert(at, "\\");
    }

    /// <summary>A code span that holds <paramref name="text"/> exactly, whatever backticks it contains.</summary>
    public static string Code(string text)
    {
        var flat = text.ReplaceLineEndings(" ");
        var longest = LongestBacktickRun(flat);
        var fence = new string('`', longest + 1);
        var pad = flat.StartsWith('`') || flat.EndsWith('`') || (flat.StartsWith(' ') && flat.EndsWith(' ') && flat.Trim().Length > 0) ? " " : string.Empty;
        return $"{fence}{pad}{flat}{pad}{fence}";
    }

    /// <summary>The longest run of backticks anywhere in <paramref name="text"/>.</summary>
    public static int LongestBacktickRun(string text) => BacktickRuns().Matches(text).Select(m => m.Length).DefaultIfEmpty(0).Max();

    /// <summary>A link target: the address as checked by the export (http, https or mailto), with the characters Markdown reads in a target encoded.</summary>
    public static string Target(string href) =>
        href.Replace(" ", "%20", StringComparison.Ordinal)
            .Replace("(", "%28", StringComparison.Ordinal)
            .Replace(")", "%29", StringComparison.Ordinal)
            .Replace("<", "%3C", StringComparison.Ordinal)
            .Replace(">", "%3E", StringComparison.Ordinal);

    /// <summary>
    /// Inline runs as Markdown. In a table cell a line break is <c>&lt;br&gt;</c> and a pipe inside a code span is
    /// escaped; elsewhere a line break is a backslash at the end of the line.
    /// </summary>
    public static string Inlines(IReadOnlyList<ExportInline> inlines, bool inTable = false)
    {
        var builder = new StringBuilder();
        var lineStart = !inTable;
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case LineBreak:
                    builder.Append(inTable ? "<br>" : "\\\n");
                    lineStart = !inTable;
                    break;
                case TextRun run when run.Text.Length > 0:
                    builder.Append(Styled(run.Text, run.Style, lineStart, inTable));
                    lineStart = false;
                    break;
                case LinkRun link:
                    var text = (link.Style & (TextStyle.Mono | TextStyle.Code)) != 0 ? Code(link.Text) : Escape(link.Text);
                    builder.Append('[').Append(inTable ? text.Replace("|", "\\|", StringComparison.Ordinal) : text).Append("](").Append(Target(link.Href)).Append(')');
                    lineStart = false;
                    break;
            }
        }

        return builder.ToString();
    }

    private static string Styled(string text, TextStyle style, bool lineStart, bool inTable)
    {
        string written;
        if ((style & (TextStyle.Code | TextStyle.Mono)) != 0)
        {
            written = Code(text);
            if (inTable)
            {
                written = written.Replace("|", "\\|", StringComparison.Ordinal);
            }
        }
        else
        {
            written = Escape(text, lineStart);
        }

        if ((style & TextStyle.Italic) != 0)
        {
            written = Wrap(written, "*");
        }

        if ((style & TextStyle.Bold) != 0)
        {
            written = Wrap(written, "**");
        }

        return written;
    }

    /// <summary>Emphasis around the text, with white space kept outside the markers (Markdown ignores markers next to it).</summary>
    private static string Wrap(string text, string marker)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return text;
        }

        var lead = text[..^text.TrimStart().Length];
        var tail = text[text.TrimEnd().Length..];
        return $"{lead}{marker}{trimmed}{marker}{tail}";
    }

    [GeneratedRegex(@"^(?:([-+=])|\d+([.)]))")]
    private static partial Regex LineStartMarker();

    [GeneratedRegex("`+")]
    private static partial Regex BacktickRuns();
}
~~~~

Create `src/Vitals.Export/Markdown/MarkdownRenderer.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.Markdown;

/// <summary>
/// The Markdown export (sub-project 3 spec 3a): one <c>.md</c> file in the order and with the headings of every format.
/// With attachments included and any file carried, it is a <c>.zip</c> holding the <c>.md</c> and an <c>attachments/</c>
/// folder, and images are referenced relatively. Every piece of text is escaped (<see cref="MarkdownText"/>); rich text
/// arrives as blocks, so its headings, lists, links, code, bold and italic become Markdown's own.
/// </summary>
public static class MarkdownRenderer
{
    public const string ContentType = "text/markdown; charset=utf-8";

    public const string ZipContentType = "application/zip";

    public const string AttachmentsFolder = "attachments/";

    public static RenderedExport Render(ExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var files = Carried(document);
        var mdName = ExportFileNames.For(document.Title.Name, document.Facts.Day, "md");
        var text = new Writer(document, files).Write();
        if (files.Count == 0)
        {
            return new RenderedExport(mdName, ContentType, Encoding.UTF8.GetBytes(text));
        }

        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            var stamp = new DateTimeOffset(DateTime.SpecifyKind(document.Facts.ExportedAt, DateTimeKind.Utc));
            Add(archive, mdName, Encoding.UTF8.GetBytes(text), stamp);
            foreach (var (attachment, path) in files.Values.DistinctBy(f => f.Path))
            {
                Add(archive, path, attachment.Content!, stamp);
            }
        }

        return new RenderedExport(ExportFileNames.For(document.Title.Name, document.Facts.Day, "zip"), ZipContentType, zip.ToArray());
    }

    /// <summary>The Markdown text alone, as it is in the file or in the zip.</summary>
    public static string Text(ExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new Writer(document, Carried(document)).Write();
    }

    private static void Add(ZipArchive archive, string name, byte[] content, DateTimeOffset stamp)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = stamp;
        using var stream = entry.Open();
        stream.Write(content);
    }

    /// <summary>
    /// The files this export carries (attachments chosen and read), each with its path in the zip: the file's name with
    /// only safe characters, made unique, under <see cref="AttachmentsFolder"/>.
    /// </summary>
    private static Dictionary<Guid, (ExportAttachment Attachment, string Path)> Carried(ExportDocument document)
    {
        var result = new Dictionary<Guid, (ExportAttachment, string)>();
        if (!document.Facts.Options.IncludeAttachments)
        {
            return result;
        }

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Attachments(document.Sections.SelectMany(s => s.Blocks)).Where(f => f.Content is not null))
        {
            if (result.ContainsKey(file.Id))
            {
                continue;
            }

            var name = SafeName(file.FileName);
            var stem = Path.GetFileNameWithoutExtension(name);
            var extension = Path.GetExtension(name);
            for (var n = 2; !taken.Add(name); n++)
            {
                name = $"{stem}-{n}{extension}";
            }

            result[file.Id] = (file, AttachmentsFolder + name);
        }

        return result;
    }

    private static IEnumerable<ExportAttachment> Attachments(IEnumerable<ExportBlock> blocks) => blocks.SelectMany(b => b switch
    {
        ImageBlock image => [image.Attachment],
        FileListBlock list => list.Files,
        ComponentBlock component => Attachments(component.Parts.SelectMany(p => p.Blocks)),
        KeyValueBlock kv => Attachments(kv.Rows.SelectMany(r => r.Value)),
        ListBlock list => Attachments(list.Items.SelectMany(i => i)),
        QuoteBlock quote => Attachments(quote.Blocks),
        KnowledgeEntryBlock entry => Attachments(entry.Body.SelectMany(r => r.Value)),
        _ => [],
    });

    /// <summary>Letters, digits, dots, hyphens and underscores; anything else a hyphen. Never empty, never only dots.</summary>
    internal static string SafeName(string fileName)
    {
        var builder = new StringBuilder();
        foreach (var c in fileName)
        {
            builder.Append(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-');
        }

        var name = builder.ToString().Trim('.', '-');
        if (name.Length > 100)
        {
            var extension = Path.GetExtension(name);
            extension = extension.Length > 16 ? string.Empty : extension;
            name = name[..(100 - extension.Length)].TrimEnd('.', '-') + extension;
        }

        return name.Length == 0 ? "file" : name;
    }

    /// <summary>Writes one document. Blank lines separate blocks; headings follow the document's depth.</summary>
    private sealed class Writer(ExportDocument document, Dictionary<Guid, (ExportAttachment Attachment, string Path)> files)
    {
        private readonly StringBuilder _out = new();

        public string Write()
        {
            Title();
            if (document.Facts.ContainsSensitive)
            {
                Paragraph($"> **{MarkdownText.Escape(ExportWording.SensitiveTitle)}**\\\n> {MarkdownText.Escape(ExportWording.SensitiveText(null))}");
            }

            var contents = document.Numbered.Select(s => MarkdownText.Escape(s.Title)).ToList();
            if (document.SensitiveLeftOut)
            {
                contents.Add("*Certificates and secrets left out*");
            }

            Paragraph($"**Contents:** {string.Join(" · ", contents)}");
            foreach (var section in document.Sections)
            {
                Section(section);
            }

            ExportRecord();
            return _out.ToString().TrimEnd('\n') + "\n";
        }

        private void Title()
        {
            var title = document.Title;
            var facts = document.Facts;
            Paragraph($"# {Heading(title.Name)}");
            Paragraph($"*{MarkdownText.Escape($"{title.KindText} · {title.TemplateName} template v{title.TemplateVersion} · Exported {ExportText.Moment(facts.ExportedAt)}")}*");
            if (title.IsArchived)
            {
                Paragraph($"**Archived.** {MarkdownText.Escape("This record is archived in VITALS.")}");
            }

            if (!string.IsNullOrWhiteSpace(title.ShortDescription))
            {
                Paragraph(MarkdownText.Escape(title.ShortDescription, lineStart: true));
            }

            var items = new List<string>();
            if (!title.IsSystem)
            {
                items.Add(Item("Component of", MarkdownText.Escape(title.ParentName is null ? title.SystemName ?? string.Empty : $"{title.ParentName} in {title.SystemName}")));
            }

            if (title.Aliases.Count > 0)
            {
                items.Add(Item("Also known as", MarkdownText.Escape(string.Join(", ", title.Aliases))));
            }

            if (title.ClassCode is not null)
            {
                items.Add(Item("Class", MarkdownText.Escape($"{title.ClassCode}, {ExportWording.ReviewCycle(title)}")));
            }

            items.AddRange(title.Pinned.Select(row => Item(row.Label, OneLine(row))));
            if (title.TypeLabel is not null)
            {
                items.Add(Item("Type", MarkdownText.Escape(title.TypeLabel)));
            }

            if (title.OwnerName is not null)
            {
                items.Add(Item("Owner", MarkdownText.Escape(title.OwnerEmail is null ? title.OwnerName : $"{title.OwnerName} · {title.OwnerEmail}")));
            }

            items.Add(Item("Template", MarkdownText.Escape($"{title.TemplateName} (v{title.TemplateVersion})")));
            items.Add(Item("Last reviewed", MarkdownText.Escape(title.LastReviewedAt is { } at ? $"{ExportText.Day(at)} {ExportWording.LastReviewed(title, facts.Day)}" : ExportWording.LastReviewed(title, facts.Day))));
            var note = ExportWording.NextReviewNote(title);
            items.Add(Item("Next review due", MarkdownText.Escape(note.Length > 0 ? $"{ExportText.Day(title.NextReviewDue)} · {note}" : ExportText.Day(title.NextReviewDue))));
            items.Add(Item("In this file", MarkdownText.Escape(ExportWording.Included(document))));
            Paragraph(string.Join("\n", items));
        }

        private static string Item(string label, string value) => $"- **{MarkdownText.Escape(label)}:** {value}";

        private void Section(ExportSection section)
        {
            if (section.IsLeftOut)
            {
                Paragraph($"> **{MarkdownText.Escape(ExportWording.LeftOutTitle)}** {MarkdownText.Escape(ExportWording.LeftOutText(document))}");
                return;
            }

            Paragraph($"## {Heading(section.Title)}");
            if (section.RecordOnly)
            {
                Paragraph("*Added to this record*");
            }

            if (section.EndNote is { Length: > 0 } end)
            {
                Paragraph($"*{MarkdownText.Escape(end)}*");
            }

            Blocks(section.Blocks, 2);
        }

        private void ExportRecord()
        {
            var facts = document.Facts;
            Paragraph("---");
            Paragraph($"**Export record** · {MarkdownText.Escape("vitals.export/v1")}");
            Paragraph(string.Join("\n", new[]
            {
                Item("Exported", MarkdownText.Escape(ExportText.Moment(facts.ExportedAt))),
                Item("By", MarkdownText.Escape(facts.ExportedBy)),
                Item("Format", MarkdownText.Escape(files.Count > 0 ? "Markdown, in a .zip with its attachments" : "Markdown")),
                Item("Included", MarkdownText.Escape(ExportWording.Included(document))),
                Item("Record last changed", MarkdownText.Escape(ExportWording.LastChanged(document))),
            }));
            Paragraph(MarkdownText.Escape(ExportWording.CopyNote(document), lineStart: true));
        }

        /// <summary>Blocks under a heading of level <paramref name="depth"/>: anything with a heading of its own goes one deeper.</summary>
        private void Blocks(IEnumerable<ExportBlock> blocks, int depth)
        {
            foreach (var block in blocks)
            {
                Paragraph(Block(block, depth));
            }
        }

        private string Block(ExportBlock block, int depth) => block switch
        {
            ParagraphBlock p => MarkdownText.Inlines(p.Inlines),
            HeadingBlock h => $"{new string('#', Math.Min(6, 4 + h.Level))} {Heading(h.Text)}",
            ListBlock l => List(l, depth),
            CodeBlock c => Fenced(c.Text),
            QuoteBlock q => string.Join("\n", Join(q.Blocks.Select(b => Block(b, depth))).Split('\n').Select(line => line.Length == 0 ? ">" : $"> {line}")),
            KeyValueBlock kv => Join(kv.Rows.Select(row => Row(row, depth))),
            TableBlock t => Table(t),
            CardBlock c => Card(c, depth + 1),
            ValueSlotBlock v => MarkdownText.Escape(v.Text),
            ImageBlock i => Image(i),
            FileListBlock f => string.Join("\n", f.Files.Select(File)),
            ComponentBlock c => Component(c, depth + 1),
            KnowledgeEntryBlock k => Entry(k, depth + 1),
            _ => string.Empty,
        };

        /// <summary>"**Label:** value", or the label alone above a value of several blocks.</summary>
        private string Row(KeyValueRow row, int depth)
        {
            var note = row.Note is { Length: > 0 } n ? $" · *{MarkdownText.Escape(n)}*" : string.Empty;
            if (row.Value is [ParagraphBlock or ValueSlotBlock])
            {
                return $"**{MarkdownText.Escape(row.Label)}:** {RowText(row)}{note}";
            }

            return Join(row.Value.Select(b => Block(b, depth)).Prepend($"**{MarkdownText.Escape(row.Label)}:**{note}"));
        }

        /// <summary>A row's value on one line, its line breaks read as " · " (the title block's list).</summary>
        private static string OneLine(KeyValueRow row) =>
            MarkdownText.Inlines(row.Value.OfType<ParagraphBlock>().SelectMany(p => p.Inlines).Select(i => i is LineBreak ? new TextRun(" · ") : i).ToList());

        private static string RowText(KeyValueRow row) => row.Value switch
        {
            [ParagraphBlock p] => MarkdownText.Inlines(p.Inlines),
            [ValueSlotBlock v] => MarkdownText.Escape(v.Text),
            _ => string.Join(" ", row.Value.OfType<ParagraphBlock>().Select(p => MarkdownText.Inlines(p.Inlines))),
        };

        private string List(ListBlock list, int depth)
        {
            var lines = new List<string>();
            for (var i = 0; i < list.Items.Count; i++)
            {
                var marker = list.Ordered ? $"{i + 1}. " : "- ";
                var body = Join(list.Items[i].Select(b => Block(b, depth))).Split('\n');
                lines.Add(marker + body[0]);
                lines.AddRange(body.Skip(1).Select(line => line.Length == 0 ? string.Empty : new string(' ', marker.Length) + line));
            }

            return string.Join("\n", lines);
        }

        private static string Fenced(string code)
        {
            // Longer than any run of backticks in the code, wherever it is: a closing fence may be indented.
            var longest = MarkdownText.LongestBacktickRun(code);
            var fence = new string('`', Math.Max(3, longest + 1));
            return $"{fence}\n{code}\n{fence}";
        }

        private static string Table(TableBlock table)
        {
            var width = table.Columns.Count;
            var lines = new List<string>
            {
                "| " + string.Join(" | ", table.Columns.Select(c => c.Header.Length == 0 ? " " : MarkdownText.Escape(c.Header))) + " |",
                "| " + string.Join(" | ", table.Columns.Select(_ => "---")) + " |",
            };
            foreach (var row in table.Rows)
            {
                var cells = row switch
                {
                    ExportGroupRow group => [$"**{MarkdownText.Escape(group.Label)}**{(group.Note is { } note ? $" · {MarkdownText.Escape(note)}" : string.Empty)}", .. Enumerable.Repeat(" ", width - 1)],
                    ExportDataRow data => data.Cells.Select(cell => cell.Count == 0 ? " " : MarkdownText.Inlines(cell, inTable: true)).ToList(),
                    _ => [],
                };
                lines.Add("| " + string.Join(" | ", cells) + " |");
            }

            return string.Join("\n", lines);
        }

        private string Card(CardBlock card, int level)
        {
            var parts = new List<string> { $"{new string('#', Math.Min(6, level))} {Heading($"{card.Kind}: {card.Title}")}" };
            if (card.Tag is { } tag)
            {
                parts.Add($"**{MarkdownText.Escape($"{tag.Label} {tag.DaysText}")}**");
            }

            parts.AddRange(card.Rows.Select(row => Row(row, level)));
            return Join(parts);
        }

        private string Component(ComponentBlock component, int level)
        {
            var parts = new List<string> { $"{new string('#', Math.Min(6, level))} {Heading(component.Name)}" };
            var kicker = string.Join(" · ", new[] { component.Kicker }.Concat(component.Kinds).Concat(component.IsArchived ? ["Archived"] : []));
            parts.Add($"*{MarkdownText.Escape(kicker)}*");
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                parts.Add(MarkdownText.Escape(component.ShortDescription, lineStart: true));
            }

            foreach (var part in component.Parts)
            {
                parts.Add($"{new string('#', Math.Min(6, level + 1))} {Heading(part.Title)}");
                parts.AddRange(part.Blocks.Select(b => Block(b, level + 1)));
            }

            return Join(parts);
        }

        private string Entry(KnowledgeEntryBlock entry, int level)
        {
            var meta = new List<string>();
            if (entry.RecordName is { } on)
            {
                meta.Add(on);
            }

            meta.Add(ExportWording.EntryDate(entry));
            if (entry.Tags.Count > 0)
            {
                meta.Add($"Tags: {string.Join(", ", entry.Tags)}");
            }

            return Join(new[]
                {
                    $"{new string('#', Math.Min(6, level))} {Heading($"{entry.Number} {entry.Title}")}",
                    $"*{MarkdownText.Escape(string.Join(" · ", meta))}*",
                }
                .Concat(entry.Body.Select(row => Row(row, level))));
        }

        private string Image(ImageBlock image)
        {
            if (!files.TryGetValue(image.Attachment.Id, out var file))
            {
                return $"*{MarkdownText.Escape($"See attachment {image.Attachment.FileName}")}*";
            }

            var picture = $"![{MarkdownText.Escape(image.Alt)}]({MarkdownText.Target(file.Path)})";
            return image.Captioned ? $"{picture}\n\n{MarkdownText.Code(image.Attachment.FileName)} · {MarkdownText.Escape(ExportWording.FileFacts(image.Attachment))}" : picture;
        }

        private string File(ExportAttachment attachment)
        {
            var where = files.TryGetValue(attachment.Id, out var file)
                ? $"[{MarkdownText.Escape(file.Path)}]({MarkdownText.Target(file.Path)})"
                : MarkdownText.Escape(ExportWording.NotCarried(attachment));
            return $"- {MarkdownText.Code(attachment.FileName)} · {MarkdownText.Escape(ExportWording.FileFacts(attachment))} · {where}";
        }

        private static string Heading(string text) => MarkdownText.Escape(text);

        private static string Join(IEnumerable<string> parts) => string.Join("\n\n", parts.Where(p => p.Length > 0));

        private void Paragraph(string text)
        {
            if (text.Length > 0)
            {
                _out.Append(text).Append("\n\n");
            }
        }
    }
}
~~~~

In `src/Vitals.Export/ExportRenderer.cs`, replace:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Json;

namespace Vitals.Export;
~~~~

with:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Json;
using Vitals.Export.Markdown;

namespace Vitals.Export;
~~~~

In `src/Vitals.Export/ExportRenderer.cs`, replace:

~~~~csharp
        ArgumentNullException.ThrowIfNull(theme);
        return bundle.Facts.Options.Format switch
        {
            ExportFormat.Json => JsonExporter.Render(bundle),
            _ => throw new NotSupportedException($"There is no renderer for {bundle.Facts.Options.Format} exports yet."),
        };
~~~~

with:

~~~~csharp
        ArgumentNullException.ThrowIfNull(theme);
        return bundle.Facts.Options.Format switch
        {
            ExportFormat.Markdown => MarkdownRenderer.Render(bundle.Document),
            ExportFormat.Json => JsonExporter.Render(bundle),
            _ => throw new NotSupportedException($"There is no renderer for {bundle.Facts.Options.Format} exports yet."),
        };
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Export.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    65, Skipped:     0, Total:    65
~~~~

If a golden test fails, its message names the first line that differs. When a change to an export is meant, write the files again and review the diff: `VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --no-build --filter Golden`.

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/ExportWording.cs src/Vitals.Export/Markdown/MarkdownText.cs src/Vitals.Export/Markdown/MarkdownRenderer.cs src/Vitals.Export/ExportRenderer.cs
git add tests/Vitals.Export.Tests/Support/Golden.cs tests/Vitals.Export.Tests/MarkdownTextTests.cs tests/Vitals.Export.Tests/MarkdownRendererTests.cs tests/Vitals.Export.Tests/Golden/harbor-hr.md tests/Vitals.Export.Tests/Golden/sqlclus01.md
git commit -m "feat(export): the Markdown export, a zip with its attachments

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 6: The HTML export, in the approved sample's look

Decisions 5, 7 and 12. One stand-alone file: the sample's export stylesheet with the theme's values, the app's fonts
and the record's images as `data:` URIs, `@page` rules for printing, and a policy that allows no script and nothing
from outside the file. The markup follows `docs/design-samples/sub-project-3/exported-system.html` section by section.
The fonts are copied from the client's `@fontsource` packages (the versions in `client/package-lock.json`, 5.3.0) with
their licences, so `dotnet build` never needs Node.js. The HTML golden files are generated, then checked by hash.

**Files:**
- Create: `src/Vitals.Export/Html/export.css`, `src/Vitals.Export/Html/HtmlStyles.cs`, `src/Vitals.Export/Html/HtmlRenderer.cs`, `src/Vitals.Export/Fonts/` (nine `.woff2` files and three `OFL-*.txt` licences), `tests/Vitals.Export.Tests/Golden/harbor-hr.html`, `tests/Vitals.Export.Tests/Golden/sqlclus01.html`
- Modify: `src/Vitals.Export/Vitals.Export.csproj`, `src/Vitals.Export/ExportRenderer.cs`
- Test: `tests/Vitals.Export.Tests/HtmlRendererTests.cs`, `tests/Vitals.Export.Tests/ExportRendererTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Export.Tests/HtmlRendererTests.cs`:

~~~~csharp
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Html;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The HTML export (sub-project 3 spec 3a, 5, 6), with golden files for Harbor HR and SQLCLUS01.</summary>
public sealed class HtmlRendererTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private static ExportDocument Document(IReadOnlyList<ExportSection> sections, ExportOptions? options = null, string name = "Test system") => new(
        new ExportTitle { IsSystem = true, Name = name, ClassCode = "A", ReviewCycleDays = 90, TemplateName = "Vended System", TemplateVersion = 1, NextReviewDue = new DateOnly(2027, 1, 1) },
        new ExportFacts(At, "Marcus Lee", options ?? new ExportOptions(ExportFormat.Html), At, "Dana Whitfield"),
        sections);

    private static readonly Regex Styles = new("<style>.*</style>", RegexOptions.Singleline);

    /// <summary>The file with its stylesheet left out, so a golden file is the markup (the stylesheet has tests of its own).</summary>
    private static string Markup(string html) => Styles.Replace(html, "<style>…</style>");

    [Fact]
    public async Task Golden_harbor_hr_with_sensitive_fields()
    {
        var bundle = await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html, IncludeSensitive: true));

        Golden.Matches("harbor-hr.html", Markup(HtmlRenderer.Html(bundle.Document, ExportTheme.Default)));
    }

    [Fact]
    public async Task Golden_sqlclus01()
    {
        var bundle = await samples.BuildAsync(SampleData.SqlClus01, new ExportOptions(ExportFormat.Html));

        Golden.Matches("sqlclus01.html", Markup(HtmlRenderer.Html(bundle.Document, ExportTheme.Default)));
    }

    [Fact]
    public async Task One_file_with_a_policy_that_allows_no_script_and_nothing_from_outside()
    {
        var file = HtmlRenderer.Render((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document, ExportTheme.Default);
        var html = Encoding.UTF8.GetString(file.Content);
        var document = new HtmlParser().ParseDocument(html);

        Assert.Equal(("Harbor-HR-2026-10-03.html", "text/html; charset=utf-8"), (file.FileName, file.ContentType));
        Assert.Equal(HtmlRenderer.ContentSecurityPolicy, document.QuerySelector("meta[http-equiv='Content-Security-Policy']")!.GetAttribute("content"));
        Assert.Empty(document.QuerySelectorAll("script, link, iframe, object, embed, base, form"));
        Assert.All(document.QuerySelectorAll("[src]"), e => Assert.StartsWith("data:image/", e.GetAttribute("src"), StringComparison.Ordinal));
        Assert.All(document.QuerySelectorAll("a[href]"), a => Assert.Matches("^(#|https?://|mailto:)", a.GetAttribute("href")!));
        Assert.DoesNotContain(document.All, e => e.Attributes.Any(a => a.Name.StartsWith("on", StringComparison.Ordinal)));
        Assert.Equal(9, Regex.Matches(html, "@font-face {").Count);
        Assert.Contains(".d-sheet {", html, StringComparison.Ordinal);
        Assert.Contains("@page {\n  size: letter;", html, StringComparison.Ordinal);
        Assert.Contains("@top-left { content: \"Harbor HR · System record\";", html, StringComparison.Ordinal);
        Assert.DoesNotContain("url(http", html, StringComparison.Ordinal);
        Assert.InRange(file.Content.Length, 150_000, 400_000);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_secret_value_is_in_the_file(bool includeSensitive)
    {
        var html = Encoding.UTF8.GetString(HtmlRenderer.Render((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html, IncludeSensitive: includeSensitive))).Document, ExportTheme.Default).Content);

        Assert.DoesNotContain(SampleData.SftpSecretValue, html, StringComparison.Ordinal);
        Assert.Equal(includeSensitive, html.Contains("Value stored in VITALS", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_sensitive_notice_is_at_the_top_and_on_every_printed_page()
    {
        var html = HtmlRenderer.Html((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html, IncludeSensitive: true))).Document, ExportTheme.Default);
        var document = new HtmlParser().ParseDocument(html);

        Assert.Contains("is-sensitive", document.DocumentElement.ClassName, StringComparison.Ordinal);
        Assert.Equal("Contains sensitive fields: secrets and certificates (metadata only)", document.QuerySelector(".d-notice strong")!.TextContent);
        Assert.Same(document.QuerySelector(".d-plate")!.NextElementSibling, document.QuerySelector(".d-notice"));
        Assert.Contains("@page sensitive", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_sensitive_fields_it_says_what_was_left_out()
    {
        var document = new HtmlParser().ParseDocument(HtmlRenderer.Html((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document, ExportTheme.Default));

        Assert.Null(document.QuerySelector(".d-notice"));
        Assert.Equal("Certificates and secrets were left out of this export.", document.QuerySelector(".d-left-out strong")!.TextContent);
        Assert.Equal("Certificates and secrets left out", document.QuerySelector(".d-toc li.is-out span + span")!.TextContent);
        Assert.Equal("Sensitive fields left out", document.QuerySelector(".d-incl .is-off")!.TextContent);
        Assert.Empty(document.QuerySelectorAll(".d-cs"));
    }

    [Fact]
    public async Task Sections_are_numbered_in_order_and_the_contents_link_to_them()
    {
        var document = new HtmlParser().ParseDocument(HtmlRenderer.Html((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Html))).Document, ExportTheme.Default));

        var headings = document.QuerySelectorAll("h2.d-h2").Select(h => h.TextContent).ToList();
        Assert.Equal("01Overview", headings[0]);
        Assert.Equal("06OperationsAdded to this record", headings[5]);
        Assert.Equal(document.QuerySelectorAll(".d-toc a").Select(a => a.GetAttribute("href")!.TrimStart('#')), document.QuerySelectorAll("section.d-sec").Select(s => s.Id!));
        Assert.Equal(1, document.QuerySelectorAll("h1").Length);
        Assert.Single(document.QuerySelectorAll(".d-fig img"));
    }

    [Fact]
    public void Text_from_the_record_is_encoded_everywhere_and_never_runs()
    {
        const string Hostile = "</style><script>alert(1)</script>\"'&";
        var html = HtmlRenderer.Html(
            Document(
            [
                new ExportSection("sec-a", Hostile, [new KeyValueBlock([new KeyValueRow(Hostile, [new ParagraphBlock([new TextRun(Hostile), new LinkRun("https://example.org/?q=\"><script>", Hostile)])], Hostile)])]),
            ],
            name: Hostile),
            ExportTheme.Default with { OrganizationName = Hostile, FooterLine = Hostile });
        var document = new HtmlParser().ParseDocument(html);

        Assert.Empty(document.QuerySelectorAll("script"));
        Assert.Equal(Hostile, document.QuerySelector("h1")!.TextContent);
        Assert.Equal(Hostile, document.QuerySelector(".d-kv th")!.TextContent);
        Assert.Equal("https://example.org/?q=\"><script>", document.QuerySelector(".d-kv a")!.GetAttribute("href"));
        Assert.Single(document.QuerySelectorAll("style"));
        Assert.DoesNotContain("</style><script>", document.QuerySelector("style")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("\\3C /style\\3E \\3C script\\3E alert(1)\\3C /script\\3E \\22 \\27 \\26 ", document.QuerySelector("style")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Anchors_are_encoded_like_any_other_text()
    {
        var html = HtmlRenderer.Html(Document([new ExportSection("sec-\"><script>alert(1)</script>", "A", [new ParagraphBlock([new TextRun("a")])])]), ExportTheme.Default);

        Assert.Empty(new HtmlParser().ParseDocument(html).QuerySelectorAll("script"));
    }

    [Fact]
    public void An_image_without_its_content_reads_see_attachment()
    {
        var file = new ExportAttachment(Guid.CreateVersion7(), "huge.png", "image/png", 9_000_000, new string('a', 64), At, "Dana Whitfield") { OverCap = true };
        var document = new HtmlParser().ParseDocument(HtmlRenderer.Html(Document([new ExportSection("sec-a", "A", [new ImageBlock(file, "Huge")])]), ExportTheme.Default));

        Assert.Null(document.QuerySelector("img"));
        Assert.Equal("See attachment huge.png", document.QuerySelector(".d-see")!.TextContent);
    }

    [Fact]
    public void An_svg_never_becomes_a_data_uri()
    {
        Assert.Throws<ArgumentException>(() => HtmlRenderer.DataUri("image/svg+xml", [1]));
    }

    [Fact]
    public void The_theme_sets_the_accent_fonts_organization_footer_and_paper()
    {
        var theme = ExportTheme.Default with { Accent = "#1d4e89", HeadingFont = ExportFonts.PublicSans, OrganizationName = "Riverton County IT", FooterLine = "Riverton County IT · Internal use", Paper = PaperSize.A4 };
        var html = HtmlRenderer.Html(Document([]), theme);
        var document = new HtmlParser().ParseDocument(html);

        Assert.Equal("a4", document.DocumentElement.GetAttribute("data-paper"));
        Assert.Contains("--d-accent: #1D4E89;", html, StringComparison.Ordinal);
        Assert.Contains("size: A4;", html, StringComparison.Ordinal);
        Assert.Equal("Riverton County IT · Internal use", document.QuerySelector(".d-foot span")!.TextContent);
        Assert.Equal("Riverton County IT", document.QuerySelector(".d-org__name")!.TextContent);
        Assert.Equal(6, Regex.Matches(html, "@font-face {").Count);
    }
}
~~~~

Create `tests/Vitals.Export.Tests/ExportRendererTests.cs`:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The renderer the API uses: one per format, chosen by the options.</summary>
public sealed class ExportRendererTests(SampleExports samples) : IClassFixture<SampleExports>
{
    [Theory]
    [InlineData(ExportFormat.Html, "Harbor-HR-2026-10-03.html", "text/html; charset=utf-8")]
    [InlineData(ExportFormat.Markdown, "Harbor-HR-2026-10-03.zip", "application/zip")]
    [InlineData(ExportFormat.Json, "Harbor-HR-2026-10-03.json", "application/json; charset=utf-8")]
    public async Task Each_format_has_its_renderer(ExportFormat format, string fileName, string contentType)
    {
        var file = new ExportRenderer().Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(format)), ExportTheme.Default);

        Assert.Equal((fileName, contentType), (file.FileName, file.ContentType));
        Assert.NotEmpty(file.Content);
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
error CS0234: The type or namespace name 'Html' does not exist in the namespace 'Vitals.Export' (are you missing an assembly reference?)
~~~~

- [ ] **Step 3: The fonts and their licences**

Run:

~~~~bash
(cd client && npm ci > /dev/null)
F=client/node_modules/@fontsource
mkdir -p src/Vitals.Export/Fonts
cp $F/barlow-condensed/files/barlow-condensed-latin-{500,600,700}-normal.woff2 $F/martian-mono/files/martian-mono-latin-{400,500}-normal.woff2 $F/public-sans/files/public-sans-latin-{400,500,600,700}-normal.woff2 src/Vitals.Export/Fonts/
cp $F/barlow-condensed/LICENSE src/Vitals.Export/Fonts/OFL-barlow-condensed.txt
cp $F/martian-mono/LICENSE src/Vitals.Export/Fonts/OFL-martian-mono.txt
cp $F/public-sans/LICENSE src/Vitals.Export/Fonts/OFL-public-sans.txt
(cd src/Vitals.Export/Fonts && shasum -a 256 *.woff2 *.txt)
~~~~

Expected:

~~~~text
460f141ec8f6c9a1516bfd2bd9fe71656246d7a9d04a0955faf53158d8970c4c  barlow-condensed-latin-500-normal.woff2
215a93c696f442034a46fbb382958f753fda60e30490683aeea6b235fcbb2b66  barlow-condensed-latin-600-normal.woff2
3787a5a419171630e6890cfa47c4da067474d005cd0ff8dc11ec090fdc3ee2b8  barlow-condensed-latin-700-normal.woff2
bb677c9c5cf5b384b5e4a1fd86755a47e0cbafe6bc70a9ba458b5e13e1d7a5c0  martian-mono-latin-400-normal.woff2
98f9af6b1f769d57e58f6fd4e53d813be82106c7d24d84213a74836548e44071  martian-mono-latin-500-normal.woff2
36274b5787b4f03b27e65ae971d6c808a96838ccd60c9dabaee154889b6bba82  public-sans-latin-400-normal.woff2
55e866a00caa197bc9fafa52c907f4dfe88e51bbb3f585c777931d03eb961e96  public-sans-latin-500-normal.woff2
c7842f97346df1b3b470e9d71acde90f132dd858508ec5ae6606401e5d0938f7  public-sans-latin-600-normal.woff2
dace741613696827f61dbee2d984e8685f14a2846136783f3ad1c8950914bf1d  public-sans-latin-700-normal.woff2
046ee27d8bddc6b6ee08eee53c96dbf3ec1f6df561644e018507dd8ffcb11d31  OFL-barlow-condensed.txt
bd7d799f6a67b704f9546422ee83d69b4dc5e4ae289d5eabc22581251dd7150a  OFL-martian-mono.txt
705a497c781f6463ff819abb513bb495f3fb05256f1d20321e3275813c0bafa5  OFL-public-sans.txt
~~~~

- [ ] **Step 4: The stylesheet, from the approved sample**

This is the sample's "EXPORT THEME STYLESHEET" (everything but the on-call summary's rules, which wait for 3c, and the sample's own controls), with the print rule's list kept to what a full export has, rules for rich text's lists, code, quotes and headings, and the sample's forced-colours and reduced-motion rules. The `@page` rules are written per export (Step 5).

Create `src/Vitals.Export/Html/export.css`:

~~~~css
/* =====================================================================
   EXPORT THEME STYLESHEET (sub-project 3, from the approved sample
   docs/design-samples/sub-project-3/exported-system.html)
   HtmlRenderer writes it inline into every HTML export, after the
   @font-face rules of the embedded fonts and before the theme's own
   values and the generated @page rules. Everything is scoped to .doc so
   the same sheet can sit inside the app (the Export theme page's preview,
   3c) and still be paper: it never follows the app's dark theme.
   ===================================================================== */
.doc {
  /* Direction A's light values, unchanged; renamed --d-* so the paper stays light inside a dark app */
  --d-paper: #FFFFFF;
  --d-desk: #E6E9EC;
  --d-panel: #F7F8F9;
  --d-ink: #111B27;
  --d-steel: #5A6675;
  --d-hair: #C9CFD6;
  --d-hair-strong: #A9B2BC;
  --d-edge: #3B4756;
  --d-amber: #F2A900;
  --d-amber-line: #B88000;
  --d-amber-soft: #FCF1D2;
  --d-on-amber: #111B27;
  --d-red: #C62D1F;
  --d-on-red: #FFFFFF;
  --d-red-soft: #FAE8E6;
  --d-go: #1F7A5A;
  --d-link: #1D4E89;
  --d-code-bg: #EEF1F4;
  --d-on-block-dim: #AEB8C4;

  /* The theme: set on the Export theme page. These are the defaults (Direction A). */
  --d-accent: #111B27;          /* fills behind white text: class letter, section numbers, KB plates */
  --d-on-accent: #FFFFFF;
  --d-f-head: "Barlow Condensed", "Arial Narrow", "Roboto Condensed", sans-serif;
  --d-f-body: "Public Sans", system-ui, -apple-system, "Segoe UI", Roboto, Arial, sans-serif;
  --d-f-mono: "Martian Mono", ui-monospace, "SF Mono", Menlo, Consolas, monospace;   /* data: always Martian Mono */

  /* Type (Direction A's scale; 1px prints as 0.75pt) */
  --d-fs-3xs: 10.5px;
  --d-fs-2xs: 11px;
  --d-fs-xs: 12px;
  --d-fs-sm: 13px;
  --d-fs-md: 14px;
  --d-fs-base: 15px;
  --d-fs-lg: 18px;
  --d-fs-xl: 22px;
  --d-fs-2xl: 32px;
  --d-fs-3xl: 46px;
  --d-fs-plate: 88px;
  --d-fs-mono: 12px;
  --d-fs-mono-sm: 11px;
  --d-lh: 1.5;
  --d-lh-tight: 1.15;
  --d-track: 0.06em;
  --d-track-wide: 0.12em;

  /* Space, lines, radii (Direction A) */
  --d-s-0: 2px;
  --d-s-1: 4px;
  --d-s-2: 8px;
  --d-s-3: 12px;
  --d-s-4: 16px;
  --d-s-5: 20px;
  --d-s-6: 24px;
  --d-s-7: 32px;
  --d-s-8: 40px;
  --d-s-9: 56px;
  --d-line: 1px;
  --d-line-2: 2px;
  --d-line-3: 3px;
  --d-r-1: 2px;
  --d-r-2: 3px;
  --d-sheet-shadow: 0 1px 0 rgba(17, 27, 39, 0.06), 0 10px 30px rgba(17, 27, 39, 0.12);

  /* Sizes (new for exports) */
  --d-paper-letter: 816px;      /* 8.5 in */
  --d-paper-a4: 794px;          /* 210 mm */
  --d-paper-w: var(--d-paper-letter);
  --d-page-letter: 1056px;      /* 11 in */
  --d-page-a4: 1123px;          /* 297 mm */
  --d-page-h: var(--d-page-letter);
  --d-margin: 60px;             /* about 16 mm, the PDF's side margin */
  --d-margin-sm: 20px;
  --d-classblock: 132px;
  --d-classblock-sm: 92px;
  --d-kv-k: 30%;
  --d-kb-k: 88px;
  --d-kbplate: 64px;
  --d-logo-h: 28px;
  --d-logo-max: 160px;
  --d-ico: 14px;
  --d-ico-sm: 12px;
  --d-lamp: 7px;
  --d-col-env: 92px;
  --d-col-ip: 112px;
  --d-col-phone: 150px;
  --d-col-link: 128px;
  --d-prose: 72ch;
  --d-stack-k: 84px;

  color: var(--d-ink);
  background: var(--d-desk);
  font-family: var(--d-f-body);
  font-size: var(--d-fs-md);
  line-height: var(--d-lh);
  -webkit-font-smoothing: antialiased;
  -webkit-print-color-adjust: exact;
  print-color-adjust: exact;
  text-align: left;
}
.doc *, .doc *::before, .doc *::after { box-sizing: border-box; }
.doc [hidden] { display: none !important; }
.doc h1, .doc h2, .doc h3, .doc h4, .doc p, .doc dl, .doc dd, .doc ol, .doc ul, .doc figure { margin: 0; }
.doc ol, .doc ul { padding: 0; list-style: none; }
.doc a { color: var(--d-link); text-underline-offset: 2px; text-decoration-thickness: 1px; }
.doc code, .doc .d-mono { font-family: var(--d-f-mono); font-size: var(--d-fs-mono); letter-spacing: 0; }
.doc code { background: var(--d-code-bg); border: var(--d-line) solid var(--d-hair); border-radius: var(--d-r-1); padding: 0 var(--d-s-1); overflow-wrap: anywhere; }
.doc .d-ico { width: var(--d-ico); height: var(--d-ico); flex: none; fill: none; stroke: currentColor; stroke-width: 1.75; stroke-linecap: round; stroke-linejoin: round; vertical-align: -2px; }
.doc .d-muted { color: var(--d-steel); }
.doc .d-label {
  font: 600 var(--d-fs-xs)/var(--d-lh-tight) var(--d-f-head); letter-spacing: var(--d-track);
  text-transform: uppercase; color: var(--d-steel);
}
.doc .d-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
.doc :focus-visible { outline: var(--d-line-2) solid var(--d-link); outline-offset: var(--d-s-0); }

/* ---------------------------------------------------------------------
   THE SHEET: paper on a desk on screen; just paper when printed
   --------------------------------------------------------------------- */
.d-desk { padding: var(--d-s-8) var(--d-s-4) var(--d-s-9); container: doc / inline-size; }
.d-sheet {
  position: relative;
  width: 100%; max-width: var(--d-paper-w); margin: 0 auto;
  padding: var(--d-s-7) var(--d-margin) var(--d-s-8);
  background: var(--d-paper); box-shadow: var(--d-sheet-shadow);
  display: flex; flex-direction: column; gap: var(--d-s-6);
}

/* The running head: organization on the left, what the document is on the right.
   On paper, pages 2 onward repeat it in the page margin (see @page). */
.d-run {
  display: flex; align-items: center; justify-content: space-between; gap: var(--d-s-4); flex-wrap: wrap;
  padding-bottom: var(--d-s-2); border-bottom: var(--d-line) solid var(--d-hair);
  font: 600 var(--d-fs-2xs)/var(--d-lh-tight) var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-steel);
}
.d-org { display: inline-flex; align-items: center; gap: var(--d-s-2); color: var(--d-ink); }
.d-org img { display: block; height: var(--d-logo-h); width: auto; max-width: var(--d-logo-max); }
.d-org__name { font-size: var(--d-fs-xs); }

/* ---------------------------------------------------------------------
   TITLE BLOCK: the data plate, printed
   --------------------------------------------------------------------- */
.d-plate { border: var(--d-line-2) solid var(--d-edge); border-radius: var(--d-r-2); overflow: hidden; break-inside: avoid; }
.d-plate__strip {
  display: flex; justify-content: space-between; gap: var(--d-s-2) var(--d-s-4); flex-wrap: wrap;
  padding: var(--d-s-1) var(--d-s-4); background: var(--d-panel); border-bottom: var(--d-line) solid var(--d-hair);
  font: 600 var(--d-fs-3xs)/1.6 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-steel);
}
.d-plate__body { display: grid; grid-template-columns: var(--d-classblock) minmax(0, 1fr); }
.d-class {
  display: flex; flex-direction: column; justify-content: space-between; gap: var(--d-s-1);
  padding: var(--d-s-3); background: var(--d-accent); color: var(--d-on-accent);
  border-right: var(--d-line-2) solid var(--d-edge); text-align: center;
}
.d-class__k { font: 700 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; text-align: left; opacity: 0.78; }
.d-class__v { font: 700 var(--d-fs-plate)/0.82 var(--d-f-head); padding: var(--d-s-2) 0 var(--d-s-1); }
.d-class__f { font: 700 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; opacity: 0.78; }
.d-plate__main { min-width: 0; display: flex; flex-direction: column; }
.d-plate__title { padding: var(--d-s-4) var(--d-s-5); border-bottom: var(--d-line) solid var(--d-hair); display: flex; flex-direction: column; gap: var(--d-s-2); }
.d-plate__title h1, .d-plate__title .d-title { font: 700 var(--d-fs-3xl)/0.95 var(--d-f-head); letter-spacing: 0.005em; }
.d-aka { display: flex; flex-wrap: wrap; gap: var(--d-s-1); align-items: center; font-size: var(--d-fs-sm); color: var(--d-steel); }
.d-aka span + span { color: var(--d-ink); border: var(--d-line) solid var(--d-hair); border-radius: var(--d-r-1); padding: 0 var(--d-s-1); background: var(--d-panel); }
.d-plate__desc { max-width: var(--d-prose); font-size: var(--d-fs-base); }
.d-parent { display: inline-flex; align-self: flex-start; align-items: stretch; border: var(--d-line) solid var(--d-edge); border-radius: var(--d-r-1); overflow: hidden; font: 700 var(--d-fs-sm)/1.2 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; }
.d-parent > span:first-child { background: var(--d-accent); color: var(--d-on-accent); padding: var(--d-s-1) var(--d-s-2); font-size: var(--d-fs-3xs); letter-spacing: var(--d-track-wide); display: flex; align-items: center; }
.d-parent > span + span { padding: var(--d-s-1) var(--d-s-2); background: var(--d-panel); }
.d-cells { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--d-line); background: var(--d-hair); flex: 1; }
.d-cell { background: var(--d-paper); padding: var(--d-s-3) var(--d-s-5); min-width: 0; }
.d-cell dt { margin-bottom: var(--d-s-1); display: flex; align-items: center; gap: var(--d-s-1); }
.d-cell dd { font-weight: 600; overflow-wrap: anywhere; }
.d-cell dd small { display: block; font-size: var(--d-fs-sm); font-weight: 400; color: var(--d-steel); }
.d-plate__foot {
  display: flex; justify-content: space-between; align-items: center; gap: var(--d-s-2) var(--d-s-4); flex-wrap: wrap;
  padding: var(--d-s-2) var(--d-s-4); border-top: var(--d-line-2) solid var(--d-edge); background: var(--d-panel);
  font-size: var(--d-fs-sm); color: var(--d-steel);
}
.d-incl { display: inline-flex; flex-wrap: wrap; gap: var(--d-s-1) var(--d-s-3); align-items: center; }
.d-incl span { display: inline-flex; align-items: center; gap: var(--d-s-1); }
.d-incl span:not(.d-label)::before { content: ""; width: var(--d-lamp); height: var(--d-lamp); border-radius: var(--d-r-1); background: var(--d-ink); }
.d-incl span.is-off { color: var(--d-steel); }
.d-incl .d-label { margin-right: var(--d-s-1); }
.d-incl span.is-off::before { background: transparent; border: var(--d-line) dashed var(--d-steel); }

/* Archived: the hatching the app uses */
.d-archived {
  display: inline-flex; align-items: center; gap: var(--d-s-2); padding: var(--d-s-0) var(--d-s-2);
  border: var(--d-line) solid var(--d-edge); border-radius: var(--d-r-1);
  background: repeating-linear-gradient(-45deg, var(--d-hair) 0 var(--d-line-2), var(--d-paper) var(--d-line-2) 6px);
  font: 700 var(--d-fs-xs)/1.4 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-ink);
}

/* ---------------------------------------------------------------------
   NOTICE: the sensitive-fields plate. HTML, Markdown and Word put it at the
   top; PDF repeats it in the header of every page.
   --------------------------------------------------------------------- */
.d-notice { display: grid; grid-template-columns: auto minmax(0, 1fr); border: var(--d-line-2) solid var(--d-edge); border-radius: var(--d-r-2); overflow: hidden; break-inside: avoid; }
.d-notice__k {
  display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--d-s-1);
  padding: var(--d-s-3) var(--d-s-4); background: var(--d-amber); color: var(--d-on-amber);
  border-right: var(--d-line-2) solid var(--d-edge);
  font: 700 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase;
}
.d-notice__k .d-ico { width: var(--d-s-6); height: var(--d-s-6); }
.d-notice__txt { padding: var(--d-s-3) var(--d-s-4); display: flex; flex-direction: column; gap: var(--d-s-1); }
.d-notice__txt strong { font-size: var(--d-fs-base); }
.d-notice__txt p { color: var(--d-steel); font-size: var(--d-fs-sm); max-width: var(--d-prose); }

/* ---------------------------------------------------------------------
   CONTENTS
   --------------------------------------------------------------------- */
.d-toc { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--d-s-2) var(--d-s-5); align-items: start; padding: var(--d-s-3) 0; border-top: var(--d-line) solid var(--d-hair); border-bottom: var(--d-line) solid var(--d-hair); break-inside: avoid; }
.d-toc ol { columns: 3; column-gap: var(--d-s-6); }
.d-toc li { break-inside: avoid; display: flex; gap: var(--d-s-2); align-items: baseline; padding: var(--d-s-0) 0; font-size: var(--d-fs-sm); }
.d-toc li > span:first-child { font: 500 var(--d-fs-mono-sm)/1 var(--d-f-mono); color: var(--d-steel); min-width: var(--d-s-5); }
.d-toc a { color: var(--d-ink); text-decoration: none; }
.d-toc a:hover { text-decoration: underline; }
.d-toc li.is-out { color: var(--d-steel); }
.d-toc li.is-out em { font-style: normal; font-size: var(--d-fs-xs); }

/* ---------------------------------------------------------------------
   SECTIONS AND HEADINGS
   Heading 1: the record's name (title block). Heading 2: a section.
   Heading 3: a component, a knowledge entry, a certificate or secret.
   Heading 4: a component's own section.
   --------------------------------------------------------------------- */
.d-sec { display: flex; flex-direction: column; gap: var(--d-s-4); scroll-margin-top: var(--d-s-4); }
.d-h2 {
  display: flex; align-items: center; gap: var(--d-s-3);
  padding-top: var(--d-s-3); border-top: var(--d-line-3) solid var(--d-ink);
  font: 700 var(--d-fs-xl)/1.1 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase;
  break-after: avoid;
}
.d-no {
  display: inline-grid; place-items: center; min-width: var(--d-s-7); padding: var(--d-s-1) var(--d-s-1);
  background: var(--d-accent); color: var(--d-on-accent); border-radius: var(--d-r-1);
  font: 500 var(--d-fs-mono-sm)/1 var(--d-f-mono); letter-spacing: 0;
}
.d-h2__end { margin-left: auto; font: 400 var(--d-fs-sm)/1.2 var(--d-f-body); letter-spacing: 0; text-transform: none; color: var(--d-steel); }
.d-local {
  display: inline-flex; align-items: center; padding: var(--d-s-0) var(--d-s-1);
  border: var(--d-line) dashed var(--d-steel); border-radius: var(--d-r-1);
  font: 600 var(--d-fs-2xs)/1 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; color: var(--d-steel);
}
.d-h3 { font: 700 var(--d-fs-lg)/1.2 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; break-after: avoid; }
.d-h4 {
  display: flex; align-items: center; gap: var(--d-s-2);
  font: 700 var(--d-fs-sm)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-steel);
  padding-bottom: var(--d-s-1); border-bottom: var(--d-line) solid var(--d-hair); break-after: avoid;
}
.d-prose { display: flex; flex-direction: column; gap: var(--d-s-2); max-width: var(--d-prose); }
.d-prose ol { list-style: decimal; padding-left: var(--d-s-5); }
.d-prose ol li + li { margin-top: var(--d-s-1); }

/* Key/value: a field label beside its value */
.d-kv { width: 100%; border-collapse: collapse; }
.d-kv th, .d-kv td { padding: var(--d-s-2) 0; border-bottom: var(--d-line) solid var(--d-hair); vertical-align: top; text-align: left; }
.d-kv tr:first-child > * { border-top: var(--d-line) solid var(--d-hair); }
.d-kv th { width: var(--d-kv-k); padding-right: var(--d-s-4); font: 600 var(--d-fs-xs)/1.5 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; color: var(--d-steel); }
.d-kv td { overflow-wrap: anywhere; }
.d-kv tr { break-inside: avoid; }
.d-kv small { color: var(--d-steel); font-size: var(--d-fs-sm); }

/* Data tables: servers, contacts, links, instances */
.d-table { width: 100%; border-collapse: collapse; font-size: var(--d-fs-sm); }
.d-table thead { display: table-header-group; }
.d-table th {
  text-align: left; padding: var(--d-s-1) var(--d-s-2) var(--d-s-1) 0; white-space: nowrap;
  font: 600 var(--d-fs-xs)/1.3 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; color: var(--d-steel);
  border-bottom: var(--d-line-2) solid var(--d-ink);
}
.d-table td { padding: var(--d-s-2) var(--d-s-2) var(--d-s-2) 0; border-bottom: var(--d-line) solid var(--d-hair); vertical-align: top; overflow-wrap: break-word; }
.d-table th:last-child, .d-table td:last-child { padding-right: 0; }
.d-table .d-nowrap { white-space: nowrap; }
.d-table tr.d-grp th {
  padding: var(--d-s-3) 0 var(--d-s-1); border-bottom: var(--d-line) solid var(--d-hair-strong); white-space: normal;
  font: 700 var(--d-fs-sm)/1.2 var(--d-f-head); letter-spacing: var(--d-track); color: var(--d-ink);
}
.d-table tr.d-grp th span { margin-left: var(--d-s-2); font: 400 var(--d-fs-xs)/1 var(--d-f-body); letter-spacing: 0; text-transform: none; color: var(--d-steel); }
.d-table tr.d-grp:first-child th { padding-top: var(--d-s-2); }
.d-table tr { break-inside: avoid; }
.d-table td strong { font-weight: 600; }
.d-table td small { display: block; color: var(--d-steel); font-size: var(--d-fs-xs); }
.d-table .d-mono { font-size: var(--d-fs-mono-sm); }
.d-env {
  display: inline-block; padding: var(--d-s-0) var(--d-s-1); border: var(--d-line) solid var(--d-edge); border-radius: var(--d-r-1);
  font: 700 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase;
}
.d-env--prd { background: var(--d-accent); color: var(--d-on-accent); border-color: var(--d-accent); }
.d-col-env { width: var(--d-col-env); }
.d-col-ip { width: var(--d-col-ip); }
.d-col-phone { width: var(--d-col-phone); }
.d-col-link { width: var(--d-col-link); }

/* Expiry tags: the dashboard's severities, printed */
.d-tag {
  display: inline-flex; align-items: stretch; white-space: nowrap; vertical-align: middle;
  border: var(--d-line) solid var(--d-hair-strong); border-radius: var(--d-r-1); overflow: hidden;
  font: 700 var(--d-fs-2xs)/1 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase;
}
.d-tag > span { padding: var(--d-s-1) var(--d-s-2); display: inline-flex; align-items: center; }
.d-tag > span + span { border-left: var(--d-line) solid currentColor; font: 500 var(--d-fs-mono-sm)/1 var(--d-f-mono); text-transform: none; letter-spacing: 0; }
.d-tag--warn { background: var(--d-amber); border-color: var(--d-amber-line); color: var(--d-on-amber); }
.d-tag--crit { background: var(--d-red); border-color: var(--d-red); color: var(--d-on-red); }
.d-tag--quiet { color: var(--d-steel); background: var(--d-panel); }

/* Certificates and secrets: metadata only; a value is never written */
.d-cs { border: var(--d-line) solid var(--d-hair-strong); border-radius: var(--d-r-2); break-inside: avoid; }
.d-cs__head { display: flex; align-items: center; gap: var(--d-s-2) var(--d-s-3); flex-wrap: wrap; padding: var(--d-s-2) var(--d-s-3); background: var(--d-panel); border-bottom: var(--d-line) solid var(--d-hair); }
.d-kind { display: inline-flex; align-items: center; gap: var(--d-s-1); font: 600 var(--d-fs-xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; color: var(--d-steel); }
.d-cs__name { font: 500 var(--d-fs-mono)/1.4 var(--d-f-mono); overflow-wrap: anywhere; }
.d-cs__head .d-tag { margin-left: auto; }
.d-cs .d-kv { margin: 0; }
.d-cs .d-kv th, .d-cs .d-kv td { padding-left: var(--d-s-3); }
.d-cs .d-kv tr:first-child > * { border-top: 0; }
.d-cs .d-kv tr:last-child > * { border-bottom: 0; }
.d-slot {
  display: inline-flex; align-items: center; gap: var(--d-s-2); padding: var(--d-s-1) var(--d-s-2);
  border: var(--d-line) dashed var(--d-steel); border-radius: var(--d-r-1); color: var(--d-ink);
  font-size: var(--d-fs-sm); font-weight: 600;
}
.d-slot--none { color: var(--d-steel); font-weight: 400; }
.d-left-out {
  display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--d-s-3); align-items: center;
  padding: var(--d-s-3) var(--d-s-4); border: var(--d-line) dashed var(--d-hair-strong); border-radius: var(--d-r-2);
  font-size: var(--d-fs-sm); color: var(--d-steel);
}

/* Components: each one is a smaller plate with its own sections */
.d-comp { display: flex; flex-direction: column; gap: var(--d-s-4); padding-top: var(--d-s-2); }
.d-comp + .d-comp { padding-top: var(--d-s-5); border-top: var(--d-line) dashed var(--d-hair-strong); }
.d-comp__head { display: flex; flex-direction: column; gap: var(--d-s-1); break-after: avoid; }
.d-comp__k { font: 600 var(--d-fs-3xs)/1.4 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-steel); }
.d-comp__name { display: flex; align-items: baseline; gap: var(--d-s-2) var(--d-s-3); flex-wrap: wrap; }
.d-comp__name h3 { font: 700 var(--d-fs-2xl)/1 var(--d-f-head); letter-spacing: 0.005em; text-transform: none; }
.d-comp__kinds { display: inline-flex; gap: var(--d-s-2); }
.d-comp__desc { color: var(--d-steel); max-width: var(--d-prose); }
.d-comp__part { display: flex; flex-direction: column; gap: var(--d-s-2); }

/* Knowledge entries */
.d-kb { display: grid; grid-template-columns: var(--d-kbplate) minmax(0, 1fr); gap: var(--d-s-4); padding: var(--d-s-4) 0; border-bottom: var(--d-line) solid var(--d-hair); break-inside: avoid; }
.d-kb:first-of-type { padding-top: 0; }
.d-kbplate { display: inline-grid; justify-items: center; align-self: start; border: var(--d-line-2) solid var(--d-edge); border-radius: var(--d-r-1); background: var(--d-paper); }
.d-kbplate > span:first-child { width: 100%; text-align: center; padding: var(--d-s-0) 0; background: var(--d-accent); color: var(--d-on-accent); font: 700 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); }
.d-kbplate > span + span { font: 500 var(--d-fs-md)/1 var(--d-f-mono); padding: var(--d-s-2) var(--d-s-1); }
.d-kb__title { font: 600 var(--d-fs-base)/1.35 var(--d-f-body); text-transform: none; letter-spacing: 0; }
.d-kb__meta { display: flex; flex-wrap: wrap; gap: var(--d-s-1) var(--d-s-3); align-items: center; margin-top: var(--d-s-1); font-size: var(--d-fs-sm); color: var(--d-steel); }
.d-chip { display: inline-flex; align-items: center; padding: 0 var(--d-s-1); border: var(--d-line) solid var(--d-hair); border-radius: var(--d-r-1); background: var(--d-panel); color: var(--d-ink); font-size: var(--d-fs-xs); }
.d-tagword { font: 400 var(--d-fs-mono-sm)/1.4 var(--d-f-mono); color: var(--d-steel); }
.d-kb__body { display: grid; grid-template-columns: var(--d-kb-k) minmax(0, 1fr); gap: var(--d-s-2) var(--d-s-3); margin-top: var(--d-s-3); }
.d-kb__body dt { padding-top: var(--d-s-0); }
.d-kb__body dd { max-width: var(--d-prose); }
.d-kb__body dd ol { list-style: decimal; padding-left: var(--d-s-5); }

/* Attachments */
.d-fig { border: var(--d-line) solid var(--d-hair); border-radius: var(--d-r-1); overflow: hidden; break-inside: avoid; background: var(--d-panel); }
.d-fig img { display: block; width: 100%; height: auto; }
.d-fig figcaption { display: flex; flex-wrap: wrap; gap: var(--d-s-1) var(--d-s-3); align-items: center; padding: var(--d-s-2) var(--d-s-3); border-top: var(--d-line) solid var(--d-hair); background: var(--d-paper); font-size: var(--d-fs-sm); color: var(--d-steel); }
.d-fig figcaption .d-mono { color: var(--d-ink); }
.d-ftype {
  display: inline-grid; place-items: center; flex: none; width: var(--d-s-7); height: var(--d-s-6);
  border: var(--d-line) solid var(--d-edge); border-radius: var(--d-r-1);
  font: 700 var(--d-fs-3xs)/1 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase;
}
.d-ftype--img { background: var(--d-accent); color: var(--d-on-accent); border-color: var(--d-accent); }
.d-files { border-top: var(--d-line) solid var(--d-hair); }
.d-files li { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--d-s-1) var(--d-s-3); align-items: center; padding: var(--d-s-2) 0; border-bottom: var(--d-line) solid var(--d-hair); break-inside: avoid; }
.d-files .d-mono { overflow-wrap: anywhere; }
.d-files small { display: block; color: var(--d-steel); font-size: var(--d-fs-xs); }
.d-files__where { font-size: var(--d-fs-xs); color: var(--d-steel); text-align: right; }

/* The export record and the footer line */
.d-xrec { border: var(--d-line-2) solid var(--d-edge); border-radius: var(--d-r-2); overflow: hidden; break-inside: avoid; }
.d-xrec .d-cells { grid-template-columns: repeat(3, minmax(0, 1fr)); }
.d-xrec .d-cell { padding: var(--d-s-2) var(--d-s-4); }
.d-xrec .d-cell dd { font-weight: 500; font-size: var(--d-fs-sm); }
.d-xrec__note { padding: var(--d-s-2) var(--d-s-4); border-top: var(--d-line) solid var(--d-hair); background: var(--d-panel); font-size: var(--d-fs-sm); color: var(--d-steel); }
.d-foot {
  display: flex; justify-content: space-between; align-items: center; gap: var(--d-s-2) var(--d-s-4); flex-wrap: wrap;
  padding-top: var(--d-s-2); border-top: var(--d-line) solid var(--d-hair);
  font: 600 var(--d-fs-2xs)/1.3 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-steel);
}

/* ---------------------------------------------------------------------
   NARROW SCREENS: an export opened on a phone
   --------------------------------------------------------------------- */
@media screen and (max-width: 700px) {
  .d-desk { padding: 0; }
}
/* Narrow by the page's own width (a container query), so the theme preview keeps the printed layout at any size */
@media screen {
@container doc (max-width: 700px) {
  .d-sheet { padding: var(--d-s-5) var(--d-margin-sm) var(--d-s-7); box-shadow: none; }
  .d-plate__body { grid-template-columns: minmax(0, 1fr); }
  .d-class { flex-direction: row; align-items: center; justify-content: flex-start; gap: var(--d-s-3); border-right: 0; border-bottom: var(--d-line-2) solid var(--d-edge); padding: var(--d-s-2) var(--d-s-4); }
  .d-class__v { font-size: var(--d-fs-3xl); padding: 0; order: -1; }
  .d-class__k { display: none; }
  .d-plate__title { padding: var(--d-s-3) var(--d-s-4); }
  .d-plate__title h1 { font-size: var(--d-fs-2xl); }
  .d-cells, .d-xrec .d-cells { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .d-cell { padding: var(--d-s-2) var(--d-s-3); }
  .d-toc { grid-template-columns: minmax(0, 1fr); }
  .d-toc ol { columns: 2; }
  .d-kv th { width: auto; display: block; padding-bottom: 0; border-bottom: 0; }
  .d-kv td { display: block; padding-top: var(--d-s-1); }
  .d-kv tr { display: block; border-top: var(--d-line) solid var(--d-hair); }
  .d-kv tr:first-child > * { border-top: 0; }
  .d-kv th, .d-kv td { border-bottom: 0; }
  .d-table--stack thead { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  .d-table--stack, .d-table--stack tbody, .d-table--stack tr, .d-table--stack td { display: block; width: auto; }
  .d-table--stack tr { padding: var(--d-s-2) 0; border-bottom: var(--d-line) solid var(--d-hair); }
  .d-table--stack td { border: 0; padding: var(--d-s-0) 0; }
  .d-table--stack tr.d-grp { padding: 0; border-bottom: 0; }
  .d-table--stack tr.d-grp th { display: block; }
  .d-table--stack .d-nowrap { white-space: normal; overflow-wrap: anywhere; }
  .d-table--stack td[data-k] { display: grid; grid-template-columns: var(--d-stack-k) minmax(0, 1fr); gap: var(--d-s-2); align-items: baseline; }
  .d-table--stack td[data-k]::before { content: attr(data-k); font: 600 var(--d-fs-2xs)/1.3 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; color: var(--d-steel); }
  .d-kb { grid-template-columns: minmax(0, 1fr); gap: var(--d-s-2); }
  .d-kbplate { justify-self: start; grid-auto-flow: column; }
  .d-kbplate > span:first-child { padding: 0 var(--d-s-2); display: flex; align-items: center; }
  .d-kb__body { grid-template-columns: minmax(0, 1fr); gap: var(--d-s-1); }
  .d-kb__body dd { margin-bottom: var(--d-s-2); }
  .d-files li { grid-template-columns: auto minmax(0, 1fr); }
  .d-files__where { grid-column: 2; text-align: left; }
  .d-notice { grid-template-columns: minmax(0, 1fr); }
  .d-notice__k { flex-direction: row; justify-content: flex-start; border-right: 0; border-bottom: var(--d-line-2) solid var(--d-edge); padding: var(--d-s-2) var(--d-s-3); }
  .d-notice__k .d-ico { width: var(--d-s-4); height: var(--d-s-4); }
}

}

/* ---------------------------------------------------------------------
   PRINT. The browser's Print gives the same pages the PDF renderer makes:
   a running header from page 2, a footer with page x of y, and the
   sensitive notice in the header of every page when it applies.
   --------------------------------------------------------------------- */
@media print {
  .doc { background: var(--d-paper); }
  .d-desk { padding: 0; }
  .d-sheet { max-width: none; padding: 0; box-shadow: none; gap: var(--d-s-5); }
  .doc a { color: var(--d-ink); text-decoration: none; }
  .doc p, .doc li, .doc dd { orphans: 3; widows: 3; }
  .d-comp__head { break-inside: avoid; }
  .d-foot { display: none; }
  .d-sec, .d-comp { break-inside: auto; }
  .d-h2, .d-h3, .d-h4, .d-comp__head { break-after: avoid; }
  .d-kb, .d-cs, .d-fig, .d-plate, .d-notice, .d-xrec, .d-pre { break-inside: avoid; }
  .d-toc a { color: var(--d-ink); }
}

/* ---------------------------------------------------------------------
   RICH TEXT. What a field's formatted text may hold beyond the sample's
   paragraphs and numbered lists, set in the sample's terms.
   --------------------------------------------------------------------- */
.d-prose ul, .d-kb__body dd ul { list-style: disc; padding-left: var(--d-s-5); }
.d-prose ul li + li { margin-top: var(--d-s-1); }
.d-prose li > * + * { margin-top: var(--d-s-1); }
.d-h5 { font: 700 var(--d-fs-base)/1.3 var(--d-f-body); }
.d-h6 { font: 600 var(--d-fs-md)/1.3 var(--d-f-body); color: var(--d-steel); }
.d-pre { margin: 0; padding: var(--d-s-2) var(--d-s-3); background: var(--d-code-bg); border: var(--d-line) solid var(--d-hair); border-radius: var(--d-r-1); white-space: pre-wrap; overflow-wrap: anywhere; }
.d-pre code { background: none; border: 0; padding: 0; }
.d-quote { margin: 0; padding-left: var(--d-s-3); border-left: var(--d-line-3) solid var(--d-hair-strong); color: var(--d-steel); display: flex; flex-direction: column; gap: var(--d-s-2); }
.d-see { font-size: var(--d-fs-sm); color: var(--d-steel); }

/* With sensitive fields included, every printed page says so in its header (the @page rules are written per export) */
.is-sensitive .d-sheet { page: sensitive; }
html[data-paper="a4"] .doc { --d-paper-w: var(--d-paper-a4); }

@media (forced-colors: active) {
  .d-class, .d-no, .d-kbplate > span:first-child, .d-env--prd, .d-ftype--img, .d-notice__k, .d-tag--warn, .d-tag--crit { forced-color-adjust: none; background: CanvasText; color: Canvas; border: var(--d-line) solid CanvasText; }
}
@media (prefers-reduced-motion: reduce) {
  * { scroll-behavior: auto !important; transition: none !important; animation: none !important; }
}
~~~~

In `src/Vitals.Export/Vitals.Export.csproj`, replace:

~~~~xml
  <ItemGroup>
    <!-- The JSON Schema of the JSON export, served at GET exports/schema/v1 (sub-project 3 spec 3a). -->
    <EmbeddedResource Include="Json\vitals.export.v1.schema.json" LogicalName="Vitals.Export.vitals.export.v1.schema.json" />
  </ItemGroup>
</Project>
~~~~

with:

~~~~xml
  <ItemGroup>
    <!-- The JSON Schema of the JSON export, served at GET exports/schema/v1 (sub-project 3 spec 3a). -->
    <EmbeddedResource Include="Json\vitals.export.v1.schema.json" LogicalName="Vitals.Export.vitals.export.v1.schema.json" />
    <!-- The HTML export's stylesheet, from the approved sample docs/design-samples/sub-project-3/exported-system.html. -->
    <EmbeddedResource Include="Html\export.css" LogicalName="Vitals.Export.Html.export.css" />
    <!-- The app's fonts (@fontsource, SIL Open Font License 1.1, licences beside them), embedded in HTML exports. -->
    <EmbeddedResource Include="Fonts\*.woff2" LogicalName="Vitals.Export.Fonts.%(Filename)%(Extension)" />
  </ItemGroup>
</Project>
~~~~

- [ ] **Step 5: The renderer**

Create `src/Vitals.Export/Html/HtmlStyles.cs`:

~~~~csharp
using System.Globalization;
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.Html;

/// <summary>
/// The stylesheet an HTML export carries: the embedded fonts as <c>@font-face</c> rules with <c>data:</c> URIs, the
/// export theme stylesheet (<c>export.css</c>, from the approved sample), the theme's values, and the <c>@page</c> rules
/// written for this export (its name, the organization, the date and the footer line in the page margins). Text that
/// goes into a CSS string is escaped, so nothing in a record or a theme can end the string or the style element.
/// </summary>
internal static class HtmlStyles
{
    private const string SheetResource = "Vitals.Export.Html.export.css";

    private static readonly Lazy<string> StaticSheet = new(() => Resource(SheetResource));

    /// <summary>The fonts VITALS ships, each family's weights as the app's tokens use them.</summary>
    private static readonly (string Family, int Weight, string File)[] Faces =
    [
        (ExportFonts.BarlowCondensed, 500, "barlow-condensed-latin-500-normal.woff2"),
        (ExportFonts.BarlowCondensed, 600, "barlow-condensed-latin-600-normal.woff2"),
        (ExportFonts.BarlowCondensed, 700, "barlow-condensed-latin-700-normal.woff2"),
        (ExportFonts.MartianMono, 400, "martian-mono-latin-400-normal.woff2"),
        (ExportFonts.MartianMono, 500, "martian-mono-latin-500-normal.woff2"),
        (ExportFonts.PublicSans, 400, "public-sans-latin-400-normal.woff2"),
        (ExportFonts.PublicSans, 500, "public-sans-latin-500-normal.woff2"),
        (ExportFonts.PublicSans, 600, "public-sans-latin-600-normal.woff2"),
        (ExportFonts.PublicSans, 700, "public-sans-latin-700-normal.woff2"),
    ];

    private static readonly Lazy<Dictionary<string, string>> FontData = new(() =>
        Faces.ToDictionary(f => f.File, f => Convert.ToBase64String(Bytes($"Vitals.Export.Fonts.{f.File}"))));

    public static string Sheet(ExportDocument document, ExportTheme theme)
    {
        var head = theme.SafeHeadingFont;
        var body = theme.SafeBodyFont;
        var families = new HashSet<string> { head, body, ExportFonts.MartianMono };
        var css = new StringBuilder();
        foreach (var face in Faces.Where(f => families.Contains(f.Family)))
        {
            css.Append(CultureInfo.InvariantCulture, $"@font-face {{ font-family: \"{face.Family}\"; font-style: normal; font-weight: {face.Weight}; font-display: swap; src: url(data:font/woff2;base64,{FontData.Value[face.File]}) format(\"woff2\"); }}\n");
        }

        css.Append(StaticSheet.Value.TrimEnd()).Append("\n\n/* The theme */\n")
            .Append(CultureInfo.InvariantCulture, $".doc {{ --d-accent: {theme.SafeAccent}; --d-on-accent: #FFFFFF; --d-f-head: {ExportFonts.Stack(head)}; --d-f-body: {ExportFonts.Stack(body)}; }}\n");
        css.Append(Pages(document, theme));
        return css.ToString();
    }

    /// <summary>The page margin boxes: from page 2 the record and the organization; on every page the export and page x of y.</summary>
    private static string Pages(ExportDocument document, ExportTheme theme)
    {
        var head = $"\"{theme.SafeHeadingFont}\", \"Arial Narrow\", sans-serif";
        var footer = ExportWording.ExportedBy(document) + (string.IsNullOrWhiteSpace(theme.FooterLine) ? string.Empty : $"  ·  {theme.FooterLine.Trim()}");
        var size = theme.Paper == PaperSize.A4 ? "A4" : "letter";
        return "\n/* Pages, written for this export */\n"
            + $"@page {{\n  size: {size};\n  margin: 18mm 16mm 20mm;\n"
            + $"  @top-left {{ content: {Quote($"{document.Title.Name} · {document.Title.KindText}")}; font: 600 8pt {head}; letter-spacing: 0.12em; text-transform: uppercase; color: #5A6675; vertical-align: bottom; padding-bottom: 3mm; }}\n"
            + $"  @top-right {{ content: {Quote(theme.OrganizationText)}; font: 600 8pt {head}; letter-spacing: 0.12em; text-transform: uppercase; color: #111B27; vertical-align: bottom; padding-bottom: 3mm; }}\n"
            + $"  @bottom-left {{ content: {Quote(footer)}; font: 400 7.5pt \"{theme.SafeBodyFont}\", Arial, sans-serif; color: #5A6675; vertical-align: top; padding-top: 3mm; }}\n"
            + "  @bottom-right { content: \"Page \" counter(page) \" of \" counter(pages); font: 500 7.5pt \"Martian Mono\", Consolas, monospace; color: #111B27; vertical-align: top; padding-top: 3mm; }\n"
            + "}\n"
            + "@page :first {\n  @top-left { content: none; }\n  @top-right { content: none; }\n}\n"
            + $"@page sensitive {{\n  @top-center {{ content: \"▲  Contains sensitive fields (metadata only)\"; font: 700 7.5pt {head}; letter-spacing: 0.1em; text-transform: uppercase; color: #111B27; vertical-align: bottom; padding-bottom: 2.5mm; border-bottom: 1mm solid #F2A900; width: 62mm; }}\n}}\n";
    }

    /// <summary>
    /// A CSS string holding <paramref name="text"/> exactly: quotes, backslashes, angle brackets, ampersands and control
    /// characters are written as escapes, so the string can't end early and no <c>&lt;/style&gt;</c> can appear.
    /// </summary>
    internal static string Quote(string text)
    {
        var css = new StringBuilder("\"");
        foreach (var c in text)
        {
            if (c is '"' or '\\' or '<' or '>' or '&' or '\'' || char.IsControl(c))
            {
                css.Append('\\').Append(((int)c).ToString("X", CultureInfo.InvariantCulture)).Append(' ');
            }
            else
            {
                css.Append(c);
            }
        }

        return css.Append('"').ToString();
    }

    private static string Resource(string name)
    {
        using var reader = new StreamReader(new MemoryStream(Bytes(name)), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Bytes(string name)
    {
        using var stream = typeof(HtmlStyles).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing from the Vitals.Export assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
~~~~

Create `src/Vitals.Export/Html/HtmlRenderer.cs`:

~~~~csharp
using System.Globalization;
using System.Net;
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.Html;

/// <summary>
/// The HTML export (sub-project 3 spec 3a): one stand-alone file in the look of the approved sample
/// <c>docs/design-samples/sub-project-3/exported-system.html</c>. The theme's stylesheet is inline, the app's fonts and
/// every image are <c>data:</c> URIs, so it reads the same offline, and print rules give pages with a running head, a
/// footer and page numbers. A Content-Security-Policy in the file allows no script and nothing from outside it. Every
/// piece of text is HTML-encoded, links are http, https or mailto only, and images are PNG, JPEG, GIF or WebP from the
/// record's own attachments.
/// </summary>
public static class HtmlRenderer
{
    public const string ContentType = "text/html; charset=utf-8";

    /// <summary>No script, no requests, no forms and no base address: only the file's own styles, fonts and images.</summary>
    public const string ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'";

    public static RenderedExport Render(ExportDocument document, ExportTheme theme) =>
        new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "html"), ContentType, Encoding.UTF8.GetBytes(Html(document, theme)));

    /// <summary>The whole file as text.</summary>
    public static string Html(ExportDocument document, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(theme);
        return new Writer(document, theme).Write();
    }

    private sealed class Writer(ExportDocument document, ExportTheme theme)
    {
        private readonly StringBuilder _out = new();
        private int _cards;

        private ExportTitle Title => document.Title;

        private ExportFacts Facts => document.Facts;

        public string Write()
        {
            var classes = Facts.ContainsSensitive ? "doc is-sensitive" : "doc";
            _out.Append("<!doctype html>\n")
                .Append($"<html lang=\"en\" class=\"{classes}\" data-paper=\"{(theme.Paper == PaperSize.A4 ? "a4" : "letter")}\">\n")
                .Append("<head>\n<meta charset=\"utf-8\">\n")
                .Append($"<meta http-equiv=\"Content-Security-Policy\" content=\"{ContentSecurityPolicy}\">\n")
                .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
                .Append("<meta name=\"referrer\" content=\"no-referrer\">\n")
                .Append($"<meta name=\"author\" content=\"{E(Facts.ExportedBy)}\">\n")
                .Append("<meta name=\"generator\" content=\"VITALS\">\n")
                .Append($"<title>{E(Title.Name)} · {E(theme.OrganizationText)}</title>\n")
                .Append("<style>\n").Append(HtmlStyles.Sheet(document, theme)).Append("</style>\n</head>\n<body>\n")
                .Append(Symbols)
                .Append("<main class=\"d-desk\">\n<article class=\"d-sheet\" aria-labelledby=\"doc-title\">\n");
            RunningHead();
            Plate();
            if (Facts.ContainsSensitive)
            {
                Notice();
            }

            Contents();
            foreach (var section in document.Sections)
            {
                Section(section);
            }

            ExportRecord();
            _out.Append($"<footer class=\"d-foot\"><span>{E(FooterText())}</span><span>{E(ExportWording.ExportedBy(document))}</span></footer>\n")
                .Append("</article>\n</main>\n</body>\n</html>\n");
            return _out.ToString();
        }

        private const string Symbols =
            "<svg width=\"0\" height=\"0\" style=\"position:absolute\" aria-hidden=\"true\" focusable=\"false\">\n"
            + "  <symbol id=\"d-lock\" viewBox=\"0 0 24 24\"><rect x=\"5\" y=\"11\" width=\"14\" height=\"10\" rx=\"1\"/><path d=\"M8 11V7a4 4 0 0 1 8 0v4\"/></symbol>\n"
            + "  <symbol id=\"d-pin\" viewBox=\"0 0 24 24\"><path d=\"M9 3h6l-1 6 4 4H6l4-4z\"/><path d=\"M12 13v8\"/></symbol>\n"
            + "  <symbol id=\"d-cert\" viewBox=\"0 0 24 24\"><rect x=\"3\" y=\"4\" width=\"18\" height=\"12\" rx=\"1\"/><path d=\"M7 8h10M7 11.5h5\"/><circle cx=\"16\" cy=\"14\" r=\"2.5\"/><path d=\"M14.5 16l-.5 4.5 2-1 2 1-.5-4.5\"/></symbol>\n"
            + "  <symbol id=\"d-key\" viewBox=\"0 0 24 24\"><circle cx=\"8\" cy=\"15\" r=\"4\"/><path d=\"M11 12l9-9M16.5 6.5l3 3M14 9l2 2\"/></symbol>\n"
            + "</svg>\n";

        /// <summary>The theme's footer line, else the organization (or VITALS).</summary>
        private string FooterText() => string.IsNullOrWhiteSpace(theme.FooterLine) ? theme.OrganizationText : theme.FooterLine.Trim();

        private void RunningHead()
        {
            var logo = theme.SafeLogo is { } image ? $"<img src=\"{DataUri(image.ContentType, image.Content)}\" alt=\"\">" : string.Empty;
            _out.Append($"<header class=\"d-run\"><span class=\"d-org\">{logo}<span class=\"d-org__name\">{E(theme.OrganizationText)}</span></span><span>{E(ExportWording.RunningHead(document))}</span></header>\n");
        }

        private void Plate()
        {
            _out.Append($"<section class=\"d-plate\" aria-label=\"{E(Title.Name)} at a glance\">\n")
                .Append($"<div class=\"d-plate__strip\"><span>VITALS · {E(Title.KindText)}</span><span>{E($"{Title.TemplateName} template v{Title.TemplateVersion}")}</span><span>Exported {E(ExportText.Moment(Facts.ExportedAt))}</span></div>\n")
                .Append("<div class=\"d-plate__body\">\n");
            var cycle = Title.ReviewCycleDays is { } days ? $", reviewed every {ExportText.Days(days)}" : string.Empty;
            _out.Append($"<div class=\"d-class\" role=\"img\" aria-label=\"{E($"Class {Title.ClassCode ?? "not set"}{cycle}")}\"><span class=\"d-class__k\">Class</span><span class=\"d-class__v\">{E(Title.ClassCode ?? "–")}</span><span class=\"d-class__f\">{E(ExportWording.ReviewCycle(Title))}</span></div>\n")
                .Append("<div class=\"d-plate__main\">\n<div class=\"d-plate__title\">");
            if (!Title.IsSystem)
            {
                var parent = Title.ParentName is null ? Title.SystemName : $"{Title.ParentName} in {Title.SystemName}";
                _out.Append($"<p class=\"d-parent\"><span>Component of</span><span>{E(parent ?? string.Empty)}</span></p>");
            }

            _out.Append($"<h1 id=\"doc-title\">{E(Title.Name)}</h1>");
            if (Title.IsArchived)
            {
                _out.Append("<p><span class=\"d-archived\">Archived</span></p>");
            }

            if (Title.Aliases.Count > 0)
            {
                _out.Append("<p class=\"d-aka\"><span>Also known as</span>").Append(string.Concat(Title.Aliases.Select(a => $"<span>{E(a)}</span>"))).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(Title.ShortDescription))
            {
                _out.Append($"<p class=\"d-plate__desc\">{E(Title.ShortDescription)}</p>");
            }

            _out.Append("</div>\n<dl class=\"d-cells\">\n");
            foreach (var pinned in Title.Pinned)
            {
                Cell($"<svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-pin\"/></svg>{E(pinned.Label)}", Value(pinned.Value));
            }

            if (Title.TypeLabel is not null)
            {
                Cell("Type", E(Title.TypeLabel));
            }

            if (Title.OwnerName is not null)
            {
                Cell("Owner", E(Title.OwnerName) + (Title.OwnerEmail is null ? string.Empty : $"<small>{E(Title.OwnerEmail)}</small>"));
            }

            Cell("Template", E($"{Title.TemplateName} (v{Title.TemplateVersion})"));
            Cell("Last reviewed", Title.LastReviewedAt is { } at ? $"{E(ExportText.Day(at))}<small>{E(ExportWording.LastReviewed(Title, Facts.Day))}</small>" : E(ExportWording.LastReviewed(Title, Facts.Day)));
            var note = ExportWording.NextReviewNote(Title);
            Cell("Next review due", E(ExportText.Day(Title.NextReviewDue)) + (note.Length > 0 ? $"<small>{E(note)}</small>" : string.Empty));
            _out.Append("</dl>\n</div>\n</div>\n")
                .Append("<div class=\"d-plate__foot\"><span class=\"d-incl\"><span class=\"d-label\">In this file</span>")
                .Append(string.Concat(ExportWording.InThisFile(document).Select(p => p.On ? $"<span>{E(p.Text)}</span>" : $"<span class=\"is-off\">{E(p.Text)}</span>")))
                .Append("</span></div>\n</section>\n");
        }

        private void Cell(string label, string value) =>
            _out.Append($"<div class=\"d-cell\"><dt class=\"d-label\">{label}</dt><dd>{value}</dd></div>\n");

        private void Notice() =>
            _out.Append("<section class=\"d-notice\" aria-labelledby=\"sens-h\">")
                .Append("<div class=\"d-notice__k\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-lock\"/></svg>Sensitive</div>")
                .Append($"<div class=\"d-notice__txt\"><strong id=\"sens-h\">{E(ExportWording.SensitiveTitle)}</strong><p>{E(ExportWording.SensitiveText(theme))}</p></div>")
                .Append("</section>\n");

        private void Contents()
        {
            _out.Append("<nav class=\"d-toc\" aria-labelledby=\"toc-h\"><span class=\"d-label\" id=\"toc-h\">Contents</span><ol>");
            var n = 0;
            foreach (var section in document.Numbered)
            {
                _out.Append($"<li><span>{Number(++n)}</span><a href=\"#{E(section.Anchor)}\">{E(section.Title)}</a></li>");
            }

            if (document.SensitiveLeftOut)
            {
                _out.Append("<li class=\"is-out\"><span aria-hidden=\"true\">—</span><span>Certificates and secrets <em>left out</em></span></li>");
            }

            _out.Append("</ol></nav>\n");
        }

        private int _number;

        private void Section(ExportSection section)
        {
            if (section.IsLeftOut)
            {
                _out.Append("<section class=\"d-left-out\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-lock\"/></svg>")
                    .Append($"<span><strong>{E(ExportWording.LeftOutTitle)}</strong> {E(ExportWording.LeftOutText(document))}</span></section>\n");
                return;
            }

            var heading = E($"h-{section.Anchor}");
            var end = section.RecordOnly
                ? "<span class=\"d-local\">Added to this record</span>"
                : section.EndNote is { Length: > 0 } note ? $"<span class=\"d-h2__end\">{E(note)}</span>" : string.Empty;
            _out.Append($"<section class=\"d-sec\" id=\"{E(section.Anchor)}\" aria-labelledby=\"{heading}\">\n")
                .Append($"<h2 class=\"d-h2\" id=\"{heading}\"><span class=\"d-no\">{Number(++_number)}</span>{E(section.Title)}{end}</h2>\n");
            if (section.Blocks.Any(b => b is KnowledgeEntryBlock))
            {
                _out.Append("<div>\n").Append(Blocks(section.Blocks, 3)).Append("</div>\n");
            }
            else
            {
                _out.Append(Blocks(section.Blocks, 3));
            }

            _out.Append("</section>\n");
        }

        private void ExportRecord()
        {
            var format = Facts.Options.Format switch
            {
                ExportFormat.Html => "HTML, one file",
                var other => ExportFormats.Label(other),
            };
            _out.Append("<section class=\"d-xrec\" aria-labelledby=\"xrec-h\">")
                .Append("<div class=\"d-plate__strip\"><span id=\"xrec-h\">Export record</span><span>vitals.export/v1</span></div>\n<dl class=\"d-cells\">\n");
            Cell("Exported", E(ExportText.Moment(Facts.ExportedAt)));
            Cell("By", E(Facts.ExportedBy));
            if (!string.IsNullOrWhiteSpace(theme.OrganizationName))
            {
                Cell("Organization", E(theme.OrganizationName.Trim()));
            }

            Cell("Format", E(format));
            Cell("Included", E(ExportWording.Included(document)));
            Cell("Record last changed", E(ExportWording.LastChanged(document)));
            _out.Append($"</dl>\n<p class=\"d-xrec__note\">{E(ExportWording.CopyNote(document))}</p></section>\n");
        }

        /// <summary>
        /// Blocks in order. Paragraphs, lists, code, quotes and rich-text headings that follow one another share one
        /// prose column; anything with a heading of its own takes <paramref name="level"/>.
        /// </summary>
        private string Blocks(IReadOnlyList<ExportBlock> blocks, int level)
        {
            var html = new StringBuilder();
            var prose = new List<ExportBlock>();
            void FlushProse()
            {
                if (prose.Count > 0)
                {
                    html.Append("<div class=\"d-prose\">").Append(string.Concat(prose.Select(Prose))).Append("</div>\n");
                    prose.Clear();
                }
            }

            foreach (var block in blocks)
            {
                if (block is ParagraphBlock or ListBlock or CodeBlock or QuoteBlock or HeadingBlock)
                {
                    prose.Add(block);
                    continue;
                }

                FlushProse();
                html.Append(block switch
                {
                    KeyValueBlock kv => KeyValues(kv.Rows),
                    TableBlock t => Table(t),
                    CardBlock c => Card(c, level),
                    ImageBlock i => Image(i),
                    FileListBlock f => Files(f),
                    ComponentBlock c => Component(c),
                    KnowledgeEntryBlock k => Entry(k),
                    ValueSlotBlock v => Slot(v),
                    _ => string.Empty,
                });
            }

            FlushProse();
            return html.ToString();
        }

        private string Prose(ExportBlock block) => block switch
        {
            ParagraphBlock p => $"<p>{Inlines(p.Inlines)}</p>",
            HeadingBlock h => h.Level == 1 ? $"<h5 class=\"d-h5\">{E(h.Text)}</h5>" : $"<h6 class=\"d-h6\">{E(h.Text)}</h6>",
            ListBlock l => $"<{(l.Ordered ? "ol" : "ul")}>{string.Concat(l.Items.Select(item => $"<li>{Item(item)}</li>"))}</{(l.Ordered ? "ol" : "ul")}>",
            CodeBlock c => $"<pre class=\"d-pre\"><code>{E(c.Text)}</code></pre>",
            QuoteBlock q => $"<blockquote class=\"d-quote\">{string.Concat(q.Blocks.Select(Prose))}</blockquote>",
            ImageBlock i => Image(i),
            TableBlock t => Table(t),
            _ => string.Empty,
        };

        /// <summary>A list item: its paragraph's text alone, or its blocks.</summary>
        private string Item(IReadOnlyList<ExportBlock> blocks) =>
            blocks is [ParagraphBlock only] ? Inlines(only.Inlines) : string.Concat(blocks.Select(Prose));

        /// <summary>A field's value in a cell: a paragraph's text alone, else its blocks in a prose column.</summary>
        private string Value(IReadOnlyList<ExportBlock> blocks) => blocks switch
        {
            [ParagraphBlock only] => Inlines(only.Inlines),
            [ValueSlotBlock slot] => Slot(slot),
            _ => $"<div class=\"d-prose\">{string.Concat(blocks.Select(b => b is ParagraphBlock or ListBlock or CodeBlock or QuoteBlock or HeadingBlock or ImageBlock or TableBlock ? Prose(b) : Blocks([b], 5)))}</div>",
        };

        private string KeyValues(IReadOnlyList<KeyValueRow> rows) =>
            "<table class=\"d-kv\"><tbody>"
            + string.Concat(rows.Select(r => $"<tr><th scope=\"row\">{E(r.Label)}</th><td>{Value(r.Value)}{(r.Note is { Length: > 0 } note ? $" <small>· {E(note)}</small>" : string.Empty)}</td></tr>"))
            + "</tbody></table>\n";

        private string Table(TableBlock table)
        {
            var html = new StringBuilder("<table class=\"d-table d-table--stack\">");
            var headed = table.Columns.Any(c => c.Header.Length > 0);
            if (headed)
            {
                html.Append("<thead><tr>");
                foreach (var column in table.Columns)
                {
                    html.Append($"<th scope=\"col\"{WidthClass(column.Width)}>{E(column.Header)}</th>");
                }

                html.Append("</tr></thead>");
            }

            html.Append("<tbody>");
            foreach (var row in table.Rows)
            {
                if (row is ExportGroupRow group)
                {
                    html.Append($"<tr class=\"d-grp\"><th scope=\"colgroup\" colspan=\"{table.Columns.Count}\">{E(group.Label)}{(group.Note is { } note ? $"<span>{E(note)}</span>" : string.Empty)}</th></tr>");
                }
                else if (row is ExportDataRow data)
                {
                    html.Append("<tr>");
                    for (var i = 0; i < table.Columns.Count; i++)
                    {
                        var column = table.Columns[i];
                        var cell = i < data.Cells.Count ? Inlines(data.Cells[i], inTable: true) : string.Empty;
                        if (column.Width == ColumnWidth.Link && cell.Length > 0)
                        {
                            cell = $"<span class=\"d-label\">{cell}</span>";
                        }

                        html.Append(column.Header.Length > 0 ? $"<td data-k=\"{E(column.Header)}\">{cell}</td>" : $"<td>{cell}</td>");
                    }

                    html.Append("</tr>");
                }
            }

            return html.Append("</tbody></table>\n").ToString();
        }

        private static string WidthClass(ColumnWidth width) => width switch
        {
            ColumnWidth.Ip => " class=\"d-col-ip\"",
            ColumnWidth.Phone => " class=\"d-col-phone\"",
            ColumnWidth.Link => " class=\"d-col-link\"",
            _ => string.Empty,
        };

        private string Card(CardBlock card, int level)
        {
            var id = $"cs-{++_cards}";
            var (icon, kind) = card.Kind == CardKind.Certificate ? ("d-cert", "Certificate") : ("d-key", "Secret");
            var tag = card.Tag is { } t
                ? $"<span class=\"d-tag {(t.Severity == ExpirySeverity.Warning ? "d-tag--warn" : "d-tag--crit")}\"><span>{E(t.Label)}</span><span>{E(t.DaysText)}</span></span>"
                : string.Empty;
            return $"<article class=\"d-cs\" aria-labelledby=\"{id}\"><div class=\"d-cs__head\"><span class=\"d-kind\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#{icon}\"/></svg>{kind}</span>"
                + $"<h{level} class=\"d-cs__name\" id=\"{id}\">{E(card.Title)}</h{level}>{tag}</div>"
                + KeyValues(card.Rows)
                + "</article>\n";
        }

        private static string Slot(ValueSlotBlock slot) =>
            $"<span class=\"d-slot{(slot.Stored ? string.Empty : " d-slot--none")}\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-lock\"/></svg>{E(slot.Text)}</span>";

        private string Component(ComponentBlock component)
        {
            var html = new StringBuilder($"<article class=\"d-comp\" aria-labelledby=\"{E(component.Anchor)}\">\n<div class=\"d-comp__head\">")
                .Append($"<span class=\"d-comp__k\">{E(component.Kicker)}</span>")
                .Append($"<div class=\"d-comp__name\"><h3 class=\"d-h3\" id=\"{E(component.Anchor)}\">{E(component.Name)}</h3><span class=\"d-comp__kinds\">")
                .Append(string.Concat(component.Kinds.Select(k => $"<span class=\"d-kind\">{E(k)}</span>")))
                .Append("</span>")
                .Append(component.IsArchived ? "<span class=\"d-archived\">Archived</span>" : string.Empty)
                .Append("</div>");
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                html.Append($"<p class=\"d-comp__desc\">{E(component.ShortDescription)}</p>");
            }

            html.Append("</div>\n");
            foreach (var part in component.Parts)
            {
                html.Append($"<div class=\"d-comp__part\">\n<h4 class=\"d-h4\">{E(part.Title)}</h4>\n").Append(Blocks(part.Blocks, 5)).Append("</div>\n");
            }

            return html.Append("</article>\n").ToString();
        }

        private string Entry(KnowledgeEntryBlock entry)
        {
            var digits = entry.Number.StartsWith("KB-", StringComparison.Ordinal) ? entry.Number[3..] : entry.Number;
            var titleId = $"{entry.Anchor}-t";
            var html = new StringBuilder($"<article class=\"d-kb\" id=\"{E(entry.Anchor)}\" aria-labelledby=\"{E(titleId)}\">")
                .Append($"<span class=\"d-kbplate\" aria-hidden=\"true\"><span>KB</span><span>{E(digits)}</span></span><div>")
                .Append($"<h3 class=\"d-kb__title\" id=\"{E(titleId)}\"><span class=\"d-sr\">{E(entry.Number)} </span>{E(entry.Title)}</h3>")
                .Append("<p class=\"d-kb__meta\">");
            if (entry.RecordName is { } on)
            {
                html.Append($"<span class=\"d-chip\">{E(on)}</span>");
            }

            html.Append($"<span>{E(ExportWording.EntryDate(entry))}</span>");
            if (entry.Tags.Count > 0)
            {
                html.Append($"<span class=\"d-tagword\">{E(string.Join(" · ", entry.Tags))}</span>");
            }

            html.Append("</p><dl class=\"d-kb__body\">");
            foreach (var row in entry.Body)
            {
                html.Append($"<dt class=\"d-label\">{E(row.Label)}</dt><dd>{Value(row.Value)}</dd>");
            }

            return html.Append("</dl></div></article>\n").ToString();
        }

        private static string Image(ImageBlock image)
        {
            var file = image.Attachment;
            if (file.Content is not { } content || !file.IsImage)
            {
                return $"<p class=\"d-see\">See attachment <span class=\"d-mono\">{E(file.FileName)}</span></p>";
            }

            var caption = image.Captioned
                ? $"<figcaption><span class=\"d-ftype d-ftype--img\" aria-hidden=\"true\">{E(ExportImages.Extension(file.FileName))}</span><span class=\"d-mono\">{E(file.FileName)}</span><span>{E(ExportWording.FileFacts(file))}</span></figcaption>"
                : string.Empty;
            return $"<figure class=\"d-fig\"><img src=\"{DataUri(file.ContentType, content)}\" alt=\"{E(image.Alt)}\">{caption}</figure>\n";
        }

        private static string Files(FileListBlock list) =>
            "<ul class=\"d-files\" aria-label=\"Other attachments\">"
            + string.Concat(list.Files.Select(f =>
                $"<li><span class=\"d-ftype\" aria-hidden=\"true\">{E(ExportImages.Extension(f.FileName))}</span><span><span class=\"d-mono\">{E(f.FileName)}</span><small>{E(ExportWording.FileFacts(f))}</small></span><span class=\"d-files__where\">{E(ExportWording.NotCarried(f))}</span></li>"))
            + "</ul>\n";

        /// <summary>Runs as HTML: each piece of text encoded, styles as the sample's elements, links to checked addresses only.</summary>
        /// <remarks>
        /// Secondary text is small print after something else, or quiet text on its own ("None"). In a table, data in the
        /// monospaced font (a host name, a phone number) keeps to one line.
        /// </remarks>
        private static string Inlines(IReadOnlyList<ExportInline> inlines, bool inTable = false)
        {
            var html = new StringBuilder();
            for (var i = 0; i < inlines.Count; i++)
            {
                var inline = inlines[i];
                html.Append(inline switch
                {
                    TextRun { Style: TextStyle.Muted } alone when i == 0 => $"<span class=\"d-muted\">{E(alone.Text)}</span>",
                    TextRun mono when inTable && mono.Style == TextStyle.Mono && !mono.Text.Contains(' ', StringComparison.Ordinal) && mono.Text.Length <= 40 => $"<span class=\"d-mono d-nowrap\">{E(mono.Text)}</span>",
                    TextRun run => Styled(E(run.Text), run.Style),
                    LinkRun link => Styled($"<a{((link.Style & TextStyle.Mono) != 0 ? " class=\"d-mono\"" : string.Empty)} href=\"{E(link.Href)}\" rel=\"noreferrer\">{E(link.Text)}</a>", link.Style & ~TextStyle.Mono),
                    LineBreak => "<br>",
                    _ => string.Empty,
                });
            }

            return html.ToString();
        }

        private static string Styled(string html, TextStyle style)
        {
            if ((style & TextStyle.Code) != 0)
            {
                html = $"<code>{html}</code>";
            }

            if ((style & TextStyle.Mono) != 0)
            {
                html = $"<span class=\"d-mono\">{html}</span>";
            }

            if ((style & TextStyle.Italic) != 0)
            {
                html = $"<em>{html}</em>";
            }

            if ((style & TextStyle.Bold) != 0)
            {
                html = $"<strong>{html}</strong>";
            }

            if ((style & TextStyle.Muted) != 0)
            {
                html = $"<small>{html}</small>";
            }

            return html;
        }

        private static string Number(int n) => n.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Text for HTML: <c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c>, quotes and apostrophes encoded, so it is text in an element or an attribute.</summary>
    internal static string E(string text) => WebUtility.HtmlEncode(text);

    /// <summary>A data URI for an image whose type the export allows.</summary>
    internal static string DataUri(string contentType, byte[] content) =>
        ExportImages.IsImageType(contentType) || contentType == "font/woff2"
            ? $"data:{contentType};base64,{Convert.ToBase64String(content)}"
            : throw new ArgumentException($"{contentType} is not a type an export embeds.", nameof(contentType));
}
~~~~

In `src/Vitals.Export/ExportRenderer.cs`, replace:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Json;
using Vitals.Export.Markdown;
~~~~

with:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Html;
using Vitals.Export.Json;
using Vitals.Export.Markdown;
~~~~

In `src/Vitals.Export/ExportRenderer.cs`, replace:

~~~~csharp
        ArgumentNullException.ThrowIfNull(theme);
        return bundle.Facts.Options.Format switch
        {
            ExportFormat.Markdown => MarkdownRenderer.Render(bundle.Document),
            ExportFormat.Json => JsonExporter.Render(bundle),
            _ => throw new NotSupportedException($"There is no renderer for {bundle.Facts.Options.Format} exports yet."),
~~~~

with:

~~~~csharp
        ArgumentNullException.ThrowIfNull(theme);
        return bundle.Facts.Options.Format switch
        {
            ExportFormat.Html => HtmlRenderer.Render(bundle.Document, theme),
            ExportFormat.Markdown => MarkdownRenderer.Render(bundle.Document),
            ExportFormat.Json => JsonExporter.Render(bundle),
            _ => throw new NotSupportedException($"There is no renderer for {bundle.Facts.Options.Format} exports yet."),
~~~~

- [ ] **Step 6: Write the HTML golden files, check them, and run the tests**

The golden HTML files hold about 40 KB of markup (the PNG diagram as a `data:` URI included), so they are written by the test itself, then checked by hash and read before committing: the Harbor HR file should read as the sample does, section by section.

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --no-build --filter Golden 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
shasum -a 256 tests/Vitals.Export.Tests/Golden/*.html
dotnet test tests/Vitals.Export.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:     4, Skipped:     0, Total:     4
5ab8e458222f9d1997f5c68bb30a561e74157fe31dbe2131ecbbeec8a2c5c6f0  tests/Vitals.Export.Tests/Golden/harbor-hr.html
8895ee6a9281209fed0f24723e811329476b0fadb0741ccee8cd1acaff7d82cd  tests/Vitals.Export.Tests/Golden/sqlclus01.html
Passed!  - Failed:     0, Passed:    81, Skipped:     0, Total:    81
~~~~

To look at the file itself, as someone without VITALS opens it, export Harbor HR from the running app (`curl` in the README, or the dialog in plan 3a-2) and open it beside `docs/design-samples/sub-project-3/exported-system.html`; print both to compare the pages.

- [ ] **Step 7: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/Html/export.css src/Vitals.Export/Html/HtmlStyles.cs src/Vitals.Export/Html/HtmlRenderer.cs src/Vitals.Export/Fonts src/Vitals.Export/Vitals.Export.csproj src/Vitals.Export/ExportRenderer.cs
git add tests/Vitals.Export.Tests/HtmlRendererTests.cs tests/Vitals.Export.Tests/ExportRendererTests.cs tests/Vitals.Export.Tests/Golden/harbor-hr.html tests/Vitals.Export.Tests/Golden/sqlclus01.html
git commit -m "feat(export): the HTML export, one stand-alone file in the approved look

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 7: The export endpoint and the published schema

Decisions 9, 10 and 11. `POST records/{id}/export` builds, renders, audits and sends the file; `GET exports/schema/v1`
publishes the schema. Both are in the policy table of `EndpointProtectionTests`, and the client's types are
regenerated.

**Files:**
- Create: `src/Vitals.Api/Contracts/ExportContracts.cs`, `src/Vitals.Api/Endpoints/ExportEndpoints.cs`
- Modify: `src/Vitals.Api/Program.cs`, `src/Vitals.Api/Vitals.Api.csproj`, `client/src/app/api/schema.d.ts` (regenerated)
- Test: `tests/Vitals.Api.Tests/ExportEndpointsTests.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Api.Tests/ExportEndpointsTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Seeding;
using Vitals.Export;
using Vitals.Export.Json;

namespace Vitals.Api.Tests;

/// <summary>The sample data, seeded once for the export tests (Harbor HR, SQLCLUS01 and the rest).</summary>
public sealed class SampleDataFactory : IDisposable
{
    private readonly VitalsApiFactory _factory = new();

    public SampleDataFactory()
    {
        Seeded = _factory.With(
            (StartupWork.ReferenceDataKey, "true"),
            (SampleDataSeeder.EnabledKey, "true"),
            (StartupWork.SampleDataOutsideDevelopmentKey, "true"));
    }

    public WebApplicationFactory<Program> Seeded { get; }

    public Task<Guid> IdAsync(string name) => IdAsync(Seeded, name);

    /// <summary>A record's id in <paramref name="host"/>'s own database.</summary>
    public static async Task<Guid> IdAsync(WebApplicationFactory<Program> host, string name)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Name == name).Select(r => r.Id).SingleAsync();
    }

    public void Dispose()
    {
        Seeded.Dispose();
        _factory.Dispose();
    }
}

/// <summary>POST records/{id}/export and GET exports/schema/v1 (sub-project 3 spec 4, 5, 6).</summary>
public class ExportEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>
{
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<HttpResponseMessage> ExportAsync(ApiSession session, string record, object body) =>
        await session.Client.PostAsJsonAsync($"/api/v1/records/{await samples.IdAsync(record)}/export", body);

    [Fact]
    public async Task A_reader_exports_harbor_hr_as_one_html_file_with_a_safe_name_that_no_cache_keeps()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await ExportAsync(reader, SampleData.HarborHr, new { format = "html" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"Harbor-HR-{Today}.html", response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1 id=\"doc-title\">Harbor HR</h1>", html, StringComparison.Ordinal);
        Assert.Contains($"content=\"{Vitals.Export.Html.HtmlRenderer.ContentSecurityPolicy}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Markdown_with_attachments_is_a_zip_and_json_is_the_v1_envelope()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var markdown = await ExportAsync(reader, SampleData.HarborHr, new { format = "md" });
        var json = await ExportAsync(reader, SampleData.HarborHr, new { format = "JSON", includeComponents = false, includeKnowledge = false, includeAttachments = false });

        Assert.Equal(("application/zip", $"Harbor-HR-{Today}.zip"), (markdown.Content.Headers.ContentType!.MediaType, markdown.Content.Headers.ContentDisposition!.FileNameStar));
        using var zip = new ZipArchive(await markdown.Content.ReadAsStreamAsync());
        Assert.Contains(zip.Entries, e => e.FullName == "attachments/harbor-architecture.png");
        var envelope = (await json.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(("application/json", "vitals.export/v1"), (json.Content.Headers.ContentType!.MediaType, envelope["schema"]!.GetValue<string>()));
        Assert.False(envelope.ContainsKey("components"));
        Assert.False(envelope["options"]!["includeKnowledge"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("html")]
    [InlineData("md")]
    [InlineData("json")]
    public async Task No_secret_value_reaches_any_format_even_with_sensitive_fields(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await ExportAsync(admin, SampleData.HarborHr, new { format, includeSensitive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var texts = format == "md"
            ? new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd())
            : [Encoding.UTF8.GetString(bytes)];
        Assert.All(texts, text => Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("svc_harbor_sftp", StringComparison.Ordinal) || text.Contains("svc\\_harbor\\_sftp", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_export_is_in_the_audit_log_with_its_format_options_and_file_name()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var cluster = await samples.IdAsync(SampleData.SqlClus01);

        await ExportAsync(reader, SampleData.SqlClus01, new { format = "md", includeAttachments = false, includeSensitive = true });

        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={cluster}"))!["items"]!.AsArray();
        var exported = Assert.Single(events)!;
        Assert.Equal(("System", "export"), (exported["entityType"]!.GetValue<string>(), exported["action"]!.GetValue<string>()));
        Assert.Equal(
            $$"""{"format":"md","fileName":"SQLCLUS01-{{Today}}.md","includeComponents":true,"includeKnowledge":true,"includeAttachments":false,"includeSensitive":true}""",
            exported["changes"]!.ToJsonString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"format":"pdf"}""")]
    [InlineData("""{"format":" "}""")]
    public async Task A_missing_or_unknown_format_is_a_400_at_format(string body)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export", RecordApi.RawJson(body));

        Assert.Equal(["Choose a format: html, md, json."], (await response.ErrorsAsync())["format"]);
    }

    [Fact]
    public async Task An_unknown_option_is_a_400_at_its_name()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export", RecordApi.RawJson("""{"format":"html","includeSecretValues":true}"""));

        Assert.Equal([ExportEndpoints.UnknownOptionMessage], (await response.ErrorsAsync())["includeSecretValues"]);
    }

    [Fact]
    public async Task An_unknown_record_is_a_404()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsJsonAsync($"/api/v1/records/{Guid.CreateVersion7()}/export", new { format = "html" });

        Assert.Equal("This system or component does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_export_needs_the_antiforgery_token()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        reader.SendXsrfHeader = false;

        var response = await ExportAsync(reader, SampleData.HarborHr, new { format = "html" });

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task A_file_that_cannot_be_made_says_to_try_again_and_is_not_audited()
    {
        using var failing = samples.Seeded.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IExportRenderer, FailingRenderer>()));
        var reader = await ApiSession.WithRoleAsync(failing, Roles.Reader);
        var admin = await ApiSession.AdminAsync(failing);

        var permit = await SampleDataFactory.IdAsync(failing, SampleData.PermitPortal);

        var response = await reader.Client.PostAsJsonAsync($"/api/v1/records/{permit}/export", new { format = "html" });

        Assert.Equal(ExportEndpoints.RenderFailedTitle, await response.ProblemTitleAsync(HttpStatusCode.InternalServerError));
        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={permit}"))!["items"]!.AsArray();
        Assert.Empty(events);
    }

    [Fact]
    public async Task The_json_schema_is_published_for_anyone_signed_in()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var anonymous = await ApiSession.StartAsync(samples.Seeded);

        var response = await reader.Client.GetAsync("/api/v1/exports/schema/v1");

        Assert.Equal("application/schema+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(JsonExporter.Schema, await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Client.GetAsync("/api/v1/exports/schema/v1")).StatusCode);
    }

    private sealed class FailingRenderer : IExportRenderer
    {
        public RenderedExport Render(ExportBundle bundle, ExportTheme theme) => throw new InvalidOperationException("The renderer broke.");
    }
}
~~~~

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/attachments/{id:guid}", Policies.CanRead },
        { "GET api/v1/attachments/limits", Policies.CanRead },
        { "DELETE api/v1/attachments/{id:guid}", Policies.CanEdit },
    };

    [Fact]
~~~~

with:

~~~~csharp
        { "GET api/v1/attachments/{id:guid}", Policies.CanRead },
        { "GET api/v1/attachments/limits", Policies.CanRead },
        { "DELETE api/v1/attachments/{id:guid}", Policies.CanEdit },
        { "POST api/v1/records/{id:guid}/export", Policies.CanRead },
        { "GET api/v1/exports/schema/v1", Policies.CanRead },
    };

    [Fact]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Export' does not exist in the namespace 'Vitals' (are you missing an assembly reference?)
error CS0246: The type or namespace name 'ExportTheme' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'IExportRenderer' could not be found (are you missing a using directive or an assembly reference?)
error CS0246: The type or namespace name 'RenderedExport' could not be found (are you missing a using directive or an assembly reference?)
~~~~

- [ ] **Step 3: The request and the endpoints**

Create `src/Vitals.Api/Contracts/ExportContracts.cs`:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitals.Api.Contracts;

/// <summary>
/// What to export (sub-project 3 spec 4): the format and what to include. Left out, the parts are included as the export
/// dialog starts (components, knowledge entries and attachments in; sensitive fields out).
/// </summary>
public sealed record ExportRequest
{
    /// <summary>html, md or json (Word and PDF follow in 3b).</summary>
    public string? Format { get; init; }

    /// <summary>A system's components, each with its own sections. Ignored for a component.</summary>
    public bool IncludeComponents { get; init; } = true;

    /// <summary>Knowledge entries, newest first, including those on a system's components.</summary>
    public bool IncludeKnowledge { get; init; } = true;

    /// <summary>Images in the file (HTML), every file in a zip (Markdown), metadata with SHA-256 (JSON).</summary>
    public bool IncludeAttachments { get; init; } = true;

    /// <summary>Secrets and certificates, metadata only. A secret's value is never exported.</summary>
    public bool IncludeSensitive { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}
~~~~

Create `src/Vitals.Api/Endpoints/ExportEndpoints.cs`:

~~~~csharp
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Export;
using Vitals.Export;
using Vitals.Export.Json;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Exports (sub-project 3 spec 4). Anyone who can read a record can export it. An export is made on demand from the
/// record as it is now, sent as an attachment with a safe name, never cached and never stored; an <c>Export</c> audit
/// event records who exported what, how. It is a POST, so it passes the antiforgery check and shares the rate limit of
/// changes. A file that can't be made is logged and answered with a 500 whose title says to try again.
/// </summary>
public static class ExportEndpoints
{
    public const string RenderFailedTitle = "The export couldn’t be made. Try again; if it fails again, try another format.";

    public const string SchemaContentType = "application/schema+json";

    public const string UnknownOptionMessage = "This isn't an export option. Use format, includeComponents, includeKnowledge, includeAttachments or includeSensitive.";

    public static RouteGroupBuilder MapExportEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/records/{id:guid}/export", async (Guid id, ExportRequest request, ExportBuilder builder, IExportRenderer renderer, ILoggerFactory logs, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, UnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is null)
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", ExportFormats.Names)}."));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                var options = new ExportOptions(format!.Value, request.IncludeComponents, request.IncludeKnowledge, request.IncludeAttachments, request.IncludeSensitive);
                var built = await builder.BuildAsync(id, options, cancellationToken);
                if (!built.IsOk)
                {
                    return ApiResults.Problem(built);
                }

                RenderedExport file;
                try
                {
                    file = renderer.Render(built.Value, ExportTheme.Default);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logs.CreateLogger(typeof(ExportEndpoints).FullName!).LogError(ex, "The {Format} export of record {RecordId} could not be made.", ExportFormats.Name(options.Format), id);
                    return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError, title: RenderFailedTitle);
                }

                await builder.AuditAsync(built.Value, file.FileName, cancellationToken);

                // Made for the person who asked, from the record as it is now: no browser or proxy keeps a copy.
                response.Headers.CacheControl = "no-store";
                response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
                return TypedResults.File(file.Content, file.ContentType, file.FileName);
            })
            .WithTags("Exports")
            .Produces<Stream>(StatusCodes.Status200OK, "text/html", "text/markdown", "application/zip", "application/json")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .WithName("ExportRecord")
            .WithSummary("Exports a system or component as a file: html (one stand-alone file), md (Markdown; a .zip with an attachments folder when attachments are included) or json (vitals.export/v1). Sensitive fields are secrets and certificates, metadata only; a secret's value is never exported. The file is an attachment named after the record and the day, never cached; the export is recorded in the audit log.");

        api.MapGet("/exports/schema/v1", () => TypedResults.Text(JsonExporter.Schema, SchemaContentType))
            .WithTags("Exports")
            .Produces<string>(StatusCodes.Status200OK, SchemaContentType)
            .WithName("GetExportSchema")
            .WithSummary("The JSON Schema (draft-07) of the JSON export, vitals.export/v1.");

        return api;
    }
}
~~~~

In `src/Vitals.Api/Vitals.Api.csproj`, replace:

~~~~xml
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
~~~~

with:

~~~~xml
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
    <ProjectReference Include="..\Vitals.Data\Vitals.Data.csproj" />
    <ProjectReference Include="..\Vitals.Export\Vitals.Export.csproj" />
    <!-- EF loads the migrations assembly by name at runtime, so both must ship with the API. -->
    <ProjectReference Include="..\Vitals.Data.Sqlite\Vitals.Data.Sqlite.csproj" />
    <ProjectReference Include="..\Vitals.Data.SqlServer\Vitals.Data.SqlServer.csproj" />
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;

// While the build writes the OpenAPI document, no hosting startup runs (the launch profile's SpaProxy among them).
var builder = WebApplication.CreateBuilder(BuildTimeDocument.HostArguments(args));
~~~~

with:

~~~~csharp
using Vitals.Api.Http;
using Vitals.Api.Users;
using Vitals.Core;
using Vitals.Export;

// While the build writes the OpenAPI document, no hosting startup runs (the launch profile's SpaProxy among them).
var builder = WebApplication.CreateBuilder(BuildTimeDocument.HostArguments(args));
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
builder.Services.AddVitalsRequestLimits();
builder.Services.AddVitalsSpa();
builder.Services.AddScoped<UserAdministration>();

var app = builder.Build();
~~~~

with:

~~~~csharp
builder.Services.AddVitalsRequestLimits();
builder.Services.AddVitalsSpa();
builder.Services.AddScoped<UserAdministration>();
builder.Services.AddSingleton<IExportRenderer, ExportRenderer>();

var app = builder.Build();
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
api.MapSecretEndpoints();
api.MapAuditEndpoints();
api.MapAttachmentEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

with:

~~~~csharp
api.MapSecretEndpoints();
api.MapAuditEndpoints();
api.MapAttachmentEndpoints();
api.MapExportEndpoints();

// The published Angular client, for every other path that has no file extension.
app.MapVitalsSpa();
~~~~

- [ ] **Step 4: Run the tests and see them pass; regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   690, Skipped:     0, Total:   690
src/app/api/schema.d.ts matches the API.
~~~~

`schema.d.ts` gains `ExportRequest`, `ExportRecord` and `GetExportSchema`.

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Api/Contracts/ExportContracts.cs src/Vitals.Api/Endpoints/ExportEndpoints.cs src/Vitals.Api/Program.cs src/Vitals.Api/Vitals.Api.csproj client/src/app/api/schema.d.ts
git add tests/Vitals.Api.Tests/ExportEndpointsTests.cs tests/Vitals.Api.Tests/EndpointProtectionTests.cs
git commit -m "feat(api): POST records/{id}/export and GET exports/schema/v1

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

## Sub-project 3a-1 exit criteria

Run:

```bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
```

Expected:

```text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    81, Skipped:     0, Total:    81
Passed!  - Failed:     0, Passed:   501, Skipped:     0, Total:   501
Passed!  - Failed:     0, Passed:   623, Skipped:     0, Total:   623
Passed!  - Failed:     0, Passed:   690, Skipped:     0, Total:   690
      Tests  578 passed (578)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  63 passed
```

- `dotnet build` reports 0 warnings; Core 501, Data 623, Api 690 and Export 81 tests pass; the client's 578 unit tests pass (no client change here but the regenerated types), lint is clean, the types match the API, the build checks pass, and Playwright passes its 63 tests.
- `dotnet build` and `dotnet test` still work without Node.js (the fonts are in the repository).
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plans' code was reviewed while they were written, with a security lens on rich text, secrets, file names and images.

## Status at merge (recorded after execution)

- **Delivery:** `feature/3a-exports` from main `d856fc0`, the code base the plan expected. This plan is its own pull request.
- **Final counts:** Core 501, Data 623, Api 690, Export 81, with 0 warnings. The client has 578 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 63 tests. `dotnet build` and `dotnet test` pass with no Node.js on the PATH.
- **Divergences:** none. Every block was applied verbatim, and every fails-first step failed as written. The font and golden-file hashes match the plan. Commit trailers name the model that wrote each commit.
- **Reviews:** none, as Michael chose on 2026-10-05.
- **Still open:** see "Next".

## Next: 3a-2 (the export dialog)

Plan 3a-2 (`docs/superpowers/plans/2026-10-06-sub-project-3a2-export-dialog.md`) adds the export dialog on system and component pages, its download through `HttpClient`, the end-to-end tests (Harbor HR exported as HTML and checked, the dialog's axe in light and dark), the README and the design log's sub-project 3a section.

- **Accepted here, carried in the design log by plan 3a-2:** an export is built in memory (25 MB of images in HTML needs several times that while it is made); times are UTC; a component's links are listed under the component, not as rows of its sections; the sample's monospaced contract number isn't reproduced; the HTML golden files leave out the stylesheet; values of a field type this build doesn't know are shown as their JSON.
- **Open for 3b and 3c:** Word and PDF render the same document (3b: PDF needs TTF/OTF fonts; spec 3 §8); the theme is `ExportTheme.Default` until the Export theme page stores one (3c); bulk export and the on-call summary (3c).
