using System.Text;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>Text, CSV, Markdown and log files, read as UTF-8 (a byte order mark is skipped; bytes that aren't UTF-8 become U+FFFD), as one page.</summary>
public sealed class PlainTextExtractor : ITextExtractor
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    public IReadOnlyList<string> Extensions { get; } = ["txt", "csv", "md", "log"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        var start = content.AsSpan().StartsWith("﻿"u8) ? 3 : 0;

        // No more bytes than can hold the characters kept: four bytes always decode to at least one character, so a
        // longer file still fills the budget, and is reported as cut.
        var length = (int)Math.Min(content.Length - start, (long)budget.Limits.MaxTextCharacters * 4);
        var page = new StringBuilder();
        budget.Append(page, Utf8.GetString(content, start, length));
        var pages = new List<ExtractedPage>();
        WordTextExtractor.Finish(pages, page, 1);
        return pages;
    }
}
