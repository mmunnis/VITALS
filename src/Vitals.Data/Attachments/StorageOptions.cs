using System.Globalization;

namespace Vitals.Data.Attachments;

/// <summary>
/// Storage (spec 4.5): how large attachments may be and which file types are allowed (the files themselves are kept in
/// the database), where they were kept on disk before, and where bulk exports are made.
/// <see cref="AllowedExtensions"/> left unset means <see cref="DefaultExtensions"/>; set, it replaces them (case and a
/// leading dot are ignored). Every allowed extension must be one VITALS can check (<see cref="FileTypes"/>), and SVG,
/// HTML and similar types that run scripts in a browser can never be allowed.
/// </summary>
public sealed class StorageOptions
{
    public const string Section = "Storage";
    public const long MaxAllowedBytes = 1024L * 1024 * 1024;

    /// <summary>The largest <see cref="MaxBulkExportBytes"/>: 64 GB.</summary>
    public const long MaxBulkExportLimit = 64L * 1024 * 1024 * 1024;

    public static readonly IReadOnlyList<string> DefaultExtensions = ["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"];

    /// <summary>
    /// The folder attachments were kept in before they moved into the database: read once, by the move of its files into
    /// the database, and never written or deleted. A relative path is relative to the API project folder (the content
    /// root), as for the SQLite database.
    /// </summary>
    public string AttachmentsPath { get; set; } = "App_Data/attachments";

    /// <summary>
    /// Where a bulk export's .zip waits to be downloaded (sub-project 3 spec 3c): a folder of its own, kept for at most a
    /// day; relative to the API project folder like <see cref="AttachmentsPath"/>.
    /// </summary>
    public string BulkExportsPath { get; set; } = "App_Data/bulk-exports";

    /// <summary>
    /// The largest a bulk export's .zip may grow (spec 3 section 8: a cap on large exports): one that passes it stops,
    /// saying so. 1 GB unless set.
    /// </summary>
    public long MaxBulkExportBytes { get; set; } = 1024L * 1024 * 1024;

    public long MaxAttachmentBytes { get; set; } = 25L * 1024 * 1024;

    public string[]? AllowedExtensions { get; set; }

    /// <summary>The allowed extensions, lower case and without a dot.</summary>
    public IReadOnlyList<string> Extensions =>
        (AllowedExtensions ?? [.. DefaultExtensions])
            .Select(e => e.Trim().TrimStart('.').ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>The size limit as people read it: "25 MB", "512 KB" or "1,000 bytes".</summary>
    public string MaxSizeText => Size(MaxAttachmentBytes);

    /// <summary>What is wrong with these settings, if anything, one sentence per problem.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(AttachmentsPath))
        {
            problems.Add($"{Section}:AttachmentsPath must name a folder.");
        }

        if (string.IsNullOrWhiteSpace(BulkExportsPath))
        {
            problems.Add($"{Section}:BulkExportsPath must name a folder.");
        }
        else if (!string.IsNullOrWhiteSpace(AttachmentsPath) && Overlap(AttachmentsPath, BulkExportsPath))
        {
            problems.Add($"{Section}:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it.");
        }

        if (MaxAttachmentBytes is < 1 or > MaxAllowedBytes)
        {
            problems.Add($"{Section}:MaxAttachmentBytes must be from 1 to {MaxAllowedBytes.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (MaxBulkExportBytes is < 1 or > MaxBulkExportLimit)
        {
            problems.Add($"{Section}:MaxBulkExportBytes must be from 1 to {MaxBulkExportLimit.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (Extensions.Count == 0)
        {
            problems.Add($"{Section}:AllowedExtensions must allow at least one file type.");
        }

        foreach (var extension in Extensions)
        {
            if (FileTypes.IsForbidden(extension))
            {
                problems.Add($"{Section}:AllowedExtensions may not include {extension}: files of that type can run scripts in a browser.");
            }
            else if (FileTypes.Find(extension) is null)
            {
                problems.Add($"{Section}:AllowedExtensions includes {extension}, which VITALS cannot check. Supported types: {string.Join(", ", FileTypes.Supported)}.");
            }
        }

        return problems;
    }

    public static string Size(long bytes) => bytes switch
    {
        _ when bytes >= 1024 * 1024 && bytes % (1024 * 1024) == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024 * 1024)} MB"),
        _ when bytes >= 1024 && bytes % 1024 == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes:N0} bytes"),
    };

    /// <summary>Whether two folders are the same, or one holds the other.</summary>
    private static bool Overlap(string first, string second)
    {
        static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        var (a, b) = (Full(first), Full(second));
        return a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }
}
