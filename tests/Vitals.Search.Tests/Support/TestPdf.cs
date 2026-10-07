using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Vitals.Search.Tests.Support;

/// <summary>
/// Writes a small PDF: a page of Helvetica text per entry, each page's content a Flate stream (as most PDFs have), or
/// a raw content stream given whole (for a stream that unpacks to more than the cap).
/// </summary>
internal static class TestPdf
{
    public static byte[] Pages(params string[][] pages) =>
        Build(pages.Select(lines => Compress("BT /F1 12 Tf 72 720 Td 16 TL\n" + string.Concat(lines.Select(l => $"({Escape(l)}) Tj T*\n")) + "ET")).ToArray());

    /// <summary>One page whose content is <paramref name="content"/>, Flate compressed.</summary>
    public static byte[] OnePage(string content) => Build(Compress(content));

    /// <summary>A page for each content given whole, Flate compressed.</summary>
    public static byte[] PagesOf(params string[] contents) => Build([.. contents.Select(Compress)]);

    /// <summary>One page whose content is <paramref name="length"/> spaces, LZW compressed (each code says more than the last).</summary>
    public static byte[] OneLzwPage(int length) => Build("/LZWDecode", Lzw((byte)' ', length));

    /// <summary>A PDF that needs the password "harbor" to be opened.</summary>
    public static byte[] Protected()
    {
        var document = new PdfSharp.Pdf.PdfDocument();
        document.AddPage();
        document.SecuritySettings.UserPassword = "harbor";
        document.SecuritySettings.OwnerPassword = "harbor-owner";
        using var stream = new MemoryStream();
        document.Save(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// LZW as PDFs use it (EarlyChange 1, most significant bit first) for a run of one byte: each code names one byte
    /// more than the one before, so a few kilobytes say many megabytes. The table starts again before it is full.
    /// </summary>
    private static byte[] Lzw(byte value, int length)
    {
        var bits = new List<bool>();
        var next = 258;
        var width = 9;
        void Emit(int code)
        {
            while (next >= (1 << width) && width < 12)
            {
                width++;
            }

            for (var i = width - 1; i >= 0; i--)
            {
                bits.Add(((code >> i) & 1) == 1);
            }
        }

        Emit(256);
        var codes = new Dictionary<int, int>();
        var run = 0;
        for (var i = 0; i < length; i++)
        {
            if (run == 0 || codes.ContainsKey(run + 1))
            {
                run++;
                continue;
            }

            Emit(run == 1 ? value : codes[run]);
            codes[run + 1] = next++;
            if (next >= 4094)
            {
                Emit(256);
                codes.Clear();
                next = 258;
                width = 9;
            }

            run = 1;
        }

        Emit(run == 1 ? value : codes[run]);
        next++;
        Emit(257);
        var bytes = new byte[(bits.Count + 7) / 8];
        for (var i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                bytes[i / 8] |= (byte)(0x80 >> (i % 8));
            }
        }

        return bytes;
    }

    private static byte[] Compress(string content)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            zlib.Write(Encoding.Latin1.GetBytes(content));
        }

        return output.ToArray();
    }

    private static byte[] Build(params byte[][] contents) => Build("/FlateDecode", contents);

    private static byte[] Build(string filter, params byte[][] contents)
    {
        var objects = new SortedDictionary<int, byte[]>
        {
            [1] = Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            [3] = Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
        };
        var kids = new List<string>();
        var number = 4;
        foreach (var content in contents)
        {
            objects[number] = Encoding.ASCII.GetBytes($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {number + 1} 0 R >>");
            objects[number + 1] = [.. Encoding.ASCII.GetBytes($"<< /Length {content.Length} /Filter {filter} >>\nstream\n"), .. content, .. "\nendstream"u8];
            kids.Add($"{number} 0 R");
            number += 2;
        }

        objects[2] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(' ', kids)}] /Count {contents.Length} >>");
        using var pdf = new MemoryStream();
        pdf.Write("%PDF-1.7\n"u8);
        var offsets = new Dictionary<int, long>();
        foreach (var (key, body) in objects)
        {
            offsets[key] = pdf.Position;
            pdf.Write(Encoding.ASCII.GetBytes($"{key} 0 obj\n"));
            pdf.Write(body);
            pdf.Write("\nendobj\n"u8);
        }

        var xref = pdf.Position;
        var size = objects.Keys.Max() + 1;
        var table = new StringBuilder($"xref\n0 {size}\n0000000000 65535 f \n");
        for (var key = 1; key < size; key++)
        {
            table.Append(CultureInfo.InvariantCulture, $"{offsets[key]:D10} 00000 n \n");
        }

        table.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {size} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        pdf.Write(Encoding.ASCII.GetBytes(table.ToString()));
        return pdf.ToArray();
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
}
