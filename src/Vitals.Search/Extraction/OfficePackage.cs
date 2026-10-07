using System.IO.Compression;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;

namespace Vitals.Search.Extraction;

/// <summary>
/// Reading Word, Excel and PowerPoint files safely. Before the Open XML SDK opens a package, <see cref="Check"/> reads
/// its zip directory: no part may say it unpacks to more than the file's whole unpack cap, and the package's own
/// bookkeeping (<c>[Content_Types].xml</c> and the relationships, which the SDK reads as it opens the file) must really
/// unpack to at most <see cref="ExtractionLimits.MaxPackagePartBytes"/> each. Parts are then read as a stream through
/// an <see cref="XmlReader"/> that refuses DTDs, while every byte unpacked counts against the budget, so a zip bomb
/// stops at the cap instead of filling memory. Text is taken from the reader a few thousand characters at a time
/// (<see cref="AppendValue"/>), so one enormous text node is never held whole.
/// </summary>
internal static class OfficePackage
{
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        CloseInput = true,
    };

    public static void Check(byte[] content, TextBudget budget)
    {
        var limits = budget.Limits;
        using var zip = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            if (budget.Stopped)
            {
                return;
            }

            if (entry.Length > limits.MaxUnpackedBytes)
            {
                throw new TooLargeWhenUnpackedException(TextBudget.TooLarge(limits.MaxUnpackedBytes));
            }

            if (entry.FullName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
                || entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))
            {
                using var stream = entry.Open();
                var buffer = new byte[64 * 1024];
                long total = 0;
                int read;
                while ((read = stream.Read(buffer)) > 0)
                {
                    total += read;
                    if (total > limits.MaxPackagePartBytes)
                    {
                        throw new TooLargeWhenUnpackedException(TextBudget.TooLarge(limits.MaxPackagePartBytes));
                    }
                }
            }
        }
    }

    /// <summary>A part's XML, read as it unpacks; each byte counts against the budget.</summary>
    public static XmlReader Read(OpenXmlPart part, TextBudget budget) =>
        XmlReader.Create(new CountingStream(part.GetStream(FileMode.Open, FileAccess.Read), budget), Settings);

    /// <summary>True every 1,024 nodes once the time limit has passed, so readers stop between nodes.</summary>
    public static bool TimeUp(ref int nodes, TextBudget budget) => (++nodes & 1023) == 0 && budget.Stopped;

    /// <summary>A text node's value, a chunk at a time, into the page through the budget. False once the budget is full.</summary>
    public static bool AppendValue(XmlReader reader, System.Text.StringBuilder page, TextBudget budget, char[] buffer)
    {
        int read;
        while (!budget.Full && (read = reader.ReadValueChunk(buffer, 0, buffer.Length)) > 0)
        {
            budget.Append(page, buffer.AsSpan(0, read));
        }

        return !budget.Full;
    }

    /// <summary>
    /// A text node's value, a chunk at a time, into <paramref name="value"/> up to <paramref name="max"/> characters; the
    /// rest is skipped and the file reported as cut.
    /// </summary>
    public static void AppendValue(XmlReader reader, System.Text.StringBuilder value, int max, TextBudget budget, char[] buffer)
    {
        int read;
        while ((read = reader.ReadValueChunk(buffer, 0, buffer.Length)) > 0)
        {
            var room = max - value.Length;
            if (read > room)
            {
                budget.MarkCut();
            }

            value.Append(buffer, 0, Math.Max(0, Math.Min(read, room)));
        }
    }

    /// <summary>A part's stream that counts what it unpacks against the budget.</summary>
    private sealed class CountingStream(Stream inner, TextBudget budget) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var read = inner.Read(buffer);
            budget.Unpacked(read);
            return read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
