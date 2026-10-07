namespace Vitals.Core.Search;

/// <summary>How reading an attachment's text went (sub-project 4 spec 4a, "Attachment text").</summary>
public enum ExtractionStatus
{
    /// <summary>Every page's text was read.</summary>
    Extracted,

    /// <summary>Some text was read, then a cap stopped it (1 MB of text, or the time limit); the reason says which.</summary>
    Partial,

    /// <summary>The file couldn't be read (damaged, protected, or too large once unpacked); it is searchable by name only.</summary>
    Failed,

    /// <summary>VITALS doesn't read text from this type of file (images, archives, drawings); it is searchable by name only.</summary>
    NotRead,

    /// <summary>VITALS was too busy reading other files; the file is read when VITALS next starts (the one-off pass).</summary>
    Busy,
}

/// <summary>
/// One page of a PDF or Word document, one sheet of a workbook or one slide of a presentation (numbered from 1, a sheet
/// with its name). A text, CSV or Markdown file is one page.
/// </summary>
public sealed record ExtractedPage(int Number, string? Name, string Text);

/// <summary>An attachment's text, page by page, and how reading it went.</summary>
public sealed record ExtractedText(ExtractionStatus Status, string? Reason, IReadOnlyList<ExtractedPage> Pages)
{
    public static ExtractedText NotRead(string reason) => new(ExtractionStatus.NotRead, reason, []);

    public static ExtractedText Failed(string reason) => new(ExtractionStatus.Failed, reason, []);

    public static ExtractedText Busy(string reason) => new(ExtractionStatus.Busy, reason, []);
}

/// <summary>
/// Reads the text of an attachment for search (spec 4a): PDF, Word, Excel, PowerPoint, text, CSV and Markdown files.
/// Never throws for a file it can't read: the result says why instead.
/// </summary>
public interface IAttachmentTextExtractor
{
    /// <summary>Reads <paramref name="content"/>, a file with the extension <paramref name="extension"/> (lower case, no dot).</summary>
    Task<ExtractedText> ExtractAsync(string extension, Stream content, CancellationToken cancellationToken = default);
}
