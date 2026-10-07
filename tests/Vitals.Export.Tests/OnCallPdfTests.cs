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
