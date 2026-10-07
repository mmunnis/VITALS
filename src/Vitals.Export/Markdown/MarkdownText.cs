using System.Text;
using System.Text.RegularExpressions;
using Vitals.Core.Export;

namespace Vitals.Export.Markdown;

/// <summary>
/// Writes text into Markdown so that it reads as the same text, never as markup (sub-project 3 spec 5): every character
/// that can start or end formatting, a link, an image, raw HTML, a table cell, strikethrough or maths is escaped with a
/// backslash, and so is anything that would make the start of a line a heading, a list item, a quote or code. Rich text
/// arrives as blocks whose runs say what they are (bold, a link…), so the only markup in a file is the markup written here.
/// </summary>
internal static partial class MarkdownText
{
    private const string Specials = "\\`*_[]<>|~&!$#";

    /// <summary>Text with every special character escaped; at the start of a line, list and heading markers too.</summary>
    public static string Escape(string text, bool lineStart = false)
    {
        var builder = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (Specials.Contains(c, StringComparison.Ordinal))
            {
                builder.Append('\\');
            }

            builder.Append(c is '\r' or '\n' or '\t' ? ' ' : c);
        }

        var escaped = builder.ToString();
        if (!lineStart)
        {
            return escaped;
        }

        // Leading spaces would make an indented code block; a leading marker a list item, a heading or a setext line.
        escaped = escaped.TrimStart(' ');
        var marker = LineStartMarker().Match(escaped);
        if (!marker.Success)
        {
            return escaped;
        }

        var at = marker.Groups[1].Success ? marker.Groups[1].Index : marker.Groups[2].Index;
        return escaped.Insert(at, "\\");
    }

    /// <summary>A code span that holds <paramref name="text"/> exactly, whatever backticks it contains.</summary>
    public static string Code(string text)
    {
        var flat = text.ReplaceLineEndings(" ");
        var longest = LongestBacktickRun(flat);
        var fence = new string('`', longest + 1);
        var pad = flat.StartsWith('`') || flat.EndsWith('`') || (flat.StartsWith(' ') && flat.EndsWith(' ') && flat.Trim().Length > 0) ? " " : string.Empty;
        return $"{fence}{pad}{flat}{pad}{fence}";
    }

    /// <summary>The longest run of backticks anywhere in <paramref name="text"/>.</summary>
    public static int LongestBacktickRun(string text) => BacktickRuns().Matches(text).Select(m => m.Length).DefaultIfEmpty(0).Max();

    /// <summary>A link target: the address as checked by the export (http, https or mailto), with the characters Markdown reads in a target encoded.</summary>
    public static string Target(string href) =>
        href.Replace(" ", "%20", StringComparison.Ordinal)
            .Replace("(", "%28", StringComparison.Ordinal)
            .Replace(")", "%29", StringComparison.Ordinal)
            .Replace("<", "%3C", StringComparison.Ordinal)
            .Replace(">", "%3E", StringComparison.Ordinal);

    /// <summary>
    /// Inline runs as Markdown. In a table cell a line break is <c>&lt;br&gt;</c> and a pipe inside a code span is
    /// escaped; elsewhere a line break is a backslash at the end of the line. A link is one only to an address the export
    /// allows (http, https or mailto); to anything else it is its text.
    /// </summary>
    public static string Inlines(IReadOnlyList<ExportInline> inlines, bool inTable = false)
    {
        var builder = new StringBuilder();
        var lineStart = !inTable;
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case LineBreak:
                    builder.Append(inTable ? "<br>" : "\\\n");
                    lineStart = !inTable;
                    break;
                case TextRun run when run.Text.Length > 0:
                    builder.Append(Styled(run.Text, run.Style, lineStart, inTable));
                    lineStart = false;
                    break;
                case LinkRun link when ExportValues.SafeHref(link.Href) is not null:
                    var text = (link.Style & (TextStyle.Mono | TextStyle.Code)) != 0 ? Code(link.Text) : Escape(link.Text);
                    builder.Append('[').Append(inTable ? text.Replace("|", "\\|", StringComparison.Ordinal) : text).Append("](").Append(Target(link.Href)).Append(')');
                    lineStart = false;
                    break;
                case LinkRun unsafeLink when unsafeLink.Text.Length > 0:
                    builder.Append(Styled(unsafeLink.Text, unsafeLink.Style, lineStart, inTable));
                    lineStart = false;
                    break;
            }
        }

        return builder.ToString();
    }

    private static string Styled(string text, TextStyle style, bool lineStart, bool inTable)
    {
        string written;
        if ((style & (TextStyle.Code | TextStyle.Mono)) != 0)
        {
            written = Code(text);
            if (inTable)
            {
                written = written.Replace("|", "\\|", StringComparison.Ordinal);
            }
        }
        else
        {
            written = Escape(text, lineStart);
        }

        if ((style & TextStyle.Italic) != 0)
        {
            written = Wrap(written, "*");
        }

        if ((style & TextStyle.Bold) != 0)
        {
            written = Wrap(written, "**");
        }

        return written;
    }

    /// <summary>Emphasis around the text, with white space kept outside the markers (Markdown ignores markers next to it).</summary>
    private static string Wrap(string text, string marker)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return text;
        }

        var lead = text[..^text.TrimStart().Length];
        var tail = text[text.TrimEnd().Length..];
        return $"{lead}{marker}{trimmed}{marker}{tail}";
    }

    [GeneratedRegex(@"^(?:([-+=])|\d+([.)]))")]
    private static partial Regex LineStartMarker();

    [GeneratedRegex("`+")]
    private static partial Regex BacktickRuns();
}
