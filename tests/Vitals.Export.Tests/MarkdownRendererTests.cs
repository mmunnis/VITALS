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
