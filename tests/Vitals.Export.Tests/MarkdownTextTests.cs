using Vitals.Core.Export;
using Vitals.Export.Markdown;

namespace Vitals.Export.Tests;

/// <summary>Text that isn't rich text is escaped in Markdown (sub-project 3 spec 5).</summary>
public class MarkdownTextTests
{
    [Theory]
    [InlineData("svc_harbor_sftp", "svc\\_harbor\\_sftp")]
    [InlineData("**bold** and `code`", "\\*\\*bold\\*\\* and \\`code\\`")]
    [InlineData("[click](javascript:alert(1))", "\\[click\\](javascript:alert(1))")]
    [InlineData("<img src=x onerror=alert(1)>", "\\<img src=x onerror=alert(1)\\>")]
    [InlineData("a | b", "a \\| b")]
    [InlineData("![x](https://evil.example/t.png)", "\\!\\[x\\](https://evil.example/t.png)")]
    [InlineData("&lt; ~~gone~~ $x$", "\\&lt; \\~\\~gone\\~\\~ \\$x\\$")]
    [InlineData("C# 12", "C\\# 12")]
    [InlineData("hrapp-p01.corp.riverton.example", "hrapp-p01.corp.riverton.example")]
    public void Specials_are_escaped_anywhere(string text, string expected) => Assert.Equal(expected, MarkdownText.Escape(text));

    [Theory]
    [InlineData("# Not a heading", "\\# Not a heading")]
    [InlineData("- not a list", "\\- not a list")]
    [InlineData("+ not a list", "\\+ not a list")]
    [InlineData("2026. A year", "2026\\. A year")]
    [InlineData("1) first", "1\\) first")]
    [InlineData("    not code", "not code")]
    [InlineData("=====", "\\=====")]
    [InlineData("> quote", "\\> quote")]
    public void Line_starts_cannot_become_markup(string text, string expected) => Assert.Equal(expected, MarkdownText.Escape(text, lineStart: true));

    [Theory]
    [InlineData("w32tm /resync", "`w32tm /resync`")]
    [InlineData("a`b", "``a`b``")]
    [InlineData("`edge`", "`` `edge` ``")]
    public void Code_spans_hold_any_text(string text, string expected) => Assert.Equal(expected, MarkdownText.Code(text));

    [Fact]
    public void Runs_become_markdown_and_links_keep_their_checked_address()
    {
        var text = MarkdownText.Inlines(
        [
            new TextRun("Run "),
            new TextRun("Test-NetConnection", TextStyle.Code),
            new TextRun(" now ", TextStyle.Bold),
            LineBreak.Instance,
            new TextRun("- then "),
            new LinkRun("https://status.northwind.example/a(b)", "status page"),
        ]);

        Assert.Equal("Run `Test-NetConnection` **now** \\\n\\- then [status page](https://status.northwind.example/a%28b%29)", text);
    }

    [Fact]
    public void In_a_table_a_line_break_is_br_and_pipes_never_split_a_cell()
    {
        Assert.Equal("**Dana**<br>a\\|b `x\\|y`", MarkdownText.Inlines([new TextRun("Dana", TextStyle.Bold), LineBreak.Instance, new TextRun("a|b "), new TextRun("x|y", TextStyle.Mono)], inTable: true));
    }
}
