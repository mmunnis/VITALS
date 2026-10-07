using PdfSharp.Drawing;
using Vitals.Core.Export;
using Vitals.Export.Pdf;

namespace Vitals.Export;

/// <summary>
/// Column widths for a data table in Word and PDF, sized as a browser sizes the HTML export's: each column wants its
/// longest line, and when they don't all fit, the room is shared out above each column's longest word. Data in the
/// monospaced font (a host name, an address) keeps to one line. The sample's IP, phone and link columns have fixed
/// widths. Text is measured with the fonts PDF exports embed. Widths are points.
/// </summary>
internal static class TableWidths
{
    public static double[] For(TableBlock table, double width, ExportTheme theme)
    {
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            return Widths(table, width, theme);
        }
    }

    private static double[] Widths(TableBlock table, double width, ExportTheme theme)
    {
        var headSemi = theme.SafeHeadingFont + PdfFonts.SemiBold;
        var body = theme.SafeBodyFont;
        var bodySemi = body + PdfFonts.SemiBold;
        var measure = XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
        double Measure(string text, string font, double size) => text.Length == 0 ? 0 : measure.MeasureString(text, new XFont(font, size)).Width;

        var count = table.Columns.Count;
        var widest = new double[count];
        var longestWord = new double[count];
        var fixedWidth = new double?[count];
        for (var i = 0; i < count; i++)
        {
            var column = table.Columns[i];
            fixedWidth[i] = column.Width switch
            {
                ColumnWidth.Ip => 84,
                ColumnWidth.Phone => 112.5,
                ColumnWidth.Link => 96,
                _ => null,
            };
            var header = Measure(column.Header.ToUpperInvariant(), headSemi, 9) + 6;
            widest[i] = header;
            longestWord[i] = header;
        }

        foreach (var row in table.Rows.OfType<ExportDataRow>())
        {
            for (var i = 0; i < count && i < row.Cells.Count; i++)
            {
                foreach (var (text, font, size, nowrap) in Pieces(row.Cells[i], body, bodySemi))
                {
                    var whole = Measure(text, font, size) + 6;
                    widest[i] = Math.Max(widest[i], whole);
                    var word = nowrap ? whole : text.Split(' ').Select(w => Measure(w, font, size) + 6).DefaultIfEmpty(0).Max();
                    longestWord[i] = Math.Max(longestWord[i], word);
                }
            }
        }

        var widths = new double[count];
        var auto = Enumerable.Range(0, count).Where(i => fixedWidth[i] is null).ToList();
        var free = width - fixedWidth.Sum(w => w ?? 0);
        foreach (var i in Enumerable.Range(0, count))
        {
            widths[i] = fixedWidth[i] ?? Math.Min(longestWord[i], free);
        }

        var floors = auto.Sum(i => widths[i]);
        if (floors >= free)
        {
            foreach (var i in auto)
            {
                widths[i] *= free / floors;
            }
        }
        else
        {
            // Each column grows towards its longest line; what is left after that goes to every column alike.
            var room = free - floors;
            var wanted = auto.Sum(i => Math.Max(0, widest[i] - widths[i]));
            foreach (var i in auto)
            {
                widths[i] += wanted <= 0 ? 0 : Math.Min(widest[i] - widths[i], room * ((widest[i] - widths[i]) / wanted));
            }

            var left = free - auto.Sum(i => widths[i]);
            foreach (var i in auto)
            {
                widths[i] += left / auto.Count;
            }
        }

        return widths;
    }

    /// <summary>The lines of a cell, each with the font it is set in; data in the monospaced font keeps to one line.</summary>
    private static IEnumerable<(string Text, string Font, double Size, bool NoWrap)> Pieces(IReadOnlyList<ExportInline> inlines, string body, string bodySemi)
    {
        var line = new List<(string Text, string Font, double Size, bool NoWrap)>();
        foreach (var inline in inlines.Append(LineBreak.Instance))
        {
            if (inline is LineBreak)
            {
                if (line.Count > 0)
                {
                    var font = line[0].Font;
                    yield return (string.Concat(line.Select(l => l.Text)), font, line.Max(l => l.Size), line.All(l => l.NoWrap));
                    line.Clear();
                }

                continue;
            }

            var (text, style) = inline switch
            {
                TextRun run => (run.Text, run.Style),
                LinkRun link => (link.Text, link.Style),
                _ => (string.Empty, TextStyle.None),
            };
            var mono = (style & (TextStyle.Mono | TextStyle.Code)) != 0;
            var muted = (style & TextStyle.Muted) != 0;
            line.Add((text, mono ? ExportFonts.MartianMono : (style & TextStyle.Bold) != 0 ? bodySemi : body, mono ? 8.25 : muted ? 9 : 9.75, mono && !text.Contains(' ', StringComparison.Ordinal) && text.Length <= 40));
        }
    }
}
