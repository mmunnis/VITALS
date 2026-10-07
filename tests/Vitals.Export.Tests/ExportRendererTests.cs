using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The renderer the API uses: one per format, chosen by the options.</summary>
public sealed class ExportRendererTests(SampleExports samples) : IClassFixture<SampleExports>
{
    [Theory]
    [InlineData(ExportFormat.Html, "Harbor-HR-2026-10-03.html", "text/html; charset=utf-8")]
    [InlineData(ExportFormat.Markdown, "Harbor-HR-2026-10-03.zip", "application/zip")]
    [InlineData(ExportFormat.Json, "Harbor-HR-2026-10-03.json", "application/json; charset=utf-8")]
    [InlineData(ExportFormat.Pdf, "Harbor-HR-2026-10-03.pdf", "application/pdf")]
    [InlineData(ExportFormat.Word, "Harbor-HR-2026-10-03.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public async Task Each_format_has_its_renderer(ExportFormat format, string fileName, string contentType)
    {
        var file = new ExportRenderer().Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(format)), ExportTheme.Default);

        Assert.Equal((fileName, contentType), (file.FileName, file.ContentType));
        Assert.NotEmpty(file.Content);
    }
}
