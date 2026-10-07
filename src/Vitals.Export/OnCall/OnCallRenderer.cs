using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.OnCall;

/// <summary>Makes the file of an on-call summary in the format its facts name: HTML, PDF, Word or Markdown (never JSON).</summary>
public interface IOnCallRenderer
{
    RenderedExport Render(OnCallSummary summary, ExportTheme theme);
}

/// <summary>
/// The on-call summary's renderers (sub-project 3 spec 3c). Each renders the same page (<see cref="OnCallPage.Fit"/>):
/// the lists capped so the PDF is one page, "and N more in VITALS" where something is cut.
/// </summary>
public sealed class OnCallRenderer : IOnCallRenderer
{
    /// <summary>The formats an on-call summary comes in, in the on-call menu's order.</summary>
    public static IReadOnlyList<ExportFormat> Formats { get; } = [ExportFormat.Html, ExportFormat.Pdf, ExportFormat.Word, ExportFormat.Markdown];

    public RenderedExport Render(OnCallSummary summary, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(theme);
        var format = summary.Facts.Options.Format;
        if (!Formats.Contains(format))
        {
            throw new NotSupportedException($"An on-call summary isn't made as {ExportFormats.Label(format)}.");
        }

        // A logo that doesn't decode is left out; checked once here (it decodes the picture), not on each layout of the page.
        if (theme.SafeLogo is { } logo && ExportLogos.Refusal(logo.Content, logo.ContentType) is not null)
        {
            theme = theme with { Logo = null };
        }

        var page = OnCallPage.Fit(summary, theme);
        return format switch
        {
            ExportFormat.Html => new(OnCallText.FileName(summary, "html"), Html.HtmlRenderer.ContentType, Encoding.UTF8.GetBytes(OnCallHtml.Html(page, theme))),
            ExportFormat.Pdf => new(OnCallText.FileName(summary, "pdf"), OnCallPdf.ContentType, OnCallPdf.Render(page, theme)),
            ExportFormat.Word => new(OnCallText.FileName(summary, "docx"), OnCallWord.ContentType, OnCallWord.Render(page, theme)),
            ExportFormat.Markdown => new(OnCallText.FileName(summary, "md"), Markdown.MarkdownRenderer.ContentType, Encoding.UTF8.GetBytes(OnCallMarkdown.Text(page, theme))),
            _ => throw new NotSupportedException($"An on-call summary isn't made as {ExportFormats.Label(format)}."),
        };
    }
}
