using Vitals.Core.RichText;

namespace Vitals.Core.Tests.RichText;

public class RichTextSanitizerTests
{
    [Fact]
    public void Removes_scripts()
    {
        var html = RichTextSanitizer.Sanitize("<p>Hi</p><script>alert(1)</script>");
        Assert.Equal("<p>Hi</p>", html);
    }

    [Fact]
    public void Removes_event_handlers()
    {
        Assert.Equal("<p>Hi</p>", RichTextSanitizer.Sanitize("<p onclick=\"steal()\">Hi</p>"));
    }

    [Fact]
    public void Removes_javascript_links_but_keeps_https_links()
    {
        Assert.DoesNotContain("javascript:", RichTextSanitizer.Sanitize("<a href=\"javascript:alert(1)\">x</a>"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"https://example.org\"", RichTextSanitizer.Sanitize("<a href=\"https://example.org\">x</a>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unwraps_disallowed_containers_and_keeps_their_text()
    {
        Assert.Equal("<p>Hi</p>", RichTextSanitizer.Sanitize("<div><p>Hi</p></div>"));
    }

    [Fact]
    public void Images_may_only_point_at_attachments()
    {
        var id = Guid.NewGuid();
        Assert.DoesNotContain("evil.example", RichTextSanitizer.Sanitize("<img src=\"https://evil.example/x.png\">"), StringComparison.Ordinal);
        Assert.Contains($"src=\"attachment:{id}\"", RichTextSanitizer.Sanitize($"<img src=\"attachment:{id}\">"), StringComparison.Ordinal);
    }

    [Fact]
    public void Plain_text_separates_blocks_and_collapses_whitespace()
    {
        var text = RichTextSanitizer.ToPlainText("<p>Re-apply <strong>RIV-HR-SFTP</strong></p><p>then   test</p>");
        Assert.Equal("Re-apply RIV-HR-SFTP then test", text);
    }

    [Fact]
    public void Style_content_is_dropped_with_the_element()
    {
        Assert.Equal("<p>Text</p>", RichTextSanitizer.Sanitize("<style>.MsoNormal{margin:0}</style><p>Text</p>"));
    }

    [Fact]
    public void Svg_and_nested_script_content_is_dropped()
    {
        Assert.Equal("<p>x</p>", RichTextSanitizer.Sanitize("<svg><script>alert(1)</script></svg><p>x</p>"));
    }

    [Theory]
    [InlineData("//evil.example/x")]
    [InlineData("/x")]
    [InlineData("evil.example")]
    [InlineData("attachment:../x")]
    [InlineData("attachment:../../etc/passwd")]
    [InlineData("attachment:javascript:alert(1)")]
    [InlineData("attachment:")]
    [InlineData("http://user:pass@evil.example")]
    public void Unsafe_link_targets_are_removed(string href)
    {
        var html = RichTextSanitizer.Sanitize($"<a href=\"{href}\">x</a>");
        Assert.DoesNotContain("href", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Safe_link_targets_are_kept()
    {
        var id = Guid.NewGuid();
        Assert.Contains("href=\"mailto:ops@example.org\"", RichTextSanitizer.Sanitize("<a href=\"mailto:ops@example.org\">x</a>"), StringComparison.Ordinal);
        Assert.Contains($"href=\"attachment:{id}\"", RichTextSanitizer.Sanitize($"<a href=\"attachment:{id}\">x</a>"), StringComparison.Ordinal);
        Assert.Contains("href=\"https://example.org\"", RichTextSanitizer.Sanitize("<a href=\"https://example.org\">x</a>"), StringComparison.Ordinal);
    }

    [Fact]
    public void Attachment_image_ids_are_canonicalised()
    {
        var id = Guid.NewGuid();
        var html = RichTextSanitizer.Sanitize($"<img src=\"ATTACHMENT:{id.ToString().ToUpperInvariant()}\">");
        Assert.Contains($"src=\"attachment:{id}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Images_without_a_usable_source_are_removed()
    {
        Assert.Equal(string.Empty, RichTextSanitizer.Sanitize("<img src=\"https://evil.example/x.png\">"));
    }

    [Fact]
    public void Very_deep_nesting_does_not_overflow_the_stack()
    {
        var html = string.Concat(Enumerable.Repeat("<em>", 20_000)) + "x";
        Assert.Contains("x", RichTextSanitizer.ToPlainText(html), StringComparison.Ordinal);
        Assert.True(RichTextSanitizer.MaxDepth(html) > 100);
    }

    [Fact]
    public void Depth_counts_nested_elements()
    {
        Assert.Equal(0, RichTextSanitizer.MaxDepth("plain"));
        Assert.Equal(3, RichTextSanitizer.MaxDepth("<ul><li><strong>x</strong></li></ul><p>y</p>"));
    }

    [Theory]
    [InlineData("plain text", 0)]
    [InlineData("<div><div><div>x</div></div></div>", 3)]
    [InlineData("<p>a<p>b<br><img src=\"x\"><hr/>", 0)]
    [InlineData("<ul><li>a<ul><li>b</li></ul></li></ul>", 2)]
    [InlineData("<!-- <div><div> --><div>x</div>", 1)]
    [InlineData("<a href=\"x>y\"><b>z</b></a>", 2)]
    [InlineData("</div></div><div>x", 1)]
    [InlineData("<div", 0)]
    [InlineData("<div class=\"a", 0)]
    [InlineData("<!-- unterminated <div>", 0)]
    public void Depth_estimate_follows_real_nesting(string html, int expected)
    {
        Assert.Equal(expected, RichTextSanitizer.EstimateDepth(html));
    }

    [Fact]
    public void Noembed_and_noframes_content_is_dropped()
    {
        Assert.Equal("<p>x</p>", RichTextSanitizer.Sanitize("<noembed>secret</noembed><noframes>secret</noframes><p>x</p>"));
    }
}
