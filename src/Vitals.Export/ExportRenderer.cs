using Vitals.Core.Export;
using Vitals.Export.Html;
using Vitals.Export.Json;
using Vitals.Export.Markdown;
using Vitals.Export.Pdf;
using Vitals.Export.Word;

namespace Vitals.Export;

/// <summary>A finished export: the file's name, its content type and its bytes.</summary>
public sealed record RenderedExport(string FileName, string ContentType, byte[] Content);

/// <summary>Makes the file of an export in the format its options name.</summary>
public interface IExportRenderer
{
    RenderedExport Render(ExportBundle bundle, ExportTheme theme);
}

/// <summary>One renderer per format (sub-project 3 spec 4); HTML takes the theme.</summary>
public sealed class ExportRenderer : IExportRenderer
{
    public RenderedExport Render(ExportBundle bundle, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(theme);
        return bundle.Facts.Options.Format switch
        {
            ExportFormat.Html => HtmlRenderer.Render(bundle.Document, theme),
            ExportFormat.Markdown => MarkdownRenderer.Render(bundle.Document),
            ExportFormat.Json => JsonExporter.Render(bundle),
            ExportFormat.Pdf => PdfRenderer.Render(bundle.Document, theme),
            ExportFormat.Word => DocxRenderer.Render(bundle.Document, theme),
            _ => throw new NotSupportedException($"There is no renderer for {bundle.Facts.Options.Format} exports yet."),
        };
    }
}
