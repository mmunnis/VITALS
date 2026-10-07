namespace Vitals.Core.Export;

/// <summary>The names, file extensions and content types of the export formats.</summary>
public static class ExportFormats
{
    /// <summary>The names a client sends, in the order the dialog offers them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["html", "pdf", "docx", "md", "json"];

    public static string Name(ExportFormat format) => format switch
    {
        ExportFormat.Html => "html",
        ExportFormat.Pdf => "pdf",
        ExportFormat.Word => "docx",
        ExportFormat.Markdown => "md",
        ExportFormat.Json => "json",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>A format by its name, ignoring case and surrounding spaces; null when there is no such format.</summary>
    public static ExportFormat? Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "html" => ExportFormat.Html,
        "pdf" => ExportFormat.Pdf,
        "docx" => ExportFormat.Word,
        "md" => ExportFormat.Markdown,
        "json" => ExportFormat.Json,
        _ => null,
    };

    /// <summary>"HTML", "PDF", "Word", "Markdown", "JSON".</summary>
    public static string Label(ExportFormat format) => format switch
    {
        ExportFormat.Html => "HTML",
        ExportFormat.Pdf => "PDF",
        ExportFormat.Word => "Word",
        ExportFormat.Markdown => "Markdown",
        ExportFormat.Json => "JSON",
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
