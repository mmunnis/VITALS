using System.Buffers.Binary;
using System.Collections.Concurrent;
using PdfSharp.Fonts;

namespace Vitals.Export.Pdf;

/// <summary>
/// The fonts PDF exports embed (sub-project 3 spec 3b, 8): the app's families as TrueType files from their upstream
/// releases (SIL Open Font License 1.1, licences in <c>src/Vitals.Export/Fonts/</c>), because PDFsharp needs TTF or OTF and
/// the app's own <c>@fontsource</c> files are WOFF2. PDFsharp's font settings are global, so <see cref="Register"/> sets
/// this resolver once for the process; every family a PDF export names is resolved here, and anything else falls back to
/// Public Sans. MigraDoc knows a family's regular and bold weights only, so the weight between them is a family of its
/// own: "Public Sans SemiBold" (600), "Barlow Condensed SemiBold" (600) and "Martian Mono SemiBold" (Martian Mono's 500).
/// Italics are slanted by PDFsharp: no italic face is shipped. <see cref="Covers"/> says which characters a face can draw.
/// </summary>
internal sealed class PdfFonts : IFontResolver
{
    public const string SemiBold = " SemiBold";

    /// <summary>Each face file VITALS ships, with its SHA-256 as it came from upstream (checked by the tests).</summary>
    public static IReadOnlyDictionary<string, string> Files { get; } = new Dictionary<string, string>
    {
        ["BarlowCondensed-Medium"] = "ec9eb41e2eb21a78bb645498455664d4d97f2374e60430b5f094e71d43c26a0f",
        ["BarlowCondensed-SemiBold"] = "0dae49e31a5dd598184b8ed18ed877f9280e07c4cc3fa7c2cad25a5e7d8a3ad4",
        ["BarlowCondensed-Bold"] = "e4fd0ebbc8b4346229f5c409f34e052b5e0d7fbcb7a7c4c30f7c5d334b4953b2",
        ["PublicSans-Regular"] = "b577e9bc9887284e90aae5ad0699689ce36b5cd96207efbec68f77f8aed88379",
        ["PublicSans-SemiBold"] = "9f537d607dc78450841dc31c401e3c4ba7a0ba7217e8b34c1be684a983806399",
        ["PublicSans-Bold"] = "bddd96a0bcd49b292524b4beff57d770ce97482fb3f84b788959422e06b863a6",
        ["MartianMono-StdRg"] = "7ccf33cd01e123d9bf0e0da695440351550c70e572951455a84d22cf55e1d9b4",
        ["MartianMono-StdMd"] = "d4f2b5f9c2a389d1e559ab90fc3b2a121aa3e43838e8129fed229f5c07dc6236",
    };

    /// <summary>The face of each family's regular and bold weight.</summary>
    private static readonly Dictionary<string, (string Regular, string Bold)> Families = new(StringComparer.OrdinalIgnoreCase)
    {
        [ExportFonts.BarlowCondensed] = ("BarlowCondensed-Medium", "BarlowCondensed-Bold"),
        [ExportFonts.BarlowCondensed + SemiBold] = ("BarlowCondensed-SemiBold", "BarlowCondensed-Bold"),
        [ExportFonts.PublicSans] = ("PublicSans-Regular", "PublicSans-Bold"),
        [ExportFonts.PublicSans + SemiBold] = ("PublicSans-SemiBold", "PublicSans-Bold"),
        [ExportFonts.MartianMono] = ("MartianMono-StdRg", "MartianMono-StdMd"),
        [ExportFonts.MartianMono + SemiBold] = ("MartianMono-StdMd", "MartianMono-StdMd"),
    };

    private static readonly ConcurrentDictionary<string, byte[]> Loaded = new(StringComparer.Ordinal);

    private static readonly ConcurrentDictionary<string, HashSet<int>> Covered = new(StringComparer.Ordinal);

    private static readonly Lock Gate = new();

    private static bool _registered;

    public static PdfFonts Instance { get; } = new();

    /// <summary>
    /// Held by everything that lays out or measures text with PDFsharp (a PDF, a Word table's widths, an on-call page's
    /// fit) or decodes a picture with it: PDFsharp's font caches aren't safe across threads, and two exports made at once
    /// came out laid out differently (words run together, a page longer than it fits). Exports are made one at a time.
    /// </summary>
    public static Lock Layout { get; } = new();

    /// <summary>Sets this resolver as PDFsharp's, once for the process, before any font is used.</summary>
    public static void Register()
    {
        lock (Gate)
        {
            if (!_registered)
            {
                GlobalFontSettings.FontResolver = Instance;
                _registered = true;
            }
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
    {
        var faces = Families.TryGetValue(familyName, out var known) ? known : Families[ExportFonts.PublicSans];
        return new FontResolverInfo(bold ? faces.Bold : faces.Regular, mustSimulateBold: false, mustSimulateItalic: italic);
    }

    public byte[]? GetFont(string faceName) => Files.ContainsKey(faceName) ? Loaded.GetOrAdd(faceName, Read) : null;

    /// <summary>The face a family's regular or bold weight is set in.</summary>
    public static string FaceOf(string family, bool bold) => Instance.ResolveTypeface(family, bold, italic: false)!.FaceName;

    /// <summary>Whether a face has a glyph for the character (from its <c>cmap</c> table).</summary>
    public static bool Covers(string face, int codePoint) => Covered.GetOrAdd(face, f => CodePoints(Read(f))).Contains(codePoint);

    /// <summary>
    /// The characters a TrueType font maps to a glyph: its Windows Unicode <c>cmap</c> subtable, format 12 (full
    /// repertoire) or format 4 (the Basic Multilingual Plane).
    /// </summary>
    internal static HashSet<int> CodePoints(byte[] font)
    {
        var bytes = font.AsSpan();
        var points = new HashSet<int>();
        var tables = BinaryPrimitives.ReadUInt16BigEndian(bytes[4..]);
        var cmap = -1;
        for (var i = 0; i < tables; i++)
        {
            var entry = 12 + (16 * i);
            if (bytes.Slice(entry, 4).SequenceEqual("cmap"u8))
            {
                cmap = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes[(entry + 8)..]);
            }
        }

        if (cmap < 0)
        {
            return points;
        }

        int? format4 = null;
        int? format12 = null;
        var subtables = BinaryPrimitives.ReadUInt16BigEndian(bytes[(cmap + 2)..]);
        for (var i = 0; i < subtables; i++)
        {
            var record = cmap + 4 + (8 * i);
            var (platform, encoding) = (BinaryPrimitives.ReadUInt16BigEndian(bytes[record..]), BinaryPrimitives.ReadUInt16BigEndian(bytes[(record + 2)..]));
            var at = cmap + (int)BinaryPrimitives.ReadUInt32BigEndian(bytes[(record + 4)..]);
            var format = BinaryPrimitives.ReadUInt16BigEndian(bytes[at..]);
            if (platform == 3 && encoding == 10 && format == 12)
            {
                format12 = at;
            }
            else if (platform == 3 && encoding == 1 && format == 4)
            {
                format4 = at;
            }
        }

        if (format12 is { } table12)
        {
            var groups = BinaryPrimitives.ReadUInt32BigEndian(bytes[(table12 + 12)..]);
            for (var g = 0; g < groups; g++)
            {
                var group = table12 + 16 + (12 * g);
                var (start, end) = (BinaryPrimitives.ReadUInt32BigEndian(bytes[group..]), BinaryPrimitives.ReadUInt32BigEndian(bytes[(group + 4)..]));
                for (var c = start; c <= end && c <= 0x10FFFF; c++)
                {
                    points.Add((int)c);
                }
            }
        }
        else if (format4 is { } table4)
        {
            var segments = BinaryPrimitives.ReadUInt16BigEndian(bytes[(table4 + 6)..]) / 2;
            var ends = table4 + 14;
            var starts = ends + (2 * segments) + 2;
            var deltas = starts + (2 * segments);
            var offsets = deltas + (2 * segments);
            for (var s = 0; s < segments; s++)
            {
                int end = BinaryPrimitives.ReadUInt16BigEndian(bytes[(ends + (2 * s))..]);
                int start = BinaryPrimitives.ReadUInt16BigEndian(bytes[(starts + (2 * s))..]);
                int delta = BinaryPrimitives.ReadInt16BigEndian(bytes[(deltas + (2 * s))..]);
                int offset = BinaryPrimitives.ReadUInt16BigEndian(bytes[(offsets + (2 * s))..]);
                for (var c = start; c <= end && c != 0xFFFF; c++)
                {
                    var glyph = offset == 0
                        ? (c + delta) & 0xFFFF
                        : BinaryPrimitives.ReadUInt16BigEndian(bytes[(offsets + (2 * s) + offset + (2 * (c - start)))..]) is var raw && raw != 0 ? (raw + delta) & 0xFFFF : 0;
                    if (glyph != 0)
                    {
                        points.Add(c);
                    }
                }
            }
        }

        return points;
    }

    /// <summary>A face file's bytes from the assembly.</summary>
    internal static byte[] Read(string faceName)
    {
        var name = $"Vitals.Export.Fonts.{faceName}.ttf";
        using var stream = typeof(PdfFonts).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing from the Vitals.Export assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
