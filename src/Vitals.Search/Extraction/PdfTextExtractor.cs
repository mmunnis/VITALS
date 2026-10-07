using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Filters;
using UglyToad.PdfPig.Tokens;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>A file VITALS can't read, with the reason a person is told.</summary>
public sealed class UnreadableFileException(string message) : Exception(message);

/// <summary>
/// PDFs, with PdfPig: each page's words, in reading order, joined by spaces. Its streams are unpacked through
/// <see cref="CappedFilters"/>, so a compressed stream that would unpack past the file's cap stops the file before it
/// is unpacked; the pages read until then are kept. A PDF that needs a password isn't read.
/// </summary>
public sealed class PdfTextExtractor : ITextExtractor
{
    public IReadOnlyList<string> Extensions { get; } = ["pdf"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        var options = new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true, FilterProvider = new CappedFilters(budget) };
        PdfDocument pdf;
        try
        {
            pdf = PdfDocument.Open(content, options);
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new UnreadableFileException("The PDF is protected with a password, so its text isn't read.");
        }

        using (pdf)
        {
            var pages = new List<ExtractedPage>();
            var text = new StringBuilder();
            for (var number = 1; number <= pdf.NumberOfPages && !budget.Full && !budget.Stopped && !budget.OverUnpacked; number++)
            {
                try
                {
                    budget.Append(text, string.Join(' ', pdf.GetPage(number).GetWords().Select(w => w.Text)));
                }
                catch (TooLargeWhenUnpackedException) when (pages.Count > 0)
                {
                    // Keep the pages read before this one.
                    break;
                }

                WordTextExtractor.Finish(pages, text, number);
            }

            return pages;
        }
    }

    /// <summary>
    /// PdfPig's own filters, with the size of what Flate, LZW and run-length streams unpack to counted before they are
    /// unpacked (Flate by inflating into nothing, LZW by following its codes' lengths only, both up to what the budget
    /// has left; run-length from its length bytes), and checked again after. Every other filter (ASCII hex and 85,
    /// which only shrink, and pictures' filters, which reading text doesn't use) is counted after. Past the budget's cap
    /// the file stops.
    /// </summary>
    internal sealed class CappedFilters(TextBudget budget) : IFilterProvider
    {
        private static readonly IFilterProvider Inner = DefaultFilterProvider.Instance;

        public IReadOnlyList<IFilter> GetFilters(DictionaryToken dictionary) => Wrap(Inner.GetFilters(dictionary));

        public IReadOnlyList<IFilter> GetNamedFilters(IReadOnlyList<NameToken> names) => Wrap(Inner.GetNamedFilters(names));

        public IReadOnlyList<IFilter> GetAllFilters() => Wrap(Inner.GetAllFilters());

        private List<IFilter> Wrap(IReadOnlyList<IFilter> filters) => [.. filters.Select(f => (IFilter)new Capped(f, budget))];

        private sealed class Capped(IFilter inner, TextBudget budget) : IFilter
        {
            public bool IsSupported => inner.IsSupported;

            public Memory<byte> Decode(Memory<byte> input, DictionaryToken streamDictionary, IFilterProvider filterProvider, int filterIndex)
            {
                var measured = inner switch
                {
                    FlateFilter => FlateSize(input, budget.UnpackedLeft),
                    LzwFilter => LzwSize(input.Span, EarlyChange(streamDictionary, filterIndex), budget.UnpackedLeft),
                    RunLengthFilter => RunLengthSize(input.Span),
                    _ => 0,
                };
                budget.Unpacked(measured);
                var output = inner.Decode(input, streamDictionary, filterProvider, filterIndex);
                budget.Unpacked(Math.Max(0, output.Length - measured));
                return output;
            }
        }

        /// <summary>
        /// What a Flate stream inflates to, up to one byte past <paramref name="left"/>. Read as PdfPig reads it: the
        /// two-byte zlib header skipped. Broken data stops the count; PdfPig's own filter then decides.
        /// </summary>
        internal static long FlateSize(Memory<byte> input, long left)
        {
            if (input.Length <= 2)
            {
                return 0;
            }

            using var inflate = new DeflateStream(new MemoryStream(input[2..].ToArray(), writable: false), CompressionMode.Decompress);
            var buffer = new byte[64 * 1024];
            long total = 0;
            try
            {
                int read;
                while (total <= left && (read = inflate.Read(buffer)) > 0)
                {
                    total += read;
                }
            }
            catch (InvalidDataException)
            {
                // Counted as far as it goes.
            }

            return total;
        }

        /// <summary>
        /// What an LZW stream unpacks to, up to one byte past <paramref name="left"/>, following PdfPig's decoder code by
        /// code but keeping only each table entry's length (an entry is the one before it and one more byte), never the
        /// bytes themselves. Codes are 9 to 12 bits, so the first 4,096 entries are all a code can name.
        /// </summary>
        internal static long LzwSize(ReadOnlySpan<byte> input, bool earlyChange, long left)
        {
            const int Clear = 256;
            const int End = 257;
            var lengths = new long[4096];
            for (var i = 0; i < Clear; i++)
            {
                lengths[i] = 1;
            }

            var count = 258L;
            var codeBits = 9;
            var previous = -1;
            long total = 0;
            long bit = 0;
            var offset = earlyChange ? 0 : 1;
            while (total <= left)
            {
                if (bit + codeBits > input.Length * 8L)
                {
                    break;
                }

                var next = 0;
                for (var i = 0; i < codeBits; i++, bit++)
                {
                    next = (next << 1) | ((input[(int)(bit / 8)] >> (7 - (int)(bit % 8))) & 1);
                }

                if (next == End)
                {
                    break;
                }

                if (next == Clear)
                {
                    count = 258;
                    previous = -1;
                    codeBits = 9;
                    continue;
                }

                long length;
                if (next < count)
                {
                    length = lengths[next];
                    if (previous >= 0)
                    {
                        Add(lengths[previous] + 1);
                    }
                }
                else if (previous >= 0)
                {
                    length = lengths[previous] + 1;
                    Add(length);
                }
                else
                {
                    break;
                }

                total += length;
                previous = next;
                codeBits = count >= 2047 + offset ? 12 : count >= 1023 + offset ? 11 : count >= 511 + offset ? 10 : 9;
            }

            return total;

            void Add(long length)
            {
                if (count < lengths.Length)
                {
                    lengths[count] = length;
                }

                count++;
            }
        }

        /// <summary>The stream's LZW EarlyChange (1 unless it says otherwise).</summary>
        private static bool EarlyChange(DictionaryToken streamDictionary, int filterIndex) =>
            !(DecodeParameterResolver.GetFilterParameters(streamDictionary, filterIndex).TryGet(NameToken.EarlyChange, out var token)
                && token is NumericToken { Int: 0 });

        /// <summary>What a run-length stream unpacks to, from its length bytes alone.</summary>
        internal static long RunLengthSize(ReadOnlySpan<byte> input)
        {
            long total = 0;
            var i = 0;
            while (i < input.Length && input[i] != 128)
            {
                var length = input[i];
                if (length < 128)
                {
                    total += length + 1;
                    i += length + 2;
                }
                else
                {
                    total += 257 - length;
                    i += 2;
                }
            }

            return total;
        }
    }
}
