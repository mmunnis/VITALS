using System.Globalization;

namespace Vitals.Core.Export;

/// <summary>
/// What a field type needs to export a value (<see cref="Fields.IFieldType.Export"/>): the day the export is made (for
/// expiry tags), whether sensitive fields are wanted, and the exported record's own attachments, record names and link
/// type labels. A secret value's <c>hasStoredValue</c> comes with the value itself (the record's read values).
/// </summary>
public sealed class ExportContext
{
    public required DateOnly Today { get; init; }

    /// <summary>Secrets and certificates are exported (metadata only) only when this is true.</summary>
    public bool IncludeSensitive { get; init; }

    /// <summary>Images in rich text and attachment fields show in place only when attachments are included.</summary>
    public bool IncludeAttachments { get; init; }

    /// <summary>The record's own attachments by id. An <c>attachment:</c> image that isn't one of them is never shown.</summary>
    public IReadOnlyDictionary<Guid, ExportAttachment> Attachments { get; init; } = new Dictionary<Guid, ExportAttachment>();

    /// <summary>Names of the records that link fields point at.</summary>
    public IReadOnlyDictionary<Guid, string> RecordNames { get; init; } = new Dictionary<Guid, string>();

    /// <summary>Link type labels by code, ignoring case.</summary>
    public IReadOnlyDictionary<string, string> LinkTypeLabels { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>A context for tests and for values that need nothing from the record.</summary>
    public static ExportContext For(DateOnly today, bool includeSensitive = false) => new() { Today = today, IncludeSensitive = includeSensitive };
}

/// <summary>How exports write dates, numbers and sizes: always the same, whatever the server's culture.</summary>
public static class ExportText
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>"Oct 3, 2026".</summary>
    public static string Day(DateOnly day) => day.ToString("MMM d, yyyy", Culture);

    /// <summary>"Oct 3, 2026", from a UTC time.</summary>
    public static string Day(DateTime utc) => Day(DateOnly.FromDateTime(utc));

    /// <summary>"Oct 3, 2026 at 14:32 UTC".</summary>
    public static string Moment(DateTime utc) => $"{Day(utc)} at {utc.ToString("HH:mm", Culture)} UTC";

    /// <summary>"12 days", "1 day".</summary>
    public static string Days(int days) => days == 1 ? "1 day" : $"{days.ToString("N0", Culture)} days";

    /// <summary>"2,100", "12.5": numbers with a thousands separator, decimals as stored.</summary>
    public static string Number(decimal number)
    {
        var whole = decimal.Truncate(number);
        var fraction = number - whole;
        var text = whole.ToString("N0", Culture);
        if (fraction != 0)
        {
            var digits = number.ToString(Culture);
            text += digits[digits.IndexOf('.', StringComparison.Ordinal)..];
        }

        return number < 0 && whole == 0 ? "-" + text : text;
    }

    /// <summary>"184 KB", "1.2 MB", "900 bytes".</summary>
    public static string Size(long bytes) => bytes switch
    {
        >= 1024 * 1024 => (bytes / (1024d * 1024)).ToString(bytes >= 10 * 1024 * 1024 ? "0" : "0.#", Culture) + " MB",
        >= 1024 => (bytes / 1024d).ToString("0", Culture) + " KB",
        _ => $"{bytes.ToString(Culture)} bytes",
    };

    /// <summary>A count with its noun: "1 server", "5 servers".</summary>
    public static string Count(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count.ToString("N0", Culture)} {many}";
}

/// <summary>
/// Which attachments an export shows in place (sub-project 3 spec 5): PNG, JPEG, GIF and WebP images only, never SVG,
/// within <see cref="MaxImageBytes"/> each and <see cref="MaxExportBytes"/> for the whole export.
/// </summary>
public static class ExportImages
{
    public const long MaxImageBytes = 5L * 1024 * 1024;

    public const long MaxExportBytes = 25L * 1024 * 1024;

    private static readonly HashSet<string> ImageTypes = new(StringComparer.OrdinalIgnoreCase) { "image/png", "image/jpeg", "image/gif", "image/webp" };

    public static bool IsImageType(string contentType) => ImageTypes.Contains(contentType);

    /// <summary>
    /// Whether <paramref name="format"/> shows an image of this type in place: HTML and Markdown every type above, Word
    /// PNG, JPEG and GIF, PDF PNG and JPEG (PDFsharp reads no other), JSON none. Any other image is listed by name.
    /// </summary>
    public static bool ShowsInPlace(ExportFormat format, string contentType) => format switch
    {
        ExportFormat.Html or ExportFormat.Markdown => IsImageType(contentType),
        ExportFormat.Word => contentType is "image/png" or "image/jpeg" or "image/gif",
        ExportFormat.Pdf => contentType is "image/png" or "image/jpeg",
        _ => false,
    };

    /// <summary>The kind of file people read: "PNG image", "PDF", "Word document".</summary>
    public static string Describe(string fileName, string contentType)
    {
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        return extension switch
        {
            "png" or "gif" or "bmp" or "webp" => $"{extension.ToUpperInvariant()} image",
            "jpg" or "jpeg" => "JPEG image",
            "tif" or "tiff" => "TIFF image",
            "pdf" => "PDF",
            "docx" or "doc" => "Word document",
            "xlsx" or "xls" => "Excel workbook",
            "pptx" or "ppt" => "PowerPoint presentation",
            "vsdx" => "Visio drawing",
            "zip" => "Zip archive",
            "csv" => "CSV file",
            "txt" or "log" => "Text file",
            "md" => "Markdown file",
            "msg" => "Outlook message",
            _ => contentType,
        };
    }

    /// <summary>The short type on a file's plate: "png", "pdf", or "file".</summary>
    public static string Extension(string fileName)
    {
        var extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        return extension.Length is > 0 and <= 4 && extension.All(char.IsAsciiLetterOrDigit) ? extension : "file";
    }
}
