using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export;

/// <summary>
/// What Word and PDF exports share about printed text: text either format can hold, places a long word may break, and
/// whether a value is short enough to sit in a table row. A table row never splits across pages (MigraDoc can't split
/// one and cuts off what doesn't fit; Word hides what doesn't fit in a row kept whole), so a long value flows under its
/// label instead, and a table with a very long cell is written as lines.
/// </summary>
internal static class Printed
{
    /// <summary>The most text a field's value may hold to stay in a table row.</summary>
    public const int RowCharacters = 800;

    /// <summary>The most lines (paragraphs, line breaks, list items, code lines) a value may hold to stay in a table row.</summary>
    public const int RowLines = 16;

    /// <summary>The most text a data table's cell may hold before the table is written as lines.</summary>
    public const int CellCharacters = 1200;

    /// <summary>
    /// Text XML and PDF can hold: tabs become four spaces; control characters, unpaired surrogates and the noncharacters
    /// U+FFFE and U+FFFF are dropped.
    /// </summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var clean = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\t')
            {
                clean.Append("    ");
            }
            else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                clean.Append(c).Append(text[++i]);
            }
            else if (!char.IsControl(c) && !char.IsSurrogate(c) && c is not '\uFFFE' and not '\uFFFF')
            {
                clean.Append(c);
            }
        }

        return clean.ToString();
    }

    /// <summary>At most <paramref name="length"/> characters, ending "…" when cut; never between the halves of a surrogate pair.</summary>
    public static string Clip(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        var cut = length - 1;
        if (char.IsLowSurrogate(text[cut]))
        {
            cut--;
        }

        return text[..cut].TrimEnd() + "…";
    }

    /// <summary>
    /// A long word (an address, a thumbprint, a path) with places it may break: PDF lines break only at spaces and
    /// hyphens, so a zero-width space (neither drawn nor extracted) follows the punctuation in any word over 24
    /// characters, and every 24th character of one without any; never inside a surrogate pair.
    /// </summary>
    public static string Breakable(string text)
    {
        if (text.Length <= 24)
        {
            return text;
        }

        var result = new StringBuilder(text.Length + 8);
        var run = 0;
        foreach (var c in text)
        {
            result.Append(c);
            run = char.IsWhiteSpace(c) ? 0 : run + 1;
            if (!char.IsHighSurrogate(c) && (c is '.' or '@' or '/' or ':' or '_' or '?' or '&' or '=' or '\\' || run >= 24))
            {
                result.Append('\u200B');
                run = 0;
            }
        }

        return result.ToString();
    }

    /// <summary>Whether a field's value is short text (paragraphs, lists, code, quotes, a value slot) that fits in a table row.</summary>
    public static bool FitsInRow(IReadOnlyList<ExportBlock> value)
    {
        if (!value.All(b => b is ParagraphBlock or ListBlock or CodeBlock or QuoteBlock or HeadingBlock or ValueSlotBlock))
        {
            return false;
        }

        var (characters, lines) = Size(value);
        return characters <= RowCharacters && lines <= RowLines;
    }

    /// <summary>Whether every cell of a data table is short enough for a row that never splits.</summary>
    public static bool CellsFit(TableBlock table) =>
        table.Rows.OfType<ExportDataRow>().All(row => row.Cells.All(cell => ExportValues.PlainText(cell).Length <= CellCharacters));

    private static (int Characters, int Lines) Size(IEnumerable<ExportBlock> blocks)
    {
        var characters = 0;
        var lines = 0;
        foreach (var block in blocks)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    characters += ExportValues.PlainText(paragraph.Inlines).Length;
                    lines += 1 + paragraph.Inlines.Count(i => i is LineBreak);
                    break;
                case HeadingBlock heading:
                    characters += heading.Text.Length;
                    lines++;
                    break;
                case CodeBlock code:
                    characters += code.Text.Length;
                    lines += 1 + code.Text.Count(c => c == '\n');
                    break;
                case ListBlock list:
                    foreach (var item in list.Items)
                    {
                        var (c, l) = Size(item);
                        characters += c;
                        lines += Math.Max(1, l);
                    }

                    break;
                case QuoteBlock quote:
                    var (qc, ql) = Size(quote.Blocks);
                    characters += qc;
                    lines += ql;
                    break;
                default:
                    lines++;
                    break;
            }
        }

        return (characters, lines);
    }
}
