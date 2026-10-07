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
