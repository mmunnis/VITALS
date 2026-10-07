using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Reads the text of one type of file (spec 4: "ITextExtractor, one per file type"). It returns the pages it read,
/// stopping when the budget is full or stopped; it may throw for a file it can't read (the caller says why).
/// </summary>
public interface ITextExtractor
{
    /// <summary>The extensions it reads, lower case and without a dot.</summary>
    IReadOnlyList<string> Extensions { get; }

    IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget);
}
