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
