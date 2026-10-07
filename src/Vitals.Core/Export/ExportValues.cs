namespace Vitals.Core.Export;

/// <summary>Small builders the field types share when they export a value.</summary>
public static class ExportValues
{
    /// <summary>One field as a label and its value, or nothing when the value says nothing.</summary>
    public static IReadOnlyList<ExportBlock> Row(string label, IReadOnlyList<ExportInline> value, string? note = null) =>
        value.Count == 0 ? [] : [new KeyValueBlock([new KeyValueRow(label, [new ParagraphBlock(value)], note)])];

    /// <summary>Plain text, kept as typed: each line break of a multi-line value stays a line break.</summary>
    public static IReadOnlyList<ExportInline> Text(string? text, TextStyle style = TextStyle.None)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var lines = text.Trim().ReplaceLineEndings("\n").Split('\n');
        var inlines = new List<ExportInline>();
        foreach (var line in lines)
        {
            if (inlines.Count > 0)
            {
                inlines.Add(LineBreak.Instance);
            }

            inlines.Add(new TextRun(line.TrimEnd(), style));
        }

        return inlines;
    }

    /// <summary>A link when the address is http, https or mailto; otherwise the address as plain text (spec 2 section 6).</summary>
    public static ExportInline Link(string href, string? text = null, TextStyle style = TextStyle.None) =>
        SafeHref(href) is { } safe ? new LinkRun(safe, string.IsNullOrWhiteSpace(text) ? href : text.Trim(), style) : new TextRun(string.IsNullOrWhiteSpace(text) ? href : text.Trim(), style);

    /// <summary>The address when it may be a link in an export (http, https with a host and no user name, or mailto), else null.</summary>
    public static string? SafeHref(string? href)
    {
        var value = href?.Trim();
        if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Scheme == Uri.UriSchemeMailto)
        {
            return uri.AbsoluteUri;
        }

        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.Host.Length > 0 && uri.UserInfo.Length == 0
            ? uri.AbsoluteUri
            : null;
    }

    /// <summary>The inline content of a scalar value's export (its first row's first paragraph), for a table cell.</summary>
    public static IReadOnlyList<ExportInline> InlinesOf(IReadOnlyList<ExportBlock> blocks)
    {
        foreach (var block in blocks)
        {
            if (block is KeyValueBlock { Rows: [var row, ..] } && row.Value is [ParagraphBlock paragraph, ..])
            {
                return paragraph.Inlines;
            }

            if (block is ParagraphBlock own)
            {
                return own.Inlines;
            }
        }

        return [];
    }

    /// <summary>Inline lists joined by line breaks.</summary>
    public static IReadOnlyList<ExportInline> Lines(IEnumerable<IReadOnlyList<ExportInline>> lines)
    {
        var joined = new List<ExportInline>();
        foreach (var line in lines.Where(l => l.Count > 0))
        {
            if (joined.Count > 0)
            {
                joined.Add(LineBreak.Instance);
            }

            joined.AddRange(line);
        }

        return joined;
    }

    /// <summary>Consecutive label-and-value blocks merged into one, so a section's simple fields read as one table.</summary>
    public static IReadOnlyList<ExportBlock> Merge(IEnumerable<ExportBlock> blocks)
    {
        var merged = new List<ExportBlock>();
        foreach (var block in blocks)
        {
            if (block is KeyValueBlock next && merged.Count > 0 && merged[^1] is KeyValueBlock previous)
            {
                merged[^1] = new KeyValueBlock([.. previous.Rows, .. next.Rows]);
            }
            else
            {
                merged.Add(block);
            }
        }

        return merged;
    }

    /// <summary>The plain text of inlines, for headings, alt text and the like.</summary>
    public static string PlainText(IEnumerable<ExportInline> inlines) =>
        string.Concat(inlines.Select(i => i switch
        {
            TextRun t => t.Text,
            LinkRun l => l.Text,
            LineBreak => " ",
            _ => string.Empty,
        }));
}
