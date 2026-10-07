using System.Globalization;
using System.Text;

namespace Vitals.Search.Extraction;

/// <summary>A file that unpacks to more than <see cref="ExtractionLimits.MaxUnpackedBytes"/> (or a package part past its own cap).</summary>
public sealed class TooLargeWhenUnpackedException(string message) : Exception(message);

/// <summary>
/// What one file's reading may still use: characters of text, bytes unpacked, and time (a token cancelled at the time
/// limit). Readers add text a piece at a time and stop when <see cref="Full"/> or <see cref="Stopped"/>; text is kept
/// clean (control characters and broken surrogate pairs become spaces).
/// </summary>
public sealed class TextBudget(ExtractionLimits limits, CancellationToken token)
{
    private int _characters = limits.MaxTextCharacters;
    private long _unpacked = limits.MaxUnpackedBytes;

    public ExtractionLimits Limits => limits;

    private bool _overflowed;
    private bool _dropped;

    /// <summary>True once text past the cap has been offered: the reader stops, and the file is Partial.</summary>
    public bool Full => _overflowed;

    /// <summary>True once the time limit has passed: the reader stops, and keeps what it has.</summary>
    public bool Stopped
    {
        get
        {
            WasStopped |= token.IsCancellationRequested;
            return WasStopped;
        }
    }

    /// <summary>True when a reader was told to stop (it then returned early), as opposed to finishing in time.</summary>
    public bool WasStopped { get; private set; }

    /// <summary>True when some text was left out: past the text cap, or held back by a reader's own cap.</summary>
    public bool Cut => _overflowed || _dropped;

    /// <summary>Appends <paramref name="text"/> to <paramref name="page"/>, cleaned and cut at the cap. False once text past the cap was offered.</summary>
    public bool Append(StringBuilder page, ReadOnlySpan<char> text)
    {
        if (_characters <= 0)
        {
            _overflowed |= !text.IsEmpty;
            return !_overflowed;
        }

        var take = Math.Min(text.Length, _characters);
        for (var i = 0; i < take; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                if (i + 1 >= take)
                {
                    // A pair cut by the cap is dropped whole.
                    take = i;
                    break;
                }

                page.Append(c).Append(text[i + 1]);
                i++;
                continue;
            }

            page.Append(c switch
            {
                '\n' or '\t' => c,
                '\r' => '\n',
                _ when char.IsSurrogate(c) => ' ',
                _ when char.GetUnicodeCategory(c) is UnicodeCategory.Control => ' ',
                _ => c,
            });
        }

        _characters -= take;
        if (take < text.Length)
        {
            _overflowed = true;
        }

        return !_overflowed;
    }

    /// <summary>Records that text was left out by a reader's own cap (a cell, the shared strings); reading goes on.</summary>
    public void MarkCut() => _dropped = true;

    /// <summary>What may still be unpacked.</summary>
    public long UnpackedLeft => _unpacked;

    /// <summary>True once the file has unpacked to more than its cap: readers stop, keeping the pages read before.</summary>
    public bool OverUnpacked { get; private set; }

    /// <summary>Counts bytes a reader has unpacked; past the cap it throws <see cref="TooLargeWhenUnpackedException"/>.</summary>
    public void Unpacked(long bytes)
    {
        _unpacked -= bytes;
        if (_unpacked < 0)
        {
            OverUnpacked = true;
            throw new TooLargeWhenUnpackedException(TooLarge(limits.MaxUnpackedBytes));
        }
    }

    public static string TooLarge(long bytes) => $"The file unpacks to more than {Size(bytes)}, so its text isn't read.";

    /// <summary>A size as people read it: "1 MB", "64 KB" or "100 bytes".</summary>
    public static string Size(long bytes) => bytes switch
    {
        >= 1024 * 1024 when bytes % (1024 * 1024) == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024 * 1024)} MB"),
        >= 1024 when bytes % 1024 == 0 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes:N0} bytes"),
    };
}
