using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Vitals.Data.Attachments;

/// <summary>A file type VITALS accepts: its content type, whether browsers may show it inline, and how its content is recognised.</summary>
public sealed record FileType(string Extension, string ContentType, bool Inline, Func<Stream, bool> Matches);

/// <summary>
/// The file types attachments can have (spec 4.5). The content type is always derived from the extension, never taken
/// from the upload, and the file's content must match its extension (its signature, or for Office files the parts of
/// the package). Only PNG, JPEG, GIF and WebP images are shown inline; everything else is a download. Types that can
/// run scripts in a browser (SVG, HTML and the like) are never accepted, whatever the configuration says.
/// </summary>
public static class FileTypes
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Compound = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] ZipLocal = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] ZipEmpty = [0x50, 0x4B, 0x05, 0x06];
    private static readonly byte[] ZipEnd = ZipEmpty;

    /// <summary>More entries, or a larger directory, than any real Office file has: reading them would only cost memory.</summary>
    private const int MaxPackageEntries = 10_000;
    private const long MaxPackageDirectoryBytes = 4 * 1024 * 1024;

    private static readonly string[] Forbidden = ["svg", "svgz", "html", "htm", "xhtml", "xht", "shtml", "mht", "mhtml", "xml", "xsl", "js", "mjs"];

    private static readonly FileType[] All =
    [
        new("png", "image/png", true, s => StartsWith(s, Png)),
        new("jpg", "image/jpeg", true, s => StartsWith(s, Jpeg)),
        new("jpeg", "image/jpeg", true, s => StartsWith(s, Jpeg)),
        new("gif", "image/gif", true, s => StartsWith(s, "GIF87a"u8) || StartsWith(s, "GIF89a"u8)),
        new("webp", "image/webp", true, s => StartsWith(s, "RIFF"u8) && StartsWith(s, "WEBP"u8, offset: 8)),
        new("bmp", "image/bmp", false, s => StartsWith(s, "BM"u8)),
        new("tif", "image/tiff", false, IsTiff),
        new("tiff", "image/tiff", false, IsTiff),
        new("pdf", "application/pdf", false, s => Contains(s, "%PDF-"u8, within: 1024)),
        new("zip", "application/zip", false, s => IsPackage(s, null)),
        new("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", false, s => IsPackage(s, "word/")),
        new("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", false, s => IsPackage(s, "xl/")),
        new("pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation", false, s => IsPackage(s, "ppt/")),
        new("vsdx", "application/vnd.ms-visio.drawing", false, s => IsPackage(s, "visio/")),
        new("doc", "application/msword", false, s => StartsWith(s, Compound)),
        new("xls", "application/vnd.ms-excel", false, s => StartsWith(s, Compound)),
        new("ppt", "application/vnd.ms-powerpoint", false, s => StartsWith(s, Compound)),
        new("msg", "application/vnd.ms-outlook", false, s => StartsWith(s, Compound)),
        new("txt", "text/plain", false, IsText),
        new("log", "text/plain", false, IsText),
        new("csv", "text/csv", false, IsText),
        new("md", "text/markdown", false, IsText),
    ];

    private static readonly Dictionary<string, FileType> Types = All.ToDictionary(t => t.Extension, StringComparer.Ordinal);

    /// <summary>Every extension VITALS can check, in the order above.</summary>
    public static IReadOnlyList<string> Supported { get; } = [.. All.Select(t => t.Extension)];

    public static FileType? Find(string extension) => Types.GetValueOrDefault(extension.ToLowerInvariant());

    public static bool IsForbidden(string extension) => Forbidden.Contains(extension.ToLowerInvariant(), StringComparer.Ordinal);

    /// <summary>
    /// The name a browser may be given: the last segment of the uploaded name, without control characters or any
    /// invisible formatting character (bidirectional controls, zero-width characters, byte order marks, soft hyphens: all
    /// can disguise an extension), trimmed of spaces and dots, and at most 255 characters with its extension kept. Null
    /// when nothing is left.
    /// </summary>
    public static string? CleanFileName(string? name)
    {
        if (name is null)
        {
            return null;
        }

        var last = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        var kept = new StringBuilder(last.Length);
        foreach (var rune in last.EnumerateRunes())
        {
            if (!Rune.IsControl(rune) && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format)
            {
                kept.Append(rune.ToString());
            }
        }

        // Trimming one thing can uncover another ("evil.png. ." ends in a dot only after the space is gone).
        var clean = kept.ToString();
        string previous;
        do
        {
            previous = clean;
            clean = clean.Trim().TrimEnd('.');
        }
        while (clean != previous);

        if (clean.Length == 0)
        {
            return null;
        }

        if (clean.Length > Entities.ColumnLengths.FileName)
        {
            var extension = Path.GetExtension(clean);
            extension = extension.Length > 20 ? string.Empty : extension;
            clean = Text.Truncate(clean[..^extension.Length], Entities.ColumnLengths.FileName - extension.Length) + extension;
        }

        return clean;
    }

    /// <summary>The extension of a cleaned file name, lower case and without the dot ("" when there is none).</summary>
    public static string ExtensionOf(string fileName) => Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    private static bool StartsWith(Stream stream, ReadOnlySpan<byte> expected, int offset = 0)
    {
        var buffer = new byte[offset + expected.Length];
        stream.Position = 0;
        return stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) == buffer.Length
            && buffer.AsSpan(offset).SequenceEqual(expected);
    }

    private static bool Contains(Stream stream, ReadOnlySpan<byte> expected, int within)
    {
        var buffer = new byte[within];
        stream.Position = 0;
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return buffer.AsSpan(0, read).IndexOf(expected) >= 0;
    }

    /// <summary>
    /// Reads the end-of-central-directory record (the last 22 bytes, or before a comment of up to 65,535 bytes) and checks
    /// the entry count and the directory's size, and that the directory lies in this file. A Zip64 archive is refused
    /// (whichever of its end-record fields point at the Zip64 records: the count, the offset or the disk number): no
    /// Office file needs one.
    /// </summary>
    private static bool HasSmallDirectory(Stream stream)
    {
        const int recordBytes = 22;
        var tail = (int)Math.Min(stream.Length, recordBytes + ushort.MaxValue);
        if (tail < recordBytes)
        {
            return false;
        }

        var buffer = new byte[tail];
        stream.Position = stream.Length - tail;
        stream.ReadExactly(buffer);
        for (var i = tail - recordBytes; i >= 0; i--)
        {
            if (buffer.AsSpan(i, 4).SequenceEqual(ZipEnd))
            {
                var disk = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(i + 4));
                var entries = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(i + 10));
                var size = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(i + 12));
                var offset = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(i + 16));
                var position = stream.Length - tail + i;

                // The directory must lie, in full, before this record in this one file: an offset of 0xFFFFFFFF (or a
                // disk number of 0xFFFF) sends the reader to Zip64 records that were never measured.
                return disk == 0 && entries <= MaxPackageEntries && size <= MaxPackageDirectoryBytes
                    && offset != uint.MaxValue && (long)offset + size <= position;
            }
        }

        return false;
    }

    private static bool IsTiff(Stream stream) => StartsWith(stream, "II*\0"u8) || StartsWith(stream, "MM\0*"u8);

    /// <summary>Text: no NUL byte in the first 8 KB, unless it starts with a UTF-16 byte order mark.</summary>
    private static bool IsText(Stream stream)
    {
        if (StartsWith(stream, [0xFF, 0xFE]) || StartsWith(stream, [0xFE, 0xFF]))
        {
            return true;
        }

        var buffer = new byte[8192];
        stream.Position = 0;
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return buffer.AsSpan(0, read).IndexOf((byte)0) < 0;
    }

    /// <summary>
    /// A ZIP archive whose central directory is of a plausible size (at most 10,000 entries and 4 MB, in one file, no
    /// Zip64) and can be read; for an Office package, one that also holds [Content_Types].xml and parts under
    /// <paramref name="folder"/> and no macro project (<c>vbaProject.bin</c>). Only the directory is read; nothing is
    /// decompressed.
    /// </summary>
    private static bool IsPackage(Stream stream, string? folder)
    {
        if (!StartsWith(stream, ZipLocal) && !StartsWith(stream, ZipEmpty))
        {
            return false;
        }

        if (!HasSmallDirectory(stream))
        {
            return false;
        }

        try
        {
            stream.Position = 0;
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

            // The directory is read when the entries are first asked for: a plain zip must be read too, or any bytes
            // that start with the right signature and end with an end record would pass.
            _ = zip.Entries.Count;
            return folder is null
                || (zip.Entries.Any(e => e.FullName == "[Content_Types].xml")
                    && zip.Entries.Any(e => e.FullName.StartsWith(folder, StringComparison.Ordinal))
                    && !zip.Entries.Any(e => e.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)));
        }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or ArgumentException)
        {
            // Not a readable archive, whatever its first bytes say.
            return false;
        }
    }
}
