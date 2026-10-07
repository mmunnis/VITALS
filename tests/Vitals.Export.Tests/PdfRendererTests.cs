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
