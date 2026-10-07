namespace Vitals.Search.Extraction;

/// <summary>
/// The caps on reading one attachment's text (sub-project 4 spec 4a, "Caps"): 1 MB of text, a time limit, the size of
/// file read at all, and how much a file may unpack to (an Office file's parts, a PDF's compressed streams), so a small
/// hostile file can't use gigabytes of memory.
/// </summary>
public sealed record ExtractionLimits
{
    public static ExtractionLimits Default { get; } = new();

    /// <summary>The text kept from one file: 1 MB of characters (spec 4a).</summary>
    public int MaxTextCharacters { get; init; } = 1024 * 1024;

    /// <summary>How long reading one file may take; what was read by then is kept.</summary>
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>How much longer a reader that hasn't stopped at the time limit is waited for before it is abandoned.</summary>
    public TimeSpan Grace { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Larger files aren't read at all (the default upload limit is 25 MB).</summary>
    public long MaxFileBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>All that one file's parts or streams may unpack to, together (a 1 MB text cap needs far less).</summary>
    public long MaxUnpackedBytes { get; init; } = 64L * 1024 * 1024;

    /// <summary>How many files are read at once on this server; others wait their turn.</summary>
    public int MaxConcurrent { get; init; } = 2;

    /// <summary>What an Office file's package bookkeeping (its content types and relationships) may unpack to, each.</summary>
    public long MaxPackagePartBytes { get; init; } = 1024 * 1024;
}
