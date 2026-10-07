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
