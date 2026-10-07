using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>The formats a client may ask for (sub-project 3 spec 3a and 3b), and which images each shows in place.</summary>
public class ExportFormatsTests
{
    [Theory]
    [InlineData("html", ExportFormat.Html, "HTML")]
    [InlineData(" PDF ", ExportFormat.Pdf, "PDF")]
    [InlineData("docx", ExportFormat.Word, "Word")]
    [InlineData("md", ExportFormat.Markdown, "Markdown")]
    [InlineData("Json", ExportFormat.Json, "JSON")]
    public void Each_format_has_a_name_and_a_label(string name, ExportFormat format, string label)
    {
        Assert.Equal(format, ExportFormats.Parse(name));
        Assert.Equal(name.Trim().ToLowerInvariant(), ExportFormats.Name(format));
        Assert.Equal(label, ExportFormats.Label(format));
    }

    [Fact]
    public void The_names_are_in_the_dialogs_order_and_nothing_else_is_a_format()
    {
        Assert.Equal(["html", "pdf", "docx", "md", "json"], ExportFormats.Names);
        Assert.Null(ExportFormats.Parse("doc"));
        Assert.Null(ExportFormats.Parse("rtf"));
        Assert.Null(ExportFormats.Parse(null));
    }

    [Theory]
    [InlineData(ExportFormat.Html, "image/png image/jpeg image/gif image/webp")]
    [InlineData(ExportFormat.Markdown, "image/png image/jpeg image/gif image/webp")]
    [InlineData(ExportFormat.Word, "image/png image/jpeg image/gif")]
    [InlineData(ExportFormat.Pdf, "image/png image/jpeg")]
    [InlineData(ExportFormat.Json, "")]
    public void Each_format_shows_the_images_it_can_and_never_svg(ExportFormat format, string shown)
    {
        string[] types = ["image/png", "image/jpeg", "image/gif", "image/webp", "image/svg+xml", "application/pdf"];

        Assert.Equal(shown, string.Join(" ", types.Where(t => ExportImages.ShowsInPlace(format, t))));
    }
}
