using System.Globalization;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Reads an attachment's text for search (sub-project 4 spec 4a) with the extractor for its type, within the caps:
/// at most 1 MB of text (the rest is left out and the file is Partial), the time limit (what was read by then is kept;
/// a reader that hasn't stopped soon after is abandoned and the file Failed), files of at most
/// <see cref="ExtractionLimits.MaxFileBytes"/>, and what a file may unpack to (the pages read before are kept). At most
/// <see cref="ExtractionLimits.MaxConcurrent"/> files are read at once, a reader keeping its turn until it has really
/// stopped (even one abandoned at the time limit); a file that can't get a turn in time is Busy, and read when VITALS
/// next starts. Images, archives, drawings and older Office files aren't read (NotRead). Any other problem makes the file
/// Failed, with a reason a person can read; the file is then searchable by its name only.
/// </summary>
public sealed class AttachmentTextExtractor : IAttachmentTextExtractor
{
    public const string BusyReason = "VITALS was busy reading other files; its text is read when VITALS next starts.";

    private static readonly string[] Images = ["png", "jpg", "jpeg", "gif", "webp", "bmp", "tif", "tiff"];

    private readonly Dictionary<string, ITextExtractor> _extractors;
    private readonly ExtractionLimits _limits;
    private readonly SemaphoreSlim _turns;

    public AttachmentTextExtractor()
        : this(Defaults(), ExtractionLimits.Default)
    {
    }

    public AttachmentTextExtractor(IEnumerable<ITextExtractor> extractors, ExtractionLimits limits)
    {
        _extractors = extractors.SelectMany(e => e.Extensions.Select(x => (Extension: x, Extractor: e))).ToDictionary(p => p.Extension, p => p.Extractor, StringComparer.Ordinal);
        _limits = limits;
        _turns = new SemaphoreSlim(limits.MaxConcurrent, limits.MaxConcurrent);
    }

    /// <summary>The extractors VITALS uses: PDF, Word, Excel, PowerPoint, and text, CSV, Markdown and log files.</summary>
    public static IReadOnlyList<ITextExtractor> Defaults() =>
        [new PdfTextExtractor(), new WordTextExtractor(), new ExcelTextExtractor(), new PowerPointTextExtractor(), new PlainTextExtractor()];

    public async Task<ExtractedText> ExtractAsync(string extension, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!_extractors.TryGetValue(extension, out var extractor))
        {
            return ExtractedText.NotRead(NotReadReason(extension));
        }

        if (await ReadAllAsync(content, cancellationToken) is not { } bytes)
        {
            return ExtractedText.NotRead(TooLargeReason());
        }

        if (!await _turns.WaitAsync(_limits.TimeLimit + _limits.Grace, cancellationToken))
        {
            return ExtractedText.Busy(BusyReason);
        }

        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_limits.TimeLimit);
        var budget = new TextBudget(_limits, deadline.Token);
        var work = Task.Run(() => extractor.Extract(bytes, budget), CancellationToken.None);

        // The turn is given back when the reader has really stopped, even after it was abandoned.
        _ = work.ContinueWith(
            t =>
            {
                _ = t.Exception;
                deadline.Dispose();
                _turns.Release();
            },
            TaskScheduler.Default);
        IReadOnlyList<ExtractedPage> pages;
        try
        {
            pages = await work.WaitAsync(_limits.TimeLimit + _limits.Grace, cancellationToken);
        }
        catch (TimeoutException)
        {
            return ExtractedText.Failed($"Reading it took longer than {Seconds(_limits.TimeLimit)}, so its text isn't searchable.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ExtractedText.Failed(FailureReason(ex));
        }

        if (budget.Cut)
        {
            return new ExtractedText(ExtractionStatus.Partial, $"Only the first {TextBudget.Size(_limits.MaxTextCharacters)} of its text is searchable.", pages);
        }

        if (budget.OverUnpacked)
        {
            return pages.Count == 0
                ? ExtractedText.Failed(TextBudget.TooLarge(_limits.MaxUnpackedBytes))
                : new ExtractedText(ExtractionStatus.Partial, $"Only the text read before it unpacked to more than {TextBudget.Size(_limits.MaxUnpackedBytes)} is searchable.", pages);
        }

        if (budget.WasStopped && !cancellationToken.IsCancellationRequested)
        {
            return pages.Count == 0
                ? ExtractedText.Failed($"Reading it took longer than {Seconds(_limits.TimeLimit)}, so its text isn't searchable.")
                : new ExtractedText(ExtractionStatus.Partial, $"Only the text read in the first {Seconds(_limits.TimeLimit)} is searchable.", pages);
        }

        return new ExtractedText(ExtractionStatus.Extracted, pages.Count == 0 ? "It has no text to search (a scan or pictures, perhaps)." : null, pages);
    }

    /// <summary>The whole file, read once; null when it is larger than <see cref="ExtractionLimits.MaxFileBytes"/>.</summary>
    private async Task<byte[]?> ReadAllAsync(Stream content, CancellationToken cancellationToken)
    {
        if (content.CanSeek)
        {
            var length = content.Length - content.Position;
            if (length > _limits.MaxFileBytes)
            {
                return null;
            }

            var bytes = new byte[length];
            await content.ReadExactlyAsync(bytes, cancellationToken);
            return bytes;
        }

        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        return copy.Length > _limits.MaxFileBytes ? null : copy.ToArray();
    }

    private string TooLargeReason() => $"Files larger than {TextBudget.Size(_limits.MaxFileBytes)} aren't read for search.";

    private static string NotReadReason(string extension) => extension switch
    {
        _ when Images.Contains(extension, StringComparer.Ordinal) => "Pictures aren't read for search (there is no OCR); only the file name is searchable.",
        "zip" => "Archives aren't opened for search; only the file name is searchable.",
        "vsdx" => "Visio drawings aren't read for search; only the file name is searchable.",
        "doc" or "xls" or "ppt" => $"Older Office files aren't read for search; save it as .{extension}x to make its text searchable.",
        "msg" => "Outlook messages aren't read for search; only the file name is searchable.",
        _ => $".{extension} files aren't read for search; only the file name is searchable.",
    };

    private static string FailureReason(Exception ex) => ex switch
    {
        TooLargeWhenUnpackedException or UnreadableFileException => ex.Message,
        _ => "The file couldn't be read (it may be damaged), so only its name is searchable.",
    };

    private static string Seconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.#} seconds");

}
