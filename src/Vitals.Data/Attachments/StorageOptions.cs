using System.Globalization;

namespace Vitals.Data.Attachments;

/// <summary>
/// Storage (spec 4.5): where attachments are kept on disk, how large they may be and which file types are allowed.
/// <see cref="AllowedExtensions"/> left unset means <see cref="DefaultExtensions"/>; set, it replaces them (case and a
/// leading dot are ignored). Every allowed extension must be one VITALS can check (<see cref="FileTypes"/>), and SVG,
/// HTML and similar types that run scripts in a browser can never be allowed.
/// </summary>
public sealed class StorageOptions
{
    public const string Section = "Storage";
    public const long MaxAllowedBytes = 1024L * 1024 * 1024;

    public static readonly IReadOnlyList<string> DefaultExtensions = ["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"];

    /// <summary>A relative path is relative to the API project folder (the content root), as for the SQLite database.</summary>
    public string AttachmentsPath { get; set; } = "App_Data/attachments";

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

        if (MaxAttachmentBytes is < 1 or > MaxAllowedBytes)
        {
            problems.Add($"{Section}:MaxAttachmentBytes must be from 1 to {MaxAllowedBytes.ToString(CultureInfo.InvariantCulture)}.");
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
}
