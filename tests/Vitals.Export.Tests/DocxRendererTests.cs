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
