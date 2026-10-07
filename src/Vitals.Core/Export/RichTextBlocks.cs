using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Vitals.Core.Fields.Types;
using Vitals.Core.RichText;

namespace Vitals.Core.Export;

/// <summary>
/// Turns stored rich text into export blocks (sub-project 3 spec 4). The markup is sanitized again first, through the
/// same sanitizer and limits as a save (spec 1 section 4.4), so nothing outside the subset reaches a renderer: only
/// paragraphs, the two heading levels, lists, code, quotes, tables, bold, italic, links and images remain, and
/// renderers escape every piece of text they write. Links keep http, https and mailto only; an <c>attachment:</c> link
/// becomes its text and the file's name. An <c>attachment:</c> image shows only when it is one of the record's own
/// attachments; any other image is left out, with its alt text.
/// </summary>
public static partial class RichTextBlocks
{
    public const string UnreadableText = "This text couldn’t be exported. It is in VITALS.";

    private static readonly HashSet<string> BlockTags = ["p", "h3", "h4", "ul", "ol", "li", "pre", "blockquote", "table", "thead", "tbody", "tr", "th", "td"];

    public static IReadOnlyList<ExportBlock> Convert(string? html, ExportContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }

        var sanitized = RichTextSanitizer.Process(html, RichTextFieldType.MaxLength, RichTextFieldType.MaxDepth);
        if (sanitized.Problem != RichTextProblem.None)
        {
            return [new ParagraphBlock([new TextRun(UnreadableText, TextStyle.Muted)])];
        }

        var body = new HtmlParser().ParseDocument(sanitized.Html).Body;
        var blocks = new List<ExportBlock>();
        if (body is not null)
        {
            Flow(body.ChildNodes, blocks, context);
        }

        return blocks;
    }

    /// <summary>Block content: inline runs between blocks become paragraphs.</summary>
    private static void Flow(INodeList nodes, List<ExportBlock> blocks, ExportContext context)
    {
        var inlines = new List<ExportInline>();
        foreach (var node in nodes)
        {
            if (node is IElement element && BlockTags.Contains(element.LocalName))
            {
                Flush(inlines, blocks);
                Block(element, blocks, context);
            }
            else
            {
                Inline(node, TextStyle.None, inlines, blocks, context);
            }
        }

        Flush(inlines, blocks);
    }

    private static void Block(IElement element, List<ExportBlock> blocks, ExportContext context)
    {
        switch (element.LocalName)
        {
            case "h3":
            case "h4":
                if (Collapse(element.TextContent).Trim() is { Length: > 0 } heading)
                {
                    blocks.Add(new HeadingBlock(element.LocalName == "h3" ? 1 : 2, heading));
                }

                break;
            case "ul":
            case "ol":
                var items = new List<IReadOnlyList<ExportBlock>>();
                foreach (var item in element.Children)
                {
                    var itemBlocks = new List<ExportBlock>();
                    Flow(item.ChildNodes, itemBlocks, context);
                    if (itemBlocks.Count > 0)
                    {
                        items.Add(itemBlocks);
                    }
                }

                if (items.Count > 0)
                {
                    blocks.Add(new ListBlock(element.LocalName == "ol", items));
                }

                break;
            case "pre":
                var code = element.TextContent.ReplaceLineEndings("\n").TrimEnd('\n');
                if (code.Trim().Length > 0)
                {
                    blocks.Add(new CodeBlock(code));
                }

                break;
            case "blockquote":
                var quoted = new List<ExportBlock>();
                Flow(element.ChildNodes, quoted, context);
                if (quoted.Count > 0)
                {
                    blocks.Add(new QuoteBlock(quoted));
                }

                break;
            case "table":
                if (Table(element, context) is { } table)
                {
                    blocks.Add(table);
                }

                break;
            default:
                // p, and a stray li, tr or cell: its content as a paragraph (images inside it become their own blocks).
                Flow(element.ChildNodes, blocks, context);
                break;
        }
    }

    private static void Inline(INode node, TextStyle style, List<ExportInline> inlines, List<ExportBlock> blocks, ExportContext context)
    {
        switch (node)
        {
            case IText text:
                inlines.Add(new TextRun(Collapse(text.Data), style));
                break;
            case IElement { LocalName: "br" }:
                inlines.Add(LineBreak.Instance);
                break;
            case IElement { LocalName: "img" } image:
                Flush(inlines, blocks);
                if (Image(image, context) is { } imageBlock)
                {
                    blocks.Add(imageBlock);
                }

                break;
            case IElement { LocalName: "a" } anchor:
                var label = Collapse(anchor.TextContent).Trim();
                var href = anchor.GetAttribute("href") ?? string.Empty;
                if (AttachmentId(href) is { } id)
                {
                    var file = context.Attachments.GetValueOrDefault(id);
                    inlines.Add(new TextRun(label.Length > 0 ? label : file?.FileName ?? string.Empty, style));
                    if (file is not null && !string.Equals(label, file.FileName, StringComparison.Ordinal))
                    {
                        inlines.Add(new TextRun($" (attachment {file.FileName})", style | TextStyle.Muted));
                    }
                }
                else if (ExportValues.SafeHref(href) is { } safe)
                {
                    inlines.Add(new LinkRun(safe, label.Length > 0 ? label : href, style));
                }
                else
                {
                    inlines.Add(new TextRun(label, style));
                }

                break;
            case IElement element:
                var inner = style | element.LocalName switch
                {
                    "strong" => TextStyle.Bold,
                    "em" => TextStyle.Italic,
                    "code" => TextStyle.Code,
                    _ => TextStyle.None,
                };
                foreach (var child in element.ChildNodes)
                {
                    if (child is IElement block && BlockTags.Contains(block.LocalName))
                    {
                        Flush(inlines, blocks);
                        Block(block, blocks, context);
                    }
                    else
                    {
                        Inline(child, inner, inlines, blocks, context);
                    }
                }

                break;
        }
    }

    /// <summary>A record's own image, or nothing (another record's file, or not an image) but its alt text.</summary>
    private static ExportBlock? Image(IElement image, ExportContext context)
    {
        var alt = Collapse(image.GetAttribute("alt") ?? string.Empty).Trim();
        if (AttachmentId(image.GetAttribute("src")) is { } id && context.Attachments.TryGetValue(id, out var file) && file.IsImage)
        {
            return new ImageBlock(context.IncludeAttachments ? file : file with { Content = null }, alt);
        }

        return alt.Length > 0 ? new ParagraphBlock([new TextRun($"Image: {alt}", TextStyle.Muted)]) : null;
    }

    private static TableBlock? Table(IElement table, ExportContext context)
    {
        // This table's own rows: a table in a cell has its rows read with that cell.
        var rows = table.QuerySelectorAll("tr").Where(r => r.Closest("table") == table).ToList();
        if (rows.Count == 0)
        {
            return null;
        }

        var header = rows[0].Children.All(c => c.LocalName == "th") ? rows[0] : null;
        var width = rows.Max(r => r.Children.Length);
        var columns = Enumerable.Range(0, width)
            .Select(i => new ExportColumn(header is not null && i < header.Children.Length ? Collapse(header.Children[i].TextContent).Trim() : string.Empty))
            .ToList();
        var data = rows
            .Where(r => r != header)
            .Select(r => (ExportRow)new ExportDataRow(Enumerable.Range(0, width)
                .Select(i => i < r.Children.Length ? Cell(r.Children[i], context) : (IReadOnlyList<ExportInline>)[])
                .ToList()))
            .ToList();
        return new TableBlock(columns, data);
    }

    /// <summary>A cell's content as one run of inlines: its paragraphs and a table's rows become lines, and images their file names.</summary>
    private static IReadOnlyList<ExportInline> Cell(IElement cell, ExportContext context)
    {
        var blocks = new List<ExportBlock>();
        Flow(cell.ChildNodes, blocks, context);
        return ExportValues.Lines(blocks.Select(b => b switch
        {
            ParagraphBlock p => p.Inlines,
            ImageBlock i => (IReadOnlyList<ExportInline>)[new TextRun(i.Attachment.FileName, TextStyle.Muted)],
            HeadingBlock h => [new TextRun(h.Text, TextStyle.Bold)],
            CodeBlock c => [new TextRun(c.Text, TextStyle.Code)],
            TableBlock t => ExportValues.Lines(t.Rows.OfType<ExportDataRow>().Select(r => (IReadOnlyList<ExportInline>)[.. r.Cells.Where(c => c.Count > 0).SelectMany((c, i) => i == 0 ? c : c.Prepend(new TextRun(" · ")))])),
            _ => [],
        }));
    }

    /// <summary>The runs so far as a paragraph: white space trimmed at both ends, neighbours of one style joined.</summary>
    private static void Flush(List<ExportInline> inlines, List<ExportBlock> blocks)
    {
        var tidy = new List<ExportInline>();
        foreach (var inline in inlines)
        {
            if (inline is TextRun run && tidy.Count > 0 && tidy[^1] is TextRun last && last.Style == run.Style)
            {
                tidy[^1] = last with { Text = last.Text + run.Text };
            }
            else
            {
                tidy.Add(inline);
            }
        }

        inlines.Clear();
        while (tidy.Count > 0 && tidy[0] is LineBreak)
        {
            tidy.RemoveAt(0);
        }

        while (tidy.Count > 0 && tidy[^1] is LineBreak)
        {
            tidy.RemoveAt(tidy.Count - 1);
        }

        if (tidy.Count > 0 && tidy[0] is TextRun first)
        {
            tidy[0] = first with { Text = first.Text.TrimStart() };
        }

        if (tidy.Count > 0 && tidy[^1] is TextRun end)
        {
            tidy[^1] = end with { Text = end.Text.TrimEnd() };
        }

        tidy.RemoveAll(i => i is TextRun { Text.Length: 0 });
        if (tidy.Any(i => i is not LineBreak))
        {
            blocks.Add(new ParagraphBlock(tidy));
        }
    }

    private static Guid? AttachmentId(string? href) =>
        href is not null
        && href.StartsWith(RichTextSanitizer.AttachmentScheme + ":", StringComparison.OrdinalIgnoreCase)
        && Guid.TryParse(href[(RichTextSanitizer.AttachmentScheme.Length + 1)..], out var id)
            ? id
            : null;

    private static string Collapse(string text) => WhiteSpace().Replace(text, " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
