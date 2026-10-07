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
