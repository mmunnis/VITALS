# VITALS sub-project 3b: Word and PDF exports. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 3b (spec 3 section 3 "3b", sections 4 to 8): the same export document as Word and as PDF.
- **Word (.docx)**, made with the Open XML SDK: real heading styles (the navigation pane and a table of contents work), Word tables for the plate, fields and data, numbered and bulleted lists, inline pictures, document properties (title, author, organization), a page header from page 2 and a footer with "Page x of y" on every page, in the approved sample's Word mapping.
- **PDF**, made with PDFsharp and MigraDoc: the sample's printed look on Letter or A4 pages, a header from page 2 (the record and the organization), a footer on every page (the export date, the theme's footer line, "Page x of y"), the sensitive notice on every page when it applies, contents with page numbers and the same entries as bookmarks, and the app's fonts embedded.
- **Fonts:** Barlow Condensed, Public Sans and Martian Mono as TrueType files from their upstream releases (SIL Open Font License 1.1), with a PDFsharp font resolver; Word names the fonts and falls back to Arial Narrow, Arial and Consolas.
- **The endpoint and the dialog:** `POST records/{id}/export` takes `pdf` and `docx`; the export dialog offers the sample's PDF and Word plates. Playwright downloads a PDF and a .docx of Harbor HR and checks them.

**Architecture:**
- **Core:** `ExportFormat.Pdf` and `ExportFormat.Word` (names `pdf`, `docx`); `ExportImages.ShowsInPlace(format, contentType)` says which images a format places (Word PNG, JPEG and GIF; PDF PNG and JPEG).
- **Data:** `ExportBuilder` reads the images Word and PDF place, with the per-image and per-export caps HTML has.
- **Export** (`src/Vitals.Export/`): `Pdf/PdfFonts` (the font resolver and the TTF faces), `Pdf/PdfRenderer` (MigraDoc), `Word/DocxStyles` and `Word/DocxRenderer` (Open XML SDK), `ImageSize` (a picture's size from its header, with caps), `ExportPage` (paper and margins), `TableWidths` (data table columns sized as a browser would), wording shared with HTML in `ExportWording`; `ExportRenderer` dispatches `Pdf` and `Word`.
- **API:** no new endpoint; `POST records/{id}/export` documents the two new content types, and the client's types are regenerated.
- **Client:** `ExportFormat` gains `pdf` and `docx`; the dialog's `FORMATS`, Include sentences, label lines and sensitive notice say what a PDF and a Word file hold.
- **No migration.**

**Tech Stack:** .NET 10, xUnit, Angular 22, Playwright. New packages, pinned in `Directory.Packages.props`: **DocumentFormat.OpenXml 3.5.1** (MIT), **PDFsharp-MigraDoc 6.2.4** (MIT; brings PDFsharp 6.2.4 (MIT) and Microsoft's System.Security.Cryptography.Pkcs 8.0.1 and Microsoft.Extensions.Logging.Abstractions 8.0.3 (MIT)), and for tests only **PdfPig 0.1.16** (Apache-2.0), to read PDF text back. Fonts: eight TrueType faces from jpt/barlow 1.422, uswds/public-sans v2.001 and evilmartians/mono v1.1.0 (SIL Open Font License 1.1, the licences already in `src/Vitals.Export/Fonts/`).

**Spec:** spec 3 (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) §3 "3b", §4, §5, §6, §7a, §8 ("PDF fonts"). **Approved samples:** `docs/design-samples/sub-project-3/exported-system.html` (the document's look; its "Show Word and PDF mapping" notes say what each part becomes in Word and in the PDF; its print rules: the running head from page 2, the sensitive notice on every page, "Page x of y", the export date and the footer line) and `export-dialog.html` (the PDF and Word plates; "PDF: sensitive notice on every page"). **Earlier plans:** `docs/superpowers/plans/2026-10-06-sub-project-3a1-exports-server.md` (the export document, `ExportTheme`, the renderers, the endpoint) and `docs/superpowers/plans/2026-10-06-sub-project-3a2-export-dialog.md` (the dialog; "Next: 3b").

**Out of scope here:** the on-call summary, bulk export and the Export theme page (3c). Every export still uses `ExportTheme.Default` (Letter paper, no organization) until 3c stores a theme.

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Word built with the Open XML SDK from the export document: real heading styles (navigation pane, table of contents), Word tables for key/value blocks and tables, numbered and bulleted lists, inline images, document properties with the title and author (spec 3 §3b) | Task 4, Decisions 19 and 21 |
| PDF built with PDFsharp/MigraDoc from the export document: a header on every page from page 2 (the record, the organization), a footer (page x of y, the export date, the theme's footer line), the sensitive notice on every page when sensitive fields are included, embedded fonts (spec 3 §3b, §5) | Task 3, Decisions 18 and 21 |
| The sample's mapping: Title, Heading 1–3, VITALS Fields, VITALS Table, VITALS Plate; "different first page" header; the notice a shaded one-cell table; a table-of-contents field Word fills in; a data table's header row repeats and a row never splits; cards and entries kept on one page; an inline picture scaled to the text width with its alt text; document properties title, author, company; the PDF's contents with page numbers and the same entries as bookmarks (`exported-system.html`) | Tasks 3 and 4, Decisions 18 and 19 |
| MigraDoc needs TTF/OTF: choose the font files (upstream OFL sources, committed with their licences and SHA-256), a font resolver; Word names the fonts and falls back to Arial Narrow, Arial and Consolas; paper from the theme (Letter default, A4) (spec 3 §7a, §8; the 3b brief) | Tasks 2 to 4, Decision 17 |
| Package licences checked when added (MIT or similar), pinned exactly in central package management (spec 3 §4; the 3b brief) | Task 2, Decision 16 |
| Images: PNG, JPEG, GIF and WebP from the record's own attachments, about 5 MB each and 25 MB per export, past a cap "See attachment …", SVG never embedded (spec 3 §5) | Tasks 1, 3 and 4, Decision 20 |
| Secret values never reach any format; the notice "Contains sensitive fields: secrets and certificates (metadata only)" at the top of Word and on every PDF page (spec 3 §2, §5) | Tasks 3 to 5, Decisions 18, 19 and 21 |
| The endpoint accepts `docx` and `pdf`; the dialog enables the Word and PDF plates; "PDF: sensitive notice on every page" (the 3b brief; `export-dialog.html`) | Tasks 1, 5 and 6, Decisions 22 and 23 |
| Tests: Word checked by opening the .docx with the Open XML SDK (heading styles, tables, images, properties, notice); PDF checked by extracting its text (title, sections, the notice on every page when sensitive, page numbers) with a permissive library; the secret test across every format; Playwright downloads a PDF and a .docx of Harbor HR and checks them; `dotnet build` and `dotnet test` still work without Node.js (spec 3 §6; the 3b brief) | Tasks 3 to 7, Decision 24 |
| An independent review of the plan and code, with a security lens on generated documents, fonts, images and package licences (the 3b brief) | Done while the plan was written; its findings are folded in (Decision 25) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 3b exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plans 3a-1 and 3a-2 (Decisions 1 to 15). Task 8 records Decisions 16 to 25 in `docs/design-log.md`.

16. **Packages, pinned in central package management.** DocumentFormat.OpenXml **3.5.1** (MIT, Microsoft; the current release) for Word; PDFsharp-MigraDoc **6.2.4** (MIT, empira; the current release, 7.0 is a preview) for PDF, which brings PDFsharp 6.2.4 (MIT) and two Microsoft packages (System.Security.Cryptography.Pkcs 8.0.1, Microsoft.Extensions.Logging.Abstractions 8.0.3, both MIT); the build's NuGet audit reports nothing for them. PdfPig **0.1.16** (Apache-2.0) reads PDF text back in the tests only and never ships. The Core ("PDFsharp-MigraDoc", not "-GDI" or "-WPF") build runs on every platform and finds fonts only through the resolver VITALS gives it.
17. **Fonts.** Eight TrueType faces from the families' upstream releases, checked by SHA-256 when they are fetched and again by a test (which also checks the `cmap` reading against each face's character count): Barlow Condensed Medium, SemiBold and Bold (jpt/barlow 1.422), Public Sans Regular, SemiBold and Bold (uswds/public-sans v2.001), Martian Mono Std Regular and Std Medium (evilmartians/mono v1.1.0; "Std" is the width the app's variable font uses), about 1 MB in the assembly. They are under the SIL Open Font License 1.1 like the WOFF2 files beside them, whose licence texts (same authors) cover them. `PdfFonts` is PDFsharp's font resolver, set once for the process: a family's regular and bold weights, and the weight between as a family of its own ("Public Sans SemiBold", "Barlow Condensed SemiBold", and "Martian Mono SemiBold" for Martian Mono's 500), because MigraDoc knows regular and bold only; italics are slanted by PDFsharp; any other family is Public Sans. PDFsharp embeds the subset of each face a file uses (every face allows embedding). The OFL asks for the licence to go with every copy of the fonts, so the licence texts are copied into every build's and publish's output (`licenses/fonts/`). The PDFsharp package also carries `PdfSharp.WPFonts.dll`, Segoe WP font data (Microsoft's fonts) for PDFsharp's own fallback, which VITALS never loads or embeds; it ships in the build output with the package. The faces cover Latin (Martian Mono also Cyrillic, arrows and check marks), and each face's `cmap` says what it can draw: a character the run's face lacks is drawn in Martian Mono when it has it, and is otherwise a "?" in the PDF (PDFsharp would draw a box the width of nothing over the next letter); Word and HTML leave such characters to the reader's fonts. Word names the theme's fonts (`w:rFonts`) and lists Arial Narrow, Arial and Consolas as their alternates in its font table (`w:altName`, with the family and pitch), so a reader without the fonts gets a near match; the .docx doesn't embed fonts.
18. **The PDF** follows the sample's print rules: the theme's paper (Letter by default, A4), margins of 18 mm, 16 mm and 20 mm; page 1 opens with the running head (organization and logo left, "System record · Exported …" right), then the plate (a table: the strip, the class in the accent, the title, the facts three to a row, "In this file"), the sensitive notice when it applies (the amber key beside its text), the contents (three columns, each section with its page) and the sections. From page 2 the header holds the record and kind left and the organization right; every page's footer holds "Exported … by …" with the theme's footer line, and "Page x of y"; with sensitive fields every page's header says "Contains sensitive fields (metadata only)" over an amber rule. A section's heading has the sample's rule and number plate (MigraDoc can't shade part of a line, so the plates are drawn on the laid-out pages); the sections, components, knowledge entries and certificate and secret cards are the file's bookmarks, nested. A heading keeps with what follows it; a table's header row repeats on each page it spans and a row never splits; the plate, notice, cards, knowledge entries, figures and the export record keep to one page when they fit. Text in the sample's capitals is upper-cased (MigraDoc has no small-caps or letter-spacing). A data table's columns are sized as a browser sizes the HTML's (`TableWidths`: each column wants its longest line, the room left over is shared above each column's longest word; data in the monospaced font keeps to one line; the IP, phone and link columns keep the sample's widths). A table row never splits across pages, and MigraDoc cuts off what doesn't fit in one without an error, so only short values sit in rows (`Printed.FitsInRow`: paragraphs, lists, code and quotes of at most 800 characters and 16 lines, or a value slot): a longer value, a picture, or a value holding a table (MigraDoc can't put a table in a cell) ends its fields table, card or knowledge entry and flows under its label; a pinned value too long for the plate follows the plate; a data table with a cell over 1,200 characters is written as lines; a table inside a cell (a rich-text table in a knowledge entry) becomes lines of text. The document information holds the title (the record), the author (who exported it), the subject (the kind and the organization), "VITALS" as the creator, and the export's time.
19. **Word** follows the sample's mapping: the record's name in the Title style inside the VITALS Plate table (the class cell shaded with the accent, the facts three to a row); the notice a shaded one-cell table at the top (amber rule on its left); the contents a `TOC \o "1-2" \h \z \u` field, written with its entries (and no page numbers) so it reads before Word updates it, and the settings ask Word to update fields when it opens the file, so Word fills in the pages (Word asks first); Heading 1 for a section, with its number in the accent (the "VITALS Number" character style); Heading 2 for a component, a knowledge entry ("KB-0031" first) and a certificate or secret (its expiry tag a shaded run, amber up to 30 days, red up to 7); Heading 3 for a component's part; Heading 4 and 5 for rich text's own headings. Fields are VITALS Fields tables (label 30 %, the label in the heading font, hairlines between rows), data VITALS Table tables (the header row repeats), with nested tables where a value holds one. Word hides what doesn't fit in a row kept whole, so only short rows (the PDF's rule) are marked never to split, and a card, entry, plate or export record is kept to one page only when all its rows are; a long pinned value follows the plate. Lists are Word numbering, each list its own so numbers start at 1. Pictures are inline, scaled to the text width (and to 80 % of a page's height), with the alt text as their description; an attachment shown twice is one image part. A different first page: no header on page 1, the record and the organization from page 2; the footer has "Exported … by …", the footer line and `Page {PAGE} of {NUMPAGES}`. The core properties hold the title, author, subject (the kind) and the export's time; the extended properties the application ("VITALS") and, when the theme names one, the company.
20. **Images in Word and PDF** (`ExportImages.ShowsInPlace`): Word places PNG, JPEG and GIF; PDF places PNG and JPEG (PDFsharp reads no other); WebP, and GIF in a PDF, are listed by name or read "See attachment …", like any image without its content. The builder reads only what a format places, with HTML's caps (5 MB an image, 25 MB in all). Before a picture is placed, `ImageSize` reads its size from its header without decoding it: a picture wider or taller than 10,000 pixels, larger than 20 megapixels, or decoding to more than 80 MB (a 16-bit PNG counts twice), or a JPEG other than baseline, extended or progressive at 8 bits (the kinds PDF readers show), is "See attachment …" (a small PNG can decode to gigabytes). In a PDF the pictures of one export may decode to 240 MB together (MigraDoc decodes each where it is placed); past that they are "See attachment …". PDF also opens each picture with PDFsharp before placing it, so a damaged file is "See attachment …" rather than MigraDoc's "Image has no valid type" text. The logo is scaled to at most 21 points high and 120 wide (PDF; 28 by 160 pixels in Word) and is also in the PDF's page header. SVG is never placed.
21. **Text and links in Word and PDF.** Every piece of text is text: the Open XML SDK escapes it in Word, MigraDoc draws it as text in the PDF, and both drop what neither can hold (`Printed.Clean`: control characters, unpaired surrogates, U+FFFE and U+FFFF; tabs become spaces); clipping and break points never split a surrogate pair. Links are `ExportValues.SafeHref` addresses only (http, https with a host and no user name, mailto): Word writes them as external hyperlink relationships, PDF as URI links; anything else stays text. The .docx has no macros, no external template, no `altChunk` and no fields but its contents, PAGE and NUMPAGES, which the renderer writes itself. The PDF has no JavaScript, no launch actions and no external references. Words longer than 24 characters (an address, a thumbprint, a path) get zero-width break points after their punctuation in a PDF, so they wrap instead of running out of their cell; the break points are neither drawn nor extracted.
22. **The formats.** `ExportFormat.Pdf` (`pdf`, `application/pdf`) and `ExportFormat.Word` (`docx`, the WordprocessingML type), offered in the sample's order: html, pdf, docx, md, json; a missing or unknown format is a 400 at `format`, "Choose a format: html, pdf, docx, md, json.". The export record says "PDF, Letter pages" (or A4) and "Word document"; the audit event's format is `pdf` or `docx`. Every export still uses `ExportTheme.Default` until 3c stores one.
23. **The dialog** shows the sample's five plates (HTML, PDF, Word, Markdown, JSON): PDF "Good for printing, binders and change tickets." holding "Letter pages, with page numbers"; Word "Good for handover documents people will edit." holding "Word headings, so the navigation pane works". The Attachments sentence and line say "on the page" for a PDF and "in the document" for Word, counting only the images that format places; the sensitive notice says "The file says so at the top and on every page" for a PDF, and the label's Sensitive notice line "At the top, and in the header of every page" (PDF) or "At the top of the document" (Word).
24. **Tests.** Word is opened with the Open XML SDK and checked by its schema validator (Office 2019) for every sample export, then for its styles (Title, Heading 1 to 3 with their outline levels, VITALS Fields, Table and Plate), the contents field, tables (the repeating header row, rows that never split), list numbering, the picture, the properties, the header and footer, the paper, the fonts, the notice, rows a long value may split, one image part per attachment, and hostile text. PDF is read back with PdfPig: the title block, the sections in order, the footer and "Page x of y" on every page, the header from page 2, the notice on every page with sensitive fields and on none without, the bookmarks and their pages (and the contents' page numbers), no heading left at a page's foot, the embedded fonts, characters the fonts lack, the image and the pictures it refuses, links, a component's export, long values that run over pages with every letter on its page, PDFs made at the same time, and the paper. The sample secret is looked for in both, through the renderers and through the API. Playwright downloads both from the dialog and reads the .docx's XML with Node's zlib and the PDF's bookmarks and metadata from its bytes. There are no golden files for Word or PDF: their bytes change with the packages.
25. **The review** (the 3b brief): an independent review of the plan and the code while it was written, with a security lens on the generated documents, fonts, images and package licences. It found no injection path in either format and no way for a secret value to reach one, and confirmed the licences (MIT, and Apache-2.0 for PdfPig in the tests), the NuGet audit, the font resolver and the font embedding. Its findings, folded in: a value longer than a page was cut off in a PDF table row and hidden in a Word row kept whole (now `Printed.FitsInRow`, and a test that every letter of a three-page value stays on its page); unpaired surrogates, and break points or clipping inside a surrogate pair, could fail a PDF (now `Printed.Clean`, `Clip` and `Breakable`, tested with emoji); many large pictures could exhaust the server (now the 80 MB per picture and 240 MB per PDF budgets, 16-bit PNGs counted twice); PDFsharp's decoder throws more kinds of exception than were caught (now any but out-of-memory, tested with a damaged IDAT); JPEG kinds PDF readers can't show; the logo's width; the fonts' licences in the build output; one image part per attachment in Word; and tests for a component's PDF, headings never left at a page's foot, and PDFs made at the same time. A render showed that a character the fonts lack was drawn as a box over the next letter, so each face's coverage is now read from its `cmap` (Martian Mono, then "?", in its place). Recorded rather than changed: Word's prompt to update fields (the sample's mapping asks for it), the fonts' Latin coverage, `PdfSharp.WPFonts.dll` in the output, and the dialog's fixed "Letter pages" until 3c.

## Conventions for every task

- Start from `main` after PR #27 merged (`9aaf010`, the export dialog), on a new branch: `git fetch origin && git switch -c feature/3b-word-pdf origin/main`. This plan is its own pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Task 5), the client's tests (Task 6) and Playwright (Task 7) do, after `npm ci` in `client/`. NuGet needs the network once, for the three packages (Task 2), and `curl` fetches the fonts from their upstream releases once (Task 2).
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start:** Core 501, Data 623, Api 690, Export 81 tests; the client 598; Playwright 67. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Core/Export/ExportDocument.cs, ExportFormats.cs        ExportFormat.Pdf and Word; pdf and docx
src/Vitals.Core/Export/ExportContext.cs                           ExportImages.ShowsInPlace
src/Vitals.Data/Export/ExportBuilder.cs                           the images Word and PDF place
Directory.Packages.props                                          DocumentFormat.OpenXml, PDFsharp-MigraDoc, PdfPig
src/Vitals.Export/Vitals.Export.csproj                            the packages; the TrueType fonts as resources; the
                                                                  fonts' licences copied to the output (licenses/fonts/)
src/Vitals.Export/Fonts/*.ttf (new)                               eight faces from the upstream releases
src/Vitals.Export/Pdf/PdfFonts.cs, PdfRenderer.cs (new)           the font resolver; the PDF
src/Vitals.Export/Word/DocxStyles.cs, DocxRenderer.cs (new)       the styles, numbering, settings, fonts; the .docx
src/Vitals.Export/ImageSize.cs, ExportPage.cs, Printed.cs, TableWidths.cs (new)
src/Vitals.Export/ExportWording.cs, ExportRenderer.cs, Html/HtmlStyles.cs
src/Vitals.Api/Endpoints/ExportEndpoints.cs, Contracts/ExportContracts.cs
client/src/app/api/schema.d.ts                                    regenerated
client/src/app/records/export.service.ts, export-dialog.ts         PDF and Word in the dialog
client/e2e/exports.spec.ts                                        a PDF and a .docx of Harbor HR
README.md, docs/design-log.md
tests/Vitals.Export.Tests, Vitals.Api.Tests (.csproj)              PdfPig, to read PDFs back
tests/…                                                           the tests of each task
```

---
### Task 1: PDF and Word as formats, and the images each places

Decisions 20 and 22. `pdf` and `docx` become export formats in the order the dialog offers them, and the builder reads
the images each one shows in place. The endpoint parses the new names from here on; until Tasks 3 and 4 add their
renderers, `ExportRenderer` answers them with its "no renderer yet" error.

**Files:**
- Modify: `src/Vitals.Core/Export/ExportDocument.cs`, `src/Vitals.Core/Export/ExportFormats.cs`, `src/Vitals.Core/Export/ExportContext.cs`, `src/Vitals.Data/Export/ExportBuilder.cs`
- Test: `tests/Vitals.Core.Tests/Export/ExportFormatsTests.cs` (new), `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`, `tests/Vitals.Api.Tests/ExportEndpointsTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Export/ExportFormatsTests.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>The formats a client may ask for (sub-project 3 spec 3a and 3b), and which images each shows in place.</summary>
public class ExportFormatsTests
{
    [Theory]
    [InlineData("html", ExportFormat.Html, "HTML")]
    [InlineData(" PDF ", ExportFormat.Pdf, "PDF")]
    [InlineData("docx", ExportFormat.Word, "Word")]
    [InlineData("md", ExportFormat.Markdown, "Markdown")]
    [InlineData("Json", ExportFormat.Json, "JSON")]
    public void Each_format_has_a_name_and_a_label(string name, ExportFormat format, string label)
    {
        Assert.Equal(format, ExportFormats.Parse(name));
        Assert.Equal(name.Trim().ToLowerInvariant(), ExportFormats.Name(format));
        Assert.Equal(label, ExportFormats.Label(format));
    }

    [Fact]
    public void The_names_are_in_the_dialogs_order_and_nothing_else_is_a_format()
    {
        Assert.Equal(["html", "pdf", "docx", "md", "json"], ExportFormats.Names);
        Assert.Null(ExportFormats.Parse("doc"));
        Assert.Null(ExportFormats.Parse("rtf"));
        Assert.Null(ExportFormats.Parse(null));
    }

    [Theory]
    [InlineData(ExportFormat.Html, "image/png image/jpeg image/gif image/webp")]
    [InlineData(ExportFormat.Markdown, "image/png image/jpeg image/gif image/webp")]
    [InlineData(ExportFormat.Word, "image/png image/jpeg image/gif")]
    [InlineData(ExportFormat.Pdf, "image/png image/jpeg")]
    [InlineData(ExportFormat.Json, "")]
    public void Each_format_shows_the_images_it_can_and_never_svg(ExportFormat format, string shown)
    {
        string[] types = ["image/png", "image/jpeg", "image/gif", "image/webp", "image/svg+xml", "application/pdf"];

        Assert.Equal(shown, string.Join(" ", types.Where(t => ExportImages.ShowsInPlace(format, t))));
    }
}
~~~~

In `tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs`, replace:

~~~~csharp
    [Fact]
    public async Task A_knowledge_entry_on_a_component_shows_that_components_own_image()
~~~~

with:

~~~~csharp
    [Fact]
    public async Task Word_and_pdf_carry_only_the_images_they_can_show()
    {
        var harbor = await IdAsync(SampleData.HarborHr);
        var gif = await _host.RunAsync<AttachmentService, OperationResult<AttachmentDetails>>(a => a.UploadAsync(harbor, "flow.gif", new MemoryStream([.. "GIF89a"u8, 2, 0, 2, 0, 0x80, 0, 0])));
        Assert.True(gif.IsOk, gif.Message);

        var word = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Word))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);
        var pdf = (await BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Pdf))).Document.Sections.Single(s => s.Anchor == ExportAnchors.Attachments);

        Assert.Equal("2 images in this file", word.EndNote);
        Assert.Equal(["flow.gif", "harbor-architecture.png"], word.Blocks.Cast<ImageBlock>().Select(i => i.Attachment.FileName).Order());
        Assert.Equal("1 image in this file · 1 file in VITALS", pdf.EndNote);
        var listed = Assert.Single(Assert.IsType<FileListBlock>(pdf.Blocks[^1]).Files);
        Assert.Equal(("flow.gif", null), (listed.FileName, listed.Content));
    }

    [Fact]
    public async Task A_knowledge_entry_on_a_component_shows_that_components_own_image()
~~~~

In `tests/Vitals.Api.Tests/ExportEndpointsTests.cs`, replace:

~~~~csharp
    [InlineData("""{"format":"pdf"}""")]
~~~~

with:

~~~~csharp
    [InlineData("""{"format":"rtf"}""")]
~~~~

and replace:

~~~~csharp
        Assert.Equal(["Choose a format: html, md, json."], (await response.ErrorsAsync())["format"]);
~~~~

with:

~~~~csharp
        Assert.Equal(["Choose a format: html, pdf, docx, md, json."], (await response.ErrorsAsync())["format"]);
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0117: 'ExportFormat' does not contain a definition for 'Pdf' 
error CS0117: 'ExportFormat' does not contain a definition for 'Word' 
~~~~

- [ ] **Step 3: The formats**

In `src/Vitals.Core/Export/ExportDocument.cs`, replace:

~~~~csharp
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
~~~~

with:

~~~~csharp
/// <summary>
/// The formats a record can be exported in (sub-project 3 spec 3a and 3b). The names are what a client sends:
/// <c>html</c>, <c>pdf</c>, <c>docx</c>, <c>md</c> and <c>json</c>.
/// </summary>
public enum ExportFormat
{
    Html,
    Markdown,
    Json,
    Pdf,
    Word,
}
~~~~

Replace the whole of `src/Vitals.Core/Export/ExportFormats.cs` with:

~~~~csharp
namespace Vitals.Core.Export;

/// <summary>The names, file extensions and content types of the export formats.</summary>
public static class ExportFormats
{
    /// <summary>The names a client sends, in the order the dialog offers them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["html", "pdf", "docx", "md", "json"];

    public static string Name(ExportFormat format) => format switch
    {
        ExportFormat.Html => "html",
        ExportFormat.Pdf => "pdf",
        ExportFormat.Word => "docx",
        ExportFormat.Markdown => "md",
        ExportFormat.Json => "json",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>A format by its name, ignoring case and surrounding spaces; null when there is no such format.</summary>
    public static ExportFormat? Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "html" => ExportFormat.Html,
        "pdf" => ExportFormat.Pdf,
        "docx" => ExportFormat.Word,
        "md" => ExportFormat.Markdown,
        "json" => ExportFormat.Json,
        _ => null,
    };

    /// <summary>"HTML", "PDF", "Word", "Markdown", "JSON".</summary>
    public static string Label(ExportFormat format) => format switch
    {
        ExportFormat.Html => "HTML",
        ExportFormat.Pdf => "PDF",
        ExportFormat.Word => "Word",
        ExportFormat.Markdown => "Markdown",
        ExportFormat.Json => "JSON",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
~~~~

- [ ] **Step 4: The images each format places, and the builder**

In `src/Vitals.Core/Export/ExportContext.cs`, replace:

~~~~csharp
    public static bool IsImageType(string contentType) => ImageTypes.Contains(contentType);

~~~~

with:

~~~~csharp
    public static bool IsImageType(string contentType) => ImageTypes.Contains(contentType);

    /// <summary>
    /// Whether <paramref name="format"/> shows an image of this type in place: HTML and Markdown every type above, Word
    /// PNG, JPEG and GIF, PDF PNG and JPEG (PDFsharp reads no other), JSON none. Any other image is listed by name.
    /// </summary>
    public static bool ShowsInPlace(ExportFormat format, string contentType) => format switch
    {
        ExportFormat.Html or ExportFormat.Markdown => IsImageType(contentType),
        ExportFormat.Word => contentType is "image/png" or "image/jpeg" or "image/gif",
        ExportFormat.Pdf => contentType is "image/png" or "image/jpeg",
        _ => false,
    };

~~~~

In `src/Vitals.Data/Export/ExportBuilder.cs`, replace:

~~~~csharp
    /// content an export carries is read: for HTML the PNG, JPEG, GIF and WebP images, each up to
    /// <see cref="ExportImages.MaxImageBytes"/>; for the Markdown zip every file. Either way, at most
~~~~

with:

~~~~csharp
    /// content an export carries is read: for HTML, Word and PDF the images the format shows in place
    /// (<see cref="ExportImages.ShowsInPlace"/>), each up to <see cref="ExportImages.MaxImageBytes"/>; for the Markdown
    /// zip every file. Either way, at most
~~~~

and replace:

~~~~csharp
                var wanted = options.IncludeAttachments && options.Format switch
                {
                    ExportFormat.Html => attachment.IsImage,
                    ExportFormat.Markdown => true,
                    _ => false,
                };
                if (wanted && ((options.Format == ExportFormat.Html && file.SizeBytes > ExportImages.MaxImageBytes) || file.SizeBytes > budget))
~~~~

with:

~~~~csharp
                var wanted = options.IncludeAttachments && (options.Format == ExportFormat.Markdown || ExportImages.ShowsInPlace(options.Format, attachment.ContentType));
                if (wanted && ((options.Format != ExportFormat.Markdown && file.SizeBytes > ExportImages.MaxImageBytes) || file.SizeBytes > budget))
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
Passed!  - Failed:     0, Passed:    81, Skipped:     0, Total:    81
Passed!  - Failed:     0, Passed:   512, Skipped:     0, Total:   512
Passed!  - Failed:     0, Passed:   624, Skipped:     0, Total:   624
Passed!  - Failed:     0, Passed:   690, Skipped:     0, Total:   690
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add src/Vitals.Core/Export/ExportDocument.cs src/Vitals.Core/Export/ExportFormats.cs src/Vitals.Core/Export/ExportContext.cs src/Vitals.Data/Export/ExportBuilder.cs
git add tests/Vitals.Core.Tests/Export/ExportFormatsTests.cs tests/Vitals.Data.Tests/Export/ExportBuilderTests.cs tests/Vitals.Api.Tests/ExportEndpointsTests.cs
git commit -m "feat(core,data): PDF and Word export formats, and the images each places

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---
### Task 2: The packages, the fonts and picture sizes

Decisions 16, 17 and 20. The three packages, the eight TrueType faces with the font resolver PDFsharp needs, a
picture's size read from its header (with the caps that keep PDF decoding safe), and the printed page's geometry. The
fonts' licence texts are copied into every build's and publish's output (`licenses/fonts/`), and `PdfFonts` reads each
face's `cmap` so the PDF can tell which characters a face can draw.

**Files:**
- Modify: `Directory.Packages.props`, `src/Vitals.Export/Vitals.Export.csproj`
- Create: `src/Vitals.Export/Fonts/*.ttf` (eight files), `src/Vitals.Export/Pdf/PdfFonts.cs`, `src/Vitals.Export/ImageSize.cs`, `src/Vitals.Export/ExportPage.cs`
- Test: `tests/Vitals.Export.Tests/PdfFontsTests.cs`, `tests/Vitals.Export.Tests/ImageSizeTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Export.Tests/PdfFontsTests.cs`:

~~~~csharp
using System.Security.Cryptography;
using Vitals.Export.Pdf;

namespace Vitals.Export.Tests;

/// <summary>The TrueType fonts PDF exports embed (sub-project 3 spec 8): the files as they came from upstream, and how families resolve.</summary>
public class PdfFontsTests
{
    [Fact]
    public void Every_face_is_the_upstream_truetype_file()
    {
        Assert.Equal(8, PdfFonts.Files.Count);
        foreach (var (face, sha256) in PdfFonts.Files)
        {
            var bytes = PdfFonts.Read(face);
            Assert.Equal([0, 1, 0, 0], bytes[..4]);
            Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }
    }

    [Theory]
    [InlineData("Barlow Condensed", false, "BarlowCondensed-Medium")]
    [InlineData("Barlow Condensed", true, "BarlowCondensed-Bold")]
    [InlineData("Barlow Condensed SemiBold", false, "BarlowCondensed-SemiBold")]
    [InlineData("Public Sans", false, "PublicSans-Regular")]
    [InlineData("Public Sans SemiBold", false, "PublicSans-SemiBold")]
    [InlineData("Public Sans", true, "PublicSans-Bold")]
    [InlineData("Martian Mono", false, "MartianMono-StdRg")]
    [InlineData("Martian Mono SemiBold", false, "MartianMono-StdMd")]
    [InlineData("Arial", false, "PublicSans-Regular")]
    [InlineData("Courier New", true, "PublicSans-Bold")]
    public void Families_resolve_to_the_faces_vitals_ships(string family, bool bold, string face)
    {
        var resolved = PdfFonts.Instance.ResolveTypeface(family, bold, italic: false)!;

        Assert.Equal(face, resolved.FaceName);
        Assert.NotNull(PdfFonts.Instance.GetFont(resolved.FaceName));
    }

    [Theory]
    [InlineData("PublicSans-Regular", 565, "é’", "→ЖΩ✓😀")]
    [InlineData("BarlowCondensed-Bold", 526, "é’Ω", "→Жα✓")]
    [InlineData("MartianMono-StdRg", 638, "é’→Ж✓", "Ωα😀")]
    public void Each_face_knows_the_characters_it_can_draw(string face, int count, string drawn, string missing)
    {
        Assert.Equal(count, PdfFonts.CodePoints(PdfFonts.Read(face)).Count);
        Assert.All(drawn.EnumerateRunes(), rune => Assert.True(PdfFonts.Covers(face, rune.Value), rune.ToString()));
        Assert.All(missing.EnumerateRunes(), rune => Assert.False(PdfFonts.Covers(face, rune.Value), rune.ToString()));
    }

    [Fact]
    public void Italics_are_slanted_and_unknown_faces_have_no_file()
    {
        Assert.True(PdfFonts.Instance.ResolveTypeface("Public Sans", false, italic: true)!.MustSimulateItalic);
        Assert.Null(PdfFonts.Instance.GetFont("../../etc/passwd"));
    }
}
~~~~

Create `tests/Vitals.Export.Tests/ImageSizeTests.cs`:

~~~~csharp
using System.Buffers.Binary;
using Vitals.Data.Seeding;

namespace Vitals.Export.Tests;

/// <summary>Picture sizes read from headers (sub-project 3 spec 5), and the pictures Word and PDF refuse to place.</summary>
public class ImageSizeTests
{
    private static byte[] Png(uint width, uint height, byte depth = 8)
    {
        var bytes = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), height);
        bytes[24] = depth;
        bytes[25] = 6;
        return bytes;
    }

    /// <summary>A JPEG's start, an APP0 segment, then a baseline frame header for 200 × 100.</summary>
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x4A, 0x46, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x64, 0x00, 0xC8, 0x03];

    private static readonly byte[] Gif = [.. "GIF89a"u8, 0x02, 0x00, 0x03, 0x00, 0x80, 0x00, 0x00];

    [Fact]
    public void Reads_the_size_of_a_png_a_jpeg_and_a_gif()
    {
        using var stream = SampleData.OpenArchitectureDiagram();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);

        Assert.Equal(new ImageSize(720, 300), ImageSize.Read(copy.ToArray(), "image/png"));
        Assert.Equal(new ImageSize(200, 100), ImageSize.Read(Jpeg, "image/jpeg"));
        Assert.Equal(new ImageSize(2, 3), ImageSize.Read(Gif, "image/gif"));
    }

    [Fact]
    public void Bytes_that_are_not_the_type_they_claim_or_are_cut_short_have_no_size()
    {
        Assert.Null(ImageSize.Read(Gif, "image/png"));
        Assert.Null(ImageSize.Read(Png(10, 10), "image/jpeg"));
        Assert.Null(ImageSize.Read(Png(10, 10)[..20], "image/png"));
        Assert.Null(ImageSize.Read(Jpeg[..12], "image/jpeg"));
        Assert.Null(ImageSize.Read([0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02], "image/jpeg"));
        Assert.Null(ImageSize.Read(Png(10, 10), "image/webp"));
        Assert.Null(ImageSize.Read(Png(10, 10), "image/svg+xml"));
    }

    [Fact]
    public void A_jpeg_pdf_readers_cannot_show_has_no_size()
    {
        byte[] lossless = [.. Jpeg];
        lossless[9] = 0xC3;
        byte[] twelveBit = [.. Jpeg];
        twelveBit[12] = 12;

        Assert.Null(ImageSize.Read(lossless, "image/jpeg"));
        Assert.Null(ImageSize.Read(twelveBit, "image/jpeg"));
    }

    [Theory]
    [InlineData(10_000u, 2_000u, true)]
    [InlineData(10_001u, 10u, false)]
    [InlineData(5_000u, 4_001u, false)]
    [InlineData(0u, 10u, false)]
    [InlineData(uint.MaxValue, 1u, false)]
    public void A_picture_too_large_to_decode_safely_has_no_size(uint width, uint height, bool placed) =>
        Assert.Equal(placed, ImageSize.Read(Png(width, height), "image/png") is not null);

    [Fact]
    public void A_sixteen_bit_png_counts_twice_the_memory()
    {
        Assert.Equal(new ImageSize(3_000, 3_000, 8), ImageSize.Read(Png(3_000, 3_000, depth: 16), "image/png"));
        Assert.Null(ImageSize.Read(Png(5_000, 4_000, depth: 16), "image/png"));
        Assert.NotNull(ImageSize.Read(Png(5_000, 4_000), "image/png"));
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
error CS0234: The type or namespace name 'Pdf' does not exist in the namespace 'Vitals.Export' (are you missing an assembly reference?) 
~~~~

- [ ] **Step 3: The packages**

In `Directory.Packages.props`, replace:

~~~~xml
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
~~~~

with:

~~~~xml
    <PackageVersion Include="DocumentFormat.OpenXml" Version="3.5.1" />
    <PackageVersion Include="HtmlSanitizer" Version="9.2.1039" />
~~~~

and replace:

~~~~xml
    <PackageVersion Include="NJsonSchema" Version="11.6.1" />
~~~~

with:

~~~~xml
    <PackageVersion Include="NJsonSchema" Version="11.6.1" />
    <PackageVersion Include="PdfPig" Version="0.1.16" />
    <PackageVersion Include="PDFsharp-MigraDoc" Version="6.2.4" />
~~~~

In `src/Vitals.Export/Vitals.Export.csproj`, replace:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
~~~~

with:

~~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <!-- Word (Open XML SDK, MIT) and PDF (PDFsharp and MigraDoc, MIT): sub-project 3b. -->
    <PackageReference Include="DocumentFormat.OpenXml" />
    <PackageReference Include="PDFsharp-MigraDoc" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Vitals.Core\Vitals.Core.csproj" />
~~~~

and replace:

~~~~xml
    <EmbeddedResource Include="Fonts\*.woff2" LogicalName="Vitals.Export.Fonts.%(Filename)%(Extension)" />
~~~~

with:

~~~~xml
    <EmbeddedResource Include="Fonts\*.woff2" LogicalName="Vitals.Export.Fonts.%(Filename)%(Extension)" />
    <!-- The same families as TrueType, from their upstream releases (same licences), embedded in PDF exports. -->
    <EmbeddedResource Include="Fonts\*.ttf" LogicalName="Vitals.Export.Fonts.%(Filename)%(Extension)" />
    <!-- The fonts' licences go with every build that carries them (OFL 1.1, section 2). -->
    <None Update="Fonts\OFL-*.txt" Link="licenses\fonts\%(Filename)%(Extension)" CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
~~~~

- [ ] **Step 4: The fonts, from their upstream releases**

PDFsharp needs TrueType files; the app's `@fontsource` packages hold WOFF2 only. The faces come from the families'
own releases, under the SIL Open Font License 1.1 whose texts are already beside the WOFF2 files
(`OFL-barlow-condensed.txt`, `OFL-public-sans.txt`, `OFL-martian-mono.txt`; same authors, same licence). Martian Mono's
"Std" width is the one the app's variable font uses by default.

Run:

~~~~bash
mkdir -p /tmp/vitals-3b-fonts
(cd /tmp/vitals-3b-fonts \
  && for w in Medium SemiBold Bold; do curl -fsSLO "https://raw.githubusercontent.com/jpt/barlow/1.422/fonts/ttf/BarlowCondensed-$w.ttf"; done \
  && curl -fsSLO https://github.com/uswds/public-sans/releases/download/v2.001/public-sans-v2.001.zip \
  && unzip -joq public-sans-v2.001.zip fonts/ttf/PublicSans-Regular.ttf fonts/ttf/PublicSans-SemiBold.ttf fonts/ttf/PublicSans-Bold.ttf \
  && curl -fsSLO https://github.com/evilmartians/mono/releases/download/v1.1.0/martian-mono-1.1.0-ttf.zip \
  && unzip -joq martian-mono-1.1.0-ttf.zip MartianMono-StdRg.ttf MartianMono-StdMd.ttf)
cp /tmp/vitals-3b-fonts/*.ttf src/Vitals.Export/Fonts/
(cd src/Vitals.Export/Fonts && shasum -a 256 *.ttf)
~~~~

Expected:

~~~~text
e4fd0ebbc8b4346229f5c409f34e052b5e0d7fbcb7a7c4c30f7c5d334b4953b2  BarlowCondensed-Bold.ttf
ec9eb41e2eb21a78bb645498455664d4d97f2374e60430b5f094e71d43c26a0f  BarlowCondensed-Medium.ttf
0dae49e31a5dd598184b8ed18ed877f9280e07c4cc3fa7c2cad25a5e7d8a3ad4  BarlowCondensed-SemiBold.ttf
d4f2b5f9c2a389d1e559ab90fc3b2a121aa3e43838e8129fed229f5c07dc6236  MartianMono-StdMd.ttf
7ccf33cd01e123d9bf0e0da695440351550c70e572951455a84d22cf55e1d9b4  MartianMono-StdRg.ttf
bddd96a0bcd49b292524b4beff57d770ce97482fb3f84b788959422e06b863a6  PublicSans-Bold.ttf
b577e9bc9887284e90aae5ad0699689ce36b5cd96207efbec68f77f8aed88379  PublicSans-Regular.ttf
9f537d607dc78450841dc31c401e3c4ba7a0ba7217e8b34c1be684a983806399  PublicSans-SemiBold.ttf
~~~~

A different hash means a different file: stop and check the source rather than commit it.

- [ ] **Step 5: The font resolver, picture sizes and the page**

Create `src/Vitals.Export/Pdf/PdfFonts.cs`:

~~~~csharp
using System.Buffers.Binary;
using System.Collections.Concurrent;
using PdfSharp.Fonts;

namespace Vitals.Export.Pdf;

/// <summary>
/// The fonts PDF exports embed (sub-project 3 spec 3b, 8): the app's families as TrueType files from their upstream
/// releases (SIL Open Font License 1.1, licences in <c>src/Vitals.Export/Fonts/</c>), because PDFsharp needs TTF or OTF and
/// the app's own <c>@fontsource</c> files are WOFF2. PDFsharp's font settings are global, so <see cref="Register"/> sets
/// this resolver once for the process; every family a PDF export names is resolved here, and anything else falls back to
/// Public Sans. MigraDoc knows a family's regular and bold weights only, so the weight between them is a family of its
/// own: "Public Sans SemiBold" (600), "Barlow Condensed SemiBold" (600) and "Martian Mono SemiBold" (Martian Mono's 500).
/// Italics are slanted by PDFsharp: no italic face is shipped. <see cref="Covers"/> says which characters a face can draw.
/// </summary>
internal sealed class PdfFonts : IFontResolver
{
    public const string SemiBold = " SemiBold";

    /// <summary>Each face file VITALS ships, with its SHA-256 as it came from upstream (checked by the tests).</summary>
    public static IReadOnlyDictionary<string, string> Files { get; } = new Dictionary<string, string>
    {
        ["BarlowCondensed-Medium"] = "ec9eb41e2eb21a78bb645498455664d4d97f2374e60430b5f094e71d43c26a0f",
        ["BarlowCondensed-SemiBold"] = "0dae49e31a5dd598184b8ed18ed877f9280e07c4cc3fa7c2cad25a5e7d8a3ad4",
        ["BarlowCondensed-Bold"] = "e4fd0ebbc8b4346229f5c409f34e052b5e0d7fbcb7a7c4c30f7c5d334b4953b2",
        ["PublicSans-Regular"] = "b577e9bc9887284e90aae5ad0699689ce36b5cd96207efbec68f77f8aed88379",
        ["PublicSans-SemiBold"] = "9f537d607dc78450841dc31c401e3c4ba7a0ba7217e8b34c1be684a983806399",
        ["PublicSans-Bold"] = "bddd96a0bcd49b292524b4beff57d770ce97482fb3f84b788959422e06b863a6",
        ["MartianMono-StdRg"] = "7ccf33cd01e123d9bf0e0da695440351550c70e572951455a84d22cf55e1d9b4",
        ["MartianMono-StdMd"] = "d4f2b5f9c2a389d1e559ab90fc3b2a121aa3e43838e8129fed229f5c07dc6236",
    };

    /// <summary>The face of each family's regular and bold weight.</summary>
    private static readonly Dictionary<string, (string Regular, string Bold)> Families = new(StringComparer.OrdinalIgnoreCase)
    {
        [ExportFonts.BarlowCondensed] = ("BarlowCondensed-Medium", "BarlowCondensed-Bold"),
        [ExportFonts.BarlowCondensed + SemiBold] = ("BarlowCondensed-SemiBold", "BarlowCondensed-Bold"),
        [ExportFonts.PublicSans] = ("PublicSans-Regular", "PublicSans-Bold"),
        [ExportFonts.PublicSans + SemiBold] = ("PublicSans-SemiBold", "PublicSans-Bold"),
        [ExportFonts.MartianMono] = ("MartianMono-StdRg", "MartianMono-StdMd"),
        [ExportFonts.MartianMono + SemiBold] = ("MartianMono-StdMd", "MartianMono-StdMd"),
    };

    private static readonly ConcurrentDictionary<string, byte[]> Loaded = new(StringComparer.Ordinal);

    private static readonly ConcurrentDictionary<string, HashSet<int>> Covered = new(StringComparer.Ordinal);

    private static readonly Lock Gate = new();

    private static bool _registered;

    public static PdfFonts Instance { get; } = new();

    /// <summary>Sets this resolver as PDFsharp's, once for the process, before any font is used.</summary>
    public static void Register()
    {
        lock (Gate)
        {
            if (!_registered)
            {
                GlobalFontSettings.FontResolver = Instance;
                _registered = true;
            }
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
    {
        var faces = Families.TryGetValue(familyName, out var known) ? known : Families[ExportFonts.PublicSans];
        return new FontResolverInfo(bold ? faces.Bold : faces.Regular, mustSimulateBold: false, mustSimulateItalic: italic);
    }

    public byte[]? GetFont(string faceName) => Files.ContainsKey(faceName) ? Loaded.GetOrAdd(faceName, Read) : null;

    /// <summary>The face a family's regular or bold weight is set in.</summary>
    public static string FaceOf(string family, bool bold) => Instance.ResolveTypeface(family, bold, italic: false)!.FaceName;

    /// <summary>Whether a face has a glyph for the character (from its <c>cmap</c> table).</summary>
    public static bool Covers(string face, int codePoint) => Covered.GetOrAdd(face, f => CodePoints(Read(f))).Contains(codePoint);

    /// <summary>
    /// The characters a TrueType font maps to a glyph: its Windows Unicode <c>cmap</c> subtable, format 12 (full
    /// repertoire) or format 4 (the Basic Multilingual Plane).
    /// </summary>
    internal static HashSet<int> CodePoints(byte[] font)
    {
        var bytes = font.AsSpan();
        var points = new HashSet<int>();
        var tables = BinaryPrimitives.ReadUInt16BigEndian(bytes[4..]);
        var cmap = -1;
        for (var i = 0; i < tables; i++)
        {
            var entry = 12 + (16 * i);
            if (bytes.Slice(entry, 4).SequenceEqual("cmap"u8))
            {
                cmap = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes[(entry + 8)..]);
            }
        }

        if (cmap < 0)
        {
            return points;
        }

        int? format4 = null;
        int? format12 = null;
        var subtables = BinaryPrimitives.ReadUInt16BigEndian(bytes[(cmap + 2)..]);
        for (var i = 0; i < subtables; i++)
        {
            var record = cmap + 4 + (8 * i);
            var (platform, encoding) = (BinaryPrimitives.ReadUInt16BigEndian(bytes[record..]), BinaryPrimitives.ReadUInt16BigEndian(bytes[(record + 2)..]));
            var at = cmap + (int)BinaryPrimitives.ReadUInt32BigEndian(bytes[(record + 4)..]);
            var format = BinaryPrimitives.ReadUInt16BigEndian(bytes[at..]);
            if (platform == 3 && encoding == 10 && format == 12)
            {
                format12 = at;
            }
            else if (platform == 3 && encoding == 1 && format == 4)
            {
                format4 = at;
            }
        }

        if (format12 is { } table12)
        {
            var groups = BinaryPrimitives.ReadUInt32BigEndian(bytes[(table12 + 12)..]);
            for (var g = 0; g < groups; g++)
            {
                var group = table12 + 16 + (12 * g);
                var (start, end) = (BinaryPrimitives.ReadUInt32BigEndian(bytes[group..]), BinaryPrimitives.ReadUInt32BigEndian(bytes[(group + 4)..]));
                for (var c = start; c <= end && c <= 0x10FFFF; c++)
                {
                    points.Add((int)c);
                }
            }
        }
        else if (format4 is { } table4)
        {
            var segments = BinaryPrimitives.ReadUInt16BigEndian(bytes[(table4 + 6)..]) / 2;
            var ends = table4 + 14;
            var starts = ends + (2 * segments) + 2;
            var deltas = starts + (2 * segments);
            var offsets = deltas + (2 * segments);
            for (var s = 0; s < segments; s++)
            {
                int end = BinaryPrimitives.ReadUInt16BigEndian(bytes[(ends + (2 * s))..]);
                int start = BinaryPrimitives.ReadUInt16BigEndian(bytes[(starts + (2 * s))..]);
                int delta = BinaryPrimitives.ReadInt16BigEndian(bytes[(deltas + (2 * s))..]);
                int offset = BinaryPrimitives.ReadUInt16BigEndian(bytes[(offsets + (2 * s))..]);
                for (var c = start; c <= end && c != 0xFFFF; c++)
                {
                    var glyph = offset == 0
                        ? (c + delta) & 0xFFFF
                        : BinaryPrimitives.ReadUInt16BigEndian(bytes[(offsets + (2 * s) + offset + (2 * (c - start)))..]) is var raw && raw != 0 ? (raw + delta) & 0xFFFF : 0;
                    if (glyph != 0)
                    {
                        points.Add(c);
                    }
                }
            }
        }

        return points;
    }

    /// <summary>A face file's bytes from the assembly.</summary>
    internal static byte[] Read(string faceName)
    {
        var name = $"Vitals.Export.Fonts.{faceName}.ttf";
        using var stream = typeof(PdfFonts).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing from the Vitals.Export assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
~~~~

Create `src/Vitals.Export/ImageSize.cs`:

~~~~csharp
using System.Buffers.Binary;

namespace Vitals.Export;

/// <summary>
/// The pixel size of a PNG, JPEG or GIF, read from its header without decoding it: Word sizes a picture with it, and PDF
/// refuses a picture that would take too much memory to decode (a small file can hold a very large picture). Null when
/// the bytes aren't the type they claim, the header can't be read, the picture is wider or taller than
/// <see cref="MaxSide"/> pixels, holds more than <see cref="MaxPixels"/> or decodes to more than
/// <see cref="MaxDecodedBytes"/> (a 16-bit PNG takes twice the memory), or it is a JPEG that isn't baseline, extended or
/// progressive with 8-bit samples (the kinds PDF readers show); such a picture is listed, not shown.
/// </summary>
internal readonly record struct ImageSize(int Width, int Height, int BytesPerPixel = 4)
{
    public const int MaxSide = 10_000;

    public const long MaxPixels = 20_000_000;

    public const long MaxDecodedBytes = 80_000_000;

    /// <summary>About what decoding the picture takes, in bytes.</summary>
    public long DecodedBytes => (long)Width * Height * BytesPerPixel;

    public static ImageSize? Read(byte[] content, string contentType)
    {
        ArgumentNullException.ThrowIfNull(content);
        var size = contentType switch
        {
            "image/png" => Png(content),
            "image/jpeg" => Jpeg(content),
            "image/gif" => Gif(content),
            _ => null,
        };
        return size is { Width: > 0 and <= MaxSide, Height: > 0 and <= MaxSide } s && (long)s.Width * s.Height <= MaxPixels && s.DecodedBytes <= MaxDecodedBytes ? s : null;
    }

    /// <summary>The IHDR chunk: width, height, then the bit depth (16 doubles the memory a pixel takes).</summary>
    private static ImageSize? Png(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 25 && bytes[..8].SequenceEqual(PngSignature) && bytes.Slice(12, 4).SequenceEqual("IHDR"u8)
            ? new ImageSize(Clamp(BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(16, 4))), Clamp(BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(20, 4))), bytes[24] == 16 ? 8 : 4)
            : null;

    private static ImageSize? Gif(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 10 && (bytes[..6].SequenceEqual("GIF87a"u8) || bytes[..6].SequenceEqual("GIF89a"u8))
            ? new ImageSize(BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(6, 2)), BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(8, 2)))
            : null;

    /// <summary>The first frame header (SOF0 to SOF15, not DHT, JPG or DAC) after the start of the image: SOF0, 1 or 2 at 8 bits.</summary>
    private static ImageSize? Jpeg(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8)
        {
            return null;
        }

        var at = 2;
        while (at + 3 < bytes.Length)
        {
            if (bytes[at] != 0xFF)
            {
                return null;
            }

            var marker = bytes[at + 1];
            if (marker == 0xFF)
            {
                at++;
                continue;
            }

            if (marker is 0x01 or (>= 0xD0 and <= 0xD7))
            {
                at += 2;
                continue;
            }

            if (marker is 0xD9 or 0xDA)
            {
                return null;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(at + 2, 2));
            if (length < 2)
            {
                return null;
            }

            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                return at + 9 <= bytes.Length && (marker is 0xC0 or 0xC1 or 0xC2) && bytes[at + 4] == 8
                    ? new ImageSize(BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(at + 7, 2)), BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(at + 5, 2)))
                    : null;
            }

            at += 2 + length;
        }

        return null;
    }

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static int Clamp(uint value) => value > int.MaxValue ? int.MaxValue : (int)value;
}
~~~~

Create `src/Vitals.Export/ExportPage.cs`:

~~~~csharp
namespace Vitals.Export;

/// <summary>
/// The printed page of Word and PDF exports, as the approved sample's print rules have it: the theme's paper (Letter or
/// A4), margins of 18 mm at the top, 16 mm at the sides and 20 mm at the bottom.
/// </summary>
internal static class ExportPage
{
    public const double TopMm = 18;

    public const double SideMm = 16;

    public const double BottomMm = 20;

    /// <summary>The paper's width and height in millimetres.</summary>
    public static (double Width, double Height) SizeMm(PaperSize paper) => paper == PaperSize.A4 ? (210, 297) : (215.9, 279.4);

    /// <summary>The width text runs across, in points.</summary>
    public static double TextWidthPt(PaperSize paper) => Points(SizeMm(paper).Width - (2 * SideMm));

    /// <summary>The height text runs down, in points.</summary>
    public static double TextHeightPt(PaperSize paper) => Points(SizeMm(paper).Height - TopMm - BottomMm);

    public static double Points(double mm) => mm * 72 / 25.4;
}
~~~~

- [ ] **Step 6: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Export.Tests --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   105, Skipped:     0, Total:   105
~~~~

- [ ] **Step 7: Commit**

Commit:

~~~~bash
git add Directory.Packages.props src/Vitals.Export/Vitals.Export.csproj src/Vitals.Export/Pdf/PdfFonts.cs src/Vitals.Export/ImageSize.cs src/Vitals.Export/ExportPage.cs
git add src/Vitals.Export/Fonts/BarlowCondensed-Medium.ttf src/Vitals.Export/Fonts/BarlowCondensed-SemiBold.ttf src/Vitals.Export/Fonts/BarlowCondensed-Bold.ttf
git add src/Vitals.Export/Fonts/PublicSans-Regular.ttf src/Vitals.Export/Fonts/PublicSans-SemiBold.ttf src/Vitals.Export/Fonts/PublicSans-Bold.ttf
git add src/Vitals.Export/Fonts/MartianMono-StdRg.ttf src/Vitals.Export/Fonts/MartianMono-StdMd.ttf
git add tests/Vitals.Export.Tests/PdfFontsTests.cs tests/Vitals.Export.Tests/ImageSizeTests.cs
git commit -m "feat(export): Word and PDF packages, the TrueType fonts and picture sizes

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---
### Task 3: The PDF export

Decisions 18, 20, 21 and 24. The export document laid out by MigraDoc in the sample's printed look, with its header,
footer, page numbers, sensitive notice, contents and bookmarks, checked by reading the text back with PdfPig.

**Files:**
- Modify: `src/Vitals.Export/ExportWording.cs`, `src/Vitals.Export/Html/HtmlStyles.cs`, `src/Vitals.Export/ExportRenderer.cs`, `tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj`, `tests/Vitals.Export.Tests/ExportRendererTests.cs`
- Create: `src/Vitals.Export/Printed.cs`, `src/Vitals.Export/TableWidths.cs`, `src/Vitals.Export/Pdf/PdfRenderer.cs`
- Test: `tests/Vitals.Export.Tests/Support/PdfText.cs`, `tests/Vitals.Export.Tests/PdfRendererTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj`, replace:

~~~~xml
    <PackageReference Include="NJsonSchema" />
~~~~

with:

~~~~xml
    <PackageReference Include="NJsonSchema" />
    <PackageReference Include="PdfPig" />
~~~~

Create `tests/Vitals.Export.Tests/Support/PdfText.cs`:

~~~~csharp
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Vitals.Export.Tests.Support;

/// <summary>
/// A PDF export read back with PdfPig (Apache-2.0, tests only): each page's words joined by spaces, so a test can look
/// for a phrase on a page whatever the lines and columns.
/// </summary>
internal sealed class PdfText : IDisposable
{
    private readonly PdfDocument _pdf;

    public PdfText(byte[] content)
    {
        _pdf = PdfDocument.Open(content);
        Pages = _pdf.GetPages().Select(Words).ToList();
    }

    public PdfDocument Document => _pdf;

    public IReadOnlyList<string> Pages { get; }

    public string All => string.Join("\n", Pages);

    public void Dispose() => _pdf.Dispose();

    private static string Words(Page page) => string.Join(" ", page.GetWords().Select(w => w.Text));
}
~~~~

Create `tests/Vitals.Export.Tests/PdfRendererTests.cs`:

~~~~csharp
using System.Text;
using UglyToad.PdfPig.Outline;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Pdf;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>
/// The PDF export (sub-project 3 spec 3b, 6), checked by reading its text back with PdfPig: the title, the sections in
/// order, the header, footer and page numbers, the sensitive notice on every page when it applies, the bookmarks, the
/// embedded fonts, images, links and the theme's paper.
/// </summary>
public sealed class PdfRendererTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private static readonly string[] HarborSections =
        ["Overview", "Environments", "Support contacts", "Vendor", "License and contract", "Certificates and secrets", "Operations", "Components", "Common problems and solutions", "Links", "Attachments"];

    private static ExportDocument Document(IReadOnlyList<ExportSection> sections, string name = "Test system", bool sensitive = false) => new(
        new ExportTitle { IsSystem = true, Name = name, ClassCode = "A", ReviewCycleDays = 90, TemplateName = "Vended System", TemplateVersion = 1, NextReviewDue = new DateOnly(2027, 1, 1) },
        new ExportFacts(At, "Marcus Lee", new ExportOptions(ExportFormat.Pdf, IncludeSensitive: sensitive), At, "Dana Whitfield"),
        sections);

    private static ExportAttachment File(string name, string type, byte[]? content) =>
        new(Guid.CreateVersion7(), name, type, content?.Length ?? 0, new string('a', 64), At, "Dana Whitfield") { Content = content };

    private async Task<RenderedExport> HarborAsync(bool sensitive, ExportTheme? theme = null) =>
        PdfRenderer.Render((await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Pdf, IncludeSensitive: sensitive))).Document, theme ?? ExportTheme.Default);

    [Fact]
    public async Task Harbor_hr_has_its_title_block_then_every_section_in_order_with_the_documents_properties()
    {
        var file = await HarborAsync(sensitive: true);
        using var pdf = new PdfText(file.Content);

        Assert.Equal(("Harbor-HR-2026-10-03.pdf", "application/pdf"), (file.FileName, file.ContentType));
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(file.Content, 0, 5));
        Assert.Contains("Harbor HR", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("VITALS · SYSTEM RECORD VENDED SYSTEM TEMPLATE V1 EXPORTED OCT 3, 2026 AT 14:32 UTC", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("Cloud HR and payroll platform used by all 1,900 county employees", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("NEXT REVIEW DUE", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("Nov 21, 2026", pdf.Pages[0], StringComparison.Ordinal);
        var at = HarborSections.Select((s, i) => pdf.All.IndexOf($"{i + 1:00} {s.ToUpperInvariant()}", StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, at);
        Assert.Equal(at.Order(), at);
        Assert.Contains("A copy of Harbor HR as it was when it was exported.", pdf.Pages[^1], StringComparison.Ordinal);
        Assert.Contains("PDF, Letter pages", pdf.Pages[^1], StringComparison.Ordinal);
        Assert.Equal(("Harbor HR", "Marcus Lee", "VITALS"), (pdf.Document.Information.Title, pdf.Document.Information.Author, pdf.Document.Information.Creator));
    }

    [Fact]
    public async Task Every_page_has_the_footer_and_page_x_of_y_and_from_page_two_the_record_and_organization()
    {
        using var pdf = new PdfText((await HarborAsync(sensitive: false, ExportTheme.Default with { OrganizationName = "Riverton County IT", FooterLine = "Internal use" })).Content);

        Assert.InRange(pdf.Pages.Count, 5, 15);
        for (var i = 0; i < pdf.Pages.Count; i++)
        {
            Assert.Contains($"Page {i + 1} of {pdf.Pages.Count}", pdf.Pages[i], StringComparison.Ordinal);
            Assert.Contains("Exported Oct 3, 2026 by Marcus Lee · Internal use", pdf.Pages[i], StringComparison.Ordinal);
            Assert.Equal(i > 0, pdf.Pages[i].Contains("HARBOR HR · SYSTEM RECORD", StringComparison.Ordinal));
        }

        Assert.StartsWith("RIVERTON COUNTY IT SYSTEM RECORD · EXPORTED OCT 3, 2026", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("RIVERTON COUNTY IT", pdf.Pages[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_sensitive_fields_every_page_says_so_and_no_secret_value_is_in_the_file()
    {
        var file = await HarborAsync(sensitive: true);
        using var pdf = new PdfText(file.Content);

        Assert.All(pdf.Pages, page => Assert.Contains("CONTAINS SENSITIVE FIELDS (METADATA ONLY)", page, StringComparison.Ordinal));
        Assert.Contains("Contains sensitive fields: secrets and certificates (metadata only)", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("Value stored in VITALS", pdf.All, StringComparison.Ordinal);
        Assert.Contains("EXPIRES IN 12 d CERTIFICATE harbor.riverton.example", pdf.All, StringComparison.Ordinal);
        Assert.DoesNotContain(SampleData.SftpSecretValue, pdf.All, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_sensitive_fields_no_page_has_the_notice_and_the_file_says_what_was_left_out()
    {
        var file = await HarborAsync(sensitive: false);
        using var pdf = new PdfText(file.Content);

        Assert.DoesNotContain("SENSITIVE", pdf.All, StringComparison.Ordinal);
        Assert.Contains("Certificates and secrets were left out of this export. Their details are in VITALS, on Harbor HR’s page.", pdf.All, StringComparison.Ordinal);
        Assert.Contains("— Certificates and secrets left out", pdf.Pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Value stored in VITALS", pdf.All, StringComparison.Ordinal);
        Assert.DoesNotContain(SampleData.SftpSecretValue, pdf.All, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_sections_components_and_knowledge_entries_are_bookmarks_and_the_contents_give_their_pages()
    {
        using var pdf = new PdfText((await HarborAsync(sensitive: true)).Content);

        Assert.True(pdf.Document.TryGetBookmarks(out var bookmarks));
        var roots = bookmarks!.Roots.Cast<DocumentBookmarkNode>().ToList();
        Assert.Equal(HarborSections.Select((s, i) => $"{i + 1:00} {s}"), roots.Select(r => r.Title));
        Assert.Equal(["Nightly roster sync", "Payroll export feed", "SAML sign-in connector"], roots[7].Children.Select(c => c.Title));
        Assert.Equal("KB-0031 Payroll export fails with SFTP timeout", roots[8].Children[0].Title);
        foreach (var (root, index) in roots.Select((r, i) => (r, i)))
        {
            Assert.Contains($"{index + 1:00} " + HarborSections[index].ToUpperInvariant(), $"{index + 1:00} " + pdf.Pages[root.PageNumber - 1], StringComparison.Ordinal);
            Assert.Contains($"{index + 1:00} {HarborSections[index]} {root.PageNumber}", pdf.Pages[0], StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_themes_fonts_are_embedded_and_nothing_else_is_used()
    {
        var file = await HarborAsync(sensitive: true);
        using var pdf = new PdfText(file.Content);

        // Embedded subsets are named "ABCDEF+" and the face's own name, such as "Public Sans Regular".
        var fonts = pdf.Document.GetPages().SelectMany(p => p.Letters).Select(l => l.FontName ?? string.Empty).ToHashSet();
        Assert.All(fonts, font => Assert.Matches(@"^[A-Z]{6}\+(Barlow Condensed|Public Sans|Martian Mono)", font));
        Assert.Equal(3, fonts.Select(f => f[7..].Split(' ', ',')[0]).Distinct().Count());
        Assert.Contains("/FontFile2", Encoding.Latin1.GetString(file.Content), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_architecture_diagram_is_on_its_page_and_an_image_pdf_cannot_show_reads_see_attachment()
    {
        using var harbor = new PdfText((await HarborAsync(sensitive: false)).Content);
        var gif = File("flow.gif", "image/gif", [.. "GIF89a"u8, 2, 0, 2, 0, 0x80, 0, 0]);
        var damaged = File("broken.png", "image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 9, 0, 0, 0, 9, 8, 2, 0, 0, 0, 1, 2, 3]);
        var huge = File("huge.png", "image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 0x4E, 0x20, 0, 0, 0x4E, 0x20, 8, 2, 0, 0, 0]);
        var none = File("later.png", "image/png", null);
        var corrupt = File("corrupt.png", "image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 9, 0, 0, 0, 9, 8, 2, 0, 0, 0, 0x2E, 0x46, 0x60, 0x1B, 0, 0, 0, 8, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9C, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4, 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82]);
        using var refused = new PdfText(PdfRenderer.Render(Document([new ExportSection("sec-a", "A", [new ImageBlock(gif, "Flow"), new ImageBlock(damaged, "Broken"), new ImageBlock(huge, "Huge"), new ImageBlock(none, "Later"), new ImageBlock(corrupt, "Corrupt")])]), ExportTheme.Default).Content);

        Assert.Equal(1, harbor.Document.GetPages().Sum(p => p.GetImages().Count()));
        Assert.Contains("PNG harbor-architecture.png PNG image · 2 KB · Added Oct 3, 2026 by Marcus Lee", harbor.All, StringComparison.Ordinal);
        Assert.Equal(0, refused.Document.GetPages().Sum(p => p.GetImages().Count()));
        foreach (var name in new[] { "flow.gif", "broken.png", "huge.png", "later.png", "corrupt.png" })
        {
            Assert.Contains($"See attachment {name}", refused.All, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Text_from_the_record_is_text_and_links_are_web_or_mail_addresses_only()
    {
        const string Hostile = "<script>alert(1)</script> \"quoted\" & \u0007bell \uD800 a😀😀😀😀😀😀😀😀😀😀😀😀😀😀";
        var document = Document(
            [new ExportSection("sec-a", Hostile, [new ParagraphBlock([new TextRun(Hostile + " "), new LinkRun("javascript:alert(1)", "bad link"), new TextRun(" "), new LinkRun("https://example.org/a", "good link"), new TextRun(" "), new LinkRun("mailto:dana@riverton.example", "mail")])])],
            name: Hostile[..Hostile.IndexOf('\uD800', StringComparison.Ordinal)]);

        using var pdf = new PdfText(PdfRenderer.Render(document, ExportTheme.Default with { OrganizationName = Hostile, FooterLine = Hostile }).Content);

        Assert.Contains("<script>alert(1)</script> \"quoted\" & bell", pdf.Pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("\uD800", pdf.All, StringComparison.Ordinal);
        Assert.Contains("badlinkgoodlinkmail", string.Concat(pdf.All.Where(char.IsLetter)), StringComparison.Ordinal);
        Assert.Equal(["https://example.org/a", "mailto:dana@riverton.example"], pdf.Document.GetPages().SelectMany(p => p.GetHyperlinks()).Select(h => h.Uri).Where(u => u is not null).Order());
    }

    [Fact]
    public void A_character_the_fonts_lack_is_a_question_mark_and_martian_mono_draws_what_it_has()
    {
        var document = Document([new ExportSection("sec-a", "A", [new ParagraphBlock([new TextRun("Settings → Network, Москва, Αθήνα, done ✓ 😀.")])])]);

        using var pdf = new PdfText(PdfRenderer.Render(document, ExportTheme.Default).Content);

        Assert.Contains("Settings → Network, Москва, ?????, done ✓ ?.", pdf.All, StringComparison.Ordinal);
        Assert.Contains(pdf.Document.GetPage(1).Letters, l => l.Value == "→" && (l.FontName ?? string.Empty).Contains("Martian Mono", StringComparison.Ordinal));
    }

    [Fact]
    public void A_long_table_repeats_its_header_row_on_every_page_it_spans()
    {
        var rows = Enumerable.Range(1, 120).Select(i => (ExportRow)new ExportDataRow([[new TextRun($"host-{i:000}.corp.riverton.example", TextStyle.Mono)], [new TextRun($"10.20.4.{i}", TextStyle.Mono)]])).ToList();
        var document = Document([new ExportSection("sec-a", "Environments", [new TableBlock([new ExportColumn("Host"), new ExportColumn("IP", ColumnWidth.Ip)], rows)])]);

        using var pdf = new PdfText(PdfRenderer.Render(document, ExportTheme.Default).Content);

        var spanned = pdf.Pages.Where(p => p.Contains("host-", StringComparison.Ordinal)).ToList();
        Assert.True(spanned.Count > 1);
        Assert.All(spanned, page => Assert.Contains("HOST IP", page, StringComparison.Ordinal));
        Assert.Contains("host-120.corp.riverton.example 10.20.4.120", pdf.All, StringComparison.Ordinal);
    }

    [Fact]
    public void Long_values_run_over_pages_and_every_letter_stays_on_its_page()
    {
        static ParagraphBlock Step(int n) => new([new TextRun($"Step {n}: check the replication queue on the node, then fail over the listener and confirm that each database is synchronized before you go on.")]);
        var runbook = Enumerable.Range(1, 60).Select(n => (ExportBlock)Step(n)).ToList();
        var solution = Enumerable.Range(1, 40).Select(n => (ExportBlock)Step(n)).ToList();
        var thumbprint = string.Join(":", Enumerable.Range(0, 40).Select(n => n.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)));
        var longCell = string.Concat(Enumerable.Repeat("A very long note in one cell of a table field. ", 50));
        var document = Document(
        [
            new ExportSection("sec-a", "Operations", [new KeyValueBlock([new KeyValueRow("Thumbprint", [new ParagraphBlock([new TextRun(thumbprint, TextStyle.Mono)])]), new KeyValueRow("Runbook", runbook)])]),
            new ExportSection(ExportAnchors.Knowledge, "Common problems and solutions", [new KnowledgeEntryBlock("KB-0001", "Failing over", At, "Dana Whitfield", [], [new KeyValueRow("Cause", [Step(0)]), new KeyValueRow("Solution", solution), new KeyValueRow("Follow-up", [Step(99)])])]),
            new ExportSection("sec-b", "Notes", [new TableBlock([new ExportColumn("Note")], [new ExportDataRow([[new TextRun(longCell + "The end of the note.")]])])]),
        ]);

        using var pdf = new PdfText(PdfRenderer.Render(document, ExportTheme.Default).Content);

        Assert.True(pdf.Pages.Count >= 4);
        Assert.Contains("Step 60: check the replication queue", pdf.All, StringComparison.Ordinal);
        Assert.Contains("Step 40: check the replication queue", pdf.All[pdf.All.IndexOf("FAILING OVER", StringComparison.OrdinalIgnoreCase)..], StringComparison.Ordinal);
        Assert.Contains("The end of the note.", pdf.All, StringComparison.Ordinal);
        var entry = pdf.All[pdf.All.IndexOf("FAILING OVER", StringComparison.OrdinalIgnoreCase)..];
        Assert.True(entry.IndexOf("CAUSE", StringComparison.Ordinal) < entry.IndexOf("SOLUTION", StringComparison.Ordinal) && entry.IndexOf("SOLUTION", StringComparison.Ordinal) < entry.IndexOf("FOLLOW-UP", StringComparison.Ordinal));
        foreach (var page in pdf.Document.GetPages())
        {
            Assert.All(page.Letters, letter => Assert.True(
                letter.BoundingBox.Left >= 0 && letter.BoundingBox.Right <= page.Width - 40 && letter.BoundingBox.Bottom >= 0 && letter.BoundingBox.Top <= page.Height,
                $"{letter.Value} at {letter.BoundingBox} is off page {page.Number}"));
        }
    }

    [Fact]
    public async Task No_section_heading_is_the_last_thing_on_its_page()
    {
        using var pdf = new PdfText((await HarborAsync(sensitive: true)).Content);

        Assert.True(pdf.Document.TryGetBookmarks(out var bookmarks));
        foreach (var (root, index) in bookmarks!.Roots.Cast<DocumentBookmarkNode>().Select((r, i) => (r, i)))
        {
            var page = pdf.Document.GetPage(root.PageNumber);
            var first = HarborSections[index].ToUpperInvariant().Split(' ')[0];
            var heading = page.GetWords().First(w => w.Text == first);
            Assert.Contains(page.GetWords(), w => w.BoundingBox.Top < heading.BoundingBox.Bottom - 6 && w.BoundingBox.Bottom > 70);
        }
    }

    [Fact]
    public async Task A_component_exports_with_its_system_named_on_its_plate()
    {
        using var pdf = new PdfText(PdfRenderer.Render((await samples.BuildAsync(SampleData.PayrollExportFeed, new ExportOptions(ExportFormat.Pdf, IncludeSensitive: true))).Document, ExportTheme.Default).Content);

        Assert.Contains("COMPONENT OF HARBOR HR", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("Payroll export feed", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("COMPONENT RECORD · EXPORTED OCT 3, 2026", pdf.Pages[0], StringComparison.Ordinal);
        Assert.Contains("svc_harbor_sftp", pdf.All, StringComparison.Ordinal);
        Assert.All(pdf.Pages, page => Assert.Contains("CONTAINS SENSITIVE FIELDS (METADATA ONLY)", page, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Exports_made_at_the_same_time_are_each_whole()
    {
        var document = (await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Pdf))).Document;

        var files = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => PdfRenderer.Render(document, ExportTheme.Default).Content)));

        var pages = files.Select(f =>
        {
            using var pdf = new PdfText(f);
            return (pdf.Pages.Count, pdf.All.Contains("10 ATTACHMENTS", StringComparison.Ordinal));
        }).Distinct().ToList();
        Assert.True(Assert.Single(pages).Item2);
    }

    [Theory]
    [InlineData(PaperSize.Letter, 612, 792)]
    [InlineData(PaperSize.A4, 595, 842)]
    public void The_paper_is_the_themes(PaperSize paper, int width, int height)
    {
        using var pdf = new PdfText(PdfRenderer.Render(Document([]), ExportTheme.Default with { Paper = paper }).Content);

        var page = pdf.Document.GetPage(1);
        Assert.Equal((width, height), ((int)Math.Round(page.Width), (int)Math.Round(page.Height)));
        Assert.Contains($"PDF, {(paper == PaperSize.A4 ? "A4" : "Letter")} pages", pdf.All, StringComparison.Ordinal);
    }
}
~~~~

In `tests/Vitals.Export.Tests/ExportRendererTests.cs`, replace:

~~~~csharp
    [InlineData(ExportFormat.Json, "Harbor-HR-2026-10-03.json", "application/json; charset=utf-8")]
~~~~

with:

~~~~csharp
    [InlineData(ExportFormat.Json, "Harbor-HR-2026-10-03.json", "application/json; charset=utf-8")]
    [InlineData(ExportFormat.Pdf, "Harbor-HR-2026-10-03.pdf", "application/pdf")]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0103: The name 'PdfRenderer' does not exist in the current context 
~~~~

- [ ] **Step 3: The printed wording, shared with HTML**

In `src/Vitals.Export/ExportWording.cs`, replace:

~~~~csharp
    /// <summary>"Exported Oct 3, 2026 by Marcus Lee".</summary>
~~~~

with:

~~~~csharp
    /// <summary>The printed header's notice when sensitive fields are included (every page of a PDF).</summary>
    public const string SensitiveHeader = "Contains sensitive fields (metadata only)";

    /// <summary>"Harbor HR · System record": the printed header from page 2.</summary>
    public static string PageHeader(ExportDocument document) => $"{document.Title.Name} · {document.Title.KindText}";

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee  ·  Riverton County IT · Internal use": the printed footer.</summary>
    public static string PageFooter(ExportDocument document, ExportTheme theme) =>
        ExportedBy(document) + (string.IsNullOrWhiteSpace(theme.FooterLine) ? string.Empty : $"  ·  {theme.FooterLine.Trim()}");

    /// <summary>The export record's format: "PDF, Letter pages", "Word document".</summary>
    public static string PrintedFormat(ExportFormat format, ExportTheme theme) =>
        format == ExportFormat.Pdf ? $"PDF, {(theme.Paper == PaperSize.A4 ? "A4" : "Letter")} pages" : "Word document";

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee".</summary>
~~~~

In `src/Vitals.Export/Html/HtmlStyles.cs`, replace:

~~~~csharp
        var footer = ExportWording.ExportedBy(document) + (string.IsNullOrWhiteSpace(theme.FooterLine) ? string.Empty : $"  ·  {theme.FooterLine.Trim()}");
~~~~

with:

~~~~csharp
        var footer = ExportWording.PageFooter(document, theme);
~~~~

- [ ] **Step 4: Printed text, column widths, and the renderer**

`Printed` holds what Word (Task 4) and PDF share about printed text: text either format can hold, where a long word may
break, and whether a value is short enough to sit in a table row that never splits.

Create `src/Vitals.Export/Printed.cs`:

~~~~csharp
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export;

/// <summary>
/// What Word and PDF exports share about printed text: text either format can hold, places a long word may break, and
/// whether a value is short enough to sit in a table row. A table row never splits across pages (MigraDoc can't split
/// one and cuts off what doesn't fit; Word hides what doesn't fit in a row kept whole), so a long value flows under its
/// label instead, and a table with a very long cell is written as lines.
/// </summary>
internal static class Printed
{
    /// <summary>The most text a field's value may hold to stay in a table row.</summary>
    public const int RowCharacters = 800;

    /// <summary>The most lines (paragraphs, line breaks, list items, code lines) a value may hold to stay in a table row.</summary>
    public const int RowLines = 16;

    /// <summary>The most text a data table's cell may hold before the table is written as lines.</summary>
    public const int CellCharacters = 1200;

    /// <summary>
    /// Text XML and PDF can hold: tabs become four spaces; control characters, unpaired surrogates and the noncharacters
    /// U+FFFE and U+FFFF are dropped.
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var clean = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\t')
            {
                clean.Append("    ");
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                clean.Append(c).Append(text[++i]);
            }
            else if (!char.IsControl(c) && !char.IsSurrogate(c) && c is not '\uFFFE' and not '\uFFFF')
            {
                clean.Append(c);
            }
        }

        return clean.ToString();
    }

    /// <summary>At most <paramref name="length"/> characters, ending "…" when cut; never between the halves of a surrogate pair.</summary>
    public static string Clip(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        var cut = length - 1;
        if (char.IsLowSurrogate(text[cut]))
        {
            cut--;
        }

        return text[..cut].TrimEnd() + "…";
    }

    /// <summary>
    /// A long word (an address, a thumbprint, a path) with places it may break: PDF lines break only at spaces and
    /// hyphens, so a zero-width space (neither drawn nor extracted) follows the punctuation in any word over 24
    /// characters, and every 24th character of one without any; never inside a surrogate pair.
    /// </summary>
    public static string Breakable(string text)
    {
        if (text.Length <= 24)
        {
            return text;
        }

        var result = new StringBuilder(text.Length + 8);
        var run = 0;
        foreach (var c in text)
        {
            result.Append(c);
            run = char.IsWhiteSpace(c) ? 0 : run + 1;
            if (!char.IsHighSurrogate(c) && (c is '.' or '@' or '/' or ':' or '_' or '?' or '&' or '=' or '\\' || run >= 24))
            {
                result.Append('\u200B');
                run = 0;
            }
        }

        return result.ToString();
    }

    /// <summary>Whether a field's value is short text (paragraphs, lists, code, quotes, a value slot) that fits in a table row.</summary>
    public static bool FitsInRow(IReadOnlyList<ExportBlock> value)
    {
        if (!value.All(b => b is ParagraphBlock or ListBlock or CodeBlock or QuoteBlock or HeadingBlock or ValueSlotBlock))
        {
            return false;
        }

        var (characters, lines) = Size(value);
        return characters <= RowCharacters && lines <= RowLines;
    }

    /// <summary>Whether every cell of a data table is short enough for a row that never splits.</summary>
    public static bool CellsFit(TableBlock table) =>
        table.Rows.OfType<ExportDataRow>().All(row => row.Cells.All(cell => ExportValues.PlainText(cell).Length <= CellCharacters));

    private static (int Characters, int Lines) Size(IEnumerable<ExportBlock> blocks)
    {
        var characters = 0;
        var lines = 0;
        foreach (var block in blocks)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    characters += ExportValues.PlainText(paragraph.Inlines).Length;
                    lines += 1 + paragraph.Inlines.Count(i => i is LineBreak);
                    break;
                case HeadingBlock heading:
                    characters += heading.Text.Length;
                    lines++;
                    break;
                case CodeBlock code:
                    characters += code.Text.Length;
                    lines += 1 + code.Text.Count(c => c == '\n');
                    break;
                case ListBlock list:
                    foreach (var item in list.Items)
                    {
                        var (c, l) = Size(item);
                        characters += c;
                        lines += Math.Max(1, l);
                    }

                    break;
                case QuoteBlock quote:
                    var (qc, ql) = Size(quote.Blocks);
                    characters += qc;
                    lines += ql;
                    break;
                default:
                    lines++;
                    break;
            }
        }

        return (characters, lines);
    }
}
~~~~

Create `src/Vitals.Export/TableWidths.cs`:

~~~~csharp
using PdfSharp.Drawing;
using Vitals.Core.Export;
using Vitals.Export.Pdf;

namespace Vitals.Export;

/// <summary>
/// Column widths for a data table in Word and PDF, sized as a browser sizes the HTML export's: each column wants its
/// longest line, and when they don't all fit, the room is shared out above each column's longest word. Data in the
/// monospaced font (a host name, an address) keeps to one line. The sample's IP, phone and link columns have fixed
/// widths. Text is measured with the fonts PDF exports embed. Widths are points.
/// </summary>
internal static class TableWidths
{
    public static double[] For(TableBlock table, double width, ExportTheme theme)
    {
        PdfFonts.Register();
        var headSemi = theme.SafeHeadingFont + PdfFonts.SemiBold;
        var body = theme.SafeBodyFont;
        var bodySemi = body + PdfFonts.SemiBold;
        var measure = XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
        double Measure(string text, string font, double size) => text.Length == 0 ? 0 : measure.MeasureString(text, new XFont(font, size)).Width;

        var count = table.Columns.Count;
        var widest = new double[count];
        var longestWord = new double[count];
        var fixedWidth = new double?[count];
        for (var i = 0; i < count; i++)
        {
            var column = table.Columns[i];
            fixedWidth[i] = column.Width switch
            {
                ColumnWidth.Ip => 84,
                ColumnWidth.Phone => 112.5,
                ColumnWidth.Link => 96,
                _ => null,
            };
            var header = Measure(column.Header.ToUpperInvariant(), headSemi, 9) + 6;
            widest[i] = header;
            longestWord[i] = header;
        }

        foreach (var row in table.Rows.OfType<ExportDataRow>())
        {
            for (var i = 0; i < count && i < row.Cells.Count; i++)
            {
                foreach (var (text, font, size, nowrap) in Pieces(row.Cells[i], body, bodySemi))
                {
                    var whole = Measure(text, font, size) + 6;
                    widest[i] = Math.Max(widest[i], whole);
                    var word = nowrap ? whole : text.Split(' ').Select(w => Measure(w, font, size) + 6).DefaultIfEmpty(0).Max();
                    longestWord[i] = Math.Max(longestWord[i], word);
                }
            }
        }

        var widths = new double[count];
        var auto = Enumerable.Range(0, count).Where(i => fixedWidth[i] is null).ToList();
        var free = width - fixedWidth.Sum(w => w ?? 0);
        foreach (var i in Enumerable.Range(0, count))
        {
            widths[i] = fixedWidth[i] ?? Math.Min(longestWord[i], free);
        }

        var floors = auto.Sum(i => widths[i]);
        if (floors >= free)
        {
            foreach (var i in auto)
            {
                widths[i] *= free / floors;
            }
        }
        else
        {
            // Each column grows towards its longest line; what is left after that goes to every column alike.
            var room = free - floors;
            var wanted = auto.Sum(i => Math.Max(0, widest[i] - widths[i]));
            foreach (var i in auto)
            {
                widths[i] += wanted <= 0 ? 0 : Math.Min(widest[i] - widths[i], room * ((widest[i] - widths[i]) / wanted));
            }

            var left = free - auto.Sum(i => widths[i]);
            foreach (var i in auto)
            {
                widths[i] += left / auto.Count;
            }
        }

        return widths;
    }

    /// <summary>The lines of a cell, each with the font it is set in; data in the monospaced font keeps to one line.</summary>
    private static IEnumerable<(string Text, string Font, double Size, bool NoWrap)> Pieces(IReadOnlyList<ExportInline> inlines, string body, string bodySemi)
    {
        var line = new List<(string Text, string Font, double Size, bool NoWrap)>();
        foreach (var inline in inlines.Append(LineBreak.Instance))
        {
            if (inline is LineBreak)
            {
                if (line.Count > 0)
                {
                    var font = line[0].Font;
                    yield return (string.Concat(line.Select(l => l.Text)), font, line.Max(l => l.Size), line.All(l => l.NoWrap));
                    line.Clear();
                }

                continue;
            }

            var (text, style) = inline switch
            {
                TextRun run => (run.Text, run.Style),
                LinkRun link => (link.Text, link.Style),
                _ => (string.Empty, TextStyle.None),
            };
            var mono = (style & (TextStyle.Mono | TextStyle.Code)) != 0;
            var muted = (style & TextStyle.Muted) != 0;
            line.Add((text, mono ? ExportFonts.MartianMono : (style & TextStyle.Bold) != 0 ? bodySemi : body, mono ? 8.25 : muted ? 9 : 9.75, mono && !text.Contains(' ', StringComparison.Ordinal) && text.Length <= 40));
        }
    }
}
~~~~

Create `src/Vitals.Export/Pdf/PdfRenderer.cs`:

~~~~csharp
using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vitals.Core.Export;
using MColor = MigraDoc.DocumentObjectModel.Color;

namespace Vitals.Export.Pdf;

/// <summary>
/// The PDF export (sub-project 3 spec 3b): the export document laid out by MigraDoc in the printed look of the approved
/// sample <c>docs/design-samples/sub-project-3/exported-system.html</c>. Letter or A4 pages with the sample's margins;
/// from page 2 a header with the record and the organization; on every page a footer with the export date, the theme's
/// footer line and "Page x of y", and, when sensitive fields are included, the sensitive notice. The contents list the
/// sections with their pages, and the same sections, components and knowledge entries are the file's bookmarks. The
/// theme's fonts are embedded. Links are http, https or mailto only; images are PNG or JPEG of the record's own, within
/// <see cref="ImageSize"/>'s limits, or "See attachment …".
/// </summary>
public static class PdfRenderer
{
    public const string ContentType = "application/pdf";

    public static RenderedExport Render(ExportDocument document, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(theme);
        PdfFonts.Register();
        return new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "pdf"), ContentType, new Writer(document, theme).Write());
    }

    /// <summary>One export's layout. Sizes are points: the sample's pixels times 0.75.</summary>
    private sealed class Writer
    {
        private static readonly MColor Ink = Hex("#111B27");
        private static readonly MColor Steel = Hex("#5A6675");
        private static readonly MColor Hair = Hex("#C9CFD6");
        private static readonly MColor HairStrong = Hex("#A9B2BC");
        private static readonly MColor Edge = Hex("#3B4756");
        private static readonly MColor Panel = Hex("#F7F8F9");
        private static readonly MColor Amber = Hex("#F2A900");
        private static readonly MColor Red = Hex("#C62D1F");
        private static readonly MColor CodeBackground = Hex("#EEF1F4");
        private static readonly MColor White = Hex("#FFFFFF");
        private static readonly MColor OnAccentDim = Hex("#D0D3D8");

        private const string Mono = ExportFonts.MartianMono;
        private const string MonoMedium = ExportFonts.MartianMono + PdfFonts.SemiBold;

        private const double Line = 0.75;
        private const double Line2 = 1.5;
        private const double SectionGap = 15;
        private const double BlockGap = 12;
        private const double ProseGap = 6;
        private const double NumberBox = 24;
        private const double NumberIndent = 33;

        /// <summary>What the pictures of one export may take together when decoded: three of the largest one may.</summary>
        private const long MaxDecodedBytes = 3 * ImageSize.MaxDecodedBytes;

        private readonly ExportDocument _document;
        private readonly ExportTheme _theme;
        private readonly Document _doc = new();
        private readonly MColor _accent;
        private readonly string _head;
        private readonly string _headSemi;
        private readonly string _body;
        private readonly string _bodySemi;
        private readonly double _width;
        private readonly XGraphics _measure = XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
        private readonly Dictionary<DocumentObject, string> _numbers = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<DocumentObject, (string Title, int Level)> _outlines = new(ReferenceEqualityComparer.Instance);
        private Section _section = null!;
        private long _decoded;

        public Writer(ExportDocument document, ExportTheme theme)
        {
            _document = document;
            _theme = theme;
            _accent = Hex(theme.SafeAccent);
            _head = theme.SafeHeadingFont;
            _headSemi = _head + PdfFonts.SemiBold;
            _body = theme.SafeBodyFont;
            _bodySemi = _body + PdfFonts.SemiBold;
            _width = ExportPage.TextWidthPt(theme.Paper);
        }

        private ExportTitle Title => _document.Title;

        private ExportFacts Facts => _document.Facts;

        public byte[] Write()
        {
            _doc.Info.Title = Printed.Clean(Title.Name);
            _doc.Info.Author = Printed.Clean(Facts.ExportedBy);
            _doc.Info.Subject = Printed.Clean($"{Title.KindText} · {_theme.OrganizationText}");
            var normal = _doc.Styles[StyleNames.Normal]!;
            normal.Font.Name = _body;
            normal.Font.Size = 10.5;
            normal.Font.Color = Ink;
            normal.ParagraphFormat.LineSpacingRule = LineSpacingRule.Multiple;
            normal.ParagraphFormat.LineSpacing = 1.2;
            normal.ParagraphFormat.WidowControl = true;

            _section = _doc.AddSection();
            var (width, height) = ExportPage.SizeMm(_theme.Paper);
            var setup = _section.PageSetup;
            setup.PageFormat = _theme.Paper == PaperSize.A4 ? PageFormat.A4 : PageFormat.Letter;
            setup.PageWidth = Unit.FromMillimeter(width);
            setup.PageHeight = Unit.FromMillimeter(height);
            setup.TopMargin = Unit.FromMillimeter(ExportPage.TopMm);
            setup.BottomMargin = Unit.FromMillimeter(ExportPage.BottomMm);
            setup.LeftMargin = Unit.FromMillimeter(ExportPage.SideMm);
            setup.RightMargin = Unit.FromMillimeter(ExportPage.SideMm);
            setup.HeaderDistance = Unit.FromMillimeter(9);
            setup.FooterDistance = Unit.FromMillimeter(11);
            setup.DifferentFirstPageHeaderFooter = true;
            Headers();

            RunningHead();
            Plate();
            if (Facts.ContainsSensitive)
            {
                Gap(SectionGap);
                Notice();
            }

            Gap(SectionGap);
            Contents();
            var number = 0;
            foreach (var section in _document.Sections)
            {
                Section(section, section.IsLeftOut ? 0 : ++number);
            }

            Gap(SectionGap);
            ExportRecord();

            var renderer = new PdfDocumentRenderer { Document = _doc, Language = "en" };
            renderer.RenderDocument();
            Decorate(renderer);
            var pdf = renderer.PdfDocument;
            pdf.Info.Creator = "VITALS";
            pdf.Info.CreationDate = Facts.ExportedAt;
            pdf.Info.ModificationDate = Facts.ExportedAt;
            using var stream = new MemoryStream();
            pdf.Save(stream, closeStream: false);
            return stream.ToArray();
        }

        // ---------------------------------------------------------------- pages

        /// <summary>From page 2 the record and the organization; on every page the sensitive notice (when it applies) and the footer.</summary>
        private void Headers()
        {
            if (Facts.ContainsSensitive)
            {
                HeaderRow(_section.Headers.FirstPage, first: true);
            }

            HeaderRow(_section.Headers.Primary, first: false);
            Footer(_section.Footers.FirstPage);
            Footer(_section.Footers.Primary);
        }

        private void HeaderRow(HeaderFooter header, bool first)
        {
            var center = Facts.ContainsSensitive ? ExportPage.Points(62) : 0;
            var side = (_width - center) / 2;
            var table = header.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.LeftPadding = table.RightPadding = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.AddColumn(side);
            if (center > 0)
            {
                table.AddColumn(center);
            }

            table.AddColumn(side);
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Bottom;
            if (!first)
            {
                Run(row.Cells[0].AddParagraph(), Printed.Clip(ExportWording.PageHeader(_document), 70).ToUpperInvariant(), _headSemi, 8, Steel);
                var right = row.Cells[center > 0 ? 2 : 1].AddParagraph();
                right.Format.Alignment = ParagraphAlignment.Right;
                Logo(right, 10);
                Run(right, Printed.Clip(_theme.OrganizationText, 40).ToUpperInvariant(), _headSemi, 8, Ink);
            }

            if (center > 0)
            {
                var notice = row.Cells[1].AddParagraph();
                notice.Format.Alignment = ParagraphAlignment.Center;
                notice.Format.Borders.Bottom.Width = 2.8;
                notice.Format.Borders.Bottom.Color = Amber;
                notice.Format.Borders.DistanceFromBottom = 2;
                Run(notice, ExportWording.SensitiveHeader.ToUpperInvariant(), _head, 7.5, Ink, bold: true);
            }
        }

        private void Footer(HeaderFooter footer)
        {
            var paragraph = footer.AddParagraph();
            paragraph.Format.TabStops.AddTabStop(_width, TabAlignment.Right);
            Run(paragraph, Printed.Clip(ExportWording.PageFooter(_document, _theme), 110), _body, 7.5, Steel);
            paragraph.AddTab();
            var page = paragraph.AddFormattedText();
            page.Font.Name = MonoMedium;
            page.Font.Size = 7.5;
            page.Font.Color = Ink;
            page.AddText("Page ");
            page.AddPageField();
            page.AddText(" of ");
            page.AddNumPagesField();
        }

        /// <summary>
        /// After layout: each section heading gets the sample's number plate (the accent behind white figures) and its rule
        /// across the plate's column, and the sections, components and knowledge entries become the file's bookmarks.
        /// MigraDoc can't shade part of a line, so the plates are drawn on the laid-out pages.
        /// </summary>
        private void Decorate(PdfDocumentRenderer renderer)
        {
            var pdf = renderer.PdfDocument;
            var font = new XFont(MonoMedium, 8.25);
            var accent = XColor.FromArgb((int)_accent.R, (int)_accent.G, (int)_accent.B);
            var ink = XColor.FromArgb((int)Ink.R, (int)Ink.G, (int)Ink.B);
            var parents = new PdfOutline?[4];
            var outlined = new HashSet<DocumentObject>(ReferenceEqualityComparer.Instance);
            var layout = renderer.DocumentRenderer ?? throw new InvalidOperationException("The document was not laid out.");
            for (var n = 1; n <= pdf.PageCount; n++)
            {
                var page = pdf.Pages[n - 1];
                using var graphics = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                foreach (var info in layout.GetRenderInfoFromPage(n) ?? [])
                {
                    var area = info.LayoutInfo.ContentArea;
                    if (_numbers.TryGetValue(info.DocumentObject, out var number))
                    {
                        var x = area.X.Point;
                        var y = area.Y.Point;
                        graphics.DrawRectangle(new XSolidBrush(ink), x, y, NumberIndent, 2.25);
                        var top = y + 2.25 + 9 + 2.5;
                        var box = new XRect(x, top, NumberBox, 14);
                        graphics.DrawRectangle(new XSolidBrush(accent), box);
                        graphics.DrawString(number, font, XBrushes.White, box, XStringFormats.Center);
                    }

                    if (_outlines.TryGetValue(info.DocumentObject, out var outline) && outlined.Add(info.DocumentObject))
                    {
                        var level = Math.Clamp(outline.Level, 1, 3);
                        var parent = level == 1 ? null : parents[level - 1] ?? parents[1];
                        var into = parent is null ? pdf.Outlines : parent.Outlines;
                        var added = into.Add(outline.Title, page, level == 1);
                        added.PageDestinationType = PdfPageDestinationType.Xyz;
                        added.Top = area.Y.Point;
                        parents[level] = added;
                        for (var deeper = level + 1; deeper < parents.Length; deeper++)
                        {
                            parents[deeper] = null;
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- the top of the file

        /// <summary>Page 1's running head: the organization (and logo) left, the kind of record and the export date right.</summary>
        private void RunningHead()
        {
            var paragraph = _section.AddParagraph();
            paragraph.Format.TabStops.AddTabStop(_width, TabAlignment.Right);
            paragraph.Format.Borders.Bottom.Width = Line;
            paragraph.Format.Borders.Bottom.Color = Hair;
            paragraph.Format.Borders.DistanceFromBottom = 6;
            Logo(paragraph, 21);

            Run(paragraph, Printed.Clip(_theme.OrganizationText, 60).ToUpperInvariant(), _headSemi, 9, Ink);
            paragraph.AddTab();
            Run(paragraph, ExportWording.RunningHead(_document).ToUpperInvariant(), _headSemi, 8.25, Steel);
        }

        /// <summary>The theme's logo, at most <paramref name="height"/> points high and 120 wide, when PDFsharp opens it.</summary>
        private void Logo(Paragraph paragraph, double height)
        {
            if (_theme.SafeLogo is not { } logo || ImageSize.Read(logo.Content, logo.ContentType) is not { } size || !Opens(logo.Content, size))
            {
                return;
            }

            var scale = Math.Min(height / size.Height, 120.0 / size.Width);
            var image = paragraph.AddImage(Base64(logo.Content));
            image.Width = size.Width * scale;
            image.Height = size.Height * scale;
            image.LockAspectRatio = true;
            paragraph.AddText(" ");
        }

        /// <summary>The title block: the sample's data plate, a table with the class in the accent.</summary>
        private void Plate()
        {
            Gap(SectionGap);
            var cells = new List<(string Label, Action<Cell> Value)>();
            // A pinned value too long for a cell of the plate (which keeps to one page) follows the plate instead.
            var below = Title.Pinned.Where(p => !Printed.FitsInRow(p.Value) || ExportValues.PlainText(p.Value.OfType<ParagraphBlock>().SelectMany(b => b.Inlines)).Length > 300).ToList();
            foreach (var pinned in Title.Pinned.Except(below))
            {
                cells.Add((pinned.Label, cell => CellBlocks(cell, pinned.Value, (_width - 99) / 3 - 30, 10.5, semibold: true)));
            }

            if (Title.TypeLabel is { } type)
            {
                cells.Add(("Type", cell => Fact(cell, type, null)));
            }

            if (Title.OwnerName is { } owner)
            {
                cells.Add(("Owner", cell => Fact(cell, owner, Title.OwnerEmail)));
            }

            cells.Add(("Template", cell => Fact(cell, $"{Title.TemplateName} (v{Title.TemplateVersion})", null)));
            cells.Add(("Last reviewed", cell => Fact(cell, Title.LastReviewedAt is { } at ? ExportText.Day(at) : ExportWording.LastReviewed(Title, Facts.Day), Title.LastReviewedAt is null ? null : ExportWording.LastReviewed(Title, Facts.Day))));
            var note = ExportWording.NextReviewNote(Title);
            cells.Add(("Next review due", cell => Fact(cell, ExportText.Day(Title.NextReviewDue), note.Length > 0 ? note : null)));
            var factRows = (cells.Count + 2) / 3;

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.LeftPadding = table.RightPadding = 0;
            var fact = (_width - 99) / 3;
            table.AddColumn(99);
            table.AddColumn(fact);
            table.AddColumn(fact);
            table.AddColumn(fact);

            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.Cells[0].MergeRight = 3;
            Pad(strip, 3, 3);
            var stripText = strip.Cells[0].AddParagraph();
            stripText.Format.LeftIndent = 12;
            stripText.Format.RightIndent = 12;
            stripText.Format.TabStops.AddTabStop((_width - 24) / 2, TabAlignment.Center);
            stripText.Format.TabStops.AddTabStop(_width - 24, TabAlignment.Right);
            Run(stripText, $"VITALS · {Title.KindText}".ToUpperInvariant(), _headSemi, 7.9, Steel);
            stripText.AddTab();
            Run(stripText, $"{Title.TemplateName} template v{Title.TemplateVersion}".ToUpperInvariant(), _headSemi, 7.9, Steel);
            stripText.AddTab();
            Run(stripText, $"Exported {ExportText.Moment(Facts.ExportedAt)}".ToUpperInvariant(), _headSemi, 7.9, Steel);
            strip.Cells[0].Borders.Bottom.Width = Line;
            strip.Cells[0].Borders.Bottom.Color = Hair;

            var titleRow = table.AddRow();
            var classCell = titleRow.Cells[0];
            classCell.MergeDown = factRows;
            classCell.Shading.Color = _accent;
            classCell.VerticalAlignment = VerticalAlignment.Center;
            classCell.Borders.Right.Width = Line2;
            classCell.Borders.Right.Color = Edge;
            var k = classCell.AddParagraph();
            k.Format.LeftIndent = 9;
            Run(k, "CLASS", _head, 7.9, OnAccentDim, bold: true);
            var letter = classCell.AddParagraph();
            letter.Format.Alignment = ParagraphAlignment.Center;
            letter.Format.LineSpacingRule = LineSpacingRule.Exactly;
            letter.Format.LineSpacing = 64;
            letter.Format.SpaceBefore = 6;
            Run(letter, Title.ClassCode ?? "–", _head, 66, White, bold: true);
            var cycle = classCell.AddParagraph();
            cycle.Format.Alignment = ParagraphAlignment.Center;
            cycle.Format.SpaceBefore = 3;
            Run(cycle, ExportWording.ReviewCycle(Title).ToUpperInvariant(), _head, 7.9, OnAccentDim, bold: true);

            var main = titleRow.Cells[1];
            main.MergeRight = 2;
            Pad(titleRow, 12, 12);
            main.Borders.Bottom.Width = Line;
            main.Borders.Bottom.Color = Hair;
            if (!Title.IsSystem)
            {
                var parent = main.AddParagraph();
                Indent(parent, 15);
                parent.Format.SpaceAfter = 6;
                Run(parent, "COMPONENT OF ", _head, 7.9, _accent, bold: true);
                Run(parent, (Title.ParentName is null ? Title.SystemName ?? string.Empty : $"{Title.ParentName} in {Title.SystemName}").ToUpperInvariant(), _head, 9.75, Ink, bold: true);
            }

            var name = main.AddParagraph();
            Indent(name, 15);
            name.Format.LineSpacingRule = LineSpacingRule.Exactly;
            name.Format.LineSpacing = 34;
            Run(name, Title.Name, _head, 34.5, Ink, bold: true);
            if (Title.IsArchived)
            {
                var archived = main.AddParagraph();
                Indent(archived, 15);
                archived.Format.SpaceBefore = 6;
                Run(archived, "ARCHIVED", _head, 9, Ink, bold: true);
            }

            if (Title.Aliases.Count > 0)
            {
                var aka = main.AddParagraph();
                Indent(aka, 15);
                aka.Format.SpaceBefore = 6;
                Run(aka, "Also known as  ", _body, 9.75, Steel);
                Run(aka, string.Join("  ·  ", Title.Aliases), _body, 9.75, Ink);
            }

            if (!string.IsNullOrWhiteSpace(Title.ShortDescription))
            {
                var description = main.AddParagraph();
                Indent(description, 15);
                description.Format.SpaceBefore = 6;
                Run(description, Printed.Clean(Title.ShortDescription), _body, 11.25, Ink);
            }

            for (var r = 0; r < factRows; r++)
            {
                var row = table.AddRow();
                Pad(row, 9, 9);
                for (var c = 0; c < 3; c++)
                {
                    var cell = row.Cells[c + 1];
                    if (c < 2)
                    {
                        cell.Borders.Right.Width = Line;
                        cell.Borders.Right.Color = Hair;
                    }

                    if (r < factRows - 1)
                    {
                        cell.Borders.Bottom.Width = Line;
                        cell.Borders.Bottom.Color = Hair;
                    }

                    if ((r * 3) + c < cells.Count)
                    {
                        var (label, value) = cells[(r * 3) + c];
                        var labelText = Label(cell.AddParagraph(), label);
                        Indent(labelText, 15);
                        labelText.Format.SpaceAfter = 3;
                        value(cell);
                        foreach (var paragraph in cell.Elements.OfType<Paragraph>())
                        {
                            Indent(paragraph, 15);
                        }
                    }
                }
            }

            var foot = table.AddRow();
            foot.Shading.Color = Panel;
            foot.Cells[0].MergeRight = 3;
            foot.Cells[0].Borders.Top.Width = Line2;
            foot.Cells[0].Borders.Top.Color = Edge;
            Pad(foot, 6, 6);
            var included = foot.Cells[0].AddParagraph();
            Indent(included, 12);
            Run(included, "IN THIS FILE", _headSemi, 9, Steel);
            foreach (var (text, on) in ExportWording.InThisFile(_document))
            {
                Run(included, "     ", _body, 9.75, Steel);
                Run(included, text, _body, 9.75, on ? Ink : Steel);
            }

            Outline(table, Edge, Line2);
            Together(table);
            if (below.Count > 0)
            {
                Gap(SectionGap);
                KeyValues(below, 2);
            }
        }

        /// <summary>A fact in the plate: its value in the body font's semibold, and small print under it.</summary>
        private void Fact(Cell cell, string value, string? small)
        {
            Run(cell.AddParagraph(), Printed.Breakable(Printed.Clean(value)), _bodySemi, 10.5, Ink);
            if (small is not null)
            {
                Run(cell.AddParagraph(), Printed.Breakable(Printed.Clean(small)), _body, 9.75, Steel);
            }
        }

        /// <summary>The sensitive notice at the top: the sample's amber key beside its text.</summary>
        private void Notice()
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 9;
            table.LeftPadding = table.RightPadding = 12;
            table.AddColumn(72);
            table.AddColumn(_width - 72);
            var row = table.AddRow();
            row.Cells[0].Shading.Color = Amber;
            row.Cells[0].VerticalAlignment = VerticalAlignment.Center;
            row.Cells[0].Borders.Right.Width = Line2;
            row.Cells[0].Borders.Right.Color = Edge;
            var key = row.Cells[0].AddParagraph();
            key.Format.Alignment = ParagraphAlignment.Center;
            Run(key, "SENSITIVE", _head, 7.9, Ink, bold: true);
            Run(row.Cells[1].AddParagraph(), ExportWording.SensitiveTitle, _body, 11.25, Ink, bold: true);
            var text = row.Cells[1].AddParagraph();
            text.Format.SpaceBefore = 3;
            Run(text, ExportWording.SensitiveText(_theme), _body, 9.75, Steel);
            Outline(table, Edge, Line2);
            Together(table);
        }

        /// <summary>The contents: the numbered sections in three columns, each with its page, and what was left out.</summary>
        private void Contents()
        {
            var entries = new List<Action<Paragraph>>();
            var number = 0;
            foreach (var section in _document.Numbered)
            {
                var n = ++number;
                entries.Add(paragraph =>
                {
                    Run(paragraph, n.ToString("00", CultureInfo.InvariantCulture), MonoMedium, 8.25, Steel);
                    paragraph.AddTab();
                    var link = paragraph.AddHyperlink(Bookmark(n)).AddFormattedText();
                    link.Font.Size = 9.75;
                    link.Font.Color = Ink;
                    Fill(link, Printed.Clean(section.Title));
                    paragraph.AddTab();
                    var page = paragraph.AddFormattedText();
                    page.Font.Name = Mono;
                    page.Font.Size = 8.25;
                    page.Font.Color = Steel;
                    page.AddPageRefField(Bookmark(n));
                });
            }

            if (_document.SensitiveLeftOut)
            {
                entries.Add(paragraph =>
                {
                    Run(paragraph, "—", _body, 8.25, Steel);
                    paragraph.AddTab();
                    Run(paragraph, "Certificates and secrets ", _body, 9.75, Steel);
                    Run(paragraph, "left out", _body, 9, Steel);
                });
            }

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 9;
            table.LeftPadding = 0;
            table.RightPadding = 12;
            const double labelWidth = 66;
            var column = (_width - labelWidth) / 3;
            table.AddColumn(labelWidth);
            table.AddColumn(column);
            table.AddColumn(column);
            table.AddColumn(column);
            var row = table.AddRow();
            Label(row.Cells[0].AddParagraph(), "Contents");
            var perColumn = Math.Max(1, (entries.Count + 2) / 3);
            for (var i = 0; i < entries.Count; i++)
            {
                var paragraph = row.Cells[1 + (i / perColumn)].AddParagraph();
                paragraph.Format.LeftIndent = 18;
                paragraph.Format.FirstLineIndent = -18;
                paragraph.Format.SpaceAfter = 2;
                paragraph.Format.TabStops.AddTabStop(18);
                paragraph.Format.TabStops.AddTabStop(column - 12, TabAlignment.Right);
                entries[i](paragraph);
            }

            foreach (var cell in row.Cells.Cast<Cell>())
            {
                cell.Borders.Top.Width = Line;
                cell.Borders.Top.Color = Hair;
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }
        }

        // ---------------------------------------------------------------- sections

        private void Section(ExportSection section, int number)
        {
            if (section.IsLeftOut)
            {
                Gap(SectionGap);
                var plate = _section.AddTable();
                plate.Borders.Visible = false;
                plate.Rows.LeftIndent = 0;
                plate.TopPadding = plate.BottomPadding = 9;
                plate.LeftPadding = plate.RightPadding = 12;
                plate.AddColumn(_width);
                var text = plate.AddRow().Cells[0].AddParagraph();
                Run(text, ExportWording.LeftOutTitle, _body, 9.75, Steel, bold: true);
                Run(text, " " + ExportWording.LeftOutText(_document), _body, 9.75, Steel);
                Outline(plate, HairStrong, Line, BorderStyle.DashLargeGap);
                Together(plate);
                return;
            }

            var heading = _section.AddParagraph();
            heading.Format.SpaceBefore = SectionGap + 3;
            heading.Format.SpaceAfter = BlockGap;
            heading.Format.KeepWithNext = true;
            heading.Format.KeepTogether = true;
            heading.Format.Borders.Top.Width = 2.25;
            heading.Format.Borders.Top.Color = Ink;
            heading.Format.Borders.DistanceFromTop = 9;
            heading.Format.LeftIndent = NumberIndent;
            heading.Format.TabStops.AddTabStop(_width - NumberIndent, TabAlignment.Right);
            heading.AddBookmark(Bookmark(number));
            Run(heading, Printed.Clean(section.Title).ToUpperInvariant(), _head, 16.5, Ink, bold: true);
            if (section.RecordOnly)
            {
                heading.AddTab();
                Run(heading, "ADDED TO THIS RECORD", _headSemi, 8.25, Steel);
            }
            else if (section.EndNote is { Length: > 0 } note)
            {
                heading.AddTab();
                Run(heading, note, _body, 9.75, Steel);
            }

            _numbers[heading] = number.ToString("00", CultureInfo.InvariantCulture);
            _outlines[heading] = ($"{number:00} {section.Title}", 1);
            Blocks(section.Blocks, 2, first: true);
        }

        /// <summary>
        /// Blocks in order, the sample's spacing between them: prose that follows prose is closer. Anything with a heading
        /// of its own is a bookmark at <paramref name="level"/>.
        /// </summary>
        private void Blocks(IReadOnlyList<ExportBlock> blocks, int level, bool first)
        {
            ExportBlock? previous = null;
            foreach (var block in blocks)
            {
                if (!first || previous is not null)
                {
                    Gap(previous is not null && IsProse(previous) && IsProse(block) ? ProseGap : block is ComponentBlock ? 0 : BlockGap);
                }

                switch (block)
                {
                    case KeyValueBlock kv:
                        KeyValues(kv.Rows, level);
                        break;
                    case TableBlock table:
                        DataTable(table);
                        break;
                    case CardBlock card:
                        Card(card, level);
                        break;
                    case ImageBlock image:
                        Figure(image);
                        break;
                    case FileListBlock files:
                        Files(files);
                        break;
                    case ComponentBlock component:
                        Component(component, level, previous is ComponentBlock);
                        break;
                    case KnowledgeEntryBlock entry:
                        Entry(entry, level);
                        break;
                    default:
                        Prose(_section.Elements, block, _width, 10.5, 0);
                        break;
                }

                previous = block;
            }
        }

        private static bool IsProse(ExportBlock block) => block is ParagraphBlock or HeadingBlock or ListBlock or CodeBlock or QuoteBlock or ValueSlotBlock;

        /// <summary>A block that reads as text in a column: paragraphs, rich-text headings, lists, code, quotes and value slots.</summary>
        private void Prose(DocumentElements target, ExportBlock block, double width, double size, int depth)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    Inlines(Indented(target.AddParagraph(), depth), paragraph.Inlines, size);
                    break;
                case HeadingBlock heading:
                    var h = Indented(target.AddParagraph(), depth);
                    h.Format.KeepWithNext = true;
                    h.Format.SpaceBefore = 3;
                    Run(h, Printed.Clean(heading.Text), heading.Level == 1 ? _body : _bodySemi, heading.Level == 1 ? size + 0.75 : size, heading.Level == 1 ? Ink : Steel, bold: heading.Level == 1);
                    break;
                case ListBlock list:
                    List(target, list, width, size, depth);
                    break;
                case CodeBlock code:
                    var pre = Indented(target.AddParagraph(), depth);
                    pre.Format.Shading.Color = CodeBackground;
                    pre.Format.Borders.Width = Line;
                    pre.Format.Borders.Color = Hair;
                    pre.Format.Borders.Distance = 6;
                    pre.Format.LeftIndent = (depth * 15) + 6;
                    pre.Format.RightIndent = 6;
                    pre.Format.SpaceBefore = 3;
                    pre.Format.SpaceAfter = 3;
                    var lines = code.Text.ReplaceLineEndings("\n").Split('\n');
                    for (var i = 0; i < lines.Length; i++)
                    {
                        if (i > 0)
                        {
                            pre.AddLineBreak();
                        }

                        var line = Printed.Clean(lines[i]);
                        var indent = line.Length - line.TrimStart(' ').Length;
                        Run(pre, new string('\u00A0', indent) + line.TrimStart(' '), Mono, size - 1.5, Ink);
                    }

                    break;
                case QuoteBlock quote:
                    foreach (var inner in quote.Blocks)
                    {
                        var before = target.Count;
                        Prose(target, inner, width, size, depth);
                        for (var i = before; i < target.Count; i++)
                        {
                            if (target[i] is Paragraph p)
                            {
                                p.Format.Borders.Left.Width = 2.25;
                                p.Format.Borders.Left.Color = HairStrong;
                                p.Format.Borders.DistanceFromLeft = 9;
                                p.Format.LeftIndent = (depth * 15) + 11.25;
                                p.Format.Font.Color = Steel;
                            }
                        }
                    }

                    break;
                case ValueSlotBlock slot:
                    Slot(target, slot, width, depth);
                    break;
                case ImageBlock image:
                    InlineImage(target, image, width - (depth * 15));
                    break;
                default:
                    foreach (var line in Flat(block))
                    {
                        Inlines(Indented(target.AddParagraph(), depth), line, size);
                    }

                    break;
            }
        }

        private static Paragraph Indented(Paragraph paragraph, int depth)
        {
            paragraph.Format.LeftIndent = depth * 15;
            return paragraph;
        }

        /// <summary>A list as the sample's: bullets or numbers hanging in the margin, a list in an item one step in.</summary>
        private void List(DocumentElements target, ListBlock list, double width, double size, int depth)
        {
            var n = 0;
            foreach (var item in list.Items)
            {
                n++;
                var marker = list.Ordered ? $"{n.ToString(CultureInfo.InvariantCulture)}." : "•";
                var first = true;
                foreach (var block in item)
                {
                    if (first && block is ParagraphBlock paragraph)
                    {
                        var p = target.AddParagraph();
                        p.Format.LeftIndent = (depth + 1) * 15;
                        p.Format.FirstLineIndent = -15;
                        p.Format.TabStops.AddTabStop((depth + 1) * 15);
                        p.Format.SpaceAfter = 3;
                        Run(p, marker, _body, size, Ink);
                        p.AddTab();
                        Inlines(p, paragraph.Inlines, size);
                    }
                    else if (block is ListBlock inner)
                    {
                        List(target, inner, width, size, depth + 1);
                    }
                    else
                    {
                        if (first)
                        {
                            var p = target.AddParagraph();
                            p.Format.LeftIndent = (depth + 1) * 15;
                            p.Format.FirstLineIndent = -15;
                            Run(p, marker, _body, size, Ink);
                        }

                        Prose(target, block, width, size, depth + 1);
                    }

                    first = false;
                }
            }
        }

        /// <summary>A secret's value slot: the sample's dashed box around "Value stored in VITALS", never the value.</summary>
        private void Slot(DocumentElements target, ValueSlotBlock slot, double width, int depth)
        {
            var paragraph = target.AddParagraph();
            var font = slot.Stored ? _bodySemi : _body;
            var text = _measure.MeasureString(slot.Text, new XFont(font, 9.75)).Width;
            paragraph.Format.LeftIndent = (depth * 15) + 6;
            paragraph.Format.RightIndent = Math.Max(0, width - (depth * 15) - text - 12);
            paragraph.Format.Borders.Width = Line;
            paragraph.Format.Borders.Color = Steel;
            paragraph.Format.Borders.Style = BorderStyle.DashSmallGap;
            paragraph.Format.Borders.Distance = 3;
            paragraph.Format.SpaceBefore = 3;
            paragraph.Format.SpaceAfter = 3;
            Run(paragraph, slot.Text, font, 9.75, slot.Stored ? Ink : Steel);
        }

        /// <summary>
        /// Fields as label and value: the sample's two-column table, label 30 %. A row never splits across pages and
        /// MigraDoc can't put a table in a table, so a field whose value is long, holds a picture, or holds rows of its own
        /// (<see cref="Printed.FitsInRow"/>) ends the table: its label, then its blocks, flowing over pages.
        /// </summary>
        private void KeyValues(IReadOnlyList<KeyValueRow> rows, int level)
        {
            Table? table = null;
            var first = true;
            foreach (var row in rows)
            {
                if (Printed.FitsInRow(row.Value))
                {
                    if (table is null)
                    {
                        if (!first)
                        {
                            Gap(BlockGap);
                        }

                        table = KeyValueTable(_section.Elements, _width);
                    }

                    KeyValueRow(table, row, _width);
                }
                else
                {
                    if (!first)
                    {
                        Gap(BlockGap);
                    }

                    table = null;
                    Flowing(row, level);
                }

                first = false;
            }
        }

        /// <summary>A field too long for a row: its label, kept with its blocks, which flow over pages, then its note.</summary>
        private void Flowing(KeyValueRow row, int level)
        {
            var label = Label(_section.AddParagraph(), row.Label);
            label.Format.KeepWithNext = true;
            label.Format.SpaceAfter = 6;
            Blocks(row.Value, level, first: true);
            if (row.Note is { Length: > 0 } note)
            {
                Run(_section.AddParagraph(), note, _body, 9.75, Steel);
            }
        }

        private Table KeyValueTable(DocumentElements target, double width)
        {
            var table = target.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 0;
            table.AddColumn(width * 0.3).RightPadding = 12;
            table.AddColumn(width * 0.7);
            return table;
        }

        private void KeyValueRow(Table table, KeyValueRow row, double width)
        {
            var line = table.AddRow();
            if (table.Rows.Count == 1)
            {
                foreach (var cell in line.Cells.Cast<Cell>())
                {
                    cell.Borders.Top.Width = Line;
                    cell.Borders.Top.Color = Hair;
                }
            }

            foreach (var cell in line.Cells.Cast<Cell>())
            {
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }

            Label(line.Cells[0].AddParagraph(), row.Label);
            CellBlocks(line.Cells[1], row.Value, (width * 0.7) - table.Columns[1].LeftPadding.Point, 10.5);
            Note(line.Cells[1], row.Note);
        }

        private void Note(Cell cell, string? note)
        {
            if (note is { Length: > 0 } && cell.Elements.Count > 0 && cell.Elements[^1] is Paragraph last)
            {
                Run(last, $" · {note}", _body, 9.75, Steel);
            }
        }

        /// <summary>A cell's blocks: prose as it is, anything with rows of its own as lines of text (a cell holds no table).</summary>
        private void CellBlocks(Cell cell, IReadOnlyList<ExportBlock> blocks, double width, double size, bool semibold = false)
        {
            var first = true;
            foreach (var block in blocks)
            {
                var before = cell.Elements.Count;
                if (IsProse(block) || block is ImageBlock)
                {
                    Prose(cell.Elements, block, width, size, 0);
                }
                else
                {
                    foreach (var line in Flat(block))
                    {
                        Inlines(cell.AddParagraph(), line, size);
                    }
                }

                if (!first && before < cell.Elements.Count && cell.Elements[before] is Paragraph spaced)
                {
                    spaced.Format.SpaceBefore = Math.Max(spaced.Format.SpaceBefore.Point, ProseGap);
                }

                first = false;
            }

            if (semibold)
            {
                foreach (var paragraph in cell.Elements.OfType<Paragraph>())
                {
                    paragraph.Format.Font.Name = _bodySemi;
                }
            }
        }

        /// <summary>Blocks that hold rows, as lines of text: "Label: value", a table's cells joined with " · ".</summary>
        private static IEnumerable<IReadOnlyList<ExportInline>> Flat(ExportBlock block)
        {
            switch (block)
            {
                case KeyValueBlock kv:
                    foreach (var row in kv.Rows)
                    {
                        var lines = row.Value.SelectMany(Flat).ToList();
                        yield return [new TextRun($"{row.Label}: ", TextStyle.Bold), .. lines.FirstOrDefault() ?? []];
                        foreach (var line in lines.Skip(1))
                        {
                            yield return line;
                        }
                    }

                    break;
                case TableBlock table:
                    foreach (var row in table.Rows)
                    {
                        if (row is ExportGroupRow group)
                        {
                            yield return [new TextRun(group.Label + (group.Note is null ? string.Empty : $" · {group.Note}"), TextStyle.Bold)];
                        }
                        else if (row is ExportDataRow data)
                        {
                            var joined = new List<ExportInline>();
                            for (var i = 0; i < data.Cells.Count; i++)
                            {
                                if (data.Cells[i].Count == 0)
                                {
                                    continue;
                                }

                                if (joined.Count > 0)
                                {
                                    joined.Add(new TextRun(" · ", TextStyle.Muted));
                                }

                                joined.AddRange(data.Cells[i].Select(inline => inline is LineBreak ? new TextRun(", ") : inline));
                            }

                            yield return joined;
                        }
                    }

                    break;
                case ParagraphBlock paragraph:
                    yield return paragraph.Inlines;
                    break;
                case HeadingBlock heading:
                    yield return [new TextRun(heading.Text, TextStyle.Bold)];
                    break;
                case ListBlock list:
                    foreach (var line in list.Items.SelectMany(item => item.SelectMany(Flat)))
                    {
                        yield return [new TextRun("• "), .. line];
                    }

                    break;
                case CodeBlock code:
                    foreach (var line in code.Text.ReplaceLineEndings("\n").Split('\n'))
                    {
                        yield return [new TextRun(line, TextStyle.Code)];
                    }

                    break;
                case QuoteBlock quote:
                    foreach (var line in quote.Blocks.SelectMany(Flat))
                    {
                        yield return line;
                    }

                    break;
                case ValueSlotBlock slot:
                    yield return [new TextRun(slot.Text, TextStyle.Bold)];
                    break;
                case CardBlock card:
                    yield return [new TextRun($"{(card.Kind == CardKind.Certificate ? "Certificate" : "Secret")}: {card.Title}", TextStyle.Bold)];
                    foreach (var line in Flat(new KeyValueBlock(card.Rows)))
                    {
                        yield return line;
                    }

                    break;
                case ImageBlock image:
                    yield return [new TextRun($"See attachment {image.Attachment.FileName}", TextStyle.Muted)];
                    break;
                case FileListBlock files:
                    foreach (var file in files.Files)
                    {
                        yield return [new TextRun(file.FileName, TextStyle.Mono), new TextRun($" · {ExportWording.FileFacts(file)}", TextStyle.Muted)];
                    }

                    break;
            }
        }

        /// <summary>
        /// A data table: header row repeated on each page, group rows across every column, a row never split. Columns are
        /// sized as a browser would: each wants its longest line, and when they don't fit, the room is shared out above
        /// each column's longest word.
        /// </summary>
        private void DataTable(TableBlock block)
        {
            if (!Printed.CellsFit(block))
            {
                // A row never splits, and a cell longer than a page would be cut off: the table is written as lines.
                foreach (var line in Flat(block))
                {
                    Inlines(_section.AddParagraph(), line, 9.75);
                }

                return;
            }

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 6;
            var widths = TableWidths.For(block, _width, _theme);
            for (var i = 0; i < block.Columns.Count; i++)
            {
                var column = table.AddColumn(widths[i]);
                if (i == block.Columns.Count - 1)
                {
                    column.RightPadding = 0;
                }
            }

            if (block.Columns.Any(c => c.Header.Length > 0))
            {
                var header = table.AddRow();
                header.HeadingFormat = true;
                header.TopPadding = header.BottomPadding = 3;
                for (var i = 0; i < block.Columns.Count; i++)
                {
                    Label(header.Cells[i].AddParagraph(), block.Columns[i].Header);
                    header.Cells[i].Borders.Bottom.Width = Line2;
                    header.Cells[i].Borders.Bottom.Color = Ink;
                }
            }

            foreach (var row in block.Rows)
            {
                var line = table.AddRow();
                if (row is ExportGroupRow group)
                {
                    line.Cells[0].MergeRight = block.Columns.Count - 1;
                    line.TopPadding = 9;
                    line.BottomPadding = 3;
                    line.KeepWith = 1;
                    var text = line.Cells[0].AddParagraph();
                    Run(text, group.Label.ToUpperInvariant(), _head, 9.75, Ink, bold: true);
                    if (group.Note is { } note)
                    {
                        Run(text, "  " + note, _body, 9, Steel);
                    }

                    line.Cells[0].Borders.Bottom.Width = Line;
                    line.Cells[0].Borders.Bottom.Color = HairStrong;
                }
                else if (row is ExportDataRow data)
                {
                    for (var i = 0; i < block.Columns.Count; i++)
                    {
                        line.Cells[i].Borders.Bottom.Width = Line;
                        line.Cells[i].Borders.Bottom.Color = Hair;
                        if (i < data.Cells.Count && data.Cells[i].Count > 0)
                        {
                            Inlines(line.Cells[i].AddParagraph(), data.Cells[i], 9.75, inTable: true);
                        }
                    }
                }
            }

            if (table.Rows.Count > 0 && table.Rows[^1] is { } last && block.Rows.Count > 0 && block.Rows[^1] is ExportGroupRow)
            {
                last.KeepWith = 0;
            }
        }

        private double Measure(string text, string font, double size) =>
            text.Length == 0 ? 0 : _measure.MeasureString(text, new XFont(font, size)).Width;

        /// <summary>A certificate or secret: a card with its kind, its name, its expiry tag and its rows, kept on one page.</summary>
        private void Card(CardBlock card, int level)
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 9;
            table.RightPadding = 9;
            var tag = card.Tag is null ? 0 : 84;
            var label = _width * 0.3;
            table.AddColumn(label);
            table.AddColumn(_width - label - tag);
            if (tag > 0)
            {
                table.AddColumn(tag);
            }

            var columns = table.Columns.Count;
            var head = table.AddRow();
            head.Shading.Color = Panel;
            head.VerticalAlignment = VerticalAlignment.Center;
            var kind = head.Cells[0].AddParagraph();
            Run(kind, card.Kind == CardKind.Certificate ? "CERTIFICATE" : "SECRET", _headSemi, 9, Steel);
            Run(head.Cells[1].AddParagraph(), Printed.Clean(card.Title), MonoMedium, 9, Ink);
            if (card.Tag is { } expiry)
            {
                var cell = head.Cells[2];
                cell.Shading.Color = expiry.Severity == ExpirySeverity.Warning ? Amber : Red;
                var text = cell.AddParagraph();
                text.Format.Alignment = ParagraphAlignment.Center;
                var color = expiry.Severity == ExpirySeverity.Warning ? Ink : White;
                Run(text, expiry.Label.ToUpperInvariant() + "  ", _head, 8.25, color, bold: true);
                Run(text, expiry.DaysText, MonoMedium, 8.25, color);
            }

            foreach (var c in head.Cells.Cast<Cell>())
            {
                c.Borders.Bottom.Width = Line;
                c.Borders.Bottom.Color = Hair;
            }

            // The rows up to the first too long for a row; that one and the rest follow the card, in order.
            var rows = card.Rows.TakeWhile(r => Printed.FitsInRow(r.Value)).ToList();
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var line = table.AddRow();
                line.Cells[1].MergeRight = columns - 2;
                if (i < rows.Count - 1)
                {
                    line.Cells[0].Borders.Bottom.Width = Line;
                    line.Cells[0].Borders.Bottom.Color = Hair;
                    line.Cells[1].Borders.Bottom.Width = Line;
                    line.Cells[1].Borders.Bottom.Color = Hair;
                }

                Label(line.Cells[0].AddParagraph(), row.Label);
                CellBlocks(line.Cells[1], row.Value, _width - label - 18, 10.5);
                Note(line.Cells[1], row.Note);
            }

            Outline(table, HairStrong, Line);
            Together(table);
            _outlines[table] = ($"{(card.Kind == CardKind.Certificate ? "Certificate" : "Secret")}: {card.Title}", level);
            if (rows.Count < card.Rows.Count)
            {
                Gap(BlockGap);
                KeyValues(card.Rows.Skip(rows.Count).ToList(), level + 1);
            }
        }

        /// <summary>An image in place: scaled to the width (and to fit a page), with its caption in the Attachments section.</summary>
        private void Figure(ImageBlock image)
        {
            if (Picture(image) is not { } picture)
            {
                SeeAttachment(_section.Elements, image);
                return;
            }

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.LeftPadding = table.RightPadding = 0;
            table.AddColumn(_width);
            var row = table.AddRow();
            row.Shading.Color = Panel;
            var holder = row.Cells[0].AddParagraph();
            holder.Format.Alignment = ParagraphAlignment.Center;
            Place(holder, picture, _width - 2);
            if (image.Captioned)
            {
                var caption = table.AddRow();
                caption.Shading.Color = White;
                caption.TopPadding = caption.BottomPadding = 6;
                caption.Cells[0].Borders.Top.Width = Line;
                caption.Cells[0].Borders.Top.Color = Hair;
                var text = caption.Cells[0].AddParagraph();
                Indent(text, 9);
                var file = image.Attachment;
                Run(text, ExportImages.Extension(file.FileName).ToUpperInvariant(), _head, 7.9, _accent, bold: true);
                Run(text, "   ", _body, 9.75, Steel);
                Run(text, Printed.Clean(file.FileName), Mono, 9, Ink);
                Run(text, "   " + ExportWording.FileFacts(file), _body, 9.75, Steel);
            }

            Outline(table, Hair, Line);
            Together(table);
        }

        /// <summary>An image inside text or a cell: scaled to the column, never captioned.</summary>
        private void InlineImage(DocumentElements target, ImageBlock image, double width)
        {
            if (Picture(image) is not { } picture)
            {
                SeeAttachment(target, image);
                return;
            }

            Place(target.AddParagraph(), picture, width);
        }

        private void Place(Paragraph paragraph, (byte[] Content, ImageSize Size) picture, double width)
        {
            var natural = picture.Size.Width * 0.75;
            var scale = width / natural;
            var maxHeight = ExportPage.TextHeightPt(_theme.Paper) * 0.8;
            if (picture.Size.Height * 0.75 * scale > maxHeight)
            {
                scale = maxHeight / (picture.Size.Height * 0.75);
            }

            var placed = paragraph.AddImage(Base64(picture.Content));
            placed.Width = natural * scale;
            placed.Height = picture.Size.Height * 0.75 * scale;
            placed.LockAspectRatio = true;
        }

        /// <summary>
        /// The picture when PDF can show it: a PNG or JPEG within <see cref="ImageSize"/>'s limits that PDFsharp opens,
        /// while the export's pictures stay within <see cref="MaxDecodedBytes"/> together (each is decoded when the page
        /// is drawn). Anything else (no content, GIF, WebP, too large, damaged, past the budget) is "See attachment …".
        /// </summary>
        private (byte[] Content, ImageSize Size)? Picture(ImageBlock image)
        {
            var file = image.Attachment;
            if (file.Content is not { } content || !ExportImages.ShowsInPlace(ExportFormat.Pdf, file.ContentType) || ImageSize.Read(content, file.ContentType) is not { } size
                || _decoded + size.DecodedBytes > MaxDecodedBytes || !Opens(content, size))
            {
                return null;
            }

            _decoded += size.DecodedBytes;
            return (content, size);
        }

        /// <summary>Whether PDFsharp opens the picture as the size its header says (a damaged file is never placed).</summary>
        private static bool Opens(byte[] content, ImageSize size)
        {
            try
            {
                using var stream = new MemoryStream(content, writable: false);
                using var image = XImage.FromStream(stream);
                return image.PixelWidth == size.Width && image.PixelHeight == size.Height;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return false;
            }
        }

        private void SeeAttachment(DocumentElements target, ImageBlock image)
        {
            var paragraph = target.AddParagraph();
            Run(paragraph, "See attachment ", _body, 9.75, Steel);
            Run(paragraph, Printed.Clean(image.Attachment.FileName), Mono, 9, Steel);
        }

        /// <summary>Attachments listed by name: a type plate, the name and its facts, and where the file is.</summary>
        private void Files(FileListBlock list)
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 9;
            table.AddColumn(33);
            table.AddColumn(_width - 33 - 120);
            table.AddColumn(120).RightPadding = 0;
            foreach (var file in list.Files)
            {
                var row = table.AddRow();
                row.VerticalAlignment = VerticalAlignment.Center;
                foreach (var cell in row.Cells.Cast<Cell>())
                {
                    cell.Borders.Bottom.Width = Line;
                    cell.Borders.Bottom.Color = Hair;
                    if (table.Rows.Count == 1)
                    {
                        cell.Borders.Top.Width = Line;
                        cell.Borders.Top.Color = Hair;
                    }
                }

                var type = row.Cells[0].AddParagraph();
                type.Format.Alignment = ParagraphAlignment.Center;
                type.Format.Borders.Width = Line;
                type.Format.Borders.Color = Edge;
                type.Format.Borders.Distance = 3;
                type.Format.LeftIndent = 2;
                type.Format.RightIndent = 2;
                Run(type, ExportImages.Extension(file.FileName).ToUpperInvariant(), _head, 7.9, Ink, bold: true);
                Run(row.Cells[1].AddParagraph(), Printed.Clean(file.FileName), Mono, 9, Ink);
                Run(row.Cells[1].AddParagraph(), ExportWording.FileFacts(file), _body, 9, Steel);
                var where = row.Cells[2].AddParagraph();
                where.Format.Alignment = ParagraphAlignment.Right;
                Run(where, ExportWording.NotCarried(file), _body, 9, Steel);
            }
        }

        /// <summary>A component: its kicker, its name with its kinds, its description, then its own parts.</summary>
        private void Component(ComponentBlock component, int level, bool afterAnother)
        {
            var kicker = _section.AddParagraph();
            kicker.Format.KeepWithNext = true;
            if (afterAnother)
            {
                kicker.Format.SpaceBefore = 15;
                kicker.Format.Borders.Top.Width = Line;
                kicker.Format.Borders.Top.Color = HairStrong;
                kicker.Format.Borders.Top.Style = BorderStyle.DashLargeGap;
                kicker.Format.Borders.DistanceFromTop = 15;
            }
            else
            {
                kicker.Format.SpaceBefore = 6;
            }

            Run(kicker, component.Kicker.ToUpperInvariant(), _headSemi, 7.9, Steel);
            var name = _section.AddParagraph();
            name.Format.KeepWithNext = true;
            name.Format.SpaceBefore = 3;
            Run(name, Printed.Clean(component.Name), _head, 24, Ink, bold: true);
            if (component.Kinds.Count > 0)
            {
                Run(name, "   " + string.Join("  ·  ", component.Kinds).ToUpperInvariant(), _headSemi, 9, Steel);
            }

            if (component.IsArchived)
            {
                Run(name, "   ARCHIVED", _head, 9, Ink, bold: true);
            }

            _outlines[name] = (component.Name, level);
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                var description = _section.AddParagraph();
                description.Format.KeepWithNext = true;
                description.Format.SpaceBefore = 3;
                Run(description, Printed.Clean(component.ShortDescription), _body, 10.5, Steel);
            }

            foreach (var part in component.Parts)
            {
                var heading = _section.AddParagraph();
                heading.Format.KeepWithNext = true;
                heading.Format.KeepTogether = true;
                heading.Format.SpaceBefore = BlockGap;
                heading.Format.SpaceAfter = ProseGap;
                heading.Format.Borders.Bottom.Width = Line;
                heading.Format.Borders.Bottom.Color = Hair;
                heading.Format.Borders.DistanceFromBottom = 3;
                Run(heading, Printed.Clean(part.Title).ToUpperInvariant(), _head, 9.75, Steel, bold: true);
                Blocks(part.Blocks, level + 1, first: true);
            }
        }

        /// <summary>A knowledge entry: the KB plate beside its title, filing, tags and parts, kept on one page.</summary>
        private void Entry(KnowledgeEntryBlock entry, int level)
        {
            var digits = entry.Number.StartsWith("KB-", StringComparison.Ordinal) ? entry.Number[3..] : entry.Number;
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = 0;
            table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 0;
            const double plate = 48;
            const double gap = 12;
            const double label = 66;
            table.AddColumn(plate);
            table.AddColumn(gap);
            table.AddColumn(label).RightPadding = 9;
            table.AddColumn(_width - plate - gap - label);

            var top = table.AddRow();
            top.Cells[0].Shading.Color = _accent;
            Box(top.Cells[0], Edge, Line2, bottom: false);
            top.Cells[0].VerticalAlignment = VerticalAlignment.Center;
            var kb = top.Cells[0].AddParagraph();
            kb.Format.Alignment = ParagraphAlignment.Center;
            Run(kb, "KB", _head, 7.9, White, bold: true);
            top.Cells[2].MergeRight = 1;
            Run(top.Cells[2].AddParagraph(), Printed.Clean(entry.Title), _bodySemi, 11.25, Ink);

            var meta = table.AddRow();
            Box(meta.Cells[0], Edge, Line2, top: false);
            meta.Cells[0].VerticalAlignment = VerticalAlignment.Center;
            meta.TopPadding = 3;
            var number = meta.Cells[0].AddParagraph();
            number.Format.Alignment = ParagraphAlignment.Center;
            Run(number, digits, MonoMedium, 10.5, Ink);
            meta.Cells[2].MergeRight = 1;
            var facts = meta.Cells[2].AddParagraph();
            if (entry.RecordName is { } on)
            {
                Run(facts, Printed.Clean(on), _bodySemi, 9, Ink);
                Run(facts, "   ", _body, 9.75, Steel);
            }

            Run(facts, ExportWording.EntryDate(entry), _body, 9.75, Steel);
            if (entry.Tags.Count > 0)
            {
                Run(facts, "   " + string.Join(" · ", entry.Tags), Mono, 8.25, Steel);
            }

            // The parts up to the first too long for a row; that one and the rest follow the entry, in order.
            var parts = entry.Body.TakeWhile(p => Printed.FitsInRow(p.Value)).ToList();
            foreach (var part in parts)
            {
                var row = table.AddRow();
                row.TopPadding = 6;
                Label(row.Cells[2].AddParagraph(), part.Label);
                CellBlocks(row.Cells[3], part.Value, _width - plate - gap - label, 10.5);
            }

            foreach (var cell in table.Rows[^1].Cells.Cast<Cell>().Skip(2))
            {
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }

            table.Rows[^1].BottomPadding = 12;
            Together(table);
            _outlines[table] = ($"{entry.Number} {entry.Title}", level);
            if (parts.Count < entry.Body.Count)
            {
                Gap(BlockGap);
                KeyValues(entry.Body.Skip(parts.Count).ToList(), level + 1);
            }
        }

        /// <summary>The export record at the end: when, by whom, the format, what was included, and the record's last change.</summary>
        private void ExportRecord()
        {
            var cells = new List<(string Label, string Value)>
            {
                ("Exported", ExportText.Moment(Facts.ExportedAt)),
                ("By", Facts.ExportedBy),
            };
            if (!string.IsNullOrWhiteSpace(_theme.OrganizationName))
            {
                cells.Add(("Organization", _theme.OrganizationName.Trim()));
            }

            cells.Add(("Format", ExportWording.PrintedFormat(Facts.Options.Format, _theme)));
            cells.Add(("Included", ExportWording.Included(_document)));
            cells.Add(("Record last changed", ExportWording.LastChanged(_document)));

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = table.RightPadding = 12;
            var third = _width / 3;
            table.AddColumn(third);
            table.AddColumn(third);
            table.AddColumn(third);
            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.TopPadding = strip.BottomPadding = 3;
            strip.Cells[1].MergeRight = 1;
            foreach (var cell in strip.Cells.Cast<Cell>())
            {
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }

            Run(strip.Cells[0].AddParagraph(), "EXPORT RECORD", _headSemi, 7.9, Steel);
            var schema = strip.Cells[1].AddParagraph();
            schema.Format.Alignment = ParagraphAlignment.Right;
            Run(schema, "VITALS.EXPORT/V1", _headSemi, 7.9, Steel);
            for (var r = 0; r < (cells.Count + 2) / 3; r++)
            {
                var row = table.AddRow();
                for (var c = 0; c < 3; c++)
                {
                    var cell = row.Cells[c];
                    if (c < 2)
                    {
                        cell.Borders.Right.Width = Line;
                        cell.Borders.Right.Color = Hair;
                    }

                    cell.Borders.Bottom.Width = Line;
                    cell.Borders.Bottom.Color = Hair;
                    if ((r * 3) + c < cells.Count)
                    {
                        var (label, value) = cells[(r * 3) + c];
                        Label(cell.AddParagraph(), label).Format.SpaceAfter = 3;
                        Run(cell.AddParagraph(), Printed.Clean(value), _bodySemi, 9.75, Ink);
                    }
                }
            }

            var note = table.AddRow();
            note.Shading.Color = Panel;
            note.Cells[0].MergeRight = 2;
            Run(note.Cells[0].AddParagraph(), ExportWording.CopyNote(_document), _body, 9.75, Steel);
            Outline(table, Edge, Line2);
            Together(table);
        }

        // ---------------------------------------------------------------- text

        /// <summary>Runs as MigraDoc text: each style its font, links to checked addresses only (and in the text's colour, as printed).</summary>
        private void Inlines(Paragraph paragraph, IReadOnlyList<ExportInline> inlines, double size, bool inTable = false)
        {
            for (var i = 0; i < inlines.Count; i++)
            {
                switch (inlines[i])
                {
                    case TextRun run:
                        // In a table, data in the monospaced font keeps to one line, as the column was sized for it.
                        var keep = inTable && (run.Style & TextStyle.Mono) != 0 && !run.Text.Contains(' ', StringComparison.Ordinal) && run.Text.Length <= 40;
                        Fill(Styled(paragraph.AddFormattedText(), run.Style, size, i == 0 && inlines.Count == 1), keep ? Printed.Clean(run.Text) : Printed.Breakable(Printed.Clean(run.Text)));
                        break;
                    case LinkRun link when ExportValues.SafeHref(link.Href) is { } href:
                        var hyperlink = paragraph.AddHyperlink(href, HyperlinkType.Web);
                        Fill(Styled(hyperlink.AddFormattedText(), link.Style, size, alone: false), Printed.Breakable(Printed.Clean(link.Text)));
                        break;
                    case LinkRun unsafeLink:
                        Fill(Styled(paragraph.AddFormattedText(), unsafeLink.Style, size, alone: false), Printed.Breakable(Printed.Clean(unsafeLink.Text)));
                        break;
                    case LineBreak:
                        paragraph.AddLineBreak();
                        break;
                }
            }
        }

        private FormattedText Styled(FormattedText text, TextStyle style, double size, bool alone)
        {
            text.Font.Size = size;
            if ((style & (TextStyle.Mono | TextStyle.Code)) != 0)
            {
                text.Font.Name = Mono;
                text.Font.Size = size - 1.5;
            }

            if ((style & TextStyle.Bold) != 0)
            {
                text.Font.Bold = true;
            }

            if ((style & TextStyle.Italic) != 0)
            {
                text.Font.Italic = true;
            }

            if ((style & TextStyle.Muted) != 0)
            {
                text.Font.Color = Steel;
                if (!alone)
                {
                    text.Font.Size = Math.Min(text.Font.Size.Point, 9.75);
                }
            }

            return text;
        }

        /// <summary>
        /// Text into a run, each character in a face that can draw it: the run's own face, else Martian Mono (which also has
        /// Cyrillic, arrows and check marks), else "?" (PDFsharp would draw a box the width of nothing, over the next
        /// letter). Break points (zero-width spaces) are kept: PDFsharp breaks lines there and draws nothing.
        /// </summary>
        private void Fill(FormattedText run, string text)
        {
            var face = PdfFonts.FaceOf(string.IsNullOrEmpty(run.Font.Name) ? _body : run.Font.Name, run.Font.Bold);
            var mono = PdfFonts.FaceOf(Mono, run.Font.Bold);
            var plain = new System.Text.StringBuilder();
            var fallback = new System.Text.StringBuilder();
            void Flush()
            {
                if (plain.Length > 0)
                {
                    run.AddText(plain.ToString());
                    plain.Clear();
                }

                if (fallback.Length > 0)
                {
                    run.AddFormattedText(fallback.ToString()).Font.Name = Mono;
                    fallback.Clear();
                }
            }

            for (var i = 0; i < text.Length; i++)
            {
                var point = char.ConvertToUtf32(text, i);
                var character = char.ConvertFromUtf32(point);
                i += character.Length - 1;
                if (point is 0x200B or ' ' || PdfFonts.Covers(face, point))
                {
                    if (fallback.Length > 0)
                    {
                        Flush();
                    }

                    plain.Append(character);
                }
                else
                {
                    if (plain.Length > 0)
                    {
                        Flush();
                    }

                    if (PdfFonts.Covers(mono, point))
                    {
                        fallback.Append(character);
                    }
                    else
                    {
                        plain.Append('?');
                    }
                }
            }

            Flush();
        }

        /// <summary>A label: the heading font's semibold, small capitals in the steel colour.</summary>
        private Paragraph Label(Paragraph paragraph, string text)
        {
            Run(paragraph, Printed.Clean(text).ToUpperInvariant(), _headSemi, 9, Steel);
            return paragraph;
        }

        private FormattedText Run(Paragraph paragraph, string text, string font, double size, MColor color, bool bold = false)
        {
            var run = paragraph.AddFormattedText();
            run.Font.Name = font;
            run.Font.Size = size;
            run.Font.Color = color;
            run.Font.Bold = bold;
            Fill(run, Printed.Clean(text));
            return run;
        }

        /// <summary>An empty line of the given height: the space between blocks, kept with what follows.</summary>
        private void Gap(double points)
        {
            if (points <= 0)
            {
                return;
            }

            var gap = _section.AddParagraph();
            gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
            gap.Format.LineSpacing = points;
            gap.Format.Font.Size = 1;
            gap.Format.KeepWithNext = true;
        }

        private static void Indent(Paragraph paragraph, double points)
        {
            paragraph.Format.LeftIndent = points;
            paragraph.Format.RightIndent = points;
        }

        private static void Pad(Row row, double top, double bottom)
        {
            row.TopPadding = top;
            row.BottomPadding = bottom;
        }

        /// <summary>A border around a table's outside edge (MigraDoc's table borders are every cell's).</summary>
        private static void Outline(Table table, MColor color, double width, BorderStyle style = BorderStyle.Single)
        {
            static void Set(Border border, MColor color, double width, BorderStyle style)
            {
                border.Width = width;
                border.Color = color;
                border.Style = style;
            }

            var columns = table.Columns.Count;
            for (var r = 0; r < table.Rows.Count; r++)
            {
                var row = table.Rows[r];
                Set(row.Cells[0].Borders.Left, color, width, style);
                for (var c = 0; c < columns; c++)
                {
                    var cell = row.Cells[c];
                    if (r == 0)
                    {
                        Set(cell.Borders.Top, color, width, style);
                    }

                    if (r + cell.MergeDown == table.Rows.Count - 1)
                    {
                        Set(cell.Borders.Bottom, color, width, style);
                    }

                    if (c + cell.MergeRight == columns - 1)
                    {
                        Set(cell.Borders.Right, color, width, style);
                    }
                }
            }
        }

        /// <summary>Keeps a table on one page when it fits: its first row is kept with every row after it.</summary>
        private static void Together(Table table)
        {
            if (table.Rows.Count > 1)
            {
                table.Rows[0].KeepWith = table.Rows.Count - 1;
            }
        }

        /// <summary>Lines on a cell's sides, each set on its own (a table's default borders are off).</summary>
        private static void Box(Cell cell, MColor color, double width, bool top = true, bool bottom = true)
        {
            foreach (var border in new[] { cell.Borders.Left, cell.Borders.Right }.Concat(top ? [cell.Borders.Top] : []).Concat(bottom ? [cell.Borders.Bottom] : []))
            {
                border.Width = width;
                border.Color = color;
            }
        }

        private static string Bookmark(int number) => $"vitals-s{number}";

        private static string Base64(byte[] content) => "base64:" + Convert.ToBase64String(content);

        private static MColor Hex(string hex) => MColor.FromRgb(
            byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }
}
~~~~

In `src/Vitals.Export/ExportRenderer.cs`, replace:

~~~~csharp
using Vitals.Export.Markdown;
~~~~

with:

~~~~csharp
using Vitals.Export.Markdown;
using Vitals.Export.Pdf;
~~~~

and replace:

~~~~csharp
            ExportFormat.Json => JsonExporter.Render(bundle),
~~~~

with:

~~~~csharp
            ExportFormat.Json => JsonExporter.Render(bundle),
            ExportFormat.Pdf => PdfRenderer.Render(bundle.Document, theme),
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
Passed!  - Failed:     0, Passed:   122, Skipped:     0, Total:   122
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/ExportWording.cs src/Vitals.Export/Html/HtmlStyles.cs src/Vitals.Export/ExportRenderer.cs src/Vitals.Export/Printed.cs src/Vitals.Export/TableWidths.cs src/Vitals.Export/Pdf/PdfRenderer.cs
git add tests/Vitals.Export.Tests/Vitals.Export.Tests.csproj tests/Vitals.Export.Tests/Support/PdfText.cs tests/Vitals.Export.Tests/PdfRendererTests.cs tests/Vitals.Export.Tests/ExportRendererTests.cs
git commit -m "feat(export): the PDF export, in the approved sample's printed look

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---
### Task 4: The Word export

Decisions 19, 20, 21 and 24. The export document as a .docx in the sample's Word mapping, checked by opening it with
the Open XML SDK (and its schema validator).

**Files:**
- Modify: `src/Vitals.Export/ExportRenderer.cs`, `tests/Vitals.Export.Tests/ExportRendererTests.cs`
- Create: `src/Vitals.Export/Word/DocxStyles.cs`, `src/Vitals.Export/Word/DocxRenderer.cs`
- Test: `tests/Vitals.Export.Tests/DocxRendererTests.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Export.Tests/DocxRendererTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Tests.Support;
using Vitals.Export.Word;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace Vitals.Export.Tests;

/// <summary>
/// The Word export (sub-project 3 spec 3b, 6), checked by opening the .docx with the Open XML SDK: valid WordprocessingML,
/// heading styles, tables, lists, pictures, document properties, the header and footer, the fonts and the notice.
/// </summary>
public sealed class DocxRendererTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private static ExportDocument Document(IReadOnlyList<ExportSection> sections, string name = "Test system") => new(
        new ExportTitle { IsSystem = true, Name = name, ClassCode = "A", ReviewCycleDays = 90, TemplateName = "Vended System", TemplateVersion = 1, NextReviewDue = new DateOnly(2027, 1, 1) },
        new ExportFacts(At, "Marcus Lee", new ExportOptions(ExportFormat.Word), At, "Dana Whitfield"),
        sections);

    private async Task<RenderedExport> RenderAsync(string record, bool sensitive, ExportTheme? theme = null) =>
        DocxRenderer.Render((await samples.BuildAsync(record, new ExportOptions(ExportFormat.Word, IncludeSensitive: sensitive))).Document, theme ?? ExportTheme.Default);

    private static WordprocessingDocument Open(RenderedExport file) => WordprocessingDocument.Open(new MemoryStream(file.Content), isEditable: false);

    private static IEnumerable<Paragraph> Styled(WordprocessingDocument word, string style) =>
        word.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Where(p => p.ParagraphProperties?.ParagraphStyleId?.Val?.Value == style);

    /// <summary>Every part of the package as text, to look for something anywhere in the file.</summary>
    private static string Everything(RenderedExport file)
    {
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        return string.Concat(zip.Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()));
    }

    [Theory]
    [InlineData(SampleData.HarborHr, true)]
    [InlineData(SampleData.HarborHr, false)]
    [InlineData(SampleData.SqlClus01, false)]
    [InlineData(SampleData.PayrollExportFeed, true)]
    public async Task Every_export_is_valid_wordprocessingml(string record, bool sensitive)
    {
        var file = await RenderAsync(record, sensitive);
        using var word = Open(file);

        var errors = new OpenXmlValidator(FileFormatVersions.Office2019).Validate(word).Select(e => $"{e.Path?.XPath}: {e.Description}").ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors.Take(10)));
        Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", file.ContentType);
        Assert.EndsWith(".docx", file.FileName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_record_is_the_title_and_sections_components_entries_and_cards_are_real_headings()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: true));

        Assert.Equal("Harbor HR", Assert.Single(Styled(word, "Title")).InnerText);
        Assert.Equal(
            ["01  Overview", "02  Environments", "03  Support contacts", "04  Vendor", "05  License and contract", "06  Certificates and secrets", "07  Operations", "08  Components", "09  Common problems and solutions", "10  Links", "11  Attachments"],
            Styled(word, "Heading1").Select(p => p.InnerText.Trim()));
        var heading2 = Styled(word, "Heading2").Select(p => p.InnerText).ToList();
        Assert.Contains("Certificate  harbor.riverton.example   Expires in 12 d ", heading2);
        Assert.Contains(heading2, h => h.StartsWith("Nightly roster sync", StringComparison.Ordinal));
        Assert.Contains(" KB-0031   Payroll export fails with SFTP timeout", heading2);
        Assert.Equal(["Overview", "Job", "Overview", "Environments", "Interface", "Certificates and secrets", "Links", "Overview", "Integration"], Styled(word, "Heading3").Select(p => p.InnerText));
        var styles = word.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Elements<Style>().ToDictionary(s => s.StyleId!.Value!);
        Assert.Equal([0, 1, 2], new[] { "Heading1", "Heading2", "Heading3" }.Select(id => styles[id].StyleParagraphProperties!.OutlineLevel!.Val!.Value));
        Assert.Equal(["VITALS Fields", "VITALS Plate", "VITALS Table"], styles.Values.Where(s => s.Type?.Value == StyleValues.Table && s.StyleId!.Value!.StartsWith("Vitals", StringComparison.Ordinal)).Select(s => s.StyleName!.Val!.Value!).Order());
    }

    [Fact]
    public async Task The_contents_are_a_field_word_fills_in_and_word_is_asked_to_update_it()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false));

        var body = word.MainDocumentPart!.Document!.Body!;
        Assert.Equal(" TOC \\o \"1-2\" \\h \\z \\u ", Assert.Single(body.Descendants<FieldCode>()).Text);
        Assert.Equal("01 Overview", Styled(word, "TOC1").First().GetFirstChild<Hyperlink>()!.InnerText);
        Assert.True(word.MainDocumentPart.DocumentSettingsPart!.Settings!.GetFirstChild<UpdateFieldsOnOpen>()!.Val!.Value);
        Assert.Contains(body.Descendants<BookmarkStart>(), b => b.Name == "vitals_s1");
        Assert.Contains("— Certificates and secrets left out", body.InnerText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fields_and_data_are_word_tables_and_a_data_tables_header_row_repeats()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false));

        var tables = word.MainDocumentPart!.Document!.Body!.Descendants<Table>().ToList();
        string? Style(Table t) => t.GetFirstChild<TableProperties>()?.TableStyle?.Val?.Value;
        var environments = tables.First(t => Style(t) == "VitalsTable");
        var header = environments.Elements<TableRow>().First();
        Assert.NotNull(header.TableRowProperties!.GetFirstChild<TableHeader>());
        Assert.Equal(["Host", "IP", "Role", "URL"], header.Elements<TableCell>().Select(c => c.InnerText));
        Assert.Equal("Production  3 servers", environments.Elements<TableRow>().ElementAt(1).InnerText);
        Assert.All(environments.Elements<TableRow>(), row => Assert.NotNull(row.TableRowProperties!.GetFirstChild<CantSplit>()));
        var vendor = tables.First(t => Style(t) == "VitalsFields" && t.InnerText.Contains("Vendor name", StringComparison.Ordinal));
        Assert.Equal(["Vendor name", "Northwind Cloud Systems"], vendor.Elements<TableRow>().First().Elements<TableCell>().Select(c => c.InnerText));
        Assert.Equal("VitalsPlate", Style(tables[0]));
    }

    [Fact]
    public async Task Lists_use_word_numbering_and_each_list_starts_at_one()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false));

        var items = Styled(word, "ListParagraph").Where(p => p.InnerText.Contains("cutover", StringComparison.Ordinal) || p.InnerText.StartsWith("Confirm the new plan year", StringComparison.Ordinal)).ToList();
        var numbering = items.Select(p => p.ParagraphProperties!.NumberingProperties!).ToList();
        Assert.Equal(2, numbering.Count);
        Assert.Single(numbering.Select(n => n.NumberingId!.Val!.Value).Distinct());
        var num = word.MainDocumentPart!.NumberingDefinitionsPart!.Numbering!.Elements<NumberingInstance>().Single(n => n.NumberID!.Value == numbering[0].NumberingId!.Val!.Value);
        Assert.Equal(1, num.AbstractNumId!.Val!.Value);
        Assert.Equal(1, num.GetFirstChild<LevelOverride>()!.StartOverrideNumberingValue!.Val!.Value);
    }

    [Fact]
    public async Task The_architecture_diagram_is_an_inline_picture_with_its_alt_text_scaled_to_the_text_width()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false));

        var image = Assert.Single(word.MainDocumentPart!.ImageParts);
        Assert.Equal("image/png", image.ContentType);
        var inline = Assert.Single(word.MainDocumentPart.Document!.Body!.Descendants<DW.Inline>());
        Assert.Equal("harbor-architecture.png", inline.DocProperties!.Description!.Value);
        Assert.Equal((long)Math.Round(ExportPage.TextWidthPt(PaperSize.Letter) * 20) * 635, inline.Extent!.Cx!.Value);
        Assert.Equal(inline.Extent.Cx.Value * 300 / 720, inline.Extent.Cy!.Value);
    }

    [Fact]
    public async Task An_image_word_cannot_show_reads_see_attachment()
    {
        var webp = new ExportAttachment(Guid.CreateVersion7(), "flow.webp", "image/webp", 12, new string('a', 64), At, "Dana Whitfield") { Content = [.. "RIFF"u8, 4, 0, 0, 0, .. "WEBP"u8] };
        var huge = new ExportAttachment(Guid.CreateVersion7(), "huge.png", "image/png", 29, new string('a', 64), At, "Dana Whitfield") { Content = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 0x4E, 0x20, 0, 0, 0x4E, 0x20, 8, 2, 0, 0, 0] };
        using var word = Open(DocxRenderer.Render(Document([new ExportSection("sec-a", "A", [new ImageBlock(webp, "Flow"), new ImageBlock(huge, "Huge")])]), ExportTheme.Default));

        Assert.Empty(word.MainDocumentPart!.ImageParts);
        Assert.Contains("See attachment flow.webp", word.MainDocumentPart.Document!.Body!.InnerText, StringComparison.Ordinal);
        Assert.Contains("See attachment huge.png", word.MainDocumentPart.Document.Body.InnerText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_value_may_run_over_pages_while_short_rows_and_cards_keep_whole()
    {
        var steps = Enumerable.Range(1, 40).Select(n => (ExportBlock)new ParagraphBlock([new TextRun($"Step {n}: check the replication queue, then fail over the listener.")])).ToList();
        var picture = new ExportAttachment(Guid.CreateVersion7(), "diagram.png", "image/png", 33, new string('a', 64), At, "Dana Whitfield")
        {
            Content = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 20, 0, 0, 0, 10, 8, 2, 0, 0, 0, 0, 0, 0, 0],
        };
        var short1 = new KeyValueRow("Owner", [new ParagraphBlock([new TextRun("Dana Whitfield")])]);
        var document = Document(
        [
            new ExportSection("sec-a", "Operations", [new KeyValueBlock([short1, new KeyValueRow("Runbook", steps)])]),
            new ExportSection("sec-b", "Pictures", [new ImageBlock(picture, "One"), new ImageBlock(picture, "Two")]),
            new ExportSection("sec-c", "Secrets", [new CardBlock(CardKind.Secret, "svc_runbook", [short1, new KeyValueRow("Rotation", steps)])]),
        ]);

        using var word = Open(DocxRenderer.Render(document, ExportTheme.Default));

        var body = word.MainDocumentPart!.Document!.Body!;
        var rows = body.Descendants<TableRow>().Where(r => r.InnerText.StartsWith("Owner", StringComparison.Ordinal) || r.InnerText.StartsWith("Runbook", StringComparison.Ordinal) || r.InnerText.StartsWith("Rotation", StringComparison.Ordinal)).ToList();
        Assert.Equal([true, false, true, false], rows.Select(r => r.TableRowProperties?.GetFirstChild<CantSplit>() is not null));
        Assert.DoesNotContain(rows[2].Descendants<KeepNext>(), _ => true);
        Assert.Single(word.MainDocumentPart.ImageParts);
        Assert.Equal(["One", "Two"], body.Descendants<DW.DocProperties>().Select(d => d.Description!.Value));
    }

    [Fact]
    public async Task The_document_properties_hold_the_title_author_and_organization()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false, ExportTheme.Default with { OrganizationName = "Riverton County IT", FooterLine = "Internal use" }));

        Assert.Equal(("Harbor HR", "Marcus Lee", "System record"), (word.PackageProperties.Title, word.PackageProperties.Creator, word.PackageProperties.Subject));
        Assert.Equal(At, word.PackageProperties.Created!.Value.ToUniversalTime());
        Assert.Equal("Riverton County IT", word.ExtendedFilePropertiesPart!.Properties!.Company!.Text);
        Assert.Equal("VITALS", word.ExtendedFilePropertiesPart.Properties.Application!.Text);
    }

    [Fact]
    public async Task The_header_starts_on_page_two_and_the_footer_has_the_export_and_page_x_of_y()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false, ExportTheme.Default with { OrganizationName = "Riverton County IT", FooterLine = "Internal use" }));

        var main = word.MainDocumentPart!;
        var section = main.Document!.Body!.GetFirstChild<SectionProperties>()!;
        Assert.NotNull(section.GetFirstChild<TitlePage>());
        var header = (HeaderPart)main.GetPartById(section.Elements<HeaderReference>().Single(h => h.Type!.Value == HeaderFooterValues.Default).Id!.Value!);
        var first = (HeaderPart)main.GetPartById(section.Elements<HeaderReference>().Single(h => h.Type!.Value == HeaderFooterValues.First).Id!.Value!);
        var footer = (FooterPart)main.GetPartById(section.Elements<FooterReference>().Single(f => f.Type!.Value == HeaderFooterValues.Default).Id!.Value!);
        Assert.Equal("Harbor HR · System recordRiverton County IT", header.Header!.InnerText);
        Assert.Equal(string.Empty, first.Header!.InnerText);
        Assert.Equal(["PAGE", "NUMPAGES"], footer.Footer!.Descendants<SimpleField>().Select(f => f.Instruction!.Value!.Trim()));
        Assert.StartsWith("Exported Oct 3, 2026 by Marcus Lee  ·  Internal use", footer.Footer.InnerText, StringComparison.Ordinal);
        Assert.Equal((12240u, 15840u), (section.GetFirstChild<PageSize>()!.Width!.Value, section.GetFirstChild<PageSize>()!.Height!.Value));
    }

    [Fact]
    public void A4_paper_comes_from_the_theme()
    {
        using var word = Open(DocxRenderer.Render(Document([]), ExportTheme.Default with { Paper = PaperSize.A4 }));

        var size = word.MainDocumentPart!.Document!.Body!.GetFirstChild<SectionProperties>()!.GetFirstChild<PageSize>()!;
        Assert.Equal((11906u, 16838u), (size.Width!.Value, size.Height!.Value));
    }

    [Fact]
    public async Task Word_names_the_themes_fonts_with_their_fallbacks()
    {
        using var word = Open(await RenderAsync(SampleData.HarborHr, sensitive: false));

        var fonts = word.MainDocumentPart!.FontTablePart!.Fonts!.Elements<Font>().ToDictionary(f => f.Name!.Value!, f => f.AltName!.Val!.Value);
        Assert.Equal(new Dictionary<string, string?> { ["Barlow Condensed"] = "Arial Narrow", ["Public Sans"] = "Arial", ["Martian Mono"] = "Consolas" }, fonts);
        var defaults = word.MainDocumentPart.StyleDefinitionsPart!.Styles!.DocDefaults!.RunPropertiesDefault!.RunPropertiesBaseStyle!.RunFonts!;
        Assert.Equal("Public Sans", defaults.Ascii!.Value);
    }

    [Fact]
    public async Task With_sensitive_fields_the_notice_is_at_the_top_and_no_secret_value_is_anywhere_in_the_file()
    {
        var file = await RenderAsync(SampleData.HarborHr, sensitive: true);
        using var word = Open(file);

        var tables = word.MainDocumentPart!.Document!.Body!.Elements<Table>().ToList();
        Assert.Contains("Contains sensitive fields: secrets and certificates (metadata only)", tables[1].InnerText, StringComparison.Ordinal);
        Assert.Contains("Value stored in VITALS", word.MainDocumentPart.Document.Body.InnerText, StringComparison.Ordinal);
        Assert.DoesNotContain(SampleData.SftpSecretValue, Everything(file), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_sensitive_fields_there_is_no_notice_and_the_file_says_what_was_left_out()
    {
        var file = await RenderAsync(SampleData.HarborHr, sensitive: false);
        using var word = Open(file);

        var text = word.MainDocumentPart!.Document!.Body!.InnerText;
        Assert.DoesNotContain("Contains sensitive fields", text, StringComparison.Ordinal);
        Assert.Contains("Certificates and secrets were left out of this export.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Value stored in VITALS", text, StringComparison.Ordinal);
        Assert.DoesNotContain(SampleData.SftpSecretValue, Everything(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_from_the_record_stays_text_links_are_web_or_mail_only_and_the_only_fields_are_the_files_own()
    {
        const string Hostile = "<w:p>INCLUDETEXT \"http://evil.example\"</w:p> \u0007 { PAGE } \uD800";
        var document = Document(
            [new ExportSection("sec-a", Hostile, [new ParagraphBlock([new TextRun(Hostile), new LinkRun("javascript:alert(1)", "bad link"), new LinkRun("https://example.org/a", "good link"), new LinkRun("mailto:dana@riverton.example", "mail")])])],
            name: Hostile[..^1]);

        var file = DocxRenderer.Render(document, ExportTheme.Default with { OrganizationName = Hostile, FooterLine = Hostile });
        using var word = Open(file);

        var main = word.MainDocumentPart!;
        Assert.Equal("<w:p>INCLUDETEXT \"http://evil.example\"</w:p>  { PAGE } ", Assert.Single(Styled(word, "Title")).InnerText);
        Assert.Equal(["https://example.org/a", "mailto:dana@riverton.example"], main.HyperlinkRelationships.Select(r => r.Uri.ToString()).Order());
        Assert.All(main.HyperlinkRelationships, r => Assert.True(r.IsExternal));
        Assert.Equal([" TOC \\o \"1-2\" \\h \\z \\u "], main.Document!.Body!.Descendants<FieldCode>().Select(f => f.Text));
        Assert.Empty(main.Document.Body.Descendants<SimpleField>());
        Assert.DoesNotContain("altChunk", Everything(file), StringComparison.Ordinal);
        Assert.Empty(new OpenXmlValidator(FileFormatVersions.Office2019).Validate(word));
    }
}
~~~~

In `tests/Vitals.Export.Tests/ExportRendererTests.cs`, replace:

~~~~csharp
    [InlineData(ExportFormat.Pdf, "Harbor-HR-2026-10-03.pdf", "application/pdf")]
~~~~

with:

~~~~csharp
    [InlineData(ExportFormat.Pdf, "Harbor-HR-2026-10-03.pdf", "application/pdf")]
    [InlineData(ExportFormat.Word, "Harbor-HR-2026-10-03.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'Word' does not exist in the namespace 'Vitals.Export' (are you missing an assembly reference?) 
~~~~

- [ ] **Step 3: The styles, numbering, settings and font table**

Create `src/Vitals.Export/Word/DocxStyles.cs`:

~~~~csharp
using System.Globalization;

namespace Vitals.Export.Word;

/// <summary>
/// The parts of a Word export that don't depend on the record (sub-project 3 spec 3b): its styles, list numbering,
/// settings and font table, written as WordprocessingML. The approved sample's mapping names the styles: Title, Heading 1
/// to 3 (so the navigation pane and a table of contents work), VITALS Fields, VITALS Table and VITALS Plate. Word names
/// the theme's fonts and falls back to Arial Narrow, Arial and Consolas (spec 3 §7a). Only the theme's checked values
/// (<see cref="ExportTheme.SafeAccent"/> and the fonts VITALS ships) are written into this markup.
/// </summary>
internal static class DocxStyles
{
    public const string Ink = "111B27";
    public const string Steel = "5A6675";
    public const string Hair = "C9CFD6";
    public const string HairStrong = "A9B2BC";
    public const string Edge = "3B4756";
    public const string Panel = "F7F8F9";
    public const string Amber = "F2A900";
    public const string AmberSoft = "FCF1D2";
    public const string Red = "C62D1F";
    public const string Link = "1D4E89";
    public const string CodeBackground = "EEF1F4";

    /// <summary>The fallback Word uses for each family VITALS ships when it isn't installed.</summary>
    public static string Fallback(string family) => family switch
    {
        ExportFonts.BarlowCondensed => "Arial Narrow",
        ExportFonts.MartianMono => "Consolas",
        _ => "Arial",
    };

    public static string Styles(ExportTheme theme, int width)
    {
        var head = theme.SafeHeadingFont;
        var body = theme.SafeBodyFont;
        const string mono = ExportFonts.MartianMono;
        var accent = theme.SafeAccent.TrimStart('#');
        return $$"""
            <w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
              <w:docDefaults>
                <w:rPrDefault><w:rPr><w:rFonts w:ascii="{{body}}" w:hAnsi="{{body}}" w:eastAsia="{{body}}" w:cs="{{body}}"/><w:color w:val="{{Ink}}"/><w:sz w:val="21"/><w:szCs w:val="21"/><w:lang w:val="en-US"/></w:rPr></w:rPrDefault>
                <w:pPrDefault><w:pPr><w:spacing w:after="120" w:line="288" w:lineRule="auto"/></w:pPr></w:pPrDefault>
              </w:docDefaults>
              <w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>
              <w:style w:type="character" w:default="1" w:styleId="DefaultParagraphFont"><w:name w:val="Default Paragraph Font"/><w:uiPriority w:val="1"/><w:semiHidden/><w:unhideWhenUsed/></w:style>
              <w:style w:type="table" w:default="1" w:styleId="TableNormal"><w:name w:val="Normal Table"/><w:uiPriority w:val="99"/><w:semiHidden/><w:unhideWhenUsed/><w:tblPr><w:tblInd w:w="0" w:type="dxa"/><w:tblCellMar><w:top w:w="0" w:type="dxa"/><w:left w:w="108" w:type="dxa"/><w:bottom w:w="0" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="numbering" w:default="1" w:styleId="NoList"><w:name w:val="No List"/><w:uiPriority w:val="99"/><w:semiHidden/><w:unhideWhenUsed/></w:style>
              <w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="10"/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:after="80" w:line="216" w:lineRule="auto"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:sz w:val="69"/><w:szCs w:val="69"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading1"><w:name w:val="heading 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:pBdr><w:top w:val="single" w:sz="18" w:space="9" w:color="{{Ink}}"/></w:pBdr><w:spacing w:before="360" w:after="240" w:line="240" w:lineRule="auto"/><w:outlineLvl w:val="0"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:caps/><w:spacing w:val="6"/><w:sz w:val="33"/><w:szCs w:val="33"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading2"><w:name w:val="heading 2"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:spacing w:before="240" w:after="80" w:line="240" w:lineRule="auto"/><w:outlineLvl w:val="1"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:sz w:val="27"/><w:szCs w:val="27"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading3"><w:name w:val="heading 3"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:pBdr><w:bottom w:val="single" w:sz="4" w:space="3" w:color="{{Hair}}"/></w:pBdr><w:spacing w:before="240" w:after="120" w:line="240" w:lineRule="auto"/><w:outlineLvl w:val="2"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:b/><w:bCs/><w:caps/><w:color w:val="{{Steel}}"/><w:spacing w:val="12"/><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading4"><w:name w:val="heading 4"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="160" w:after="60"/><w:outlineLvl w:val="3"/></w:pPr><w:rPr><w:b/><w:bCs/><w:sz w:val="23"/><w:szCs w:val="23"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Heading5"><w:name w:val="heading 5"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="9"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before="120" w:after="60"/><w:outlineLvl w:val="4"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="21"/><w:szCs w:val="21"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsLabel"><w:name w:val="VITALS Label"/><w:basedOn w:val="Normal"/><w:qFormat/><w:pPr><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:caps/><w:color w:val="{{Steel}}"/><w:spacing w:val="6"/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsSmall"><w:name w:val="VITALS Small"/><w:basedOn w:val="Normal"/><w:qFormat/><w:pPr><w:spacing w:after="60"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsCell"><w:name w:val="VITALS Cell"/><w:basedOn w:val="Normal"/><w:qFormat/><w:pPr><w:spacing w:after="40" w:line="264" w:lineRule="auto"/></w:pPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsCode"><w:name w:val="VITALS Code"/><w:basedOn w:val="Normal"/><w:pPr><w:pBdr><w:top w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/><w:left w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/><w:bottom w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/><w:right w:val="single" w:sz="4" w:space="4" w:color="{{Hair}}"/></w:pBdr><w:shd w:val="clear" w:color="auto" w:fill="{{CodeBackground}}"/><w:spacing w:before="60" w:after="120" w:line="240" w:lineRule="auto"/><w:ind w:left="96" w:right="96"/></w:pPr><w:rPr><w:rFonts w:ascii="{{mono}}" w:hAnsi="{{mono}}" w:cs="{{mono}}"/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:customStyle="1" w:styleId="VitalsQuote"><w:name w:val="VITALS Quote"/><w:basedOn w:val="Normal"/><w:pPr><w:pBdr><w:left w:val="single" w:sz="18" w:space="9" w:color="{{HairStrong}}"/></w:pBdr><w:ind w:left="240"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="ListParagraph"><w:name w:val="List Paragraph"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="34"/><w:qFormat/><w:pPr><w:spacing w:after="60"/><w:ind w:left="720"/><w:contextualSpacing/></w:pPr></w:style>
              <w:style w:type="paragraph" w:styleId="Header"><w:name w:val="header"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:pos="{{width}}"/></w:tabs><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:rFonts w:ascii="{{head}}" w:hAnsi="{{head}}" w:cs="{{head}}"/><w:caps/><w:color w:val="{{Steel}}"/><w:spacing w:val="14"/><w:sz w:val="16"/><w:szCs w:val="16"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="Footer"><w:name w:val="footer"/><w:basedOn w:val="Normal"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:pos="{{width}}"/></w:tabs><w:spacing w:after="0" w:line="240" w:lineRule="auto"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="15"/><w:szCs w:val="15"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="TOCHeading"><w:name w:val="TOC Heading"/><w:basedOn w:val="VitalsLabel"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:qFormat/><w:pPr><w:keepNext/><w:pBdr><w:top w:val="single" w:sz="4" w:space="6" w:color="{{Hair}}"/></w:pBdr><w:spacing w:before="240" w:after="60"/></w:pPr></w:style>
              <w:style w:type="paragraph" w:styleId="TOC1"><w:name w:val="toc 1"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="{{width}}"/></w:tabs><w:spacing w:after="40"/></w:pPr><w:rPr><w:sz w:val="20"/><w:szCs w:val="20"/></w:rPr></w:style>
              <w:style w:type="paragraph" w:styleId="TOC2"><w:name w:val="toc 2"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:uiPriority w:val="39"/><w:unhideWhenUsed/><w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="{{width}}"/></w:tabs><w:spacing w:after="20"/><w:ind w:left="400"/></w:pPr><w:rPr><w:color w:val="{{Steel}}"/><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr></w:style>
              <w:style w:type="character" w:styleId="Hyperlink"><w:name w:val="Hyperlink"/><w:basedOn w:val="DefaultParagraphFont"/><w:uiPriority w:val="99"/><w:unhideWhenUsed/><w:rPr><w:color w:val="{{Link}}"/><w:u w:val="single"/></w:rPr></w:style>
              <w:style w:type="character" w:customStyle="1" w:styleId="VitalsMono"><w:name w:val="VITALS Mono"/><w:basedOn w:val="DefaultParagraphFont"/><w:qFormat/><w:rPr><w:rFonts w:ascii="{{mono}}" w:hAnsi="{{mono}}" w:cs="{{mono}}"/><w:sz w:val="18"/><w:szCs w:val="18"/></w:rPr></w:style>
              <w:style w:type="character" w:customStyle="1" w:styleId="VitalsCodeChar"><w:name w:val="VITALS Code Char"/><w:basedOn w:val="VitalsMono"/><w:qFormat/><w:rPr><w:shd w:val="clear" w:color="auto" w:fill="{{CodeBackground}}"/></w:rPr></w:style>
              <w:style w:type="character" w:customStyle="1" w:styleId="VitalsNumber"><w:name w:val="VITALS Number"/><w:basedOn w:val="DefaultParagraphFont"/><w:rPr><w:rFonts w:ascii="{{mono}}" w:hAnsi="{{mono}}" w:cs="{{mono}}"/><w:b w:val="0"/><w:caps w:val="0"/><w:color w:val="FFFFFF"/><w:spacing w:val="0"/><w:sz w:val="17"/><w:szCs w:val="17"/><w:shd w:val="clear" w:color="auto" w:fill="{{accent}}"/></w:rPr></w:style>
              <w:style w:type="table" w:customStyle="1" w:styleId="VitalsFields"><w:name w:val="VITALS Fields"/><w:basedOn w:val="TableNormal"/><w:uiPriority w:val="59"/><w:pPr><w:spacing w:after="40" w:line="264" w:lineRule="auto"/></w:pPr><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:bottom w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/></w:tblBorders><w:tblCellMar><w:top w:w="100" w:type="dxa"/><w:left w:w="0" w:type="dxa"/><w:bottom w:w="60" w:type="dxa"/><w:right w:w="160" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="table" w:customStyle="1" w:styleId="VitalsTable"><w:name w:val="VITALS Table"/><w:basedOn w:val="TableNormal"/><w:uiPriority w:val="59"/><w:pPr><w:spacing w:after="20" w:line="252" w:lineRule="auto"/></w:pPr><w:rPr><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr><w:tblPr><w:tblBorders><w:bottom w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/></w:tblBorders><w:tblCellMar><w:top w:w="100" w:type="dxa"/><w:left w:w="0" w:type="dxa"/><w:bottom w:w="60" w:type="dxa"/><w:right w:w="120" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
              <w:style w:type="table" w:customStyle="1" w:styleId="VitalsPlate"><w:name w:val="VITALS Plate"/><w:basedOn w:val="TableNormal"/><w:uiPriority w:val="59"/><w:pPr><w:spacing w:after="0" w:line="252" w:lineRule="auto"/></w:pPr><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:left w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:bottom w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:right w:val="single" w:sz="12" w:space="0" w:color="{{Edge}}"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/><w:insideV w:val="single" w:sz="4" w:space="0" w:color="{{Hair}}"/></w:tblBorders><w:tblCellMar><w:top w:w="120" w:type="dxa"/><w:left w:w="200" w:type="dxa"/><w:bottom w:w="120" w:type="dxa"/><w:right w:w="200" w:type="dxa"/></w:tblCellMar></w:tblPr></w:style>
            </w:styles>
            """;
    }

    /// <summary>Bullets and numbers, nine levels each; each list of the document is a numbering of its own, so it starts at 1.</summary>
    public static string Numbering(IReadOnlyList<bool> ordered)
    {
        static string Levels(bool ordered) => string.Concat(Enumerable.Range(0, 9).Select(level =>
        {
            var indent = (level + 1) * 360;
            var text = ordered ? $"%{level + 1}." : level % 2 == 0 ? "•" : "◦";
            var format = ordered ? (level % 3) switch { 0 => "decimal", 1 => "lowerLetter", _ => "lowerRoman" } : "bullet";
            return string.Create(CultureInfo.InvariantCulture, $"""<w:lvl w:ilvl="{level}"><w:start w:val="1"/><w:numFmt w:val="{format}"/><w:lvlText w:val="{text}"/><w:lvlJc w:val="left"/><w:pPr><w:ind w:left="{indent}" w:hanging="360"/></w:pPr></w:lvl>""");
        }));

        var instances = string.Concat(ordered.Select((isOrdered, i) =>
            string.Create(CultureInfo.InvariantCulture, $"""<w:num w:numId="{i + 1}"><w:abstractNumId w:val="{(isOrdered ? 1 : 0)}"/><w:lvlOverride w:ilvl="0"><w:startOverride w:val="1"/></w:lvlOverride></w:num>""")));
        return $"""
            <w:numbering xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
              <w:abstractNum w:abstractNumId="0"><w:multiLevelType w:val="hybridMultilevel"/>{Levels(ordered: false)}</w:abstractNum>
              <w:abstractNum w:abstractNumId="1"><w:multiLevelType w:val="hybridMultilevel"/>{Levels(ordered: true)}</w:abstractNum>
              {instances}
            </w:numbering>
            """;
    }

    /// <summary>
    /// Word updates the table of contents' page numbers when the file is opened (the sample's mapping), so the file asks
    /// it to update its fields; it opens in Word's current mode, not compatibility mode.
    /// </summary>
    public const string Settings = """
        <w:settings xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
          <w:defaultTabStop w:val="720"/>
          <w:characterSpacingControl w:val="doNotCompress"/>
          <w:updateFields w:val="true"/>
          <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat>
        </w:settings>
        """;

    /// <summary>The fonts the file names, each with the fallback Word should use when it isn't installed.</summary>
    public static string Fonts(ExportTheme theme)
    {
        var families = new[] { theme.SafeHeadingFont, theme.SafeBodyFont, ExportFonts.MartianMono }.Distinct();
        var fonts = string.Concat(families.Select(family =>
        {
            var (kind, pitch) = family == ExportFonts.MartianMono ? ("modern", "fixed") : ("swiss", "variable");
            return $"""<w:font w:name="{family}"><w:altName w:val="{Fallback(family)}"/><w:charset w:val="00"/><w:family w:val="{kind}"/><w:pitch w:val="{pitch}"/></w:font>""";
        }));
        return $"""<w:fonts xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">{fonts}</w:fonts>""";
    }
}
~~~~

- [ ] **Step 4: The renderer**

Create `src/Vitals.Export/Word/DocxRenderer.cs`:

~~~~csharp
using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Vitals.Core.Export;
using A = DocumentFormat.OpenXml.Drawing;
using Ap = DocumentFormat.OpenXml.ExtendedProperties;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Vitals.Export.Word;

/// <summary>
/// The Word export (sub-project 3 spec 3b): the export document as a .docx made with the Open XML SDK, in the approved
/// sample's mapping (<c>docs/design-samples/sub-project-3/exported-system.html</c>, "Show Word and PDF mapping"). Real
/// heading styles (Title for the record, Heading 1 for a section, Heading 2 for a component, a knowledge entry or a
/// certificate or secret, Heading 3 for a component's part), so the navigation pane and the table of contents work; Word
/// tables for the plate, fields and data; numbered and bulleted lists; inline pictures; document properties holding the
/// title, the author and the organization. A page header from page 2, a footer on every page. Every piece of text is
/// written as text (the SDK escapes it); links are http, https or mailto only; pictures are PNG, JPEG or GIF of the
/// record's own, within <see cref="ImageSize"/>'s limits, or "See attachment …". The only fields are the contents, PAGE
/// and NUMPAGES, which the renderer writes itself.
/// </summary>
public static class DocxRenderer
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static RenderedExport Render(ExportDocument document, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(theme);
        return new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "docx"), ContentType, new Writer(document, theme).Write());
    }

    /// <summary>One export's document. Sizes are twips (twentieths of a point) and half-points, as WordprocessingML has them.</summary>
    private sealed class Writer
    {
        private const long EmuPerPixel = 9525;
        private const long EmuPerTwip = 635;

        private readonly ExportDocument _document;
        private readonly ExportTheme _theme;
        private readonly int _width;
        private readonly string _accent;
        private readonly string _head;
        private readonly string _mono = ExportFonts.MartianMono;
        private MainDocumentPart _main = null!;
        private readonly List<bool> _lists = [];
        private readonly Dictionary<Guid, string> _parts = [];
        private uint _pictures;
        private int _bookmarks;

        public Writer(ExportDocument document, ExportTheme theme)
        {
            _document = document;
            _theme = theme;
            _width = (int)Math.Round(ExportPage.TextWidthPt(theme.Paper) * 20);
            _accent = theme.SafeAccent.TrimStart('#');
            _head = theme.SafeHeadingFont;
        }

        private ExportTitle Title => _document.Title;

        private ExportFacts Facts => _document.Facts;

        public byte[] Write()
        {
            using var stream = new MemoryStream();
            using (var package = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
            {
                _main = package.AddMainDocumentPart();
                var body = new Body();
                _main.Document = new Document(body);

                RunningHead(body);
                Plate(body);
                if (Facts.ContainsSensitive)
                {
                    Notice(body);
                }

                Contents(body);
                var number = 0;
                foreach (var section in _document.Sections)
                {
                    Section(body, section, section.IsLeftOut ? 0 : ++number);
                }

                ExportRecord(body);
                body.Append(SectionProperties());

                _main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(DocxStyles.Styles(_theme, _width));
                _main.AddNewPart<NumberingDefinitionsPart>().Numbering = new Numbering(DocxStyles.Numbering(_lists));
                _main.AddNewPart<DocumentSettingsPart>().Settings = new Settings(DocxStyles.Settings);
                _main.AddNewPart<FontTablePart>().Fonts = new Fonts(DocxStyles.Fonts(_theme));

                package.PackageProperties.Title = Printed.Clean(Title.Name);
                package.PackageProperties.Creator = Printed.Clean(Facts.ExportedBy);
                package.PackageProperties.LastModifiedBy = Printed.Clean(Facts.ExportedBy);
                package.PackageProperties.Subject = Title.KindText;
                package.PackageProperties.Created = Facts.ExportedAt;
                package.PackageProperties.Modified = Facts.ExportedAt;
                var app = package.AddExtendedFilePropertiesPart();
                app.Properties = new Ap.Properties(new Ap.Application("VITALS"));
                if (!string.IsNullOrWhiteSpace(_theme.OrganizationName))
                {
                    app.Properties.Append(new Ap.Company(Printed.Clean(_theme.OrganizationName.Trim())));
                }
            }

            return stream.ToArray();
        }

        // ---------------------------------------------------------------- pages

        /// <summary>The page: the theme's paper and the sample's margins, a different first page (no header there), the header and footer.</summary>
        private SectionProperties SectionProperties()
        {
            var (width, height) = ExportPage.SizeMm(_theme.Paper);
            var header = _main.AddNewPart<HeaderPart>();
            header.Header = new Header(HeaderParagraph());
            var first = _main.AddNewPart<HeaderPart>();
            first.Header = new Header(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Header" })));
            var footer = _main.AddNewPart<FooterPart>();
            footer.Footer = new Footer(FooterParagraph());
            var firstFooter = _main.AddNewPart<FooterPart>();
            firstFooter.Footer = new Footer(FooterParagraph());
            return new SectionProperties(
                new HeaderReference { Type = HeaderFooterValues.Default, Id = _main.GetIdOfPart(header) },
                new HeaderReference { Type = HeaderFooterValues.First, Id = _main.GetIdOfPart(first) },
                new FooterReference { Type = HeaderFooterValues.Default, Id = _main.GetIdOfPart(footer) },
                new FooterReference { Type = HeaderFooterValues.First, Id = _main.GetIdOfPart(firstFooter) },
                new PageSize { Width = (uint)Twips(width), Height = (uint)Twips(height) },
                new PageMargin
                {
                    Top = Twips(ExportPage.TopMm),
                    Bottom = Twips(ExportPage.BottomMm),
                    Left = (uint)Twips(ExportPage.SideMm),
                    Right = (uint)Twips(ExportPage.SideMm),
                    Header = (uint)Twips(9),
                    Footer = (uint)Twips(10),
                    Gutter = 0U,
                },
                new TitlePage());
        }

        private Paragraph HeaderParagraph()
        {
            var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Header" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width })));
            paragraph.Append(Text(Printed.Clip(ExportWording.PageHeader(_document), 70)));
            paragraph.Append(new Run(new TabChar()));
            paragraph.Append(Text(Printed.Clip(_theme.OrganizationText, 40), Props(color: DocxStyles.Ink)));
            return paragraph;
        }

        private Paragraph FooterParagraph()
        {
            var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Footer" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width })));
            paragraph.Append(Text(Printed.Clip(ExportWording.PageFooter(_document, _theme), 110)));
            paragraph.Append(new Run(new TabChar()));
            RunProperties Page() => Props(font: _mono, size: 15, color: DocxStyles.Ink);
            paragraph.Append(Text("Page ", Page()));
            paragraph.Append(Field("PAGE", "1", Page()));
            paragraph.Append(Text(" of ", Page()));
            paragraph.Append(Field("NUMPAGES", "1", Page()));
            return paragraph;
        }

        /// <summary>A simple field (PAGE, NUMPAGES) with its last result, which Word refreshes.</summary>
        private static SimpleField Field(string instruction, string result, RunProperties properties) =>
            new(new Run(properties, new Text(result))) { Instruction = $" {instruction} " };

        // ---------------------------------------------------------------- the top of the file

        /// <summary>Page 1's running head: the organization left, the kind of record and the export date right.</summary>
        private void RunningHead(Body body)
        {
            var paragraph = new Paragraph(new ParagraphProperties(
                new ParagraphStyleId { Val = "Header" },
                new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 6, Color = DocxStyles.Hair }),
                new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width }),
                new SpacingBetweenLines { After = "240" }));
            if (_theme.SafeLogo is { } logo && ImageSize.Read(logo.Content, logo.ContentType) is { } size)
            {
                var scale = Math.Min(28.0 / size.Height, 160.0 / size.Width);
                paragraph.Append(new Run(Picture(logo.Content, logo.ContentType, (long)(size.Width * scale * EmuPerPixel), (long)(size.Height * scale * EmuPerPixel), string.Empty, "Logo", null)));
                paragraph.Append(Text(" "));
            }

            paragraph.Append(Text(Printed.Clip(_theme.OrganizationText, 60), Props(color: DocxStyles.Ink, size: 18)));
            paragraph.Append(new Run(new TabChar()));
            paragraph.Append(Text(ExportWording.RunningHead(_document)));
            body.Append(paragraph);
        }

        /// <summary>The title block: a VITALS Plate table, the class shaded with the accent, the facts a grid of three.</summary>
        private void Plate(Body body)
        {
            var facts = new List<(string Label, IEnumerable<OpenXmlElement> Value)>();
            // A pinned value too long for a cell of the plate (which keeps to one page) follows the plate instead.
            var below = Title.Pinned.Where(p => !Printed.FitsInRow(p.Value) || ExportValues.PlainText(p.Value.OfType<ParagraphBlock>().SelectMany(b => b.Inlines)).Length > 300).ToList();
            foreach (var pinned in Title.Pinned.Except(below))
            {
                facts.Add((pinned.Label, CellContent(pinned.Value, (_width - 1980) / 3, semibold: true)));
            }

            if (Title.TypeLabel is { } type)
            {
                facts.Add(("Type", Fact(type, null)));
            }

            if (Title.OwnerName is { } owner)
            {
                facts.Add(("Owner", Fact(owner, Title.OwnerEmail)));
            }

            facts.Add(("Template", Fact($"{Title.TemplateName} (v{Title.TemplateVersion})", null)));
            facts.Add(("Last reviewed", Title.LastReviewedAt is { } at ? Fact(ExportText.Day(at), ExportWording.LastReviewed(Title, Facts.Day)) : Fact(ExportWording.LastReviewed(Title, Facts.Day), null)));
            var note = ExportWording.NextReviewNote(Title);
            facts.Add(("Next review due", Fact(ExportText.Day(Title.NextReviewDue), note.Length > 0 ? note : null)));

            var classWidth = 1980;
            var factWidth = (_width - classWidth) / 3;
            var table = NewTable("VitalsPlate", [classWidth, factWidth, factWidth, factWidth]);

            var stripText = new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new Tabs(new TabStop { Val = TabStopValues.Center, Position = (_width - 400) / 2 }, new TabStop { Val = TabStopValues.Right, Position = _width - 400 })),
                Text($"VITALS · {Title.KindText}", Props(size: 16)),
                new Run(new TabChar()),
                Text($"{Title.TemplateName} template v{Title.TemplateVersion}", Props(size: 16)),
                new Run(new TabChar()),
                Text($"Exported {ExportText.Moment(Facts.ExportedAt)}", Props(size: 16)));
            table.Append(new TableRow(Cell(_width, [stripText], span: 4, fill: DocxStyles.Panel, margins: (60, 60))));

            var title = new List<OpenXmlElement>();
            if (!Title.IsSystem)
            {
                var parent = Title.ParentName is null ? Title.SystemName : $"{Title.ParentName} in {Title.SystemName}";
                title.Add(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "80" }),
                    Text("Component of ", Props(color: "FFFFFF", fill: _accent, bold: true)),
                    Text(" " + (parent ?? string.Empty), Props(color: DocxStyles.Ink, bold: true, size: 20))));
            }

            title.Add(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Title" }), Text(Title.Name)));
            if (Title.IsArchived)
            {
                title.Add(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "80" }), Text("Archived", Props(color: DocxStyles.Ink, bold: true, fill: "E6E9EC"))));
            }

            if (Title.Aliases.Count > 0)
            {
                title.Add(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }),
                    Text("Also known as  "),
                    Text(string.Join("  ·  ", Title.Aliases), Props(color: DocxStyles.Ink))));
            }

            if (!string.IsNullOrWhiteSpace(Title.ShortDescription))
            {
                title.Add(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(Title.ShortDescription, Props(size: 23))));
            }

            var classCell = Cell(classWidth, ClassBlock(), fill: _accent, merge: MergedCellValues.Restart, align: TableVerticalAlignmentValues.Center);
            table.Append(new TableRow(classCell, Cell(_width - classWidth, title, span: 3)));
            for (var r = 0; r < (facts.Count + 2) / 3; r++)
            {
                var row = new TableRow(Cell(classWidth, [new Paragraph()], fill: _accent, merge: MergedCellValues.Continue));
                for (var c = 0; c < 3; c++)
                {
                    var index = (r * 3) + c;
                    var content = new List<OpenXmlElement> { Label(index < facts.Count ? facts[index].Label : string.Empty) };
                    if (index < facts.Count)
                    {
                        content.AddRange(facts[index].Value);
                    }

                    row.Append(Cell(factWidth, content));
                }

                table.Append(row);
            }

            var included = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text("In this file   ", Props(font: _head, caps: true, size: 18)));
            foreach (var (text, on) in ExportWording.InThisFile(_document))
            {
                included.Append(Text(on ? "■ " : "□ ", Props(color: on ? DocxStyles.Ink : DocxStyles.Steel, size: 14)));
                included.Append(Text(text + "     ", Props(color: on ? DocxStyles.Ink : DocxStyles.Steel)));
            }

            table.Append(new TableRow(Cell(_width, [included], span: 4, fill: DocxStyles.Panel, margins: (80, 80), top: (DocxStyles.Edge, 12))));
            Whole(table);
            KeepTogether(table);
            body.Append(table);
            body.Append(Spacer());
            if (below.Count > 0)
            {
                body.Append(KeyValues(below, _width, depth: 0));
                body.Append(Spacer());
            }
        }

        private IEnumerable<OpenXmlElement> ClassBlock()
        {
            var dim = Props(color: "D0D3D8", bold: true, size: 16, caps: true, font: _head);
            yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text("Class", dim));
            yield return new Paragraph(
                new ParagraphProperties(new SpacingBetweenLines { Before = "120", After = "60", Line = "240", LineRule = LineSpacingRuleValues.Auto }, new Justification { Val = JustificationValues.Center }),
                Text(Title.ClassCode ?? "–", Props(font: _head, bold: true, size: 132, color: "FFFFFF")));
            yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Center }), Text(ExportWording.ReviewCycle(Title), dim));
        }

        private IEnumerable<OpenXmlElement> Fact(string value, string? small)
        {
            yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(value, Props(bold: true)));
            if (small is not null)
            {
                yield return new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(small));
            }
        }

        /// <summary>The sensitive notice at the top of the document: a shaded one-cell table.</summary>
        private void Notice(Body body)
        {
            var table = NewTable(null, [_width]);
            table.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.Edge, 12, left: (DocxStyles.Amber, 48));
            var content = new List<OpenXmlElement>
            {
                new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "40" }), Text("Sensitive", Props(color: DocxStyles.Ink, bold: true))),
                new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "40" }), Text(ExportWording.SensitiveTitle, Props(bold: true, size: 23))),
                new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(ExportWording.SensitiveText(_theme))),
            };
            table.Append(new TableRow(Cell(_width, content, fill: DocxStyles.AmberSoft, margins: (160, 160), sides: 200)));
            body.Append(table);
            body.Append(Spacer());
        }

        /// <summary>
        /// The contents: a table-of-contents field built from Heading 1 and 2, which Word fills with page numbers when it
        /// opens the file. Until then (and in readers that don't update fields) it lists the sections and what they hold.
        /// </summary>
        private void Contents(Body body)
        {
            body.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "TOCHeading" }), Text("Contents")));
            var entries = new List<(string Text, int Level, string Anchor)>();
            var number = 0;
            foreach (var section in _document.Numbered)
            {
                entries.Add(($"{++number:00} {section.Title}", 1, Bookmark(number)));
                foreach (var block in section.Blocks)
                {
                    if (Heading2(block) is { } heading)
                    {
                        entries.Add((heading, 2, string.Empty));
                    }
                }
            }

            for (var i = 0; i < entries.Count; i++)
            {
                var (text, level, anchor) = entries[i];
                var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = level == 1 ? "TOC1" : "TOC2" }));
                if (i == 0)
                {
                    paragraph.Append(
                        new Run(new FieldChar { FieldCharType = FieldCharValues.Begin, Dirty = true }),
                        new Run(new FieldCode(" TOC \\o \"1-2\" \\h \\z \\u ") { Space = SpaceProcessingModeValues.Preserve }),
                        new Run(new FieldChar { FieldCharType = FieldCharValues.Separate }));
                }

                paragraph.Append(anchor.Length > 0 ? new Hyperlink(Text(text)) { Anchor = anchor, History = true } : Text(text));
                if (i == entries.Count - 1)
                {
                    paragraph.Append(new Run(new FieldChar { FieldCharType = FieldCharValues.End }));
                }

                body.Append(paragraph);
            }

            if (_document.SensitiveLeftOut)
            {
                body.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }), Text("— Certificates and secrets left out")));
            }
        }

        /// <summary>What a block's Heading 2 says, for the contents until Word updates them.</summary>
        private static string? Heading2(ExportBlock block) => block switch
        {
            ComponentBlock component => component.Name,
            KnowledgeEntryBlock entry => $"{entry.Number} {entry.Title}",
            CardBlock card => $"{CardKindText(card)} {card.Title}",
            _ => null,
        };

        // ---------------------------------------------------------------- sections

        private void Section(Body body, ExportSection section, int number)
        {
            if (section.IsLeftOut)
            {
                var plate = NewTable(null, [_width]);
                plate.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.HairStrong, 4, dashed: true);
                plate.Append(new TableRow(Cell(_width, [new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }),
                    Text(ExportWording.LeftOutTitle, Props(bold: true)),
                    Text(" " + ExportWording.LeftOutText(_document)))], margins: (120, 120), sides: 200)));
                body.Append(Spacer());
                body.Append(plate);
                return;
            }

            var id = ++_bookmarks;
            body.Append(new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                new BookmarkStart { Id = id.ToString(CultureInfo.InvariantCulture), Name = Bookmark(number) },
                new Run(new RunProperties(new RunStyle { Val = "VitalsNumber" }), new Text($" {number:00} ") { Space = SpaceProcessingModeValues.Preserve }),
                Text(" "),
                Text(section.Title),
                new BookmarkEnd { Id = id.ToString(CultureInfo.InvariantCulture) }));
            if (section.RecordOnly || section.EndNote is { Length: > 0 })
            {
                body.Append(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new KeepNext(), new SpacingBetweenLines { Before = "0", After = "120" }),
                    section.RecordOnly ? Text("Added to this record", Props(font: _head, caps: true)) : Text(section.EndNote!)));
            }

            Blocks(body, section.Blocks, _width, depth: 0);
        }

        /// <summary>Blocks in order, into the body or a table cell <paramref name="width"/> twips wide.</summary>
        private void Blocks(OpenXmlCompositeElement into, IReadOnlyList<ExportBlock> blocks, int width, int depth)
        {
            ExportBlock? previous = null;
            foreach (var block in blocks)
            {
                switch (block)
                {
                    case KeyValueBlock kv:
                        into.Append(KeyValues(kv.Rows, width, depth));
                        into.Append(Spacer());
                        break;
                    case TableBlock table:
                        into.Append(DataTable(table, width));
                        into.Append(Spacer());
                        break;
                    case CardBlock card:
                        Card(into, card, width, depth);
                        break;
                    case ComponentBlock component:
                        Component(into, component, depth, previous is ComponentBlock);
                        break;
                    case KnowledgeEntryBlock entry:
                        Entry(into, entry, width, depth);
                        break;
                    case FileListBlock files:
                        into.Append(Files(files, width));
                        into.Append(Spacer());
                        break;
                    case ImageBlock image:
                        Figure(into, image, width);
                        break;
                    default:
                        into.Append(Prose(block, width, 0));
                        break;
                }

                previous = block;
            }
        }

        /// <summary>Paragraphs, rich-text headings, lists, code, quotes and value slots.</summary>
        private IEnumerable<OpenXmlElement> Prose(ExportBlock block, int width, int level, string? style = null)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    yield return Paragraph(style, paragraph.Inlines);
                    break;
                case HeadingBlock heading:
                    yield return new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = heading.Level == 1 ? "Heading4" : "Heading5" }), Text(heading.Text));
                    break;
                case ListBlock list:
                    foreach (var element in List(list, width, level))
                    {
                        yield return element;
                    }

                    break;
                case CodeBlock code:
                    var pre = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCode" }));
                    var lines = code.Text.ReplaceLineEndings("\n").Split('\n');
                    for (var i = 0; i < lines.Length; i++)
                    {
                        var run = new Run(new Text(Printed.Clean(lines[i])) { Space = SpaceProcessingModeValues.Preserve });
                        if (i > 0)
                        {
                            run.PrependChild(new Break());
                        }

                        pre.Append(run);
                    }

                    yield return pre;
                    break;
                case QuoteBlock quote:
                    foreach (var inner in quote.Blocks)
                    {
                        foreach (var element in Prose(inner, width, level, "VitalsQuote"))
                        {
                            yield return element;
                        }
                    }

                    break;
                case ValueSlotBlock slot:
                    yield return Slot(slot);
                    break;
                case ImageBlock image:
                    yield return InlinePicture(image, width);
                    break;
                default:
                    break;
            }
        }

        /// <summary>A list: Word numbering, a list of its own so numbers start at 1, a list in an item one level in.</summary>
        private IEnumerable<OpenXmlElement> List(ListBlock list, int width, int level)
        {
            _lists.Add(list.Ordered);
            var numId = _lists.Count;
            foreach (var item in list.Items)
            {
                var first = true;
                foreach (var block in item)
                {
                    if (block is ListBlock inner)
                    {
                        foreach (var element in List(inner, width, Math.Min(level + 1, 8)))
                        {
                            yield return element;
                        }
                    }
                    else if (first && block is ParagraphBlock paragraph)
                    {
                        var p = Paragraph("ListParagraph", paragraph.Inlines);
                        p.ParagraphProperties!.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = level }, new NumberingId { Val = numId });
                        yield return p;
                    }
                    else
                    {
                        foreach (var element in Prose(block, width, level))
                        {
                            if (element is Paragraph p)
                            {
                                p.ParagraphProperties ??= new ParagraphProperties();
                                p.ParagraphProperties.Indentation = new Indentation { Left = ((level + 1) * 360).ToString(CultureInfo.InvariantCulture) };
                            }

                            yield return element;
                        }
                    }

                    first = false;
                }
            }
        }

        /// <summary>A secret's value slot: "Value stored in VITALS" in a dashed box, never the value.</summary>
        private Paragraph Slot(ValueSlotBlock slot) =>
            new(
                new ParagraphProperties(new SpacingBetweenLines { After = "0" }),
                Text(" " + slot.Text + " ", Props(bold: slot.Stored, color: slot.Stored ? DocxStyles.Ink : DocxStyles.Steel, size: 19, border: true)));

        /// <summary>Fields as label and value: a VITALS Fields table, label 30 %, label in the heading font.</summary>
        private Table KeyValues(IReadOnlyList<KeyValueRow> rows, int width, int depth)
        {
            var label = width * 3 / 10;
            var table = NewTable("VitalsFields", [label, width - label]);
            foreach (var row in rows)
            {
                var value = CellContent(row.Value, width - label).ToList();
                if (row.Note is { Length: > 0 } note && value.LastOrDefault() is Paragraph last)
                {
                    last.Append(Text($" · {note}", Props(color: DocxStyles.Steel, size: 19)));
                }

                // A long value may run over pages: only a short row is kept whole.
                var line = new TableRow(Cell(label, [Label(row.Label)]), Cell(width - label, value));
                if (Printed.FitsInRow(row.Value))
                {
                    line.PrependChild(new TableRowProperties(new CantSplit()));
                }

                table.Append(line);
            }

            return table;
        }

        /// <summary>A cell's blocks: anything a cell can hold, including a table (Word nests them).</summary>
        private List<OpenXmlElement> CellContent(IReadOnlyList<ExportBlock> blocks, int width, bool semibold = false)
        {
            var cell = new TableCell();
            Blocks(cell, blocks, width, depth: 1);
            var content = cell.ChildElements.Select(e => e.CloneNode(true)).ToList();
            while (content.Count > 1 && content[^1] is Paragraph { ChildElements.Count: <= 1 } spacer && spacer.InnerText.Length == 0)
            {
                content.RemoveAt(content.Count - 1);
            }

            if (content.Count == 0 || content[^1] is Table)
            {
                content.Add(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0", Line = "20", LineRule = LineSpacingRuleValues.Exact })));
            }

            foreach (var paragraph in content.OfType<Paragraph>())
            {
                paragraph.ParagraphProperties ??= new ParagraphProperties();
                paragraph.ParagraphProperties.ParagraphStyleId ??= new ParagraphStyleId { Val = "VitalsCell" };
                if (semibold)
                {
                    foreach (var run in paragraph.Descendants<Run>())
                    {
                        run.RunProperties ??= new RunProperties();
                        run.RunProperties.Bold ??= new Bold();
                    }
                }
            }

            return content;
        }

        /// <summary>A data table (style VITALS Table): its header row repeats on each page, a row never splits, a row per group heads its rows.</summary>
        private Table DataTable(TableBlock block, int width)
        {
            var widths = TableWidths.For(block, width / 20.0, _theme).Select(w => (int)Math.Floor(w * 20)).ToArray();
            var table = NewTable("VitalsTable", widths);
            if (block.Columns.Any(c => c.Header.Length > 0))
            {
                var header = new TableRow(new TableRowProperties(new CantSplit(), new TableHeader()));
                for (var i = 0; i < block.Columns.Count; i++)
                {
                    header.Append(Cell(widths[i], [Label(block.Columns[i].Header)], bottom: (DocxStyles.Ink, 12)));
                }

                table.Append(header);
            }

            foreach (var row in block.Rows)
            {
                var line = new TableRow();
                if (row is ExportGroupRow || (row is ExportDataRow cells && cells.Cells.All(c => ExportValues.PlainText(c).Length <= Printed.CellCharacters)))
                {
                    line.Append(new TableRowProperties(new CantSplit()));
                }

                if (row is ExportGroupRow group)
                {
                    var text = new Paragraph(
                        new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCell" }, new KeepNext(), new SpacingBetweenLines { Before = "120", After = "0" }),
                        Text(group.Label, Props(font: _head, bold: true, caps: true, size: 20)));
                    if (group.Note is { } note)
                    {
                        text.Append(Text("  " + note, Props(color: DocxStyles.Steel, size: 18)));
                    }

                    line.Append(Cell(widths.Sum(), [text], span: block.Columns.Count, bottom: (DocxStyles.HairStrong, 4)));
                }
                else if (row is ExportDataRow data)
                {
                    for (var i = 0; i < block.Columns.Count; i++)
                    {
                        line.Append(Cell(widths[i], [Paragraph("VitalsCell", i < data.Cells.Count ? data.Cells[i] : [], small: true)]));
                    }
                }

                table.Append(line);
            }

            return table;
        }

        /// <summary>A certificate or secret: Heading 2 for its subject (the expiry tag a shaded run), then a VITALS Fields table.</summary>
        private void Card(OpenXmlCompositeElement into, CardBlock card, int width, int depth)
        {
            var heading = new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }),
                Text(CardKindText(card) + "  ", Props(font: _head, caps: true, color: DocxStyles.Steel, size: 18, bold: false)),
                Text(card.Title, Props(font: _mono, size: 20)));
            if (card.Tag is { } tag)
            {
                var (fill, color) = tag.Severity == ExpirySeverity.Warning ? (DocxStyles.Amber, DocxStyles.Ink) : (DocxStyles.Red, "FFFFFF");
                heading.Append(Text("  "));
                heading.Append(Text($" {tag.Label} ", Props(font: _head, caps: true, size: 17, fill: fill, color: color)));
                heading.Append(Text($"{tag.DaysText} ", Props(font: _mono, size: 17, fill: fill, color: color, bold: false)));
            }

            into.Append(heading);
            var table = KeyValues(card.Rows, width, depth);
            KeepTogether(table);
            into.Append(table);
            into.Append(Spacer());
        }

        private static string CardKindText(CardBlock card) => card.Kind == CardKind.Certificate ? "Certificate" : "Secret";

        /// <summary>A component: a kicker, Heading 2 for its name with its kinds, its description, Heading 3 for each part.</summary>
        private void Component(OpenXmlCompositeElement into, ComponentBlock component, int depth, bool afterAnother)
        {
            var kicker = new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new KeepNext());
            if (afterAnother)
            {
                kicker.Append(new ParagraphBorders(new TopBorder { Val = BorderValues.Dashed, Size = 4, Space = 12, Color = DocxStyles.HairStrong }));
            }

            kicker.Append(new SpacingBetweenLines { Before = afterAnother ? "360" : "120", After = "0" });
            into.Append(new Paragraph(kicker, Text(component.Kicker, Props(size: 16))));
            var name = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }, new SpacingBetweenLines { Before = "40" }), Text(component.Name, Props(size: 48)));
            if (component.Kinds.Count > 0)
            {
                name.Append(Text("   " + string.Join("  ·  ", component.Kinds), Props(caps: true, color: DocxStyles.Steel, size: 18, bold: false)));
            }

            if (component.IsArchived)
            {
                name.Append(Text("   Archived", Props(caps: true, size: 18)));
            }

            into.Append(name);
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                into.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new KeepNext()), Text(component.ShortDescription, Props(size: 21))));
            }

            foreach (var part in component.Parts)
            {
                into.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading3" }), Text(part.Title)));
                Blocks(into, part.Blocks, _width, depth + 1);
            }
        }

        /// <summary>A knowledge entry: Heading 2 with "KB-0031" as text; its filing and tags; Symptoms, Cause and Solution as a VITALS Fields table.</summary>
        private void Entry(OpenXmlCompositeElement into, KnowledgeEntryBlock entry, int width, int depth)
        {
            into.Append(new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }),
                Text($" {entry.Number} ", Props(font: _mono, size: 19, color: "FFFFFF", fill: _accent, bold: false)),
                Text("  " + entry.Title, Props(font: _theme.SafeBodyFont, size: 23))));
            var meta = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new KeepNext()));
            if (entry.RecordName is { } on)
            {
                meta.Append(Text(on + "   ", Props(bold: true, color: DocxStyles.Ink)));
            }

            meta.Append(Text(ExportWording.EntryDate(entry)));
            if (entry.Tags.Count > 0)
            {
                meta.Append(Text("   " + string.Join(" · ", entry.Tags), Props(font: _mono, size: 17)));
            }

            into.Append(meta);
            var table = KeyValues(entry.Body, width, depth);
            KeepTogether(table);
            into.Append(table);
            into.Append(Spacer());
        }

        /// <summary>Attachments listed by name: their type, name and facts, and where the file is.</summary>
        private Table Files(FileListBlock list, int width)
        {
            var widths = new[] { 720, width - 720 - 2400, 2400 };
            var table = NewTable("VitalsTable", widths);
            foreach (var file in list.Files)
            {
                table.Append(new TableRow(
                    new TableRowProperties(new CantSplit()),
                    Cell(widths[0], [new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCell" }), Text(ExportImages.Extension(file.FileName), Props(font: _head, bold: true, caps: true, size: 16, border: true)))]),
                    Cell(widths[1], [
                        new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCell" }, new SpacingBetweenLines { After = "0" }), Text(file.FileName, Props(font: _mono, size: 18))),
                        new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(ExportWording.FileFacts(file))),
                    ]),
                    Cell(widths[2], [new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new Justification { Val = JustificationValues.Right }), Text(ExportWording.NotCarried(file)))])));
            }

            return table;
        }

        /// <summary>An image in place: an inline picture scaled to the width, with the alt text; its caption in the Attachments section.</summary>
        private void Figure(OpenXmlCompositeElement into, ImageBlock image, int width)
        {
            var picture = InlinePicture(image, width);
            if (image.Captioned && Shown(image) is not null)
            {
                picture.ParagraphProperties!.KeepNext = new KeepNext();
                into.Append(picture);
                var file = image.Attachment;
                into.Append(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }),
                    Text(ExportImages.Extension(file.FileName) + "  ", Props(font: _head, bold: true, caps: true, color: _accent)),
                    Text(file.FileName, Props(font: _mono, size: 18, color: DocxStyles.Ink)),
                    Text("  " + ExportWording.FileFacts(file))));
            }
            else
            {
                into.Append(picture);
            }
        }

        private Paragraph InlinePicture(ImageBlock image, int width)
        {
            if (Shown(image) is not { } size)
            {
                return new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }),
                    Text("See attachment "),
                    Text(image.Attachment.FileName, Props(font: _mono, size: 18)));
            }

            var cx = width * EmuPerTwip;
            var cy = cx * size.Height / size.Width;
            var most = (long)(ExportPage.TextHeightPt(_theme.Paper) * 20 * 0.8) * EmuPerTwip;
            if (cy > most)
            {
                cx = cx * most / cy;
                cy = most;
            }

            return new Paragraph(
                new ParagraphProperties(new SpacingBetweenLines { After = "60" }),
                new Run(Picture(image.Attachment.Content!, image.Attachment.ContentType, cx, cy, image.Alt, image.Attachment.FileName, image.Attachment.Id)));
        }

        /// <summary>The image's size when Word can show it: a PNG, JPEG or GIF with content, within <see cref="ImageSize"/>'s limits.</summary>
        private static ImageSize? Shown(ImageBlock image)
        {
            var file = image.Attachment;
            return file.Content is { } content && ExportImages.ShowsInPlace(ExportFormat.Word, file.ContentType) ? ImageSize.Read(content, file.ContentType) : null;
        }

        /// <summary>A picture inline in the text: the image part and its drawing, with its alt text as the description.</summary>
        /// <remarks>An attachment shown more than once is one image part, used by each drawing.</remarks>
        private Drawing Picture(byte[] content, string contentType, long cx, long cy, string alt, string name, Guid? attachment)
        {
            if (attachment is not { } key || !_parts.TryGetValue(key, out var relationship))
            {
                var part = _main.AddImagePart(contentType switch
                {
                    "image/png" => ImagePartType.Png,
                    "image/jpeg" => ImagePartType.Jpeg,
                    "image/gif" => ImagePartType.Gif,
                    _ => throw new ArgumentException($"{contentType} is not a type a Word export embeds.", nameof(contentType)),
                });
                using (var stream = new MemoryStream(content, writable: false))
                {
                    part.FeedData(stream);
                }

                relationship = _main.GetIdOfPart(part);
                if (attachment is { } fileId)
                {
                    _parts[fileId] = relationship;
                }
            }

            var id = ++_pictures;
            return new Drawing(new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = id, Name = $"Picture {id}", Description = Printed.Clean(alt) },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(new A.GraphicData(
                    new PIC.Picture(
                        new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = 0U, Name = Printed.Clean(name) }, new PIC.NonVisualPictureDrawingProperties()),
                        new PIC.BlipFill(new A.Blip { Embed = relationship }, new A.Stretch(new A.FillRectangle())),
                        new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = cx, Cy = cy }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });
        }

        /// <summary>The export record at the end: when, by whom, the format, what was included, and the record's last change.</summary>
        private void ExportRecord(Body body)
        {
            var cells = new List<(string Label, string Value)> { ("Exported", ExportText.Moment(Facts.ExportedAt)), ("By", Facts.ExportedBy) };
            if (!string.IsNullOrWhiteSpace(_theme.OrganizationName))
            {
                cells.Add(("Organization", _theme.OrganizationName.Trim()));
            }

            cells.Add(("Format", ExportWording.PrintedFormat(Facts.Options.Format, _theme)));
            cells.Add(("Included", ExportWording.Included(_document)));
            cells.Add(("Record last changed", ExportWording.LastChanged(_document)));
            var third = _width / 3;
            var table = NewTable("VitalsPlate", [third, third, _width - (2 * third)]);
            table.Append(new TableRow(Cell(_width, [new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width - 400 })),
                Text("Export record", Props(size: 16)),
                new Run(new TabChar()),
                Text("vitals.export/v1", Props(size: 16)))], span: 3, fill: DocxStyles.Panel, margins: (60, 60))));
            for (var r = 0; r < (cells.Count + 2) / 3; r++)
            {
                var row = new TableRow();
                for (var c = 0; c < 3; c++)
                {
                    var index = (r * 3) + c;
                    row.Append(Cell(c == 2 ? _width - (2 * third) : third, index < cells.Count
                        ? [Label(cells[index].Label), new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(cells[index].Value, Props(size: 19, bold: true)))]
                        : [new Paragraph()]));
                }

                table.Append(row);
            }

            table.Append(new TableRow(Cell(_width, [new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(ExportWording.CopyNote(_document)))], span: 3, fill: DocxStyles.Panel)));
            Whole(table);
            KeepTogether(table);
            body.Append(Spacer());
            body.Append(table);
        }

        // ---------------------------------------------------------------- building blocks

        /// <summary>A paragraph of runs: each style its run properties, links to checked addresses only.</summary>
        private Paragraph Paragraph(string? style, IReadOnlyList<ExportInline> inlines, bool small = false)
        {
            var paragraph = new Paragraph(new ParagraphProperties());
            if (style is not null)
            {
                paragraph.ParagraphProperties!.ParagraphStyleId = new ParagraphStyleId { Val = style };
            }

            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case TextRun run:
                        paragraph.Append(Text(run.Text, Styled(run.Style, small)));
                        break;
                    case LinkRun link when ExportValues.SafeHref(link.Href) is { } href:
                        var relationship = _main.AddHyperlinkRelationship(new Uri(href, UriKind.Absolute), isExternal: true);
                        var properties = Styled(link.Style, small);
                        properties.RunStyle = new RunStyle { Val = "Hyperlink" };
                        paragraph.Append(new Hyperlink(Text(link.Text, properties)) { Id = relationship.Id, History = true });
                        break;
                    case LinkRun unsafeLink:
                        paragraph.Append(Text(unsafeLink.Text, Styled(unsafeLink.Style, small)));
                        break;
                    case LineBreak:
                        paragraph.Append(new Run(new Break()));
                        break;
                }
            }

            return paragraph;
        }

        private RunProperties Styled(TextStyle style, bool small)
        {
            var properties = new RunProperties();
            if ((style & TextStyle.Code) != 0)
            {
                properties.RunStyle = new RunStyle { Val = "VitalsCodeChar" };
            }
            else if ((style & TextStyle.Mono) != 0)
            {
                properties.RunStyle = new RunStyle { Val = "VitalsMono" };
            }

            if ((style & TextStyle.Bold) != 0)
            {
                properties.Bold = new Bold();
            }

            if ((style & TextStyle.Italic) != 0)
            {
                properties.Italic = new Italic();
            }

            if ((style & TextStyle.Muted) != 0)
            {
                properties.Color = new Color { Val = DocxStyles.Steel };
                properties.FontSize = new FontSize { Val = "18" };
            }
            else if (small)
            {
                properties.FontSize = new FontSize { Val = (style & (TextStyle.Mono | TextStyle.Code)) == 0 ? "19" : "16" };
            }

            return properties;
        }

        /// <summary>Run properties in schema order: font, bold, caps, colour, size, border, shading.</summary>
        private static RunProperties Props(string? font = null, int? size = null, bool? bold = null, bool caps = false, string? color = null, string? fill = null, bool border = false)
        {
            var properties = new RunProperties();
            if (font is not null)
            {
                properties.RunFonts = new RunFonts { Ascii = font, HighAnsi = font, ComplexScript = font };
            }

            if (bold is { } b)
            {
                properties.Bold = new Bold { Val = b };
            }

            if (caps)
            {
                properties.Caps = new Caps();
            }

            if (color is not null)
            {
                properties.Color = new Color { Val = color };
            }

            if (size is { } s)
            {
                properties.FontSize = new FontSize { Val = s.ToString(CultureInfo.InvariantCulture) };
            }

            if (border)
            {
                properties.Border = new Border { Val = BorderValues.Dashed, Size = 4, Space = 0, Color = DocxStyles.Steel };
            }

            if (fill is not null)
            {
                properties.Shading = new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = fill };
            }

            return properties;
        }

        /// <summary>A run of text, kept as written: XML can't hold control characters, so they are dropped.</summary>
        private static Run Text(string text, RunProperties? properties = null)
        {
            var run = new Run(new Text(Printed.Clean(text)) { Space = SpaceProcessingModeValues.Preserve });
            if (properties is not null)
            {
                run.PrependChild(properties.Parent is null ? properties : (RunProperties)properties.CloneNode(true));
            }

            return run;
        }

        private static Paragraph Label(string text) =>
            new(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "40" }), Text(text));

        /// <summary>An empty paragraph between blocks (Word puts two tables together otherwise).</summary>
        private static Paragraph Spacer() =>
            new(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0", Line = "200", LineRule = LineSpacingRuleValues.Exact }));

        /// <summary>A table of fixed column widths, in twips, in a style of the file's.</summary>
        private static Table NewTable(string? style, int[] widths)
        {
            var properties = new TableProperties(
                new TableWidth { Width = widths.Sum().ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                new TableLook { Val = "04A0", FirstRow = true, NoVerticalBand = true });
            if (style is not null)
            {
                properties.TableStyle = new TableStyle { Val = style };
            }

            return new Table(properties, new TableGrid(widths.Select(w => new GridColumn { Width = w.ToString(CultureInfo.InvariantCulture) })));
        }

        /// <summary>Table borders: all sides in one colour (dashed for the left-out plate), and a thicker left side when asked.</summary>
        private static TableBorders Borders(string color, uint size, (string Color, uint Size)? left = null, bool dashed = false)
        {
            var style = dashed ? BorderValues.Dashed : BorderValues.Single;
            return new TableBorders(
                new TopBorder { Val = style, Size = size, Space = 0, Color = color },
                new LeftBorder { Val = style, Size = left?.Size ?? size, Space = 0, Color = left?.Color ?? color },
                new BottomBorder { Val = style, Size = size, Space = 0, Color = color },
                new RightBorder { Val = style, Size = size, Space = 0, Color = color });
        }

        private static TableCell Cell(
            int width,
            IEnumerable<OpenXmlElement> content,
            int span = 1,
            string? fill = null,
            MergedCellValues? merge = null,
            TableVerticalAlignmentValues? align = null,
            (int Top, int Bottom)? margins = null,
            int? sides = null,
            (string Color, uint Size)? top = null,
            (string Color, uint Size)? bottom = null)
        {
            var properties = new TableCellProperties(new TableCellWidth { Width = width.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa });
            if (span > 1)
            {
                properties.GridSpan = new GridSpan { Val = span };
            }

            if (merge is { } m)
            {
                properties.VerticalMerge = new VerticalMerge { Val = m };
            }

            if (top is not null || bottom is not null)
            {
                var borders = new TableCellBorders();
                if (top is { } t)
                {
                    borders.TopBorder = new TopBorder { Val = BorderValues.Single, Size = t.Size, Space = 0, Color = t.Color };
                }

                if (bottom is { } b)
                {
                    borders.BottomBorder = new BottomBorder { Val = BorderValues.Single, Size = b.Size, Space = 0, Color = b.Color };
                }

                properties.TableCellBorders = borders;
            }

            if (fill is not null)
            {
                properties.Shading = new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = fill };
            }

            if (margins is not null || sides is not null)
            {
                var (above, below) = margins ?? (100, 60);
                properties.TableCellMargin = new TableCellMargin(
                    new TopMargin { Width = above.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = (sides ?? 200).ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = below.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = (sides ?? 200).ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa });
            }

            if (align is { } a)
            {
                properties.TableCellVerticalAlignment = new TableCellVerticalAlignment { Val = a };
            }

            var cell = new TableCell(properties);
            var any = false;
            foreach (var element in content)
            {
                cell.Append(element);
                any = true;
            }

            if (!any || cell.LastChild is Table)
            {
                cell.Append(new Paragraph());
            }

            return cell;
        }

        /// <summary>Marks every row of a table of short rows (the plate, the export record) as one that never splits.</summary>
        private static void Whole(Table table)
        {
            foreach (var row in table.Elements<TableRow>())
            {
                row.PrependChild(new TableRowProperties(new CantSplit()));
            }
        }

        /// <summary>
        /// Keeps a table on one page when every row is short enough to keep whole: every row is kept with the next (Word's
        /// way). A table with a long row runs over pages as it must.
        /// </summary>
        private static void KeepTogether(Table table)
        {
            var rows = table.Elements<TableRow>().ToList();
            if (rows.Any(row => row.TableRowProperties?.GetFirstChild<CantSplit>() is null))
            {
                return;
            }

            foreach (var row in rows.Take(rows.Count - 1))
            {
                foreach (var properties in row.Descendants<Paragraph>().Select(p => p.ParagraphProperties ??= new ParagraphProperties()))
                {
                    properties.KeepNext = new KeepNext();
                }
            }
        }

        private static string Bookmark(int number) => $"vitals_s{number}";

        private static int Twips(double mm) => (int)Math.Round(mm * 1440 / 25.4);
    }
}
~~~~

In `src/Vitals.Export/ExportRenderer.cs`, replace:

~~~~csharp
using Vitals.Export.Pdf;
~~~~

with:

~~~~csharp
using Vitals.Export.Pdf;
using Vitals.Export.Word;
~~~~

and replace:

~~~~csharp
            ExportFormat.Pdf => PdfRenderer.Render(bundle.Document, theme),
~~~~

with:

~~~~csharp
            ExportFormat.Pdf => PdfRenderer.Render(bundle.Document, theme),
            ExportFormat.Word => DocxRenderer.Render(bundle.Document, theme),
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
Passed!  - Failed:     0, Passed:   141, Skipped:     0, Total:   141
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/ExportRenderer.cs src/Vitals.Export/Word/DocxStyles.cs src/Vitals.Export/Word/DocxRenderer.cs
git add tests/Vitals.Export.Tests/DocxRendererTests.cs tests/Vitals.Export.Tests/ExportRendererTests.cs
git commit -m "feat(export): the Word export, in the approved sample's Word mapping

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---
### Task 5: The endpoint says so, and the API's tests cover PDF and Word

Decisions 22 and 24. `POST records/{id}/export` has served `pdf` and `docx` since Tasks 3 and 4 (Task 1 made them
formats); here its OpenAPI description and content types say so, the client's types are regenerated, and the API's
tests download both and look for the sample secret in every format.

**Files:**
- Modify: `src/Vitals.Api/Endpoints/ExportEndpoints.cs`, `src/Vitals.Api/Contracts/ExportContracts.cs`, `client/src/app/api/schema.d.ts` (regenerated)
- Test: `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`, `tests/Vitals.Api.Tests/ExportEndpointsTests.cs`

- [ ] **Step 1: The tests**

In `tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj`, replace:

~~~~xml
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
~~~~

with:

~~~~xml
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="PdfPig" />
~~~~

In `tests/Vitals.Api.Tests/ExportEndpointsTests.cs`, replace:

~~~~csharp
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
~~~~

with:

~~~~csharp
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
~~~~

and replace:

~~~~csharp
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
~~~~

with:

~~~~csharp
    [Fact]
    public async Task Pdf_and_word_files_come_as_attachments_named_for_the_record()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var pdf = await ExportAsync(reader, SampleData.HarborHr, new { format = "pdf" });
        var word = await ExportAsync(reader, SampleData.HarborHr, new { format = "docx", includeComponents = false });

        Assert.Equal(("application/pdf", $"Harbor-HR-{Today}.pdf"), (pdf.Content.Headers.ContentType!.MediaType, pdf.Content.Headers.ContentDisposition!.FileNameStar));
        Assert.True(pdf.Headers.CacheControl!.NoStore);
        using (var document = PdfDocument.Open(await pdf.Content.ReadAsByteArrayAsync()))
        {
            Assert.Equal("Harbor HR", document.Information.Title);
            Assert.Contains("01 OVERVIEW", string.Join(" ", document.GetPage(1).GetWords().Select(w => w.Text)), StringComparison.Ordinal);
        }

        Assert.Equal(("application/vnd.openxmlformats-officedocument.wordprocessingml.document", $"Harbor-HR-{Today}.docx"), (word.Content.Headers.ContentType!.MediaType, word.Content.Headers.ContentDisposition!.FileNameStar));
        using var zip = new ZipArchive(await word.Content.ReadAsStreamAsync());
        Assert.Contains(zip.Entries, e => e.FullName == "word/document.xml");
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("md")]
    [InlineData("json")]
    public async Task No_secret_value_reaches_any_format_even_with_sensitive_fields(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await ExportAsync(admin, SampleData.HarborHr, new { format, includeSensitive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var texts = format switch
        {
            "md" or "docx" => new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()).ToList(),
            "pdf" => PdfText(bytes),
            _ => [Encoding.UTF8.GetString(bytes)],
        };
~~~~

and replace:

~~~~csharp
    private sealed class FailingRenderer : IExportRenderer
~~~~

with:

~~~~csharp
    /// <summary>A PDF's words, page by page (PdfPig).</summary>
    private static List<string> PdfText(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        return [.. document.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))];
    }

    private sealed class FailingRenderer : IExportRenderer
~~~~

- [ ] **Step 2: Run them**

They pass already: the renderers of Tasks 3 and 4 serve both formats through the endpoint.

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test tests/Vitals.Api.Tests --no-build --filter "FullyQualifiedName~ExportEndpointsTests" 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    17, Skipped:     0, Total:    17
~~~~

- [ ] **Step 3: The endpoint's description**

In `src/Vitals.Api/Endpoints/ExportEndpoints.cs`, replace:

~~~~csharp
            .Produces<Stream>(StatusCodes.Status200OK, "text/html", "text/markdown", "application/zip", "application/json")
~~~~

with:

~~~~csharp
            .Produces<Stream>(StatusCodes.Status200OK, "text/html", "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "text/markdown", "application/zip", "application/json")
~~~~

and replace:

~~~~csharp
            .WithSummary("Exports a system or component as a file: html (one stand-alone file), md (Markdown;
~~~~

with:

~~~~csharp
            .WithSummary("Exports a system or component as a file: html (one stand-alone file), pdf (printed pages), docx (Word), md (Markdown;
~~~~

In `src/Vitals.Api/Contracts/ExportContracts.cs`, replace:

~~~~csharp
    /// <summary>html, md or json (Word and PDF follow in 3b).</summary>
~~~~

with:

~~~~csharp
    /// <summary>html, pdf, docx, md or json.</summary>
~~~~

and replace:

~~~~csharp
    /// <summary>Images in the file (HTML), every file in a zip (Markdown), metadata with SHA-256 (JSON).</summary>
~~~~

with:

~~~~csharp
    /// <summary>Images in the file (HTML, PDF, Word), every file in a zip (Markdown), metadata with SHA-256 (JSON).</summary>
~~~~

- [ ] **Step 4: Build, and regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && npm ci > /dev/null 2>&1; npm run check:api 2>&1 | tail -1; npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
git diff --stat client/src/app/api/schema.d.ts
~~~~

Expected (the first `check:api` fails, as the API has changed):

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   141, Skipped:     0, Total:   141
Passed!  - Failed:     0, Passed:   512, Skipped:     0, Total:   512
Passed!  - Failed:     0, Passed:   624, Skipped:     0, Total:   624
Passed!  - Failed:     0, Passed:   693, Skipped:     0, Total:   693
src/app/api/schema.d.ts is out of date with the API. Run: npm run generate:api
src/app/api/schema.d.ts matches the API.
 client/src/app/api/schema.d.ts | 4 +++-
 1 file changed, 3 insertions(+), 1 deletion(-)
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Api/Endpoints/ExportEndpoints.cs src/Vitals.Api/Contracts/ExportContracts.cs client/src/app/api/schema.d.ts
git add tests/Vitals.Api.Tests/Vitals.Api.Tests.csproj tests/Vitals.Api.Tests/ExportEndpointsTests.cs
git commit -m "feat(api): exports document PDF and Word; the API's tests download both

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---
### Task 6: PDF and Word in the export dialog

Decision 23. The sample's PDF and Word plates, between HTML and Markdown; the Include sentences, the label's lines and
the sensitive notice say what each holds ("The file says so at the top and on every page" for a PDF); the image count
follows what each format places.

**Files:**
- Modify: `client/src/app/records/export.service.ts`, `client/src/app/records/export-dialog.ts`
- Test: `client/src/app/records/export-dialog.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/export-dialog.spec.ts`, replace:

~~~~ts
    expect([...dialog.querySelectorAll('.fcard')].map((c) => words(c.querySelector('.fcard__name')))).toEqual(['HTML .html', 'Markdown .md', 'JSON .json']);
~~~~

with:

~~~~ts
    expect([...dialog.querySelectorAll('.fcard')].map((c) => words(c.querySelector('.fcard__name')))).toEqual(['HTML .html', 'PDF .pdf', 'Word .docx', 'Markdown .md', 'JSON .json']);
~~~~

and replace:

~~~~ts
  it('names a Markdown export with attachments a zip, and JSON its envelope', async () => {
~~~~

with:

~~~~ts
  it('says what a PDF and a Word file hold, and that a PDF repeats the sensitive notice on every page', async () => {
    const { fixture, dialog } = await open((host) => (host.files = [...host.files, { ...file('flow.gif', true), contentType: 'image/gif' }]));

    dialog.querySelector<HTMLInputElement>('input[value="pdf"]')!.click();
    switchFor(dialog, 'inc-sens').click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.pdf');
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('Letter pages, with page numbers');
    expect(words(dialog.querySelector('.notice--sens p'))).toContain('The file says so at the top and on every page, and the audit log records it.');
    expect(lines(dialog)[1]).toBe('Sensitive notice At the top, and in the header of every page');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('The image on the page; 3 other files listed by name');
    expect(lines(dialog)).toContain('Attachments · 4 1 image on the page · 3 files listed by name');
    expect(words(goButton(dialog))).toBe('Download PDF');

    dialog.querySelector<HTMLInputElement>('input[value="docx"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__name'))).toBe('Harbor-HR-2026-10-06.docx');
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('Word headings, so the navigation pane works');
    expect(words(dialog.querySelector('.notice--sens p'))).toContain('The file says so at the top, and the audit log records it.');
    expect(lines(dialog)[1]).toBe('Sensitive notice At the top of the document');
    expect(words(dialog.querySelector('#inc-att-d'))).toBe('2 images in the document; 2 other files listed by name');
    expect(words(goButton(dialog))).toBe('Download Word');
  });

  it('names a Markdown export with attachments a zip, and JSON its envelope', async () => {
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/export-dialog.spec.ts 2>&1 | grep -E "^ +Tests |✗|×|FAIL" | head -4)
~~~~

Expected:

~~~~text
     × opens on HTML with everything but sensitive fields, and says what the file will hold 71ms
     × says what a PDF and a Word file hold, and that a PDF repeats the sensitive notice on every page 11ms
 FAIL  |vitals| src/app/records/export-dialog.spec.ts > the export dialog > opens on HTML with everything but sensitive fields, and says what the file will hold
 FAIL  |vitals| src/app/records/export-dialog.spec.ts > the export dialog > says what a PDF and a Word file hold, and that a PDF repeats the sensitive notice on every page
~~~~

- [ ] **Step 3: The formats and what each holds**

In `client/src/app/records/export.service.ts`, replace:

~~~~ts
/** The formats of 3a, as the API names them (Word and PDF follow in 3b). */
export type ExportFormat = 'html' | 'md' | 'json';
~~~~

with:

~~~~ts
/** The export formats, as the API names them. */
export type ExportFormat = 'html' | 'pdf' | 'docx' | 'md' | 'json';
~~~~

In `client/src/app/records/export-dialog.ts`, replace:

~~~~ts
  { value: 'html', label: 'HTML', good: 'Good for reading in any browser, offline, and printing.', what: 'One file, readable offline and printable' },
  { value: 'md', label: 'Markdown', good: 'Good for a wiki or a Git repository.', what: 'Plain text with headings' },
  { value: 'json', label: 'JSON', good: 'Good for scripts, and for importing later.', what: 'The record as stored, schema vitals.export/v1' },
];
~~~~

with:

~~~~ts
  { value: 'html', label: 'HTML', good: 'Good for reading in any browser, offline, and printing.', what: 'One file, readable offline and printable' },
  { value: 'pdf', label: 'PDF', good: 'Good for printing, binders and change tickets.', what: 'Letter pages, with page numbers' },
  { value: 'docx', label: 'Word', good: 'Good for handover documents people will edit.', what: 'Word headings, so the navigation pane works' },
  { value: 'md', label: 'Markdown', good: 'Good for a wiki or a Git repository.', what: 'Plain text with headings' },
  { value: 'json', label: 'JSON', good: 'Good for scripts, and for importing later.', what: 'The record as stored, schema vitals.export/v1' },
];

/** The image types PDF and Word show in place; HTML and Markdown show every image a browser shows inline. */
const PLACED: Partial<Record<ExportFormat, readonly string[]>> = {
  pdf: ['image/png', 'image/jpeg'],
  docx: ['image/png', 'image/jpeg', 'image/gif'],
};
~~~~

and replace:

~~~~ts
                    <p>Names, vault locations, owners and expiry dates go in; a secret’s value never does. The file says so at the top, and the audit log records it.</p>
~~~~

with:

~~~~ts
                    <p>Names, vault locations, owners and expiry dates go in; a secret’s value never does. The file says so at the top{{ format() === 'pdf' ? ' and on every page' : '' }}, and the audit log records it.</p>
~~~~

and replace:

~~~~ts
  private readonly images = computed(() => this.files().filter((f) => f.inline).length);
~~~~

with:

~~~~ts
  /** The images the chosen format shows in place (the API's ExportImages.ShowsInPlace); the rest are listed by name. */
  private readonly images = computed(() => {
    const types = PLACED[this.format()];
    return this.files().filter((f) => f.inline && (!types || types.includes(f.contentType))).length;
  });
~~~~

and replace:

~~~~ts
    switch (this.format()) {
      case 'md':
        return `${total === 1 ? 'The file' : `All ${total} files`} in an attachments folder, in a .zip with the .md`;
~~~~

with:

~~~~ts
    const where = { pdf: 'on the page', docx: 'in the document' }[this.format() as 'pdf' | 'docx'] ?? 'inside the file';
    switch (this.format()) {
      case 'md':
        return `${total === 1 ? 'The file' : `All ${total} files`} in an attachments folder, in a .zip with the .md`;
~~~~

and replace:

~~~~ts
          images > 0 ? `${images === 1 ? 'The image' : `${images} images`} inside the file` : null,
~~~~

with:

~~~~ts
          images > 0 ? `${images === 1 ? 'The image' : `${images} images`} ${where}` : null,
~~~~

and replace:

~~~~ts
        lines.push({ title: 'Sensitive notice', detail: this.format() === 'md' ? 'A quoted notice at the top' : 'At the top of the file', on: true, sensitive: true });
~~~~

with:

~~~~ts
        const notice = { md: 'A quoted notice at the top', pdf: 'At the top, and in the header of every page', docx: 'At the top of the document' }[this.format() as 'md' | 'pdf' | 'docx'] ?? 'At the top of the file';
        lines.push({ title: 'Sensitive notice', detail: notice, on: true, sensitive: true });
~~~~

and replace:

~~~~ts
    const attachmentLine = {
      html: [images > 0 ? `${count(images, 'image', 'images')} inside the file` : null, files.length - images > 0 ? `${count(files.length - images, 'file', 'files')} listed by name` : null].filter(Boolean).join(' · '),
~~~~

with:

~~~~ts
    const placed = (where: string) => [images > 0 ? `${count(images, 'image', 'images')} ${where}` : null, files.length - images > 0 ? `${count(files.length - images, 'file', 'files')} listed by name` : null].filter(Boolean).join(' · ');
    const attachmentLine = {
      html: placed('inside the file'),
      pdf: placed('on the page'),
      docx: placed('in the document'),
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  599 passed (599)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/src/app/records/export.service.ts client/src/app/records/export-dialog.ts client/src/app/records/export-dialog.spec.ts
git commit -m "feat(client): PDF and Word in the export dialog

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

### Task 7: Playwright downloads a PDF and a Word document of Harbor HR

Decision 24. Harbor HR exported as a PDF with sensitive fields, then as Word, from the dialog, and both files checked:
the PDF's title, pages, bookmarks and embedded fonts, the .docx's Title paragraph, notice, value slot and properties,
and no secret value in either.

**Files:**
- Modify: `client/e2e/exports.spec.ts`

- [ ] **Step 1: The test**

In `client/e2e/exports.spec.ts`, replace:

~~~~ts
import { readFileSync } from 'node:fs';
~~~~

with:

~~~~ts
import { readFileSync } from 'node:fs';
import { inflateRawSync } from 'node:zlib';
~~~~

and replace:

~~~~ts
for (const theme of ['Light', 'Dark'] as const) {
~~~~

with:

~~~~ts
/** The first entry of a .zip whose name matches (the local header's name, then its deflated or stored bytes), read with Node's zlib. */
function unzip(zip: Buffer, name: RegExp): string {
  for (let at = zip.indexOf('PK\x03\x04', 0, 'latin1'); at >= 0; at = zip.indexOf('PK\x03\x04', at + 4, 'latin1')) {
    const method = zip.readUInt16LE(at + 8);
    const size = zip.readUInt32LE(at + 18);
    const nameLength = zip.readUInt16LE(at + 26);
    const extra = zip.readUInt16LE(at + 28);
    if (name.test(zip.toString('utf8', at + 30, at + 30 + nameLength))) {
      const data = zip.subarray(at + 30 + nameLength + extra, at + 30 + nameLength + extra + size);
      return (method === 8 ? inflateRawSync(data) : data).toString('utf8');
    }
  }

  throw new Error(`${name} is not in the zip`);
}

/** A PDF's bookmark titles (PDFsharp writes them as UTF-16 hex strings, broken over lines when long). */
function bookmarks(pdf: string): string[] {
  return [...pdf.matchAll(/\/Title<FEFF([0-9A-F\s]+)>/g)].map((m) => Buffer.from(m[1]!.replace(/\s/g, ''), 'hex').swap16().toString('utf16le'));
}

test('export: Harbor HR as a PDF, with the sensitive notice on every page, and as a Word document', async ({ page }) => {
  await signIn(page);
  const dialog = await openExport(page);
  await dialog.getByRole('radio', { name: /PDF/ }).check();
  await dialog.getByRole('switch', { name: 'Sensitive fields' }).click();
  await expect(dialog.locator('.notice--sens p')).toContainText('The file says so at the top and on every page');
  await expect(dialog.locator('.xlabel__name')).toHaveText(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.pdf$/);

  const [pdfDownload] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download PDF' }).click()]);
  expect(pdfDownload.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.pdf$/);
  const pdf = readFileSync((await pdfDownload.path())!).toString('latin1');
  expect(pdf.startsWith('%PDF-')).toBe(true);
  expect(pdf).toContain('/Title(Harbor HR)');
  expect(pdf.match(/\/Type\s*\/Page\b/g)!.length).toBeGreaterThanOrEqual(5);
  expect(bookmarks(pdf)).toEqual(expect.arrayContaining(['01 Overview', '06 Certificates and secrets', '11 Attachments', 'Payroll export feed']));
  expect(pdf).toContain('/FontFile2');
  expect(pdf).not.toContain(SAMPLE_SECRET);
  await expect(dialog.getByRole('heading', { name: new RegExp(`^Downloaded ${pdfDownload.suggestedFilename().replace(/\./g, '\\.')} · \\d+ KB$`) })).toBeFocused();

  await dialog.getByRole('radio', { name: /Word/ }).check();
  const [wordDownload] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download Word' }).click()]);
  expect(wordDownload.suggestedFilename()).toMatch(/^Harbor-HR-\d{4}-\d{2}-\d{2}\.docx$/);
  const docx = readFileSync((await wordDownload.path())!);
  const body = unzip(docx, /^word\/document\.xml$/);
  expect(body).toMatch(/<w:pStyle w:val="Title" ?\/>(<w:keepNext ?\/>)?<\/w:pPr><w:r><w:t xml:space="preserve">Harbor HR<\/w:t>/);
  expect(body).toContain('Contains sensitive fields: secrets and certificates (metadata only)');
  expect(body).toContain('Value stored in VITALS');
  expect(body).not.toContain(SAMPLE_SECRET);
  expect(unzip(docx, /core-properties\/[0-9a-f]+\.psmdcp$/)).toContain('<dc:title>Harbor HR</dc:title>');
});

for (const theme of ['Light', 'Dark'] as const) {
~~~~

- [ ] **Step 2: Run the end-to-end tests**

With ports 5180 and 4200 free, run:

~~~~bash
(cd client && npm run e2e:install > /dev/null && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  68 passed
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add client/e2e/exports.spec.ts
git commit -m "test(e2e): Harbor HR exported as a PDF and as a Word document

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---
### Task 8: The README and the design log

Records Decisions 16 to 25 and says what exports now do.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README**

In `README.md`, replace:

~~~~markdown
Everyone who can read a system or component can export it, as one stand-alone HTML file, as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top. A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

with:

~~~~markdown
Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

and replace:

~~~~markdown
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"html"}' -OJ $B/records/$ID/export
~~~~

with:

~~~~markdown
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"html"}' -OJ $B/records/$ID/export
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf","includeSensitive":true}' -OJ $B/records/$ID/export
~~~~

and replace:

~~~~markdown
It reads the same offline, and prints with a running head, page numbers and, when it holds sensitive fields, a notice on every page. Its look is the approved sample `docs/design-samples/sub-project-3/exported-system.html`, in the default export theme (Direction A, Letter paper); times are in UTC.
~~~~

with:

~~~~markdown
It reads the same offline, and prints with a running head, page numbers and, when it holds sensitive fields, a notice on every page. Its look is the approved sample `docs/design-samples/sub-project-3/exported-system.html`, in the default export theme (Direction A, Letter paper); times are in UTC.

The PDF has the same printed look: a header from page 2 (the record and the organization), a footer with the export date, the theme's footer line and "Page x of y" on every page, the sensitive notice in every page's header when it applies, contents with page numbers and bookmarks, and the app's fonts embedded (TrueType files from the fonts' own releases, in `src/Vitals.Export/Fonts/`). It shows PNG and JPEG images. The Word document uses real heading styles (so the navigation pane and a table of contents work; Word asks to update the contents' page numbers when it opens the file), Word tables, numbered and bulleted lists and inline PNG, JPEG and GIF pictures; it names the app's fonts, and Word uses Arial Narrow, Arial and Consolas where they aren't installed.
~~~~

and replace:

~~~~markdown
| `src/Vitals.Export` | The export renderers (HTML, Markdown, JSON), the JSON export's schema, and the fonts HTML exports embed (SIL Open Font License, licences beside them). |
~~~~

with:

~~~~markdown
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON), the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
~~~~

and replace:

~~~~markdown
exports as HTML, Markdown and JSON), with axe accessibility checks in light and dark.
~~~~

with:

~~~~markdown
exports as HTML, PDF, Word, Markdown and JSON), with axe accessibility checks in light and dark.
~~~~

- [ ] **Step 2: The design log**

In `docs/design-log.md`, replace:

~~~~markdown
- The HTML golden files leave out the stylesheet, which has tests of its own.
- Field values of a type this build doesn't know are shown as their JSON.
~~~~

with:

~~~~markdown
- The HTML golden files leave out the stylesheet, which has tests of its own.
- Field values of a type this build doesn't know are shown as their JSON.

## 2026-10-07: Sub-project 3b (exports: Word and PDF)

**Word with the Open XML SDK, PDF with PDFsharp and MigraDoc, both from the export document.** `DocxRenderer` and `PdfRenderer` in `Vitals.Export` render the same document as HTML and Markdown, in the same order with the same headings, and take the export theme (organization, logo, accent, fonts, footer line, Letter or A4). Packages, pinned centrally: DocumentFormat.OpenXml 3.5.1 (MIT) and PDFsharp-MigraDoc 6.2.4 (MIT, with PDFsharp 6.2.4 and two Microsoft packages); PdfPig 0.1.16 (Apache-2.0) reads PDFs back in the tests only. *Why:* spec 3 sections 3b and 4; spec 1 section 9 chose the libraries.

**The PDF is the sample's printed page.** The theme's paper and the sample's margins; page 1 opens with the running head, the plate, the sensitive notice when it applies, and contents with page numbers; from page 2 a header with the record and the organization; every page a footer with "Exported … by …", the footer line and "Page x of y", and with sensitive fields the notice over an amber rule in its header. Sections, components, knowledge entries and cards are bookmarks. A heading keeps with what follows; a data table's header row repeats and a row never splits; plates, cards, entries and figures keep to a page when they fit. MigraDoc can't shade part of a line, so the section number plates are drawn after layout; it can't put a table in a cell, so a field holding a table is drawn under its label, and a table inside a cell becomes lines. Data table columns are sized as a browser would, from the text measured in the embedded fonts. *Why:* spec 3 sections 3b and 7a; the sample's print rules and mapping notes.

**Word follows the sample's mapping.** Title for the record (in the VITALS Plate table), Heading 1 for sections, Heading 2 for components, knowledge entries ("KB-0031" first) and certificates and secrets (the expiry tag a shaded run), Heading 3 for a component's parts; VITALS Fields and VITALS Table tables (the header row repeats, short rows never split), nested where a value holds a table; Word numbering for lists; inline pictures scaled to the text width with their alt text; the notice a shaded one-cell table at the top; a table-of-contents field written with its entries, which Word updates when it opens the file (it asks first); no header on page 1, the record and organization from page 2, "Page x of y" in the footer; the title, author, subject and company in the document properties. *Why:* spec 3 section 3b; the sample's mapping notes.

**The app's fonts as TrueType, from their own releases.** PDFsharp needs TTF or OTF and the app's `@fontsource` files are WOFF2, so eight faces come from jpt/barlow 1.422, uswds/public-sans v2.001 and evilmartians/mono v1.1.0 (SIL Open Font License 1.1, the licences already beside the WOFF2 files and now copied into every build's output), with their SHA-256 checked when fetched and by a test. A font resolver, set once for the process, maps each family's regular, semibold and bold to them (italics are slanted); PDFs embed the subsets they use, and a character a face lacks is drawn in Martian Mono or as "?". Word names the fonts, with Arial Narrow, Arial and Consolas as the alternates in its font table. *Why:* spec 3 sections 7a and 8.

**A value too long for a row flows under its label.** A table row never splits across pages (MigraDoc cuts off what doesn't fit; Word hides it in a row kept whole), so only short values (at most 800 characters and 16 lines, no picture or table) sit in a fields table, card, knowledge entry or the plate; a longer one follows under its label and runs over pages, and a data table with a cell over 1,200 characters is written as lines. *Why:* nothing in a record may be lost from a printed export.

**Images in Word and PDF.** Word places PNG, JPEG and GIF, PDF PNG and JPEG (all PDFsharp reads); the builder reads only those, within HTML's caps. A picture's size is read from its header first, and one over 10,000 pixels a side, 20 megapixels or 80 MB decoded is "See attachment …", as is one PDFsharp can't open, and a PDF's pictures may decode to 240 MB together, so a small file can't make the server decode gigabytes. *Why:* spec 3 section 5.

**Text and links stay inert.** Every piece of text is written as text (the Open XML SDK escapes it; characters XML can't hold are dropped); links are http, https or mailto only (external relationships in Word, URI links in the PDF); the .docx has no macros, external template, `altChunk` or fields but its contents, PAGE and NUMPAGES; the PDF has no script or launch actions. Long words get invisible break points in a PDF so they wrap inside their cell. *Why:* spec 3 section 5.

**The dialog offers all five formats** in the sample's order (HTML, PDF, Word, Markdown, JSON), and says what a PDF and a Word file hold: "Letter pages, with page numbers", "Word headings, so the navigation pane works", images "on the page" or "in the document", and for a PDF that the sensitive notice is on every page. *Why:* spec 3 section 3a; the approved dialog sample.

**Accepted for now (3b):**
- Word asks whether to update the document's fields when it opens an export (the contents' page numbers); a reader that doesn't update fields shows the contents without them.
- The .docx names its fonts rather than embedding them: without them installed, Word uses its substitutes and LibreOffice its own.
- A character outside the shipped fonts (Latin; Martian Mono also Cyrillic, arrows and check marks) is a "?" in a PDF: Greek, CJK and emoji among them.
- The PDFsharp package's `PdfSharp.WPFonts.dll` (Segoe WP font data, Microsoft's fonts) ships in the build output; VITALS never loads or embeds it.
- The PDF isn't tagged for screen readers.
- GIF and WebP aren't placed in a PDF, nor WebP in Word: they are listed by name.
- The PDF's plate and notice leave out the sample's small icons and the "In this file" lamps; the Word plate draws the lamps as characters.
- The .docx's core properties are in the part System.IO.Packaging names (`/package/services/metadata/core-properties/….psmdcp`), which Word and LibreOffice read.
- There are no golden files for Word or PDF: their bytes change with the packages; the tests read them instead.
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add README.md docs/design-log.md
git commit -m "docs: README covers Word and PDF exports; 3b decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>"
~~~~

---

## Sub-project 3b exit criteria

Run, with ports 5180 and 4200 free:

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
Passed!  - Failed:     0, Passed:   141, Skipped:     0, Total:   141
Passed!  - Failed:     0, Passed:   512, Skipped:     0, Total:   512
Passed!  - Failed:     0, Passed:   624, Skipped:     0, Total:   624
Passed!  - Failed:     0, Passed:   693, Skipped:     0, Total:   693
      Tests  599 passed (599)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  68 passed
```

- `dotnet build` reports 0 warnings (the NuGet audit included); Core 512, Data 624, Api 693 and Export 141 tests pass; the client's 599 unit tests pass, lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes 68 tests.
- Harbor HR is exported as a PDF and as a Word document in Playwright and both downloads are checked; the dialog meets WCAG 2.2 A and AA in light and dark with its five plates.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written (Decision 25), and Harbor HR's PDF, and its Word file as LibreOffice draws it with the fonts installed, were compared page by page with the approved sample printed by Chromium.
- [ ] `docs/design-log.md` has the 3b section (Task 8) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/3b-word-pdf` from main `9aaf010` (after 3a-2 merged as PR #27), the code base the plan expected. This plan is its own pull request.
- **Final counts:** Core 512, Data 624, Api 693, Export 141, with 0 warnings, including with no Node.js on the PATH. The client has 599 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 68 tests. All eight font files match their recorded SHA-256.
- **Divergences:** none in the plan's code. Commit trailers name the model that wrote each commit.
- **One addition after the plan:** `PdfSharp.WPFonts.dll` (Microsoft's Segoe WP font data) is left out of published output by an `ExcludeSegoeWPFonts` target, the safe default chosen while Michael decides. Only PDFsharp's sample and test helpers reference it. A published app without it, run on scratch data, exported Harbor HR as a 9-page PDF and as Word.
- **Reviews:** none, as Michael chose on 2026-10-05.
- **For Michael:** non-Latin text (Greek, CJK, emoji) shows "?" in PDFs; Word asks to update fields when an export opens (that fills in the contents page numbers).

## Next: 3c (the extras)

Sub-project 3b is complete with this plan. 3c adds the on-call one-pager, bulk export and the Export theme page (spec 3 §3c).

- **For 3c:**
  - The Export theme page stores a theme (`AppSettings`, key `ExportTheme`; the logo in the attachments store) and the endpoint reads it instead of `ExportTheme.Default`. Word and PDF already take every theme value: the organization (header, running head, notice, export record, Word's company), the logo (PNG or JPEG, in the running head), the accent (the class, the section numbers, the KB plates), the heading and body fonts (Barlow Condensed or Public Sans; PDF embeds the faces it uses), the footer line and Letter or A4. The dialog's PDF line says "Letter pages" until the theme's paper reaches the client.
  - The on-call summary (every format but JSON, so PDF and Word too) must fit one printed page: the PDF and Word renderers will need its layout (spec 3 §7a: caps, "and N more in VITALS"). The export dialog sample's on-call menu offers PDF ("One printed page, for the binder") and Word ("One page you can edit").
  - Bulk export renders each system in the chosen format, PDF and Word included; a PDF of Harbor HR takes well under a second, so a background job of every system stays reasonable.
- **Accepted in 3b** (in the design log): Word asks to update fields when it opens the file; the .docx names its fonts rather than embedding them; characters outside the shipped fonts are a "?" in a PDF; the PDF isn't tagged for screen readers; GIF and WebP aren't placed in a PDF, nor WebP in Word; the PDF's plate and notice leave out the sample's small icons and "In this file" lamps; the core properties part has System.IO.Packaging's own name; an export is still built in memory.
- **Carried from 3a:** see the "Next" of `docs/superpowers/plans/2026-10-06-sub-project-3a2-export-dialog.md` (nothing there changed in 3b but the 3b items).
