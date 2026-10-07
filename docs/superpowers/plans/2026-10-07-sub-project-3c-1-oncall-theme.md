# VITALS sub-project 3c-1: the on-call summary and the export theme. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** The first half of sub-project 3c (spec 3 section 3 "3c", sections 4 to 8), in two parts:
- **The export theme.** Administrators set how exported files look on an Export theme page with a live preview, reached from a new account menu on their name: the organization and a logo, the accent behind white text (checked for contrast), the heading and body fonts VITALS ships, a footer line and Letter or A4 paper. The theme is stored, and every HTML, PDF and Word export (and on-call summary) is made in it. The export dialog names the theme's paper.
- **The on-call summary.** One printed page for the binder or the wall, from the on-call panel's "Export on-call summary": who to call in order, the production URL and the servers, the three newest knowledge entries with their fixes, what expires within 30 days, and for a database server or a database where to connect and who needs it; as HTML, PDF, Word or Markdown, never JSON; its lists cut to fit the page, saying "and N more in VITALS".

Plan 3c-2 (`2026-10-07-sub-project-3c-2-bulk-export.md`) adds bulk export.

**Architecture:**
- **Core:** `ThemeRules` (the theme's limits, contrast and one-line rule, shared with the client by value); `OnCallSummary` and its parts (contacts, watched dates, problems, needing systems).
- **Data:** `ExportThemeService` (the `ExportTheme` setting, the logo in the attachments store, pending uploads, versioned saves; `AuditCapture` skips pending uploads); `OnCallBuilder` (the on-call panel's rules over the stored record, and its `Export` audit event).
- **Export:** `ExportLogos` (a logo's pixel and decode check); `OnCall/` (`OnCallPage` clips and caps to one PDF page; `OnCallPdf` with MigraDoc, `OnCallHtml` with `on-call.css`, `OnCallWord` with the Open XML SDK, `OnCallMarkdown`; `OnCallRenderer` picks the format); `PdfRuns` (font fallback shared with the record PDF); `PdfFonts.Layout`, the lock every PDFsharp layout holds.
- **API:** `ExportThemeEndpoints` (`GET`/`PUT settings/export-theme`, `PUT`/`GET settings/export-theme/logo`); `ExportEndpoints` gains `POST records/{id}/export/on-call` and makes every file in the stored theme; `SpaHosting` sends `export-preview.css` with `no-cache`.
- **Client:** `settings/` (the `ExportThemes` service and the Export theme page, guarded by `adminGuard` and the unsaved-changes guard), the shell's account menu, the on-call panel's format menu, the export dialog's paper; `export.css` built as the `export-preview` stylesheet for the preview.
- **No migration.**

**Tech Stack:** .NET 10, xUnit, Angular 22, Playwright, as in 3b. No new packages.

**Spec:** spec 3 (`docs/superpowers/specs/2026-10-06-vitals-exports-design.md`) §3 "3c", §4, §5, §6, §7a, §8. **Approved samples:** `docs/design-samples/sub-project-3/on-call-summary.html` (the page, on screen and printed), `export-theme.html` (the page, its preview, the account menu) and `export-dialog.html` (the on-call menu; the dialog's paper). **Earlier plans:** `docs/superpowers/plans/2026-10-07-sub-project-3b-word-pdf.md` ("Next: 3c") and the 3a plans it points to.

**Out of scope here:** bulk export (plan 3c-2). Search is sub-project 4.

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| An on-call one-pager with the on-call panel's content: who to call, the production URL and servers, the three newest knowledge entries, what has expired or expires within 30 days, for a database server the systems that need it; every format but JSON; "Export on-call summary" on the on-call panel; never sensitive fields beyond the expiry list (spec 3 §3c) | Tasks 5 to 10, Decisions 32 to 36 |
| The summary caps contacts, servers and problems so it always fits one printed page, says "and N more in VITALS", and shows each problem's fix (spec 3 §7a) | Tasks 6 to 8, Decision 33 |
| The export theme: organization, logo (PNG or JPEG, up to 1 MB, stored like an attachment), accent (the dark fill behind white text, default `#111B27`, checked for contrast; amber and red can't be themed), heading and body fonts from the ones VITALS ships, footer line, Letter or A4; a page with a live preview; applied by HTML, PDF and Word (spec 3 §3c, §7a) | Tasks 1 to 3, Decisions 26 to 29 |
| `GET settings/export-theme` for Readers, `PUT settings/export-theme` and `PUT settings/export-theme/logo` for Administrators; `POST records/{id}/export/on-call` for Readers (spec 3 §4) | Tasks 2 and 9, Decisions 28 and 36 |
| The Export theme page is reached from a new account menu on the user's name, Administrators only (spec 3 §7a) | Task 4, Decision 30 |
| The theme is stored in `AppSettings` (`ExportTheme`) and the logo in the attachments store; the dialog's "Letter pages" follows the theme's paper (3b "Next") | Tasks 1, 2 and 4, Decisions 26 and 31 |
| Errors: 404, 400 at the field, a render failure logged and a 500 (spec 3 §5) | Tasks 2 and 9 |
| Secret values never reach the exporter; a test seeds a secret value and checks no format of the on-call summary has it (spec 3 §5, §6) | Tasks 5, 6, 7, 8 and 9 |
| Tests at every level; a one-page check for the on-call PDF; the theme applied in each format; axe on the theme page in light and dark; Playwright downloads an on-call summary and sees a theme change in an export (spec 3 §6; the 3c brief) | Every task; Playwright in Task 11 |
| An independent review of the plan and code, with a security lens on the theme's inputs and the on-call summary (the 3c brief) | Done while the plan was written; its findings are folded in (Decision 38) |
| Exit criteria are the plan's own checks (Michael, 2026-10-05) | "Sub-project 3c-1 exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Numbered on from plan 3b (Decisions 16 to 25). Task 12 records Decisions 26 to 38 in `docs/design-log.md`.

**The export theme**

26. **Stored as a setting, the logo as a file no record owns.** The theme is the `AppSettings` row `ExportTheme` (JSON), versioned like the other settings: a save names the version it read, and a stale one is a 409 carrying `currentVersion`. The logo is a file in the attachments store under its generated name, which is also the logo's id. An upload waits, under its own key (`ExportThemeLogoUpload:{id}`, never audited), until a save names it, as the sample says ("Save the theme to use it"); a save settles every upload it has seen and deletes the files nothing uses any more, never one an attachment owns. Saves of the theme are audited as setting changes. A stored part that breaks a rule reads as its default, part by part; a logo whose file can't be read is logged and left out, and exports go on.
27. **What a theme may hold** (`ThemeRules`, in Core so the API and the client share the numbers): an organization of at most 80 characters and a footer line of at most 120, each one line of visible text (no line breaks, control or format characters such as bidirectional overrides and zero-width spaces, noncharacters or half surrogate pairs); an accent `#RRGGBB` on which white text has 4.5:1 or more (WCAG 2.2 AA; the ratio is shown rounded down, so 4.46 never reads "4.5:1"); Barlow Condensed or Public Sans for headings and for body text; Letter or A4; a PNG or JPEG logo of at most 1 MB and 2,000 pixels a side that PDFsharp can decode. Every renderer still makes the theme safe again before it uses it.
28. **Four theme endpoints.** `GET settings/export-theme` (everyone who can read: the export dialog's paper, the page), `PUT settings/export-theme` and `PUT settings/export-theme/logo` (Administrators; one multipart part named `file`, a 413 over 1 MB and its framing), and an addition to spec 3's table, `GET settings/export-theme/logo` (everyone who can read: the saved logo, inline, never sniffed, sandboxed, never cached; 404 when there is none), so the page shows the saved logo without carrying it in every read of the theme. Every export endpoint makes its file in the stored theme (`ExportThemeEndpoints.ForRendering`).
29. **The Export theme page** follows the approved sample: the organization and the logo, the accent with its contrast checked as it is typed (and again before saving), the fonts as specimen plates, the footer line, and a live preview of Harbor HR's first page drawn with the export's own stylesheet (`src/Vitals.Export/Html/export.css`, built unhashed as the `export-preview` stylesheet, linked when the page first opens, and sent by the API with `no-cache`). Spec 3 puts the paper in the theme but the sample has no control for it, so a fifth section, "Paper", offers Letter and A4 as plates like the fonts. A logo is uploaded when it is chosen and used when the theme is saved; SVG, other types and files over 1 MB are refused before they are sent, and Save waits while one uploads. Unsaved changes are protected as an edit page's are (spec 2): leaving or signing out asks with the edit page's "Leave without saving?", and closing the tab lets the browser ask.
30. **An account menu for Administrators** (spec 3 section 7a): an Administrator's name in the top bar opens a menu (Administration: Export theme; Sign out), as the theme sample shows; everyone else keeps the Sign out button the export dialog sample shows. The initial bundle's warning budget rises from 500 kB to 550 kB: the menu and the settings stylesheet (global, so the shell stays within its component style budget) bring the initial bundle to about 508 kB (117 kB transferred).
31. **The export dialog names the theme's paper** ("A4 pages, with page numbers"), reading the theme once (3b's "Next").

**The on-call summary**

32. **Built with the on-call panel's rules** (`OnCallBuilder`, from the stored record): the first Production server with a web address; the support contacts, or a component's system's, saying so; the three newest knowledge entries with their solutions as one run of text; the certificates and secrets that have expired or expire within 30 days, or else the next one (none on an archived record); and for a database server or a database where to connect (a database's system's generic host name, whatever the system's template, as the record page shows it; a port is a number or text) and the systems that need it, from the databases' "depends on" links. The servers are the export's own table. Days are counted from today's date in UTC, as a record's export counts them. It never reads a secret's value.
33. **The PDF always fits one printed page.** `OnCallPage` clips every text to a length a page holds and caps the lists at the sample's five contacts, eight servers and three problems (and four watched dates and five needing systems); while the PDF of that is longer than a page on the theme's paper in its fonts, the caps and the fixes' length come down a step at a time, and the last two of the nine steps also halve every text but a phone number. A word wider than its room gets a break point after every character, so it wraps at the edge instead of running off the page; words that fit are never broken. The tests lay out the longest summary there can be, with spaces and as unbroken words, with a logo and the longest organization and footer, on both papers in both fonts: one page, nothing past the margin, and a step to spare. Every format renders the same page and says "and N more in VITALS" under a list it cut; one page is guaranteed for the PDF only (Word lays the same page out itself, and no test counts the HTML's printed pages).
34. **PDF layout runs one at a time.** PDFsharp's font caches aren't safe across threads: two exports made at once came out laid out differently (it showed as 3b's PDF tests failing now and then once more tests ran in parallel). Everything that lays out or measures text with PDFsharp, or decodes a logo with it, holds one lock (`PdfFonts.Layout`), and a test makes 24 summaries at once and checks them against one made alone.
35. **Four formats in the sample's look.** PDF (MigraDoc tables; tags, class squares and KB plates as shaded paragraphs; the sample's margins of 10 and 13 mm; who exported it and "Check VITALS for anything newer" in the foot), HTML (the sample's markup and `on-call.css` after the export's stylesheet), Word (tables a person can edit, shaded runs, no fields, so Word never asks to update any) and Markdown; JSON is refused. Files are named `Harbor-HR-on-call-2026-10-07.pdf`.
36. **`POST records/{id}/export/on-call`** (everyone who can read): `{ "format" }`, any other member a 400 at its name, made in the stored theme, sent as an attachment never cached, audited as an `Export` with `"summary": "on-call"`. It shares one path with the record export for making, logging, auditing and sending a file, so the two can't drift apart. The on-call panel's "Export on-call summary" opens the sample's menu of four formats; the file downloads and a toast names it.
37. **Links are checked again where they are written.** HTML and Markdown exports write a link only when its address is http, https or mailto, as Word and PDF already did, whatever the export document holds. They write the address as the record has it (escaped), not the checked form, which would add slashes and change 3a's files.
38. **An independent review** read the plan and its code while it was written, with a security lens on the theme's inputs, the logo and the generated documents; its findings are folded into the tasks (among them the stricter one-line rule, the logo's pixel and decode checks, the leave guard, the unbroken-word wrapping and the PDF lock).

## Conventions for every task

- Start from `main` after PR #28 merged (`2483811`, Word and PDF), on a new branch: `git fetch origin && git switch -c feature/3c-1-oncall-theme origin/main`. This plan is its own pull request; plan 3c-2 follows it.
- Commit both plans first, as 3b did: `git add docs/superpowers/plans/2026-10-07-sub-project-3c-1-oncall-theme.md docs/superpowers/plans/2026-10-07-sub-project-3c-2-bulk-export.md && git commit -m "docs(plan): sub-project 3c, the on-call summary, the export theme and bulk export"` (with the trailer), so each plan's pointer to the other is on `main` with it. "Status at merge" is filled in by the last commit.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH` (README, "Getting started"). Commit trailers name the model that wrote the commit.
- `dotnet build` and `dotnet test` never need Node.js; regenerating the client's types (Tasks 2 and 9), the client's tests (Tasks 3, 4 and 10) and Playwright (Task 11) do, after `npm ci` in `client/`.
- A test file that doesn't compile fails the whole build, so a task's "see them fail" step shows the first compile errors.
- Playwright needs ports 5180 and 4200 free: stop any `dotnet run` of your own first.
- **Counts at the start:** Core 512, Data 624, Api 693, Export 141 tests; the client 599; Playwright 68. The expected outputs below show each task's counts.

## File map (created or changed in this plan)

```
src/Vitals.Core/Export/ThemeRules.cs, OnCallSummary.cs (new)          the theme's rules; the on-call summary
src/Vitals.Core/Fields/Types/ContactFieldType.cs                      Reach and IsInternal shared with the summary
src/Vitals.Data/Settings/ExportThemeService.cs (new)                  the stored theme and its logo
src/Vitals.Data/Export/OnCallBuilder.cs (new)                         the on-call panel's rules over the record
src/Vitals.Data/Audit/AuditCapture.cs, Versions.cs,                   pending logo uploads not audited; the theme's
  ServiceCollectionExtensions.cs                                      version; the new services
src/Vitals.Export/ExportTheme.cs                                      ExportLogos (pixel size, decoding)
src/Vitals.Export/OnCall/*.cs (new)                                   page, PDF, HTML, Word, Markdown, renderer, text
src/Vitals.Export/Html/on-call.css (new), HtmlRenderer.cs, HtmlStyles.cs
src/Vitals.Export/Markdown/MarkdownRenderer.cs, MarkdownText.cs
src/Vitals.Export/Pdf/PdfRuns.cs (new), PdfRenderer.cs, PdfFonts.cs   shared font fallback; the layout lock
src/Vitals.Export/Word/DocxRenderer.cs, TableWidths.cs, Vitals.Export.csproj
src/Vitals.Api/Endpoints/ExportThemeEndpoints.cs (new), ExportEndpoints.cs, Program.cs
src/Vitals.Api/Contracts/ExportThemeContracts.cs (new), ExportContracts.cs
src/Vitals.Api/Hosting/SpaHosting.cs                                  export-preview.css never cached
client/src/app/settings/export-theme.service.ts, export-theme-page.ts (new)
client/src/app/shell/shell.ts, app.routes.ts, auth/auth.guard.ts     the account menu; the route; adminGuard
client/src/app/records/export-dialog.ts, export.service.ts, on-call.ts
client/src/styles/settings.css (new), exports.css, tokens.css, styles.css; client/src/app/shared/icon.ts
client/angular.json                                                   export-preview stylesheet; the initial budget
client/src/app/api/schema.d.ts                                        regenerated
client/e2e/on-call.spec.ts, theme.spec.ts (new), reading.spec.ts
README.md, docs/design-log.md
tests/…                                                               the tests of each task, golden files
```

---

### Task 1: The theme's rules and its storage

Decisions 26 and 27. `ThemeRules` holds the limits every layer checks (lengths, the one-line rule, the accent's
contrast with white text, the fonts, the papers, the logo's size and types). `ExportThemeService` reads and saves the
`ExportTheme` setting against its version, keeps an uploaded logo waiting under its own key until a save names it, and
deletes the files no save uses; the audit log records the theme's saves but never the waiting uploads.

**Files:**
- Create: `src/Vitals.Core/Export/ThemeRules.cs`, `src/Vitals.Data/Settings/ExportThemeService.cs`, `tests/Vitals.Core.Tests/Export/ThemeRulesTests.cs`, `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`
- Modify: `src/Vitals.Data/Audit/AuditCapture.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`, `src/Vitals.Data/Versions.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Export/ThemeRulesTests.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>What an export theme may hold (sub-project 3 spec 3c and 7a).</summary>
public class ThemeRulesTests
{
    [Theory]
    [InlineData("#111B27", "17.3:1")]
    [InlineData("#17406e", "10.5:1")]
    [InlineData("#1D4E89", "8.3:1")]
    [InlineData("#1F7A5A", "5.2:1")]
    [InlineData("#767676", "4.5:1")]
    [InlineData("#777777", "4.4:1")]
    [InlineData("#F2A900", "2.0:1")]
    [InlineData("#FFFFFF", "1.0:1")]
    [InlineData("#000000", "21.0:1")]
    public void The_contrast_of_white_text_is_wcags_rounded_down(string accent, string text) =>
        Assert.Equal(text, ThemeRules.RatioText(ThemeRules.ContrastWithWhite(accent)!.Value));

    [Theory]
    [InlineData("#767676", true)]
    [InlineData("#777777", false)]
    [InlineData("#F2A900", false)]
    public void White_text_needs_4_5_to_1(string accent, bool readable) =>
        Assert.Equal(readable, ThemeRules.ContrastWithWhite(accent) >= ThemeRules.MinContrast);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("111B27")]
    [InlineData("#111B2")]
    [InlineData("#111B27 ")]
    [InlineData("#GGGGGG")]
    [InlineData("red")]
    [InlineData("#111B27; } body { display: none")]
    public void Only_hash_and_six_hex_digits_is_a_colour(string? value)
    {
        Assert.False(ThemeRules.IsColour(value));
        Assert.Null(ThemeRules.ContrastWithWhite(value));
    }

    [Fact]
    public void The_fonts_papers_and_logo_types_are_the_shipped_ones()
    {
        Assert.Equal(["Barlow Condensed", "Public Sans"], ThemeRules.Fonts);
        Assert.Equal(["letter", "a4"], ThemeRules.Papers);
        Assert.Equal(["png", "jpg", "jpeg"], ThemeRules.LogoExtensions);
        Assert.Equal((80, 120, 1024 * 1024L, 2000), (ThemeRules.MaxOrganizationLength, ThemeRules.MaxFooterLength, ThemeRules.MaxLogoBytes, ThemeRules.MaxLogoSide));
    }

    [Theory]
    [InlineData("Riverton County IT · Internal use", true)]
    [InlineData("Ríverton Ñ 🏛 IT", true)]
    [InlineData("Two\nlines", false)]
    [InlineData("A tab\there", false)]
    [InlineData("Line\u2028separator", false)]
    [InlineData("Paragraph\u2029separator", false)]
    [InlineData("Riverton \u202Eti ytnuoC", false)]
    [InlineData("Zero\u200Bwidth", false)]
    [InlineData("Non\uFFFEcharacter", false)]
    public void A_theme_line_is_one_line_of_visible_text(string text, bool oneLine) => Assert.Equal(oneLine, ThemeRules.IsOneLine(text));

    [Fact]
    public void Half_a_surrogate_pair_is_not_text() => Assert.False(ThemeRules.IsOneLine("Half " + '\uD83C' + " pair"));
}
~~~~

Create `tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs`:

~~~~csharp
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Settings;

/// <summary>The export theme (sub-project 3 spec 3c and 7a): stored in AppSettings, the logo in the attachments store.</summary>
public sealed class ExportThemeServiceTests : IDisposable
{
    /// <summary>A PNG's signature and the start of its header: enough for the signature check.</summary>
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 0x4A, 0x46, 0x49, 0x46];

    private static readonly ExportThemeInput Riverton = new("  Riverton County IT ", null, "#17406e", "Barlow Condensed", "public sans", "Riverton County IT · Internal use", "A4");

    private readonly TestDatabase _database = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"vitals-theme-test-{Guid.CreateVersion7():N}");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new("Marcus Lee");
    private readonly TestLogger<ExportThemeService> _log = new();

    public void Dispose()
    {
        _database.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private ExportThemeService Service(VitalsDbContext db) =>
        new(db, new DiskAttachmentStore(Options.Create(new StorageOptions { AttachmentsPath = _root })), _clock, _user, _log);

    private async Task<T> RunAsync<T>(Func<ExportThemeService, Task<T>> action)
    {
        await using var db = Context();
        return await action(Service(db));
    }

    private string[] Files() => Directory.Exists(_root) ? [.. Directory.GetFiles(_root).Select(Path.GetFileName).OfType<string>()] : [];

    private async Task<ExportThemeLogo> UploadAsync(string name = "riverton-county-logo.png", byte[]? content = null)
    {
        var uploaded = await RunAsync(s => s.UploadLogoAsync(name, new MemoryStream(content ?? Png)));
        Assert.True(uploaded.IsOk, string.Join(" ", uploaded.Errors.Select(e => e.Message)));
        return uploaded.Value;
    }

    private async Task<ExportThemeSnapshot> SaveAsync(ExportThemeInput input, long version = 0)
    {
        var saved = await RunAsync(s => s.UpdateAsync(input, version));
        Assert.True(saved.IsOk, string.Join(" ", saved.Errors.Select(e => $"{e.Path}: {e.Message}")) + saved.Message);
        return saved.Value;
    }

    [Fact]
    public async Task Without_a_saved_theme_exports_use_direction_a_on_letter_paper()
    {
        var snapshot = await RunAsync(s => s.GetAsync());
        var loaded = await RunAsync(s => s.LoadAsync());

        Assert.Equal(new ExportThemeSnapshot(new ExportThemeValues(null, null, "#111B27", "Barlow Condensed", "Public Sans", null, "letter"), 0), snapshot);
        Assert.Equal((ExportThemeValues.Default, null), (loaded.Theme, loaded.LogoContent));
        Assert.Equal(ExportThemeService.NoLogoMessage, await RunAsync(async s => (await s.OpenLogoAsync()).Message));
    }

    [Fact]
    public async Task A_save_is_stored_as_json_tidied_versioned_and_audited_as_a_setting()
    {
        var saved = await SaveAsync(Riverton);

        Assert.Equal(new ExportThemeSnapshot(new ExportThemeValues("Riverton County IT", null, "#17406E", "Barlow Condensed", "Public Sans", "Riverton County IT · Internal use", "a4"), 1), saved);
        Assert.Equal(saved, await RunAsync(s => s.GetAsync()));
        await using var db = Context();
        var row = await db.AppSettings.SingleAsync(s => s.Key == ExportThemeService.ThemeKey);
        var stored = JsonNode.Parse("""{"organizationName":"Riverton County IT","accent":"#17406E","headingFont":"Barlow Condensed","bodyFont":"Public Sans","footerLine":"Riverton County IT · Internal use","paper":"a4","logo":null}""");
        Assert.True(JsonNode.DeepEquals(stored, JsonNode.Parse(row.Value)), row.Value);
        var audit = await db.AuditEvents.SingleAsync(e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == ExportThemeService.ThemeKey);
        Assert.Equal((AuditAction.Create, "Marcus Lee"), (audit.Action, audit.UserName));
    }

    public static TheoryData<ExportThemeInput, string, string> BadThemes() => new()
    {
        { Riverton with { OrganizationName = new string('x', 81) }, "organizationName", "Use at most 80 characters." },
        { Riverton with { OrganizationName = "Riverton\nCounty" }, "organizationName", "Use one line of plain text, without line breaks or invisible characters." },
        { Riverton with { FooterLine = "Internal \u202Eesu" }, "footerLine", "Use one line of plain text, without line breaks or invisible characters." },
        { Riverton with { FooterLine = new string('x', 121) }, "footerLine", "Use at most 120 characters." },
        { Riverton with { Accent = null }, "accent", "Use # and six hex digits, for example #1D4E89." },
        { Riverton with { Accent = "#111B27; } body { display: none }" }, "accent", "Use # and six hex digits, for example #1D4E89." },
        { Riverton with { Accent = "#F2A900" }, "accent", "White text on #F2A900 is 2.0:1. It needs 4.5:1 or more; pick a darker colour." },
        { Riverton with { HeadingFont = "Comic Sans MS" }, "headingFont", "Choose Barlow Condensed or Public Sans." },
        { Riverton with { BodyFont = null }, "bodyFont", "Choose Barlow Condensed or Public Sans." },
        { Riverton with { Paper = "legal" }, "paper", "Choose letter or a4." },
        { Riverton with { LogoId = Guid.CreateVersion7() }, "logoId", "This logo is no longer waiting to be saved. Upload it again." },
    };

    [Theory]
    [MemberData(nameof(BadThemes))]
    public async Task A_theme_that_breaks_a_rule_is_refused_at_the_field(ExportThemeInput input, string path, string message)
    {
        var result = await RunAsync(s => s.UpdateAsync(input, 0));

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
        await using var db = Context();
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task A_save_from_an_old_version_is_a_conflict_and_changes_nothing()
    {
        await SaveAsync(Riverton);

        var stale = await RunAsync(s => s.UpdateAsync(Riverton with { Accent = "#1D4E89" }, 0));

        Assert.Equal((OperationStatus.Conflict, 1L), (stale.Status, stale.CurrentVersion));
        Assert.Equal("#17406E", (await RunAsync(s => s.GetAsync())).Theme.Accent);
    }

    [Fact]
    public async Task An_uploaded_logo_waits_for_a_save_then_is_the_themes()
    {
        var logo = await UploadAsync();

        Assert.Equal(new ExportThemeLogo(logo.Id, "riverton-county-logo.png", "image/png", 16, TestData.Now, "Marcus Lee"), logo);
        Assert.Null((await RunAsync(s => s.GetAsync())).Theme.Logo);
        Assert.Single(Files());

        var saved = await SaveAsync(Riverton with { LogoId = logo.Id });
        var loaded = await RunAsync(s => s.LoadAsync());

        Assert.Equal(logo, saved.Theme.Logo);
        Assert.Equal(Png, loaded.LogoContent);
        await using (var opened = await RunAsync(async s => (await s.OpenLogoAsync()).Value!.Content))
        {
            using var copy = new MemoryStream();
            await opened.CopyToAsync(copy);
            Assert.Equal(Png, copy.ToArray());
        }

        await using var db = Context();
        Assert.False(await db.AppSettings.AnyAsync(s => s.Key.StartsWith(ExportThemeService.LogoUploadPrefix)));
        Assert.Equal(logo, (await SaveAsync(Riverton with { LogoId = logo.Id, FooterLine = null }, 1)).Theme.Logo);
        Assert.Equal(logo.Id.ToString("N"), Assert.Single(Files()));
    }

    [Fact]
    public async Task A_save_deletes_the_logo_it_replaces_and_the_uploads_it_did_not_use()
    {
        var first = await UploadAsync();
        await SaveAsync(Riverton with { LogoId = first.Id });

        var second = await UploadAsync("riverton.jpg", Jpeg);
        var third = await UploadAsync("riverton.jpeg", Jpeg);
        Assert.Equal(3, Files().Length);

        var saved = await SaveAsync(Riverton with { LogoId = third.Id }, 1);

        Assert.Equal(third.Id.ToString("N"), Assert.Single(Files()));
        Assert.Equal((third.Id, "riverton.jpeg", "image/jpeg"), (saved.Theme.Logo!.Id, saved.Theme.Logo.FileName, saved.Theme.Logo.ContentType));
        Assert.Equal("This logo is no longer waiting to be saved. Upload it again.", Assert.Single((await RunAsync(s => s.UpdateAsync(Riverton with { LogoId = second.Id }, 2))).Errors).Message);

        await UploadAsync();
        await SaveAsync(Riverton with { LogoId = null }, 2);
        Assert.Empty(Files());
        Assert.Null((await RunAsync(s => s.LoadAsync())).Theme.Logo);
    }

    [Fact]
    public async Task An_upload_is_not_audited_and_the_save_that_uses_it_records_the_logo_but_not_its_storage()
    {
        var logo = await UploadAsync();
        await SaveAsync(Riverton with { LogoId = logo.Id });

        await using var db = Context();
        var events = await db.AuditEvents.Where(e => e.EntityType == AuditEntityTypes.Setting).ToListAsync();
        var theme = Assert.Single(events);
        Assert.Equal(ExportThemeService.ThemeKey, theme.EntityId);
        var stored = JsonNode.Parse(theme.Changes)!["value"]!["new"]!.GetValue<string>();
        Assert.Contains(logo.Id.ToString(), stored, StringComparison.Ordinal);
        Assert.DoesNotContain("storagePath", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("sha256", stored, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_stored_theme_never_deletes_an_attachments_file()
    {
        var path = Guid.CreateVersion7().ToString("N");
        Directory.CreateDirectory(_root);
        await File.WriteAllBytesAsync(Path.Combine(_root, path), Png);
        await using (var db = Context())
        {
            var template = TestData.Template();
            db.Templates.Add(template);
            db.TemplateVersions.Add(TestData.Version(template));
            var system = TestData.System(template);
            db.Records.Add(system);
            db.Attachments.Add(new AttachmentEntity { RecordId = system.Id, FileName = "diagram.png", ContentType = "image/png", SizeBytes = Png.Length, Sha256 = "x", StoragePath = path, UploadedAt = TestData.Now, UploadedBy = "Test" });
            db.AppSettings.Add(new AppSettingEntity
            {
                Key = ExportThemeService.ThemeKey,
                Value = new JsonObject { ["accent"] = "#111B27", ["logo"] = new JsonObject { ["id"] = Guid.ParseExact(path, "N"), ["fileName"] = "diagram.png", ["contentType"] = "image/png", ["sizeBytes"] = Png.Length } }.ToJsonString(),
            });
            await db.SaveChangesAsync();
        }

        await SaveAsync(Riverton with { LogoId = null });

        Assert.Equal(path, Assert.Single(Files()));
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("was not deleted", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("riverton-logo.svg", "<svg/>", "riverton-logo.svg is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that.")]
    [InlineData("riverton.gif", "GIF89a", "riverton.gif isn't a PNG or JPEG. Save it as PNG or JPEG and upload that.")]
    [InlineData("riverton.png", "", "The file is empty.")]
    [InlineData("riverton.png", "GIF89a", "riverton.png's content isn't a PNG image.")]
    [InlineData("riverton.jpg", "GIF89a", "riverton.jpg's content isn't a JPEG image.")]
    [InlineData(" ", "x", "The file needs a name.")]
    public async Task Only_a_png_or_jpeg_is_a_logo_and_nothing_refused_is_kept(string name, string content, string message)
    {
        var result = await RunAsync(s => s.UploadLogoAsync(name, new MemoryStream(System.Text.Encoding.ASCII.GetBytes(content))));

        Assert.Equal(new FieldError("file", message), Assert.Single(result.Errors));
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_picture_the_check_refuses_is_not_kept()
    {
        var checkedWith = (Bytes: (byte[]?)null, Type: (string?)null);

        var result = await RunAsync(s => s.UploadLogoAsync("riverton.png", new MemoryStream(Png), (bytes, type) =>
        {
            checkedWith = (bytes, type);
            return "The logo is 9,000 × 2,000 pixels.";
        }));

        Assert.Equal(new FieldError("file", "The logo is 9,000 × 2,000 pixels."), Assert.Single(result.Errors));
        Assert.Equal(Png, checkedWith.Bytes);
        Assert.Equal("image/png", checkedWith.Type);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_logo_over_1_mb_is_refused_and_not_kept()
    {
        var large = new byte[(1024 * 1024) + 1];
        Png.CopyTo(large, 0);

        var result = await RunAsync(s => s.UploadLogoAsync("riverton.png", new MemoryStream(large)));

        Assert.Equal("The logo is larger than 1 MB. Save a smaller copy, about 600 px wide, and upload that.", Assert.Single(result.Errors).Message);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task A_stored_theme_that_breaks_the_rules_reads_as_the_defaults_part_by_part()
    {
        await using (var db = Context())
        {
            db.AppSettings.Add(new AppSettingEntity
            {
                Key = ExportThemeService.ThemeKey,
                Value = new JsonObject
                {
                    ["organizationName"] = "Riverton\nCounty",
                    ["accent"] = "#F2A900",
                    ["headingFont"] = "Public Sans",
                    ["bodyFont"] = "Wingdings",
                    ["footerLine"] = "Internal use",
                    ["paper"] = "legal",
                    ["logo"] = new JsonObject { ["id"] = Guid.CreateVersion7(), ["fileName"] = "../../etc/passwd\r\n.png", ["contentType"] = "image/png", ["sizeBytes"] = 16 },
                }.ToJsonString(),
            });
            await db.SaveChangesAsync();
        }

        var theme = (await RunAsync(s => s.GetAsync())).Theme;

        Assert.Equal(new ExportThemeValues(null, null, "#111B27", "Public Sans", "Public Sans", "Internal use", "letter"), theme);
    }

    [Fact]
    public async Task A_logo_whose_file_has_gone_is_logged_and_left_out_of_exports()
    {
        var logo = await UploadAsync();
        await SaveAsync(Riverton with { LogoId = logo.Id });
        File.Delete(Path.Combine(_root, Assert.Single(Files())));

        var loaded = await RunAsync(s => s.LoadAsync());
        var opened = await RunAsync(s => s.OpenLogoAsync());

        Assert.Equal((null, null), (loaded.Theme.Logo, loaded.LogoContent));
        Assert.Equal((OperationStatus.NotFound, ExportThemeService.LogoMissingMessage), (opened.Status, opened.Message));
        Assert.Equal(2, _log.Entries.Count(e => e.Level == LogLevel.Error && e.Message.Contains("missing from storage", StringComparison.Ordinal)));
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
error CS0103: The name 'ThemeRules' does not exist in the current context 
error CS0246: The type or namespace name 'ExportThemeInput' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ExportThemeLogo' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'ExportThemeService' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The rules, the service, and pending uploads left out of the audit**

Create `src/Vitals.Core/Export/ThemeRules.cs`:

~~~~csharp
using System.Globalization;
using System.Text.RegularExpressions;

namespace Vitals.Core.Export;

/// <summary>
/// What an export theme may hold (sub-project 3 spec 3c and 7a): an organization name and a footer line of one line each,
/// an accent that white text is readable on (WCAG 2.2 AA, 4.5:1 or more), heading and body fonts from those VITALS ships,
/// Letter or A4 paper, and a PNG or JPEG logo of at most 1 MB. The API and the Export theme page check the same rules.
/// </summary>
public static partial class ThemeRules
{
    public const int MaxOrganizationLength = 80;

    public const int MaxFooterLength = 120;

    /// <summary>The contrast white text needs on the accent (WCAG 2.2 AA for normal text).</summary>
    public const double MinContrast = 4.5;

    public const long MaxLogoBytes = 1024 * 1024;

    /// <summary>
    /// A logo wider or taller than this many pixels is refused: it is printed about 7 mm high, and a larger one would only
    /// cost memory wherever it is decoded (16 MB at most).
    /// </summary>
    public const int MaxLogoSide = 2000;

    public const string DefaultAccent = "#111B27";

    public const string BarlowCondensed = "Barlow Condensed";

    public const string PublicSans = "Public Sans";

    public const string Letter = "letter";

    public const string A4 = "a4";

    /// <summary>The families a theme may choose for headings and body text.</summary>
    public static IReadOnlyList<string> Fonts { get; } = [BarlowCondensed, PublicSans];

    /// <summary>The paper sizes, as the API names them.</summary>
    public static IReadOnlyList<string> Papers { get; } = [Letter, A4];

    /// <summary>The logo's file types: PNG and JPEG (SVG is never embedded).</summary>
    public static IReadOnlyList<string> LogoExtensions { get; } = ["png", "jpg", "jpeg"];

    /// <summary>True for <c>#RRGGBB</c>.</summary>
    public static bool IsColour(string? value) => value is not null && HexColour().IsMatch(value);

    /// <summary>The contrast of white text on <paramref name="hex"/> (from 1 to 21), or null when it isn't <c>#RRGGBB</c>.</summary>
    public static double? ContrastWithWhite(string? hex)
    {
        if (!IsColour(hex))
        {
            return null;
        }

        static double Channel(string hex, int at)
        {
            var c = int.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        var luminance = (0.2126 * Channel(hex!, 1)) + (0.7152 * Channel(hex!, 3)) + (0.0722 * Channel(hex!, 5));
        return 1.05 / (luminance + 0.05);
    }

    /// <summary>"17.3:1": the ratio as the Export theme page shows it, rounded down so a ratio just short of 4.5 never reads "4.5:1".</summary>
    public static string RatioText(double ratio) => (Math.Floor(ratio * 10) / 10).ToString("0.0", CultureInfo.InvariantCulture) + ":1";

    /// <summary>
    /// A line of text a theme may hold: no control characters or line and paragraph separators, and nothing that is
    /// invisible or changes what the reader sees (format characters such as bidirectional overrides and zero-width
    /// spaces, noncharacters, unpaired surrogates).
    /// </summary>
    public static bool IsOneLine(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
                continue;
            }

            if (char.IsSurrogate(c) || c is '\uFFFE' or '\uFFFF'
                || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColour();
}
~~~~

In `src/Vitals.Data/Audit/AuditCapture.cs`, replace:

~~~~csharp
using Vitals.Data.Entities;

~~~~

with:

~~~~csharp
using Vitals.Data.Entities;
using Vitals.Data.Settings;

~~~~

and replace:

~~~~csharp
/// </list>
/// An update that changes only left-out properties writes no event.
~~~~

with:

~~~~csharp
/// </list>
/// A logo uploaded for the export theme isn't audited until a save uses it (the save is a setting change).
/// An update that changes only left-out properties writes no event.
~~~~

and replace:

~~~~csharp
        [typeof(LookupValueEntity)] = new(AuditEntityTypes.LookupValue, e => Id(e), _ => null),
        [typeof(AppSettingEntity)] = new(AuditEntityTypes.Setting, e => (string)e.Property(nameof(AppSettingEntity.Key)).CurrentValue!, _ => null),
        [typeof(VitalsUser)] = new(
~~~~

with:

~~~~csharp
        [typeof(LookupValueEntity)] = new(AuditEntityTypes.LookupValue, e => Id(e), _ => null),
        [typeof(AppSettingEntity)] = new(
            AuditEntityTypes.Setting,
            e => (string)e.Property(nameof(AppSettingEntity.Key)).CurrentValue!,
            _ => null,
            Skip: e => ExportThemeService.IsUploadKey((string?)e.Property(nameof(AppSettingEntity.Key)).CurrentValue)),
        [typeof(VitalsUser)] = new(
~~~~

and replace:

~~~~csharp
        {
            if (!Rules.TryGetValue(entry.Metadata.ClrType, out var rule))
            {
~~~~

with:

~~~~csharp
        {
            if (!Rules.TryGetValue(entry.Metadata.ClrType, out var rule) || rule.Skip?.Invoke(entry) == true)
            {
~~~~

and replace:

~~~~csharp
    /// <param name="Redacted">Properties recorded only as changed, under the given name, never with their values.</param>
    private sealed record AuditRule(
~~~~

with:

~~~~csharp
    /// <param name="Redacted">Properties recorded only as changed, under the given name, never with their values.</param>
    /// <param name="Skip">Rows of the type that are not audited at all (a logo waiting for the export theme's next save).</param>
    private sealed record AuditRule(
~~~~

and replace:

~~~~csharp
        string[]? Ignored = null,
        IReadOnlyDictionary<string, string>? Redacted = null)
    {
~~~~

with:

~~~~csharp
        string[]? Ignored = null,
        IReadOnlyDictionary<string, string>? Redacted = null,
        Func<EntityEntry, bool>? Skip = null)
    {
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<SettingsService>();
        services.TryAddScoped<TemplateService>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<SettingsService>();
        services.TryAddScoped<ExportThemeService>();
        services.TryAddScoped<TemplateService>();
~~~~

Create `src/Vitals.Data/Settings/ExportThemeService.cs`:

~~~~csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;

namespace Vitals.Data.Settings;

/// <summary>The theme's logo as the API shows it. Its id is also the name of its file in the attachments store.</summary>
public sealed record ExportThemeLogo(Guid Id, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt, string UploadedBy);

/// <summary>
/// The export theme (sub-project 3 spec 3c): the organization, the logo, the accent, the heading and body fonts, the
/// footer line and the paper (<c>letter</c> or <c>a4</c>). <see cref="Default"/> is Direction A with no organization, on
/// Letter paper.
/// </summary>
public sealed record ExportThemeValues(
    string? OrganizationName,
    ExportThemeLogo? Logo,
    string Accent,
    string HeadingFont,
    string BodyFont,
    string? FooterLine,
    string Paper)
{
    public static ExportThemeValues Default { get; } = new(null, null, ThemeRules.DefaultAccent, ThemeRules.BarlowCondensed, ThemeRules.PublicSans, null, ThemeRules.Letter);
}

/// <summary>The theme with its version. Send the version back when saving.</summary>
public sealed record ExportThemeSnapshot(ExportThemeValues Theme, long Version);

/// <summary>The theme with its logo's bytes, for the renderers. <see cref="LogoContent"/> is null when there is no logo or its file can't be read.</summary>
public sealed record LoadedExportTheme(ExportThemeValues Theme, byte[]? LogoContent);

/// <summary>The theme's logo with its content, open for reading. The caller disposes <see cref="Content"/>.</summary>
public sealed record ExportThemeLogoContent(ExportThemeLogo Logo, Stream Content);

/// <summary>
/// What an Administrator saves. <see cref="LogoId"/> is null for no logo, the current logo's id to keep it, or the id of
/// a logo uploaded since (<see cref="ExportThemeService.UploadLogoAsync"/>) to use that one.
/// </summary>
public sealed record ExportThemeInput(
    string? OrganizationName,
    Guid? LogoId,
    string? Accent,
    string? HeadingFont,
    string? BodyFont,
    string? FooterLine,
    string? Paper);

/// <summary>
/// The export theme, stored in AppSettings under <see cref="ThemeKey"/> as JSON, with a version in the Counters table like
/// the other settings (a save names the version it read; a stale one is a conflict). The logo is a file in the
/// attachments store that no record owns, named by the logo's id. An uploaded logo waits, in a row of its own
/// (<see cref="LogoUploadPrefix"/>, not audited), until a save uses it, as the Export theme page has it ("Save the theme to
/// use it"). A save clears every upload it saw: the logos it didn't use, and a logo it replaced or removed, are deleted
/// once the save is stored. The theme's own changes are audited as setting changes. A stored value that breaks the rules
/// (<see cref="ThemeRules"/>) falls back to its default when read.
/// </summary>
public sealed class ExportThemeService(VitalsDbContext db, IAttachmentStore store, TimeProvider clock, ICurrentUser user, ILogger<ExportThemeService> logger)
{
    public const string ThemeKey = "ExportTheme";

    /// <summary>The keys of uploaded logos waiting for a save: this prefix and the logo's id.</summary>
    public const string LogoUploadPrefix = "ExportThemeLogoUpload:";

    public const string NoLogoMessage = "There is no logo in the export theme.";

    public const string LogoMissingMessage = "The logo's file is missing from storage. Upload the logo again.";

    private const string ChangedMessage = "Someone else changed the export theme. Reload it and try again.";

    private const string FilePath = "file";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>True for the key of a logo waiting for a save: such rows are not audited (the save that uses one is).</summary>
    public static bool IsUploadKey(string? key) => key is not null && key.StartsWith(LogoUploadPrefix, StringComparison.Ordinal);

    public async Task<ExportThemeSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next save is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.ExportTheme, cancellationToken);
        return new ExportThemeSnapshot(Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)), version);
    }

    /// <summary>The theme with its logo's bytes. A logo whose file can't be read is logged and left out: exports go on without it.</summary>
    public async Task<LoadedExportTheme> LoadAsync(CancellationToken cancellationToken = default)
    {
        var theme = Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken));
        if (theme.Logo is not { } logo)
        {
            return new LoadedExportTheme(theme, null);
        }

        var content = await ContentAsync(logo, cancellationToken);
        return new LoadedExportTheme(content is null ? theme with { Logo = null } : theme, content);
    }

    /// <summary>The current logo, open for reading, or NotFound (logged when the theme has a logo whose file has gone).</summary>
    public async Task<OperationResult<ExportThemeLogoContent>> OpenLogoAsync(CancellationToken cancellationToken = default)
    {
        if (Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)).Logo is not { } logo)
        {
            return OperationResult<ExportThemeLogoContent>.NotFound(NoLogoMessage);
        }

        if (Open(logo) is not { } content)
        {
            return OperationResult<ExportThemeLogoContent>.NotFound(LogoMissingMessage);
        }

        return OperationResult<ExportThemeLogoContent>.Ok(new ExportThemeLogoContent(logo, content));
    }

    /// <summary>
    /// Keeps a logo for the next save: a PNG or JPEG (by its name and its content) of at most
    /// <see cref="ThemeRules.MaxLogoBytes"/>, that <paramref name="pictureCheck"/> (given its bytes and content type) has
    /// no refusal for.
    /// </summary>
    public async Task<OperationResult<ExportThemeLogo>> UploadLogoAsync(string? fileName, Stream? content, Func<byte[], string, string?>? pictureCheck = null, CancellationToken cancellationToken = default)
    {
        if (content is null)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, "Choose a PNG or JPEG file.");
        }

        if (FileTypes.CleanFileName(fileName) is not { } name)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, "The file needs a name.");
        }

        var extension = FileTypes.ExtensionOf(name);
        if (!ThemeRules.LogoExtensions.Contains(extension, StringComparer.Ordinal) || FileTypes.Find(extension) is not { } type)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, extension is "svg" or "svgz"
                ? $"{name} is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that."
                : $"{name} isn't a PNG or JPEG. Save it as PNG or JPEG and upload that.");
        }

        if (await store.SaveAsync(content, ThemeRules.MaxLogoBytes, cancellationToken) is not { } saved)
        {
            return OperationResult<ExportThemeLogo>.Invalid(FilePath, "The logo is larger than 1 MB. Save a smaller copy, about 600 px wide, and upload that.");
        }

        // From here on the file is on disk: whatever goes wrong, it must not stay there unrecorded.
        StoredLogo upload;
        try
        {
            if (Refusal(saved, type, name, pictureCheck) is { } refusal)
            {
                DeleteQuietly(saved.StoragePath);
                return OperationResult<ExportThemeLogo>.Invalid(FilePath, refusal);
            }

            upload = new StoredLogo
            {
                Id = Guid.ParseExact(saved.StoragePath, "N"),
                FileName = name,
                ContentType = type.ContentType,
                SizeBytes = saved.SizeBytes,
                UploadedAt = clock.GetUtcNow().UtcDateTime,
                UploadedBy = UserStamp.Name(user),
            };
            db.AppSettings.Add(new AppSettingEntity { Key = LogoUploadPrefix + upload.Id.ToString("N"), Value = JsonSerializer.Serialize(upload, Json) });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            DeleteQuietly(saved.StoragePath);
            throw;
        }

        return OperationResult<ExportThemeLogo>.Ok(upload.ToLogo()!);
    }

    /// <summary>
    /// Checks and stores the whole theme. <paramref name="expectedVersion"/> is the version the Administrator edited; if the
    /// theme changed since, the result is Conflict and nothing is written.
    /// </summary>
    public async Task<OperationResult<ExportThemeSnapshot>> UpdateAsync(ExportThemeInput input, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<FieldError>();
        var organization = Line(input.OrganizationName, "organizationName", ThemeRules.MaxOrganizationLength, errors);
        var footer = Line(input.FooterLine, "footerLine", ThemeRules.MaxFooterLength, errors);
        var accent = input.Accent?.Trim().ToUpperInvariant();
        if (!ThemeRules.IsColour(accent))
        {
            errors.Add(new FieldError("accent", "Use # and six hex digits, for example #1D4E89."));
        }
        else if (ThemeRules.ContrastWithWhite(accent) is { } ratio && ratio < ThemeRules.MinContrast)
        {
            errors.Add(new FieldError("accent", $"White text on {accent} is {ThemeRules.RatioText(ratio)}. It needs 4.5:1 or more; pick a darker colour."));
        }

        var heading = Font(input.HeadingFont, "headingFont", errors);
        var body = Font(input.BodyFont, "bodyFont", errors);
        var paper = input.Paper?.Trim().ToLowerInvariant();
        if (paper is null || !ThemeRules.Papers.Contains(paper, StringComparer.Ordinal))
        {
            errors.Add(new FieldError("paper", "Choose letter or a4."));
        }

        var current = Values(await ReadAsync<StoredTheme>(ThemeKey, cancellationToken)).Logo;
        var uploads = await db.AppSettings.Where(s => s.Key.StartsWith(LogoUploadPrefix)).ToListAsync(cancellationToken);
        var waiting = uploads.Select(row => Parse<StoredLogo>(row.Value)?.ToLogo()).OfType<ExportThemeLogo>().ToList();
        ExportThemeLogo? logo = null;
        if (input.LogoId is { } logoId)
        {
            logo = current?.Id == logoId ? current : waiting.FirstOrDefault(w => w.Id == logoId);
            if (logo is null)
            {
                errors.Add(new FieldError("logoId", "This logo is no longer waiting to be saved. Upload it again."));
            }
        }

        if (errors.Count > 0)
        {
            return OperationResult<ExportThemeSnapshot>.Invalid(errors);
        }

        if (await Versions.CheckAsync(db, Versions.ExportTheme, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<ExportThemeSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.ExportTheme, cancellationToken));
        }

        await UpsertAsync(ThemeKey, new StoredTheme
        {
            OrganizationName = organization,
            Accent = accent,
            HeadingFont = heading,
            BodyFont = body,
            FooterLine = footer,
            Paper = paper,
            Logo = logo is null ? null : StoredLogo.From(logo),
        }, cancellationToken);

        // Every upload this save saw is settled by it; one made since waits for the next save.
        db.AppSettings.RemoveRange(uploads);
        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, Versions.ExportTheme, expectedVersion, cancellationToken))
        {
            return OperationResult<ExportThemeSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.ExportTheme, cancellationToken));
        }

        // Stored: the files nothing points at any more go (a logo replaced or removed, the uploads this save didn't use).
        foreach (var unused in waiting.Append(current).OfType<ExportThemeLogo>().Where(l => l.Id != logo?.Id).DistinctBy(l => l.Id))
        {
            await DeleteUnusedAsync(unused, cancellationToken);
        }

        return OperationResult<ExportThemeSnapshot>.Ok(await GetAsync(cancellationToken));
    }

    /// <summary>The theme a stored value holds, each part that breaks the rules (or is missing) as its default.</summary>
    private static ExportThemeValues Values(StoredTheme? stored)
    {
        var defaults = ExportThemeValues.Default;
        if (stored is null)
        {
            return defaults;
        }

        static string? OneLine(string? text, int max) =>
            string.IsNullOrWhiteSpace(text) || text.Trim().Length > max || !ThemeRules.IsOneLine(text) ? null : text.Trim();

        var accent = stored.Accent?.ToUpperInvariant();
        return new ExportThemeValues(
            OneLine(stored.OrganizationName, ThemeRules.MaxOrganizationLength),
            stored.Logo?.ToLogo(),
            ThemeRules.IsColour(accent) && ThemeRules.ContrastWithWhite(accent) >= ThemeRules.MinContrast ? accent! : defaults.Accent,
            ThemeRules.Fonts.Contains(stored.HeadingFont ?? string.Empty, StringComparer.Ordinal) ? stored.HeadingFont! : defaults.HeadingFont,
            ThemeRules.Fonts.Contains(stored.BodyFont ?? string.Empty, StringComparer.Ordinal) ? stored.BodyFont! : defaults.BodyFont,
            OneLine(stored.FooterLine, ThemeRules.MaxFooterLength),
            ThemeRules.Papers.Contains(stored.Paper ?? string.Empty, StringComparer.Ordinal) ? stored.Paper! : defaults.Paper);
    }

    private static string? Line(string? text, string path, int max, List<FieldError> errors)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (!ThemeRules.IsOneLine(trimmed))
        {
            errors.Add(new FieldError(path, "Use one line of plain text, without line breaks or invisible characters."));
        }
        else if (trimmed.Length > max)
        {
            errors.Add(new FieldError(path, $"Use at most {max} characters."));
        }

        return trimmed;
    }

    private static string? Font(string? font, string path, List<FieldError> errors)
    {
        var match = ThemeRules.Fonts.FirstOrDefault(f => string.Equals(f, font?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            errors.Add(new FieldError(path, $"Choose {string.Join(" or ", ThemeRules.Fonts)}."));
        }

        return match;
    }

    /// <summary>Why a stored upload can't be a logo, or null.</summary>
    private string? Refusal(StoredFile saved, FileType type, string name, Func<byte[], string, string?>? pictureCheck)
    {
        if (saved.SizeBytes == 0)
        {
            return "The file is empty.";
        }

        using var content = store.OpenRead(saved.StoragePath) ?? throw new IOException("A file that was just stored could not be read back.");
        if (!type.Matches(content))
        {
            return $"{name}'s content isn't a {(type.ContentType == "image/png" ? "PNG" : "JPEG")} image.";
        }

        if (pictureCheck is null)
        {
            return null;
        }

        using var copy = new MemoryStream();
        content.Position = 0;
        content.CopyTo(copy);
        return pictureCheck(copy.ToArray(), type.ContentType);
    }

    /// <summary>The logo's file, open for reading, or null (logged) when it is missing or can't be opened.</summary>
    private Stream? Open(ExportThemeLogo logo)
    {
        try
        {
            if (store.OpenRead(logo.Id.ToString("N")) is { } stream)
            {
                return stream;
            }

            logger.LogError("The export theme's logo file {LogoId} is missing from storage; exports are made without it.", logo.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "The export theme's logo file {LogoId} could not be read; exports are made without it.", logo.Id);
        }

        return null;
    }

    /// <summary>A logo's bytes, or null (logged) when its file can't be read or isn't the size it was saved at.</summary>
    private async Task<byte[]?> ContentAsync(ExportThemeLogo logo, CancellationToken cancellationToken)
    {
        await using var stream = Open(logo);
        if (stream is null)
        {
            return null;
        }

        try
        {
            if (stream.Length != logo.SizeBytes)
            {
                logger.LogError("The export theme's logo file {LogoId} is not the size it was saved at; exports are made without it.", logo.Id);
                return null;
            }

            var content = new byte[logo.SizeBytes];
            await stream.ReadExactlyAsync(content, cancellationToken);
            return content;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "The export theme's logo file {LogoId} could not be read; exports are made without it.", logo.Id);
            return null;
        }
    }

    private async Task<T?> ReadAsync<T>(string key, CancellationToken cancellationToken)
        where T : class =>
        Parse<T>(await db.AppSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken));

    private static T? Parse<T>(string? json)
        where T : class
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task UpsertAsync<T>(string key, T value, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, Json);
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

    /// <summary>
    /// Deletes the file of a logo nothing uses any more, unless an attachment has that name in storage (a stored theme
    /// edited by hand must not be able to delete a record's file).
    /// </summary>
    private async Task DeleteUnusedAsync(ExportThemeLogo logo, CancellationToken cancellationToken)
    {
        var path = logo.Id.ToString("N");
        if (await db.Attachments.AnyAsync(a => a.StoragePath == path, cancellationToken))
        {
            logger.LogWarning("The export theme named attachment file {StoragePath} as a logo; it was not deleted.", path);
            return;
        }

        DeleteQuietly(path);
    }

    /// <summary>Removes a file nothing points at. A failure is logged: the save or refusal it follows is the answer.</summary>
    private void DeleteQuietly(string storagePath)
    {
        try
        {
            store.Delete(storagePath);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The unused logo file {StoragePath} could not be deleted.", storagePath);
        }
    }

    /// <summary>The theme as stored. Every member may be missing or wrong in a stored value; <see cref="Values"/> decides.</summary>
    private sealed class StoredTheme
    {
        public string? OrganizationName { get; set; }

        public string? Accent { get; set; }

        public string? HeadingFont { get; set; }

        public string? BodyFont { get; set; }

        public string? FooterLine { get; set; }

        public string? Paper { get; set; }

        public StoredLogo? Logo { get; set; }
    }

    /// <summary>A logo as stored: its file in the attachments store is named by its id.</summary>
    private sealed class StoredLogo
    {
        public Guid Id { get; set; }

        public string? FileName { get; set; }

        public string? ContentType { get; set; }

        public long SizeBytes { get; set; }

        public DateTime UploadedAt { get; set; }

        public string? UploadedBy { get; set; }

        public static StoredLogo From(ExportThemeLogo logo) => new()
        {
            Id = logo.Id,
            FileName = logo.FileName,
            ContentType = logo.ContentType,
            SizeBytes = logo.SizeBytes,
            UploadedAt = logo.UploadedAt,
            UploadedBy = logo.UploadedBy,
        };

        /// <summary>The logo, or null when what is stored can't be one (a PNG or JPEG with a clean name, within the size).</summary>
        public ExportThemeLogo? ToLogo() =>
            Id != Guid.Empty && FileName is { Length: > 0 } && FileTypes.CleanFileName(FileName) == FileName
            && ContentType is "image/png" or "image/jpeg" && SizeBytes is > 0 and <= ThemeRules.MaxLogoBytes
                ? new ExportThemeLogo(Id, FileName, ContentType, SizeBytes, UploadedAt, string.IsNullOrWhiteSpace(UploadedBy) ? UserStamp.Unknown : UploadedBy)
                : null;
    }
}
~~~~

In `src/Vitals.Data/Versions.cs`, replace:

~~~~csharp
/// <summary>
/// Version numbers for data that administrators replace as a whole (a lookup category, the settings), kept in the
/// Counters table. A save names the version it read; if the stored version has moved on the save is refused (Conflict)
/// instead of silently overwriting the other administrator's change. A missing row means version 0.
/// </summary>
~~~~

with:

~~~~csharp
/// <summary>
/// Version numbers for data that administrators replace as a whole (a lookup category, the settings, the export
/// theme), kept in the Counters table. A save names the version it read; if the stored version has moved on the save is
/// refused (Conflict) instead of silently overwriting the other administrator's change. A missing row means version 0.
/// </summary>
~~~~

and replace:

~~~~csharp
    public const string Settings = "Settings";

~~~~

with:

~~~~csharp
    public const string Settings = "Settings";

    public const string ExportTheme = "ExportTheme";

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
Passed!  - Failed:     0, Passed:   141, Skipped:     0, Total:   141
Passed!  - Failed:     0, Passed:   543, Skipped:     0, Total:   543
Passed!  - Failed:     0, Passed:   652, Skipped:     0, Total:   652
Passed!  - Failed:     0, Passed:   693, Skipped:     0, Total:   693
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Core/Export/ThemeRules.cs src/Vitals.Data/Audit/AuditCapture.cs src/Vitals.Data/ServiceCollectionExtensions.cs src/Vitals.Data/Settings/ExportThemeService.cs src/Vitals.Data/Versions.cs
git add tests/Vitals.Core.Tests/Export/ThemeRulesTests.cs tests/Vitals.Data.Tests/Settings/ExportThemeServiceTests.cs
git commit -q -F - <<'EOF'
feat(core,data): the export theme's rules and its storage, the logo in the attachments store

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 2: The theme's endpoints and logo, and every export in the stored theme

Decisions 27 and 28. `GET`/`PUT settings/export-theme` and `PUT`/`GET settings/export-theme/logo`; a logo is
refused unless PDFsharp can decode it and it is at most 2,000 pixels a side (`ExportLogos.Refusal`). The record export
reads the stored theme instead of `ExportTheme.Default`. The client's types are regenerated.

**Files:**
- Create: `src/Vitals.Api/Contracts/ExportThemeContracts.cs`, `src/Vitals.Api/Endpoints/ExportThemeEndpoints.cs`, `tests/Vitals.Api.Tests/ExportThemeEndpointsTests.cs`
- Modify: `client/src/app/api/schema.d.ts`, `src/Vitals.Api/Endpoints/ExportEndpoints.cs`, `src/Vitals.Api/Program.cs`, `src/Vitals.Export/ExportTheme.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, `tests/Vitals.Export.Tests/ExportThemeTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "GET api/v1/exports/schema/v1", Policies.CanRead },
    };
~~~~

with:

~~~~csharp
        { "GET api/v1/exports/schema/v1", Policies.CanRead },
        { "GET api/v1/settings/export-theme", Policies.CanRead },
        { "PUT api/v1/settings/export-theme", Policies.CanAdminister },
        { "PUT api/v1/settings/export-theme/logo", Policies.CanAdminister },
        { "GET api/v1/settings/export-theme/logo", Policies.CanRead },
    };
~~~~

Create `tests/Vitals.Api.Tests/ExportThemeEndpointsTests.cs`:

~~~~csharp
using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;

/// <summary>GET and PUT settings/export-theme, and its logo (sub-project 3 spec 3c, 4, 6): every export uses the stored theme.</summary>
public class ExportThemeEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>
{
    /// <summary>A 48 × 16 PNG: a navy block and two bars.</summary>
    private static readonly byte[] Logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAALklEQVR42mMQd8gjCf2nMWAYddCogwbSQaTqJQYNLweNpqHRNDSahkYdNBwdBAAjEcbM4FA2JQAAAABJRU5ErkJggg==");

    private static readonly JsonObject Riverton = new()
    {
        ["organizationName"] = "Riverton County IT",
        ["accent"] = "#17406E",
        ["headingFont"] = "Barlow Condensed",
        ["bodyFont"] = "Public Sans",
        ["footerLine"] = "Riverton County IT · Internal use",
        ["paper"] = "a4",
    };

    private static MultipartFormDataContent Form(string fileName, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    /// <summary>A PNG's signature and a header that says it is <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
    private static byte[] PngHeader(int width, int height)
    {
        var bytes = new byte[33];
        Logo.AsSpan(0, 16).CopyTo(bytes);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), (uint)height);
        bytes[24] = 8;
        return bytes;
    }

    private static async Task<JsonObject> ThemeAsync(ApiSession session) => (await session.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/export-theme"))!;

    private static async Task<HttpResponseMessage> SaveAsync(ApiSession session, JsonObject theme)
    {
        var body = theme.DeepClone().AsObject();
        body["expectedVersion"] = (await ThemeAsync(session))["version"]!.GetValue<long>();
        return await session.Client.PutAsJsonAsync("/api/v1/settings/export-theme", body);
    }

    [Fact]
    public async Task Readers_read_the_theme_and_only_administrators_change_it()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var editor = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Editor);

        var theme = await ThemeAsync(reader);

        Assert.Equal(["organizationName", "logo", "accent", "headingFont", "bodyFont", "footerLine", "paper", "version"], theme.Select(p => p.Key));
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(editor, Riverton)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", Logo))).StatusCode);
    }

    [Theory]
    [InlineData("accent", "#F2A900", "White text on #F2A900 is 2.0:1. It needs 4.5:1 or more; pick a darker colour.")]
    [InlineData("accent", "#111B27; } body { display: none }", "Use # and six hex digits, for example #1D4E89.")]
    [InlineData("headingFont", "Comic Sans MS", "Choose Barlow Condensed or Public Sans.")]
    [InlineData("paper", "legal", "Choose letter or a4.")]
    [InlineData("organizationName", "Riverton\nCounty", "Use one line of plain text, without line breaks or invisible characters.")]
    public async Task A_theme_that_breaks_a_rule_is_a_400_at_its_field(string field, string value, string message)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var theme = Riverton.DeepClone().AsObject();
        theme[field] = value;

        var response = await SaveAsync(admin, theme);

        Assert.Equal([message], (await response.ErrorsAsync())[field]);
    }

    [Fact]
    public async Task A_save_from_an_old_version_is_a_409_with_the_current_version()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var version = (await ThemeAsync(admin))["version"]!.GetValue<long>();
        var body = Riverton.DeepClone().AsObject();
        body["expectedVersion"] = version;
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", body)).StatusCode);

        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", body);

        Assert.Equal(version + 1, (await stale.ProblemAsync(HttpStatusCode.Conflict))["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_logo_is_uploaded_saved_with_the_theme_and_served_inline()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(admin, Riverton)).StatusCode);

        var uploaded = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton-county-logo.png", Logo));

        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var logo = await uploaded.JsonAsync();
        Assert.Equal(("riverton-county-logo.png", "image/png", (long)Logo.Length), (logo["fileName"]!.GetValue<string>(), logo["contentType"]!.GetValue<string>(), logo["sizeBytes"]!.GetValue<long>()));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.Client.GetAsync("/api/v1/settings/export-theme/logo")).StatusCode);

        var theme = Riverton.DeepClone().AsObject();
        theme["logoId"] = logo.Id();
        var saved = await (await SaveAsync(admin, theme)).JsonAsync();

        Assert.Equal(logo.Id(), saved["logo"]!.Id());
        var image = await reader.Client.GetAsync("/api/v1/settings/export-theme/logo");
        Assert.Equal(Logo, await image.Content.ReadAsByteArrayAsync());
        Assert.Equal(("image/png", "inline"), (image.Content.Headers.ContentType!.MediaType, image.Content.Headers.ContentDisposition!.DispositionType));
        Assert.Equal("nosniff", Assert.Single(image.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(AttachmentEndpoints.ContentSecurityPolicy, Assert.Single(image.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("same-origin", Assert.Single(image.Headers.GetValues("Cross-Origin-Resource-Policy")));
        Assert.True(image.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task A_logo_upload_is_the_file_and_nothing_else()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        using var form = Form("riverton.png", Logo);
        for (var i = 0; i < 20; i++)
        {
            form.Add(new StringContent("x"), $"extra{i}");
        }

        var response = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", form);

        Assert.Equal([AttachmentEndpoints.ExtraValuesMessage], (await response.ErrorsAsync())["file"]);
    }

    [Theory]
    [InlineData("riverton-logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>", "riverton-logo.svg is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that.")]
    [InlineData("riverton.png", "<html><body>not a png</body></html>", "riverton.png's content isn't a PNG image.")]
    public async Task Only_a_png_or_jpeg_is_a_logo(string fileName, string content, string message)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form(fileName, Encoding.UTF8.GetBytes(content)));

        Assert.Equal([message], (await response.ErrorsAsync())["file"]);
    }

    [Fact]
    public async Task A_logo_over_2000_pixels_a_side_or_1_mb_is_refused()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var wide = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", PngHeader(9000, 200)));
        var large = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", [.. Logo, .. new byte[1024 * 1024]]));
        var huge = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", [.. Logo, .. new byte[2 * 1024 * 1024]]));

        Assert.Equal(["The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that."], (await wide.ErrorsAsync())["file"]);
        Assert.Equal([ExportThemeEndpoints.LogoTooLargeTitle], (await large.ErrorsAsync())["file"]);
        Assert.Equal(ExportThemeEndpoints.LogoTooLargeTitle, await huge.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
    }

    [Fact]
    public async Task Html_pdf_and_word_exports_are_made_in_the_stored_theme()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var logo = await (await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton-county-logo.png", Logo))).JsonAsync();
        var theme = Riverton.DeepClone().AsObject();
        theme["logoId"] = logo.Id();
        theme["headingFont"] = "Public Sans";
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(admin, theme)).StatusCode);
        var harbor = await samples.IdAsync(SampleData.HarborHr);

        var html = await (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/export", new { format = "html" })).Content.ReadAsStringAsync();
        var pdf = await (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/export", new { format = "pdf" })).Content.ReadAsByteArrayAsync();
        var word = await (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/export", new { format = "docx" })).Content.ReadAsByteArrayAsync();

        Assert.Contains(".doc { --d-accent: #17406E; --d-on-accent: #FFFFFF; --d-f-head: \"Public Sans\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"d-org__name\">Riverton County IT</span>", html, StringComparison.Ordinal);
        Assert.Contains($"<img src=\"data:image/png;base64,{Convert.ToBase64String(Logo)}\" alt=\"\">", html, StringComparison.Ordinal);
        Assert.Contains("size: A4;", html, StringComparison.Ordinal);
        using (var document = PdfDocument.Open(pdf))
        {
            var page = document.GetPage(1);
            Assert.Equal((595, 842), ((int)Math.Round(page.Width), (int)Math.Round(page.Height)));
            var words = string.Join(" ", page.GetWords().Select(w => w.Text));
            Assert.Contains("RIVERTON COUNTY IT", words, StringComparison.Ordinal);
            Assert.Contains("Riverton County IT · Internal use", words, StringComparison.Ordinal);
            Assert.NotEmpty(page.GetImages());
        }

        using var zip = new ZipArchive(new MemoryStream(word));
        string Part(string name) => new StreamReader(zip.GetEntry(name)!.Open()).ReadToEnd();
        Assert.Contains("<w:pgSz w:w=\"11906\" w:h=\"16838\" />", Part("word/document.xml"), StringComparison.Ordinal);
        Assert.Contains("<ap:Company>Riverton County IT</ap:Company>", Part("docProps/app.xml"), StringComparison.Ordinal);
        Assert.Contains("name=\"Logo\"", Part("word/document.xml"), StringComparison.Ordinal);
    }
}
~~~~

In `tests/Vitals.Export.Tests/ExportThemeTests.cs`, replace:

~~~~csharp
    }
}
~~~~

with:

~~~~csharp
    }

    [Fact]
    public void A_theme_chooses_from_the_fonts_the_theme_rules_name() => Assert.Equal(Vitals.Core.Export.ThemeRules.Fonts, ExportFonts.Families);

    [Fact]
    public void A_logo_is_a_picture_that_decodes_at_most_2000_pixels_a_side()
    {
        var logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAALklEQVR42mMQd8gjCf2nMWAYddCogwbSQaTqJQYNLweNpqHRNDSahkYdNBwdBAAjEcbM4FA2JQAAAABJRU5ErkJggg==");
        byte[] wide = [.. logo[..16], 0, 0, 0x23, 0x28, 0, 0, 0, 0xC8, 8, 2, 0, 0, 0];
        var damaged = logo.ToArray();
        damaged[45] ^= 0xFF;

        Assert.Null(ExportLogos.Refusal(logo, "image/png"));
        Assert.Equal("The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that.", ExportLogos.Refusal(wide, "image/png"));
        Assert.Equal("The logo can't be read as a PNG picture. Save it again, about 600 px wide, and upload that.", ExportLogos.Refusal(damaged, "image/png"));
        Assert.Equal("The logo can't be read as a JPEG picture. Save it again, about 600 px wide, and upload that.", ExportLogos.Refusal(logo, "image/jpeg"));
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
error CS0103: The name 'ExportLogos' does not exist in the current context 
error CS0103: The name 'ExportThemeEndpoints' does not exist in the current context 
~~~~

- [ ] **Step 3: The logo check, the contracts, the endpoints, and the stored theme in exports**

Create `src/Vitals.Api/Contracts/ExportThemeContracts.cs`:

~~~~csharp
using Vitals.Data.Settings;

namespace Vitals.Api.Contracts;

/// <param name="Id">Send it back as <c>logoId</c> to keep this logo.</param>
public sealed record ExportThemeLogoResponse(Guid Id, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt, string UploadedBy)
{
    public static ExportThemeLogoResponse From(ExportThemeLogo logo) => new(logo.Id, logo.FileName, logo.ContentType, logo.SizeBytes, logo.UploadedAt, logo.UploadedBy);
}

/// <summary>The export theme (sub-project 3 spec 3c) with its version: how exported HTML, PDF and Word files look.</summary>
/// <param name="OrganizationName">In the header of every page, beside the logo. Null when none is set.</param>
/// <param name="Logo">The logo in the running head (PNG or JPEG), or null. The image is at GET settings/export-theme/logo.</param>
/// <param name="Accent">The fill behind white text, #RRGGBB, with 4.5:1 or more contrast.</param>
/// <param name="HeadingFont">Barlow Condensed or Public Sans.</param>
/// <param name="BodyFont">Barlow Condensed or Public Sans.</param>
/// <param name="FooterLine">At the foot of every page, after the export date. Null when none is set.</param>
/// <param name="Paper">letter or a4.</param>
/// <param name="Version">Send it back when saving.</param>
public sealed record ExportThemeResponse(
    string? OrganizationName,
    ExportThemeLogoResponse? Logo,
    string Accent,
    string HeadingFont,
    string BodyFont,
    string? FooterLine,
    string Paper,
    long Version)
{
    public static ExportThemeResponse From(ExportThemeSnapshot snapshot)
    {
        var theme = snapshot.Theme;
        return new(theme.OrganizationName, theme.Logo is { } logo ? ExportThemeLogoResponse.From(logo) : null, theme.Accent, theme.HeadingFont, theme.BodyFont, theme.FooterLine, theme.Paper, snapshot.Version);
    }
}

/// <summary>
/// The whole theme, with the version the Administrator read. Errors are keyed by these property names. Empty text means
/// none (no organization, no footer line).
/// </summary>
public sealed record UpdateExportThemeRequest
{
    /// <summary>At most 80 characters, one line.</summary>
    public string? OrganizationName { get; init; }

    /// <summary>Null for no logo; the current logo's id to keep it; the id PUT settings/export-theme/logo gave to use that one.</summary>
    public Guid? LogoId { get; init; }

    /// <summary>#RRGGBB that white text has 4.5:1 or more contrast on.</summary>
    public string? Accent { get; init; }

    /// <summary>Barlow Condensed or Public Sans.</summary>
    public string? HeadingFont { get; init; }

    /// <summary>Barlow Condensed or Public Sans.</summary>
    public string? BodyFont { get; init; }

    /// <summary>At most 120 characters, one line.</summary>
    public string? FooterLine { get; init; }

    /// <summary>letter or a4.</summary>
    public string? Paper { get; init; }

    public required long ExpectedVersion { get; init; }

    public ExportThemeInput ToInput() => new(OrganizationName, LogoId, Accent, HeadingFont, BodyFont, FooterLine, Paper);
}
~~~~

In `src/Vitals.Api/Endpoints/ExportEndpoints.cs`, replace:

~~~~csharp
using Vitals.Data.Export;
using Vitals.Export;
~~~~

with:

~~~~csharp
using Vitals.Data.Export;
using Vitals.Data.Settings;
using Vitals.Export;
~~~~

and replace:

~~~~csharp
/// Exports (sub-project 3 spec 4). Anyone who can read a record can export it. An export is made on demand from the
/// record as it is now, sent as an attachment with a safe name, never cached and never stored; an <c>Export</c> audit
/// event records who exported what, how. It is a POST, so it passes the antiforgery check and shares the rate limit of
/// changes. A file that can't be made is logged and answered with a 500 whose title says to try again.
/// </summary>
~~~~

with:

~~~~csharp
/// Exports (sub-project 3 spec 4). Anyone who can read a record can export it. An export is made on demand from the
/// record as it is now, in the stored export theme, sent as an attachment with a safe name, never cached and never
/// stored; an <c>Export</c> audit event records who exported what, how. It is a POST, so it passes the antiforgery
/// check and shares the rate limit of changes. A file that can't be made is logged and answered with a 500 whose title
/// says to try again.
/// </summary>
~~~~

and replace:

~~~~csharp
    {
        api.MapPost("/records/{id:guid}/export", async (Guid id, ExportRequest request, ExportBuilder builder, IExportRenderer renderer, ILoggerFactory logs, HttpResponse response, CancellationToken cancellationToken) =>
            {
~~~~

with:

~~~~csharp
    {
        api.MapPost("/records/{id:guid}/export", async (Guid id, ExportRequest request, ExportBuilder builder, ExportThemeService themes, IExportRenderer renderer, ILoggerFactory logs, HttpResponse response, CancellationToken cancellationToken) =>
            {
~~~~

and replace:

~~~~csharp

                RenderedExport file;
                try
                {
                    file = renderer.Render(built.Value, ExportTheme.Default);
                }
~~~~

with:

~~~~csharp

                var theme = ExportThemeEndpoints.ForRendering(await themes.LoadAsync(cancellationToken));
                RenderedExport file;
                try
                {
                    file = renderer.Render(built.Value, theme);
                }
~~~~

Create `src/Vitals.Api/Endpoints/ExportThemeEndpoints.cs`:

~~~~csharp
using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Settings;
using Vitals.Export;

namespace Vitals.Api.Endpoints;

/// <summary>
/// The export theme (sub-project 3 spec 3c, 4): everyone who can read reads it (the export dialog and the preview), and
/// Administrators change it on the Export theme page. A logo is uploaded first (one multipart part named <c>file</c>, a
/// PNG or JPEG of at most 1 MB and 2,000 pixels a side) and used by the next save that names it. Every export reads the
/// stored theme (<see cref="ForRendering"/>).
/// </summary>
public static class ExportThemeEndpoints
{
    public const string LogoTooLargeTitle = "The logo is larger than 1 MB. Save a smaller copy, about 600 px wide, and upload that.";

    public static RouteGroupBuilder MapExportThemeEndpoints(this RouteGroupBuilder api)
    {
        var theme = api.MapGroup("/settings/export-theme").WithTags("Settings");

        theme.MapGet("", async (ExportThemeService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(ExportThemeResponse.From(await service.GetAsync(cancellationToken))))
            .Produces<ExportThemeResponse>()
            .WithName("GetExportTheme")
            .WithSummary("The export theme with its version: organization, logo, accent, heading and body fonts, footer line and paper.");

        theme.MapPut("", async (UpdateExportThemeRequest request, ExportThemeService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.UpdateAsync(request.ToInput(), request.ExpectedVersion, cancellationToken), ExportThemeResponse.From))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<ExportThemeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateExportTheme")
            .WithSummary("Saves the whole export theme. The accent needs 4.5:1 or more contrast with white text; fonts are Barlow Condensed or Public Sans; paper is letter or a4. logoId keeps the current logo, uses the one just uploaded, or (null) removes it. expectedVersion must be the version read, or the save is a 409 carrying currentVersion.");

        theme.MapPut("/logo", async (IFormFile? file, HttpRequest request, ExportThemeService service, CancellationToken cancellationToken) =>
            {
                // As for attachments: a form that is more than a file is refused before anything is stored.
                if (request.Form.Count > AttachmentEndpoints.FormValueCountLimit || request.Form.Any(v => v.Value.Any(text => text?.Length > AttachmentEndpoints.FormValueLengthLimit)))
                {
                    return ApiResults.ValidationProblem([new FieldError("file", AttachmentEndpoints.ExtraValuesMessage)]);
                }

                await using var content = file?.OpenReadStream();
                return ApiResults.Ok(await service.UploadLogoAsync(file?.FileName, content, ExportLogos.Refusal, cancellationToken), ExportThemeLogoResponse.From);
            })
            .RequireAuthorization(Policies.CanAdminister)

            // UseVitalsAntiforgery has already checked the token, as for every PUT under /api/v1, before the form is read.
            .DisableAntiforgery()
            .WithMetadata(new BodySizeLimit(ThemeRules.MaxLogoBytes + StorageSetup.MultipartAllowanceBytes, LogoTooLargeTitle))
            .Produces<ExportThemeLogoResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .WithName("UploadExportThemeLogo")
            .WithSummary("Uploads a logo for the export theme: one multipart part named file, a PNG or JPEG of at most 1 MB and 2,000 pixels a side. It is used once a save names its id as logoId; an upload no save uses is deleted by the next save.");

        theme.MapGet("/logo", async (ExportThemeService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var opened = await service.OpenLogoAsync(cancellationToken);
                if (!opened.IsOk)
                {
                    return ApiResults.Problem(opened);
                }

                var disposition = new ContentDispositionHeaderValue("inline");
                disposition.SetHttpFileName(opened.Value.Logo.FileName);
                response.Headers.ContentDisposition = disposition.ToString();
                response.Headers.XContentTypeOptions = "nosniff";
                response.Headers.ContentSecurityPolicy = AttachmentEndpoints.ContentSecurityPolicy;
                response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
                response.Headers.CacheControl = "no-store";
                return TypedResults.Stream(opened.Value.Content, opened.Value.Logo.ContentType);
            })
            .Produces<Stream>(StatusCodes.Status200OK, "image/png", "image/jpeg")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetExportThemeLogo")
            .WithSummary("The export theme's logo, inline. 404 when the theme has none.");

        return api;
    }

    /// <summary>The stored theme as the renderers take it: the logo with its bytes (left out when its file has gone), the paper as a size.</summary>
    public static ExportTheme ForRendering(LoadedExportTheme loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        var theme = loaded.Theme;
        return new ExportTheme
        {
            OrganizationName = theme.OrganizationName,
            Logo = theme.Logo is { } logo && loaded.LogoContent is { } content ? new ExportLogo(content, logo.ContentType) : null,
            Accent = theme.Accent,
            HeadingFont = theme.HeadingFont,
            BodyFont = theme.BodyFont,
            FooterLine = theme.FooterLine,
            Paper = theme.Paper == ThemeRules.A4 ? PaperSize.A4 : PaperSize.Letter,
        };
    }
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
api.MapExportEndpoints();

~~~~

with:

~~~~csharp
api.MapExportEndpoints();
api.MapExportThemeEndpoints();

~~~~

In `src/Vitals.Export/ExportTheme.cs`, replace:

~~~~csharp
using System.Text.RegularExpressions;

~~~~

with:

~~~~csharp
using System.Globalization;
using System.Text.RegularExpressions;
using PdfSharp.Drawing;
using Vitals.Core.Export;

~~~~

and replace:

~~~~csharp
/// size. <see cref="Default"/> is Direction A with no organization, on Letter paper. The Export theme page (3c) stores
/// one; until then every export uses the default. Renderers never trust it: an accent that isn't <c>#RRGGBB</c> or a
/// font VITALS doesn't ship falls back to the default.
/// </summary>
public sealed partial record ExportTheme
{
    public const string DefaultAccent = "#111B27";

~~~~

with:

~~~~csharp
/// size. <see cref="Default"/> is Direction A with no organization, on Letter paper. The Export theme page (3c) stores
/// one (<see cref="ThemeRules"/>), and every export is made with the stored one. Renderers never trust it: an accent
/// that isn't <c>#RRGGBB</c> or a font VITALS doesn't ship falls back to the default.
/// </summary>
public sealed partial record ExportTheme
{
    public const string DefaultAccent = ThemeRules.DefaultAccent;

~~~~

and replace:

~~~~csharp
    /// <summary>The families a theme may choose for headings and body text.</summary>
    public static IReadOnlyList<string> Families { get; } = [BarlowCondensed, PublicSans];

~~~~

with:

~~~~csharp
    /// <summary>The families a theme may choose for headings and body text.</summary>
    public static IReadOnlyList<string> Families => ThemeRules.Fonts;

~~~~

and replace:

~~~~csharp
    };
}
~~~~

with:

~~~~csharp
    };
}

/// <summary>
/// What a logo needs beyond being a PNG or JPEG of at most 1 MB (sub-project 3 spec 7a): a picture that decodes, at most
/// <see cref="ThemeRules.MaxLogoSide"/> pixels a side, so no export or preview has to decode a huge or damaged one.
/// </summary>
public static class ExportLogos
{
    /// <summary>Why <paramref name="content"/> can't be the theme's logo, or null.</summary>
    public static string? Refusal(byte[] content, string contentType)
    {
        ArgumentNullException.ThrowIfNull(content);
        var unreadable = $"The logo can't be read as a {(contentType == "image/png" ? "PNG" : "JPEG")} picture. Save it again, about 600 px wide, and upload that.";
        if (ImageSize.Read(content, contentType) is not { } size)
        {
            return unreadable;
        }

        if (size.Width > ThemeRules.MaxLogoSide || size.Height > ThemeRules.MaxLogoSide)
        {
            return string.Create(CultureInfo.InvariantCulture, $"The logo is {size.Width:N0} × {size.Height:N0} pixels; it can be up to {ThemeRules.MaxLogoSide:N0} a side. Save a smaller copy, about 600 px wide, and upload that.");
        }

        // The whole picture must decode, as the PDF's running head will decode it (a damaged file is refused here, not
        // shown broken in every HTML and Word export).
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var image = XImage.FromStream(stream);
            return image.PixelWidth == size.Width && image.PixelHeight == size.Height ? null : unreadable;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return unreadable;
        }
    }
}
~~~~

- [ ] **Step 4: Regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
src/app/api/schema.d.ts matches the API.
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
Passed!  - Failed:     0, Passed:   143, Skipped:     0, Total:   143
Passed!  - Failed:     0, Passed:   543, Skipped:     0, Total:   543
Passed!  - Failed:     0, Passed:   652, Skipped:     0, Total:   652
Passed!  - Failed:     0, Passed:   710, Skipped:     0, Total:   710
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/ExportThemeContracts.cs src/Vitals.Api/Endpoints/ExportEndpoints.cs src/Vitals.Api/Endpoints/ExportThemeEndpoints.cs src/Vitals.Api/Program.cs src/Vitals.Export/ExportTheme.cs
git add tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/ExportThemeEndpointsTests.cs tests/Vitals.Export.Tests/ExportThemeTests.cs
git commit -q -F - <<'EOF'
feat(api): the export theme's endpoints and logo; every export uses the stored theme

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 3: The Export theme page, with its live preview

Decision 29. The `ExportThemes` service and the page, as the approved sample `export-theme.html`, plus the Paper
section; the route `settings/export-theme` for Administrators (`adminGuard`) with the unsaved-changes guard; the
export's stylesheet built unhashed as `export-preview` for the preview, and sent by the API with `no-cache`; the page's
styles and tokens, and the icons it needs. The account menu that opens it is Task 4. Step 4 also runs the production
build, which writes `export-preview.css` under that name.

**Files:**
- Create: `client/src/app/settings/export-theme-page.spec.ts`, `client/src/app/settings/export-theme-page.ts`, `client/src/app/settings/export-theme.service.ts`, `client/src/styles/settings.css`
- Modify: `client/angular.json`, `client/src/app/app.routes.ts`, `client/src/app/auth/auth.guard.spec.ts`, `client/src/app/auth/auth.guard.ts`, `client/src/app/shared/icon.ts`, `client/src/styles.css`, `client/src/styles/tokens.css`, `src/Vitals.Api/Hosting/SpaHosting.cs`, `tests/Vitals.Api.Tests/SpaHostingTests.cs`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/auth/auth.guard.spec.ts`, replace:

~~~~typescript
import { type ActivatedRouteSnapshot, provideRouter, Router, type RouterStateSnapshot, UrlTree } from '@angular/router';
import { authGuard, safeReturnUrl, signedOutGuard } from './auth.guard';
import { AuthService } from './auth.service';
~~~~

with:

~~~~typescript
import { type ActivatedRouteSnapshot, provideRouter, Router, type RouterStateSnapshot, UrlTree } from '@angular/router';
import { adminGuard, authGuard, safeReturnUrl, signedOutGuard } from './auth.guard';
import { AuthService } from './auth.service';
~~~~

and replace:

~~~~typescript
  let signedIn: boolean;

  beforeEach(() => {
    signedIn = false;
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { isSignedIn: () => signedIn } }],
    });
~~~~

with:

~~~~typescript
  let signedIn: boolean;
  let roles: string[];

  beforeEach(() => {
    signedIn = false;
    roles = ['Reader', 'Editor'];
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { isSignedIn: () => signedIn, user: () => ({ roles }) } }],
    });
~~~~

and replace:

~~~~typescript
    expect(run(signedOutGuard)).toBe(true);
  });
~~~~

with:

~~~~typescript
    expect(run(signedOutGuard)).toBe(true);
  });

  it('lets Administrators into their screens and sends anyone else to the start page', () => {
    expect(serialized(run(adminGuard, '/settings/export-theme'))).toBe('/');
    roles = ['Reader', 'Editor', 'Administrator'];
    expect(run(adminGuard, '/settings/export-theme')).toBe(true);
  });
~~~~

Create `client/src/app/settings/export-theme-page.spec.ts`:

~~~~typescript
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs, words } from '../testing';
import { ExportThemePage } from './export-theme-page';
import { type ExportTheme, contrastWithWhite, ratioText } from './export-theme.service';

const URL = '/api/v1/settings/export-theme';

const saved = (overrides: Partial<ExportTheme> = {}): ExportTheme => ({
  organizationName: null,
  logo: null,
  accent: '#111B27',
  headingFont: 'Barlow Condensed',
  bodyFont: 'Public Sans',
  footerLine: null,
  paper: 'letter',
  version: 3,
  ...overrides,
});

describe('the Export theme page', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];

  beforeEach(() => {
    supportDialogs();
    toasts.length = 0;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T14:32:00Z') },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor', 'Administrator'] }) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(theme: ExportTheme = saved()) {
    const fixture = TestBed.createComponent(ExportThemePage);
    http.expectOne(URL).flush(theme);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function type(page: HTMLElement, selector: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  it('shows the saved theme in the form and in the preview, with the export stylesheet linked', async () => {
    const { page } = await open(saved({ organizationName: 'Riverton County IT', accent: '#17406E', footerLine: 'Internal use', paper: 'a4' }));

    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('Riverton County IT');
    expect(page.querySelector<HTMLInputElement>('#hex')!.value).toBe('#17406E');
    expect(page.querySelector<HTMLInputElement>('input[name="paper"][value="a4"]')!.checked).toBe(true);
    const preview = page.querySelector<HTMLElement>('.proof__desk')!;
    expect(preview.style.getPropertyValue('--d-accent')).toBe('#17406E');
    expect(preview.style.getPropertyValue('--d-paper-w')).toBe('var(--d-paper-a4)');
    expect(words(preview.querySelector('.d-run'))).toBe('Riverton County IT System record · Exported Oct 3, 2026');
    expect(words(preview.querySelector('.d-pagefoot'))).toBe('Exported Oct 3, 2026 by Marcus Lee · Internal use Page 1 of 8');
    expect(words(page.querySelector('.proof__strip'))).toBe('Preview Saved theme');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(document.getElementById('export-preview-css')?.getAttribute('href')).toBe('export-preview.css');
  });

  it('checks the accent’s contrast with white text as it is typed', async () => {
    const { fixture, page } = await open();

    type(page, '#hex', '17406e');
    await fixture.whenStable();
    expect(words(page.querySelector('.cstrip'))).toBe('A Class · 01 Overview Readable White text on #17406E is easy to read, in print and on screen. It needs 4.5:1 or more. 10.5:1 Passes');
    expect(page.querySelector('.proof__live')?.textContent?.trim()).toBe('Your changes, not saved');

    type(page, '#hex', '#F2A900');
    await fixture.whenStable();
    expect(page.querySelector('.cstrip')?.classList).toContain('is-fail');
    expect(words(page.querySelector('.cstrip__txt'))).toBe('Too light for white text White on #F2A900 is 2.0:1. It needs 4.5:1 or more; pick a darker colour.');

    type(page, '#hex', '#12');
    await fixture.whenStable();
    expect(words(page.querySelector('.cstrip__txt'))).toBe('Not a colour yet Type six hex digits after #, for example #1D4E89.');
    expect(page.querySelector<HTMLElement>('.proof__desk')!.style.getPropertyValue('--d-accent')).toBe('#111B27');
  });

  it('rounds the ratio down, as the API words it', () => {
    expect(ratioText(contrastWithWhite('#777777'))).toBe('4.4:1');
    expect(ratioText(contrastWithWhite('#111B27'))).toBe('17.3:1');
  });

  it('refuses to save an accent white text can’t be read on, without asking the API', async () => {
    const { fixture, page } = await open();
    type(page, '#hex', '#F2A900');
    await fixture.whenStable();

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await fixture.whenStable();

    expect(words(page.querySelector('#hex-err'))).toBe('The theme wasn’t saved: white text on this accent is 2.0:1. Pick a colour with 4.5:1 or more, such as Plate ink or Link blue.');
    expect(document.activeElement?.id).toBe('hex');
  });

  it('saves the whole theme with the version it read, and says so', async () => {
    const { fixture, page } = await open();
    type(page, '#org', 'Riverton County IT ');
    type(page, '#foot', 'Riverton County IT · Internal use');
    page.querySelector<HTMLButtonElement>('.preset:nth-of-type(2)')!.click();
    page.querySelector<HTMLInputElement>('input[name="fhead"][value="Public Sans"]')!.click();
    page.querySelector<HTMLInputElement>('input[name="paper"][value="a4"]')!.click();
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({
      organizationName: 'Riverton County IT',
      logoId: null,
      accent: '#1D4E89',
      headingFont: 'Public Sans',
      bodyFont: 'Public Sans',
      footerLine: 'Riverton County IT · Internal use',
      paper: 'a4',
      expectedVersion: 3,
    });
    request.flush(saved({ organizationName: 'Riverton County IT', accent: '#1D4E89', headingFont: 'Public Sans', footerLine: 'Riverton County IT · Internal use', paper: 'a4', version: 4 }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--go'))).toBe('Saved Export theme saved. Exports made from now on use it. Files people already downloaded keep the look they were made with.');
    expect(document.activeElement?.id).toBe('tn-saved');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('asks before leaving with unsaved changes, and lists them', async () => {
    const { fixture, page } = await open();
    const unsaved = TestBed.inject(UnsavedChanges);
    expect(await unsaved.canLeave()).toBe(true);
    type(page, '#org', 'Riverton County IT');
    page.querySelector<HTMLInputElement>('input[name="paper"][value="a4"]')!.click();
    await fixture.whenStable();

    const staying = unsaved.canLeave();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-leave-dialog dialog')!;
    expect(dialog.open).toBe(true);
    expect(words(dialog.querySelector('#leave-text'))).toBe('You have 2 unsaved changes to the export theme. VITALS doesn’t keep drafts, so leaving throws them away.');
    expect([...dialog.querySelectorAll('.changes li')].map(words)).toEqual(['Organization Organization name', 'Paper Page size']);
    [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Stay')!.click();
    expect(await staying).toBe(false);

    const leaving = unsaved.canLeave();
    await fixture.whenStable();
    [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Leave and discard')!.click();
    expect(await leaving).toBe(true);
  });

  it('lets the browser ask when the tab closes with unsaved changes', async () => {
    const { fixture, page } = await open();
    const closing = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    expect(closing()).toBe(false);

    type(page, '#foot', 'Internal use');
    await fixture.whenStable();

    expect(closing()).toBe(true);
  });

  it('doesn’t save while a logo is uploading', async () => {
    const { fixture, page } = await open();
    const file = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'riverton-county-logo.png', { type: 'image/png' });
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    const upload = http.expectOne({ method: 'PUT', url: `${URL}/logo` });
    await fixture.whenStable();

    const submit = page.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    expect(submit.getAttribute('aria-disabled')).toBe('true');
    submit.click();
    http.expectNone({ method: 'PUT', url: URL });

    upload.flush({ id: 'logo-1', fileName: 'riverton-county-logo.png', contentType: 'image/png', sizeBytes: 18_000, uploadedAt: '2026-10-03T14:30:00Z', uploadedBy: 'Marcus Lee' });
    await vi.waitFor(() => expect(page.querySelector('.logo__name')).not.toBeNull());
  });

  it('uploads a chosen logo, shows it, and saves the theme with it', async () => {
    const { fixture, page } = await open();
    const file = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'riverton-county-logo.png', { type: 'image/png' });
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });

    input.dispatchEvent(new Event('change'));
    const upload = http.expectOne({ method: 'PUT', url: `${URL}/logo` });
    expect(((upload.request.body as FormData).get('file') as File).name).toBe('riverton-county-logo.png');
    upload.flush({ id: 'logo-1', fileName: 'riverton-county-logo.png', contentType: 'image/png', sizeBytes: 18_000, uploadedAt: '2026-10-03T14:30:00Z', uploadedBy: 'Marcus Lee' });
    await vi.waitFor(() => expect(page.querySelector('.logo__name')?.textContent).toBe('riverton-county-logo.png · PNG · 18 KB'));

    expect(page.querySelector<HTMLImageElement>('.logo__slot img')?.src).toMatch(/^data:image\/png;base64,/);
    expect(page.querySelector<HTMLImageElement>('.d-org img')?.src).toMatch(/^data:image\/png;base64,/);
    expect(toasts).toEqual(['Logo uploaded. Save the theme to use it.']);
    expect(words(page.querySelector('.logo .actions'))).toBe('Replace logo Remove');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const save = http.expectOne({ method: 'PUT', url: URL });
    expect(save.request.body.logoId).toBe('logo-1');
    save.flush(saved({ logo: { id: 'logo-1', fileName: 'riverton-county-logo.png', contentType: 'image/png', sizeBytes: 18_000, uploadedAt: '2026-10-03T14:30:00Z', uploadedBy: 'Marcus Lee' }, version: 4 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLImageElement>('.logo__slot img')?.src).toMatch(/^data:image\/png;base64,/);
  });

  it('refuses an SVG or a logo over 1 MB before uploading it', async () => {
    const { fixture, page } = await open();
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    const choose = async (file: File) => {
      Object.defineProperty(input, 'files', { value: [file], configurable: true });
      input.dispatchEvent(new Event('change'));
      await fixture.whenStable();
      return words(page.querySelector('#logo-err'));
    };

    expect(await choose(new File(['<svg/>'], 'riverton-logo.svg', { type: 'image/svg+xml' }))).toBe('riverton-logo.svg is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that.');
    expect(await choose(new File([new Uint8Array(1024 * 1024 + 1)], 'big.png', { type: 'image/png' }))).toBe('big.png is 1.0 MB; a logo can be up to 1 MB. Save a smaller copy, about 600 px wide, and upload that.');
    http.expectNone(`${URL}/logo`);
  });

  it('shows why the API refused a logo', async () => {
    const { fixture, page } = await open();
    const input = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'wide.png', { type: 'image/png' })], configurable: true });

    input.dispatchEvent(new Event('change'));
    http.expectOne(`${URL}/logo`).flush({ errors: { file: ['The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that.'] } }, { status: 400, statusText: 'Bad Request' });
    await vi.waitFor(() => expect(words(page.querySelector('#logo-err'))).toBe('The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that.'));
    await fixture.whenStable();
    expect(page.querySelector('.logo__name')).toBeNull();
  });

  it('puts the default theme back in the form, to be saved', async () => {
    const { fixture, page } = await open(saved({ organizationName: 'Riverton County IT', accent: '#1F7A5A' }));

    page.querySelector<HTMLButtonElement>('.savebar .btn:not([type="submit"])')!.click();
    await fixture.whenStable();

    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('');
    expect(page.querySelector<HTMLInputElement>('#hex')!.value).toBe('#111B27');
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');
    expect(toasts).toEqual(['Default theme in the form. Save to use it.']);
    expect(page.querySelector<HTMLButtonElement>('.savebar .btn:not([type="submit"])')!.disabled).toBe(true);
  });

  it('says when someone else saved first, and loads theirs on request', async () => {
    const { fixture, page } = await open();
    type(page, '#org', 'Riverton County IT');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http.expectOne({ method: 'PUT', url: URL }).flush({ title: 'Someone else changed the export theme. Reload it and try again.', currentVersion: 4 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err'))).toBe('Not saved The theme wasn’t saved. Someone else changed the export theme. Reload it and try again. Load the saved theme');
    page.querySelector<HTMLButtonElement>('.notice--err .btn')!.click();
    http.expectOne(URL).flush(saved({ organizationName: 'Harbor County', version: 4 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#org')!.value).toBe('Harbor County');
  });
});
~~~~

In `tests/Vitals.Api.Tests/SpaHostingTests.cs`, replace:

~~~~csharp
    [InlineData("index.html", "no-cache")]
    [InlineData("main-NMDA75MU.js", "public, max-age=31536000, immutable")]
~~~~

with:

~~~~csharp
    [InlineData("index.html", "no-cache")]
    [InlineData("export-preview.css", "no-cache")]
    [InlineData("main-NMDA75MU.js", "public, max-age=31536000, immutable")]
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/auth/auth.guard.spec.ts --include src/app/settings/export-theme-page.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS2305: Module '"./auth.guard"' has no exported member 'adminGuard'. 
TS2307: Cannot find module './export-theme-page' or its corresponding type declarations. 
TS2307: Cannot find module './export-theme.service' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The service, the page, its route and its styles**

In `client/angular.json`, replace:

~~~~json
            "styles": [
              "src/styles.css"
            ]
~~~~

with:

~~~~json
            "styles": [
              "src/styles.css",
              {
                "input": "../src/Vitals.Export/Html/export.css",
                "bundleName": "export-preview",
                "inject": false
              }
            ]
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~typescript
import type { Routes } from '@angular/router';
import { authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
~~~~

with:

~~~~typescript
import type { Routes } from '@angular/router';
import { adminGuard, authGuard, signedOutGuard } from './auth/auth.guard';
import { Placeholder } from './shell/placeholder';
~~~~

and replace:

~~~~typescript
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
    ],
~~~~

with:

~~~~typescript
      { path: 'search', component: Placeholder, data: { heading: 'Search' }, title: 'Search' },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
        canActivate: [adminGuard],
        canDeactivate: [unsavedChangesGuard],
        title: 'Export theme',
      },
    ],
~~~~

In `client/src/app/auth/auth.guard.ts`, replace:

~~~~typescript
};

~~~~

with:

~~~~typescript
};

/** Screens for Administrators only (the Export theme page): anyone else goes to the start page. */
export const adminGuard: CanActivateFn = () =>
  inject(AuthService).user()?.roles.includes('Administrator') ? true : inject(Router).createUrlTree(['/']);

~~~~

Create `client/src/app/settings/export-theme-page.ts`:

~~~~typescript
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { fileSize } from '../fields/types/attachment';
import type { Change } from '../records/edit/edit-model';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { CLOCK, formatDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import {
  DEFAULT_THEME,
  type ExportTheme,
  ExportThemes,
  MAX_LOGO_BYTES,
  MIN_CONTRAST,
  type Paper,
  THEME_FONTS,
  contrastWithWhite,
  isColour,
  ratioText,
} from './export-theme.service';

type Font = (typeof THEME_FONTS)[number];

/** The logo in the form: the saved one (served by the API) or one just uploaded (shown from the file itself). */
interface FormLogo {
  readonly id: string;
  readonly name: string;
  readonly src: string;
}

/** What the form holds; compared with the saved theme to know whether anything changed. */
interface ThemeForm {
  readonly organizationName: string;
  readonly logo: FormLogo | null;
  readonly accent: string;
  readonly headingFont: Font;
  readonly bodyFont: Font;
  readonly footerLine: string;
  readonly paper: Paper;
}

const STACKS: Record<Font, string> = {
  'Barlow Condensed': '"Barlow Condensed", "Arial Narrow", sans-serif',
  'Public Sans': '"Public Sans", system-ui, sans-serif',
};

/** The sample's suggested accents, each readable under white text. */
export const PRESETS = [
  { hex: '#111B27', name: 'Plate ink' },
  { hex: '#1D4E89', name: 'Link blue' },
  { hex: '#1F7A5A', name: 'Signal green' },
] as const;

const DEFAULT_FORM: ThemeForm = {
  organizationName: '',
  logo: null,
  accent: DEFAULT_THEME.accent,
  headingFont: DEFAULT_THEME.headingFont,
  bodyFont: DEFAULT_THEME.bodyFont,
  footerLine: '',
  paper: DEFAULT_THEME.paper,
};

function asFont(font: string): Font {
  return (THEME_FONTS as readonly string[]).includes(font) ? (font as Font) : DEFAULT_THEME.headingFont;
}

/** Each part of the form, as the leave dialog lists it when it has changed. */
const PARTS: readonly (Change & { readonly part: keyof ThemeForm })[] = [
  { part: 'organizationName', key: 'organizationName', section: 'Organization', label: 'Organization name' },
  { part: 'logo', key: 'logo', section: 'Organization', label: 'Logo' },
  { part: 'accent', key: 'accent', section: 'Accent colour', label: 'Accent' },
  { part: 'headingFont', key: 'headingFont', section: 'Fonts', label: 'Headings and labels' },
  { part: 'bodyFont', key: 'bodyFont', section: 'Fonts', label: 'Body text' },
  { part: 'footerLine', key: 'footerLine', section: 'Footer', label: 'Footer line' },
  { part: 'paper', key: 'paper', section: 'Paper', label: 'Page size' },
];

/** "riverton-county-logo.png · PNG · 18 KB". */
function logoName(fileName: string, contentType: string, bytes: number): string {
  return `${fileName} · ${contentType === 'image/png' ? 'PNG' : 'JPEG'} · ${fileSize(bytes)}`;
}

/**
 * The Export theme page (sub-project 3 spec 3c; the approved sample export-theme.html), for Administrators: the
 * organization and logo, the accent with its contrast checked as you type, the heading and body fonts VITALS ships,
 * the footer line and the paper, with a live preview of an export's first page drawn with the export's own stylesheet
 * (`src/Vitals.Export/Html/export.css`, built as the export-preview stylesheet and linked when the page first opens).
 * A logo is uploaded when it is chosen and used once the theme is saved. Saving sends the whole theme with the version
 * it was read at. Unsaved changes are protected as an edit page's are (spec 2): leaving the page or signing out asks
 * first ("Leave without saving?"), and closing the tab lets the browser ask.
 */
@Component({
  selector: 'app-export-theme-page',
  imports: [Icon, LeaveDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  template: `
    <section class="screen" aria-labelledby="page-title">
      <div class="page-head">
        <div>
          <p class="eyebrow">Administration <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
          <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Export theme</h1>
          <p class="page-sub">How exported files look to the people who read them. It applies to every export made after you save.</p>
        </div>
        <p class="applies">
          <span>Applies to</span><span class="ftype ftype--img">html</span><span class="ftype ftype--img">pdf</span><span class="ftype ftype--img">docx</span>
          <span>· not</span><span class="ftype ftype--off">md</span><span class="ftype ftype--off">json</span>
        </p>
      </div>

      <div class="notices">
        @if (loadError(); as error) {
          <section class="notice notice--sm notice--err" aria-labelledby="tn-read">
            <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not read</span></div>
            <div class="notice__txt">
              <h2 id="tn-read" tabindex="-1">The export theme couldn’t be read.</h2>
              <p>{{ error }}</p>
            </div>
            <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Try again</button></div>
          </section>
        }
        @if (savedNote()) {
          <section class="notice notice--sm notice--go" aria-labelledby="tn-saved">
            <div class="notice__k"><app-icon name="check" /><span class="notice__small">Saved</span></div>
            <div class="notice__txt">
              <h2 id="tn-saved" tabindex="-1">Export theme saved.</h2>
              <p>Exports made from now on use it. Files people already downloaded keep the look they were made with.</p>
            </div>
          </section>
        }
        @if (saveError(); as error) {
          <section class="notice notice--sm notice--err" aria-labelledby="tn-unsaved">
            <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not saved</span></div>
            <div class="notice__txt">
              <h2 id="tn-unsaved" tabindex="-1">The theme wasn’t saved.</h2>
              <p>{{ error }}</p>
            </div>
            @if (stale()) {
              <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Load the saved theme</button></div>
            }
          </section>
        }
      </div>

      @if (loaded()) {
        <div class="tpage">
          <form class="tform" novalidate (submit)="save($event)">
            <section class="fset" aria-labelledby="t1">
              <div class="fset__head"><span class="rsec__no">01</span><h2 class="rsec__title" id="t1">Organization</h2></div>
              <div class="fset__body">
                <div class="field">
                  <label class="flabel" for="org">Organization name<span class="counter" aria-hidden="true">{{ form().organizationName.length }} / 80</span></label>
                  <input class="input" id="org" maxlength="80" autocomplete="organization" [value]="form().organizationName" (input)="set('organizationName', value($event))" aria-describedby="org-help org-err" [attr.aria-invalid]="errors()['organizationName'] ? 'true' : null">
                  <p class="help" id="org-help">In the header of every page, beside the logo.</p>
                  @if (errors()['organizationName']; as message) {
                    <p class="ferror" id="org-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                  }
                </div>
                <fieldset class="field">
                  <legend class="flabel">Logo <small>Optional</small></legend>
                  <div class="logo">
                    @if (form().logo; as logo) {
                      <div class="logo__slot doc"><img [src]="logo.src" alt="Current logo"></div>
                    } @else {
                      <div class="logo__slot doc is-empty">No logo</div>
                    }
                    <div class="logo__side">
                      @if (form().logo; as logo) {
                        <span class="logo__name">{{ logo.name }}</span>
                      }
                      <div class="actions">
                        <button class="btn btn--sm" type="button" #logoButton [disabled]="uploading()" (click)="logoInput.click()" aria-describedby="logo-help logo-err">
                          <app-icon name="upload" size="xs" />{{ uploading() ? 'Uploading…' : form().logo ? 'Replace logo' : 'Upload logo' }}
                        </button>
                        <input class="sr-only" type="file" #logoInput accept="image/png,image/jpeg" tabindex="-1" aria-hidden="true" (change)="chooseLogo($event)">
                        @if (form().logo) {
                          <button class="btn btn--sm btn--quiet" type="button" (click)="removeLogo()">Remove</button>
                        }
                      </div>
                    </div>
                  </div>
                  <p class="help" id="logo-help">PNG or JPEG, up to 1 MB. Printed about 7 mm high; a wide logo on a white or clear background works best.</p>
                  @if (logoError(); as error) {
                    <p class="ferror" id="logo-err"><app-icon name="alert" size="xs" /><span>{{ error.message }}<span class="ferror__fix">{{ error.fix }}</span></span></p>
                  }
                </fieldset>
              </div>
            </section>

            <section class="fset" aria-labelledby="t2">
              <div class="fset__head"><span class="rsec__no">02</span><h2 class="rsec__title" id="t2">Accent colour</h2></div>
              <div class="fset__body">
                <div class="field">
                  <label class="flabel" for="hex">Accent</label>
                  <div class="accent">
                    <span class="accent__pick"><input type="color" [value]="swatch()" (input)="pickAccent(value($event).toUpperCase())" aria-label="Pick the accent colour"></span>
                    <input class="input" id="hex" #hex maxlength="7" spellcheck="false" autocomplete="off" [value]="form().accent" (input)="typeAccent(value($event))" aria-describedby="hex-help contrast-txt hex-err" [attr.aria-invalid]="hexError() ? 'true' : null">
                    <div class="presets" role="group" aria-label="Suggested colours">
                      <span class="presets__k">Try</span>
                      @for (preset of presets; track preset.hex) {
                        <button class="preset" type="button" [attr.aria-pressed]="preset.hex === form().accent.toUpperCase()" (click)="pickAccent(preset.hex)"><i aria-hidden="true" [style.background]="preset.hex"></i>{{ preset.name }}</button>
                      }
                    </div>
                  </div>
                  <p class="help" id="hex-help">Fills the class letter, the section numbers and the KB plates, always with white text on it. Amber and red keep their meaning for expiry dates and don’t change.</p>
                </div>
                <div class="cstrip" [class.is-pass]="readable()" [class.is-fail]="!readable()">
                  <div class="cstrip__sample doc" aria-hidden="true" [style.--d-accent]="previewAccent()"><b>A</b><span>Class · 01 Overview</span></div>
                  <div class="cstrip__txt" id="contrast-txt" role="status">
                    @if (!colour()) {
                      <strong>Not a colour yet</strong><span>Type six hex digits after #, for example #1D4E89.</span>
                    } @else if (readable()) {
                      <strong>Readable</strong><span>White text on {{ accentText() }} is easy to read, in print and on screen. It needs 4.5:1 or more.</span>
                    } @else {
                      <strong>Too light for white text</strong><span>White on {{ accentText() }} is {{ ratio() }}. It needs 4.5:1 or more; pick a darker colour.</span>
                    }
                  </div>
                  <div class="cstrip__ratio"><b>{{ colour() ? ratio() : '—' }}</b><span>{{ readable() ? 'Passes' : 'Too light' }}</span></div>
                </div>
                @if (hexError(); as error) {
                  <p class="ferror" id="hex-err"><app-icon name="alert" size="xs" /><span>{{ error }}<span class="ferror__fix">Pick a colour with 4.5:1 or more, such as Plate ink or Link blue.</span></span></p>
                }
              </div>
            </section>

            <section class="fset" aria-labelledby="t3">
              <div class="fset__head">
                <span class="rsec__no">03</span><h2 class="rsec__title" id="t3">Fonts</h2>
                <span class="fset__desc">Chosen from the fonts VITALS ships, so a PDF looks the same on every computer. Host names, IPs and code always use Martian Mono.</span>
              </div>
              <div class="fset__body">
                <fieldset class="specpick">
                  <legend class="flabel">Headings and labels</legend>
                  @for (font of fonts; track font) {
                    <label class="spec">
                      <input type="radio" name="fhead" [value]="font" [checked]="form().headingFont === font" (change)="set('headingFont', font)">
                      <span class="spec__aa spec__aa--head" [style.font-family]="stack(font)">Harbor HR</span>
                      <span class="spec__cap"><span>{{ font }}@if (font === 'Barlow Condensed') { {{ ' ' }}<small>· default</small> }</span><span class="spec__lamp" aria-hidden="true"></span></span>
                    </label>
                  }
                </fieldset>
                <fieldset class="specpick">
                  <legend class="flabel">Body text</legend>
                  @for (font of bodyFonts; track font) {
                    <label class="spec">
                      <input type="radio" name="fbody" [value]="font" [checked]="form().bodyFont === font" (change)="set('bodyFont', font)">
                      <span class="spec__aa spec__aa--body" [style.font-family]="stack(font)">Re-apply rule RIV-HR-SFTP, then re-run the export from the job console.</span>
                      <span class="spec__cap"><span>{{ font }}@if (font === 'Public Sans') { {{ ' ' }}<small>· default</small> }</span><span class="spec__lamp" aria-hidden="true"></span></span>
                    </label>
                  }
                </fieldset>
              </div>
            </section>

            <section class="fset" aria-labelledby="t4">
              <div class="fset__head"><span class="rsec__no">04</span><h2 class="rsec__title" id="t4">Footer</h2></div>
              <div class="fset__body">
                <div class="field">
                  <label class="flabel" for="foot">Footer line <small>Optional</small><span class="counter" aria-hidden="true">{{ form().footerLine.length }} / 120</span></label>
                  <input class="input" id="foot" maxlength="120" placeholder="For example: Riverton County IT · Internal use" [value]="form().footerLine" (input)="set('footerLine', value($event))" aria-describedby="foot-help foot-err" [attr.aria-invalid]="errors()['footerLine'] ? 'true' : null">
                  <p class="help" id="foot-help">At the foot of every page, after the export date. Say who may read the file.</p>
                  @if (errors()['footerLine']; as message) {
                    <p class="ferror" id="foot-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                  }
                </div>
              </div>
            </section>

            <section class="fset" aria-labelledby="t5">
              <div class="fset__head">
                <span class="rsec__no">05</span><h2 class="rsec__title" id="t5">Paper</h2>
                <span class="fset__desc">The page size of PDF and Word files, and of an HTML file when it is printed.</span>
              </div>
              <div class="fset__body">
                <fieldset class="specpick">
                  <legend class="flabel">Page size</legend>
                  @for (paper of papers; track paper.value) {
                    <label class="spec">
                      <input type="radio" name="paper" [value]="paper.value" [checked]="form().paper === paper.value" (change)="set('paper', paper.value)">
                      <span class="spec__aa spec__aa--paper">{{ paper.size }}</span>
                      <span class="spec__cap"><span>{{ paper.label }}@if (paper.value === 'letter') { {{ ' ' }}<small>· default</small> }</span><span class="spec__lamp" aria-hidden="true"></span></span>
                    </label>
                  }
                </fieldset>
              </div>
            </section>

            <div class="savebar">
              <div class="savebar__status" role="status">
                @if (dirty()) {
                  <span class="dirty">Unsaved changes</span>
                } @else {
                  <span class="clean">No unsaved changes</span>
                }
              </div>
              <div class="actions tsave">
                <button class="btn" type="button" [disabled]="isDefault() || saving()" (click)="reset()"><app-icon name="retry" />Reset to default</button>
                <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() || uploading() ? 'true' : null">
                  @if (saving()) {
                    <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving…
                  } @else {
                    <app-icon name="check" />Save theme
                  }
                </button>
              </div>
            </div>
          </form>

          <aside class="tprev" aria-labelledby="pv-h">
            <div class="proof">
              <div class="proof__strip"><h2 id="pv-h">Preview</h2><span class="proof__live" [class.is-dirty]="dirty()">{{ dirty() ? 'Your changes, not saved' : 'Saved theme' }}</span></div>
              <div
                class="proof__desk doc"
                role="img"
                aria-label="Sample export page: Harbor HR, page 1, with this theme"
                [style.--d-accent]="previewAccent()"
                [style.--d-f-head]="stack(form().headingFont)"
                [style.--d-f-body]="stack(form().bodyFont)"
                [style.--d-paper-w]="form().paper === 'a4' ? 'var(--d-paper-a4)' : 'var(--d-paper-letter)'"
              >
                <div class="d-desk">
                  <div class="d-sheet">
                    <header class="d-run">
                      <span class="d-org">
                        @if (form().logo; as logo) {
                          <img [src]="logo.src" alt="">
                        }
                        <span class="d-org__name">{{ organization() }}</span>
                      </span>
                      <span>System record · Exported {{ today() }}</span>
                    </header>
                    <section class="d-plate">
                      <div class="d-plate__strip"><span>VITALS · System record</span><span>Vended System template v1</span><span>Exported {{ today() }}</span></div>
                      <div class="d-plate__body">
                        <div class="d-class"><span class="d-class__k">Class</span><span class="d-class__v">A</span><span class="d-class__f">90-day review</span></div>
                        <div class="d-plate__main">
                          <div class="d-plate__title"><h3 class="d-title">Harbor HR</h3><p class="d-plate__desc">Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.</p></div>
                          <dl class="d-cells">
                            <div class="d-cell"><dt class="d-label">ServiceNow CI</dt><dd><span class="d-mono">CI0004127</span><small>Harbor HR Production</small></dd></div>
                            <div class="d-cell"><dt class="d-label">Type</dt><dd>Vended</dd></div>
                            <div class="d-cell"><dt class="d-label">Owner</dt><dd>Dana Whitfield<small>System owner · x4412</small></dd></div>
                          </dl>
                        </div>
                      </div>
                    </section>
                    <section class="d-sec">
                      <h3 class="d-h2"><span class="d-no">03</span>Support contacts</h3>
                      <table class="d-table">
                        <thead><tr><th>Name</th><th>Role</th><th>Phone</th></tr></thead>
                        <tbody>
                          <tr><td><strong>Dana Whitfield</strong></td><td>System owner</td><td><span class="d-mono">x4412</span></td></tr>
                          <tr><td><strong>HRIS Team</strong></td><td>Primary support (team)</td><td><span class="d-mono">x4400</span></td></tr>
                          <tr><td><strong>Northwind Support Desk</strong></td><td>Vendor support</td><td><span class="d-mono">1-800-555-0142</span></td></tr>
                        </tbody>
                      </table>
                    </section>
                    <section class="d-sec">
                      <h3 class="d-h2"><span class="d-no">09</span>Common problems and solutions</h3>
                      <article class="d-kb">
                        <span class="d-kbplate"><span>KB</span><span>0031</span></span>
                        <div>
                          <h4 class="d-kb__title">Payroll export fails with SFTP timeout</h4>
                          <p class="d-kb__meta"><span class="d-chip">Payroll export feed</span><span>Sep 12, 2026 · Marcus Lee</span></p>
                          <dl class="d-kb__body">
                            <dt class="d-label">Solution</dt>
                            <dd>Re-apply rule RIV-HR-SFTP, then run <code>Test-NetConnection sftp.northwind.example -Port 22</code> and re-run the export from the job console.</dd>
                          </dl>
                        </div>
                      </article>
                    </section>
                    <footer class="d-pagefoot"><span>{{ footer() }}</span><b>Page 1 of 8</b></footer>
                  </div>
                </div>
              </div>
              <p class="proof__foot"><app-icon name="info" /><span>Harbor HR’s first page, as a PDF prints it. Files already downloaded keep the theme they were made with.</span></p>
            </div>
          </aside>
        </div>
      }
      <app-leave-dialog name="the export theme" [changes]="changes()" />
    </section>
  `,
})
export class ExportThemePage implements UnsavedWork {
  private readonly themes = inject(ExportThemes);
  private readonly toasts = inject(ToastService);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly hex = viewChild<ElementRef<HTMLInputElement>>('hex');
  private readonly logoButton = viewChild<ElementRef<HTMLButtonElement>>('logoButton');
  private readonly leaveDialog = viewChild(LeaveDialog);

  protected readonly fonts = THEME_FONTS;
  protected readonly bodyFonts = [...THEME_FONTS].reverse() as Font[];
  protected readonly presets = PRESETS;
  protected readonly papers = [
    { value: 'letter' as Paper, label: 'Letter', size: '8.5 × 11 in' },
    { value: 'a4' as Paper, label: 'A4', size: '210 × 297 mm' },
  ];

  /** The theme as saved (or read), with its version: what "unsaved changes" compares with. */
  private readonly saved = signal<ExportTheme | null>(null);
  private readonly savedForm = signal<ThemeForm>(DEFAULT_FORM);

  protected readonly form = signal<ThemeForm>(DEFAULT_FORM);
  protected readonly loaded = computed(() => this.saved() !== null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly uploading = signal(false);
  protected readonly savedNote = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly stale = signal(false);
  protected readonly hexError = signal<string | null>(null);
  protected readonly logoError = signal<{ message: string; fix: string } | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});

  protected readonly colour = computed(() => isColour(this.form().accent));
  protected readonly ratioValue = computed(() => (this.colour() ? contrastWithWhite(this.form().accent) : 0));
  protected readonly ratio = computed(() => ratioText(this.ratioValue()));
  protected readonly readable = computed(() => this.colour() && this.ratioValue() >= MIN_CONTRAST);
  protected readonly accentText = computed(() => this.form().accent.toUpperCase());

  /** While a hex is half typed, the preview keeps the saved accent. */
  protected readonly previewAccent = computed(() => (this.colour() ? this.form().accent.toUpperCase() : this.savedForm().accent.toUpperCase()));
  protected readonly swatch = computed(() => this.previewAccent().toLowerCase());

  protected readonly dirty = computed(() => !same(this.form(), this.savedForm()));

  /** What differs from the saved theme, for the leave dialog. */
  protected readonly changes = computed<readonly Change[]>(() => {
    const form = this.form();
    const savedForm = this.savedForm();
    return PARTS.filter(({ part }) => !same({ ...savedForm, [part]: form[part] }, savedForm));
  });
  protected readonly isDefault = computed(() => same(this.form(), DEFAULT_FORM));
  protected readonly organization = computed(() => this.form().organizationName.trim() || 'VITALS');
  protected readonly today = computed(() => formatDay(this.now().toISOString().slice(0, 10)));
  protected readonly footer = computed(() => {
    const line = this.form().footerLine.trim();
    return `Exported ${this.today()} by ${this.auth.user()?.displayName ?? 'you'}${line ? ` · ${line}` : ''}`;
  });

  constructor() {
    linkPreviewStyles(inject(DOCUMENT));
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    void this.load();
  }

  /** Changes not saved, or a logo still uploading. */
  hasUnsavedChanges(): boolean {
    return this.dirty() || this.uploading();
  }

  /** Asks before the page goes ("Leave without saving?"); true to leave. */
  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.hasUnsavedChanges());
  }

  /** Closing or reloading the tab with unsaved changes: the browser asks with its own words. */
  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  async load(): Promise<void> {
    this.loadError.set(null);
    this.saveError.set(null);
    this.stale.set(false);
    try {
      this.adopt(await this.themes.load());
    } catch (error) {
      this.loadError.set(loadFailure(error));
      this.focusNotice();
    }
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected stack(font: string): string {
    return STACKS[asFont(font)];
  }

  protected set<K extends keyof ThemeForm>(key: K, value: ThemeForm[K]): void {
    this.form.update((form) => ({ ...form, [key]: value }));
    this.errors.update((errors) => ({ ...errors, [key]: '' }));
    this.savedNote.set(false);
  }

  /** The hex as typed: a leading # is added when it is missing. */
  protected typeAccent(text: string): void {
    const value = text.trim();
    this.set('accent', value && !value.startsWith('#') ? `#${value}` : value);
    this.hexError.set(null);
  }

  protected pickAccent(hex: string): void {
    this.set('accent', hex);
    this.hexError.set(null);
    const input = this.hex()?.nativeElement;
    if (input) {
      input.value = hex;
    }
  }

  /**
   * A chosen logo is checked here first (PNG or JPEG, up to 1 MB; the API checks again, and its pixel size), then
   * uploaded, and shown from the file itself until the theme is saved.
   */
  protected async chooseLogo(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }

    this.logoError.set(null);
    const svg = /svg/.test(file.type) || /\.svgz?$/i.test(file.name);
    if (!/^image\/(png|jpeg)$/.test(file.type) || svg) {
      this.logoError.set(
        svg
          ? { message: `${file.name} is an SVG, and exports never embed SVG.`, fix: 'Save it as a PNG (about 600 px wide) and upload that.' }
          : { message: `${file.name} isn’t a PNG or JPEG.`, fix: 'Save it as PNG or JPEG and upload that.' },
      );
      return;
    }

    if (file.size > MAX_LOGO_BYTES) {
      this.logoError.set({ message: `${file.name} is ${(file.size / 1048576).toFixed(1)} MB; a logo can be up to 1 MB.`, fix: 'Save a smaller copy, about 600 px wide, and upload that.' });
      return;
    }

    this.uploading.set(true);
    try {
      const [logo, src] = await Promise.all([this.themes.uploadLogo(file), dataUrl(file)]);
      this.set('logo', { id: logo.id, name: logoName(logo.fileName, logo.contentType, logo.sizeBytes), src });
      this.toasts.show('Logo uploaded. Save the theme to use it.');
    } catch (error) {
      const message = validationErrors(error)?.['file']?.[0] ?? actionFailure(error, 'change the export theme');
      this.logoError.set({ message, fix: '' });
    } finally {
      this.uploading.set(false);
    }
  }

  protected removeLogo(): void {
    this.set('logo', null);
    this.logoError.set(null);
    afterNextRender(() => this.logoButton()?.nativeElement.focus(), { injector: this.injector });
  }

  protected reset(): void {
    this.form.set(DEFAULT_FORM);
    this.errors.set({});
    this.hexError.set(null);
    this.logoError.set(null);
    this.savedNote.set(false);
    this.toasts.show('Default theme in the form. Save to use it.');
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const saved = this.saved();
    // While a logo uploads, saving waits for it: the theme would be saved with the logo it had.
    if (this.saving() || this.uploading() || !saved) {
      return;
    }

    const form = this.form();
    this.savedNote.set(false);
    this.saveError.set(null);
    if (!this.readable()) {
      this.hexError.set(`The theme wasn’t saved: white text on this accent is ${this.colour() ? this.ratio() : 'not a colour'}.`);
      this.hex()?.nativeElement.focus();
      return;
    }

    this.saving.set(true);
    try {
      const theme = await this.themes.save({
        organizationName: form.organizationName.trim() || null,
        logoId: form.logo?.id ?? null,
        accent: form.accent.toUpperCase(),
        headingFont: form.headingFont,
        bodyFont: form.bodyFont,
        footerLine: form.footerLine.trim() || null,
        paper: form.paper,
        expectedVersion: saved.version,
      });
      this.adopt(theme, form.logo);
      this.savedNote.set(true);
      this.focusNotice();
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  /** The API refused the save: its reasons go to their fields, anything else to the notice. */
  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      const first = (key: string) => errors[key]?.[0] ?? '';
      this.errors.set({ organizationName: first('organizationName'), footerLine: first('footerLine') });
      if (first('accent')) {
        this.hexError.set(first('accent'));
      }

      if (first('logoId')) {
        this.logoError.set({ message: first('logoId'), fix: '' });
      }

      this.saveError.set(Object.values(errors).flat().join(' '));
    } else {
      this.stale.set(error instanceof HttpErrorResponse && error.status === 409);
      this.saveError.set(actionFailure(error, 'change the export theme'));
    }

    this.focusNotice();
  }

  /** The theme read or saved: the form shows it, and nothing is unsaved. A logo just saved keeps its picture. */
  private adopt(theme: ExportTheme, logo: FormLogo | null = null): void {
    const form: ThemeForm = {
      organizationName: theme.organizationName ?? '',
      logo: theme.logo ? { id: theme.logo.id, name: logoName(theme.logo.fileName, theme.logo.contentType, theme.logo.sizeBytes), src: logo?.id === theme.logo.id ? logo.src : this.themes.logoUrl(theme.logo) } : null,
      accent: theme.accent,
      headingFont: asFont(theme.headingFont),
      bodyFont: asFont(theme.bodyFont),
      footerLine: theme.footerLine ?? '',
      paper: theme.paper === 'a4' ? 'a4' : 'letter',
    };
    this.saved.set(theme);
    this.savedForm.set(form);
    this.form.set(form);
    this.errors.set({});
    this.hexError.set(null);
  }

  private focusNotice(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.notices h2')?.focus(), { injector: this.injector });
  }
}

/**
 * The export's stylesheet, scoped to .doc, for the preview: linked once, and kept for the rest of the visit. Its only
 * rules outside .doc are its print rules and the same reduced-motion rule the app's own base.css has, so it changes
 * nothing else in the app. The API sends it with no-cache, as it is not renamed by each build.
 */
export function linkPreviewStyles(document: Document): void {
  if (!document.getElementById('export-preview-css')) {
    const link = document.createElement('link');
    link.id = 'export-preview-css';
    link.rel = 'stylesheet';
    link.href = 'export-preview.css';
    document.head.append(link);
  }
}

/** Two forms say the same theme (the logo by its id). */
function same(a: ThemeForm, b: ThemeForm): boolean {
  return (
    a.organizationName.trim() === b.organizationName.trim() &&
    (a.logo?.id ?? null) === (b.logo?.id ?? null) &&
    a.accent.toUpperCase() === b.accent.toUpperCase() &&
    a.headingFont === b.headingFont &&
    a.bodyFont === b.bodyFont &&
    a.footerLine.trim() === b.footerLine.trim() &&
    a.paper === b.paper
  );
}

/** A file's content as a data: address (the app's policy allows data: images, not blob: ones). */
function dataUrl(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(file);
  });
}
~~~~

Create `client/src/app/settings/export-theme.service.ts`:

~~~~typescript
import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type Schemas } from '../api/types';

export type ExportTheme = Schemas['ExportThemeResponse'];
export type ExportThemeLogo = Schemas['ExportThemeLogoResponse'];
export type UpdateExportTheme = Schemas['UpdateExportThemeRequest'];

/** Letter or A4, as the API names them. */
export type Paper = 'letter' | 'a4';

/** The fonts a theme may choose (the API's ThemeRules.Fonts). */
export const THEME_FONTS = ['Barlow Condensed', 'Public Sans'] as const;

/** The contrast white text needs on the accent (WCAG 2.2 AA, as the API checks it). */
export const MIN_CONTRAST = 4.5;

/** The largest logo the API takes. */
export const MAX_LOGO_BYTES = 1024 * 1024;

/** The theme every export uses until an Administrator saves one: Direction A, no organization, Letter paper. */
export const DEFAULT_THEME = {
  organizationName: null,
  logo: null,
  accent: '#111B27',
  headingFont: 'Barlow Condensed',
  bodyFont: 'Public Sans',
  footerLine: null,
  paper: 'letter',
} as const;

/** True for "#RRGGBB". */
export function isColour(value: string): boolean {
  return /^#[0-9A-Fa-f]{6}$/.test(value);
}

/** The contrast of white text on a "#RRGGBB" colour, from 1 to 21 (WCAG's relative luminance). */
export function contrastWithWhite(hex: string): number {
  const channel = (at: number) => {
    const c = parseInt(hex.slice(at, at + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
  };
  const luminance = 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
  return 1.05 / (luminance + 0.05);
}

/** "17.3:1", rounded down as the API words it, so a ratio just short of 4.5 never reads "4.5:1". */
export function ratioText(ratio: number): string {
  return `${(Math.floor(ratio * 10) / 10).toFixed(1)}:1`;
}

/**
 * The export theme (sub-project 3 spec 3c): `GET settings/export-theme` for everyone (the export dialog's paper, the
 * page's form), `PUT settings/export-theme` and `PUT settings/export-theme/logo` for Administrators. The theme last read
 * or saved is kept, so the export dialog knows the paper without asking again.
 */
@Injectable({ providedIn: 'root' })
export class ExportThemes {
  private readonly http = inject(HttpClient);
  private readonly last = signal<ExportTheme | null>(null);

  /** The theme last read or saved, or null before the first read. */
  readonly current = this.last.asReadonly();

  async load(): Promise<ExportTheme> {
    const theme = await firstValueFrom(this.http.get<ExportTheme>(`${apiBase}/settings/export-theme`));
    this.last.set(theme);
    return theme;
  }

  /** Reads the theme once; later calls are answered from the first read (or the last save). */
  async ensure(): Promise<ExportTheme> {
    return this.last() ?? this.load();
  }

  async save(theme: UpdateExportTheme): Promise<ExportTheme> {
    const saved = await firstValueFrom(this.http.put<ExportTheme>(`${apiBase}/settings/export-theme`, theme));
    this.last.set(saved);
    return saved;
  }

  /** Uploads a logo for the next save, which names it by its id. */
  uploadLogo(file: File): Promise<ExportThemeLogo> {
    const form = new FormData();
    form.append('file', file, file.name);
    return firstValueFrom(this.http.put<ExportThemeLogo>(`${apiBase}/settings/export-theme/logo`, form));
  }

  /** Where the saved logo is served (the id makes a new logo a new address). */
  logoUrl(logo: ExportThemeLogo): string {
    return `${apiBase}/settings/export-theme/logo?v=${encodeURIComponent(logo.id)}`;
  }
}
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~typescript
export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'monitor' | 'moon' | 'olist' | 'plus' | 'retry' | 'search'
  | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x';

~~~~

with:

~~~~typescript
export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'logout' | 'monitor' | 'moon' | 'olist' | 'palette' | 'plus'
  | 'retry' | 'search' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';

~~~~

and replace:

~~~~typescript
        @case ('chevl') { <svg:path d="M15 6l-6 6 6 6"/> }
        @case ('code') { <svg:path d="M8 7l-5 5 5 5M16 7l5 5-5 5"/> }
~~~~

with:

~~~~typescript
        @case ('chevl') { <svg:path d="M15 6l-6 6 6 6"/> }
        @case ('clock') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M12 7v5l3 2"/> }
        @case ('code') { <svg:path d="M8 7l-5 5 5 5M16 7l5 5-5 5"/> }
~~~~

and replace:

~~~~typescript
        @case ('image') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:circle cx="9" cy="10" r="2"/><svg:path d="M21 16l-5-5-8 9"/> }
        @case ('italic') { <svg:path d="M11 4h8M5 20h8M15 4L9 20"/> }
~~~~

with:

~~~~typescript
        @case ('image') { <svg:rect x="3" y="4" width="18" height="16" rx="1"/><svg:circle cx="9" cy="10" r="2"/><svg:path d="M21 16l-5-5-8 9"/> }
        @case ('info') { <svg:circle cx="12" cy="12" r="9"/><svg:path d="M12 11v6M12 7.5v.2"/> }
        @case ('italic') { <svg:path d="M11 4h8M5 20h8M15 4L9 20"/> }
~~~~

and replace:

~~~~typescript
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
~~~~

with:

~~~~typescript
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('logout') { <svg:path d="M15 4h4v16h-4"/><svg:path d="M10 8l-4 4 4 4M6 12h11"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
        @case ('palette') { <svg:path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><svg:circle cx="7.5" cy="11" r="1.2"/><svg:circle cx="10" cy="7" r="1.2"/><svg:circle cx="15" cy="7.5" r="1.2"/> }
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
~~~~

and replace:

~~~~typescript
        @case ('x') { <svg:path d="M6 6l12 12M18 6L6 18"/> }
      }
~~~~

with:

~~~~typescript
        @case ('x') { <svg:path d="M6 6l12 12M18 6L6 18"/> }
        @case ('zip') { <svg:path d="M6 3h8l5 5v13H6z"/><svg:path d="M14 3v5h5"/><svg:path d="M10 6h2M10 9h2M10 12h2M10 15h2v3h-2z"/> }
      }
~~~~

In `client/src/styles.css`, replace:

~~~~css
@import './styles/exports.css';
~~~~

with:

~~~~css
@import './styles/exports.css';
@import './styles/settings.css';
~~~~

Create `client/src/styles/settings.css`:

~~~~css
/* =====================================================================
   SUB-PROJECT 3c: THE EXPORT THEME PAGE
   From the approved sample docs/design-samples/sub-project-3/export-theme.html
   ("EXPORT THEME PAGE"). The preview is drawn with the export's own
   stylesheet (src/Vitals.Export/Html/export.css), which the page loads.
   ===================================================================== */
.tpage { display: grid; grid-template-columns: minmax(0, var(--theme-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
.tform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
.tprev { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); min-width: 0; }
.adminbadge { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-2); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-ink); vertical-align: middle; }
.applies { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; font-size: var(--fs-sm); color: var(--c-steel); }
.applies .ftype { width: auto; min-width: var(--cls-md); height: var(--cls-sm); padding: 0 var(--s-1); }
.applies .ftype--off { border-style: dashed; color: var(--c-steel); background: transparent; }

/* Logo: a plate that holds the picture, or an empty slot */
.logo { display: grid; grid-template-columns: var(--logo-slot-w) minmax(0, 1fr); gap: var(--s-3) var(--s-4); align-items: center; }
.logo .logo__slot { display: grid; place-items: center; width: var(--logo-slot-w); height: var(--logo-slot-h); padding: var(--s-2); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--d-paper); overflow: hidden; }
/* The slot and the contrast sample carry .doc (they show paper and the theme's accent in either app theme): their own
   backgrounds outrank the export sheet's .doc rule, which the preview's stylesheet brings in later */
.logo__slot img { display: block; max-width: 100%; max-height: 100%; }
.logo .logo__slot.is-empty { border: var(--line-2) dashed var(--c-hairline-strong); background: var(--c-panel); font: 700 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.logo__side { display: flex; flex-direction: column; gap: var(--s-2); min-width: 0; }
.logo__name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }

/* Accent: swatch, hex, presets, and the contrast strip */
.accent { display: flex; flex-wrap: wrap; gap: var(--s-2); align-items: center; }
.accent__pick { position: relative; width: var(--control-h); height: var(--control-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); overflow: hidden; flex: none; }
.accent__pick input { position: absolute; inset: calc(-1 * var(--s-2)); width: calc(100% + var(--s-4)); height: calc(100% + var(--s-4)); border: 0; padding: 0; cursor: pointer; }
.accent__pick:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
.accent .input { width: calc(var(--control-h) * 3.6); font-family: var(--f-mono); font-size: var(--fs-mono); text-transform: uppercase; }
.presets { display: flex; gap: var(--s-1); flex-wrap: wrap; align-items: center; }
.presets__k { font-size: var(--fs-sm); color: var(--c-steel); margin-right: var(--s-1); }
.preset { display: inline-flex; align-items: center; gap: var(--s-1); height: var(--control-h-sm); padding: 0 var(--s-2) 0 var(--s-1); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink); font-size: var(--fs-xs); white-space: nowrap; }
.preset i { width: var(--s-4); height: var(--s-4); border-radius: var(--r-1); border: var(--line) solid var(--c-hairline-strong); }
.preset:hover { border-color: var(--c-ink); }
.preset[aria-pressed="true"] { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
.cstrip { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: stretch; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); }
.cstrip .cstrip__sample { display: flex; align-items: center; gap: var(--s-3); padding: var(--s-2) var(--s-4); background: var(--d-accent); color: var(--d-on-accent); min-width: calc(var(--logo-slot-w) + var(--s-6)); border-right: var(--line-2) solid var(--c-plate-edge); }
.cstrip__sample b { font: 700 var(--fs-2xl)/0.9 var(--f-label); }
.cstrip__sample span { font: 700 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.cstrip__txt { padding: var(--s-2) var(--s-4); display: flex; flex-direction: column; justify-content: center; gap: var(--s-0); font-size: var(--fs-sm); min-width: 0; }
.cstrip__txt strong { font-size: var(--fs-md); }
.cstrip__txt span { color: var(--c-steel); }
.cstrip__ratio { display: flex; flex-direction: column; align-items: center; justify-content: center; padding: var(--s-2) var(--s-4); border-left: var(--line) solid var(--c-hairline); min-width: calc(var(--dtag-w) + var(--s-6)); }
.cstrip__ratio b { font: 700 var(--fs-xl)/1 var(--f-label); font-variant-numeric: tabular-nums; }
.cstrip__ratio span { font: 700 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
.cstrip.is-pass .cstrip__ratio { background: var(--c-go-soft); color: var(--c-go); }
.cstrip.is-pass .cstrip__ratio b { color: var(--c-ink); }
.cstrip.is-fail { border-color: var(--c-red); }
.cstrip.is-fail .cstrip__ratio { background: var(--c-red); color: var(--c-on-red); }

/* Fonts and paper: specimen plates */
.specpick { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-2); border: 0; padding: 0; margin: 0; min-width: 0; }
.specpick > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; grid-column: 1 / -1; }
.spec { position: relative; display: grid; grid-template-rows: var(--specimen-h) auto; border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; overflow: hidden; }
.spec input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
.spec__aa { display: flex; align-items: center; padding: 0 var(--s-3); border-bottom: var(--line) solid var(--c-hairline); background: var(--c-panel); color: var(--c-ink); overflow: hidden; white-space: nowrap; }
.spec__aa--head { font-weight: 700; font-size: var(--fs-2xl); letter-spacing: 0.005em; }
.spec__aa--body { font-weight: 400; font-size: var(--fs-md); line-height: 1.4; white-space: normal; }
.spec__aa--paper { font: 500 var(--fs-md)/1.4 var(--f-mono); }
.spec__cap { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); padding: var(--s-2) var(--s-3); font-size: var(--fs-sm); font-weight: 600; }
.spec__cap small { font-weight: 400; color: var(--c-steel); font-size: var(--fs-xs); }
.spec__lamp { width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); flex: none; }
.spec:hover { border-color: var(--c-ink); }
.spec:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); }
.spec:has(input:checked) .spec__cap { background: var(--c-link-soft); }
.spec:has(input:checked) .spec__lamp { background: var(--c-amber); border-color: var(--c-amber-line); }
.spec:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }

/* The proof: a sample export page, at reduced size, redrawn as you type */
.proof { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); box-shadow: var(--sh-1); }
.proof__strip { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
.proof__strip h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.proof__live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
.proof__live::before { content: ""; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
.proof__live.is-dirty::before { background: var(--c-amber); }
.proof__desk { overflow: hidden; }
.proof__desk .d-desk { zoom: var(--preview-zoom); padding: var(--s-6) var(--s-6) var(--s-7); }
.proof__desk .d-sheet { gap: var(--d-s-5); }
/* The preview's footer stands in for the page margin */
.proof .d-pagefoot { display: flex; justify-content: space-between; gap: var(--d-s-4); padding-top: var(--d-s-2); border-top: var(--d-line) solid var(--d-hair); font: 400 var(--d-fs-xs)/1.4 var(--d-f-body); color: var(--d-steel); }
.proof .d-pagefoot b { font: 500 var(--d-fs-mono-sm)/1.4 var(--d-f-mono); color: var(--d-ink); white-space: nowrap; }
.proof__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
.proof__foot .ico { margin-top: var(--s-0); flex: none; }
.tsave { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }

@media (max-width: 1280px) {
  :root { --theme-form-w: 480px; --preview-zoom: 0.52; }
}
@media (max-width: 1100px) {
  .tpage { grid-template-columns: minmax(0, 1fr); }
  .tprev { position: static; order: -1; }
  :root { --preview-zoom: 0.6; }
}
@media (max-width: 700px) {
  :root { --preview-zoom: 0.44; }
  .logo { grid-template-columns: minmax(0, 1fr); }
  .cstrip { grid-template-columns: minmax(0, 1fr) auto; }
  .cstrip__sample { grid-column: 1 / -1; border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); }
}
@media (max-width: 520px) {
  .specpick { grid-template-columns: minmax(0, 1fr); }
  :root { --preview-zoom: 0.4; }
  .tsave .btn { flex: 1 1 auto; }
}
@media (forced-colors: active) {
  .spec:has(input:checked), .preset[aria-pressed="true"] { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
  .spec:has(input:checked) .spec__lamp, .proof__live::before { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
  .spec:has(input:focus-visible), .accent__pick:has(input:focus-visible) { outline: var(--line-2) solid CanvasText; outline-offset: var(--line-2); }
  .cstrip__sample { forced-color-adjust: none; }
}
~~~~

In `client/src/styles/tokens.css`, replace:

~~~~css
  --fcard-k: 48px;
}
~~~~

with:

~~~~css
  --fcard-k: 48px;
}

/* Sub-project 3c sizes, from the same samples: the on-call and account menus, the bulk export's ticks and the Export
   theme page. */
:root {
  --xmenu-w: 320px;
  --job-tick-h: 22px;
  --theme-form-w: 560px;
  --preview-zoom: 0.62;
  --specimen-h: 64px;
  --logo-slot-w: 168px;
  --logo-slot-h: 56px;
}
~~~~

In `src/Vitals.Api/Hosting/SpaHosting.cs`, replace:

~~~~csharp
    public const string IndexFile = "index.html";

~~~~

with:

~~~~csharp
    public const string IndexFile = "index.html";

    /// <summary>The export stylesheet, built unhashed for the Export theme page's preview (angular.json, bundle "export-preview").</summary>
    public const string ExportPreviewFile = "export-preview.css";

~~~~

and replace:

~~~~csharp
    /// <summary>
    /// The Cache-Control a file of the client gets, by its path under wwwroot: none for index.html, a year for the
    /// build's own hashed outputs (<c>main-</c>, <c>chunk-</c>, <c>styles-</c> and <c>polyfills-</c> files in the root,
    /// and the hashed files under <c>media/</c>), the browser's own rules for anything else, such as a hand-named
    /// <c>logo-DARKMODE.svg</c> that could change under the same name.
    /// </summary>
~~~~

with:

~~~~csharp
    /// <summary>
    /// The Cache-Control a file of the client gets, by its path under wwwroot: none for index.html and for
    /// export-preview.css (the export stylesheet the Export theme page links, unhashed, so a new version must be fetched
    /// again), a year for the build's own hashed outputs (<c>main-</c>, <c>chunk-</c>, <c>styles-</c> and
    /// <c>polyfills-</c> files in the root, and the hashed files under <c>media/</c>), the browser's own rules for
    /// anything else, such as a hand-named <c>logo-DARKMODE.svg</c> that could change under the same name.
    /// </summary>
~~~~

and replace:

~~~~csharp
        var path = relativePath.TrimStart('/');
        return string.Equals(path, IndexFile, StringComparison.OrdinalIgnoreCase) ? "no-cache"
            : BuildOutput().IsMatch(path) ? "public, max-age=31536000, immutable"
~~~~

with:

~~~~csharp
        var path = relativePath.TrimStart('/');
        return string.Equals(path, IndexFile, StringComparison.OrdinalIgnoreCase) || string.Equals(path, ExportPreviewFile, StringComparison.OrdinalIgnoreCase) ? "no-cache"
            : BuildOutput().IsMatch(path) ? "public, max-age=31536000, immutable"
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "export-preview|WARNING|ERROR|index.html" | sed -E "s/ +\| +[0-9.]+ kB.*//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:   143, Skipped:     0, Total:   143
Passed!  - Failed:     0, Passed:   543, Skipped:     0, Total:   543
Passed!  - Failed:     0, Passed:   652, Skipped:     0, Total:   652
Passed!  - Failed:     0, Passed:   711, Skipped:     0, Total:   711
      Tests  613 passed (613)
All files pass linting.
export-preview.css  | export-preview
index.html has no inline scripts or event handlers.
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/angular.json client/src/app/app.routes.ts client/src/app/auth/auth.guard.ts client/src/app/settings/export-theme-page.ts client/src/app/settings/export-theme.service.ts client/src/app/shared/icon.ts client/src/styles.css client/src/styles/settings.css client/src/styles/tokens.css src/Vitals.Api/Hosting/SpaHosting.cs
git add client/src/app/auth/auth.guard.spec.ts client/src/app/settings/export-theme-page.spec.ts tests/Vitals.Api.Tests/SpaHostingTests.cs
git commit -q -F - <<'EOF'
feat(client): the Export theme page, with its live preview, for Administrators

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 4: An account menu for Administrators; the export dialog names the theme's paper

Decisions 30 and 31. An Administrator's name in the top bar opens the sample's account menu (Administration: Export
theme; Sign out), keyboard and all; everyone else keeps the Sign out button. The export dialog reads the theme once and
says "A4 pages" when the theme's paper is A4. The reading spec signs out through the menu, so Step 4 runs it with
Playwright, and the production build shows the initial bundle within its new budget.

**Files:**
- Modify: `client/angular.json`, `client/e2e/reading.spec.ts`, `client/src/app/records/export-dialog.spec.ts`, `client/src/app/records/export-dialog.ts`, `client/src/app/records/record-page.spec.ts`, `client/src/app/shell/shell.spec.ts`, `client/src/app/shell/shell.ts`, `client/src/styles/settings.css`

- [ ] **Step 1: Write the failing tests**

In `client/e2e/reading.spec.ts`, replace:

~~~~typescript
  await chooseTheme(page, 'Dark');
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/sign-in/);
~~~~

with:

~~~~typescript
  await chooseTheme(page, 'Dark');
  await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
  await page.getByRole('menuitem', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/sign-in/);
~~~~

In `client/src/app/records/export-dialog.spec.ts`, replace:

~~~~typescript
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
~~~~

with:

~~~~typescript
import { CLOCK } from '../shared/dates';
import { DEFAULT_THEME, ExportThemes } from '../settings/export-theme.service';
import { ToastService } from '../shared/toast.service';
~~~~

and replace:

~~~~typescript

  async function open(change?: (host: Host) => void) {
    const fixture = TestBed.createComponent(Host);
~~~~

with:

~~~~typescript

  async function open(change?: (host: Host) => void, paper: 'letter' | 'a4' = 'letter') {
    const fixture = TestBed.createComponent(Host);
~~~~

and replace:

~~~~typescript
    fixture.componentInstance.dialog().open();
    await fixture.whenStable();
~~~~

with:

~~~~typescript
    fixture.componentInstance.dialog().open();
    http.match('/api/v1/settings/export-theme').forEach((request) => request.flush({ ...DEFAULT_THEME, paper, version: 0 }));
    await fixture.whenStable();
~~~~

and replace:

~~~~typescript
    expect(lines(dialog)).not.toContain('Certificates and secrets , left out Left out; the file says so');
  });
~~~~

with:

~~~~typescript
    expect(lines(dialog)).not.toContain('Certificates and secrets , left out Left out; the file says so');
  });

  it('says a PDF’s pages are the export theme’s paper, reading the theme once', async () => {
    const { fixture, dialog } = await open(undefined, 'a4');

    dialog.querySelector<HTMLInputElement>('input[value="pdf"]')!.click();
    await fixture.whenStable();
    expect(words(dialog.querySelector('.xlabel__what'))).toBe('A4 pages, with page numbers');
    fixture.componentInstance.dialog().open();
    http.expectNone('/api/v1/settings/export-theme');
    expect(TestBed.inject(ExportThemes).current()?.paper).toBe('a4');
  });
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~typescript
    exportButton.click();
    await harness.fixture.whenStable();
~~~~

with:

~~~~typescript
    exportButton.click();
    http.expectOne('/api/v1/settings/export-theme').flush({ organizationName: null, logo: null, accent: '#111B27', headingFont: 'Barlow Condensed', bodyFont: 'Public Sans', footerLine: null, paper: 'letter', version: 0 });
    await harness.fixture.whenStable();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~typescript
  });
});
~~~~

with:

~~~~typescript
  });

  describe('for an Administrator', () => {
    beforeEach(() => user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor', 'Administrator'] }));
    afterEach(() => user.set({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] }));

    async function shell() {
      const fixture = TestBed.createComponent(Shell);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      return { fixture, page, button: page.querySelector<HTMLButtonElement>('.user__btn')! };
    }

    it('makes the name an account menu instead of a Sign out button', async () => {
      const { page, button } = await shell();

      expect(button.getAttribute('aria-label')).toBe('Marcus Lee, Administrator, account menu');
      expect(button.getAttribute('aria-haspopup')).toBe('menu');
      expect(button.getAttribute('aria-expanded')).toBe('false');
      expect(page.querySelector('.topbar > .btn')).toBeNull();
      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('opens on the Export theme page and Sign out, with the first item focused', async () => {
      const { fixture, page, button } = await shell();

      button.click();
      await fixture.whenStable();

      const menu = page.querySelector('[role="menu"]')!;
      expect(button.getAttribute('aria-expanded')).toBe('true');
      expect(menu.getAttribute('aria-labelledby')).toBe('account-button');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Export theme', 'Sign out']);
      expect(menu.querySelector('a[role="menuitem"]')?.getAttribute('href')).toBe('/settings/export-theme');
      expect(menu.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Administration');
      expect([...menu.children].every((child) => child.matches('[role="group"], [role="menuitem"], [role="separator"]'))).toBe(true);
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
      const { fixture, page, button } = await shell();
      button.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }));
      await fixture.whenStable();
      expect(document.activeElement?.textContent?.trim()).toBe('Sign out');

      const menu = page.querySelector('[role="menu"]')!;
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(button);
    });

    it('closes when something else is clicked', async () => {
      const { fixture, page, button } = await shell();
      button.click();
      await fixture.whenStable();

      page.querySelector<HTMLElement>('main')!.click();
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('signs out from the menu', async () => {
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      const { fixture, page, button } = await shell();
      button.click();
      await fixture.whenStable();

      page.querySelector<HTMLButtonElement>('button[role="menuitem"]')!.click();
      await fixture.whenStable();

      expect(signOut).toHaveBeenCalled();
      expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
    });
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/export-dialog.spec.ts --include src/app/records/record-page.spec.ts --include src/app/shell/shell.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
Tests  7 failed | 59 passed (66)
~~~~

- [ ] **Step 3: The menu, its styles, and the dialog's paper**

In `client/angular.json`, replace:

~~~~json
                  "type": "initial",
                  "maximumWarning": "500kB",
                  "maximumError": "1MB"
~~~~

with:

~~~~json
                  "type": "initial",
                  "maximumWarning": "550kB",
                  "maximumError": "1MB"
~~~~

In `client/src/app/records/export-dialog.ts`, replace:

~~~~typescript
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
~~~~

with:

~~~~typescript
import { actionFailure } from '../shared/problems';
import { ExportThemes } from '../settings/export-theme.service';
import { ToastService } from '../shared/toast.service';
~~~~

and replace:

~~~~typescript
                <legend class="flabel">Format</legend>
                @for (f of formats; track f.value) {
                  <label class="fcard">
~~~~

with:

~~~~typescript
                <legend class="flabel">Format</legend>
                @for (f of formats(); track f.value) {
                  <label class="fcard">
~~~~

and replace:

~~~~typescript
  private readonly exports = inject(ExportService);
  private readonly downloads = inject(Downloads);
~~~~

with:

~~~~typescript
  private readonly exports = inject(ExportService);
  private readonly themes = inject(ExportThemes);
  private readonly downloads = inject(Downloads);
~~~~

and replace:

~~~~typescript

  protected readonly formats = FORMATS;
  protected readonly format = signal<ExportFormat>('html');
~~~~

with:

~~~~typescript

  /** The paper exports are made on (the export theme's), for the PDF plate: Letter until the theme is read. */
  protected readonly paper = computed(() => (this.themes.current()?.paper === 'a4' ? 'A4' : 'Letter'));
  protected readonly formats = computed(() => FORMATS.map((f) => (f.value === 'pdf' ? { ...f, what: `${this.paper()} pages, with page numbers` } : f)));
  protected readonly format = signal<ExportFormat>('html');
~~~~

and replace:

~~~~typescript
  protected readonly isSystem = computed(() => this.record().kind === 'system');
  protected readonly chosen = computed(() => FORMATS.find((f) => f.value === this.format())!);

~~~~

with:

~~~~typescript
  protected readonly isSystem = computed(() => this.record().kind === 'system');
  protected readonly chosen = computed(() => this.formats().find((f) => f.value === this.format())!);

~~~~

and replace:

~~~~typescript
    this.dialog().nativeElement.showModal();
    // Once the view shows the defaults, so the radio that has the focus is HTML's.
~~~~

with:

~~~~typescript
    this.dialog().nativeElement.showModal();
    // The theme's paper, for the PDF plate; until it is read (or if it can't be) the plate says Letter, the default.
    this.themes.ensure().catch(() => undefined);
    // Once the view shows the defaults, so the radio that has the focus is HTML's.
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~typescript

/** The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. */
@Component({
~~~~

with:

~~~~typescript

/**
 * The signed-in frame: the rail with the main screens, the top bar with the user, and the current screen. An
 * Administrator's name is an account menu (sub-project 3 spec 7a, the approved sample export-theme.html) holding the
 * Export theme page and Sign out, until the admin area exists; everyone else has a Sign out button.
 */
@Component({
~~~~

and replace:

~~~~typescript
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
~~~~

with:

~~~~typescript
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'clickedOutside($event)' },
  template: `
~~~~

and replace:

~~~~typescript
          @if (auth.user(); as user) {
            <div class="user">
              <span class="avatar" aria-hidden="true">{{ initials() }}</span>
              <span class="user__txt" aria-hidden="true">
                <span class="user__name">{{ user.displayName }}</span>
                <span class="user__role">{{ role() }}</span>
              </span>
              <span class="sr-only">Signed in as {{ user.displayName }}, {{ role() }}</span>
            </div>
          }
          <button class="btn btn--sm" type="button" [disabled]="signingOut()" (click)="signOut()">Sign out</button>
        </header>
~~~~

with:

~~~~typescript
          @if (auth.user(); as user) {
            @if (isAdmin()) {
              <div class="user usermenu" #userMenu>
                <button
                  class="user__btn"
                  type="button"
                  id="account-button"
                  #accountButton
                  aria-haspopup="menu"
                  aria-controls="account-menu"
                  [attr.aria-label]="user.displayName + ', ' + role() + ', account menu'"
                  [attr.aria-expanded]="menuOpen()"
                  (click)="toggleMenu()"
                  (keydown)="buttonKey($event)"
                >
                  <span class="avatar" aria-hidden="true">{{ initials() }}</span>
                  <span class="user__txt">
                    <span class="user__name">{{ user.displayName }}</span>
                    <span class="user__role">{{ role() }}</span>
                  </span>
                  <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 9l6 6 6-6"/></svg>
                </button>
                @if (menuOpen()) {
                  <div class="umenu" id="account-menu" role="menu" tabindex="-1" aria-labelledby="account-button" (keydown)="menuKey($event)">
                    <div role="group" aria-label="Administration">
                      <p class="umenu__k" aria-hidden="true">Administration</p>
                      <a role="menuitem" routerLink="/settings/export-theme" tabindex="-1" [attr.aria-current]="onThemePage() ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><circle cx="7.5" cy="11" r="1.2"/><circle cx="10" cy="7" r="1.2"/><circle cx="15" cy="7.5" r="1.2"/></svg>
                        Export theme
                      </a>
                    </div>
                    <hr role="separator">
                    <!-- While signing out the item stays focusable (aria-disabled), so the arrow keys still reach it. -->
                    <button role="menuitem" type="button" tabindex="-1" [attr.aria-disabled]="signingOut() ? 'true' : null" (click)="closeMenu(false); signOut()">
                      <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M15 4h4v16h-4"/><path d="M10 8l-4 4 4 4M6 12h11"/></svg>
                      Sign out
                    </button>
                  </div>
                }
              </div>
            } @else {
              <div class="user">
                <span class="avatar" aria-hidden="true">{{ initials() }}</span>
                <span class="user__txt" aria-hidden="true">
                  <span class="user__name">{{ user.displayName }}</span>
                  <span class="user__role">{{ role() }}</span>
                </span>
                <span class="sr-only">Signed in as {{ user.displayName }}, {{ role() }}</span>
              </div>
            }
          }
          @if (!isAdmin()) {
            <button class="btn btn--sm" type="button" [disabled]="signingOut()" (click)="signOut()">Sign out</button>
          }
        </header>
~~~~

and replace:

~~~~typescript

  protected readonly signingOut = signal(false);

~~~~

with:

~~~~typescript

  private readonly userMenu = viewChild<ElementRef<HTMLElement>>('userMenu');
  private readonly accountButton = viewChild<ElementRef<HTMLButtonElement>>('accountButton');

  protected readonly signingOut = signal(false);

  /** Administrators' account menu, open or not. */
  protected readonly menuOpen = signal(false);

  protected readonly isAdmin = computed(() => this.auth.user()?.roles.includes('Administrator') ?? false);

  private readonly url = signal(this.router.url);
  protected readonly onThemePage = computed(() => pathOf(this.url()) === '/settings/export-theme');

~~~~

and replace:

~~~~typescript
      .subscribe((event) => {
        const path = pathOf(event.urlAfterRedirects);
~~~~

with:

~~~~typescript
      .subscribe((event) => {
        this.url.set(event.urlAfterRedirects);
        const path = pathOf(event.urlAfterRedirects);
~~~~

and replace:

~~~~typescript
  protected readonly role = computed(() => this.auth.user()?.roles.at(-1) ?? 'No role');

~~~~

with:

~~~~typescript
  protected readonly role = computed(() => this.auth.user()?.roles.at(-1) ?? 'No role');

  protected toggleMenu(): void {
    if (this.menuOpen()) {
      this.closeMenu(false);
    } else {
      this.openMenu('first');
    }
  }

  /** The menu opens with its first item focused (its last, from the up arrow), as the sample's menus do. */
  private openMenu(focus: 'first' | 'last'): void {
    this.menuOpen.set(true);
    afterNextRender(() => (focus === 'first' ? this.items()[0] : this.items().at(-1))?.focus(), { injector: this.injector });
  }

  /** Closes the menu; `back` returns the focus to the button (Escape), a click elsewhere leaves it where it went. */
  protected closeMenu(back: boolean): void {
    if (!this.menuOpen()) {
      return;
    }

    this.menuOpen.set(false);
    if (back) {
      this.accountButton()?.nativeElement.focus();
    }
  }

  protected buttonKey(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      this.openMenu(event.key === 'ArrowDown' ? 'first' : 'last');
    }
  }

  /** Arrow keys, Home and End move through the items; Escape closes and goes back to the button; Tab closes. */
  protected menuKey(event: KeyboardEvent): void {
    const items = this.items();
    const at = items.indexOf(document.activeElement as HTMLElement);
    const move = { ArrowDown: at + 1, ArrowUp: at - 1 + items.length, Home: 0, End: items.length - 1 }[event.key];
    if (move !== undefined) {
      event.preventDefault();
      items[move % items.length]?.focus();
    } else if (event.key === 'Escape') {
      event.preventDefault();
      this.closeMenu(true);
    } else if (event.key === 'Tab') {
      this.closeMenu(false);
    }
  }

  protected clickedOutside(event: MouseEvent): void {
    if (this.menuOpen() && !this.userMenu()?.nativeElement.contains(event.target as Node)) {
      this.closeMenu(false);
    }
  }

  private items(): HTMLElement[] {
    return [...(this.userMenu()?.nativeElement.querySelectorAll<HTMLElement>('[role="menuitem"]') ?? [])];
  }

~~~~

In `client/src/styles/settings.css`, replace:

~~~~css
/* =====================================================================
~~~~

with:

~~~~css
/* =====================================================================
   SUB-PROJECT 3c: THE ACCOUNT MENU
   An Administrator's name in the top bar opens it (the approved sample
   export-theme.html, "User menu"): the Export theme page and Sign out.
   ===================================================================== */
.usermenu { position: relative; }
.user__btn { display: flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-2) var(--s-1) var(--s-1); border: var(--line) solid transparent; border-radius: var(--r-1); background: transparent; color: var(--c-ink); text-align: left; }
.user__btn:hover { border-color: var(--c-steel); }
.user__btn .ico { color: var(--c-steel); transition: transform var(--dur) var(--ease); }
.user__btn[aria-expanded="true"] .ico { transform: rotate(180deg); }
.umenu { position: absolute; right: 0; top: calc(100% + var(--s-1)); z-index: 40; width: var(--xmenu-w); max-width: calc(100vw - var(--s-6)); background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-pop); padding: var(--s-1); animation: pop var(--dur-slow) var(--ease); }
.umenu [role="menuitem"] { display: flex; align-items: center; gap: var(--s-2); width: 100%; padding: var(--s-2); border: 0; border-radius: var(--r-1); background: transparent; color: var(--c-ink); text-decoration: none; font-size: var(--fs-md); text-align: left; }
.umenu [role="menuitem"]:hover, .umenu [role="menuitem"]:focus-visible { background: var(--c-link-soft); }
.umenu [role="menuitem"]:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
.umenu [aria-current="page"] { font-weight: 600; }
.umenu [aria-current="page"]::after { content: ""; margin-left: auto; width: var(--lamp); height: var(--lamp); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); border-radius: var(--r-1); }
.umenu [aria-disabled="true"] { color: var(--c-steel); cursor: progress; }
.umenu hr { border: 0; border-top: var(--line) solid var(--c-hairline); margin: var(--s-1) 0; }
.umenu__k { padding: var(--s-1) var(--s-2); font: 600 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
@media (forced-colors: active) {
  .umenu [aria-current="page"]::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
  .umenu [role="menuitem"]:focus-visible { outline: var(--line-2) solid CanvasText; }
}

/* =====================================================================
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "export-preview|WARNING|ERROR|index.html" | sed -E "s/ +\| +[0-9.]+ kB.*//")
(cd client && npm run e2e -- e2e/reading.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
      Tests  619 passed (619)
All files pass linting.
export-preview.css  | export-preview
index.html has no inline scripts or event handlers.
  2 passed
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/angular.json client/src/app/records/export-dialog.ts client/src/app/shell/shell.ts client/src/styles/settings.css
git add client/e2e/reading.spec.ts client/src/app/records/export-dialog.spec.ts client/src/app/records/record-page.spec.ts client/src/app/shell/shell.spec.ts
git commit -q -F - <<'EOF'
feat(client): an account menu for Administrators; the export dialog names the theme's paper

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 5: The on-call summary, built with the on-call panel's rules

Decision 32. `OnCallSummary` holds what the page shows; `OnCallBuilder` builds it from the stored record with the
rules `on-call.ts` and `databases.ts` use, and writes its `Export` audit event once the file is made. No secret value
is read.

**Files:**
- Create: `src/Vitals.Core/Export/OnCallSummary.cs`, `src/Vitals.Data/Export/OnCallBuilder.cs`, `tests/Vitals.Core.Tests/Export/OnCallSummaryTests.cs`, `tests/Vitals.Data.Tests/Export/OnCallBuilderTests.cs`
- Modify: `src/Vitals.Core/Fields/Types/ContactFieldType.cs`, `src/Vitals.Data/ServiceCollectionExtensions.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Core.Tests/Export/OnCallSummaryTests.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>The on-call summary's watch tags, as the on-call panel words and colours them (sub-project 2 spec 3).</summary>
public class OnCallSummaryTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);

    [Theory]
    [InlineData(-3, "expired", true)]
    [InlineData(0, "0 d", true)]
    [InlineData(7, "7 d", true)]
    [InlineData(8, "8 d", false)]
    [InlineData(28, "28 d", false)]
    public void A_watch_tag_counts_days_and_turns_red_within_a_week(int days, string text, bool critical)
    {
        var watch = new OnCallWatch(CardKind.Secret, "svc_harbor_sftp", Today.AddDays(days), "Payroll export feed");

        Assert.Equal(("Secret", text, critical), (watch.KindText, watch.DaysText(Today), watch.IsCritical(Today)));
    }

    [Fact]
    public void The_summary_lists_three_problems_and_watches_30_days() =>
        Assert.Equal((3, 30, "Cert"), (OnCallSummary.ProblemCount, OnCallSummary.WatchDays, new OnCallWatch(CardKind.Certificate, "x", Today, null).KindText));
}
~~~~

Create `tests/Vitals.Data.Tests/Export/OnCallBuilderTests.cs`:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vitals.Core;
using Vitals.Core.Export;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Export;
using Vitals.Data.Seeding;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Export;

/// <summary>The on-call summary built from the sample data with the on-call panel's rules (sub-project 3 spec 3c, 6).</summary>
public sealed class OnCallBuilderTests : IAsyncLifetime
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

    private async Task<OnCallSummary> BuildAsync(string name, ExportFormat format = ExportFormat.Pdf)
    {
        var id = await IdAsync(name);
        var result = await _host.RunAsync<OnCallBuilder, OperationResult<OnCallSummary>>(builder => builder.BuildAsync(id, format));
        Assert.True(result.IsOk, result.Message);
        return result.Value!;
    }

    private static IEnumerable<string> Rows(TableBlock? table) =>
        table?.Rows.Select(r => r switch
        {
            ExportGroupRow g => $"{g.Label} · {g.Note}",
            ExportDataRow d => string.Join(" | ", d.Cells.Select(ExportValues.PlainText)),
            _ => string.Empty,
        }) ?? [];

    [Fact]
    public async Task Harbor_HR_has_its_url_contacts_servers_newest_problems_and_what_expires_within_30_days()
    {
        var summary = await BuildAsync(SampleData.HarborHr);

        Assert.Equal(("Harbor HR", "System", "A", "Vended", "Dana Whitfield", (string?)null), (summary.Name, summary.KindText, summary.ClassCode, summary.TypeLabel, summary.OwnerName, summary.OwnerFrom));
        Assert.Equal(new OnCallLink("https://harbor.riverton.example/", "https://harbor.riverton.example"), summary.ProductionUrl);
        Assert.Equal(["Dana Whitfield · System owner · x4412 · Internal", "HRIS Team · Primary support (team) · x4400 · Internal", "Priya Raman · Payroll lead (business) · x4471 · Internal", "Northwind Support Desk · Vendor support · 1-800-555-0142 · External"],
            summary.Contacts.Select(c => $"{c.Name} · {c.Role} · {c.Phone} · {(c.IsInternal ? "Internal" : "External")}"));
        Assert.Equal(new LinkRun("mailto:dana.whitfield@riverton.example", "dana.whitfield@riverton.example"), summary.Contacts[0].Reach);
        Assert.Equal(new LinkRun("https://support.northwind.example/", "support.northwind.example"), summary.Contacts[3].Reach);
        Assert.Null(summary.ContactsFrom);
        Assert.Equal("Environments", summary.ServersTitle);
        Assert.Equal(["Host", "IP", "Role", "URL"], summary.Servers!.Columns.Select(c => c.Header));
        Assert.Equal(
            [
                "Production · 3 servers",
                "hrapp-p01.corp.riverton.example | 10.20.4.11 | App / SAML connector | harbor.riverton.example",
                "hrapp-p02.corp.riverton.example | 10.20.4.12 | App / roster sync | None",
                "hrsql-p01.corp.riverton.example | 10.20.6.30 | Database (export staging) | None",
                "Integration · 1 server",
                "hrapp-i01.corp.riverton.example | 10.30.4.11 | All roles | harbor-int.riverton.example",
                "Development · 1 server",
                "hrapp-d01.corp.riverton.example | 10.40.4.11 | All roles | None",
            ],
            Rows(summary.Servers));
        Assert.Equal(["KB-0031 Payroll export fails with SFTP timeout (Payroll export feed)", "KB-0027 Users stuck in a “Session expired” loop after sign-in (SAML sign-in connector)", "KB-0024 Timecards missing for new hires (Nightly roster sync)"],
            summary.Problems.Select(p => $"{p.Number} {p.Title} ({p.RecordName})"));
        Assert.Equal("Re-apply rule RIV-HR-SFTP, then run Test-NetConnection sftp.northwind.example -Port 22 and re-run the export from the job console.", ExportValues.PlainText(summary.Problems[0].Fix));
        Assert.Contains(new TextRun("Test-NetConnection sftp.northwind.example -Port 22", TextStyle.Code), summary.Problems[0].Fix);
        Assert.Equal(
            [new OnCallWatch(CardKind.Certificate, "harbor.riverton.example", new DateOnly(2026, 10, 15), null), new OnCallWatch(CardKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31), "Payroll export feed")],
            summary.Watch);
        Assert.Equal(("Cert", "12 d", false), (summary.Watch[0].KindText, summary.Watch[0].DaysText(_host.Today), summary.Watch[0].IsCritical(_host.Today)));
        Assert.Null(summary.Next);
        Assert.Null(summary.Needs);
        Assert.Null(summary.Connect);
    }

    [Fact]
    public async Task A_database_server_says_where_to_connect_which_systems_need_it_and_what_expires_next()
    {
        var summary = await BuildAsync(SampleData.SqlClus01);

        Assert.Equal(("Database server", "Servers"), (summary.KindText, summary.ServersTitle));
        Assert.Equal(new OnCallConnect("sqlclus01.corp.riverton.example", "Generic host name. Instance MSSQLSERVER on port 1433."), summary.Connect);
        Assert.Equal("Systems that need it", summary.NeedsTitle);
        Assert.Equal([new OnCallSystem("Harbor HR", "A", "through the Payroll database")], summary.Needs);
        Assert.Empty(summary.Watch);
        Assert.Equal(new OnCallWatch(CardKind.Certificate, "sqlclus01.corp.riverton.example", new DateOnly(2026, 11, 20), null), summary.Next);
        Assert.Equal(["Host", "DNS aliases", "Platform"], summary.Servers!.Columns.Select(c => c.Header));
        Assert.Equal(["KB-0045", "KB-0041", "KB-0039"], summary.Problems.Select(p => p.Number));
        Assert.Equal(["DBA Team", "Nadia Kerr", "Server Team"], summary.Contacts.Select(c => c.Name));
        Assert.Null(summary.ProductionUrl);
    }

    [Fact]
    public async Task A_database_is_reached_through_its_server_and_takes_its_contacts_and_owner_from_it()
    {
        var summary = await BuildAsync(SampleData.PayrollDatabase);

        Assert.Equal(("Database", "SQLCLUS01", "A"), (summary.KindText, summary.SystemName, summary.ClassCode));
        Assert.Equal(new OnCallConnect("sqlclus01.corp.riverton.example", "Generic host name of SQLCLUS01. Database HarborPayroll, instance MSSQLSERVER, port 1433."), summary.Connect);
        Assert.Equal(("Required by", "Harbor HR", "and its Payroll export feed"), (summary.NeedsTitle, summary.Needs![0].Name, summary.Needs[0].Via));
        Assert.Equal(("SQLCLUS01", "DBA Team"), (summary.ContactsFrom, summary.Contacts[0].Name));
        Assert.Equal(("Nadia Kerr", "SQLCLUS01"), (summary.OwnerName, summary.OwnerFrom));
        Assert.Equal(["KB-0041"], summary.Problems.Select(p => p.Number));
    }

    [Fact]
    public async Task A_port_that_is_neither_a_number_nor_text_is_left_out()
    {
        var server = await IdAsync(SampleData.SqlClus01);
        var document = await _host.ReadAsync(db => db.Records.Where(r => r.Id == server).Select(r => r.Document).SingleAsync());
        var changed = Regex.Replace(document, "\"port\"\\s*:\\s*\"?1433\"?(?=[,}])", "\"port\":true");
        await _host.ReadAsync(db => db.Records.Where(r => r.Id == server).ExecuteUpdateAsync(s => s.SetProperty(r => r.Document, changed)));

        var summary = await BuildAsync(SampleData.SqlClus01);
        var database = await BuildAsync(SampleData.PayrollDatabase);

        Assert.NotEqual(document, changed);
        Assert.Equal("Generic host name. Instance MSSQLSERVER.", summary.Connect!.Note);
        Assert.Equal("Generic host name of SQLCLUS01. Database HarborPayroll, instance MSSQLSERVER.", database.Connect!.Note);
    }

    [Fact]
    public async Task A_component_without_contacts_of_its_own_shows_its_systems()
    {
        var summary = await BuildAsync(SampleData.PayrollExportFeed);

        Assert.Equal(("Component", "Harbor HR", "Harbor HR"), (summary.KindText, summary.SystemName, summary.ContactsFrom));
        Assert.Equal(4, summary.Contacts.Count);
        Assert.Equal(("Dana Whitfield", "Harbor HR"), (summary.OwnerName, summary.OwnerFrom));
        Assert.Equal([new OnCallWatch(CardKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31), null)], summary.Watch);
        Assert.Null(summary.ProductionUrl);
        Assert.Equal(["KB-0031"], summary.Problems.Select(p => p.Number));
    }

    [Fact]
    public async Task An_archived_record_watches_nothing()
    {
        var summary = await BuildAsync(SampleData.PeopleTrack);

        Assert.True(summary.IsArchived);
        Assert.Empty(summary.Watch);
        Assert.Null(summary.Next);
    }

    [Fact]
    public void A_fix_is_one_run_of_text_with_lists_numbered_in_line()
    {
        var context = ExportContext.For(new DateOnly(2026, 10, 3));

        var fix = OnCallBuilder.Inline(RichTextBlocks.Convert("<p>Check <strong>both</strong> nodes.</p><ol><li>Fail over.</li><li>Patch.</li></ol><ul><li>Then <code>CHECKDB</code></li></ul><pre><code>Get-Cluster\nGet-ClusterNode</code></pre>", context));

        Assert.Equal("Check both nodes. 1. Fail over. 2. Patch. • Then CHECKDB Get-Cluster Get-ClusterNode", ExportValues.PlainText(fix));
        Assert.Contains(new TextRun("both", TextStyle.Bold), fix);
    }

    [Fact]
    public async Task No_secret_value_is_in_a_summary()
    {
        var summary = await BuildAsync(SampleData.PayrollExportFeed);

        Assert.DoesNotContain(SampleData.SftpSecretValue, JsonSerializer.Serialize(summary, VitalsJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_record_is_not_found()
    {
        var result = await _host.RunAsync<OnCallBuilder, OperationResult<OnCallSummary>>(builder => builder.BuildAsync(Guid.CreateVersion7(), ExportFormat.Html));

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (result.Status, result.Message));
    }

    [Fact]
    public async Task The_export_is_audited_with_its_format_and_file_name()
    {
        var summary = await BuildAsync(SampleData.HarborHr, ExportFormat.Markdown);

        await _host.RunAsync<OnCallBuilder, bool>(async builder =>
        {
            await builder.AuditAsync(summary, "Harbor-HR-on-call-2026-10-03.md");
            return true;
        });

        var audit = await _host.ReadAsync(db => db.AuditEvents.SingleAsync(e => e.Action == AuditAction.Export));
        Assert.Equal((AuditEntityTypes.System, summary.RecordId), (audit.EntityType, audit.RecordId));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"summary":"on-call","format":"md","fileName":"Harbor-HR-on-call-2026-10-03.md"}"""), JsonNode.Parse(audit.Changes)));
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
error CS0103: The name 'OnCallSummary' does not exist in the current context 
error CS0246: The type or namespace name 'OnCallSummary' could not be found (are you missing a using directive or an assembly reference?) 
error CS0246: The type or namespace name 'OnCallWatch' could not be found (are you missing a using directive or an assembly reference?) 
~~~~

- [ ] **Step 3: The summary and its builder**

Create `src/Vitals.Core/Export/OnCallSummary.cs`:

~~~~csharp
namespace Vitals.Core.Export;

/// <summary>
/// The on-call summary of a system or component (sub-project 3 spec 3c): one printed page for the binder or the wall,
/// built by <c>OnCallBuilder</c> from the stored record with the on-call panel's rules (sub-project 2 spec 3): who to call,
/// the production URL and the servers, the three newest knowledge entries with their fixes, the certificates and secrets
/// that have expired or expire within 30 days, and for a database server or a database where to connect and the systems
/// that need it. It holds everything those rules find; the renderers cap the lists so the page always fits, and say how
/// many more are in VITALS. A secret's value is never here: only the names and dates the watch list shows.
/// </summary>
public sealed record OnCallSummary
{
    public required Guid RecordId { get; init; }

    public required string Name { get; init; }

    /// <summary>"System", "Database server", "Component" or "Database": under "On call" in the header.</summary>
    public required string KindText { get; init; }

    public required bool IsSystem { get; init; }

    /// <summary>A component's system.</summary>
    public string? SystemName { get; init; }

    public string? ShortDescription { get; init; }

    public string? TypeLabel { get; init; }

    /// <summary>The record's owner, or for a component without one its system's (<see cref="OwnerFrom"/>).</summary>
    public string? OwnerName { get; init; }

    /// <summary>The system whose owner <see cref="OwnerName"/> is, when the component has none of its own.</summary>
    public string? OwnerFrom { get; init; }

    /// <summary>The system's class (a component's system's).</summary>
    public string? ClassCode { get; init; }

    public bool IsArchived { get; init; }

    /// <summary>When, by whom and in which format the summary was made.</summary>
    public required ExportFacts Facts { get; init; }

    /// <summary>The first Production server with a web address (http or https).</summary>
    public OnCallLink? ProductionUrl { get; init; }

    /// <summary>A database server's generic host name, or a database's server's, with a word on it.</summary>
    public OnCallConnect? Connect { get; init; }

    /// <summary>"Systems that need it" (a database server) or "Required by" (a database); null on other records.</summary>
    public string? NeedsTitle { get; init; }

    /// <summary>The systems that need the server's databases or the database, by name; null on other records.</summary>
    public IReadOnlyList<OnCallSystem>? Needs { get; init; }

    /// <summary>Certificates and secrets that have expired or expire within 30 days, soonest first (none on an archived record).</summary>
    public IReadOnlyList<OnCallWatch> Watch { get; init; } = [];

    /// <summary>When nothing is due within 30 days (and the record isn't archived): the next certificate or secret to expire.</summary>
    public OnCallWatch? Next { get; init; }

    /// <summary>Who to call, in order: the support contacts.</summary>
    public IReadOnlyList<OnCallContact> Contacts { get; init; } = [];

    /// <summary>The system whose contacts these are, when a component has none of its own.</summary>
    public string? ContactsFrom { get; init; }

    /// <summary>The record's servers as the export's table (a row per environment heading its servers), or null.</summary>
    public TableBlock? Servers { get; init; }

    /// <summary>"Environments", or "Servers" on a database server's page (its nodes).</summary>
    public string ServersTitle { get; init; } = "Environments";

    /// <summary>The newest knowledge entries, the record's components' included, newest first.</summary>
    public IReadOnlyList<OnCallProblem> Problems { get; init; } = [];

    /// <summary>How many of the newest entries the summary lists.</summary>
    public const int ProblemCount = 3;

    /// <summary>A certificate or secret is watched when it has expired or expires within this many days.</summary>
    public const int WatchDays = 30;
}

/// <summary>A web address: <see cref="Href"/> is http or https, <see cref="Text"/> is the address as it was typed.</summary>
public sealed record OnCallLink(string Href, string Text);

/// <summary>Where to connect: a host name, and what to know about it ("Generic host name. Instance MSSQLSERVER on port 1433.").</summary>
public sealed record OnCallConnect(string Host, string Note);

/// <summary>A system that needs the database server or database: its class, and how ("through the Payroll database").</summary>
public sealed record OnCallSystem(string Name, string? ClassCode, string? Via);

/// <summary>A watched certificate or secret: its name, when it expires, and the component it is on (null for the record itself).</summary>
public sealed record OnCallWatch(CardKind Kind, string Name, DateOnly ExpiresOn, string? RecordName)
{
    /// <summary>"Cert" or "Secret", as the on-call panel's tags say.</summary>
    public string KindText => Kind == CardKind.Certificate ? "Cert" : "Secret";

    /// <summary>"12 d", or "expired" once the date has passed.</summary>
    public string DaysText(DateOnly today)
    {
        var days = ExpiresOn.DayNumber - today.DayNumber;
        return days < 0 ? "expired" : $"{days} d";
    }

    /// <summary>Up to 7 days, or past: critical (red); up to 30 days: a warning (amber).</summary>
    public bool IsCritical(DateOnly today) => ExpiresOn.DayNumber - today.DayNumber <= 7;
}

/// <summary>A support contact: name, role, phone, the email (mailto) or directory link, and whether they work for the organization.</summary>
public sealed record OnCallContact(string Name, string? Role, string? Phone, ExportInline? Reach, bool IsInternal);

/// <summary>A knowledge entry: its number, title, the record it is filed on, its date, and its solution as one run of text.</summary>
public sealed record OnCallProblem(string Number, string Title, string RecordName, DateTime CreatedAt, IReadOnlyList<ExportInline> Fix);
~~~~

In `src/Vitals.Core/Fields/Types/ContactFieldType.cs`, replace:

~~~~csharp

    private static bool IsInternal(JsonNode? contact) => contact is JsonObject o && o["isInternal"] is JsonValue flag && JsonRead.IsBoolean(flag) && flag.GetValue<bool>();

~~~~

with:

~~~~csharp

    /// <summary>Whether the contact works for the organization (the panel's "Internal"; "External" otherwise).</summary>
    public static bool IsInternal(JsonNode? contact) => contact is JsonObject o && o["isInternal"] is JsonValue flag && JsonRead.IsBoolean(flag) && flag.GetValue<bool>();

~~~~

and replace:

~~~~csharp
    /// <summary>The email as a mailto link, or else the directory or portal address as a link named by its host.</summary>
    private static ExportInline? Reach(JsonNode? contact)
    {
~~~~

with:

~~~~csharp
    /// <summary>The email as a mailto link, or else the directory or portal address as a link named by its host.</summary>
    public static ExportInline? Reach(JsonNode? contact)
    {
~~~~

Create `src/Vitals.Data/Export/OnCallBuilder.cs`:

~~~~csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Seeding;

namespace Vitals.Data.Export;

/// <summary>
/// Builds the on-call summary of a system or component (sub-project 3 spec 3c) with the on-call panel's rules (sub-project
/// 2 spec 3, the client's <c>records/on-call.ts</c> and <c>records/databases.ts</c>):
/// <list type="bullet">
/// <item>the production URL: the first server in <c>environments</c> in Production with an http or https address;</item>
/// <item>who to call: the support contacts with a name, in order; a component without any shows its system's;</item>
/// <item>the three newest knowledge entries (a system's components' included), each with its solution;</item>
/// <item>the certificates and secrets that have expired or expire within 30 days, or else the next one (none on an
/// archived record, which reminders leave out);</item>
/// <item>for a database server, where to connect and the systems that need its databases; for a database, its server's
/// host and the systems that need it (from the databases' "depends on" links).</item>
/// </list>
/// It reads the record through <see cref="RecordService"/>, as every record read does, so a secret's value is never
/// read. <see cref="AuditAsync"/> writes the <c>Export</c> audit event once the file is made.
/// </summary>
public sealed class OnCallBuilder(
    VitalsDbContext db,
    RecordService records,
    KnowledgeEntryService knowledge,
    LinkService links,
    FieldTypeRegistry registry,
    TimeProvider clock,
    ICurrentUser user)
{
    public const string EnvironmentsKey = "environments";

    public const string ContactsKey = "supportContacts";

    public async Task<OperationResult<OnCallSummary>> BuildAsync(Guid recordId, ExportFormat format, CancellationToken cancellationToken = default)
    {
        var read = await records.GetAsync(recordId, null, cancellationToken);
        if (!read.IsOk)
        {
            return OperationResult<OnCallSummary>.NotFound(read.Message!);
        }

        var record = read.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var isSystem = record.Kind == RecordKind.System;
        var system = !isSystem && record.SystemId is { } systemId && (await records.GetAsync(systemId, RecordKind.System, cancellationToken)) is { IsOk: true } found
            ? found.Value
            : null;
        var templates = await db.Templates.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var isServer = isSystem && IsDatabaseServer(record.TemplateId, record.TemplateName);
        var isDatabase = !isSystem && IsDatabase(record.TemplateId, record.TemplateName);
        var type = record.TypeCode is null
            ? null
            : await db.LookupValues.AsNoTracking()
                .Where(l => l.Category == LookupCategories.SystemType && l.Code == record.TypeCode)
                .Select(l => l.Label)
                .FirstOrDefaultAsync(cancellationToken) ?? record.TypeCode;

        var ownContacts = Contacts(record.ReadValues[ContactsKey]);
        var useSystems = ownContacts.Count == 0 && system is not null;
        var ownerFrom = !isSystem && string.IsNullOrWhiteSpace(record.OwnerName) && !string.IsNullOrWhiteSpace(system?.OwnerName) ? system!.Name : null;

        var entries = (await knowledge.ListForRecordAsync(record.Id, includeComponents: true, cancellationToken)).Value ?? [];
        var context = ExportContext.For(today);
        var problems = entries
            .Take(OnCallSummary.ProblemCount)
            .Select(e => new OnCallProblem(e.DisplayNumber, e.Title, e.RecordName, e.CreatedAt, Inline(RichTextBlocks.Convert(e.Solution, context))))
            .ToList();

        var watched = record.IsArchived
            ? []
            : record.Expiring
                .Where(e => e.Kind != WatchKind.Date)
                .Select(e => new OnCallWatch(e.Kind == WatchKind.Certificate ? CardKind.Certificate : CardKind.Secret, e.Name, e.ExpiresOn, e.RecordId == record.Id ? null : e.RecordName))
                .ToList();
        var watch = watched.Where(w => w.ExpiresOn.DayNumber - today.DayNumber <= OnCallSummary.WatchDays).ToList();
        var next = watch.Count == 0 ? watched.Where(w => w.ExpiresOn.DayNumber - today.DayNumber > OnCallSummary.WatchDays).MinBy(w => w.ExpiresOn) : null;

        IReadOnlyList<OnCallSystem>? needs = null;
        if (isServer || isDatabase)
        {
            var databases = isServer
                ? record.Components.Where(c => IsDatabase(c.TemplateId, templates.GetValueOrDefault(c.TemplateId))).Select(c => (c.Id, c.Name)).ToList()
                : [(record.Id, record.Name)];
            needs = Needing((await links.ListForRecordAsync(record.Id, includeComponents: isServer, cancellationToken)).Value ?? [], databases, isServer);
        }

        var summary = new OnCallSummary
        {
            RecordId = record.Id,
            Name = record.Name,
            KindText = isServer ? "Database server" : isDatabase ? "Database" : isSystem ? "System" : "Component",
            IsSystem = isSystem,
            SystemName = record.SystemName,
            ShortDescription = record.ShortDescription,
            TypeLabel = type,
            OwnerName = ownerFrom is null ? record.OwnerName : system!.OwnerName,
            OwnerFrom = ownerFrom,
            ClassCode = isSystem ? record.ClassCode : system?.ClassCode,
            IsArchived = record.IsArchived,
            Facts = new ExportFacts(now, UserStamp.Name(user), new ExportOptions(format, false, false, false, false), record.UpdatedAt, record.UpdatedBy),
            ProductionUrl = ProductionUrl(record.ReadValues[EnvironmentsKey]),
            Connect = isServer ? ConnectTo(record, null) : isDatabase && system is not null ? ConnectTo(system, record) : null,
            NeedsTitle = needs is null ? null : isServer ? "Systems that need it" : "Required by",
            Needs = needs,
            Watch = watch,
            Next = next,
            Contacts = useSystems ? Contacts(system!.ReadValues[ContactsKey]) : ownContacts,
            ContactsFrom = useSystems ? system!.Name : null,
            Servers = Servers(record, context),
            ServersTitle = isServer ? "Servers" : "Environments",
            Problems = problems,
        };
        return OperationResult<OnCallSummary>.Ok(summary);
    }

    /// <summary>
    /// The Export audit event of an on-call summary: who exported which record's summary, in which format, under which
    /// file name. Written once the file has been made.
    /// </summary>
    public async Task AuditAsync(OnCallSummary summary, string fileName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summary);
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = summary.IsSystem ? AuditEntityTypes.System : AuditEntityTypes.Component,
            EntityId = summary.RecordId.ToString(),
            RecordId = summary.RecordId,
            Action = AuditAction.Export,
            Changes = new JsonObject
            {
                ["summary"] = "on-call",
                ["format"] = ExportFormats.Name(summary.Facts.Options.Format),
                ["fileName"] = fileName,
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A database server: a system on the seeded Database server template, or one an administrator named so.</summary>
    public static bool IsDatabaseServer(Guid templateId, string? templateName) => templateId == SeededTemplates.DatabaseServerId || templateName == "Database server";

    /// <summary>A database: a component on the seeded Database template, or one an administrator named so.</summary>
    public static bool IsDatabase(Guid templateId, string? templateName) => templateId == SeededTemplates.DatabaseId || templateName == "Database";

    /// <summary>The contacts with a name, in order.</summary>
    private static List<OnCallContact> Contacts(JsonNode? value) =>
        (value as JsonArray ?? [])
            .Where(c => Str(c, "name") is { Length: > 0 })
            .Select(c => new OnCallContact(Str(c, "name")!, Str(c, "role"), Str(c, "phone"), ContactFieldType.Reach(c), ContactFieldType.IsInternal(c)))
            .ToList();

    /// <summary>The first server in Production whose address is http or https.</summary>
    private static OnCallLink? ProductionUrl(JsonNode? servers)
    {
        foreach (var server in servers as JsonArray ?? [])
        {
            if (string.Equals(Str(server, "environment"), "Production", StringComparison.OrdinalIgnoreCase)
                && Str(server, "url") is { Length: > 0 } url
                && ExportValues.SafeHref(url) is { } href && !href.StartsWith("mailto:", StringComparison.Ordinal))
            {
                return new OnCallLink(href, url.Trim());
            }
        }

        return null;
    }

    /// <summary>The record's servers as the full export shows them: the environments field's table.</summary>
    private TableBlock? Servers(RecordDetails record, ExportContext context)
    {
        var field = record.Layout.AllFields.FirstOrDefault(f => f.Definition.Key == EnvironmentsKey);
        return field is not null && registry.TryGet(field.Definition.Type, out var type)
            ? type.Export(record.ReadValues[EnvironmentsKey], field.Definition, context).OfType<TableBlock>().FirstOrDefault()
            : null;
    }

    /// <summary>
    /// Where to connect (the client's <c>connectTo</c>): the server's generic host name, with its first instance; for a
    /// database, its system's host (as the record page shows it, whatever the system's template), then the database's
    /// name and instance. A port is a number or text; any other value is left out.
    /// </summary>
    private static OnCallConnect? ConnectTo(RecordDetails server, RecordDetails? database)
    {
        if (Str(server.ReadValues, "genericHostName") is not { Length: > 0 } host)
        {
            return null;
        }

        var instances = (server.ReadValues["instances"] as JsonArray ?? [])
            .Select(row => (Name: Str(row, "instance"), Port: Port(row)))
            .Where(i => i.Name is { Length: > 0 })
            .ToList();
        if (database is null)
        {
            var first = instances.FirstOrDefault();
            return new OnCallConnect(host, "Generic host name." + (first.Name is null ? string.Empty : $" Instance {first.Name}{(string.IsNullOrEmpty(first.Port) ? string.Empty : $" on port {first.Port}")}."));
        }

        var note = $"Generic host name of {server.Name}.";
        if (Str(database.ReadValues, "databaseName") is { Length: > 0 } name)
        {
            var instance = Str(database.ReadValues, "instance");
            var port = instances.FirstOrDefault(i => string.Equals(i.Name, instance, StringComparison.OrdinalIgnoreCase)).Port;
            note += $" Database {name}" + (instance is { Length: > 0 } ? $", instance {instance}{(string.IsNullOrEmpty(port) ? string.Empty : $", port {port}")}" : string.Empty) + ".";
        }

        return new OnCallConnect(host, note);
    }

    /// <summary>
    /// The systems that need the databases (the client's <c>needingSystems</c>): each record with a "depends on" link to
    /// one of them, a component counting for its system, by name.
    /// </summary>
    private static List<OnCallSystem> Needing(IReadOnlyList<RecordLinkView> views, List<(Guid Id, string Name)> databases, bool server)
    {
        var systems = new Dictionary<Guid, (string Name, string? ClassCode, List<string> Through, List<string> Components)>();
        foreach (var (id, name) in databases)
        {
            foreach (var view in views.Where(v => v.RecordId == id && v.Direction == LinkDirection.Incoming && string.Equals(v.LinkTypeCode, "depends-on", StringComparison.OrdinalIgnoreCase)))
            {
                var component = view.OtherRecordKind == RecordKind.Component;
                var systemId = component ? view.OtherRecordSystemId : view.OtherRecordId;
                var systemName = component ? view.OtherRecordSystemName : view.OtherRecordName;
                if (systemId is not { } key || systemName is null)
                {
                    continue;
                }

                if (!systems.TryGetValue(key, out var entry))
                {
                    entry = (systemName, view.OtherRecordClassCode, [], []);
                    systems[key] = entry;
                }

                if (!entry.Through.Contains(name))
                {
                    entry.Through.Add(name);
                }

                if (component && !entry.Components.Contains(view.OtherRecordName))
                {
                    entry.Components.Add(view.OtherRecordName);
                }
            }
        }

        return systems.Values
            .OrderBy(s => s.Name, StringComparer.CurrentCulture)
            .Select(s => new OnCallSystem(s.Name, s.ClassCode, server ? $"through {Listed(s.Through.Select(t => $"the {t}").ToList())}" : s.Components.Count > 0 ? $"and its {Listed(s.Components)}" : null))
            .ToList();
    }

    /// <summary>A text member of an object value, or null when it is missing or blank.</summary>
    /// <summary>An instance's port, a number or text as the client shows it; anything else (true, a list) is no port.</summary>
    private static string? Port(JsonNode? row) =>
        row is JsonObject o && o["port"] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.ToJsonString() : Str(row, "port");

    private static string? Str(JsonNode? value, string property) =>
        value is JsonObject o && o[property] is JsonValue v && v.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary>"a", "a and b", "a, b and c".</summary>
    private static string Listed(IReadOnlyList<string> names) =>
        names.Count <= 1 ? names.FirstOrDefault() ?? string.Empty : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    /// <summary>
    /// A solution as one run of text, for the summary's "Fix": paragraphs and quotes one after another, list items
    /// numbered or bulleted in line, code as code, rich text's own headings in bold. Pictures are left out.
    /// </summary>
    internal static IReadOnlyList<ExportInline> Inline(IReadOnlyList<ExportBlock> blocks)
    {
        var inlines = new List<ExportInline>();
        void Space()
        {
            if (inlines.Count > 0)
            {
                inlines.Add(new TextRun(" "));
            }
        }

        void Add(ExportBlock block)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    Space();
                    inlines.AddRange(paragraph.Inlines.Select(i => i is LineBreak ? new TextRun(" ") : i));
                    break;
                case HeadingBlock heading:
                    Space();
                    inlines.Add(new TextRun(heading.Text, TextStyle.Bold));
                    break;
                case CodeBlock code:
                    Space();
                    inlines.Add(new TextRun(string.Join(" ", code.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)), TextStyle.Code));
                    break;
                case QuoteBlock quote:
                    quote.Blocks.ToList().ForEach(Add);
                    break;
                case ListBlock list:
                    for (var i = 0; i < list.Items.Count; i++)
                    {
                        Space();
                        inlines.Add(new TextRun(list.Ordered ? $"{i + 1}." : "•"));
                        list.Items[i].ToList().ForEach(Add);
                    }

                    break;
            }
        }

        foreach (var block in blocks)
        {
            Add(block);
        }

        return inlines;
    }
}
~~~~

In `src/Vitals.Data/ServiceCollectionExtensions.cs`, replace:

~~~~csharp
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
~~~~

with:

~~~~csharp
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<ReferenceDataSeeder>();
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
Passed!  - Failed:     0, Passed:   143, Skipped:     0, Total:   143
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
Passed!  - Failed:     0, Passed:   711, Skipped:     0, Total:   711
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Core/Export/OnCallSummary.cs src/Vitals.Core/Fields/Types/ContactFieldType.cs src/Vitals.Data/Export/OnCallBuilder.cs src/Vitals.Data/ServiceCollectionExtensions.cs
git add tests/Vitals.Core.Tests/Export/OnCallSummaryTests.cs tests/Vitals.Data.Tests/Export/OnCallBuilderTests.cs
git commit -q -F - <<'EOF'
feat(core,data): the on-call summary, built with the on-call panel's rules

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 6: The on-call summary as one printed PDF page

Decisions 33, 34 and 35. `OnCallPage` clips the texts and caps the lists, stepping down until the PDF of it is one
page; `OnCallPdf` lays out the sample's page with MigraDoc, wrapping any word too wide for its room; `OnCallText` holds
the words every format shares; `OnCallRenderer` makes the PDF (JSON refused). `PdfRuns` moves the record PDF's font
fallback where both can use it, and `PdfFonts.Layout` makes every PDFsharp layout run one at a time. That changes 3b's
code too: its PDF and Word exports (Word measures its tables with PDFsharp) and the logo check now take the lock, and
3b's tests pass unchanged.

**Files:**
- Create: `src/Vitals.Export/OnCall/OnCallPage.cs`, `src/Vitals.Export/OnCall/OnCallPdf.cs`, `src/Vitals.Export/OnCall/OnCallRenderer.cs`, `src/Vitals.Export/OnCall/OnCallText.cs`, `src/Vitals.Export/Pdf/PdfRuns.cs`, `tests/Vitals.Export.Tests/OnCallPageTests.cs`, `tests/Vitals.Export.Tests/OnCallPdfTests.cs`
- Modify: `src/Vitals.Export/ExportTheme.cs`, `src/Vitals.Export/Pdf/PdfFonts.cs`, `src/Vitals.Export/Pdf/PdfRenderer.cs`, `src/Vitals.Export/TableWidths.cs`, `tests/Vitals.Export.Tests/Support/SampleExports.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Export.Tests/OnCallPageTests.cs`:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.OnCall;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>What one page of an on-call summary holds: clipped texts, capped lists, "and N more in VITALS" (spec 3 section 7a).</summary>
public sealed class OnCallPageTests(SampleExports samples) : IClassFixture<SampleExports>
{
    [Fact]
    public async Task Harbor_HR_fits_with_everything_in_it()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Html);

        var page = OnCallPage.Fit(summary, ExportTheme.Default);

        Assert.Equal((4, 0, 5, 0, 3, 0, 2, 0), (page.Contacts.Count, page.MoreContacts, page.ServerCount, page.MoreServers, page.Problems.Count, page.MoreProblems, page.Watch.Count, page.MoreWatch));
    }

    [Fact]
    public void The_first_step_holds_the_samples_five_contacts_eight_servers_and_three_problems()
    {
        var page = OnCallPage.At(OnCallPdfTests.Worst(), OnCallPage.Levels[0]);

        Assert.Equal((5, 15, 8, 22, 3, 0, 4, 6, 5, 7), (page.Contacts.Count, page.MoreContacts, page.ServerCount - page.MoreServers, page.MoreServers, page.Problems.Count, page.MoreProblems, page.Watch.Count, page.MoreWatch, page.Needs!.Count, page.MoreNeeds));
        Assert.Equal(["Production · 10 servers", "Production server", "Production server", "Production server", "Production server", "Production server", "Production server", "Production server", "Production server"],
            page.Servers!.Rows.Select(r => r is ExportGroupRow g ? $"{g.Label} · {g.Note}" : "Production server"));
        Assert.Equal("and 22 more in VITALS", OnCallPage.More(page.MoreServers));
    }

    [Fact]
    public void Each_step_holds_less_than_the_one_before()
    {
        var levels = OnCallPage.Levels;

        Assert.All(levels.Zip(levels.Skip(1)), pair => Assert.True(
            pair.First.Contacts >= pair.Second.Contacts && pair.First.Servers >= pair.Second.Servers && pair.First.Problems >= pair.Second.Problems
            && pair.First.Watch >= pair.Second.Watch && pair.First.Needs >= pair.Second.Needs && pair.First.Fix > pair.Second.Fix));
    }

    [Fact]
    public void Texts_are_clipped_to_what_a_page_holds()
    {
        var clipped = OnCallPage.Clip(OnCallPdfTests.Worst());

        Assert.InRange(clipped.Name.Length, 60, 64);
        Assert.EndsWith("…", clipped.Name, StringComparison.Ordinal);
        Assert.True(clipped.ShortDescription!.Length <= 160);
        Assert.True(clipped.Contacts[0].Name.Length <= 50);
        Assert.True(ExportValues.PlainText(((ExportDataRow)clipped.Servers!.Rows[1]).Cells[2]).Length <= 60);
    }

    [Fact]
    public void The_last_steps_clip_every_text_to_half_its_length_but_not_a_phone_number()
    {
        var worst = OnCallPdfTests.Worst();

        var page = OnCallPage.At(OnCallPage.Clip(worst), OnCallPage.Levels[^1]);

        Assert.Equal((true, true, false), (OnCallPage.Levels[^1].Short, OnCallPage.Levels[^2].Short, OnCallPage.Levels[^3].Short));
        Assert.InRange(page.Summary.Name.Length, 28, 32);
        Assert.True(page.Summary.ShortDescription!.Length <= 80);
        Assert.True(page.Contacts[0].Name.Length <= 25);
        Assert.Equal(OnCallPage.Clip(worst).Contacts[0].Phone, page.Contacts[0].Phone);
    }

    [Fact]
    public void A_fix_is_cut_at_its_length_with_an_ellipsis_and_never_inside_a_surrogate_pair()
    {
        IReadOnlyList<ExportInline> fix = [new TextRun("Run "), new TextRun("w32tm /resync", TextStyle.Code), new TextRun(" on hrapp-p01 😀😀 and check the offset.")];

        Assert.Equal("Run w32tm /resync on hrapp-p01 😀😀 and check the offset.", ExportValues.PlainText(OnCallPage.ClipInlines(fix, 200)));
        Assert.Equal("Run w32tm /resy…", ExportValues.PlainText(OnCallPage.ClipInlines(fix, 16)));
        Assert.Equal(new TextRun("w32tm /resy…", TextStyle.Code), OnCallPage.ClipInlines(fix, 16)[1]);
        Assert.Equal("Run w32tm /resync on hrapp-p01…", ExportValues.PlainText(OnCallPage.ClipInlines(fix, 33)));
    }
}
~~~~

Create `tests/Vitals.Export.Tests/OnCallPdfTests.cs`:

~~~~csharp
using System.Text;
using System.Text.RegularExpressions;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.OnCall;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>
/// The on-call summary as a PDF (sub-project 3 spec 3c, 7a, 6): the sample's page, read back with PdfPig, always one
/// page whatever the record holds, saying "and N more in VITALS" for what it cut.
/// </summary>
public sealed class OnCallPdfTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly DateTime At = new(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc);

    private static readonly ExportTheme Riverton = ExportTheme.Default with { OrganizationName = "Riverton County IT", FooterLine = "Riverton County IT · Internal use" };

    private static RenderedExport Render(OnCallSummary summary, ExportTheme? theme = null) => new OnCallRenderer().Render(summary, theme ?? Riverton);

    /// <summary>
    /// A summary longer than any page in every list and text; <paramref name="unbroken"/>, every text one word of W's
    /// (the widest letter) as long as the text, with nowhere a line could break.
    /// </summary>
    internal static OnCallSummary Worst(ExportFormat format = ExportFormat.Pdf, bool unbroken = false)
    {
        string Long(string word, int words) => unbroken ? new string('W', ((word.Length + 1) * words) - 1) : string.Join(" ", Enumerable.Repeat(word, words));
        var rows = new List<ExportRow>();
        foreach (var environment in new[] { "Production", "Integration", "Development" })
        {
            rows.Add(new ExportGroupRow(environment, "10 servers"));
            rows.AddRange(Enumerable.Range(1, 10).Select(i => new ExportDataRow(
            [
                [new TextRun($"{environment.ToLowerInvariant()}-application-server-{i:00}.corp.riverton.example", TextStyle.Mono)],
                [new TextRun("10.20.4.11", TextStyle.Mono), LineBreak.Instance, new TextRun("10.20.4.12", TextStyle.Mono)],
                [new TextRun(Long("Application", 12))],
                [new LinkRun("https://harbor.riverton.example/", "harbor.riverton.example")],
            ])));
        }

        return new OnCallSummary
        {
            RecordId = Guid.CreateVersion7(),
            Name = Long("Harbor", 30),
            KindText = "Database server",
            IsSystem = true,
            ShortDescription = Long("Payroll", 80),
            TypeLabel = Long("Vended", 20),
            OwnerName = Long("Whitfield", 20),
            ClassCode = "A",
            Facts = new ExportFacts(At, "Marcus Lee", new ExportOptions(format), At, "Dana Whitfield"),
            ProductionUrl = new OnCallLink("https://harbor.riverton.example/", "https://" + Long("harbor", 40).Replace(' ', '.') + ".example"),
            Connect = new OnCallConnect(Long("sqlclus01", 20).Replace(' ', '.'), Long("Generic", 80)),
            NeedsTitle = "Systems that need it",
            Needs = [.. Enumerable.Range(1, 12).Select(i => new OnCallSystem(Long($"System{i}", 10), "A", Long("through the Payroll database", 6)))],
            Watch = [.. Enumerable.Range(1, 10).Select(i => new OnCallWatch(i % 2 == 0 ? CardKind.Secret : CardKind.Certificate, Long($"secret{i}", 15), new DateOnly(2026, 10, 3).AddDays(i), Long("Payroll export feed", 6)))],
            Contacts = [.. Enumerable.Range(1, 20).Select(i => new OnCallContact(Long($"Contact{i}", 12), Long("Primary support", 10), "1-800-555-0142 ext 12345678", new LinkRun("mailto:someone@riverton.example", Long("someone", 20)), i % 2 == 0))],
            Servers = new TableBlock([new ExportColumn("Host"), new ExportColumn("IP", ColumnWidth.Ip), new ExportColumn("Role"), new ExportColumn("URL")], rows),
            Problems = [.. Enumerable.Range(1, 3).Select(i => new OnCallProblem($"KB-00{i}0", Long("Payroll export fails with SFTP timeout", 8), Long("Payroll export feed", 6), At, [new TextRun(Long("Re-apply rule RIV-HR-SFTP", 120)), new TextRun(Long("Test-NetConnection", 30), TextStyle.Code)]))],
        };
    }

    [Fact]
    public async Task Harbor_HR_is_the_samples_one_page()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Pdf);

        var file = Render(summary);

        Assert.Equal(("Harbor-HR-on-call-2026-10-03.pdf", "application/pdf"), (file.FileName, file.ContentType));
        using var pdf = new PdfText(file.Content);
        var page = Assert.Single(pdf.Pages);
        Assert.Equal("Harbor HR · On-call summary", pdf.Document.Information.Title);
        Assert.Equal((612, 792), ((int)Math.Round(pdf.Document.GetPage(1).Width), (int)Math.Round(pdf.Document.GetPage(1).Height)));
        foreach (var words in new[]
        {
            "RIVERTON COUNTY IT ON-CALL SUMMARY · OCT 3, 2026 AT 14:32 UTC Harbor HR", "SYSTEM CLASS", "Vended · owner Dana Whitfield",
            "PRODUCTION URL EXPIRED OR EXPIRING WITHIN 30 DAYS", "https://harbor.riverton.example CERT 12 d Oct 15", "svc_harbor_sftp SECRET 28 d Oct 31 · Payroll export feed",
            "WHO TO CALL IN THIS ORDER Dana Whitfield x4412 1 System owner · Internal dana.whitfield@riverton.example",
            "Northwind Support Desk 1-800-555-0142 4 Vendor support · External support.northwind.example",
            "ENVIRONMENTS HOST IP ROLE URL PRODUCTION 3 servers", "hrapp-d01.corp.riverton.example 10.40.4.11 All roles None",
            "TOP PROBLEMS · THE THREE NEWEST KNOWLEDGE ENTRIES Payroll export fails with SFTP timeout Payroll export feed · Sep 12, 2026 KB 0031 FIX Re-apply rule RIV-HR-SFTP",
            "Timecards missing for new hires Nightly roster sync · Jun 20, 2026 KB 0024",
            "Exported Oct 3, 2026 by Marcus Lee · Riverton County IT · Internal use CHECK VITALS FOR ANYTHING NEWER",
        })
        {
            Assert.Contains(words, page, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("more in VITALS", page, StringComparison.Ordinal);
        var bytes = Encoding.Latin1.GetString(file.Content);
        Assert.Contains("/URI(https://harbor.riverton.example/)", bytes, StringComparison.Ordinal);
        Assert.Contains("/URI(mailto:dana.whitfield@riverton.example)", bytes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_database_server_says_where_to_connect_who_needs_it_and_what_expires_next()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.SqlClus01, ExportFormat.Pdf);

        using var pdf = new PdfText(Render(summary).Content);

        var page = Assert.Single(pdf.Pages);
        foreach (var words in new[]
        {
            "SQLCLUS01", "DATABASE SERVER CLASS", "CONNECT TO SYSTEMS THAT NEED IT EXPIRED OR EXPIRING WITHIN 30 DAYS", "Nothing. Harbor HR",
            "Generic host name. Instance MSSQLSERVER on", "Next: the", "through the Payroll", "SERVERS HOST DNS ALIASES PLATFORM PRODUCTION 2 servers",
        })
        {
            Assert.Contains(words, page, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(PaperSize.Letter, "Barlow Condensed", false)]
    [InlineData(PaperSize.Letter, "Public Sans", false)]
    [InlineData(PaperSize.A4, "Barlow Condensed", false)]
    [InlineData(PaperSize.A4, "Public Sans", false)]
    [InlineData(PaperSize.Letter, "Barlow Condensed", true)]
    [InlineData(PaperSize.Letter, "Public Sans", true)]
    [InlineData(PaperSize.A4, "Barlow Condensed", true)]
    [InlineData(PaperSize.A4, "Public Sans", true)]
    public void Whatever_a_record_holds_the_summary_is_one_page_inside_its_margins_and_says_what_it_left_out(PaperSize paper, string font, bool unbroken)
    {
        var logo = new ExportLogo(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAALklEQVR42mMQd8gjCf2nMWAYddCogwbSQaTqJQYNLweNpqHRNDSahkYdNBwdBAAjEcbM4FA2JQAAAABJRU5ErkJggg=="), "image/png");
        var theme = Riverton with { OrganizationName = new string('O', 80), Logo = logo, Paper = paper, HeadingFont = font, BodyFont = font, FooterLine = new string('x', 120) };
        var summary = Worst(unbroken: unbroken);

        var file = Render(summary, theme);

        using var pdf = new PdfText(file.Content);
        var page = Assert.Single(pdf.Pages);
        Assert.Equal(4, Regex.Matches(page, @"and \d+ more in VITALS").Count);
        Assert.Contains("CHECK VITALS FOR ANYTHING NEWER", page, StringComparison.Ordinal);
        var printed = pdf.Document.GetPage(1);
        var margin = printed.Width - (13 / 25.4 * 72);
        Assert.All(printed.Letters, letter => Assert.True(letter.BoundingBox.Right <= margin + 1, $"\"{letter.Value}\" ends at {letter.BoundingBox.Right:0} points, past the margin at {margin:0}"));
        Assert.True(OnCallPage.Fit(summary, theme).Step < OnCallPage.Levels.Length - 1, "The longest summary needs the last step; there is no room to spare.");
    }

    [Fact]
    public void Summaries_made_at_the_same_time_are_laid_out_alike()
    {
        var theme = Riverton with { HeadingFont = "Public Sans", BodyFont = "Public Sans" };
        string Text(byte[] content)
        {
            using var pdf = new PdfText(content);
            return string.Join("\n---\n", pdf.Pages);
        }

        var alone = Text(Render(Worst(), theme).Content);
        var together = new string[24];

        Parallel.For(0, together.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => together[i] = Text(Render(Worst(unbroken: i % 2 == 1), theme).Content));

        Assert.All(together.Where((_, i) => i % 2 == 0), text => Assert.Equal(alone, text));
    }

    [Fact]
    public async Task The_theme_sets_the_paper_and_the_organization()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Pdf);

        using var pdf = new PdfText(Render(summary, ExportTheme.Default with { Paper = PaperSize.A4 }).Content);

        Assert.Equal((595, 842), ((int)Math.Round(pdf.Document.GetPage(1).Width), (int)Math.Round(pdf.Document.GetPage(1).Height)));
        Assert.StartsWith("VITALS ON-CALL SUMMARY", pdf.Pages[0], StringComparison.Ordinal);
        Assert.EndsWith("Exported Oct 3, 2026 by Marcus Lee CHECK VITALS FOR ANYTHING NEWER", pdf.Pages[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Json_is_not_an_on_call_format()
    {
        var error = Assert.Throws<NotSupportedException>(() => Render(Worst(ExportFormat.Json)));

        Assert.Equal("An on-call summary isn't made as JSON.", error.Message);
    }
}
~~~~

In `tests/Vitals.Export.Tests/Support/SampleExports.cs`, replace:

~~~~csharp

    /// <summary>The export of the named record with these options, as the API builds it.</summary>
~~~~

with:

~~~~csharp

    /// <summary>The on-call summary of the named record in this format, as the API builds it.</summary>
    public async Task<OnCallSummary> BuildOnCallAsync(string recordName, ExportFormat format)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        var id = await db.Records.Where(r => r.Name == recordName).Select(r => r.Id).SingleAsync();
        var built = await scope.ServiceProvider.GetRequiredService<OnCallBuilder>().BuildAsync(id, format);
        Assert.True(built.IsOk, built.Message);
        return built.Value!;
    }

    /// <summary>The export of the named record with these options, as the API builds it.</summary>
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -oE "error (CS|MSB|NU)[0-9]+: [^[]+" | sort -u | head -4
~~~~

Expected:

~~~~text
error CS0234: The type or namespace name 'OnCall' does not exist in the namespace 'Vitals.Export' (are you missing an assembly reference?) 
~~~~

- [ ] **Step 3: The page, the PDF, the shared text and the layout lock**

In `src/Vitals.Export/ExportTheme.cs`, replace:

~~~~csharp
using Vitals.Core.Export;

~~~~

with:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Pdf;

~~~~

and replace:

~~~~csharp
            using var stream = new MemoryStream(content, writable: false);
            using var image = XImage.FromStream(stream);
            return image.PixelWidth == size.Width && image.PixelHeight == size.Height ? null : unreadable;
        }
~~~~

with:

~~~~csharp
            using var stream = new MemoryStream(content, writable: false);
            lock (PdfFonts.Layout)
            {
                using var image = XImage.FromStream(stream);
                return image.PixelWidth == size.Width && image.PixelHeight == size.Height ? null : unreadable;
            }
        }
~~~~

Create `src/Vitals.Export/OnCall/OnCallPage.cs`:

~~~~csharp
using Vitals.Core.Export;
using Vitals.Export.Pdf;

namespace Vitals.Export.OnCall;

/// <summary>
/// What one printed page of an on-call summary holds (sub-project 3 spec 7a: "always fits one printed page, and says
/// 'and N more in VITALS' when something is cut"). Every text is clipped to a length a page can hold, then the lists are
/// capped: up to five contacts, eight servers, three problems with their fixes, four watched dates and five systems that
/// need a database. When the PDF of that is longer than a page, the caps come down a step at a time
/// (<see cref="Levels"/>) until it fits. Every format renders the same page, so they all say the same "and N more".
/// </summary>
internal sealed record OnCallPage
{
    /// <summary>
    /// The caps of each step, from the sample's page (five contacts, eight servers, three problems) down; the last two
    /// also clip every text to half its length. A record that holds the most of everything, every text at its longest,
    /// fits a step before the last on either paper in either font, so the last step is room to spare.
    /// </summary>
    internal static readonly OnCallLevel[] Levels =
    [
        new(Contacts: 5, Servers: 8, Problems: 3, Watch: 4, Needs: 5, Fix: 320),
        new(Contacts: 5, Servers: 6, Problems: 3, Watch: 4, Needs: 4, Fix: 240),
        new(Contacts: 4, Servers: 4, Problems: 3, Watch: 3, Needs: 3, Fix: 160),
        new(Contacts: 4, Servers: 2, Problems: 2, Watch: 3, Needs: 3, Fix: 120),
        new(Contacts: 3, Servers: 0, Problems: 2, Watch: 2, Needs: 2, Fix: 100),
        new(Contacts: 3, Servers: 0, Problems: 1, Watch: 2, Needs: 2, Fix: 80),
        new(Contacts: 2, Servers: 0, Problems: 1, Watch: 1, Needs: 1, Fix: 60),
        new(Contacts: 2, Servers: 0, Problems: 1, Watch: 1, Needs: 1, Fix: 40, Short: true),
        new(Contacts: 1, Servers: 0, Problems: 1, Watch: 1, Needs: 1, Fix: 20, Short: true),
    ];

    public required OnCallSummary Summary { get; init; }

    /// <summary>Which step of <see cref="Levels"/> the page is at.</summary>
    public int Step { get; init; }

    public required IReadOnlyList<OnCallContact> Contacts { get; init; }

    public int MoreContacts { get; init; }

    /// <summary>The servers' table with its rows capped (an environment's row only with a server under it), or null.</summary>
    public TableBlock? Servers { get; init; }

    public int ServerCount { get; init; }

    public int MoreServers { get; init; }

    public required IReadOnlyList<OnCallProblem> Problems { get; init; }

    public int MoreProblems { get; init; }

    public required IReadOnlyList<OnCallWatch> Watch { get; init; }

    public int MoreWatch { get; init; }

    public IReadOnlyList<OnCallSystem>? Needs { get; init; }

    public int MoreNeeds { get; init; }

    /// <summary>"and 3 more in VITALS".</summary>
    public static string More(int count) => $"and {count} more in VITALS";

    /// <summary>The page for this theme's paper and fonts: the first step whose PDF is one page (or the last step).</summary>
    public static OnCallPage Fit(OnCallSummary summary, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(theme);
        var clipped = Clip(summary);
        OnCallPage page = null!;
        for (var step = 0; step < Levels.Length; step++)
        {
            page = At(clipped, Levels[step]) with { Step = step };
            if (OnCallPdf.PageCount(page, theme) == 1)
            {
                break;
            }
        }

        return page;
    }

    /// <summary>The page with one step's caps.</summary>
    internal static OnCallPage At(OnCallSummary summary, OnCallLevel level)
    {
        if (level.Short)
        {
            summary = Clip(summary, 0.5);
        }

        var (servers, count, shown) = Capped(summary.Servers, level.Servers);
        var problems = summary.Problems.Take(level.Problems).Select(p => p with { Fix = ClipInlines(p.Fix, level.Fix) }).ToList();
        return new OnCallPage
        {
            Summary = summary,
            Contacts = summary.Contacts.Take(level.Contacts).ToList(),
            MoreContacts = Math.Max(0, summary.Contacts.Count - level.Contacts),
            Servers = servers,
            ServerCount = count,
            MoreServers = count - shown,
            Problems = problems,
            MoreProblems = summary.Problems.Count - problems.Count,
            Watch = summary.Watch.Take(level.Watch).ToList(),
            MoreWatch = Math.Max(0, summary.Watch.Count - level.Watch),
            Needs = summary.Needs?.Take(level.Needs).ToList(),
            MoreNeeds = Math.Max(0, (summary.Needs?.Count ?? 0) - level.Needs),
        };
    }

    /// <summary>
    /// Every text of the summary at a length the page can hold (a name of 64 characters, a fix of 320, …), or at
    /// <paramref name="scale"/> of it (never under 12 characters; a phone number is never cut shorter).
    /// </summary>
    internal static OnCallSummary Clip(OnCallSummary s, double scale = 1)
    {
        string C(string text, int length) => Printed.Clip(text, Math.Max(12, (int)(length * scale)));
        string? N(string? text, int length) => text is null ? null : C(text, length);
        OnCallWatch W(OnCallWatch watch) => watch with { Name = C(watch.Name, 40), RecordName = N(watch.RecordName, 40) };
        ExportRow R(ExportRow row) => row switch
        {
            ExportDataRow data => new ExportDataRow([.. data.Cells.Select(cell => ClipInlines(cell, 60))]),
            ExportGroupRow group => group with { Label = C(group.Label, 40) },
            _ => row,
        };

        return s with
        {
            Name = C(s.Name, 64),
            ShortDescription = N(s.ShortDescription, 160),
            TypeLabel = N(s.TypeLabel, 40),
            OwnerName = N(s.OwnerName, 60),
            OwnerFrom = N(s.OwnerFrom, 60),
            SystemName = N(s.SystemName, 60),
            ProductionUrl = s.ProductionUrl is { } url ? url with { Text = C(url.Text, 100) } : null,
            Connect = s.Connect is { } connect ? new OnCallConnect(C(connect.Host, 80), C(connect.Note, 200)) : null,
            Needs = s.Needs?.Select(n => new OnCallSystem(C(n.Name, 40), n.ClassCode is null ? null : Printed.Clip(n.ClassCode, 2), N(n.Via, 60))).ToList(),
            Watch = [.. s.Watch.Select(W)],
            Next = s.Next is { } next ? W(next) : null,
            Contacts = [.. s.Contacts.Select(c => new OnCallContact(
                C(c.Name, 50),
                N(c.Role, 60),
                c.Phone is null ? null : Printed.Clip(c.Phone, 24),
                c.Reach switch
                {
                    LinkRun link => link with { Text = C(link.Text, 60) },
                    TextRun text => text with { Text = C(text.Text, 60) },
                    var other => other,
                },
                c.IsInternal))],
            ContactsFrom = N(s.ContactsFrom, 60),
            Servers = s.Servers is { } table ? table with { Rows = [.. table.Rows.Select(R)] } : null,
            Problems = [.. s.Problems.Select(p => p with { Title = C(p.Title, 110), RecordName = C(p.RecordName, 60) })],
        };
    }

    /// <summary>Inlines up to <paramref name="length"/> characters of text, the last run ending "…" when cut.</summary>
    internal static IReadOnlyList<ExportInline> ClipInlines(IReadOnlyList<ExportInline> inlines, int length)
    {
        var kept = new List<ExportInline>();
        var left = length;
        foreach (var inline in inlines)
        {
            var text = inline switch
            {
                TextRun run => run.Text,
                LinkRun link => link.Text,
                LineBreak => " ",
                _ => string.Empty,
            };
            if (text.Length <= left)
            {
                kept.Add(inline);
                left -= text.Length;
                continue;
            }

            var cut = Printed.Clip(text, Math.Max(1, left));
            kept.Add(inline switch
            {
                TextRun run => run with { Text = cut },
                LinkRun link => link with { Text = cut },
                _ => new TextRun("…"),
            });
            break;
        }

        return kept;
    }

    /// <summary>The table with its first <paramref name="cap"/> servers, how many it has, and how many are shown.</summary>
    private static (TableBlock? Table, int Count, int Shown) Capped(TableBlock? table, int cap)
    {
        if (table is null)
        {
            return (null, 0, 0);
        }

        var count = table.Rows.Count(r => r is ExportDataRow);
        var rows = new List<ExportRow>();
        ExportGroupRow? group = null;
        var shown = 0;
        foreach (var row in table.Rows)
        {
            if (row is ExportGroupRow heading)
            {
                group = heading;
            }
            else if (shown < cap)
            {
                if (group is not null)
                {
                    rows.Add(group);
                    group = null;
                }

                rows.Add(row);
                shown++;
            }
        }

        return (table with { Rows = rows }, count, shown);
    }
}

/// <summary>
/// One step's caps: how many contacts, servers, problems, watched dates and needing systems, a fix's length, and
/// whether every text is clipped to half its length.
/// </summary>
internal sealed record OnCallLevel(int Contacts, int Servers, int Problems, int Watch, int Needs, int Fix, bool Short = false);
~~~~

Create `src/Vitals.Export/OnCall/OnCallPdf.cs`:

~~~~csharp
using System.Globalization;
using System.Text;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using Vitals.Core.Export;
using Vitals.Export.Pdf;
using MColor = MigraDoc.DocumentObjectModel.Color;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as one printed page (sub-project 3 spec 3c; the approved sample
/// <c>docs/design-samples/sub-project-3/on-call-summary.html</c>, printed): the header plate (organization, "On call",
/// the record and its class), the boxes (where to connect or the production URL, the systems that need it, what expires
/// within 30 days), who to call in order, the servers and the newest problems with their fixes, and in the page's foot
/// who exported it and "Check VITALS for anything newer". The theme's paper, fonts and accent; the sample's print sizes
/// (its pixels times 0.75) and margins (10 mm at the top, 13 mm at the sides and the bottom). Links are http, https or
/// mailto only.
/// </summary>
internal static class OnCallPdf
{
    public const string ContentType = "application/pdf";

    public static byte[] Render(OnCallPage page, ExportTheme theme)
    {
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            var writer = new Writer(page, theme);
            var renderer = new PdfDocumentRenderer { Document = writer.Build(), Language = "en" };
            renderer.RenderDocument();
            var pdf = renderer.PdfDocument;
            var facts = page.Summary.Facts;
            pdf.Info.Creator = "VITALS";
            pdf.Info.CreationDate = facts.ExportedAt;
            pdf.Info.ModificationDate = facts.ExportedAt;
            using var stream = new MemoryStream();
            pdf.Save(stream, closeStream: false);
            return stream.ToArray();
        }
    }

    /// <summary>How many pages the page takes when laid out (one, unless it is still too long).</summary>
    public static int PageCount(OnCallPage page, ExportTheme theme)
    {
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            var renderer = new DocumentRenderer(new Writer(page, theme).Build());
            renderer.PrepareDocument();
            return renderer.FormattedDocument!.PageCount;
        }
    }

    /// <summary>The page's margins and footer, in millimetres (the sample's @page rule).</summary>
    internal const double TopMm = 10;

    internal const double SideMm = 13;

    internal const double BottomMm = 13;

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
        private static readonly MColor White = Hex("#FFFFFF");
        private static readonly MColor OnAccentDim = Hex("#D0D3D8");

        private const string Mono = ExportFonts.MartianMono;
        private const string MonoMedium = ExportFonts.MartianMono + PdfFonts.SemiBold;
        private const double Line = 0.75;
        private const double Line2 = 1.5;
        private const double Gap = 6;
        private const double BoxGap = 12;

        private readonly OnCallPage _page;
        private readonly ExportTheme _theme;
        private readonly Document _doc = new();
        private readonly MColor _accent;
        private readonly string _head;
        private readonly string _headSemi;
        private readonly string _body;
        private readonly string _bodySemi;
        private readonly double _width;
        private readonly XGraphics _measure = XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
        private Section _section = null!;

        public Writer(OnCallPage page, ExportTheme theme)
        {
            _page = page;
            _theme = theme;
            _accent = Hex(theme.SafeAccent);
            _head = theme.SafeHeadingFont;
            _headSemi = _head + PdfFonts.SemiBold;
            _body = theme.SafeBodyFont;
            _bodySemi = _body + PdfFonts.SemiBold;
            _width = ExportPage.Points(ExportPage.SizeMm(theme.Paper).Width - (2 * SideMm));
        }

        private OnCallSummary Summary => _page.Summary;

        public Document Build()
        {
            _doc.Info.Title = Printed.Clean($"{Summary.Name} · On-call summary");
            _doc.Info.Author = Printed.Clean(Summary.Facts.ExportedBy);
            _doc.Info.Subject = Printed.Clean($"On-call summary · {_theme.OrganizationText}");
            var normal = _doc.Styles[StyleNames.Normal]!;
            normal.Font.Name = _body;
            normal.Font.Size = 9;
            normal.Font.Color = Ink;
            normal.ParagraphFormat.LineSpacingRule = LineSpacingRule.Multiple;
            normal.ParagraphFormat.LineSpacing = 1.15;

            _section = _doc.AddSection();
            var (width, height) = ExportPage.SizeMm(_theme.Paper);
            var setup = _section.PageSetup;
            setup.PageFormat = _theme.Paper == PaperSize.A4 ? PageFormat.A4 : PageFormat.Letter;
            setup.PageWidth = Unit.FromMillimeter(width);
            setup.PageHeight = Unit.FromMillimeter(height);
            setup.TopMargin = Unit.FromMillimeter(TopMm);
            setup.BottomMargin = Unit.FromMillimeter(BottomMm);
            setup.LeftMargin = Unit.FromMillimeter(SideMm);
            setup.RightMargin = Unit.FromMillimeter(SideMm);
            setup.FooterDistance = Unit.FromMillimeter(6);
            Footer();

            Header();
            Space(Gap);
            Boxes();
            Space(Gap);
            WhoToCall();
            if (_page.Servers is not null || _page.ServerCount > 0)
            {
                Space(Gap);
                Servers();
            }

            if (_page.Problems.Count > 0)
            {
                Space(Gap);
                Problems();
            }

            return _doc;
        }

        /// <summary>
        /// The page's foot: who exported it and when, and the theme's footer line (on two lines when it is long); on the
        /// right "Check VITALS for anything newer".
        /// </summary>
        private void Footer()
        {
            var table = _section.Footers.Primary.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.LeftPadding = table.RightPadding = table.TopPadding = table.BottomPadding = 0;
            table.AddColumn(_width - 150);
            table.AddColumn(150);
            var row = table.AddRow();
            Run(row.Cells[0].AddParagraph(), OnCallText.FooterLeft(Summary, _theme), _body, 7.5, Steel);
            var right = row.Cells[1].AddParagraph();
            right.Format.Alignment = ParagraphAlignment.Right;
            Run(right, OnCallText.FooterRight.ToUpperInvariant(), _headSemi, 7.5, Ink);
        }

        // ---------------------------------------------------------------- the header plate

        private void Header()
        {
            var table = Table();
            table.AddColumn(116);
            table.AddColumn(_width - 116 - 62);
            table.AddColumn(62);

            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.TopPadding = strip.BottomPadding = 3;
            strip.Cells[0].MergeRight = 2;
            Rule(strip.Cells[0], Hair);
            var head = strip.Cells[0].AddParagraph();
            head.Format.TabStops.AddTabStop(_width - 24, TabAlignment.Right);
            Logo(head);
            Run(head, Printed.Clip(_theme.OrganizationText, 60).ToUpperInvariant(), _headSemi, 7.875, Ink);
            head.AddTab();
            Run(head, OnCallText.Strip(Summary).ToUpperInvariant(), _headSemi, 7.875, Steel);

            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            var key = row.Cells[0];
            key.Shading.Color = _accent;
            key.Borders.Right.Width = Line2;
            key.Borders.Right.Color = Edge;
            Run(key.AddParagraph(), "ON CALL", _head, 24, White, bold: true).Font.Bold = true;
            Run(key.AddParagraph(), Summary.KindText.ToUpperInvariant(), _headSemi, 7.875, OnAccentDim);

            var title = row.Cells[1];
            var name = title.AddParagraph();
            name.Format.SpaceAfter = 3;
            name.Format.LineSpacingRule = LineSpacingRule.Multiple;
            name.Format.LineSpacing = 0.95;
            Run(name, Summary.Name, _head, 30, Ink, bold: true);
            var about = title.AddParagraph();
            foreach (var (text, strong) in OnCallText.About(Summary))
            {
                Run(about, text, strong ? _bodySemi : _body, 9, strong ? Ink : Steel);
            }

            var cls = row.Cells[2];
            cls.Borders.Left.Width = Line;
            cls.Borders.Left.Color = Hair;
            var letter = cls.AddParagraph();
            letter.Format.Alignment = ParagraphAlignment.Center;
            letter.Format.Shading.Color = _accent;
            letter.Format.LeftIndent = letter.Format.RightIndent = 3;
            letter.Format.LineSpacingRule = LineSpacingRule.Exactly;
            letter.Format.LineSpacing = 36;
            Run(letter, Summary.ClassCode ?? "–", _head, 24, White, bold: true);
            var under = cls.AddParagraph();
            under.Format.Alignment = ParagraphAlignment.Center;
            under.Format.SpaceBefore = 3;
            Run(under, "CLASS", _headSemi, 7.875, Steel);

            row.TopPadding = 9;
            row.BottomPadding = 9;
            Outline(table, Edge, Line2);
        }

        /// <summary>The theme's logo, at most 10 points high and 60 wide (the renderer has checked that it reads as a picture).</summary>
        private void Logo(Paragraph paragraph)
        {
            if (_theme.SafeLogo is not { } logo || ImageSize.Read(logo.Content, logo.ContentType) is not { } size)
            {
                return;
            }

            var scale = Math.Min(10.0 / size.Height, 60.0 / size.Width);
            var image = paragraph.AddImage("base64:" + Convert.ToBase64String(logo.Content));
            image.Width = size.Width * scale;
            image.Height = size.Height * scale;
            image.LockAspectRatio = true;
            paragraph.AddText(" ");
        }

        // ---------------------------------------------------------------- the boxes

        /// <summary>One box of the row: its sub-columns' widths (weights of the box), its label, and its lines (rows).</summary>
        private sealed record Box(double Weight, double[] Columns, string Label, List<Action<Row, int>> Lines);

        /// <summary>
        /// The row of boxes, as one table: each box is a group of columns with a gap between boxes, its label in the first
        /// row and a line a row (so a watched date's tag and a system's class can be shaded cells); a box with fewer lines
        /// fills the rows under it.
        /// </summary>
        private void Boxes()
        {
            var boxes = new List<Box>();
            if (Summary.Connect is { } connect)
            {
                // A database server with a production URL too: the URL goes under where to connect, in the same box.
                boxes.Add(new Box(1.4, [1], "Connect to", [(row, at) =>
                {
                    Lines(row.Cells[at], (connect.Host, MonoMedium, 9.75, Ink), (connect.Note, _body, 8.25, Steel));
                    if (Summary.ProductionUrl is { } also)
                    {
                        var label = row.Cells[at].AddParagraph();
                        label.Format.SpaceBefore = 6;
                        Run(label, "PRODUCTION URL", _head, 8.25, Ink, bold: true);
                        Link(row.Cells[at].AddParagraph(), also.Href, also.Text, MonoMedium, 9.75);
                    }
                }]));
            }
            else if (Summary.ProductionUrl is { } url)
            {
                boxes.Add(new Box(1, [1], "Production URL", [(row, at) => Link(row.Cells[at].AddParagraph(), url.Href, url.Text, MonoMedium, 9.75)]));
            }

            if (_page.Needs is { } needs)
            {
                var lines = needs.Select(system => (Action<Row, int>)((row, at) =>
                {
                    Square(row.Cells[at], system.ClassCode ?? "–");
                    Lines(row.Cells[at + 1], (system.Name, _bodySemi, 9.75, Ink), (system.Via ?? string.Empty, _body, 8.25, Steel));
                })).ToList();
                if (needs.Count == 0)
                {
                    lines.Add((row, at) => Lines(Merged(row, at), (Summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet.", _body, 8.25, Steel)));
                }

                if (_page.MoreNeeds > 0)
                {
                    lines.Add((row, at) => Lines(Merged(row, at), (OnCallPage.More(_page.MoreNeeds), _body, 8.25, Steel)));
                }

                boxes.Add(new Box(1, [28, 1], Summary.NeedsTitle ?? "Systems that need it", lines));
            }

            var watch = _page.Watch.Select(item => (Action<Row, int>)((row, at) =>
            {
                Tag(row.Cells[at], item);
                Lines(row.Cells[at + 1], (item.Name, Mono, 8.25, Ink), (OnCallText.When(item), _body, 8.25, Steel));
            })).ToList();
            if (_page.Watch.Count == 0)
            {
                watch.Add((row, at) => Lines(Merged(row, at), OnCallText.Quiet(Summary).Select((text, i) => (text, _body, i == 0 ? 9 : 8.25, i == 0 ? Ink : Steel)).ToArray()));
            }

            if (_page.MoreWatch > 0)
            {
                watch.Add((row, at) => Lines(Merged(row, at), (OnCallPage.More(_page.MoreWatch), _body, 8.25, Steel)));
            }

            boxes.Add(new Box(1, [70, 1], OnCallText.WatchTitle, watch));

            var table = Table();
            var gaps = (boxes.Count - 1) * BoxGap;
            var weights = boxes.Sum(b => b.Weight);
            var starts = new List<int>();
            foreach (var (box, index) in boxes.Select((b, i) => (b, i)))
            {
                if (index > 0)
                {
                    table.AddColumn(BoxGap).LeftPadding = 0;
                }

                starts.Add(table.Columns.Count);
                var width = (_width - gaps) * box.Weight / weights;
                var fixedWidth = box.Columns.Where(c => c > 1).Sum();
                foreach (var (part, i) in box.Columns.Select((c, i) => (c, i)))
                {
                    var column = table.AddColumn(part > 1 ? part : width - fixedWidth);
                    column.LeftPadding = i == 0 ? 9 : 3;
                    column.RightPadding = i == box.Columns.Length - 1 ? 9 : 3;
                }
            }

            var rows = 1 + boxes.Max(b => b.Lines.Count);
            for (var r = 0; r < rows; r++)
            {
                var row = table.AddRow();
                row.TopPadding = r == 0 ? 7 : 2;
                row.BottomPadding = r == rows - 1 ? 7 : 2;
                row.VerticalAlignment = VerticalAlignment.Top;
            }

            for (var b = 0; b < boxes.Count; b++)
            {
                var box = boxes[b];
                var start = starts[b];
                var label = table.Rows[0].Cells[start];
                label.MergeRight = box.Columns.Length - 1;
                Run(label.AddParagraph(), box.Label.ToUpperInvariant(), _head, 8.25, Ink, bold: true);
                for (var l = 0; l < box.Lines.Count; l++)
                {
                    box.Lines[l](table.Rows[l + 1], start);
                }

                // A box with fewer lines than the row's tallest: its last line (or an empty cell) takes the rows under it.
                var last = box.Lines.Count;
                if (last < rows - 1)
                {
                    var cell = table.Rows[Math.Max(1, last)].Cells[start];
                    if (last > 0 && box.Columns.Length == 1)
                    {
                        cell.MergeDown = rows - 1 - last;
                    }
                    else
                    {
                        var filler = table.Rows[last + 1].Cells[start];
                        filler.MergeRight = box.Columns.Length - 1;
                        filler.MergeDown = rows - 2 - last;
                    }
                }

                OutlineRange(table, start, start + box.Columns.Length - 1, HairStrong, Line);
            }
        }

        /// <summary>The cell across a box's columns, for a line that isn't split into a tag (or class) and text.</summary>
        private static Cell Merged(Row row, int at)
        {
            var cell = row.Cells[at];
            cell.MergeRight = 1;
            return cell;
        }

        /// <summary>A watched date's tag, as tall as its line: amber up to 30 days, red up to 7 or past, "CERT  12 d".</summary>
        private void Tag(Cell cell, OnCallWatch item)
        {
            var critical = item.IsCritical(Summary.Facts.Day);
            var color = critical ? White : Ink;
            var paragraph = cell.AddParagraph();
            paragraph.Format.Alignment = ParagraphAlignment.Center;
            paragraph.Format.Shading.Color = critical ? Red : Amber;
            paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
            paragraph.Format.LineSpacing = 13;
            Run(paragraph, item.KindText.ToUpperInvariant() + "  ", _head, 7.875, color, bold: true);
            Run(paragraph, item.DaysText(Summary.Facts.Day), MonoMedium, 7.5, color);
        }

        /// <summary>A system's class letter on a small square of the accent.</summary>
        private void Square(Cell cell, string code)
        {
            var paragraph = cell.AddParagraph();
            paragraph.Format.Alignment = ParagraphAlignment.Center;
            paragraph.Format.Shading.Color = _accent;
            paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
            paragraph.Format.LineSpacing = 15;
            Run(paragraph, code, _head, 9.75, White, bold: true);
        }

        // ---------------------------------------------------------------- who to call

        private void WhoToCall()
        {
            var table = Table();
            table.AddColumn(42).LeftPadding = 0;
            table.AddColumn(_width - 42 - 190).LeftPadding = 12;
            table.AddColumn(190).RightPadding = 12;

            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.TopPadding = strip.BottomPadding = 3;
            strip.Cells[0].MergeRight = 1;
            var title = strip.Cells[0].AddParagraph();
            title.Format.LeftIndent = 12;
            Run(title, "WHO TO CALL", _head, 9, Ink, bold: true);
            if (Summary.ContactsFrom is { } from)
            {
                Run(title, $"  ·  FROM {from.ToUpperInvariant()}", _headSemi, 9, Steel);
            }

            var order = strip.Cells[2].AddParagraph();
            order.Format.Alignment = ParagraphAlignment.Right;
            Run(order, "IN THIS ORDER", _headSemi, 9, Steel);
            foreach (var cell in strip.Cells.Cast<Cell>())
            {
                Rule(cell, Hair);
            }

            for (var i = 0; i < _page.Contacts.Count; i++)
            {
                var contact = _page.Contacts[i];
                var row = table.AddRow();
                row.VerticalAlignment = VerticalAlignment.Center;
                row.TopPadding = row.BottomPadding = 3;
                var n = row.Cells[0];
                n.Borders.Right.Width = Line;
                n.Borders.Right.Color = i == 0 ? _accent : Hair;
                if (i == 0)
                {
                    n.Shading.Color = _accent;
                }

                var number = n.AddParagraph();
                number.Format.Alignment = ParagraphAlignment.Center;
                Run(number, (i + 1).ToString(CultureInfo.InvariantCulture), _head, 24, i == 0 ? White : Ink, bold: true);

                var who = row.Cells[1];
                Run(who.AddParagraph(), contact.Name, _bodySemi, 11.25, Ink);
                var role = who.AddParagraph();
                if (contact.Role is { } text)
                {
                    Run(role, text + " · ", _body, 9, Steel);
                }

                Run(role, contact.IsInternal ? "Internal" : "External", _body, 9, contact.IsInternal ? Steel : Ink);

                var tel = row.Cells[2];
                if (contact.Phone is { } phone)
                {
                    var p = tel.AddParagraph();
                    p.Format.Alignment = ParagraphAlignment.Right;
                    Run(p, phone, MonoMedium, 12.75, Ink);
                }

                if (contact.Reach is { } reach)
                {
                    var p = tel.AddParagraph();
                    p.Format.Alignment = ParagraphAlignment.Right;
                    if (reach is LinkRun link)
                    {
                        Link(p, link.Href, link.Text, Mono, 7.5, Steel);
                    }
                    else
                    {
                        Run(p, ExportValues.PlainText([reach]), Mono, 7.5, Steel);
                    }
                }

                if (i < _page.Contacts.Count - 1 || _page.MoreContacts > 0)
                {
                    foreach (var cell in row.Cells.Cast<Cell>())
                    {
                        Rule(cell, Hair);
                    }
                }
            }

            if (_page.Contacts.Count == 0 || _page.MoreContacts > 0)
            {
                var row = table.AddRow();
                row.TopPadding = row.BottomPadding = 4;
                var cell = row.Cells[1];
                cell.MergeRight = 1;
                Run(cell.AddParagraph(), _page.Contacts.Count == 0 ? "No support contacts recorded yet." : OnCallPage.More(_page.MoreContacts), _body, 8.25, Steel);
            }

            Outline(table, Edge, Line2);
        }

        // ---------------------------------------------------------------- servers and problems

        private void Servers()
        {
            var label = _section.AddParagraph();
            label.Format.SpaceAfter = 3;
            label.Format.KeepWithNext = true;
            Run(label, Summary.ServersTitle.ToUpperInvariant(), _head, 8.25, Ink, bold: true);
            if (_page.Servers is not { Rows.Count: > 0 } servers)
            {
                Run(_section.AddParagraph(), ExportText.Count(_page.ServerCount, "server", "servers") + " in VITALS", _body, 8.25, Steel);
                return;
            }

            var widths = TableWidths.For(servers, _width, _theme);
            var table = Table();
            foreach (var width in widths)
            {
                var column = table.AddColumn(width);
                column.LeftPadding = 0;
                column.RightPadding = 6;
            }

            var header = table.AddRow();
            header.HeadingFormat = true;
            header.BottomPadding = 3;
            for (var c = 0; c < servers.Columns.Count; c++)
            {
                Run(header.Cells[c].AddParagraph(), servers.Columns[c].Header.ToUpperInvariant(), _headSemi, 7.875, Steel);
                header.Cells[c].Borders.Bottom.Width = Line2;
                header.Cells[c].Borders.Bottom.Color = Ink;
            }

            foreach (var row in servers.Rows)
            {
                var line = table.AddRow();
                line.TopPadding = line.BottomPadding = 2;
                if (row is ExportGroupRow group)
                {
                    line.TopPadding = 4;
                    line.Cells[0].MergeRight = servers.Columns.Count - 1;
                    var paragraph = line.Cells[0].AddParagraph();
                    Run(paragraph, group.Label.ToUpperInvariant(), _head, 8.25, Ink, bold: true);
                    if (group.Note is { } note)
                    {
                        Run(paragraph, "   " + note, _body, 8.25, Steel);
                    }
                }
                else if (row is ExportDataRow data)
                {
                    for (var c = 0; c < servers.Columns.Count && c < data.Cells.Count; c++)
                    {
                        Inlines(line.Cells[c].AddParagraph(), data.Cells[c], 8.25);
                    }
                }

                foreach (var cell in line.Cells.Cast<Cell>())
                {
                    Rule(cell, Hair);
                }
            }

            if (_page.MoreServers > 0)
            {
                Run(_section.AddParagraph(), OnCallPage.More(_page.MoreServers), _body, 8.25, Steel).Bold = false;
            }
        }

        private void Problems()
        {
            var label = _section.AddParagraph();
            label.Format.SpaceAfter = 2;
            label.Format.KeepWithNext = true;
            Run(label, "TOP PROBLEMS", _head, 8.25, Ink, bold: true);
            Run(label, "  ·  " + OnCallText.ProblemsNote.ToUpperInvariant(), _headSemi, 7.875, Steel);

            var table = Table();
            var plate = table.AddColumn(15);
            plate.LeftPadding = plate.RightPadding = 0;
            var number = table.AddColumn(29);
            number.LeftPadding = number.RightPadding = 0;
            table.AddColumn(_width - 44).LeftPadding = 9;
            for (var i = 0; i < _page.Problems.Count; i++)
            {
                var problem = _page.Problems[i];
                var top = table.AddRow();
                top.TopPadding = 5;

                // The KB plate: "KB" on the accent, then the number, framed; as tall as one line whatever the title's.
                var k = top.Cells[0].AddParagraph();
                k.Format.Alignment = ParagraphAlignment.Center;
                k.Format.Shading.Color = _accent;
                Plate(k);
                Run(k, "KB", _head, 6.75, White, bold: true);
                var d = top.Cells[1].AddParagraph();
                d.Format.Alignment = ParagraphAlignment.Center;
                Plate(d);
                Run(d, problem.Number.StartsWith("KB-", StringComparison.Ordinal) ? problem.Number[3..] : problem.Number, MonoMedium, 7.5, Ink);

                var title = top.Cells[2].AddParagraph();
                Run(title, problem.Title, _bodySemi, 9.75, Ink);
                Run(title, $"   {problem.RecordName} · {ExportText.Day(problem.CreatedAt)}", _body, 8.25, Steel);

                var fix = table.AddRow();
                fix.TopPadding = 1;
                fix.BottomPadding = 5;
                var text = fix.Cells[2].AddParagraph();
                Run(text, "FIX  ", _head, 7.875, Steel, bold: true);
                Inlines(text, problem.Fix, 9);
                if (i < _page.Problems.Count - 1 || _page.MoreProblems > 0)
                {
                    foreach (var cell in fix.Cells.Cast<Cell>())
                    {
                        Rule(cell, Hair);
                    }
                }

                top.KeepWith = 1;
            }

            if (_page.MoreProblems > 0)
            {
                var more = table.AddRow();
                more.TopPadding = 4;
                more.Cells[2].AddParagraph().AddFormattedText(OnCallPage.More(_page.MoreProblems)).Font.Color = Steel;
            }
        }

        /// <summary>One half of a KB plate: one line high, framed in the edge colour.</summary>
        private static void Plate(Paragraph paragraph)
        {
            paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
            paragraph.Format.LineSpacing = 12;
            foreach (var border in new[] { paragraph.Format.Borders.Top, paragraph.Format.Borders.Bottom, paragraph.Format.Borders.Left, paragraph.Format.Borders.Right })
            {
                border.Width = Line;
                border.Color = Edge;
            }
        }

        // ---------------------------------------------------------------- text

        /// <summary>Paragraphs in a cell, one for each (text, font, size, colour).</summary>
        private void Lines(Cell cell, params (string Text, string Font, double Size, MColor Color)[] lines)
        {
            foreach (var (text, font, size, color) in lines.Where(l => l.Text.Length > 0))
            {
                Run(cell.AddParagraph(), text, font, size, color);
            }
        }

        private void Inlines(Paragraph paragraph, IReadOnlyList<ExportInline> inlines, double size)
        {
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case TextRun run:
                        var mono = (run.Style & (TextStyle.Mono | TextStyle.Code)) != 0;
                        var formatted = Run(paragraph, run.Text, mono ? Mono : _body, mono ? size - 0.75 : size, (run.Style & TextStyle.Muted) != 0 ? Steel : Ink);
                        formatted.Bold = (run.Style & TextStyle.Bold) != 0;
                        formatted.Italic = (run.Style & TextStyle.Italic) != 0;
                        break;
                    case LinkRun link:
                        Link(paragraph, link.Href, link.Text, (link.Style & TextStyle.Mono) != 0 ? Mono : _body, size, Ink);
                        break;
                    case LineBreak:
                        paragraph.AddText(" ");
                        break;
                }
            }
        }

        /// <summary>A link when the address is http, https or mailto, else its text.</summary>
        private void Link(Paragraph paragraph, string href, string text, string font, double size, MColor? color = null)
        {
            if (ExportValues.SafeHref(href) is { } safe)
            {
                var hyperlink = paragraph.AddHyperlink(safe, HyperlinkType.Web);
                var run = hyperlink.AddFormattedText();
                run.Font.Name = font;
                run.Font.Size = size;
                run.Font.Color = color ?? Ink;
                PdfRuns.Fill(run, Wrappable(paragraph, text, font, size, bold: false), _body);
            }
            else
            {
                Run(paragraph, text, font, size, color ?? Ink);
            }
        }

        private FormattedText Run(Paragraph paragraph, string text, string font, double size, MColor color, bool bold = false)
        {
            var run = paragraph.AddFormattedText();
            run.Font.Name = font;
            run.Font.Size = size;
            run.Font.Color = color;
            run.Font.Bold = bold;
            PdfRuns.Fill(run, Wrappable(paragraph, text, font, size, bold), _body);
            return run;
        }

        /// <summary>
        /// The text, cleaned, with places a line may break: PDF lines break only at spaces, so a long word gets break
        /// points after its punctuation (<see cref="Printed.Breakable(string)"/>), and a word still wider than the room the
        /// paragraph has (a name of 64 W's, an address without dots) a break point after every character, so it wraps
        /// at the edge instead of running off the page. Words that fit are never broken.
        /// </summary>
        private string Wrappable(Paragraph paragraph, string text, string font, double size, bool bold)
        {
            var clean = Printed.Breakable(Printed.Clean(text));
            var room = Room(paragraph);
            var xfont = new XFont(font, size, bold ? XFontStyleEx.Bold : XFontStyleEx.Regular);
            var result = new StringBuilder(clean.Length);
            var word = new StringBuilder();
            void Flush()
            {
                if (word.Length > 0 && _measure.MeasureString(word.ToString(), xfont).Width > room)
                {
                    for (var i = 0; i < word.Length; i++)
                    {
                        result.Append(word[i]);
                        if (!char.IsHighSurrogate(word[i]))
                        {
                            result.Append('\u200B');
                        }
                    }
                }
                else
                {
                    result.Append(word);
                }

                word.Clear();
            }

            foreach (var c in clean)
            {
                if (c is ' ' or '\u200B')
                {
                    Flush();
                    result.Append(c);
                }
                else
                {
                    word.Append(c);
                }
            }

            Flush();
            return result.ToString();
        }

        /// <summary>
        /// The width a paragraph's lines have: its cell's columns (the cells it is merged across), or the page's, less
        /// the widest padding the page uses on each side (12 points) and the paragraph's indents.
        /// </summary>
        private double Room(Paragraph paragraph)
        {
            var width = _width;
            if (DocumentRelations.GetParentOfType(paragraph, typeof(Cell)) is Cell { Table: { } table, Column: { } column } cell)
            {
                width = 0;
                for (var c = column.Index; c <= column.Index + cell.MergeRight && c < table.Columns.Count; c++)
                {
                    width += table.Columns[c].Width.Point;
                }

                width -= 24;
            }

            return Math.Max(12, width - paragraph.Format.LeftIndent.Point - paragraph.Format.RightIndent.Point);
        }

        private Table Table()
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.LeftPadding = table.RightPadding = 9;
            return table;
        }

        /// <summary>An empty line of the given height between blocks.</summary>
        private void Space(double points)
        {
            var gap = _section.AddParagraph();
            gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
            gap.Format.LineSpacing = points;
            gap.Format.Font.Size = 1;
        }

        private static void Rule(Cell cell, MColor color)
        {
            cell.Borders.Bottom.Width = Line;
            cell.Borders.Bottom.Color = color;
        }

        /// <summary>A border around a table's outside edge.</summary>
        private static void Outline(Table table, MColor color, double width) => OutlineRange(table, 0, table.Columns.Count - 1, color, width);

        /// <summary>A border around columns <paramref name="first"/> to <paramref name="last"/> of every row (one box of the row).</summary>
        private static void OutlineRange(Table table, int first, int last, MColor color, double width)
        {
            static void Set(Border border, MColor color, double width)
            {
                border.Width = width;
                border.Color = color;
            }

            for (var r = 0; r < table.Rows.Count; r++)
            {
                var row = table.Rows[r];
                Set(row.Cells[first].Borders.Left, color, width);
                for (var c = first; c <= last; c++)
                {
                    var cell = row.Cells[c];
                    if (r == 0)
                    {
                        Set(cell.Borders.Top, color, width);
                    }

                    if (r + cell.MergeDown == table.Rows.Count - 1)
                    {
                        Set(cell.Borders.Bottom, color, width);
                    }

                    if (c + cell.MergeRight == last)
                    {
                        Set(cell.Borders.Right, color, width);
                    }
                }
            }
        }

        private static MColor Hex(string hex) => MColor.FromRgb(
            byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }
}
~~~~

Create `src/Vitals.Export/OnCall/OnCallRenderer.cs`:

~~~~csharp
using Vitals.Core.Export;

namespace Vitals.Export.OnCall;

/// <summary>Makes the file of an on-call summary in the format its facts name: HTML, PDF, Word or Markdown (never JSON).</summary>
public interface IOnCallRenderer
{
    RenderedExport Render(OnCallSummary summary, ExportTheme theme);
}

/// <summary>
/// The on-call summary's renderers (sub-project 3 spec 3c). Each renders the same page (<see cref="OnCallPage.Fit"/>):
/// the lists capped so the PDF is one page, "and N more in VITALS" where something is cut.
/// </summary>
public sealed class OnCallRenderer : IOnCallRenderer
{
    /// <summary>The formats an on-call summary comes in, in the on-call menu's order.</summary>
    public static IReadOnlyList<ExportFormat> Formats { get; } = [ExportFormat.Html, ExportFormat.Pdf, ExportFormat.Word, ExportFormat.Markdown];

    public RenderedExport Render(OnCallSummary summary, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(theme);
        var format = summary.Facts.Options.Format;
        if (!Formats.Contains(format))
        {
            throw new NotSupportedException($"An on-call summary isn't made as {ExportFormats.Label(format)}.");
        }

        // A logo that doesn't decode is left out; checked once here (it decodes the picture), not on each layout of the page.
        if (theme.SafeLogo is { } logo && ExportLogos.Refusal(logo.Content, logo.ContentType) is not null)
        {
            theme = theme with { Logo = null };
        }

        var page = OnCallPage.Fit(summary, theme);
        return format switch
        {
            ExportFormat.Pdf => new(OnCallText.FileName(summary, "pdf"), OnCallPdf.ContentType, OnCallPdf.Render(page, theme)),
            _ => throw new NotSupportedException($"There is no on-call renderer for {ExportFormats.Label(format)} yet."),
        };
    }
}
~~~~

Create `src/Vitals.Export/OnCall/OnCallText.cs`:

~~~~csharp
using System.Globalization;
using Vitals.Core.Export;

namespace Vitals.Export.OnCall;

/// <summary>What every format of the on-call summary says the same way (the approved sample's words).</summary>
internal static class OnCallText
{
    public const string WatchTitle = "Expired or expiring within 30 days";

    public const string ProblemsNote = "the three newest knowledge entries";

    public const string FooterRight = "Check VITALS for anything newer";

    /// <summary>"On-call summary · Oct 3, 2026 at 14:32 UTC": the header's strip.</summary>
    public static string Strip(OnCallSummary summary) => $"On-call summary · {ExportText.Moment(summary.Facts.ExportedAt)}";

    /// <summary>
    /// The line under the name, as runs that are emphasised or not: "Part of Harbor HR. Cloud HR and payroll … · Vended ·
    /// owner Dana Whitfield (from Harbor HR) · Archived".
    /// </summary>
    public static IReadOnlyList<(string Text, bool Strong)> About(OnCallSummary summary)
    {
        var parts = new List<(string, bool)>();
        if (!summary.IsSystem && summary.SystemName is { } system)
        {
            parts.Add(("Part of ", false));
            parts.Add((system, true));
            parts.Add((". ", false));
        }

        var first = true;
        void Separate()
        {
            if (!first)
            {
                parts.Add((" · ", false));
            }

            first = false;
        }

        if (!string.IsNullOrWhiteSpace(summary.ShortDescription))
        {
            Separate();
            parts.Add((summary.ShortDescription.Trim(), false));
        }

        if (summary.TypeLabel is { } type)
        {
            Separate();
            parts.Add((type, true));
        }

        if (summary.OwnerName is { } owner)
        {
            Separate();
            parts.Add(("owner ", false));
            parts.Add((owner, true));
            if (summary.OwnerFrom is { } from)
            {
                parts.Add(($" (from {from})", false));
            }
        }

        if (summary.IsArchived)
        {
            Separate();
            parts.Add(("Archived", true));
        }

        return parts;
    }

    /// <summary>"Oct 15 · Payroll export feed": when a watched date falls, and the component it is on.</summary>
    public static string When(OnCallWatch item) =>
        item.ExpiresOn.ToString("MMM d", CultureInfo.InvariantCulture) + (item.RecordName is { } on ? $" · {on}" : string.Empty);

    /// <summary>What the watch box says when nothing is due: "Nothing.", and the next date; or why an archived record has none.</summary>
    public static IReadOnlyList<string> Quiet(OnCallSummary summary) =>
        summary.IsArchived
            ? ["Archived records are left out of expiry reminders."]
            : summary.Next is { } next
                ? ["Nothing.", $"Next: the {next.Name} {(next.Kind == CardKind.Certificate ? "certificate" : "secret")}, {ExportText.Day(next.ExpiresOn)}."]
                : ["Nothing."];

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee  ·  Riverton County IT · Internal use": the printed page's foot.</summary>
    public static string FooterLeft(OnCallSummary summary, ExportTheme theme) =>
        $"Exported {ExportText.Day(summary.Facts.ExportedAt)} by {summary.Facts.ExportedBy}" + (string.IsNullOrWhiteSpace(theme.FooterLine) ? string.Empty : $"  ·  {theme.FooterLine.Trim()}");

    /// <summary>The file's name: "Harbor-HR-on-call-2026-10-03.pdf" (the record's name as an export's, then "on-call").</summary>
    public static string FileName(OnCallSummary summary, string extension) =>
        $"{ExportFileNames.Stem(summary.Name)}-on-call-{summary.Facts.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.{extension}";
}
~~~~

In `src/Vitals.Export/Pdf/PdfFonts.cs`, replace:

~~~~csharp
    public static PdfFonts Instance { get; } = new();

~~~~

with:

~~~~csharp
    public static PdfFonts Instance { get; } = new();

    /// <summary>
    /// Held by everything that lays out or measures text with PDFsharp (a PDF, a Word table's widths, an on-call page's
    /// fit) or decodes a picture with it: PDFsharp's font caches aren't safe across threads, and two exports made at once
    /// came out laid out differently (words run together, a page longer than it fits). Exports are made one at a time.
    /// </summary>
    public static Lock Layout { get; } = new();

~~~~

In `src/Vitals.Export/Pdf/PdfRenderer.cs`, replace:

~~~~csharp
        PdfFonts.Register();
        return new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "pdf"), ContentType, new Writer(document, theme).Write());
    }
~~~~

with:

~~~~csharp
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            return new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "pdf"), ContentType, new Writer(document, theme).Write());
        }
    }
~~~~

and replace:

~~~~csharp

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

~~~~

with:

~~~~csharp

        /// <summary>Text into a run, each character in a face that can draw it (<see cref="PdfRuns.Fill"/>).</summary>
        private void Fill(FormattedText run, string text) => PdfRuns.Fill(run, text, _body);

~~~~

Create `src/Vitals.Export/Pdf/PdfRuns.cs`:

~~~~csharp
using System.Text;
using MigraDoc.DocumentObjectModel;

namespace Vitals.Export.Pdf;

/// <summary>Text into MigraDoc runs, for every PDF the exports make (a record's export and its on-call summary).</summary>
internal static class PdfRuns
{
    /// <summary>
    /// Text into a run, each character in a face that can draw it: the run's own face (<paramref name="font"/> when the
    /// run names none), else Martian Mono (which also has Cyrillic, arrows and check marks), else "?" (PDFsharp would draw
    /// a box the width of nothing, over the next letter). Break points (zero-width spaces) are kept: PDFsharp breaks lines
    /// there and draws nothing.
    /// </summary>
    public static void Fill(FormattedText run, string text, string font)
    {
        var face = PdfFonts.FaceOf(string.IsNullOrEmpty(run.Font.Name) ? font : run.Font.Name, run.Font.Bold);
        var mono = PdfFonts.FaceOf(ExportFonts.MartianMono, run.Font.Bold);
        var plain = new StringBuilder();
        var fallback = new StringBuilder();
        void Flush()
        {
            if (plain.Length > 0)
            {
                run.AddText(plain.ToString());
                plain.Clear();
            }

            if (fallback.Length > 0)
            {
                run.AddFormattedText(fallback.ToString()).Font.Name = ExportFonts.MartianMono;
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
}
~~~~

In `src/Vitals.Export/TableWidths.cs`, replace:

~~~~csharp
        PdfFonts.Register();
        var headSemi = theme.SafeHeadingFont + PdfFonts.SemiBold;
~~~~

with:

~~~~csharp
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            return Widths(table, width, theme);
        }
    }

    private static double[] Widths(TableBlock table, double width, ExportTheme theme)
    {
        var headSemi = theme.SafeHeadingFont + PdfFonts.SemiBold;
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
Passed!  - Failed:     0, Passed:   162, Skipped:     0, Total:   162
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
Passed!  - Failed:     0, Passed:   711, Skipped:     0, Total:   711
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/ExportTheme.cs src/Vitals.Export/OnCall/OnCallPage.cs src/Vitals.Export/OnCall/OnCallPdf.cs src/Vitals.Export/OnCall/OnCallRenderer.cs src/Vitals.Export/OnCall/OnCallText.cs src/Vitals.Export/Pdf/PdfFonts.cs src/Vitals.Export/Pdf/PdfRenderer.cs src/Vitals.Export/Pdf/PdfRuns.cs src/Vitals.Export/TableWidths.cs
git add tests/Vitals.Export.Tests/OnCallPageTests.cs tests/Vitals.Export.Tests/OnCallPdfTests.cs tests/Vitals.Export.Tests/Support/SampleExports.cs
git commit -q -F - <<'EOF'
feat(export): the on-call summary as one printed PDF page, its lists capped to fit

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 7: The on-call summary as HTML and Markdown

Decisions 35 and 37. `OnCallHtml` writes the sample's markup with the export's stylesheet and `on-call.css`;
`OnCallMarkdown` the same page as text. Both render the page the PDF fits. HTML and Markdown exports now check a link's
address where they write it. Golden files pin Harbor HR's and SQLCLUS01's summaries.

**Files:**
- Create: `src/Vitals.Export/Html/on-call.css`, `src/Vitals.Export/OnCall/OnCallHtml.cs`, `src/Vitals.Export/OnCall/OnCallMarkdown.cs`, `tests/Vitals.Export.Tests/Golden/oncall-harbor-hr.html`, `tests/Vitals.Export.Tests/Golden/oncall-harbor-hr.md`, `tests/Vitals.Export.Tests/Golden/oncall-sqlclus01.html`, `tests/Vitals.Export.Tests/Golden/oncall-sqlclus01.md`, `tests/Vitals.Export.Tests/OnCallHtmlTests.cs`, `tests/Vitals.Export.Tests/OnCallMarkdownTests.cs`
- Modify: `src/Vitals.Export/Html/HtmlRenderer.cs`, `src/Vitals.Export/Html/HtmlStyles.cs`, `src/Vitals.Export/Markdown/MarkdownRenderer.cs`, `src/Vitals.Export/Markdown/MarkdownText.cs`, `src/Vitals.Export/OnCall/OnCallRenderer.cs`, `src/Vitals.Export/Vitals.Export.csproj`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Export.Tests/Golden/oncall-harbor-hr.html`:

~~~~html
<!doctype html>
<html lang="en" class="doc" data-paper="letter">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="referrer" content="no-referrer">
<meta name="author" content="Marcus Lee">
<meta name="generator" content="VITALS">
<title>Harbor HR · On-call summary · VITALS</title>
<style>…</style>
</head>
<body>
<svg width="0" height="0" style="position:absolute" aria-hidden="true" focusable="false">
  <symbol id="d-globe" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/></symbol>
  <symbol id="d-db" viewBox="0 0 24 24"><ellipse cx="12" cy="5.5" rx="7" ry="2.5"/><path d="M5 5.5v13c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5v-13"/><path d="M5 12c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5"/></symbol>
  <symbol id="d-clock" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></symbol>
</svg>
<main class="d-desk">
<article class="d-sheet d-oc" aria-labelledby="oc-title">
<section class="d-ochead" aria-label="Harbor HR">
<header class="d-plate__strip d-ochead__strip"><span class="d-org"><span class="d-org__name">VITALS</span></span><span>On-call summary &#183; Oct 3, 2026 at 14:32 UTC</span></header>
<div class="d-ochead__k"><b>On call</b><span>System</span></div>
<div class="d-ochead__t"><h1 id="oc-title">Harbor HR</h1><p>Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits. &#183; <b>Vended</b> &#183; owner <b>Dana Whitfield</b></p></div>
<div class="d-ochead__cls" role="img" aria-label="Class A"><b>A</b><span>Class</span></div>
</section>
<div class="d-ocrow d-ocrow--wide">
<section class="d-box" aria-labelledby="oc-url"><h2 class="d-label" id="oc-url"><svg class="d-ico" aria-hidden="true"><use href="#d-globe"/></svg>Production URL</h2><p class="d-url"><a href="https://harbor.riverton.example/" rel="noreferrer">https://harbor.riverton.example</a></p></section>
<section class="d-box" aria-labelledby="oc-watch"><h2 class="d-label" id="oc-watch"><svg class="d-ico" aria-hidden="true"><use href="#d-clock"/></svg>Expired or expiring within 30 days</h2><ul class="d-watch"><li><span class="d-tag d-tag--warn"><span>Cert</span><span>12 d</span></span><span><span class="d-mono">harbor.riverton.example</span> <small>Oct 15</small></span></li><li><span class="d-tag d-tag--warn"><span>Secret</span><span>28 d</span></span><span><span class="d-mono">svc_harbor_sftp</span> <small>Oct 31 &#183; Payroll export feed</small></span></li></ul></section>
</div>
<section class="d-call" aria-labelledby="oc-call">
<div class="d-call__strip"><h2 id="oc-call">Who to call</h2><span>In this order</span></div>
<ol><li><span class="d-call__n" aria-hidden="true">1</span><span class="d-call__who"><b>Dana Whitfield</b><span>System owner · Internal</span></span><span class="d-call__tel"><b>x4412</b><span><a href="mailto:dana.whitfield@riverton.example" rel="noreferrer">dana.whitfield@riverton.example</a></span></span></li><li><span class="d-call__n" aria-hidden="true">2</span><span class="d-call__who"><b>HRIS Team</b><span>Primary support (team) · Internal</span></span><span class="d-call__tel"><b>x4400</b><span><a href="mailto:hris@riverton.example" rel="noreferrer">hris@riverton.example</a></span></span></li><li><span class="d-call__n" aria-hidden="true">3</span><span class="d-call__who"><b>Priya Raman</b><span>Payroll lead (business) · Internal</span></span><span class="d-call__tel"><b>x4471</b><span><a href="mailto:priya.raman@riverton.example" rel="noreferrer">priya.raman@riverton.example</a></span></span></li><li><span class="d-call__n" aria-hidden="true">4</span><span class="d-call__who"><b>Northwind Support Desk</b><span>Vendor support · <em>External</em></span></span><span class="d-call__tel"><b>1-800-555-0142</b><span><a href="https://support.northwind.example/" rel="noreferrer">support.northwind.example</a></span></span></li></ol>
</section>
<section class="d-sec" aria-labelledby="oc-servers">
<h2 class="d-label" id="oc-servers">Environments</h2>
<table class="d-table d-table--stack"><thead><tr><th scope="col">Host</th><th scope="col" class="d-col-ip">IP</th><th scope="col">Role</th><th scope="col">URL</th></tr></thead><tbody><tr class="d-grp"><th scope="colgroup" colspan="4">Production<span>3 servers</span></th></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">hrapp-p01.corp.riverton.example</span></td><td data-k="IP"><span class="d-mono d-nowrap">10.20.4.11</span></td><td data-k="Role">App / SAML connector</td><td data-k="URL"><a href="https://harbor.riverton.example/" rel="noreferrer">harbor.riverton.example</a></td></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">hrapp-p02.corp.riverton.example</span></td><td data-k="IP"><span class="d-mono d-nowrap">10.20.4.12</span></td><td data-k="Role">App / roster sync</td><td data-k="URL"><span class="d-muted">None</span></td></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">hrsql-p01.corp.riverton.example</span></td><td data-k="IP"><span class="d-mono d-nowrap">10.20.6.30</span></td><td data-k="Role">Database (export staging)</td><td data-k="URL"><span class="d-muted">None</span></td></tr><tr class="d-grp"><th scope="colgroup" colspan="4">Integration<span>1 server</span></th></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">hrapp-i01.corp.riverton.example</span></td><td data-k="IP"><span class="d-mono d-nowrap">10.30.4.11</span></td><td data-k="Role">All roles</td><td data-k="URL"><a href="https://harbor-int.riverton.example/" rel="noreferrer">harbor-int.riverton.example</a></td></tr><tr class="d-grp"><th scope="colgroup" colspan="4">Development<span>1 server</span></th></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">hrapp-d01.corp.riverton.example</span></td><td data-k="IP"><span class="d-mono d-nowrap">10.40.4.11</span></td><td data-k="Role">All roles</td><td data-k="URL"><span class="d-muted">None</span></td></tr></tbody></table>
</section>
<section class="d-sec" aria-labelledby="oc-top">
<h2 class="d-label" id="oc-top">Top problems <span class="d-muted">· the three newest knowledge entries</span></h2>
<ol class="d-top"><li><span class="d-kbtag" aria-hidden="true"><span>KB</span><span>0031</span></span><div><b><span class="d-sr">KB-0031 </span>Payroll export fails with SFTP timeout</b><small>Payroll export feed &#183; Sep 12, 2026</small></div><p><span>Fix</span>Re-apply rule RIV-HR-SFTP, then run <code>Test-NetConnection sftp.northwind.example -Port 22</code> and re-run the export from the job console.</p></li><li><span class="d-kbtag" aria-hidden="true"><span>KB</span><span>0027</span></span><div><b><span class="d-sr">KB-0027 </span>Users stuck in a “Session expired” loop after sign-in</b><small>SAML sign-in connector &#183; Aug 2, 2026</small></div><p><span>Fix</span>Run <code>w32tm /resync</code> on hrapp-p01 and confirm the offset is under 2 seconds.</p></li><li><span class="d-kbtag" aria-hidden="true"><span>KB</span><span>0024</span></span><div><b><span class="d-sr">KB-0024 </span>Timecards missing for new hires</b><small>Nightly roster sync &#183; Jun 20, 2026</small></div><p><span>Fix</span>Ask Payroll to fill the cost center; the next sync picks it up.</p></li></ol>
</section>
<footer class="d-foot"><span>VITALS</span><span>Exported Oct 3, 2026 by Marcus Lee &#183; check VITALS for anything newer</span></footer>
</article>
</main>
</body>
</html>
~~~~

Create `tests/Vitals.Export.Tests/Golden/oncall-harbor-hr.md`:

~~~~markdown
# Harbor HR

**On call · System** · Class A

Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits. · **Vended** · owner **Dana Whitfield**

*Riverton County IT · On-call summary · Oct 3, 2026 at 14:32 UTC*

## Production URL

[https://harbor.riverton.example](https://harbor.riverton.example/)

## Expired or expiring within 30 days

- **Cert 12 d** `harbor.riverton.example` · Oct 15
- **Secret 28 d** `svc_harbor_sftp` · Oct 31 · Payroll export feed

## Who to call

*In this order*

1. **Dana Whitfield** · System owner · Internal · `x4412` · [dana.whitfield@riverton.example](mailto:dana.whitfield@riverton.example)
2. **HRIS Team** · Primary support (team) · Internal · `x4400` · [hris@riverton.example](mailto:hris@riverton.example)
3. **Priya Raman** · Payroll lead (business) · Internal · `x4471` · [priya.raman@riverton.example](mailto:priya.raman@riverton.example)
4. **Northwind Support Desk** · Vendor support · External · `1-800-555-0142` · [support.northwind.example](https://support.northwind.example/)

## Environments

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

## Top problems

*The three newest knowledge entries*

- **KB-0031 Payroll export fails with SFTP timeout** · Payroll export feed · Sep 12, 2026  
  Fix: Re-apply rule RIV-HR-SFTP, then run `Test-NetConnection sftp.northwind.example -Port 22` and re-run the export from the job console.
- **KB-0027 Users stuck in a “Session expired” loop after sign-in** · SAML sign-in connector · Aug 2, 2026  
  Fix: Run `w32tm /resync` on hrapp-p01 and confirm the offset is under 2 seconds.
- **KB-0024 Timecards missing for new hires** · Nightly roster sync · Jun 20, 2026  
  Fix: Ask Payroll to fill the cost center; the next sync picks it up.

---

Exported Oct 3, 2026 by Marcus Lee · Riverton County IT · Internal use · Check VITALS for anything newer.
~~~~

Create `tests/Vitals.Export.Tests/Golden/oncall-sqlclus01.html`:

~~~~html
<!doctype html>
<html lang="en" class="doc" data-paper="letter">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="referrer" content="no-referrer">
<meta name="author" content="Marcus Lee">
<meta name="generator" content="VITALS">
<title>SQLCLUS01 · On-call summary · VITALS</title>
<style>…</style>
</head>
<body>
<svg width="0" height="0" style="position:absolute" aria-hidden="true" focusable="false">
  <symbol id="d-globe" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/></symbol>
  <symbol id="d-db" viewBox="0 0 24 24"><ellipse cx="12" cy="5.5" rx="7" ry="2.5"/><path d="M5 5.5v13c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5v-13"/><path d="M5 12c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5"/></symbol>
  <symbol id="d-clock" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></symbol>
</svg>
<main class="d-desk">
<article class="d-sheet d-oc" aria-labelledby="oc-title">
<section class="d-ochead" aria-label="SQLCLUS01">
<header class="d-plate__strip d-ochead__strip"><span class="d-org"><span class="d-org__name">VITALS</span></span><span>On-call summary &#183; Oct 3, 2026 at 14:32 UTC</span></header>
<div class="d-ochead__k"><b>On call</b><span>Database server</span></div>
<div class="d-ochead__t"><h1 id="oc-title">SQLCLUS01</h1><p>Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants. &#183; <b>Infrastructure</b> &#183; owner <b>Nadia Kerr</b></p></div>
<div class="d-ochead__cls" role="img" aria-label="Class A"><b>A</b><span>Class</span></div>
</section>
<div class="d-ocrow d-ocrow--3">
<section class="d-box" aria-labelledby="oc-connect"><h2 class="d-label" id="oc-connect"><svg class="d-ico" aria-hidden="true"><use href="#d-db"/></svg>Connect to</h2><p class="d-url">sqlclus01.corp.riverton.example</p><p class="d-help">Generic host name. Instance MSSQLSERVER on port 1433.</p></section>
<section class="d-box" aria-labelledby="oc-needs"><h2 class="d-label" id="oc-needs">Systems that need it</h2><ul class="d-needs"><li><span class="d-cls" aria-label="Class A">A</span><b>Harbor HR</b><small>through the Payroll database</small></li></ul></section>
<section class="d-box" aria-labelledby="oc-watch"><h2 class="d-label" id="oc-watch"><svg class="d-ico" aria-hidden="true"><use href="#d-clock"/></svg>Expired or expiring within 30 days</h2><p>Nothing.</p><p class="d-help">Next: the sqlclus01.corp.riverton.example certificate, Nov 20, 2026.</p></section>
</div>
<section class="d-call" aria-labelledby="oc-call">
<div class="d-call__strip"><h2 id="oc-call">Who to call</h2><span>In this order</span></div>
<ol><li><span class="d-call__n" aria-hidden="true">1</span><span class="d-call__who"><b>DBA Team</b><span>Primary support (team) · Internal</span></span><span class="d-call__tel"><b>x4700</b><span><a href="mailto:dba@riverton.example" rel="noreferrer">dba@riverton.example</a></span></span></li><li><span class="d-call__n" aria-hidden="true">2</span><span class="d-call__who"><b>Nadia Kerr</b><span>Database administrator · Internal</span></span><span class="d-call__tel"><b>x4721</b><span><a href="mailto:nadia.kerr@riverton.example" rel="noreferrer">nadia.kerr@riverton.example</a></span></span></li><li><span class="d-call__n" aria-hidden="true">3</span><span class="d-call__who"><b>Server Team</b><span>Virtual hosts and storage · Internal</span></span><span class="d-call__tel"><b>x4650</b><span><a href="mailto:servers@riverton.example" rel="noreferrer">servers@riverton.example</a></span></span></li></ol>
</section>
<section class="d-sec" aria-labelledby="oc-servers">
<h2 class="d-label" id="oc-servers">Servers</h2>
<table class="d-table d-table--stack"><thead><tr><th scope="col">Host</th><th scope="col">DNS aliases</th><th scope="col">Platform</th></tr></thead><tbody><tr class="d-grp"><th scope="colgroup" colspan="3">Production<span>2 servers</span></th></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">sqlclus01-n1.corp.riverton.example</span></td><td data-k="DNS aliases"><span class="d-mono d-nowrap">hrsql-p02.corp.riverton.example</span></td><td data-k="Platform">Virtual</td></tr><tr><td data-k="Host"><span class="d-mono d-nowrap">sqlclus01-n2.corp.riverton.example</span></td><td data-k="DNS aliases"></td><td data-k="Platform">Virtual</td></tr></tbody></table>
</section>
<section class="d-sec" aria-labelledby="oc-top">
<h2 class="d-label" id="oc-top">Top problems <span class="d-muted">· the three newest knowledge entries</span></h2>
<ol class="d-top"><li><span class="d-kbtag" aria-hidden="true"><span>KB</span><span>0045</span></span><div><b><span class="d-sr">KB-0045 </span>Applications lose their connection after a failover</b><small>SQLCLUS01 &#183; Sep 21, 2026</small></div><p><span>Fix</span>Change the connection string to <code>sqlclus01.corp.riverton.example</code> or one of its DNS aliases, then restart the application.</p></li><li><span class="d-kbtag" aria-hidden="true"><span>KB</span><span>0041</span></span><div><b><span class="d-sr">KB-0041 </span>Year-end pay run fills the log drive</b><small>Payroll database &#183; Sep 17, 2026</small></div><p><span>Fix</span>Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.</p></li><li><span class="d-kbtag" aria-hidden="true"><span>KB</span><span>0039</span></span><div><b><span class="d-sr">KB-0039 </span>Backups fail on the node that just became active</b><small>SQLCLUS01 &#183; Sep 15, 2026</small></div><p><span>Fix</span>Give both nodes’ computer accounts write access to <code>\\bkp01\sql</code>, then run the backup job again.</p></li></ol>
</section>
<footer class="d-foot"><span>VITALS</span><span>Exported Oct 3, 2026 by Marcus Lee &#183; check VITALS for anything newer</span></footer>
</article>
</main>
</body>
</html>
~~~~

Create `tests/Vitals.Export.Tests/Golden/oncall-sqlclus01.md`:

~~~~markdown
# SQLCLUS01

**On call · Database server** · Class A

Two-node SQL Server cluster that holds the county’s application databases: payroll, permits and grants. · **Infrastructure** · owner **Nadia Kerr**

*VITALS · On-call summary · Oct 3, 2026 at 14:32 UTC*

## Connect to

`sqlclus01.corp.riverton.example`  
Generic host name. Instance MSSQLSERVER on port 1433.

## Systems that need it

- **Harbor HR** · Class A · through the Payroll database

## Expired or expiring within 30 days

Nothing.  
Next: the sqlclus01.corp.riverton.example certificate, Nov 20, 2026.

## Who to call

*In this order*

1. **DBA Team** · Primary support (team) · Internal · `x4700` · [dba@riverton.example](mailto:dba@riverton.example)
2. **Nadia Kerr** · Database administrator · Internal · `x4721` · [nadia.kerr@riverton.example](mailto:nadia.kerr@riverton.example)
3. **Server Team** · Virtual hosts and storage · Internal · `x4650` · [servers@riverton.example](mailto:servers@riverton.example)

## Servers

| Host | DNS aliases | Platform |
| --- | --- | --- |
| **Production** · 2 servers |   |   |
| `sqlclus01-n1.corp.riverton.example` | `hrsql-p02.corp.riverton.example` | Virtual |
| `sqlclus01-n2.corp.riverton.example` |   | Virtual |

## Top problems

*The three newest knowledge entries*

- **KB-0045 Applications lose their connection after a failover** · SQLCLUS01 · Sep 21, 2026  
  Fix: Change the connection string to `sqlclus01.corp.riverton.example` or one of its DNS aliases, then restart the application.
- **KB-0041 Year-end pay run fills the log drive** · Payroll database · Sep 17, 2026  
  Fix: Take a log backup at once, then grow the log drive by 20 GB before the next year-end run.
- **KB-0039 Backups fail on the node that just became active** · SQLCLUS01 · Sep 15, 2026  
  Fix: Give both nodes’ computer accounts write access to `\\bkp01\sql`, then run the backup job again.

---

Exported Oct 3, 2026 by Marcus Lee · Check VITALS for anything newer.
~~~~

Create `tests/Vitals.Export.Tests/OnCallHtmlTests.cs`:

~~~~csharp
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Html;
using Vitals.Export.OnCall;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The on-call summary as one stand-alone HTML file (sub-project 3 spec 3c, 5, 6), with golden files.</summary>
public sealed class OnCallHtmlTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly Regex Styles = new("<style>.*</style>", RegexOptions.Singleline);

    private static string Html(OnCallSummary summary, ExportTheme? theme = null) => Encoding.UTF8.GetString(new OnCallRenderer().Render(summary, theme ?? ExportTheme.Default).Content);

    [Fact]
    public async Task Golden_harbor_hr()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Html);

        Golden.Matches("oncall-harbor-hr.html", Styles.Replace(Html(summary), "<style>…</style>"));
    }

    [Fact]
    public async Task Golden_sqlclus01()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.SqlClus01, ExportFormat.Html);

        Golden.Matches("oncall-sqlclus01.html", Styles.Replace(Html(summary), "<style>…</style>"));
    }

    [Fact]
    public async Task One_file_with_the_exports_policy_its_stylesheet_and_one_printed_page()
    {
        var file = new OnCallRenderer().Render(await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Html), ExportTheme.Default);
        var html = Encoding.UTF8.GetString(file.Content);
        var document = new HtmlParser().ParseDocument(html);

        Assert.Equal(("Harbor-HR-on-call-2026-10-03.html", "text/html; charset=utf-8"), (file.FileName, file.ContentType));
        Assert.Equal(HtmlRenderer.ContentSecurityPolicy, document.QuerySelector("meta[http-equiv='Content-Security-Policy']")!.GetAttribute("content"));
        Assert.Empty(document.QuerySelectorAll("script, link, iframe, object, embed, base, form"));
        Assert.All(document.QuerySelectorAll("a[href]"), a => Assert.Matches("^(https?://|mailto:)", a.GetAttribute("href")!));
        Assert.Contains(".d-sheet {", html, StringComparison.Ordinal);
        Assert.Contains(".d-ochead {", html, StringComparison.Ordinal);
        Assert.Contains("@page {\n  size: letter;\n  margin: 10mm 13mm 13mm;", html, StringComparison.Ordinal);
        Assert.Contains("@bottom-left { content: \"Exported Oct 3, 2026 by Marcus Lee\";", html, StringComparison.Ordinal);
        Assert.Equal("Harbor HR · On-call summary · VITALS", document.Title);
        Assert.Equal(1, document.QuerySelectorAll("h1").Length);
        Assert.DoesNotContain(SampleData.SftpSecretValue, html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_theme_sets_the_accent_fonts_logo_paper_and_footer()
    {
        var logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAALklEQVR42mMQd8gjCf2nMWAYddCogwbSQaTqJQYNLweNpqHRNDSahkYdNBwdBAAjEcbM4FA2JQAAAABJRU5ErkJggg==");
        var theme = new ExportTheme { OrganizationName = "Riverton County IT", Logo = new ExportLogo(logo, "image/png"), Accent = "#17406E", HeadingFont = "Public Sans", FooterLine = "Riverton County IT · Internal use", Paper = PaperSize.A4 };

        var html = Html(OnCallPdfTests.Worst(ExportFormat.Html), theme);
        var document = new HtmlParser().ParseDocument(html);

        Assert.Contains(".doc { --d-accent: #17406E; --d-on-accent: #FFFFFF; --d-f-head: \"Public Sans\"", html, StringComparison.Ordinal);
        Assert.Equal("a4", document.DocumentElement.GetAttribute("data-paper"));
        Assert.Contains("size: A4;", html, StringComparison.Ordinal);
        Assert.Equal($"data:image/png;base64,{Convert.ToBase64String(logo)}", document.QuerySelector(".d-org img")!.GetAttribute("src"));
        Assert.Equal("Riverton County IT", document.QuerySelector(".d-org__name")!.TextContent);
        Assert.Contains("@bottom-left { content: \"Exported Oct 3, 2026 by Marcus Lee  \\B7   Riverton County IT \\B7  Internal use\";", html.Replace("·", "\\B7 ", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal("Riverton County IT · Internal use", document.QuerySelector(".d-foot span")!.TextContent);
    }

    [Fact]
    public void A_long_record_is_cut_to_the_pdfs_page_and_says_how_many_more_are_in_vitals()
    {
        var document = new HtmlParser().ParseDocument(Html(OnCallPdfTests.Worst(ExportFormat.Html)));

        Assert.InRange(document.QuerySelectorAll(".d-call li").Length, 2, 5);
        Assert.InRange(document.QuerySelectorAll(".d-top li").Length, 1, 3);
        Assert.Equal(4, document.QuerySelectorAll("p").Count(p => Regex.IsMatch(p.TextContent, @"^and \d+ more in VITALS$")));
    }

    [Fact]
    public void Text_from_the_record_and_the_theme_is_encoded_and_never_runs()
    {
        const string Hostile = "</style><script>alert(1)</script>\"'&";
        var summary = OnCallPdfTests.Worst(ExportFormat.Html) with
        {
            Name = Hostile,
            Contacts = [new OnCallContact(Hostile, Hostile, Hostile, new LinkRun("javascript:alert(1)", Hostile), true)],
            Problems = [new OnCallProblem("KB-0001", Hostile, Hostile, new DateTime(2026, 9, 12, 15, 0, 0, DateTimeKind.Utc), [new TextRun(Hostile, TextStyle.Code), new LinkRun("javascript:alert(1)", "x")])],
        };

        var html = Html(summary, ExportTheme.Default with { OrganizationName = Hostile, FooterLine = Hostile });
        var document = new HtmlParser().ParseDocument(html);

        Assert.Empty(document.QuerySelectorAll("script"));
        Assert.Equal(Hostile, document.QuerySelector("h1")!.TextContent);
        Assert.Empty(document.QuerySelectorAll("a[href^='javascript']"));
        Assert.Single(document.QuerySelectorAll("style"));
        Assert.DoesNotContain("</style><script>", document.QuerySelector("style")!.TextContent, StringComparison.Ordinal);
    }
}
~~~~

Create `tests/Vitals.Export.Tests/OnCallMarkdownTests.cs`:

~~~~csharp
using System.Text;
using System.Text.RegularExpressions;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.OnCall;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The on-call summary as Markdown (sub-project 3 spec 3c, 5, 6), with golden files.</summary>
public sealed class OnCallMarkdownTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static string Markdown(OnCallSummary summary, ExportTheme? theme = null) => Encoding.UTF8.GetString(new OnCallRenderer().Render(summary, theme ?? ExportTheme.Default).Content);

    [Fact]
    public async Task Golden_harbor_hr()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Markdown);

        Golden.Matches("oncall-harbor-hr.md", Markdown(summary, ExportTheme.Default with { OrganizationName = "Riverton County IT", FooterLine = "Riverton County IT · Internal use" }));
    }

    [Fact]
    public async Task Golden_sqlclus01()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.SqlClus01, ExportFormat.Markdown);

        Golden.Matches("oncall-sqlclus01.md", Markdown(summary));
    }

    [Fact]
    public async Task One_md_file_named_for_the_record_with_no_secret_value()
    {
        var file = new OnCallRenderer().Render(await samples.BuildOnCallAsync(SampleData.PayrollExportFeed, ExportFormat.Markdown), ExportTheme.Default);

        Assert.Equal(("Payroll-export-feed-on-call-2026-10-03.md", "text/markdown; charset=utf-8"), (file.FileName, file.ContentType));
        var text = Encoding.UTF8.GetString(file.Content);
        Assert.Contains("*In this order · from Harbor HR*", text, StringComparison.Ordinal);
        Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_record_is_cut_as_the_pdf_is_and_says_how_many_more_are_in_vitals()
    {
        var text = Markdown(OnCallPdfTests.Worst(ExportFormat.Markdown));

        Assert.Equal(4, Regex.Matches(text, @"^and \d+ more in VITALS$", RegexOptions.Multiline).Count);
    }

    [Fact]
    public void Text_is_escaped_and_only_safe_links_are_links()
    {
        var summary = OnCallPdfTests.Worst(ExportFormat.Markdown) with
        {
            Name = "# [click](javascript:alert(1)) <b>",
            Contacts = [new OnCallContact("*Dana*", null, "`x4412`", new LinkRun("javascript:alert(1)", "dana"), true)],
        };

        var text = Markdown(summary);

        Assert.StartsWith("# \\# \\[click\\](javascript:alert(1)) \\<b\\>\n", text, StringComparison.Ordinal);
        Assert.Contains("1. **\\*Dana\\*** · Internal · `` `x4412` `` · dana", text, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"(?<!\\)\]\(javascript", text);
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail** (they compile: the renderer refuses HTML and Markdown until Step 3)

Run:

~~~~bash
dotnet test tests/Vitals.Export.Tests 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
Failed!  - Failed:    11, Passed:   162, Skipped:     0, Total:   173
~~~~

- [ ] **Step 3: The stylesheet, the HTML and the Markdown**

In `src/Vitals.Export/Html/HtmlRenderer.cs`, replace:

~~~~csharp

    private sealed class Writer(ExportDocument document, ExportTheme theme)
    {
~~~~

with:

~~~~csharp

    internal sealed class Writer(ExportDocument document, ExportTheme theme)
    {
~~~~

and replace:

~~~~csharp

        private string Table(TableBlock table)
        {
~~~~

with:

~~~~csharp

        internal static string Table(TableBlock table)
        {
~~~~

and replace:

~~~~csharp

        /// <summary>Runs as HTML: each piece of text encoded, styles as the sample's elements, links to checked addresses only.</summary>
        /// <remarks>
~~~~

with:

~~~~csharp

        /// <summary>
        /// Runs as HTML: each piece of text encoded, styles as the sample's elements, links to checked addresses only (a
        /// link to anything else is its text).
        /// </summary>
        /// <remarks>
~~~~

and replace:

~~~~csharp
        /// </remarks>
        private static string Inlines(IReadOnlyList<ExportInline> inlines, bool inTable = false)
        {
~~~~

with:

~~~~csharp
        /// </remarks>
        internal static string Inlines(IReadOnlyList<ExportInline> inlines, bool inTable = false)
        {
~~~~

and replace:

~~~~csharp
                    TextRun run => Styled(E(run.Text), run.Style),
                    LinkRun link => Styled($"<a{((link.Style & TextStyle.Mono) != 0 ? " class=\"d-mono\"" : string.Empty)} href=\"{E(link.Href)}\" rel=\"noreferrer\">{E(link.Text)}</a>", link.Style & ~TextStyle.Mono),
                    LineBreak => "<br>",
~~~~

with:

~~~~csharp
                    TextRun run => Styled(E(run.Text), run.Style),
                    LinkRun link when ExportValues.SafeHref(link.Href) is not null => Styled($"<a{((link.Style & TextStyle.Mono) != 0 ? " class=\"d-mono\"" : string.Empty)} href=\"{E(link.Href)}\" rel=\"noreferrer\">{E(link.Text)}</a>", link.Style & ~TextStyle.Mono),
                    LinkRun unsafeLink => Styled(E(unsafeLink.Text), unsafeLink.Style),
                    LineBreak => "<br>",
~~~~

In `src/Vitals.Export/Html/HtmlStyles.cs`, replace:

~~~~csharp

    private static readonly Lazy<string> StaticSheet = new(() => Resource(SheetResource));

~~~~

with:

~~~~csharp

    private const string OnCallResource = "Vitals.Export.Html.on-call.css";

    private static readonly Lazy<string> StaticSheet = new(() => Resource(SheetResource));

    private static readonly Lazy<string> OnCallSheet = new(() => Resource(OnCallResource));

~~~~

and replace:

~~~~csharp
    {
        var head = theme.SafeHeadingFont;
        var body = theme.SafeBodyFont;
        var families = new HashSet<string> { head, body, ExportFonts.MartianMono };
        var css = new StringBuilder();
~~~~

with:

~~~~csharp
    {
        var css = Fonts(theme);
        css.Append(StaticSheet.Value.TrimEnd()).Append("\n\n/* The theme */\n").Append(ThemeRule(theme));
        css.Append(Pages(document, theme));
        return css.ToString();
    }

    /// <summary>
    /// The on-call summary's stylesheet (sub-project 3c): the fonts, the export's stylesheet and the on-call one
    /// (<c>on-call.css</c>), the theme's values, and one page whose margins hold who exported it and "Check VITALS for
    /// anything newer".
    /// </summary>
    public static string OnCall(string footer, ExportTheme theme)
    {
        var head = $"\"{theme.SafeHeadingFont}\", \"Arial Narrow\", sans-serif";
        var css = Fonts(theme);
        css.Append(StaticSheet.Value.TrimEnd()).Append("\n\n").Append(OnCallSheet.Value.TrimEnd()).Append("\n\n/* The theme */\n").Append(ThemeRule(theme));
        css.Append("\n/* The page, written for this summary */\n")
            .Append($"@page {{\n  size: {(theme.Paper == PaperSize.A4 ? "A4" : "letter")};\n  margin: 10mm 13mm 13mm;\n")
            .Append($"  @bottom-left {{ content: {Quote(footer)}; font: 400 7.5pt \"{theme.SafeBodyFont}\", Arial, sans-serif; color: #5A6675; vertical-align: top; padding-top: 2mm; }}\n")
            .Append($"  @bottom-right {{ content: \"Check VITALS for anything newer\"; font: 600 7.5pt {head}; letter-spacing: 0.1em; text-transform: uppercase; color: #111B27; vertical-align: top; padding-top: 2mm; }}\n")
            .Append("}\n");
        return css.ToString();
    }

    /// <summary>The <c>@font-face</c> rules of the theme's fonts and Martian Mono, each a <c>data:</c> URI.</summary>
    private static StringBuilder Fonts(ExportTheme theme)
    {
        var families = new HashSet<string> { theme.SafeHeadingFont, theme.SafeBodyFont, ExportFonts.MartianMono };
        var css = new StringBuilder();
~~~~

and replace:

~~~~csharp

        css.Append(StaticSheet.Value.TrimEnd()).Append("\n\n/* The theme */\n")
            .Append(CultureInfo.InvariantCulture, $".doc {{ --d-accent: {theme.SafeAccent}; --d-on-accent: #FFFFFF; --d-f-head: {ExportFonts.Stack(head)}; --d-f-body: {ExportFonts.Stack(body)}; }}\n");
        css.Append(Pages(document, theme));
        return css.ToString();
    }

~~~~

with:

~~~~csharp

        return css;
    }

    /// <summary>The theme's values: the accent (white text on it) and the heading and body fonts.</summary>
    private static string ThemeRule(ExportTheme theme) =>
        string.Create(CultureInfo.InvariantCulture, $".doc {{ --d-accent: {theme.SafeAccent}; --d-on-accent: #FFFFFF; --d-f-head: {ExportFonts.Stack(theme.SafeHeadingFont)}; --d-f-body: {ExportFonts.Stack(theme.SafeBodyFont)}; }}\n");

~~~~

Create `src/Vitals.Export/Html/on-call.css`:

~~~~css
/* =====================================================================
   THE ON-CALL SUMMARY (sub-project 3c, from the approved sample
   docs/design-samples/sub-project-3/on-call-summary.html)
   Written after export.css into every on-call summary's HTML, before the
   theme's values and the generated @page rule (the footer in the page
   margin). One page: the lists are capped to fit before this is written.
   ===================================================================== */
/* ---------------------------------------------------------------------
   ON-CALL SUMMARY: one page
   --------------------------------------------------------------------- */
.d-ochead__strip { grid-column: 1 / -1; color: var(--d-steel); }
.d-ochead__strip .d-org__name { font-size: inherit; }
.d-ochead { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; border: var(--d-line-2) solid var(--d-edge); border-radius: var(--d-r-2); overflow: hidden; }
.d-ochead__k {
  display: flex; flex-direction: column; justify-content: center; gap: var(--d-s-1); padding: var(--d-s-3) var(--d-s-4);
  background: var(--d-accent); color: var(--d-on-accent); border-right: var(--d-line-2) solid var(--d-edge);
}
.d-ochead__k b { font: 700 var(--d-fs-2xl)/0.9 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; }
.d-ochead__k span { font: 600 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; opacity: 0.78; }
.d-ochead__t { padding: var(--d-s-3) var(--d-s-4); display: flex; flex-direction: column; gap: var(--d-s-1); min-width: 0; }
.d-ochead__t h1 { font: 700 var(--d-fs-3xl)/0.95 var(--d-f-head); letter-spacing: 0.005em; }
.d-ochead__t p { font-size: var(--d-fs-sm); color: var(--d-steel); }
.d-ochead__t p b { color: var(--d-ink); font-weight: 600; white-space: nowrap; }
.d-ochead__cls { display: flex; flex-direction: column; align-items: center; justify-content: center; padding: var(--d-s-2) var(--d-s-4); border-left: var(--d-line) solid var(--d-hair); }
.d-ochead__cls b { display: grid; place-items: center; width: var(--d-s-9); height: var(--d-s-9); background: var(--d-accent); color: var(--d-on-accent); border-radius: var(--d-r-1); font: 700 var(--d-fs-2xl)/1 var(--d-f-head); }
.d-ochead__cls span { margin-top: var(--d-s-1); font: 600 var(--d-fs-3xs)/1.2 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; color: var(--d-steel); }

.d-ocgrid { display: grid; grid-template-columns: minmax(0, 1.75fr) minmax(0, 1fr); gap: var(--d-s-3); align-items: start; }
.d-ocside { display: flex; flex-direction: column; gap: var(--d-s-3); min-width: 0; }
.d-ocside .d-url { font-size: var(--d-fs-md); }
.d-ocrow { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--d-s-4); }
.d-ocrow--wide { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
.d-ocrow--3 { grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr) minmax(0, 1fr); }
.d-ocrow--3 .d-url { font-size: var(--d-fs-mono); }
.d-box { border: var(--d-line) solid var(--d-hair-strong); border-radius: var(--d-r-2); padding: var(--d-s-3) var(--d-s-4); display: flex; flex-direction: column; gap: var(--d-s-2); min-width: 0; break-inside: avoid; }
.d-sec > h2.d-label, .d-box > .d-label { color: var(--d-ink); font-weight: 700; display: flex; align-items: center; gap: var(--d-s-2); }
.d-url { font: 500 var(--d-fs-md)/1.3 var(--d-f-mono); overflow-wrap: anywhere; }
.d-box p { font-size: var(--d-fs-sm); }
.d-box .d-help { color: var(--d-steel); font-size: var(--d-fs-xs); }
.d-box .d-help .d-mono { font-size: var(--d-fs-mono-sm); overflow-wrap: anywhere; }
.d-watch li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--d-s-1) var(--d-s-2); align-items: center; padding: var(--d-s-1) 0; font-size: var(--d-fs-sm); }
.d-watch li .d-mono { overflow-wrap: anywhere; }
.d-watch small { color: var(--d-steel); font-size: var(--d-fs-xs); white-space: nowrap; }

/* Who to call: the call order, large enough to read from arm's length */
.d-call { border: var(--d-line-2) solid var(--d-edge); border-radius: var(--d-r-2); overflow: hidden; break-inside: avoid; }
.d-call__strip { display: flex; justify-content: space-between; gap: var(--d-s-3); flex-wrap: wrap; padding: var(--d-s-1) var(--d-s-4); background: var(--d-panel); border-bottom: var(--d-line) solid var(--d-hair); font: 700 var(--d-fs-xs)/1.6 var(--d-f-head); letter-spacing: var(--d-track-wide); text-transform: uppercase; }
.d-call__strip h2 { font: inherit; letter-spacing: inherit; }
.d-call__strip span + span { color: var(--d-steel); font-weight: 600; }
.d-call li { display: grid; grid-template-columns: var(--d-s-9) minmax(0, 1fr) auto; gap: var(--d-s-1) var(--d-s-4); align-items: center; padding: var(--d-s-2) var(--d-s-4) var(--d-s-2) 0; border-bottom: var(--d-line) solid var(--d-hair); }
.d-call li:last-child { border-bottom: 0; }
.d-call__n { align-self: stretch; display: grid; place-items: center; border-right: var(--d-line) solid var(--d-hair); font: 700 var(--d-fs-2xl)/1 var(--d-f-head); color: var(--d-ink); }
.d-call li:first-child .d-call__n { background: var(--d-accent); color: var(--d-on-accent); border-right-color: var(--d-accent); }
.d-call__who { min-width: 0; }
.d-call__who b { display: block; font-size: var(--d-fs-lg); font-weight: 600; line-height: 1.2; }
.d-call__who span { font-size: var(--d-fs-sm); color: var(--d-steel); }
.d-call__who em { font-style: normal; color: var(--d-ink); }
.d-call__tel { text-align: right; }
.d-call__tel a { color: inherit; text-decoration: none; }
.d-call__tel b { display: block; font: 500 var(--d-fs-xl)/1.1 var(--d-f-mono); letter-spacing: -0.01em; white-space: nowrap; }
.d-call__tel span { font: 400 var(--d-fs-mono-sm)/1.4 var(--d-f-mono); color: var(--d-steel); overflow-wrap: anywhere; }

.d-needs li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 0 var(--d-s-2); align-items: center; padding: var(--d-s-1) 0; }
.d-needs b { font-weight: 600; font-size: var(--d-fs-md); }
.d-needs small { grid-column: 2; font-size: var(--d-fs-xs); color: var(--d-steel); }
.d-cls { display: inline-grid; place-items: center; width: var(--d-s-5); height: var(--d-s-5); background: var(--d-accent); color: var(--d-on-accent); border-radius: var(--d-r-1); font: 700 var(--d-fs-md)/1 var(--d-f-head); }

.d-top li { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--d-s-1) var(--d-s-3); align-items: baseline; padding: var(--d-s-2) 0; border-bottom: var(--d-line) solid var(--d-hair); }
.d-top li:last-child { border-bottom: 0; padding-bottom: 0; }
.d-top b { font-weight: 600; line-height: 1.3; }
.d-top small { color: var(--d-steel); font-size: var(--d-fs-xs); margin-left: var(--d-s-2); }
.d-top p { grid-column: 2; font-size: var(--d-fs-sm); }
.d-top p > span:first-child { font: 700 var(--d-fs-2xs)/1 var(--d-f-head); letter-spacing: var(--d-track); text-transform: uppercase; color: var(--d-steel); margin-right: var(--d-s-1); }
.d-kbtag { display: inline-flex; align-items: stretch; border: var(--d-line) solid var(--d-edge); border-radius: var(--d-r-1); overflow: hidden; white-space: nowrap; }
.d-kbtag > span:first-child { background: var(--d-accent); color: var(--d-on-accent); font: 700 var(--d-fs-3xs)/1 var(--d-f-head); letter-spacing: var(--d-track-wide); padding: 0 var(--d-s-1); display: flex; align-items: center; }
.d-kbtag > span + span { font: 500 var(--d-fs-mono-sm)/1 var(--d-f-mono); padding: var(--d-s-1); }

/* The one-pager is set a little tighter than a full export */
.d-oc .d-table td { padding-top: var(--d-s-1); padding-bottom: var(--d-s-1); }
.d-oc .d-table tr.d-grp th { padding-top: var(--d-s-2); }
.d-oc .d-call li { padding-top: var(--d-s-1); padding-bottom: var(--d-s-1); }
.d-oc .d-call__tel a { color: inherit; text-decoration: none; }
.d-call__tel b { font-size: var(--d-fs-lg); }
.d-oc .d-call__who b { font-size: var(--d-fs-base); }
.d-oc .d-sec { gap: var(--d-s-2); }
.d-oc .d-col-env { width: auto; }

/* Narrow by the page's own width, as the export's other narrow rules */
@media screen {
@container doc (max-width: 700px) {
  .d-ochead { grid-template-columns: minmax(0, 1fr) auto; }
  .d-ochead__k { grid-column: 1 / -1; flex-direction: row; align-items: baseline; gap: var(--d-s-3); border-right: 0; border-bottom: var(--d-line-2) solid var(--d-edge); padding: var(--d-s-2) var(--d-s-3); }
  .d-ochead__k b { font-size: var(--d-fs-xl); }
  .d-ochead__t h1 { font-size: var(--d-fs-2xl); }
  .d-ocrow, .d-ocrow--3, .d-ocrow--wide, .d-ocgrid { grid-template-columns: minmax(0, 1fr); }
  .d-call li { grid-template-columns: var(--d-s-8) minmax(0, 1fr); padding-right: var(--d-s-3); }
  .d-call__n { grid-row: 1 / span 2; font-size: var(--d-fs-xl); }
  .d-call__tel { grid-column: 2; text-align: left; }
  .d-call__tel a { color: inherit; text-decoration: none; }
  .d-call__tel b { font-size: var(--d-fs-lg); }
  .d-top small { display: block; margin-left: 0; }
}
}

@media print {
  .d-call, .d-box { break-inside: avoid; }
}

/* ---------------------------------------------------------------------
   ONE PAGE. The footer goes in the page margin; nothing repeats because
   there is only one page. The sheet on screen is drawn at page height so
   you can see it fits.
   --------------------------------------------------------------------- */
html[data-paper="a4"].doc { --d-paper-w: var(--d-paper-a4); --d-page-h: var(--d-page-a4); }
.doc { --d-oc-margin: 48px; }
.d-oc { min-height: var(--d-page-h); padding: var(--d-s-6) var(--d-oc-margin) var(--d-s-6); gap: var(--d-s-3); }
@media print { .d-oc { gap: var(--d-s-2); } .d-oc .d-table tr.d-grp th { padding-top: var(--d-s-1); } }
.d-oc .d-foot { margin-top: auto; }
@media print {
  .d-oc { min-height: 0; padding: 0; }
  .d-oc .d-foot { display: none; }
  /* Paper is read close up: one step smaller so the page holds up to five contacts, eight servers and three problems */
  .d-oc { --d-fs-3xl: 40px; --d-fs-md: 13px; --d-fs-sm: 12px; --d-fs-xs: 11px; --d-fs-mono: 11px; --d-fs-mono-sm: 10px; --d-fs-lg: 17px; }
}

@media (forced-colors: active) {
  .d-ochead__k, .d-ochead__cls b, .d-call li:first-child .d-call__n, .d-kbtag > span:first-child, .d-cls { forced-color-adjust: none; background: CanvasText; color: Canvas; border: var(--d-line) solid CanvasText; }
}
~~~~

In `src/Vitals.Export/Markdown/MarkdownRenderer.cs`, replace:

~~~~csharp
    /// <summary>Writes one document. Blank lines separate blocks; headings follow the document's depth.</summary>
    private sealed class Writer(ExportDocument document, Dictionary<Guid, (ExportAttachment Attachment, string Path)> files)
    {
~~~~

with:

~~~~csharp
    /// <summary>Writes one document. Blank lines separate blocks; headings follow the document's depth.</summary>
    internal sealed class Writer(ExportDocument document, Dictionary<Guid, (ExportAttachment Attachment, string Path)> files)
    {
~~~~

and replace:

~~~~csharp

        private static string Table(TableBlock table)
        {
~~~~

with:

~~~~csharp

        internal static string Table(TableBlock table)
        {
~~~~

In `src/Vitals.Export/Markdown/MarkdownText.cs`, replace:

~~~~csharp
    /// Inline runs as Markdown. In a table cell a line break is <c>&lt;br&gt;</c> and a pipe inside a code span is
    /// escaped; elsewhere a line break is a backslash at the end of the line.
    /// </summary>
~~~~

with:

~~~~csharp
    /// Inline runs as Markdown. In a table cell a line break is <c>&lt;br&gt;</c> and a pipe inside a code span is
    /// escaped; elsewhere a line break is a backslash at the end of the line. A link is one only to an address the export
    /// allows (http, https or mailto); to anything else it is its text.
    /// </summary>
~~~~

and replace:

~~~~csharp
                    break;
                case LinkRun link:
                    var text = (link.Style & (TextStyle.Mono | TextStyle.Code)) != 0 ? Code(link.Text) : Escape(link.Text);
                    builder.Append('[').Append(inTable ? text.Replace("|", "\\|", StringComparison.Ordinal) : text).Append("](").Append(Target(link.Href)).Append(')');
                    lineStart = false;
~~~~

with:

~~~~csharp
                    break;
                case LinkRun link when ExportValues.SafeHref(link.Href) is not null:
                    var text = (link.Style & (TextStyle.Mono | TextStyle.Code)) != 0 ? Code(link.Text) : Escape(link.Text);
                    builder.Append('[').Append(inTable ? text.Replace("|", "\\|", StringComparison.Ordinal) : text).Append("](").Append(Target(link.Href)).Append(')');
                    lineStart = false;
                    break;
                case LinkRun unsafeLink when unsafeLink.Text.Length > 0:
                    builder.Append(Styled(unsafeLink.Text, unsafeLink.Style, lineStart, inTable));
                    lineStart = false;
~~~~

Create `src/Vitals.Export/OnCall/OnCallHtml.cs`:

~~~~csharp
using System.Globalization;
using System.Text;
using Vitals.Core.Export;
using Vitals.Export.Html;
using static Vitals.Export.Html.HtmlRenderer;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as one stand-alone HTML file (sub-project 3 spec 3c), in the look of the approved sample
/// <c>docs/design-samples/sub-project-3/on-call-summary.html</c>: the same stylesheet, fonts and policy as an HTML export
/// (no script, nothing from outside the file), drawn at a page's height on screen and printed as one page with the
/// export date and "Check VITALS for anything newer" in its margins. Every piece of text is HTML-encoded; links are http,
/// https or mailto only.
/// </summary>
internal static class OnCallHtml
{
    public static string Html(OnCallPage page, ExportTheme theme) => new Writer(page, theme).Write();

    private sealed class Writer(OnCallPage page, ExportTheme theme)
    {
        private readonly StringBuilder _out = new();

        private OnCallSummary Summary => page.Summary;

        public string Write()
        {
            var facts = Summary.Facts;
            _out.Append("<!doctype html>\n")
                .Append($"<html lang=\"en\" class=\"doc\" data-paper=\"{(theme.Paper == PaperSize.A4 ? "a4" : "letter")}\">\n")
                .Append("<head>\n<meta charset=\"utf-8\">\n")
                .Append($"<meta http-equiv=\"Content-Security-Policy\" content=\"{ContentSecurityPolicy}\">\n")
                .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
                .Append("<meta name=\"referrer\" content=\"no-referrer\">\n")
                .Append($"<meta name=\"author\" content=\"{E(facts.ExportedBy)}\">\n")
                .Append("<meta name=\"generator\" content=\"VITALS\">\n")
                .Append($"<title>{E(Summary.Name)} · On-call summary · {E(theme.OrganizationText)}</title>\n")
                .Append("<style>\n").Append(HtmlStyles.OnCall(OnCallText.FooterLeft(Summary, theme), theme)).Append("</style>\n</head>\n<body>\n")
                .Append(Symbols)
                .Append("<main class=\"d-desk\">\n<article class=\"d-sheet d-oc\" aria-labelledby=\"oc-title\">\n");
            Header();
            Boxes();
            WhoToCall();
            Servers();
            Problems();
            var foot = string.IsNullOrWhiteSpace(theme.FooterLine) ? theme.OrganizationText : theme.FooterLine.Trim();
            _out.Append($"<footer class=\"d-foot\"><span>{E(foot)}</span><span>{E($"Exported {ExportText.Day(facts.ExportedAt)} by {facts.ExportedBy} · check VITALS for anything newer")}</span></footer>\n")
                .Append("</article>\n</main>\n</body>\n</html>\n");
            return _out.ToString();
        }

        private const string Symbols =
            "<svg width=\"0\" height=\"0\" style=\"position:absolute\" aria-hidden=\"true\" focusable=\"false\">\n"
            + "  <symbol id=\"d-globe\" viewBox=\"0 0 24 24\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18\"/></symbol>\n"
            + "  <symbol id=\"d-db\" viewBox=\"0 0 24 24\"><ellipse cx=\"12\" cy=\"5.5\" rx=\"7\" ry=\"2.5\"/><path d=\"M5 5.5v13c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5v-13\"/><path d=\"M5 12c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5\"/></symbol>\n"
            + "  <symbol id=\"d-clock\" viewBox=\"0 0 24 24\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v5l3 2\"/></symbol>\n"
            + "</svg>\n";

        private static string Icon(string name) => $"<svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#{name}\"/></svg>";

        private void Header()
        {
            var logo = theme.SafeLogo is { } image ? $"<img src=\"{DataUri(image.ContentType, image.Content)}\" alt=\"\">" : string.Empty;
            var about = string.Concat(OnCallText.About(Summary).Select(part => part.Strong ? $"<b>{E(part.Text)}</b>" : E(part.Text)));
            var cls = Summary.ClassCode;
            _out.Append($"<section class=\"d-ochead\" aria-label=\"{E(Summary.Name)}\">\n")
                .Append($"<header class=\"d-plate__strip d-ochead__strip\"><span class=\"d-org\">{logo}<span class=\"d-org__name\">{E(theme.OrganizationText)}</span></span><span>{E(OnCallText.Strip(Summary))}</span></header>\n")
                .Append($"<div class=\"d-ochead__k\"><b>On call</b><span>{E(Summary.KindText)}</span></div>\n")
                .Append($"<div class=\"d-ochead__t\"><h1 id=\"oc-title\">{E(Summary.Name)}</h1>{(about.Length > 0 ? $"<p>{about}</p>" : string.Empty)}</div>\n")
                .Append($"<div class=\"d-ochead__cls\" role=\"img\" aria-label=\"{E(cls is null ? "Class not set" : $"Class {cls}")}\"><b>{E(cls ?? "–")}</b><span>Class</span></div>\n")
                .Append("</section>\n");
        }

        /// <summary>The row of boxes: where to connect or the production URL, the systems that need it, what expires.</summary>
        private void Boxes()
        {
            var boxes = new List<string>();
            if (Summary.Connect is { } connect)
            {
                var url = Summary.ProductionUrl is { } also ? $"<h2 class=\"d-label\">{Icon("d-globe")}Production URL</h2><p class=\"d-url\">{Link(also.Href, also.Text)}</p>" : string.Empty;
                boxes.Add(Box("oc-connect", "d-db", "Connect to", $"<p class=\"d-url\">{E(connect.Host)}</p><p class=\"d-help\">{E(connect.Note)}</p>{url}"));
            }
            else if (Summary.ProductionUrl is { } url)
            {
                boxes.Add(Box("oc-url", "d-globe", "Production URL", $"<p class=\"d-url\">{Link(url.Href, url.Text)}</p>"));
            }

            if (page.Needs is { } needs)
            {
                var body = needs.Count == 0
                    ? $"<p class=\"d-help\">{E(Summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet.")}</p>"
                    : "<ul class=\"d-needs\">"
                        + string.Concat(needs.Select(n => $"<li><span class=\"d-cls\" aria-label=\"{E(n.ClassCode is null ? "Class not set" : $"Class {n.ClassCode}")}\">{E(n.ClassCode ?? "–")}</span><b>{E(n.Name)}</b>{(n.Via is { } via ? $"<small>{E(via)}</small>" : string.Empty)}</li>"))
                        + "</ul>";
                boxes.Add(Box("oc-needs", null, Summary.NeedsTitle ?? "Systems that need it", body + More(page.MoreNeeds)));
            }

            var today = Summary.Facts.Day;
            var watch = page.Watch.Count == 0
                ? string.Concat(OnCallText.Quiet(Summary).Select((text, i) => i == 0 ? $"<p>{E(text)}</p>" : $"<p class=\"d-help\">{E(text)}</p>"))
                : "<ul class=\"d-watch\">"
                    + string.Concat(page.Watch.Select(w => $"<li><span class=\"d-tag {(w.IsCritical(today) ? "d-tag--crit" : "d-tag--warn")}\"><span>{E(w.KindText)}</span><span>{E(w.DaysText(today))}</span></span><span><span class=\"d-mono\">{E(w.Name)}</span> <small>{E(OnCallText.When(w))}</small></span></li>"))
                    + "</ul>";
            boxes.Add(Box("oc-watch", "d-clock", OnCallText.WatchTitle, watch + More(page.MoreWatch)));

            var kind = boxes.Count == 3 ? "d-ocrow d-ocrow--3" : boxes.Count == 2 ? "d-ocrow d-ocrow--wide" : "d-ocrow";
            _out.Append($"<div class=\"{kind}\">\n").Append(string.Concat(boxes)).Append("</div>\n");
        }

        private static string Box(string id, string? icon, string title, string body) =>
            $"<section class=\"d-box\" aria-labelledby=\"{id}\"><h2 class=\"d-label\" id=\"{id}\">{(icon is null ? string.Empty : Icon(icon))}{E(title)}</h2>{body}</section>\n";

        private void WhoToCall()
        {
            var from = Summary.ContactsFrom is { } system ? $"<span class=\"d-muted\"> · from {E(system)}</span>" : string.Empty;
            _out.Append("<section class=\"d-call\" aria-labelledby=\"oc-call\">\n")
                .Append($"<div class=\"d-call__strip\"><h2 id=\"oc-call\">Who to call{from}</h2><span>In this order</span></div>\n<ol>");
            for (var i = 0; i < page.Contacts.Count; i++)
            {
                var c = page.Contacts[i];
                var role = (c.Role is { } r ? $"{E(r)} · " : string.Empty) + (c.IsInternal ? "Internal" : "<em>External</em>");
                var reach = c.Reach is { } inline ? $"<span>{HtmlRenderer.Writer.Inlines([inline])}</span>" : string.Empty;
                _out.Append($"<li><span class=\"d-call__n\" aria-hidden=\"true\">{(i + 1).ToString(CultureInfo.InvariantCulture)}</span>")
                    .Append($"<span class=\"d-call__who\"><b>{E(c.Name)}</b><span>{role}</span></span>")
                    .Append($"<span class=\"d-call__tel\">{(c.Phone is { } phone ? $"<b>{E(phone)}</b>" : string.Empty)}{reach}</span></li>");
            }

            _out.Append("</ol>\n");
            if (page.Contacts.Count == 0)
            {
                _out.Append("<p class=\"d-xrec__note\">No support contacts recorded yet.</p>\n");
            }
            else if (page.MoreContacts > 0)
            {
                _out.Append($"<p class=\"d-xrec__note\">{E(OnCallPage.More(page.MoreContacts))}</p>\n");
            }

            _out.Append("</section>\n");
        }

        private void Servers()
        {
            if (page.Servers is null && page.ServerCount == 0)
            {
                return;
            }

            _out.Append("<section class=\"d-sec\" aria-labelledby=\"oc-servers\">\n")
                .Append($"<h2 class=\"d-label\" id=\"oc-servers\">{E(Summary.ServersTitle)}</h2>\n");
            if (page.Servers is { Rows.Count: > 0 } servers)
            {
                _out.Append(HtmlRenderer.Writer.Table(servers)).Append(More(page.MoreServers));
            }
            else
            {
                _out.Append($"<p class=\"d-muted\">{E(ExportText.Count(page.ServerCount, "server", "servers"))} in VITALS</p>\n");
            }

            _out.Append("</section>\n");
        }

        private void Problems()
        {
            if (page.Problems.Count == 0)
            {
                return;
            }

            _out.Append("<section class=\"d-sec\" aria-labelledby=\"oc-top\">\n")
                .Append($"<h2 class=\"d-label\" id=\"oc-top\">Top problems <span class=\"d-muted\">· {E(OnCallText.ProblemsNote)}</span></h2>\n<ol class=\"d-top\">");
            foreach (var p in page.Problems)
            {
                var digits = p.Number.StartsWith("KB-", StringComparison.Ordinal) ? p.Number[3..] : p.Number;
                _out.Append($"<li><span class=\"d-kbtag\" aria-hidden=\"true\"><span>KB</span><span>{E(digits)}</span></span>")
                    .Append($"<div><b><span class=\"d-sr\">{E(p.Number)} </span>{E(p.Title)}</b><small>{E($"{p.RecordName} · {ExportText.Day(p.CreatedAt)}")}</small></div>")
                    .Append($"<p><span>Fix</span>{HtmlRenderer.Writer.Inlines(p.Fix)}</p></li>");
            }

            _out.Append("</ol>\n").Append(More(page.MoreProblems)).Append("</section>\n");
        }

        /// <summary>"and 3 more in VITALS" under a list that was cut, or nothing.</summary>
        private static string More(int count) => count > 0 ? $"<p class=\"d-help d-muted\">{E(OnCallPage.More(count))}</p>\n" : string.Empty;

        /// <summary>A link when the address is http, https or mailto; else its text.</summary>
        private static string Link(string href, string text) =>
            ExportValues.SafeHref(href) is { } safe ? $"<a href=\"{E(safe)}\" rel=\"noreferrer\">{E(text)}</a>" : E(text);
    }
}
~~~~

Create `src/Vitals.Export/OnCall/OnCallMarkdown.cs`:

~~~~csharp
using System.Globalization;
using Vitals.Core.Export;
using Vitals.Export.Markdown;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as Markdown (sub-project 3 spec 3c): the same page as every other format, in the same order and
/// with the same headings, for a wiki or a runbook repository. Every piece of text is escaped (<see cref="MarkdownText"/>);
/// links are http, https or mailto only.
/// </summary>
internal static class OnCallMarkdown
{
    public static string Text(OnCallPage page, ExportTheme theme)
    {
        var summary = page.Summary;
        var today = summary.Facts.Day;
        var parts = new List<string>
        {
            $"# {MarkdownText.Escape(summary.Name)}",
            $"**On call · {MarkdownText.Escape(summary.KindText)}**{(summary.ClassCode is { } cls ? $" · Class {MarkdownText.Escape(cls)}" : string.Empty)}",
        };
        var about = string.Concat(OnCallText.About(summary).Select(p => p.Strong ? $"**{MarkdownText.Escape(p.Text)}**" : MarkdownText.Escape(p.Text)));
        if (about.Length > 0)
        {
            parts.Add(about);
        }

        parts.Add($"*{MarkdownText.Escape($"{theme.OrganizationText} · {OnCallText.Strip(summary)}")}*");

        if (summary.Connect is { } connect)
        {
            parts.Add("## Connect to");
            parts.Add(MarkdownText.Code(connect.Host) + "  \n" + MarkdownText.Escape(connect.Note));
        }

        if (summary.ProductionUrl is { } url)
        {
            parts.Add("## Production URL");
            parts.Add(Link(url.Href, url.Text));
        }

        if (page.Needs is { } needs)
        {
            parts.Add($"## {MarkdownText.Escape(summary.NeedsTitle ?? "Systems that need it")}");
            parts.Add(needs.Count == 0
                ? MarkdownText.Escape(summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet.", lineStart: true)
                : string.Join("\n", needs.Select(n => $"- **{MarkdownText.Escape(n.Name)}** · Class {MarkdownText.Escape(n.ClassCode ?? "not set")}{(n.Via is { } via ? $" · {MarkdownText.Escape(via)}" : string.Empty)}")) + More(page.MoreNeeds));
        }

        parts.Add($"## {OnCallText.WatchTitle}");
        parts.Add(page.Watch.Count == 0
            ? string.Join("  \n", OnCallText.Quiet(summary).Select(text => MarkdownText.Escape(text, lineStart: true)))
            : string.Join("\n", page.Watch.Select(w => $"- **{w.KindText} {MarkdownText.Escape(w.DaysText(today))}** {MarkdownText.Code(w.Name)} · {MarkdownText.Escape(OnCallText.When(w))}")) + More(page.MoreWatch));

        parts.Add("## Who to call");
        parts.Add(summary.ContactsFrom is { } from ? $"*In this order · from {MarkdownText.Escape(from)}*" : "*In this order*");
        parts.Add(page.Contacts.Count == 0
            ? "No support contacts recorded yet."
            : string.Join("\n", page.Contacts.Select((c, i) =>
                $"{(i + 1).ToString(CultureInfo.InvariantCulture)}. **{MarkdownText.Escape(c.Name)}**"
                + (c.Role is { } role ? $" · {MarkdownText.Escape(role)}" : string.Empty)
                + $" · {(c.IsInternal ? "Internal" : "External")}"
                + (c.Phone is { } phone ? $" · {MarkdownText.Code(phone)}" : string.Empty)
                + (c.Reach is { } reach ? $" · {MarkdownText.Inlines([reach])}" : string.Empty))) + More(page.MoreContacts));

        if (page.Servers is not null || page.ServerCount > 0)
        {
            parts.Add($"## {MarkdownText.Escape(summary.ServersTitle)}");
            parts.Add(page.Servers is { Rows.Count: > 0 } servers
                ? MarkdownRenderer.Writer.Table(servers) + (page.MoreServers > 0 ? $"\n\n{MarkdownText.Escape(OnCallPage.More(page.MoreServers))}" : string.Empty)
                : $"{ExportText.Count(page.ServerCount, "server", "servers")} in VITALS");
        }

        if (page.Problems.Count > 0)
        {
            parts.Add("## Top problems");
            parts.Add($"*{char.ToUpperInvariant(OnCallText.ProblemsNote[0])}{OnCallText.ProblemsNote[1..]}*");
            parts.Add(string.Join("\n", page.Problems.Select(p =>
                $"- **{MarkdownText.Escape($"{p.Number} {p.Title}")}** · {MarkdownText.Escape($"{p.RecordName} · {ExportText.Day(p.CreatedAt)}")}  \n  Fix: {MarkdownText.Inlines(p.Fix)}")) + More(page.MoreProblems));
        }

        parts.Add("---");
        parts.Add(MarkdownText.Escape($"{OnCallText.FooterLeft(summary, theme).Replace("  ·  ", " · ", StringComparison.Ordinal)} · {OnCallText.FooterRight}.", lineStart: true));
        return string.Join("\n\n", parts) + "\n";
    }

    /// <summary>"and 3 more in VITALS" on its own line after a list that was cut, or nothing.</summary>
    private static string More(int count) => count > 0 ? $"\n\n{MarkdownText.Escape(OnCallPage.More(count))}" : string.Empty;

    private static string Link(string href, string text) =>
        ExportValues.SafeHref(href) is { } safe ? $"[{MarkdownText.Escape(text)}]({MarkdownText.Target(safe)})" : MarkdownText.Escape(text);
}
~~~~

In `src/Vitals.Export/OnCall/OnCallRenderer.cs`, replace:

~~~~csharp
using Vitals.Core.Export;
~~~~

with:

~~~~csharp
using System.Text;
using Vitals.Core.Export;
~~~~

and replace:

~~~~csharp
        {
            ExportFormat.Pdf => new(OnCallText.FileName(summary, "pdf"), OnCallPdf.ContentType, OnCallPdf.Render(page, theme)),
            _ => throw new NotSupportedException($"There is no on-call renderer for {ExportFormats.Label(format)} yet."),
~~~~

with:

~~~~csharp
        {
            ExportFormat.Html => new(OnCallText.FileName(summary, "html"), Html.HtmlRenderer.ContentType, Encoding.UTF8.GetBytes(OnCallHtml.Html(page, theme))),
            ExportFormat.Pdf => new(OnCallText.FileName(summary, "pdf"), OnCallPdf.ContentType, OnCallPdf.Render(page, theme)),
            ExportFormat.Markdown => new(OnCallText.FileName(summary, "md"), Markdown.MarkdownRenderer.ContentType, Encoding.UTF8.GetBytes(OnCallMarkdown.Text(page, theme))),
            _ => throw new NotSupportedException($"There is no on-call renderer for {ExportFormats.Label(format)} yet."),
~~~~

In `src/Vitals.Export/Vitals.Export.csproj`, replace:

~~~~xml
    <EmbeddedResource Include="Html\export.css" LogicalName="Vitals.Export.Html.export.css" />
    <!-- The app's fonts (@fontsource, SIL Open Font License 1.1, licences beside them), embedded in HTML exports. -->
~~~~

with:

~~~~xml
    <EmbeddedResource Include="Html\export.css" LogicalName="Vitals.Export.Html.export.css" />
    <!-- The on-call summary's own rules, from the approved sample docs/design-samples/sub-project-3/on-call-summary.html. -->
    <EmbeddedResource Include="Html\on-call.css" LogicalName="Vitals.Export.Html.on-call.css" />
    <!-- The app's fonts (@fontsource, SIL Open Font License 1.1, licences beside them), embedded in HTML exports. -->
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
Passed!  - Failed:     0, Passed:   173, Skipped:     0, Total:   173
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
Passed!  - Failed:     0, Passed:   711, Skipped:     0, Total:   711
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/Html/HtmlRenderer.cs src/Vitals.Export/Html/HtmlStyles.cs src/Vitals.Export/Html/on-call.css src/Vitals.Export/Markdown/MarkdownRenderer.cs src/Vitals.Export/Markdown/MarkdownText.cs src/Vitals.Export/OnCall/OnCallHtml.cs src/Vitals.Export/OnCall/OnCallMarkdown.cs src/Vitals.Export/OnCall/OnCallRenderer.cs src/Vitals.Export/Vitals.Export.csproj
git add tests/Vitals.Export.Tests/Golden/oncall-harbor-hr.html tests/Vitals.Export.Tests/Golden/oncall-harbor-hr.md tests/Vitals.Export.Tests/Golden/oncall-sqlclus01.html tests/Vitals.Export.Tests/Golden/oncall-sqlclus01.md tests/Vitals.Export.Tests/OnCallHtmlTests.cs tests/Vitals.Export.Tests/OnCallMarkdownTests.cs
git commit -q -F - <<'EOF'
feat(export): the on-call summary as HTML and Markdown, from the same page as the PDF

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 8: The on-call summary as a Word document

Decision 35. `OnCallWord` lays out the same page as Word tables a person can edit, with shaded runs for the tags and
plates and no fields; `DocxRenderer`'s helpers are shared with it.

**Files:**
- Create: `src/Vitals.Export/OnCall/OnCallWord.cs`, `tests/Vitals.Export.Tests/OnCallWordTests.cs`
- Modify: `src/Vitals.Export/OnCall/OnCallRenderer.cs`, `src/Vitals.Export/Word/DocxRenderer.cs`

- [ ] **Step 1: Write the failing tests**

Create `tests/Vitals.Export.Tests/OnCallWordTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.OnCall;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>
/// The on-call summary as a Word document (sub-project 3 spec 3c, 6), opened with the Open XML SDK: valid WordprocessingML,
/// the page's parts in order, the theme's paper and organization, no fields to update, and the same cuts as the PDF.
/// </summary>
public sealed class OnCallWordTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static RenderedExport Render(OnCallSummary summary, ExportTheme? theme = null) => new OnCallRenderer().Render(summary, theme ?? ExportTheme.Default);

    private static WordprocessingDocument Open(RenderedExport file) => WordprocessingDocument.Open(new MemoryStream(file.Content), isEditable: false);

    /// <summary>The body's paragraphs' text, one a line, in order.</summary>
    private static string Text(WordprocessingDocument word) =>
        string.Join("\n", word.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Select(p => p.InnerText).Where(t => t.Length > 0));

    [Theory]
    [InlineData(SampleData.HarborHr)]
    [InlineData(SampleData.SqlClus01)]
    [InlineData(SampleData.PayrollDatabase)]
    public async Task Every_summary_is_valid_wordprocessingml(string record)
    {
        var file = Render(await samples.BuildOnCallAsync(record, ExportFormat.Word));
        using var word = Open(file);

        var errors = new OpenXmlValidator(FileFormatVersions.Office2019).Validate(word).Select(e => $"{e.Path?.XPath}: {e.Description}").ToList();
        Assert.True(errors.Count == 0, string.Join("\n", errors.Take(10)));
        Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", file.ContentType);
        Assert.Matches(@"-on-call-2026-10-03\.docx$", file.FileName);
    }

    [Fact]
    public async Task Harbor_HR_holds_the_samples_parts_in_order()
    {
        var file = Render(await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Word), ExportTheme.Default with { OrganizationName = "Riverton County IT", FooterLine = "Riverton County IT · Internal use" });
        using var word = Open(file);
        var text = Text(word);

        var parts = new[]
        {
            "RIVERTON COUNTY ITON-CALL SUMMARY · OCT 3, 2026 AT 14:32 UTC", "ON CALL", "SYSTEM", "Harbor HR", " A ", "CLASS",
            "PRODUCTION URL", "https://harbor.riverton.example", "EXPIRED OR EXPIRING WITHIN 30 DAYS", " CERT  12 d   harbor.riverton.example", "Oct 15",
            "WHO TO CALL", "IN THIS ORDER", "1", "Dana Whitfield", "System owner · Internal", "x4412", "dana.whitfield@riverton.example",
            "ENVIRONMENTS", "HOST", "PRODUCTION   3 servers", "hrapp-p01.corp.riverton.example",
            "TOP PROBLEMS  ·  THE THREE NEWEST KNOWLEDGE ENTRIES", " KB  0031    Payroll export fails with SFTP timeout   Payroll export feed · Sep 12, 2026", "FIX  Re-apply rule RIV-HR-SFTP",
        };
        var at = 0;
        foreach (var part in parts)
        {
            var found = text.IndexOf(part, at, StringComparison.Ordinal);
            Assert.True(found >= 0, $"\"{part}\" is not after position {at} in:\n{text}");
            at = found + part.Length;
        }

        Assert.DoesNotContain("more in VITALS", text, StringComparison.Ordinal);
        Assert.Equal(("Harbor HR · On-call summary", "Marcus Lee", "On-call summary"), (word.PackageProperties.Title, word.PackageProperties.Creator, word.PackageProperties.Subject));
        Assert.Equal("Riverton County IT", word.ExtendedFilePropertiesPart!.Properties!.Company!.Text);
        var footer = Assert.Single(word.MainDocumentPart!.FooterParts).Footer!.InnerText;
        Assert.Equal("Exported Oct 3, 2026 by Marcus Lee  ·  Riverton County IT · Internal useCHECK VITALS FOR ANYTHING NEWER", footer);
        Assert.Contains(word.MainDocumentPart.HyperlinkRelationships, r => r.Uri.ToString() == "https://harbor.riverton.example/");
    }

    [Fact]
    public async Task It_has_no_fields_so_word_never_asks_to_update_them()
    {
        using var word = Open(Render(await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Word)));

        Assert.Null(word.MainDocumentPart!.DocumentSettingsPart!.Settings!.GetFirstChild<UpdateFieldsOnOpen>());
        Assert.Empty(word.MainDocumentPart.Document!.Descendants<SimpleField>());
        Assert.Empty(word.MainDocumentPart.Document.Descendants<FieldCode>());
    }

    [Fact]
    public void The_theme_sets_the_paper_and_the_fonts_and_a_long_record_is_cut_as_the_pdf_is()
    {
        var file = Render(OnCallPdfTests.Worst(ExportFormat.Word), ExportTheme.Default with { Paper = PaperSize.A4, HeadingFont = "Public Sans" });
        using var word = Open(file);

        var size = word.MainDocumentPart!.Document!.Body!.GetFirstChild<SectionProperties>()!.GetFirstChild<PageSize>()!;
        Assert.Equal((11906U, 16838U), (size.Width!.Value, size.Height!.Value));
        Assert.Equal(4, Regex.Matches(Text(word), @"and \d+ more in VITALS").Count);
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        var styles = new StreamReader(zip.GetEntry("word/styles.xml")!.Open()).ReadToEnd();
        Assert.Contains("w:ascii=\"Public Sans\"", styles, StringComparison.Ordinal);
        Assert.DoesNotContain("Barlow Condensed", styles, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_secret_value_and_no_unsafe_link_is_in_the_file()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.PayrollExportFeed, ExportFormat.Word) with
        {
            Contacts = [new OnCallContact("<w:t>Dana</w:t>", null, null, new LinkRun("javascript:alert(1)", "dana"), true)],
        };
        var file = Render(summary);

        using var zip = new ZipArchive(new MemoryStream(file.Content));
        var all = string.Concat(zip.Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()));
        Assert.DoesNotContain(SampleData.SftpSecretValue, all, StringComparison.Ordinal);
        Assert.DoesNotContain("javascript:", all, StringComparison.Ordinal);
        Assert.Contains("&lt;w:t&gt;Dana&lt;/w:t&gt;", all, StringComparison.Ordinal);
    }
}
~~~~

- [ ] **Step 2: Run them and see them fail** (they compile: the renderer refuses Word until Step 3)

Run:

~~~~bash
dotnet test tests/Vitals.Export.Tests 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+"
~~~~

Expected:

~~~~text
Failed!  - Failed:     7, Passed:   173, Skipped:     0, Total:   180
~~~~

- [ ] **Step 3: The Word document**

In `src/Vitals.Export/OnCall/OnCallRenderer.cs`, replace:

~~~~csharp
            ExportFormat.Pdf => new(OnCallText.FileName(summary, "pdf"), OnCallPdf.ContentType, OnCallPdf.Render(page, theme)),
            ExportFormat.Markdown => new(OnCallText.FileName(summary, "md"), Markdown.MarkdownRenderer.ContentType, Encoding.UTF8.GetBytes(OnCallMarkdown.Text(page, theme))),
            _ => throw new NotSupportedException($"There is no on-call renderer for {ExportFormats.Label(format)} yet."),
        };
~~~~

with:

~~~~csharp
            ExportFormat.Pdf => new(OnCallText.FileName(summary, "pdf"), OnCallPdf.ContentType, OnCallPdf.Render(page, theme)),
            ExportFormat.Word => new(OnCallText.FileName(summary, "docx"), OnCallWord.ContentType, OnCallWord.Render(page, theme)),
            ExportFormat.Markdown => new(OnCallText.FileName(summary, "md"), Markdown.MarkdownRenderer.ContentType, Encoding.UTF8.GetBytes(OnCallMarkdown.Text(page, theme))),
            _ => throw new NotSupportedException($"An on-call summary isn't made as {ExportFormats.Label(format)}."),
        };
~~~~

Create `src/Vitals.Export/OnCall/OnCallWord.cs`:

~~~~csharp
using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Vitals.Core.Export;
using Vitals.Export.Word;
using static Vitals.Export.Word.DocxRenderer.Writer;
using A = DocumentFormat.OpenXml.Drawing;
using Ap = DocumentFormat.OpenXml.ExtendedProperties;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as a Word document (sub-project 3 spec 3c; the export dialog sample's "One page you can edit"):
/// the same page as the PDF, with its caps, sizes, margins and foot, laid out as Word tables a person can edit. The
/// boxes are table cells; a watched date's tag, a system's class and a KB plate are shaded runs. The styles, fonts and
/// their fallbacks are the Word export's (<see cref="DocxStyles"/>). Every piece of text is written as text; links are
/// http, https or mailto only. Unlike a record's export it has no fields, so Word opens it without asking to update any.
/// </summary>
internal static class OnCallWord
{
    public const string ContentType = DocxRenderer.ContentType;

    /// <summary>No fields to update; the file opens in Word's current mode.</summary>
    private const string Settings = """
        <w:settings xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
          <w:defaultTabStop w:val="720"/>
          <w:characterSpacingControl w:val="doNotCompress"/>
          <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat>
        </w:settings>
        """;

    public static byte[] Render(OnCallPage page, ExportTheme theme)
    {
        using var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            var writer = new Writer(page, theme, main);
            main.Document = new Document(writer.Body());
            var width = writer.Width;
            main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(DocxStyles.Styles(theme, width));
            main.AddNewPart<DocumentSettingsPart>().Settings = new Settings(Settings);
            main.AddNewPart<FontTablePart>().Fonts = new Fonts(DocxStyles.Fonts(theme));

            var summary = page.Summary;
            package.PackageProperties.Title = Printed.Clean($"{summary.Name} · On-call summary");
            package.PackageProperties.Creator = Printed.Clean(summary.Facts.ExportedBy);
            package.PackageProperties.LastModifiedBy = Printed.Clean(summary.Facts.ExportedBy);
            package.PackageProperties.Subject = "On-call summary";
            package.PackageProperties.Created = summary.Facts.ExportedAt;
            package.PackageProperties.Modified = summary.Facts.ExportedAt;
            var app = package.AddExtendedFilePropertiesPart();
            app.Properties = new Ap.Properties(new Ap.Application("VITALS"));
            if (!string.IsNullOrWhiteSpace(theme.OrganizationName))
            {
                app.Properties.Append(new Ap.Company(Printed.Clean(theme.OrganizationName.Trim())));
            }
        }

        return stream.ToArray();
    }

    private sealed class Writer(OnCallPage page, ExportTheme theme, MainDocumentPart main)
    {
        private const string White = "FFFFFF";
        private const string Dim = "D0D3D8";
        private const string Mono = ExportFonts.MartianMono;

        private readonly string _accent = theme.SafeAccent.TrimStart('#');
        private readonly string _head = theme.SafeHeadingFont;
        private uint _pictures;

        /// <summary>The width text runs across, in twips.</summary>
        public int Width { get; } = Twips(ExportPage.SizeMm(theme.Paper).Width - (2 * OnCallPdf.SideMm));

        private OnCallSummary Summary => page.Summary;

        public Body Body()
        {
            var body = new Body();
            body.Append(Header());
            body.Append(Gap());
            body.Append(Boxes());
            body.Append(Gap());
            body.Append(WhoToCall());
            if (page.Servers is not null || page.ServerCount > 0)
            {
                body.Append(Gap());
                body.Append(Label(Summary.ServersTitle));
                if (page.Servers is { Rows.Count: > 0 } servers)
                {
                    body.Append(Servers(servers));
                    if (page.MoreServers > 0)
                    {
                        body.Append(More(page.MoreServers));
                    }
                }
                else
                {
                    body.Append(SmallPara(ExportText.Count(page.ServerCount, "server", "servers") + " in VITALS"));
                }
            }

            if (page.Problems.Count > 0)
            {
                body.Append(Gap());
                body.Append(new Paragraph(
                    new ParagraphProperties(new KeepNext(), new SpacingBetweenLines { After = "40" }),
                    Text("TOP PROBLEMS", Props(font: _head, size: 17, bold: true)),
                    Text("  ·  " + OnCallText.ProblemsNote.ToUpperInvariant(), Props(font: _head, size: 16, color: DocxStyles.Steel))));
                foreach (var problem in page.Problems)
                {
                    body.Append(Problem(problem));
                }

                if (page.MoreProblems > 0)
                {
                    body.Append(More(page.MoreProblems));
                }
            }

            body.Append(SectionProperties());
            return body;
        }

        // ---------------------------------------------------------------- the page

        private SectionProperties SectionProperties()
        {
            var (width, height) = ExportPage.SizeMm(theme.Paper);
            var footer = main.AddNewPart<FooterPart>();
            footer.Footer = new Footer(new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Footer" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = Width })),
                Text(OnCallText.FooterLeft(Summary, theme), Props(size: 15, color: DocxStyles.Steel)),
                new Run(new TabChar()),
                Text(OnCallText.FooterRight.ToUpperInvariant(), Props(font: _head, size: 15, bold: true, color: DocxStyles.Ink))));
            return new SectionProperties(
                new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footer) },
                new PageSize { Width = (uint)Twips(width), Height = (uint)Twips(height) },
                new PageMargin
                {
                    Top = Twips(OnCallPdf.TopMm),
                    Bottom = Twips(OnCallPdf.BottomMm),
                    Left = (uint)Twips(OnCallPdf.SideMm),
                    Right = (uint)Twips(OnCallPdf.SideMm),
                    Header = (uint)Twips(6),
                    Footer = (uint)Twips(6),
                    Gutter = 0U,
                });
        }

        // ---------------------------------------------------------------- the header plate

        private Table Header()
        {
            const int Key = 2320;
            const int Class = 1240;
            var table = NewTable(null, [Key, Width - Key - Class, Class]);
            table.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.Edge, 12);

            var strip = new Paragraph(
                new ParagraphProperties(new Tabs(new TabStop { Val = TabStopValues.Right, Position = Width - 400 }), new SpacingBetweenLines { After = "0" }));
            if (Logo() is { } logo)
            {
                strip.Append(new Run(logo), Text(" "));
            }

            strip.Append(
                Text(theme.OrganizationText.ToUpperInvariant(), Props(font: _head, size: 16, bold: true)),
                new Run(new TabChar()),
                Text(OnCallText.Strip(Summary).ToUpperInvariant(), Props(font: _head, size: 16, color: DocxStyles.Steel)));
            table.Append(new TableRow(Cell(Width, [strip], span: 3, fill: DocxStyles.Panel, margins: (60, 60), bottom: (DocxStyles.Hair, 4))));

            var about = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
            foreach (var (text, strong) in OnCallText.About(Summary))
            {
                about.Append(Text(text, strong ? Props(size: 18, bold: true) : Props(size: 18, color: DocxStyles.Steel)));
            }

            table.Append(new TableRow(
                Cell(Key, [
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "40" }), Text("ON CALL", Props(font: _head, size: 48, bold: true, color: White))),
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(Summary.KindText.ToUpperInvariant(), Props(font: _head, size: 16, bold: true, color: Dim))),
                ], fill: _accent, align: TableVerticalAlignmentValues.Center, margins: (180, 180)),
                Cell(Width - Key - Class, [
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "60", Line = "216", LineRule = LineSpacingRuleValues.Auto }), Text(Summary.Name, Props(font: _head, size: 60, bold: true))),
                    about,
                ], margins: (180, 180)),
                Cell(Class, [
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "60" }, new Justification { Val = JustificationValues.Center }), Text($" {Summary.ClassCode ?? "–"} ", Props(font: _head, size: 48, bold: true, color: White, fill: _accent))),
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Center }), Text("CLASS", Props(font: _head, size: 16, bold: true, color: DocxStyles.Steel))),
                ], align: TableVerticalAlignmentValues.Center, margins: (180, 180), sides: 120)));
            return table;
        }

        /// <summary>The theme's logo in the strip, at most 13 points high and 80 wide.</summary>
        private Drawing? Logo()
        {
            if (theme.SafeLogo is not { } logo || ImageSize.Read(logo.Content, logo.ContentType) is not { } size)
            {
                return null;
            }

            const long EmuPerPoint = 12700;
            var scale = Math.Min(13.0 / size.Height, 80.0 / size.Width);
            var cx = (long)(size.Width * scale * EmuPerPoint);
            var cy = (long)(size.Height * scale * EmuPerPoint);
            var part = main.AddImagePart(logo.ContentType == "image/png" ? ImagePartType.Png : ImagePartType.Jpeg);
            using (var stream = new MemoryStream(logo.Content, writable: false))
            {
                part.FeedData(stream);
            }

            var id = ++_pictures;
            return new Drawing(new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = id, Name = "Logo", Description = string.Empty },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(new A.GraphicData(
                    new PIC.Picture(
                        new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = 0U, Name = "Logo" }, new PIC.NonVisualPictureDrawingProperties()),
                        new PIC.BlipFill(new A.Blip { Embed = main.GetIdOfPart(part) }, new A.Stretch(new A.FillRectangle())),
                        new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = cx, Cy = cy }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });
        }

        // ---------------------------------------------------------------- the boxes

        /// <summary>The row of boxes: one cell each, with a gap between, as tall as the tallest.</summary>
        private Table Boxes()
        {
            var boxes = new List<(double Weight, List<OpenXmlElement> Content)>();
            if (Summary.Connect is { } connect)
            {
                var content = new List<OpenXmlElement> { BoxLabel("Connect to"), Para(Text(connect.Host, Props(font: Mono, size: 19, bold: true))), SmallPara(connect.Note) };
                if (Summary.ProductionUrl is { } also)
                {
                    content.Add(BoxLabel("Production URL", before: 120));
                    content.Add(Para(LinkRun(also.Href, also.Text, Props(font: Mono, size: 19, bold: true))));
                }

                boxes.Add((1.4, content));
            }
            else if (Summary.ProductionUrl is { } url)
            {
                boxes.Add((1, [BoxLabel("Production URL"), Para(LinkRun(url.Href, url.Text, Props(font: Mono, size: 19, bold: true)))]));
            }

            if (page.Needs is { } needs)
            {
                var content = new List<OpenXmlElement> { BoxLabel(Summary.NeedsTitle ?? "Systems that need it") };
                foreach (var system in needs)
                {
                    content.Add(Para(
                        Text($" {system.ClassCode ?? "–"} ", Props(font: _head, size: 19, bold: true, color: White, fill: _accent)),
                        Text("  " + system.Name, Props(size: 19, bold: true))));
                    if (system.Via is { } via)
                    {
                        content.Add(SmallPara(via));
                    }
                }

                if (needs.Count == 0)
                {
                    content.Add(SmallPara(Summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet."));
                }

                content.Add(More(page.MoreNeeds));
                boxes.Add((1, content));
            }

            var watch = new List<OpenXmlElement> { BoxLabel(OnCallText.WatchTitle) };
            var today = Summary.Facts.Day;
            foreach (var item in page.Watch)
            {
                var critical = item.IsCritical(today);
                var tag = Props(font: _head, size: 16, bold: true, color: critical ? White : DocxStyles.Ink, fill: critical ? DocxStyles.Red : DocxStyles.Amber);
                watch.Add(Para(
                    Text($" {item.KindText.ToUpperInvariant()}  {item.DaysText(today)} ", tag),
                    Text("  " + item.Name, Props(font: Mono, size: 17))));
                watch.Add(SmallPara(OnCallText.When(item)));
            }

            if (page.Watch.Count == 0)
            {
                var quiet = OnCallText.Quiet(Summary);
                watch.Add(Para(Text(quiet[0], Props(size: 18))));
                watch.AddRange(quiet.Skip(1).Select(SmallPara));
            }

            watch.Add(More(page.MoreWatch));
            boxes.Add((1, watch));

            const int Gap = 240;
            var gaps = (boxes.Count - 1) * Gap;
            var weights = boxes.Sum(b => b.Weight);
            var widths = new List<int>();
            for (var i = 0; i < boxes.Count; i++)
            {
                if (i > 0)
                {
                    widths.Add(Gap);
                }

                widths.Add(i == boxes.Count - 1 ? Width - gaps - widths.Where((_, k) => k % 2 == 0).Sum() : (int)((Width - gaps) * boxes[i].Weight / weights));
            }

            var table = NewTable(null, [.. widths]);
            var row = new TableRow();
            for (var i = 0; i < boxes.Count; i++)
            {
                if (i > 0)
                {
                    row.Append(Cell(Gap, [new Paragraph()]));
                }

                var cell = Cell(widths[i * 2], boxes[i].Content.Where(e => e is not Paragraph { HasChildren: false }), margins: (160, 160), sides: 200);
                cell.TableCellProperties!.TableCellBorders = new TableCellBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong },
                    new LeftBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong },
                    new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong },
                    new RightBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong });
                row.Append(cell);
            }

            table.Append(row);
            return table;
        }

        private Paragraph BoxLabel(string text, int before = 0) =>
            new(new ParagraphProperties(new SpacingBetweenLines { Before = before.ToString(CultureInfo.InvariantCulture), After = "80" }), Text(text.ToUpperInvariant(), Props(font: _head, size: 17, bold: true)));

        // ---------------------------------------------------------------- who to call

        private Table WhoToCall()
        {
            const int Number = 840;
            const int Tel = 3800;
            var table = NewTable(null, [Number, Width - Number - Tel, Tel]);
            table.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.Edge, 12);
            var title = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text("WHO TO CALL", Props(font: _head, size: 18, bold: true)));
            if (Summary.ContactsFrom is { } from)
            {
                title.Append(Text($"  ·  FROM {from.ToUpperInvariant()}", Props(font: _head, size: 18, color: DocxStyles.Steel)));
            }

            table.Append(new TableRow(
                Cell(Width - Tel, [title], span: 2, fill: DocxStyles.Panel, margins: (60, 60), sides: 240, bottom: (DocxStyles.Hair, 4)),
                Cell(Tel, [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Right }), Text("IN THIS ORDER", Props(font: _head, size: 18, color: DocxStyles.Steel)))], fill: DocxStyles.Panel, margins: (60, 60), sides: 240, bottom: (DocxStyles.Hair, 4))));
            for (var i = 0; i < page.Contacts.Count; i++)
            {
                var contact = page.Contacts[i];
                var rule = i < page.Contacts.Count - 1 || page.MoreContacts > 0 ? (DocxStyles.Hair, 4u) : ((string, uint)?)null;
                var role = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
                if (contact.Role is { } text)
                {
                    role.Append(Text(text + " · ", Props(size: 18, color: DocxStyles.Steel)));
                }

                role.Append(Text(contact.IsInternal ? "Internal" : "External", Props(size: 18, color: contact.IsInternal ? DocxStyles.Steel : DocxStyles.Ink)));
                var tel = new List<OpenXmlElement>();
                if (contact.Phone is { } phone)
                {
                    tel.Add(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Right }), Text(phone, Props(font: Mono, size: 25, bold: true))));
                }

                if (contact.Reach is { } reach)
                {
                    tel.Add(new Paragraph(
                        new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Right }),
                        reach is LinkRun link ? LinkRun(link.Href, link.Text, Props(font: Mono, size: 15, color: DocxStyles.Steel)) : Text(ExportValues.PlainText([reach]), Props(font: Mono, size: 15, color: DocxStyles.Steel))));
                }

                table.Append(new TableRow(
                    Cell(Number, [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Center }), Text((i + 1).ToString(CultureInfo.InvariantCulture), Props(font: _head, size: 48, bold: true, color: i == 0 ? White : DocxStyles.Ink)))], fill: i == 0 ? _accent : null, align: TableVerticalAlignmentValues.Center, margins: (60, 60), sides: 60, bottom: rule),
                    Cell(Width - Number - Tel, [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(contact.Name, Props(size: 23, bold: true))), role], align: TableVerticalAlignmentValues.Center, margins: (60, 60), sides: 240, bottom: rule),
                    Cell(Tel, tel, align: TableVerticalAlignmentValues.Center, margins: (60, 60), sides: 240, bottom: rule)));
            }

            if (page.Contacts.Count == 0 || page.MoreContacts > 0)
            {
                table.Append(new TableRow(
                    Cell(Number, [new Paragraph()], margins: (60, 60)),
                    Cell(Width - Number, [SmallPara(page.Contacts.Count == 0 ? "No support contacts recorded yet." : OnCallPage.More(page.MoreContacts))], span: 2, margins: (60, 60), sides: 240)));
            }

            return table;
        }

        // ---------------------------------------------------------------- servers and problems

        private Table Servers(TableBlock servers)
        {
            var widths = TableWidths.For(servers, Width / 20.0, theme).Select(w => (int)Math.Round(w * 20)).ToArray();
            var table = NewTable("VitalsTable", widths);
            var header = new TableRow(new TableRowProperties(new TableHeader()));
            for (var c = 0; c < servers.Columns.Count; c++)
            {
                header.Append(Cell(widths[c], [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(servers.Columns[c].Header.ToUpperInvariant(), Props(font: _head, size: 16, bold: true, color: DocxStyles.Steel)))], margins: (40, 60), sides: 0, bottom: (DocxStyles.Ink, 12)));
            }

            table.Append(header);
            foreach (var row in servers.Rows)
            {
                if (row is ExportGroupRow group)
                {
                    var paragraph = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(group.Label.ToUpperInvariant(), Props(font: _head, size: 17, bold: true)));
                    if (group.Note is { } note)
                    {
                        paragraph.Append(Text("   " + note, Props(size: 17, color: DocxStyles.Steel)));
                    }

                    table.Append(new TableRow(Cell(widths.Sum(), [paragraph], span: widths.Length, margins: (80, 40), sides: 0)));
                }
                else if (row is ExportDataRow data)
                {
                    var line = new TableRow();
                    for (var c = 0; c < servers.Columns.Count; c++)
                    {
                        line.Append(Cell(widths[c], [Inline(c < data.Cells.Count ? data.Cells[c] : [], 17)], margins: (40, 40), sides: 0));
                    }

                    table.Append(line);
                }
            }

            return table;
        }

        /// <summary>A problem: its KB plate, title and record, then its fix.</summary>
        private Paragraph[] Problem(OnCallProblem problem)
        {
            var digits = problem.Number.StartsWith("KB-", StringComparison.Ordinal) ? problem.Number[3..] : problem.Number;
            var title = new Paragraph(
                new ParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = "100", After = "20" }),
                Text(" KB ", Props(font: _head, size: 14, bold: true, color: White, fill: _accent)),
                Text($" {digits} ", Props(font: Mono, size: 15, bold: true, border: true)),
                Text("   " + problem.Title, Props(size: 19, bold: true)),
                Text($"   {problem.RecordName} · {ExportText.Day(problem.CreatedAt)}", Props(size: 16, color: DocxStyles.Steel)));
            var fix = Inline(problem.Fix, 18);
            fix.ParagraphProperties = new ParagraphProperties(
                new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 4, Color = DocxStyles.Hair }),
                new SpacingBetweenLines { After = "60" },
                new Indentation { Left = "880" });
            fix.InsertAfter(Text("FIX  ", Props(font: _head, size: 16, bold: true, color: DocxStyles.Steel)), fix.ParagraphProperties);
            return [title, fix];
        }

        // ---------------------------------------------------------------- text

        private static Paragraph Para(params OpenXmlElement[] runs) =>
            new([new ParagraphProperties(new SpacingBetweenLines { After = "20" }), .. runs]);

        private static Paragraph SmallPara(string text) =>
            new(new ParagraphProperties(new SpacingBetweenLines { After = "60" }), Text(text, Props(size: 17, color: DocxStyles.Steel)));

        /// <summary>"and 3 more in VITALS", or an empty paragraph (left out of boxes) when nothing was cut.</summary>
        private static Paragraph More(int count) => count > 0 ? SmallPara(OnCallPage.More(count)) : new Paragraph();

        private Paragraph Label(string text) =>
            new(new ParagraphProperties(new KeepNext(), new SpacingBetweenLines { After = "40" }), Text(text.ToUpperInvariant(), Props(font: _head, size: 17, bold: true)));

        private static Paragraph Gap() =>
            new(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0", Line = "120", LineRule = LineSpacingRuleValues.Exact }));

        /// <summary>Runs as Word text: code and data in Martian Mono (code shaded), links to checked addresses only.</summary>
        private Paragraph Inline(IReadOnlyList<ExportInline> inlines, int size)
        {
            var paragraph = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case TextRun run:
                        var mono = (run.Style & (TextStyle.Mono | TextStyle.Code)) != 0;
                        var properties = Props(font: mono ? Mono : null, size: mono ? size - 2 : size, bold: (run.Style & TextStyle.Bold) != 0 ? true : null, color: (run.Style & TextStyle.Muted) != 0 ? DocxStyles.Steel : null, fill: (run.Style & TextStyle.Code) != 0 ? DocxStyles.CodeBackground : null);
                        paragraph.Append(Text(run.Text, properties));
                        break;
                    case LinkRun link:
                        paragraph.Append(LinkRun(link.Href, link.Text, Props(font: (link.Style & TextStyle.Mono) != 0 ? Mono : null, size: size)));
                        break;
                    case LineBreak:
                        paragraph.Append(new Run(new Break()));
                        break;
                }
            }

            return paragraph;
        }

        /// <summary>A link (an external relationship) when the address is http, https or mailto; else its text.</summary>
        private OpenXmlElement LinkRun(string href, string text, RunProperties properties)
        {
            if (ExportValues.SafeHref(href) is not { } safe)
            {
                return Text(text, properties);
            }

            var relationship = main.AddHyperlinkRelationship(new Uri(safe, UriKind.Absolute), isExternal: true);
            properties.RunStyle = new RunStyle { Val = "Hyperlink" };
            return new Hyperlink(Text(text, properties)) { Id = relationship.Id, History = true };
        }

        private static TableBorders Borders(string color, uint size) => new(
            new TopBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color },
            new LeftBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color },
            new BottomBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color },
            new RightBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color });
    }
}
~~~~

In `src/Vitals.Export/Word/DocxRenderer.cs`, replace:

~~~~csharp
    /// <summary>One export's document. Sizes are twips (twentieths of a point) and half-points, as WordprocessingML has them.</summary>
    private sealed class Writer
    {
~~~~

with:

~~~~csharp
    /// <summary>One export's document. Sizes are twips (twentieths of a point) and half-points, as WordprocessingML has them.</summary>
    internal sealed class Writer
    {
~~~~

and replace:

~~~~csharp
        /// <summary>Run properties in schema order: font, bold, caps, colour, size, border, shading.</summary>
        private static RunProperties Props(string? font = null, int? size = null, bool? bold = null, bool caps = false, string? color = null, string? fill = null, bool border = false)
        {
~~~~

with:

~~~~csharp
        /// <summary>Run properties in schema order: font, bold, caps, colour, size, border, shading.</summary>
        internal static RunProperties Props(string? font = null, int? size = null, bool? bold = null, bool caps = false, string? color = null, string? fill = null, bool border = false)
        {
~~~~

and replace:

~~~~csharp
        /// <summary>A run of text, kept as written: XML can't hold control characters, so they are dropped.</summary>
        private static Run Text(string text, RunProperties? properties = null)
        {
~~~~

with:

~~~~csharp
        /// <summary>A run of text, kept as written: XML can't hold control characters, so they are dropped.</summary>
        internal static Run Text(string text, RunProperties? properties = null)
        {
~~~~

and replace:

~~~~csharp
        /// <summary>A table of fixed column widths, in twips, in a style of the file's.</summary>
        private static Table NewTable(string? style, int[] widths)
        {
~~~~

with:

~~~~csharp
        /// <summary>A table of fixed column widths, in twips, in a style of the file's.</summary>
        internal static Table NewTable(string? style, int[] widths)
        {
~~~~

and replace:

~~~~csharp

        private static TableCell Cell(
            int width,
~~~~

with:

~~~~csharp

        internal static TableCell Cell(
            int width,
~~~~

and replace:

~~~~csharp

        private static int Twips(double mm) => (int)Math.Round(mm * 1440 / 25.4);
    }
~~~~

with:

~~~~csharp

        internal static int Twips(double mm) => (int)Math.Round(mm * 1440 / 25.4);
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
Passed!  - Failed:     0, Passed:   180, Skipped:     0, Total:   180
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
Passed!  - Failed:     0, Passed:   711, Skipped:     0, Total:   711
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add src/Vitals.Export/OnCall/OnCallRenderer.cs src/Vitals.Export/OnCall/OnCallWord.cs src/Vitals.Export/Word/DocxRenderer.cs
git add tests/Vitals.Export.Tests/OnCallWordTests.cs
git commit -q -F - <<'EOF'
feat(export): the on-call summary as a Word document

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 9: `POST records/{id}/export/on-call`

Decision 36. The endpoint for everyone who can read: the format, any other member a 400 at its name, the file in
the stored theme, audited, sent never cached. It shares how a file is made and sent with the record export. The
client's types are regenerated.

**Files:**
- Create: `tests/Vitals.Api.Tests/OnCallEndpointsTests.cs`
- Modify: `client/src/app/api/schema.d.ts`, `src/Vitals.Api/Contracts/ExportContracts.cs`, `src/Vitals.Api/Endpoints/ExportEndpoints.cs`, `src/Vitals.Api/Program.cs`, `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`

- [ ] **Step 1: Write the failing tests**

In `tests/Vitals.Api.Tests/EndpointProtectionTests.cs`, replace:

~~~~csharp
        { "POST api/v1/records/{id:guid}/export", Policies.CanRead },
        { "GET api/v1/exports/schema/v1", Policies.CanRead },
~~~~

with:

~~~~csharp
        { "POST api/v1/records/{id:guid}/export", Policies.CanRead },
        { "POST api/v1/records/{id:guid}/export/on-call", Policies.CanRead },
        { "GET api/v1/exports/schema/v1", Policies.CanRead },
~~~~

Create `tests/Vitals.Api.Tests/OnCallEndpointsTests.cs`:

~~~~csharp
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export;
using Vitals.Export.OnCall;

namespace Vitals.Api.Tests;

/// <summary>POST records/{id}/export/on-call (sub-project 3 spec 3c, 4, 5, 6).</summary>
public class OnCallEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>
{
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<HttpResponseMessage> OnCallAsync(ApiSession session, string record, object body) =>
        await session.Client.PostAsJsonAsync($"/api/v1/records/{await samples.IdAsync(record)}/export/on-call", body);

    [Fact]
    public async Task A_reader_downloads_harbor_hrs_on_call_summary_as_one_pdf_page()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await OnCallAsync(reader, SampleData.HarborHr, new { format = "pdf" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("application/pdf", "attachment", $"Harbor-HR-on-call-{Today}.pdf"), (response.Content.Headers.ContentType!.MediaType, response.Content.Headers.ContentDisposition!.DispositionType, response.Content.Headers.ContentDisposition.FileNameStar));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(1, pdf.NumberOfPages);
        Assert.Contains("WHO TO CALL", string.Join(" ", pdf.GetPage(1).GetWords().Select(w => w.Text)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("html", "text/html", "html")]
    [InlineData("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "docx")]
    [InlineData("MD", "text/markdown", "md")]
    public async Task It_comes_as_html_word_and_markdown_too(string format, string contentType, string extension)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await OnCallAsync(reader, SampleData.SqlClus01, new { format });

        Assert.Equal((contentType, $"SQLCLUS01-on-call-{Today}.{extension}"), (response.Content.Headers.ContentType!.MediaType, response.Content.Headers.ContentDisposition!.FileNameStar));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"format":"json"}""")]
    [InlineData("""{"format":"rtf"}""")]
    public async Task Json_or_a_missing_or_unknown_format_is_a_400_at_format(string body)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export/on-call", RecordApi.RawJson(body));

        Assert.Equal(["Choose a format: html, pdf, docx, md."], (await response.ErrorsAsync())["format"]);
    }

    [Fact]
    public async Task An_unknown_option_is_a_400_at_its_name_and_an_unknown_record_a_404()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var option = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export/on-call", RecordApi.RawJson("""{"format":"pdf","includeSensitive":true}"""));
        var missing = await reader.Client.PostAsJsonAsync($"/api/v1/records/{Guid.CreateVersion7()}/export/on-call", new { format = "pdf" });

        Assert.Equal([ExportEndpoints.OnCallUnknownOptionMessage], (await option.ErrorsAsync())["includeSensitive"]);
        Assert.Equal("This system or component does not exist.", await missing.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("md")]
    public async Task No_secret_value_reaches_an_on_call_summary(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await OnCallAsync(admin, SampleData.PayrollExportFeed, new { format });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        List<string> texts = format switch
        {
            "docx" => [.. new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd())],
            "pdf" => [.. PdfDocument.Open(bytes).GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))],
            _ => [Encoding.UTF8.GetString(bytes)],
        };
        Assert.All(texts, text => Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("svc_harbor_sftp", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_summary_is_in_the_audit_log_and_made_in_the_stored_theme()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var version = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/export-theme"))!["version"]!.GetValue<long>();
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", new { organizationName = "Riverton County IT", accent = "#1D4E89", headingFont = "Barlow Condensed", bodyFont = "Public Sans", paper = "a4", expectedVersion = version });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var database = await samples.IdAsync(SampleData.PayrollDatabase);

        var html = await (await OnCallAsync(admin, SampleData.PayrollDatabase, new { format = "html" })).Content.ReadAsStringAsync();

        Assert.Contains("<span class=\"d-org__name\">Riverton County IT</span>", html, StringComparison.Ordinal);
        Assert.Contains("--d-accent: #1D4E89;", html, StringComparison.Ordinal);
        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={database}"))!["items"]!.AsArray();
        var exported = Assert.Single(events)!;
        Assert.Equal(("Component", "export"), (exported["entityType"]!.GetValue<string>(), exported["action"]!.GetValue<string>()));
        Assert.Equal($$"""{"summary":"on-call","format":"html","fileName":"Payroll-database-on-call-{{Today}}.html"}""", exported["changes"]!.ToJsonString());
    }

    [Fact]
    public async Task It_needs_the_antiforgery_token()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        reader.SendXsrfHeader = false;

        var response = await OnCallAsync(reader, SampleData.HarborHr, new { format = "pdf" });

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task A_summary_that_cannot_be_made_says_to_try_again_and_is_not_audited()
    {
        using var failing = samples.Seeded.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IOnCallRenderer, FailingRenderer>()));
        var reader = await ApiSession.WithRoleAsync(failing, Roles.Reader);
        var admin = await ApiSession.AdminAsync(failing);
        var permit = await SampleDataFactory.IdAsync(failing, SampleData.PermitPortal);

        var response = await reader.Client.PostAsJsonAsync($"/api/v1/records/{permit}/export/on-call", new { format = "html" });

        Assert.Equal(ExportEndpoints.RenderFailedTitle, await response.ProblemTitleAsync(HttpStatusCode.InternalServerError));
        Assert.Empty((await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={permit}"))!["items"]!.AsArray());
    }

    private sealed class FailingRenderer : IOnCallRenderer
    {
        public RenderedExport Render(OnCallSummary summary, ExportTheme theme) => throw new InvalidOperationException("The renderer broke.");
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
error CS0117: 'ExportEndpoints' does not contain a definition for 'OnCallUnknownOptionMessage' 
~~~~

- [ ] **Step 3: The request, the endpoint and the renderer's registration**

In `src/Vitals.Api/Contracts/ExportContracts.cs`, replace:

~~~~csharp
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}
~~~~

with:

~~~~csharp
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}

/// <summary>Which file of a record's on-call summary to make (sub-project 3 spec 3c, 4).</summary>
public sealed record OnCallExportRequest
{
    /// <summary>html, pdf, docx or md (an on-call summary has no JSON).</summary>
    public string? Format { get; init; }

    /// <summary>Members this version doesn't know: each is refused, at its name, rather than ignored.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; init; }
}
~~~~

In `src/Vitals.Api/Endpoints/ExportEndpoints.cs`, replace:

~~~~csharp
using Vitals.Export.Json;

~~~~

with:

~~~~csharp
using Vitals.Export.Json;
using Vitals.Export.OnCall;

~~~~

and replace:

~~~~csharp
/// <summary>
/// Exports (sub-project 3 spec 4). Anyone who can read a record can export it. An export is made on demand from the
/// record as it is now, in the stored export theme, sent as an attachment with a safe name, never cached and never
/// stored; an <c>Export</c> audit event records who exported what, how. It is a POST, so it passes the antiforgery
/// check and shares the rate limit of changes. A file that can't be made is logged and answered with a 500 whose title
/// says to try again.
/// </summary>
~~~~

with:

~~~~csharp
/// <summary>
/// Exports (sub-project 3 spec 4). Anyone who can read a record can export it, or its on-call summary. An export is
/// made on demand from the record as it is now, in the stored export theme, sent as an attachment with a safe name,
/// never cached and never stored; an <c>Export</c> audit event records who exported what, how. It is a POST, so it
/// passes the antiforgery check and shares the rate limit of changes. A file that can't be made is logged and answered
/// with a 500 whose title says to try again.
/// </summary>
~~~~

and replace:

~~~~csharp
    public const string UnknownOptionMessage = "This isn't an export option. Use format, includeComponents, includeKnowledge, includeAttachments or includeSensitive.";

~~~~

with:

~~~~csharp
    public const string UnknownOptionMessage = "This isn't an export option. Use format, includeComponents, includeKnowledge, includeAttachments or includeSensitive.";

    public const string OnCallUnknownOptionMessage = "This isn't an on-call summary option. Use format.";

~~~~

and replace:

~~~~csharp
                var theme = ExportThemeEndpoints.ForRendering(await themes.LoadAsync(cancellationToken));
                RenderedExport file;
                try
                {
                    file = renderer.Render(built.Value, theme);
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
~~~~

with:

~~~~csharp
                var theme = ExportThemeEndpoints.ForRendering(await themes.LoadAsync(cancellationToken));
                return await SendAsync(() => renderer.Render(built.Value, theme), name => builder.AuditAsync(built.Value, name, cancellationToken), logs, "export", options.Format, id, response);
            })
~~~~

and replace:

~~~~csharp

        api.MapGet("/exports/schema/v1", () => TypedResults.Text(JsonExporter.Schema, SchemaContentType))
~~~~

with:

~~~~csharp

        api.MapPost("/records/{id:guid}/export/on-call", async (Guid id, OnCallExportRequest request, OnCallBuilder builder, ExportThemeService themes, IOnCallRenderer renderer, ILoggerFactory logs, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, OnCallUnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is not { } chosen || !OnCallRenderer.Formats.Contains(chosen))
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", OnCallRenderer.Formats.Select(ExportFormats.Name))}."));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                var built = await builder.BuildAsync(id, format!.Value, cancellationToken);
                if (!built.IsOk)
                {
                    return ApiResults.Problem(built);
                }

                var theme = ExportThemeEndpoints.ForRendering(await themes.LoadAsync(cancellationToken));
                return await SendAsync(() => renderer.Render(built.Value, theme), name => builder.AuditAsync(built.Value, name, cancellationToken), logs, "on-call summary", format.Value, id, response);
            })
            .WithTags("Exports")
            .Produces<Stream>(StatusCodes.Status200OK, "text/html", "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "text/markdown")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .WithName("ExportOnCallSummary")
            .WithSummary("Exports a system's or component's on-call summary, one printed page: who to call, the production URL and servers, the three newest problems with their fixes, what expires within 30 days, and for a database server or database where to connect and who needs it. html, pdf, docx or md. Lists are cut to fit the page (\"and N more in VITALS\"); no secret details beyond the names and dates of what expires. The file is an attachment, never cached; the export is recorded in the audit log.");

        api.MapGet("/exports/schema/v1", () => TypedResults.Text(JsonExporter.Schema, SchemaContentType))
~~~~

and replace:

~~~~csharp
    }
}
~~~~

with:

~~~~csharp
    }

    /// <summary>
    /// Makes the file and sends it, for both exports: a file that can't be made is logged and answered with a 500 whose
    /// title says to try again, and isn't audited; a file that is made is audited, then sent as an attachment that no
    /// browser or proxy keeps a copy of (it was made for the person who asked, from the record as it is now).
    /// </summary>
    private static async Task<IResult> SendAsync(Func<RenderedExport> render, Func<string, Task> audit, ILoggerFactory logs, string what, ExportFormat format, Guid id, HttpResponse response)
    {
        RenderedExport file;
        try
        {
            file = render();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logs.CreateLogger(typeof(ExportEndpoints).FullName!).LogError(ex, "The {Format} {Export} of record {RecordId} could not be made.", ExportFormats.Name(format), what, id);
            return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError, title: RenderFailedTitle);
        }

        await audit(file.FileName);
        response.Headers.CacheControl = "no-store";
        response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        return TypedResults.File(file.Content, file.ContentType, file.FileName);
    }
}
~~~~

In `src/Vitals.Api/Program.cs`, replace:

~~~~csharp
using Vitals.Export;

~~~~

with:

~~~~csharp
using Vitals.Export;
using Vitals.Export.OnCall;

~~~~

and replace:

~~~~csharp
builder.Services.AddSingleton<IExportRenderer, ExportRenderer>();

~~~~

with:

~~~~csharp
builder.Services.AddSingleton<IExportRenderer, ExportRenderer>();
builder.Services.AddSingleton<IOnCallRenderer, OnCallRenderer>();

~~~~

- [ ] **Step 4: Regenerate the client's types**

Run:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
(cd client && npm run generate:api > /dev/null && npm run check:api 2>&1 | tail -1)
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
src/app/api/schema.d.ts matches the API.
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
Passed!  - Failed:     0, Passed:   180, Skipped:     0, Total:   180
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
Passed!  - Failed:     0, Passed:   727, Skipped:     0, Total:   727
~~~~

- [ ] **Step 6: Commit**

Commit:

~~~~bash
git add client/src/app/api/schema.d.ts src/Vitals.Api/Contracts/ExportContracts.cs src/Vitals.Api/Endpoints/ExportEndpoints.cs src/Vitals.Api/Program.cs
git add tests/Vitals.Api.Tests/EndpointProtectionTests.cs tests/Vitals.Api.Tests/OnCallEndpointsTests.cs
git commit -q -F - <<'EOF'
feat(api): exports a record's on-call summary as HTML, PDF, Word or Markdown

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 10: "Export on-call summary" on the on-call panel

Decision 36. `ExportService.onCall` posts the format; the on-call panel's button opens the sample's menu of four
formats (HTML, PDF, Word, Markdown), downloads the file, names it in a toast and gives the focus back.

**Files:**
- Modify: `client/src/app/records/export.service.spec.ts`, `client/src/app/records/export.service.ts`, `client/src/app/records/on-call.spec.ts`, `client/src/app/records/on-call.ts`, `client/src/styles/exports.css`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/records/export.service.spec.ts`, replace:

~~~~typescript
    http.verify();
  });
});
~~~~

with:

~~~~typescript
    http.verify();
  });

  it('posts the format of an on-call summary to its own address', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    let file: ExportedFile | undefined;

    TestBed.inject(ExportService).onCall('r-1', 'docx', 'Harbor-HR-on-call-2026-10-06.docx').subscribe((f) => (file = f));

    const request = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export/on-call' });
    expect(request.request.body).toEqual({ format: 'docx' });
    request.flush(new Blob(['docx']));

    expect(file?.fileName).toBe('Harbor-HR-on-call-2026-10-06.docx');
    http.verify();
  });
});
~~~~

In `client/src/app/records/on-call.spec.ts`, replace:

~~~~typescript
import { TestBed } from '@angular/core/testing';
~~~~

with:

~~~~typescript
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
~~~~

and replace:

~~~~typescript
import { CLOCK } from '../shared/dates';
import { words } from '../testing';
import { OnCall } from './on-call';
import { HARBOR_ENTRIES, feed, harbor } from './testing';

describe('OnCall', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') }] }));

~~~~

with:

~~~~typescript
import { CLOCK } from '../shared/dates';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { Downloads, type ExportedFile, onCallFileName } from './export.service';
import { OnCall } from './on-call';
import { HARBOR_ENTRIES, HARBOR_ID, feed, harbor } from './testing';

describe('OnCall', () => {
  let saved: ExportedFile[];
  let toasts: string[];

  beforeEach(() => {
    saved = [];
    toasts = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
        // As in a browser, handing over the file clicks a link: a click outside the menu.
        { provide: Downloads, useValue: { save: (file: ExportedFile) => (saved.push(file), document.body.click()) } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
      ],
    });
  });

~~~~

and replace:

~~~~typescript
  });
});
~~~~

with:

~~~~typescript
  });

  describe('Export on-call summary', () => {
    it('opens a menu of four formats, the first focused, and says what the summary holds', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      const button = page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!;
      expect(button.getAttribute('aria-haspopup')).toBe('menu');
      expect(button.getAttribute('aria-expanded')).toBe('false');

      button.click();
      await fixture.whenStable();

      expect(button.getAttribute('aria-expanded')).toBe('true');
      const menu = page.querySelector('[role="menu"]')!;
      expect(menu.getAttribute('aria-labelledby')).toBe('oc-menu-k');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => words(item))).toEqual([
        'html HTML Opens in any browser, offline .html',
        'pdf PDF One printed page, for the binder .pdf',
        'docx Word One page you can edit .docx',
        'md Markdown For a wiki or a runbook repository .md',
      ]);
      expect(words(page.querySelector('.xmenu__foot'))).toBe('No secret details: only the names and dates in Watch. The export is logged.');
      expect(document.activeElement?.textContent).toContain('HTML');
    });

    it('downloads the chosen format, closes and says so', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!.click();
      await fixture.whenStable();
      const pdf = page.querySelectorAll<HTMLButtonElement>('[role="menuitem"]')[1]!;

      pdf.click();
      await fixture.whenStable();
      expect(pdf.getAttribute('aria-disabled')).toBe('true');
      expect(words(pdf.querySelector('.xmenu__end'))).toBe('Preparing');
      const request = TestBed.inject(HttpTestingController).expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/export/on-call` });
      expect(request.request.body).toEqual({ format: 'pdf' });
      request.flush(new Blob(['%PDF']), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''Harbor-HR-on-call-2026-10-03.pdf" } });
      await fixture.whenStable();

      expect(saved.map((f) => f.fileName)).toEqual(['Harbor-HR-on-call-2026-10-03.pdf']);
      expect(toasts).toEqual(['Downloaded Harbor-HR-on-call-2026-10-03.pdf.']);
      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(page.querySelector('.oncall__foot .btn'));
    });

    it('moves through the formats with the arrow keys and closes on Escape', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      const button = page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!;
      button.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }));
      await fixture.whenStable();
      expect(document.activeElement?.textContent).toContain('Markdown');

      const menu = page.querySelector('[role="menu"]')!;
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(document.activeElement?.textContent).toContain('HTML');
      menu.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await fixture.whenStable();

      expect(page.querySelector('[role="menu"]')).toBeNull();
      expect(document.activeElement).toBe(button);
    });

    it('says when the summary could not be made', async () => {
      const fixture = TestBed.createComponent(OnCall);
      fixture.componentRef.setInput('record', harbor());
      fixture.componentRef.setInput('entries', HARBOR_ENTRIES);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.oncall__foot .btn')!.click();
      await fixture.whenStable();

      page.querySelector<HTMLButtonElement>('[role="menuitem"]')!.click();
      TestBed.inject(HttpTestingController).expectOne({ method: 'POST' }).flush(new Blob(['{}']), { status: 500, statusText: 'Server Error' });
      await fixture.whenStable();

      expect(saved).toEqual([]);
      expect(toasts).toEqual(['The on-call summary couldn’t be made. Try again; if it fails again, try another format.']);
    });

    it('names the file as the API does', () => {
      expect(onCallFileName('Harbor HR', '2026-10-03', 'docx')).toBe('Harbor-HR-on-call-2026-10-03.docx');
      expect(onCallFileName('日本語', '2026-10-03', 'md')).toBe('export-on-call-2026-10-03.md');
    });
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include src/app/records/export.service.spec.ts --include src/app/records/on-call.spec.ts 2>&1 | grep -oE "TS[0-9]+: [^\[]+|Tests +[0-9]+ (failed|passed).*" | sort -u | head -4)
~~~~

Expected:

~~~~text
TS2305: Module '"./export.service"' has no exported member 'onCallFileName'. 
TS2339: Property 'onCall' does not exist on type 'ExportService'. 
TS7006: Parameter 'f' implicitly has an 'any' type. 
~~~~

- [ ] **Step 3: The service call, the menu and its styles**

In `client/src/app/records/export.service.ts`, replace:

~~~~typescript
export type ExportFormat = 'html' | 'pdf' | 'docx' | 'md' | 'json';

~~~~

with:

~~~~typescript
export type ExportFormat = 'html' | 'pdf' | 'docx' | 'md' | 'json';

/** The formats of an on-call summary: every one but JSON. */
export type OnCallFormat = Exclude<ExportFormat, 'json'>;

~~~~

and replace:

~~~~typescript
  return `${exportStem(recordName, day)}.${extension}`;
}
~~~~

with:

~~~~typescript
  return `${exportStem(recordName, day)}.${extension}`;
}

/** The name the API gives an on-call summary: "Harbor-HR-on-call-2026-10-06.pdf". */
export function onCallFileName(recordName: string, day: string, extension: string): string {
  return `${exportStem(recordName, day).slice(0, -day.length - 1)}-on-call-${day}.${extension}`;
}
~~~~

and replace:

~~~~typescript
/**
 * `POST records/{id}/export` (sub-project 3 spec 4). The file comes back as a blob through HttpClient, so the
 * antiforgery header goes with it and a refusal can be shown; unsubscribing stops it. Each call is one request.
 */
~~~~

with:

~~~~typescript
/**
 * `POST records/{id}/export` and `POST records/{id}/export/on-call` (sub-project 3 spec 4). The file comes back as a
 * blob through HttpClient, so the antiforgery header goes with it and a refusal can be shown; unsubscribing stops it.
 * Each call is one request.
 */
~~~~

and replace:

~~~~typescript
  export(recordId: string, request: ExportRequest, fallbackName: string): Observable<ExportedFile> {
    return this.http
      .post(`${apiBase}/records/${encodeURIComponent(recordId)}/export`, request, { observe: 'response', responseType: 'blob' })
      .pipe(map((response: HttpResponse<Blob>) => ({ fileName: fileNameOf(response.headers.get('Content-Disposition')) ?? fallbackName, blob: response.body ?? new Blob() })));
~~~~

with:

~~~~typescript
  export(recordId: string, request: ExportRequest, fallbackName: string): Observable<ExportedFile> {
    return this.file(`${apiBase}/records/${encodeURIComponent(recordId)}/export`, request, fallbackName);
  }

  /** `POST records/{id}/export/on-call`: the record's on-call summary, one printed page (sub-project 3 spec 3c). */
  onCall(recordId: string, format: OnCallFormat, fallbackName: string): Observable<ExportedFile> {
    return this.file(`${apiBase}/records/${encodeURIComponent(recordId)}/export/on-call`, { format }, fallbackName);
  }

  private file(url: string, body: unknown, fallbackName: string): Observable<ExportedFile> {
    return this.http
      .post(url, body, { observe: 'response', responseType: 'blob' })
      .pipe(map((response: HttpResponse<Blob>) => ({ fileName: fileNameOf(response.headers.get('Content-Disposition')) ?? fallbackName, blob: response.body ?? new Blob() })));
~~~~

In `client/src/app/records/on-call.ts`, replace:

~~~~typescript
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
~~~~

with:

~~~~typescript
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Subscription } from 'rxjs';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
~~~~

and replace:

~~~~typescript
import { CopyButton } from '../shared/copy-button';
import { CLOCK, daysFrom, formatShortDay, severityOf } from '../shared/dates';
import { type NeedingSystem, throughText } from './databases';
import { entryAnchor } from './knowledge-entries';
import { WATCH_DAYS } from './record-plate';

~~~~

with:

~~~~typescript
import { CopyButton } from '../shared/copy-button';
import { CLOCK, daysFrom, formatShortDay, isoDay, severityOf } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { type NeedingSystem, throughText } from './databases';
import { Downloads, ExportService, type OnCallFormat, onCallFileName } from './export.service';
import { entryAnchor } from './knowledge-entries';
import { WATCH_DAYS } from './record-plate';

/** The on-call summary's formats, as its menu offers them (the approved sample's on-call menu). */
export const ON_CALL_FORMATS: readonly { readonly value: OnCallFormat; readonly label: string; readonly good: string }[] = [
  { value: 'html', label: 'HTML', good: 'Opens in any browser, offline' },
  { value: 'pdf', label: 'PDF', good: 'One printed page, for the binder' },
  { value: 'docx', label: 'Word', good: 'One page you can edit' },
  { value: 'md', label: 'Markdown', good: 'For a wiki or a runbook repository' },
];

~~~~

and replace:

~~~~typescript
 * A database server's and a database's pages add where to connect, the systems that need them (spec 2 section 9,
 * from the databases' reverse links) and, for a database, its restore procedure.
 */
@Component({
  selector: 'app-on-call',
  imports: [CopyButton, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
~~~~

with:

~~~~typescript
 * A database server's and a database's pages add where to connect, the systems that need them (spec 2 section 9,
 * from the databases' reverse links) and, for a database, its restore procedure. "Export on-call summary" (sub-project
 * 3 spec 3c) opens a menu of formats; choosing one downloads the summary, one printed page, made by the API.
 */
@Component({
  selector: 'app-on-call',
  imports: [CopyButton, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'clickedOutside($event)' },
  template: `
~~~~

and replace:

~~~~typescript
      </div>
    </aside>
~~~~

with:

~~~~typescript
      </div>
      <div class="oncall__foot" #foot>
        <button
          class="btn btn--sm"
          type="button"
          #menuButton
          aria-haspopup="menu"
          aria-controls="oc-menu"
          [attr.aria-expanded]="menuOpen()"
          (click)="toggleMenu()"
          (keydown)="buttonKey($event)"
        >
          <span class="oncall__xbtn"><app-icon name="export" size="xs" />Export on-call summary</span><app-icon name="down" size="xs" />
        </button>
        @if (menuOpen()) {
          <div class="xmenu" id="oc-menu">
            <div class="xmenu__head">
              <strong id="oc-menu-k">On-call summary</strong>
              <span>One page: who to call, URLs, the three newest problems, what expires within 30 days.</span>
            </div>
            <ul role="menu" tabindex="-1" aria-labelledby="oc-menu-k" (keydown)="menuKey($event)">
              @for (format of formats; track format.value) {
                <li role="none">
                  <button type="button" role="menuitem" tabindex="-1" [attr.aria-disabled]="preparing() ? 'true' : null" (click)="download(format.value)">
                    <span class="ftype" aria-hidden="true">{{ format.value }}</span>
                    <span class="xmenu__name">{{ format.label }}</span>
                    <span class="xmenu__good">{{ format.good }}</span>
                    <span class="xmenu__end">
                      @if (preparing() === format.value) {
                        <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span class="sr-only">Preparing</span>
                      } @else {
                        .{{ format.value }}
                      }
                    </span>
                  </button>
                </li>
              }
            </ul>
            <p class="xmenu__foot"><app-icon name="lock" size="xs" />No secret details: only the names and dates in Watch. The export is logged.</p>
          </div>
        }
      </div>
    </aside>
~~~~

and replace:

~~~~typescript
  private readonly now = inject(CLOCK);

~~~~

with:

~~~~typescript
  private readonly now = inject(CLOCK);
  private readonly exports = inject(ExportService);
  private readonly downloads = inject(Downloads);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly foot = viewChild.required<ElementRef<HTMLElement>>('foot');
  private readonly menuButton = viewChild.required<ElementRef<HTMLButtonElement>>('menuButton');
  private running: Subscription | null = null;

  protected readonly formats = ON_CALL_FORMATS;
  protected readonly menuOpen = signal(false);

  /** The format being made, while it is. */
  protected readonly preparing = signal<OnCallFormat | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.running?.unsubscribe());
  }

~~~~

and replace:

~~~~typescript
  }
}
~~~~

with:

~~~~typescript
  }

  protected toggleMenu(): void {
    if (this.menuOpen()) {
      this.closeMenu(false);
    } else {
      this.openMenu('first');
    }
  }

  private openMenu(focus: 'first' | 'last'): void {
    this.menuOpen.set(true);
    afterNextRender(() => (focus === 'first' ? this.items()[0] : this.items().at(-1))?.focus({ preventScroll: true }), { injector: this.injector });
  }

  /** Closes the menu; `back` returns the focus to its button. */
  private closeMenu(back: boolean): void {
    if (!this.menuOpen()) {
      return;
    }

    this.menuOpen.set(false);
    if (back) {
      this.menuButton().nativeElement.focus();
    }
  }

  protected buttonKey(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      this.openMenu(event.key === 'ArrowDown' ? 'first' : 'last');
    }
  }

  /** Arrow keys, Home and End move through the formats; Escape closes and goes back to the button; Tab closes. */
  protected menuKey(event: KeyboardEvent): void {
    const items = this.items();
    const at = items.indexOf(this.foot().nativeElement.ownerDocument.activeElement as HTMLElement);
    const move = { ArrowDown: at + 1, ArrowUp: at - 1 + items.length, Home: 0, End: items.length - 1 }[event.key];
    if (move !== undefined) {
      event.preventDefault();
      items[move % items.length]?.focus();
    } else if (event.key === 'Escape') {
      event.preventDefault();
      this.closeMenu(true);
    } else if (event.key === 'Tab') {
      this.closeMenu(false);
    }
  }

  protected clickedOutside(event: MouseEvent): void {
    if (this.menuOpen() && !this.foot().nativeElement.contains(event.target as Node)) {
      this.closeMenu(false);
    }
  }

  /** Makes the summary in this format and hands it to the browser; the menu closes and a toast says what happened. */
  protected download(format: OnCallFormat): void {
    if (this.preparing()) {
      return;
    }

    const record = this.record();
    this.preparing.set(format);
    this.running = this.exports.onCall(record.id, format, onCallFileName(record.name, isoDay(this.now()), format)).subscribe({
      next: (file) => {
        this.running = null;
        this.preparing.set(null);
        // Closed first: handing the file to the browser clicks a link, which is a click outside the menu.
        this.closeMenu(true);
        this.downloads.save(file);
        this.toasts.show(`Downloaded ${file.fileName}.`);
      },
      error: (error: unknown) => {
        this.running = null;
        this.preparing.set(null);
        this.closeMenu(true);
        this.toasts.show(
          error instanceof HttpErrorResponse && error.status >= 500
            ? 'The on-call summary couldn’t be made. Try again; if it fails again, try another format.'
            : actionFailure(error, 'export this record'),
        );
      },
    });
  }

  private items(): HTMLElement[] {
    return [...this.foot().nativeElement.querySelectorAll<HTMLElement>('[role="menuitem"]')];
  }
}
~~~~

In `client/src/styles/exports.css`, replace:

~~~~css
  .xlabel__strip { border-bottom: var(--line) solid; }
}

~~~~

with:

~~~~css
  .xlabel__strip { border-bottom: var(--line) solid; }
}


/* =====================================================================
   SUB-PROJECT 3c: THE ON-CALL PANEL'S MENU
   From the approved sample export-dialog.html ("ON-CALL PANEL"): "Export
   on-call summary" at the panel's foot opens a small menu of formats.
   ===================================================================== */
.oncall { overflow: visible; max-height: none; }
.oncall__head { border-radius: var(--r-1) var(--r-1) 0 0; }
.oncall__foot { position: relative; padding: var(--s-3) var(--s-4); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); border-radius: 0 0 var(--r-1) var(--r-1); }
.oncall__foot > .btn { width: 100%; justify-content: space-between; }
.oncall__xbtn { display: inline-flex; align-items: center; gap: var(--s-1); }
.oncall__foot > .btn .ico:last-child { transition: transform var(--dur) var(--ease); }
.oncall__foot > .btn[aria-expanded="true"] .ico:last-child { transform: rotate(180deg); }
.xmenu {
  position: absolute; right: var(--s-4); bottom: calc(100% - var(--s-2)); z-index: 30; width: var(--xmenu-w); max-width: calc(100vw - var(--s-6));
  background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-pop);
  animation: pop var(--dur-slow) var(--ease);
}
.xmenu__head { padding: var(--s-2) var(--s-3); background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1) var(--r-1) 0 0; }
.xmenu__head strong { display: block; font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
.xmenu__head span { display: block; font-size: var(--fs-xs); color: var(--c-on-block-dim); line-height: 1.4; }
.xmenu ul { padding: var(--s-1); }
.xmenu [role="menuitem"] {
  display: grid; grid-template-columns: var(--cls-md) minmax(0, 1fr) auto; gap: var(--s-0) var(--s-3); align-items: center; width: 100%;
  padding: var(--s-2); border: 0; border-radius: var(--r-1); background: transparent; color: var(--c-ink); text-align: left;
}
.xmenu [role="menuitem"] .ftype { grid-row: 1 / span 2; }
.xmenu__name { font-weight: 600; font-size: var(--fs-md); line-height: 1.25; }
.xmenu__good { grid-column: 2; font-size: var(--fs-xs); color: var(--c-steel); }
.xmenu__end { grid-column: 3; grid-row: 1 / span 2; font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); }
.xmenu [role="menuitem"]:hover, .xmenu [role="menuitem"]:focus-visible { background: var(--c-link-soft); }
.xmenu [role="menuitem"]:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
.xmenu [role="menuitem"][aria-disabled="true"] { cursor: progress; }
.xmenu__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-xs); color: var(--c-steel); border-radius: 0 0 var(--r-1) var(--r-1); }
.xmenu__foot .ico { margin-top: var(--s-0); flex: none; }
@media (max-width: 700px) {
  .xmenu { right: 0; left: 0; width: auto; }
}
@media (forced-colors: active) {
  .xmenu__head { border-bottom: var(--line) solid; }
  .xmenu [role="menuitem"]:focus-visible { outline: var(--line-2) solid CanvasText; }
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  625 passed (625)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit:

~~~~bash
git add client/src/app/records/export.service.ts client/src/app/records/on-call.ts client/src/styles/exports.css
git add client/src/app/records/export.service.spec.ts client/src/app/records/on-call.spec.ts
git commit -q -F - <<'EOF'
feat(client): "Export on-call summary" on the on-call panel

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---
### Task 11: Playwright downloads an on-call summary and sees a theme change in an export

Spec 3 §6: an on-call summary in Playwright, the theme changed and used, axe on the theme page in light and dark.
`on-call.spec.ts` downloads Harbor HR's summary as a PDF (one page, its title and link, no secret) and as Markdown from
the on-call panel's menu, and checks the menu with axe. `theme.spec.ts` changes the theme from the account menu (the
organization, a logo made on the spot, Link blue, a footer line, A4), sees the export dialog say "A4 pages" and the
PDF and HTML files carry it, refuses an unreadable accent, protects unsaved changes, and checks the page and the menu
with axe; after each test the default theme is put back through the API, so the specs that follow export in it.

**Files:**
- Create: `client/e2e/on-call.spec.ts`, `client/e2e/theme.spec.ts`

- [ ] **Step 1: The on-call summary**

Create `client/e2e/on-call.spec.ts`:

~~~~typescript
import { readFileSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, expectAccessible, openHarbor, signIn } from './support';

/** Opens Harbor HR's "Export on-call summary" menu. */
async function openOnCallMenu(page: Page) {
  await openHarbor(page);
  await page.locator('.oncall__foot').getByRole('button', { name: 'Export on-call summary' }).click();
  const menu = page.getByRole('menu', { name: 'On-call summary' });
  await expect(menu).toBeVisible();
  // Once it has finished opening (it fades in).
  await page.locator('.xmenu').evaluate((element) => Promise.all(element.getAnimations().map((animation) => animation.finished)));
  return menu;
}

/** A PDF's document title: PDFsharp writes one with non-ASCII text as UTF-16 hex. */
function pdfTitle(pdf: string): string | null {
  const hex = /\/Title<FEFF([0-9A-F\s]+)>/.exec(pdf);
  return hex ? Buffer.from(hex[1]!.replace(/\s/g, ''), 'hex').swap16().toString('utf16le') : (/\/Title\(([^)]*)\)/.exec(pdf)?.[1] ?? null);
}

test('on-call summary: Harbor HR as one PDF page and as Markdown, from the on-call panel', async ({ page }) => {
  await signIn(page);
  const menu = await openOnCallMenu(page);
  await expect(menu.getByRole('menuitem')).toHaveText([/HTML/, /PDF/, /Word/, /Markdown/]);
  await expect(menu.getByRole('menuitem', { name: /HTML/ })).toBeFocused();

  const [pdfDownload] = await Promise.all([page.waitForEvent('download'), menu.getByRole('menuitem', { name: /PDF/ }).click()]);
  expect(pdfDownload.suggestedFilename()).toMatch(/^Harbor-HR-on-call-\d{4}-\d{2}-\d{2}\.pdf$/);
  const pdf = readFileSync((await pdfDownload.path())!).toString('latin1');
  expect(pdf.startsWith('%PDF-')).toBe(true);
  expect(pdf.match(/\/Type\s*\/Page\b/g)).toHaveLength(1);
  expect(pdfTitle(pdf)).toBe('Harbor HR · On-call summary');
  expect(pdf).toContain('/URI(https://harbor.riverton.example/)');
  expect(pdf).not.toContain(SAMPLE_SECRET);
  await expect(page.getByRole('menu', { name: 'On-call summary' })).toBeHidden();
  await expect(page.locator('.oncall__foot').getByRole('button', { name: 'Export on-call summary' })).toBeFocused();
  await expect(page.locator('.toast').filter({ hasText: pdfDownload.suggestedFilename() })).toBeVisible();

  const markdownMenu = await openOnCallMenu(page);
  const [markdown] = await Promise.all([page.waitForEvent('download'), markdownMenu.getByRole('menuitem', { name: /Markdown/ }).click()]);
  expect(markdown.suggestedFilename()).toMatch(/^Harbor-HR-on-call-\d{4}-\d{2}-\d{2}\.md$/);
  const text = readFileSync((await markdown.path())!, 'utf8');
  expect(text).toContain('# Harbor HR\n\n**On call · System** · Class A');
  expect(text).toContain('1. **Dana Whitfield** · System owner · Internal · `x4412`');
  expect(text).toContain('- **KB-0031 Payroll export fails with SFTP timeout** · Payroll export feed');
  expect(text).not.toContain(SAMPLE_SECRET);
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the on-call menu meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    await openOnCallMenu(page);

    await expectAccessible(page);
  });
}
~~~~

- [ ] **Step 2: The export theme**

Create `client/e2e/theme.spec.ts`:

~~~~typescript
import { readFileSync } from 'node:fs';
import { crc32, deflateSync } from 'node:zlib';
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, openHarbor, signIn } from './support';

/** A small PNG logo (a navy block and two bars), made here with Node's zlib. */
function logo(): Buffer {
  const [width, height] = [48, 16];
  const rows = Buffer.alloc((width * 3 + 1) * height);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const navy = x < 16 || ((y === 5 || y === 6 || y === 9 || y === 10) && x >= 20);
      rows.set(navy ? [0x17, 0x40, 0x6e] : [255, 255, 255], y * (width * 3 + 1) + 1 + x * 3);
    }
  }

  const chunk = (type: string, data: Buffer) => {
    const length = Buffer.alloc(4);
    length.writeUInt32BE(data.length);
    const crc = Buffer.alloc(4);
    crc.writeUInt32BE(crc32(Buffer.concat([Buffer.from(type, 'latin1'), data])));
    return Buffer.concat([length, Buffer.from(type, 'latin1'), data, crc]);
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, 2, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', header), chunk('IDAT', deflateSync(rows)), chunk('IEND', Buffer.alloc(0))]);
}

/** Opens the Export theme page from the account menu on the Administrator's name. */
async function openThemePage(page: Page) {
  await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
  await page.getByRole('menuitem', { name: 'Export theme' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Export theme' })).toBeVisible();
  await expect(page.getByLabel('Organization name')).toBeVisible();
}

/**
 * The default theme back, through the API, after each test, even one that failed half way: the specs share one
 * database, and a theme left behind would change the exports of the specs that follow.
 */
test.afterEach(async ({ page }) => {
  if (!page.url().startsWith('http')) {
    return;
  }

  const status = await page.evaluate(async () => {
    const read = await fetch('/api/v1/settings/export-theme');
    if (!read.ok) {
      return read.status;
    }

    const { version } = (await read.json()) as { version: number };
    const xsrf = decodeURIComponent(document.cookie.split('; ').find((c) => c.startsWith('XSRF-TOKEN='))?.split('=')[1] ?? '');
    const response = await fetch('/api/v1/settings/export-theme', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf },
      body: JSON.stringify({ organizationName: null, logoId: null, accent: '#111B27', headingFont: 'Barlow Condensed', bodyFont: 'Public Sans', footerLine: null, paper: 'letter', expectedVersion: version }),
    });
    return response.status;
  });
  // 401: the test never signed in, so it changed nothing.
  expect([200, 401]).toContain(status);
});

test('export theme: an Administrator changes it, and the next export is made in it', async ({ page }) => {
  await signIn(page);
  await openThemePage(page);

  await page.getByLabel('Organization name').fill('Riverton County IT');
  await page.locator('input[type="file"]').setInputFiles({ name: 'riverton-logo.png', mimeType: 'image/png', buffer: logo() });
  await expect(page.locator('.logo__name')).toHaveText('riverton-logo.png · PNG · 1 KB');
  await page.getByRole('button', { name: 'Link blue' }).click();
  await expect(page.locator('.cstrip__ratio')).toHaveText(/8\.3:1\s*Passes/);
  await page.getByLabel('Footer line').fill('Riverton County IT · Internal use');
  await page.getByRole('radio', { name: /A4/ }).check();
  await expect(page.locator('.proof__live')).toHaveText('Your changes, not saved');
  await expect(page.locator('.proof .d-org__name')).toHaveText('Riverton County IT');
  await page.getByRole('button', { name: 'Save theme' }).click();
  await expect(page.getByRole('heading', { name: 'Export theme saved.' })).toBeFocused();
  await expect(page.locator('.proof__live')).toHaveText('Saved theme');

  // The export dialog says A4, and the files carry the organization, the logo, the accent and the paper.
  await openHarbor(page);
  await page.locator('.toolbar').getByRole('button', { name: 'Export' }).click();
  const dialog = page.getByRole('dialog', { name: 'Export Harbor HR' });
  await dialog.getByRole('radio', { name: /PDF/ }).check();
  await expect(dialog.locator('.xlabel__what')).toHaveText('A4 pages, with page numbers');
  const [pdf] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download PDF' }).click()]);
  const pdfText = readFileSync((await pdf.path())!).toString('latin1');
  expect(pdfText).toMatch(/\/MediaBox\s*\[0 0 595\.\d+ 841\.\d+\]/);
  await dialog.getByRole('radio', { name: /HTML/ }).check();
  const [html] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: 'Download HTML' }).click()]);
  const file = readFileSync((await html.path())!, 'utf8');
  expect(file).toContain('<span class="d-org__name">Riverton County IT</span>');
  expect(file).toContain('--d-accent: #1D4E89;');
  expect(file).toContain('size: A4;');
  expect(file).toContain(`<img src="data:image/png;base64,${logo().toString('base64')}" alt="">`);
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();

  // Back to the default theme from the page (the clean-up after each test makes sure of it too).
  await openThemePage(page);
  await page.getByRole('button', { name: 'Reset to default' }).click();
  await page.getByRole('button', { name: 'Save theme' }).click();
  await expect(page.getByRole('heading', { name: 'Export theme saved.' })).toBeFocused();
  await expect(page.getByText('No logo', { exact: true })).toBeVisible();
});

test('export theme: an accent white text can’t be read on is refused', async ({ page }) => {
  await signIn(page, '/settings/export-theme');
  await expect(page.getByRole('heading', { level: 1, name: 'Export theme' })).toBeVisible();

  await page.getByLabel('Accent', { exact: true }).fill('#F2A900');
  await expect(page.locator('.cstrip__txt')).toContainText('Too light for white text');
  await page.getByRole('button', { name: 'Save theme' }).click();

  await expect(page.locator('#hex-err')).toContainText('The theme wasn’t saved: white text on this accent is 2.0:1.');
  await expect(page.getByLabel('Accent', { exact: true })).toBeFocused();

  // Leaving with the change unsaved asks first, as an edit page does.
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Knowledge' }).click();
  const leave = page.getByRole('dialog', { name: 'Leave without saving?' });
  await expect(leave).toContainText('You have 1 unsaved change to the export theme.');
  await leave.getByRole('button', { name: 'Stay' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Export theme' })).toBeVisible();
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Knowledge' }).click();
  await leave.getByRole('button', { name: 'Leave and discard' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Knowledge' })).toBeVisible();
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the Export theme page and the account menu meet WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    await openThemePage(page);
    await expectAccessible(page);

    await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
    // Checked once the menu has finished opening (it fades in).
    await page.getByRole('menu').evaluate((menu) => Promise.all(menu.getAnimations().map((animation) => animation.finished)));
    await expectAccessible(page);
  });
}
~~~~

- [ ] **Step 3: Run them**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e -- e2e/on-call.spec.ts e2e/theme.spec.ts 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  7 passed
~~~~

- [ ] **Step 4: Commit**

Commit:

~~~~bash
git add client/e2e/on-call.spec.ts client/e2e/theme.spec.ts
git commit -q -F - <<'EOF'
test(e2e): an on-call summary downloaded; the export theme changed and used; axe on both

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---

### Task 12: The README and the design log

Records Decisions 26 to 38 and says what the on-call summary and the export theme do.

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README**

In `README.md`, replace:

~~~~markdown
Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.

```bash
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"json","includeSensitive":false}' -o harbor.json $B/records/$ID/export
~~~~

with:

~~~~markdown
Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.

The on-call panel's "Export on-call summary" makes a record's on-call summary, one printed page for the binder or the wall, as HTML, PDF, Word or Markdown: who to call in order, the production URL and the servers, the three newest knowledge entries with their fixes, the certificates and secrets that have expired or expire within 30 days (names and dates only), and for a database server or a database where to connect and the systems that need it. Its lists are cut to fit the page, and it says how many more are in VITALS. Its look is the approved sample `docs/design-samples/sub-project-3/on-call-summary.html`.

Administrators set the export theme on the Export theme page (`/settings/export-theme`, from the account menu on their name): the organization name and a logo (PNG or JPEG, up to 1 MB) in every page's header, the accent behind white text (it needs 4.5:1 contrast), the heading and body fonts from the ones VITALS ships, a footer line, and Letter or A4 paper, with a live preview. HTML, PDF and Word exports and on-call summaries are made in it; Markdown and JSON don't change. The theme is stored in the database's settings, and the logo with the attachments.

```bash
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"json","includeSensitive":false}' -o harbor.json $B/records/$ID/export
~~~~

and replace:

~~~~markdown
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf","includeSensitive":true}' -OJ $B/records/$ID/export
curl -s -b jar $B/exports/schema/v1 > vitals.export.v1.schema.json
```

The HTML file carries its own styles, the app's fonts and the record's images (PNG, JPEG, GIF and WebP, up to 5 MB each and 25 MB in all; SVG never), and a Content-Security-Policy that lets it run no script and load nothing from elsewhere. It reads the same offline, and prints with a running head, page numbers and, when it holds sensitive fields, a notice on every page. Its look is the approved sample `docs/design-samples/sub-project-3/exported-system.html`, in the default export theme (Direction A, Letter paper); times are in UTC.

~~~~

with:

~~~~markdown
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf","includeSensitive":true}' -OJ $B/records/$ID/export
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf"}' -OJ $B/records/$ID/export/on-call
curl -s -b jar $B/exports/schema/v1 > vitals.export.v1.schema.json
curl -s -b jar $B/settings/export-theme
```

The HTML file carries its own styles, the app's fonts and the record's images (PNG, JPEG, GIF and WebP, up to 5 MB each and 25 MB in all; SVG never), and a Content-Security-Policy that lets it run no script and load nothing from elsewhere. It reads the same offline, and prints with a running head, page numbers and, when it holds sensitive fields, a notice on every page. Its look is the approved sample `docs/design-samples/sub-project-3/exported-system.html`, in the export theme (by default Direction A on Letter paper); times are in UTC.

~~~~

and replace:

~~~~markdown

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out") and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

~~~~

with:

~~~~markdown

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the Systems list (the start page), each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel. On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. Dashboard and Search are placeholders until sub-projects 5 and 4. Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

~~~~

and replace:

~~~~markdown
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

~~~~

with:

~~~~markdown
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` on data of its own, signs in as the development administrator and walks through the screens (reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

~~~~

and replace:

~~~~markdown

The .NET tests need no Node.js and never start the Angular dev server. The Markdown and HTML exports of Harbor HR and SQLCLUS01 are compared with golden files in `tests/Vitals.Export.Tests/Golden/`; when a change to an export is meant, write them again with `VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden` and review the diff. The client's commands need `npm ci` once; the end-to-end tests need .NET and Node.js, and a browser installed once with `npm run e2e:install`.

~~~~

with:

~~~~markdown

The .NET tests need no Node.js and never start the Angular dev server. The Markdown and HTML exports and on-call summaries of Harbor HR and SQLCLUS01 are compared with golden files in `tests/Vitals.Export.Tests/Golden/`; when a change to an export is meant, write them again with `VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden` and review the diff. The client's commands need `npm ci` once; the end-to-end tests need .NET and Node.js, and a browser installed once with `npm run e2e:install`.

~~~~

and replace:

~~~~markdown
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON), the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
~~~~

with:

~~~~markdown
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
~~~~

- [ ] **Step 2: The design log**

In `docs/design-log.md`, replace:

~~~~markdown
- There are no golden files for Word or PDF: their bytes change with the packages; the tests read them instead.

~~~~

with:

~~~~markdown
- There are no golden files for Word or PDF: their bytes change with the packages; the tests read them instead.


## 2026-10-07: Sub-project 3c-1 (exports: the on-call summary and the export theme)

**The export theme is a setting, its logo an unowned file.** The theme is stored in AppSettings (`ExportTheme`, JSON) with a version like the other settings (a save names the version it read; a stale one is a 409 with the current version). The logo is a file in the attachments store that no record owns, named by the logo's id. Uploading a logo keeps it waiting (`ExportThemeLogoUpload:{id}`, not audited) until a save names it, as the sample has it ("Save the theme to use it"); a save settles every upload it saw, and deletes the files nothing uses any more (never one an attachment owns). The theme's saves are audited as setting changes. A stored value that breaks a rule reads as its default, part by part; a logo whose file can't be read is logged and left out, and exports go on. *Why:* spec 3 sections 3c and 4; the review found that a single waiting upload could race a save.

**What a theme may hold** (`ThemeRules` in `Vitals.Core`): an organization of at most 80 characters and a footer line of at most 120, each one line of visible text (no line breaks, control or format characters such as bidirectional overrides and zero-width spaces, noncharacters or half surrogate pairs); an accent `#RRGGBB` white text has 4.5:1 or more contrast on (WCAG 2.2 AA; ratios are shown rounded down, so 4.46 never reads "4.5:1"); Barlow Condensed or Public Sans for headings and body; Letter or A4; a PNG or JPEG logo of at most 1 MB and 2,000 pixels a side that PDFsharp decodes. Every renderer still makes the theme safe again before using it. *Why:* spec 3 section 7a.

**The theme's endpoints.** `GET settings/export-theme` (everyone who can read: the dialog's paper, the page), `PUT settings/export-theme` and `PUT settings/export-theme/logo` (Administrators; one multipart part named `file`, a 413 over 1 MB and its framing), and `GET settings/export-theme/logo` (everyone who can read; the saved logo, inline, never sniffed, sandboxed, never cached; 404 when there is none), which the page shows. *Why:* spec 3 section 4; the fourth endpoint lets the page show the saved logo without carrying it in every read of the theme.

**The Export theme page** follows the approved sample: organization and logo, the accent with its contrast checked as it is typed (and before saving), the fonts as specimen plates, the footer line, and a live preview of Harbor HR's first page drawn with the export's own stylesheet (`src/Vitals.Export/Html/export.css`, built as the `export-preview` stylesheet and linked when the page first opens). Spec 3 section 7a puts the paper in the theme but the sample has no control for it, so a fifth section, "Paper", offers Letter and A4 as plates like the fonts. A logo is uploaded when it is chosen and used when the theme is saved; SVG, other types and files over 1 MB are refused before they are sent, and Save waits while one uploads. Unsaved changes are protected as an edit page's are: leaving the page or signing out asks first ("Leave without saving?", the edit page's dialog), and closing the tab lets the browser ask. Someone else's save is a notice with "Load the saved theme". The preview's stylesheet isn't renamed by each build, so the API sends `export-preview.css` with `no-cache`. *Why:* the approved sample `export-theme.html`; spec 3 section 7a.

**An account menu for Administrators.** An Administrator's name in the top bar opens a menu (Administration: Export theme; Sign out), as the theme sample shows; everyone else keeps the Sign out button, as the export dialog sample shows. The initial bundle's warning budget rises from 500 kB to 550 kB: the menu and the settings stylesheet (the menu's styles are global, so the shell stays inside its component style budget) bring the initial bundle to 507.8 kB (117 kB transferred). The "Administration" heading is a group's label inside the menu, and Sign out stays focusable while signing out. *Why:* spec 3 section 7a ("a new account menu on the user's name, Administrators only").

**The export dialog names the theme's paper** ("A4 pages, with page numbers"), reading the theme once. *Why:* 3b's "Next".

**The on-call summary uses the on-call panel's rules** (`OnCallBuilder`): the first Production server with a web address, the support contacts (a component without any shows its system's, saying so), the three newest knowledge entries with their solutions as one run of text, the certificates and secrets that have expired or expire within 30 days or else the next one (none on an archived record), and for a database server or database where to connect and the systems that need it, from the databases' "depends on" links. The servers are the export's own table. A database's "Connect to" is its system's generic host name whatever the system's template, as the record page shows it; a port is a number or text, anything else is left out, as on the page. Days to an expiry are counted from today's date in UTC, as a record's export counts them; the panel counts from the browser's day, so within a few hours of midnight they can differ by one. It never reads a secret's value. *Why:* spec 3 section 3c; spec 2 section 3.

**The PDF always fits one printed page.** `OnCallPage` clips every text to a length a page holds and caps the lists at the sample's five contacts, eight servers and three problems (and four watched dates and five systems); while the PDF of that, laid out by MigraDoc on the theme's paper in its fonts, is longer than a page, the caps and the fixes' length come down a step at a time, and the last two steps also clip every text but a phone number to half its length. A word wider than the room it has (64 W's for a name, an address without dots) gets a break point after every character, so it wraps at the edge instead of running off the page; words that fit are never broken. The tests lay out the longest summary there can be, with spaces and as unbroken words, with a logo and the longest organization and footer, on both papers in both fonts: it is one page, nothing crosses the margin, and it fits before the last step. Every format renders that same page and says "and N more in VITALS" under a list it cut. A database server with a production URL shows it under where to connect. A logo is decoded once a summary, not at every step. *Why:* spec 3 section 7a; the review's probes.

**PDF layout runs one at a time.** PDFsharp's font caches aren't safe across threads: two exports made at once came out laid out differently (words run together, a page longer than it fits; it showed as the occasional failure of 3b's PDF tests once more tests ran in parallel). Everything that lays out or measures text with PDFsharp (a PDF, a Word table's widths, an on-call page's fit) or decodes a logo with it holds one lock (`PdfFonts.Layout`); a test makes 24 summaries at once and checks each is laid out as one made alone. *Why:* found while verifying 3c; it affects 3b's exports too.

**Four formats, the sample's look.** PDF (MigraDoc tables; the tags, class squares and KB plates are shaded paragraphs; the sample's margins of 10 and 13 mm; who exported it and "Check VITALS for anything newer" in the foot), HTML (the sample's markup and its on-call rules, `on-call.css`, after the export's stylesheet; one page when printed), Word (tables a person can edit, shaded runs, no fields, so Word never asks to update any) and Markdown. JSON is refused. The files are named `Harbor-HR-on-call-2026-10-07.pdf`. Phone numbers are text, as everywhere in exports (links are http, https or mailto only). *Why:* spec 3 section 3c; the samples `on-call-summary.html` and `export-dialog.html`.

**`POST records/{id}/export/on-call`** (everyone who can read): `{ "format" }`, any other member a 400 at its name, made in the stored theme, sent as an attachment never cached, audited as an `Export` with `"summary": "on-call"`. The on-call panel's "Export on-call summary" opens the sample's menu of four formats; the file downloads and a toast names it. *Why:* spec 3 section 4.

**Links are checked again where they are written.** HTML and Markdown exports now write a link only when its address is http, https or mailto, as Word and PDF already did, whatever the export document holds. They write the address as the record has it (escaped), not the checked form, which would add slashes and change 3a's files; the check and the CSP stop anything else. *Why:* the review's lens on generated documents.

**One handler path for both exports.** The record export and the on-call summary share how a file is made, logged when it can't be (a 500 that says to try again, not audited), audited, and sent never cached. *Why:* so the two can't drift apart.

**Accepted for now (3c-1):**
- Uploads no save uses wait until the next save (each at most 1 MB).
- One page is guaranteed for the PDF only. The Word summary uses the PDF's cuts, but Word lays it out itself (and substitutes fonts a reader lacks), so it may run to a second page; HTML has the same cuts and the PDF's page size and margins when printed, but no test counts its printed pages.
- The account menu shows only to Administrators until the admin area exists.
~~~~

- [ ] **Step 3: Commit**

Commit:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README covers the on-call summary and the export theme; 3c-1 decisions in the design log

Co-Authored-By: Claude Opus 5.5 (1M context) <noreply@anthropic.com>
EOF
~~~~

---

## Sub-project 3c-1 exit criteria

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
Passed!  - Failed:     0, Passed:   180, Skipped:     0, Total:   180
Passed!  - Failed:     0, Passed:   549, Skipped:     0, Total:   549
Passed!  - Failed:     0, Passed:   662, Skipped:     0, Total:   662
Passed!  - Failed:     0, Passed:   727, Skipped:     0, Total:   727
      Tests  625 passed (625)
All files pass linting.
src/app/api/schema.d.ts matches the API.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  75 passed
~~~~

- `dotnet build` reports 0 warnings; the four .NET test projects and the client's unit tests pass with the counts above; lint is clean, the types match the API (`check:api`), `index.html` has no inline script and no script uses `eval` or `new Function`; Playwright passes every test.
- Harbor HR's on-call summary downloads as one PDF page and as Markdown in Playwright; a theme changed on the Export theme page shows in the next PDF and HTML exports; the theme page, the account menu and the on-call menu meet WCAG 2.2 A and AA in light and dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plan's code was reviewed while it was written (Decision 38), and the Export theme page, the account menu, the on-call menu and the on-call summary (PDF, HTML, and Word as LibreOffice draws it) were compared with the approved samples.
- [ ] `docs/design-log.md` has the 3c-1 section (Task 12) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/3c-1-oncall-theme` from main `2483811` (after 3b merged as PR #28), the code base the plan expected. This plan is its own pull request; 3c-2 follows on its own branch.
- **Final counts:** Core 549, Data 662, Api 727, Export 180, with 0 warnings, including with no Node.js on the PATH. The client has 625 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 75 tests.
- **Divergences:** none. Every block was applied verbatim, and every fails-first step failed as written. Commit trailers name the model that wrote each commit.
- **Reviews:** none beyond the review while the plan was written, as Michael chose on 2026-10-05.

## Next: 3c-2 (bulk export)

Plan 3c-2 (`docs/superpowers/plans/2026-10-07-sub-project-3c-2-bulk-export.md`) follows this one on a new branch once its pull request has merged: every system in one format as a `.zip`, made by a background job, from the Systems list.

- **For 3c-2:** bulk export renders each system with `IExportRenderer` in the stored theme (`ExportThemeEndpoints.ForRendering`); PDF and Word hold `PdfFonts.Layout`, so a bulk job should let other exports have the lock between systems. The audit log's `Export` action exists; bulk export adds its own entity type. The Systems list has room for a second button in its page head.
- **For Michael:**
  - The Export theme page adds a fifth section, Paper, which the approved sample doesn't have (spec 3 puts the paper in the theme).
  - `GET settings/export-theme/logo` is an endpoint beyond spec 3's table, so the page can show the saved logo.
  - The initial bundle's warning budget is 550 kB (from 500 kB): the account menu and the settings stylesheet.
  - Administrators see an account menu on their name instead of the Sign out button; everyone else keeps the button.
  - One printed page is guaranteed for the PDF; Word lays the same page out itself and may run longer with other fonts.
  - Days to an expiry are counted from the UTC date, as a record's export counts them, so within a few hours of midnight the summary can say one day fewer than the on-call panel.
  - PDF layout runs one at a time across the instance (Decision 34), so PDF and Word exports and on-call summaries made at the same moment wait for each other, briefly.
  - SQLCLUS01's on-call header shows the record's type where the sample shows "Clustered" (VITALS doesn't record a cluster mode as such).
- **Accepted in 3c-1** (in the design log): see its "Accepted for now (3c-1)" list.
