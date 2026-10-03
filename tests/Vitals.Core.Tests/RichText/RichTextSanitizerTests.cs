using Vitals.Core.RichText;

namespace Vitals.Core.Tests.RichText;

public class RichTextSanitizerTests
{
    [Fact]
    public void Removes_scripts()
    {
        var html = RichTextSanitizer.Sanitize("<p>Hi</p><script>alert(1)</script>");
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<p>Hi</p>", html, StringComparison.Ordinal);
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
}
