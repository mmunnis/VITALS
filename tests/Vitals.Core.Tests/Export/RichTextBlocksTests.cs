using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>The rich-text-to-blocks converter (sub-project 3 spec 6): the subset, safe links, and the record's own images only.</summary>
public class RichTextBlocksTests
{
    private static readonly Guid Diagram = Guid.Parse("01900000-0000-7000-8000-000000000001");
    private static readonly Guid Runbook = Guid.Parse("01900000-0000-7000-8000-000000000002");

    private static readonly ExportContext Context = new()
    {
        Today = new DateOnly(2026, 10, 3),
        IncludeAttachments = true,
        Attachments = new Dictionary<Guid, ExportAttachment>
        {
            [Diagram] = new(Diagram, "harbor-architecture.png", "image/png", 2039, "ab", new DateTime(2026, 9, 2), "Dana Whitfield") { Content = [1, 2, 3] },
            [Runbook] = new(Runbook, "harbor-dr-runbook.pdf", "application/pdf", 1200, "cd", new DateTime(2026, 9, 30), "Marcus Lee"),
        },
    };

    private static IReadOnlyList<ExportBlock> Convert(string html, ExportContext? context = null) => RichTextBlocks.Convert(html, context ?? Context);

    [Fact]
    public void Paragraphs_keep_bold_italic_code_and_line_breaks()
    {
        var paragraph = Assert.IsType<ParagraphBlock>(Assert.Single(Convert("<p>Run <code>w32tm /resync</code> on <strong>hrapp-p01</strong>,<br><em>then</em> check.</p>")));

        Assert.Equal(
            [new TextRun("Run "), new TextRun("w32tm /resync", TextStyle.Code), new TextRun(" on "), new TextRun("hrapp-p01", TextStyle.Bold), new TextRun(","), LineBreak.Instance, new TextRun("then", TextStyle.Italic), new TextRun(" check.")],
            paragraph.Inlines);
    }

    [Fact]
    public void Headings_lists_code_quotes_and_tables_become_their_blocks()
    {
        var blocks = Convert(
            "<h3>Restore</h3><h4>First</h4><ol><li>Tell Payroll.</li><li><p>Restore the backup.</p></li></ol><ul><li>One</li></ul>"
            + "<pre><code>DBCC CHECKDB (HarborPayroll)\n</code></pre><blockquote><p>Careful.</p></blockquote>"
            + "<table><tbody><tr><th>Instance</th><th>Port</th></tr><tr><td>MSSQLSERVER</td><td>1433</td></tr></tbody></table>");

        Assert.Equal(new HeadingBlock(1, "Restore"), blocks[0]);
        Assert.Equal(new HeadingBlock(2, "First"), blocks[1]);
        var ordered = Assert.IsType<ListBlock>(blocks[2]);
        Assert.True(ordered.Ordered);
        Assert.Equal(2, ordered.Items.Count);
        Assert.False(Assert.IsType<ListBlock>(blocks[3]).Ordered);
        Assert.Equal(new CodeBlock("DBCC CHECKDB (HarborPayroll)"), blocks[4]);
        Assert.IsType<QuoteBlock>(blocks[5]);
        var table = Assert.IsType<TableBlock>(blocks[6]);
        Assert.Equal(["Instance", "Port"], table.Columns.Select(c => c.Header));
        Assert.Equal([new TextRun("1433")], Assert.IsType<ExportDataRow>(Assert.Single(table.Rows)).Cells[1]);
    }

    [Fact]
    public void A_table_in_a_cell_is_read_with_its_cell_not_as_rows_of_the_outer_table()
    {
        var table = Assert.IsType<TableBlock>(Assert.Single(Convert("<table><tbody><tr><td>Outer</td><td><table><tbody><tr><td>Inner</td></tr></tbody></table></td></tr></tbody></table>")));

        Assert.Equal([new TextRun("Inner")], Assert.IsType<ExportDataRow>(Assert.Single(table.Rows)).Cells[1]);
    }

    [Fact]
    public void Links_keep_web_and_mail_addresses_only()
    {
        var inlines = Assert.IsType<ParagraphBlock>(Assert.Single(Convert("<p><a href=\"https://status.northwind.example\">status</a> <a href=\"mailto:hris@riverton.example\">mail</a> <a href=\"javascript:alert(1)\">bad</a></p>"))).Inlines;

        Assert.Equal(new LinkRun("https://status.northwind.example/", "status"), inlines[0]);
        Assert.Equal(new LinkRun("mailto:hris@riverton.example", "mail"), inlines[2]);
        Assert.Equal(new TextRun(" bad"), inlines[3]);
    }

    [Fact]
    public void Markup_outside_the_subset_is_sanitized_again_before_it_is_converted()
    {
        var blocks = Convert("<p onclick=\"x()\">Hi<script>alert(1)</script><style>p{}</style><iframe src=\"https://evil.example\"></iframe></p><svg><text>x</text></svg>");

        Assert.Equal([new TextRun("Hi")], Assert.IsType<ParagraphBlock>(Assert.Single(blocks)).Inlines);
    }

    [Fact]
    public void A_records_own_image_shows_in_place_and_others_leave_only_their_alt_text()
    {
        var blocks = Convert($"<p>Before</p><p><img src=\"attachment:{Diagram}\" alt=\"Architecture\"></p><p><img src=\"attachment:{Guid.CreateVersion7()}\" alt=\"Elsewhere\"></p><p><img src=\"attachment:{Runbook}\" alt=\"Not an image\"></p>");

        var image = Assert.IsType<ImageBlock>(blocks[1]);
        Assert.Equal(("harbor-architecture.png", "Architecture", 3), (image.Attachment.FileName, image.Alt, image.Attachment.Content!.Length));
        Assert.Equal([new TextRun("Image: Elsewhere", TextStyle.Muted)], Assert.IsType<ParagraphBlock>(blocks[2]).Inlines);
        Assert.Equal([new TextRun("Image: Not an image", TextStyle.Muted)], Assert.IsType<ParagraphBlock>(blocks[3]).Inlines);
    }

    [Fact]
    public void Without_attachments_an_image_keeps_its_place_but_not_its_content()
    {
        var image = Assert.IsType<ImageBlock>(Assert.Single(Convert($"<p><img src=\"attachment:{Diagram}\" alt=\"Architecture\"></p>", new ExportContext { Today = Context.Today, Attachments = Context.Attachments })));

        Assert.Null(image.Attachment.Content);
    }

    [Fact]
    public void An_attachment_link_becomes_its_text_and_the_files_name()
    {
        var inlines = Assert.IsType<ParagraphBlock>(Assert.Single(Convert($"<p>See <a href=\"attachment:{Runbook}\">the runbook</a>.</p>"))).Inlines;

        Assert.Equal([new TextRun("See the runbook"), new TextRun(" (attachment harbor-dr-runbook.pdf)", TextStyle.Muted), new TextRun(".")], inlines);
    }

    [Fact]
    public void Empty_or_unreadable_text_says_so_instead_of_failing()
    {
        Assert.Empty(Convert("   "));
        Assert.Empty(Convert("<p> </p>"));
        Assert.Equal(RichTextBlocks.UnreadableText, ExportValues.PlainText(Assert.IsType<ParagraphBlock>(Assert.Single(Convert(new string('<', 10) + string.Concat(Enumerable.Repeat("<ul><li>", 120))))).Inlines));
    }
}
