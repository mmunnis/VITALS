using System.Globalization;
using System.Net;
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.Html;

/// <summary>
/// The HTML export (sub-project 3 spec 3a): one stand-alone file in the look of the approved sample
/// <c>docs/design-samples/sub-project-3/exported-system.html</c>. The theme's stylesheet is inline, the app's fonts and
/// every image are <c>data:</c> URIs, so it reads the same offline, and print rules give pages with a running head, a
/// footer and page numbers. A Content-Security-Policy in the file allows no script and nothing from outside it. Every
/// piece of text is HTML-encoded, links are http, https or mailto only, and images are PNG, JPEG, GIF or WebP from the
/// record's own attachments.
/// </summary>
public static class HtmlRenderer
{
    public const string ContentType = "text/html; charset=utf-8";

    /// <summary>No script, no requests, no forms and no base address: only the file's own styles, fonts and images.</summary>
    public const string ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:; form-action 'none'; base-uri 'none'";

    public static RenderedExport Render(ExportDocument document, ExportTheme theme) =>
        new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "html"), ContentType, Encoding.UTF8.GetBytes(Html(document, theme)));

    /// <summary>The whole file as text.</summary>
    public static string Html(ExportDocument document, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(theme);
        return new Writer(document, theme).Write();
    }

    internal sealed class Writer(ExportDocument document, ExportTheme theme)
    {
        private readonly StringBuilder _out = new();
        private int _cards;

        private ExportTitle Title => document.Title;

        private ExportFacts Facts => document.Facts;

        public string Write()
        {
            var classes = Facts.ContainsSensitive ? "doc is-sensitive" : "doc";
            _out.Append("<!doctype html>\n")
                .Append($"<html lang=\"en\" class=\"{classes}\" data-paper=\"{(theme.Paper == PaperSize.A4 ? "a4" : "letter")}\">\n")
                .Append("<head>\n<meta charset=\"utf-8\">\n")
                .Append($"<meta http-equiv=\"Content-Security-Policy\" content=\"{ContentSecurityPolicy}\">\n")
                .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
                .Append("<meta name=\"referrer\" content=\"no-referrer\">\n")
                .Append($"<meta name=\"author\" content=\"{E(Facts.ExportedBy)}\">\n")
                .Append("<meta name=\"generator\" content=\"VITALS\">\n")
                .Append($"<title>{E(Title.Name)} · {E(theme.OrganizationText)}</title>\n")
                .Append("<style>\n").Append(HtmlStyles.Sheet(document, theme)).Append("</style>\n</head>\n<body>\n")
                .Append(Symbols)
                .Append("<main class=\"d-desk\">\n<article class=\"d-sheet\" aria-labelledby=\"doc-title\">\n");
            RunningHead();
            Plate();
            if (Facts.ContainsSensitive)
            {
                Notice();
            }

            Contents();
            foreach (var section in document.Sections)
            {
                Section(section);
            }

            ExportRecord();
            _out.Append($"<footer class=\"d-foot\"><span>{E(FooterText())}</span><span>{E(ExportWording.ExportedBy(document))}</span></footer>\n")
                .Append("</article>\n</main>\n</body>\n</html>\n");
            return _out.ToString();
        }

        private const string Symbols =
            "<svg width=\"0\" height=\"0\" style=\"position:absolute\" aria-hidden=\"true\" focusable=\"false\">\n"
            + "  <symbol id=\"d-lock\" viewBox=\"0 0 24 24\"><rect x=\"5\" y=\"11\" width=\"14\" height=\"10\" rx=\"1\"/><path d=\"M8 11V7a4 4 0 0 1 8 0v4\"/></symbol>\n"
            + "  <symbol id=\"d-pin\" viewBox=\"0 0 24 24\"><path d=\"M9 3h6l-1 6 4 4H6l4-4z\"/><path d=\"M12 13v8\"/></symbol>\n"
            + "  <symbol id=\"d-cert\" viewBox=\"0 0 24 24\"><rect x=\"3\" y=\"4\" width=\"18\" height=\"12\" rx=\"1\"/><path d=\"M7 8h10M7 11.5h5\"/><circle cx=\"16\" cy=\"14\" r=\"2.5\"/><path d=\"M14.5 16l-.5 4.5 2-1 2 1-.5-4.5\"/></symbol>\n"
            + "  <symbol id=\"d-key\" viewBox=\"0 0 24 24\"><circle cx=\"8\" cy=\"15\" r=\"4\"/><path d=\"M11 12l9-9M16.5 6.5l3 3M14 9l2 2\"/></symbol>\n"
            + "</svg>\n";

        /// <summary>The theme's footer line, else the organization (or VITALS).</summary>
        private string FooterText() => string.IsNullOrWhiteSpace(theme.FooterLine) ? theme.OrganizationText : theme.FooterLine.Trim();

        private void RunningHead()
        {
            var logo = theme.SafeLogo is { } image ? $"<img src=\"{DataUri(image.ContentType, image.Content)}\" alt=\"\">" : string.Empty;
            _out.Append($"<header class=\"d-run\"><span class=\"d-org\">{logo}<span class=\"d-org__name\">{E(theme.OrganizationText)}</span></span><span>{E(ExportWording.RunningHead(document))}</span></header>\n");
        }

        private void Plate()
        {
            _out.Append($"<section class=\"d-plate\" aria-label=\"{E(Title.Name)} at a glance\">\n")
                .Append($"<div class=\"d-plate__strip\"><span>VITALS · {E(Title.KindText)}</span><span>{E($"{Title.TemplateName} template v{Title.TemplateVersion}")}</span><span>Exported {E(ExportText.Moment(Facts.ExportedAt))}</span></div>\n")
                .Append("<div class=\"d-plate__body\">\n");
            var cycle = Title.ReviewCycleDays is { } days ? $", reviewed every {ExportText.Days(days)}" : string.Empty;
            _out.Append($"<div class=\"d-class\" role=\"img\" aria-label=\"{E($"Class {Title.ClassCode ?? "not set"}{cycle}")}\"><span class=\"d-class__k\">Class</span><span class=\"d-class__v\">{E(Title.ClassCode ?? "–")}</span><span class=\"d-class__f\">{E(ExportWording.ReviewCycle(Title))}</span></div>\n")
                .Append("<div class=\"d-plate__main\">\n<div class=\"d-plate__title\">");
            if (!Title.IsSystem)
            {
                var parent = Title.ParentName is null ? Title.SystemName : $"{Title.ParentName} in {Title.SystemName}";
                _out.Append($"<p class=\"d-parent\"><span>Component of</span><span>{E(parent ?? string.Empty)}</span></p>");
            }

            _out.Append($"<h1 id=\"doc-title\">{E(Title.Name)}</h1>");
            if (Title.IsArchived)
            {
                _out.Append("<p><span class=\"d-archived\">Archived</span></p>");
            }

            if (Title.Aliases.Count > 0)
            {
                _out.Append("<p class=\"d-aka\"><span>Also known as</span>").Append(string.Concat(Title.Aliases.Select(a => $"<span>{E(a)}</span>"))).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(Title.ShortDescription))
            {
                _out.Append($"<p class=\"d-plate__desc\">{E(Title.ShortDescription)}</p>");
            }

            _out.Append("</div>\n<dl class=\"d-cells\">\n");
            foreach (var pinned in Title.Pinned)
            {
                Cell($"<svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-pin\"/></svg>{E(pinned.Label)}", Value(pinned.Value));
            }

            if (Title.TypeLabel is not null)
            {
                Cell("Type", E(Title.TypeLabel));
            }

            if (Title.OwnerName is not null)
            {
                Cell("Owner", E(Title.OwnerName) + (Title.OwnerEmail is null ? string.Empty : $"<small>{E(Title.OwnerEmail)}</small>"));
            }

            Cell("Template", E($"{Title.TemplateName} (v{Title.TemplateVersion})"));
            Cell("Last reviewed", Title.LastReviewedAt is { } at ? $"{E(ExportText.Day(at))}<small>{E(ExportWording.LastReviewed(Title, Facts.Day))}</small>" : E(ExportWording.LastReviewed(Title, Facts.Day)));
            var note = ExportWording.NextReviewNote(Title);
            Cell("Next review due", E(ExportText.Day(Title.NextReviewDue)) + (note.Length > 0 ? $"<small>{E(note)}</small>" : string.Empty));
            _out.Append("</dl>\n</div>\n</div>\n")
                .Append("<div class=\"d-plate__foot\"><span class=\"d-incl\"><span class=\"d-label\">In this file</span>")
                .Append(string.Concat(ExportWording.InThisFile(document).Select(p => p.On ? $"<span>{E(p.Text)}</span>" : $"<span class=\"is-off\">{E(p.Text)}</span>")))
                .Append("</span></div>\n</section>\n");
        }

        private void Cell(string label, string value) =>
            _out.Append($"<div class=\"d-cell\"><dt class=\"d-label\">{label}</dt><dd>{value}</dd></div>\n");

        private void Notice() =>
            _out.Append("<section class=\"d-notice\" aria-labelledby=\"sens-h\">")
                .Append("<div class=\"d-notice__k\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-lock\"/></svg>Sensitive</div>")
                .Append($"<div class=\"d-notice__txt\"><strong id=\"sens-h\">{E(ExportWording.SensitiveTitle)}</strong><p>{E(ExportWording.SensitiveText(theme))}</p></div>")
                .Append("</section>\n");

        private void Contents()
        {
            _out.Append("<nav class=\"d-toc\" aria-labelledby=\"toc-h\"><span class=\"d-label\" id=\"toc-h\">Contents</span><ol>");
            var n = 0;
            foreach (var section in document.Numbered)
            {
                _out.Append($"<li><span>{Number(++n)}</span><a href=\"#{E(section.Anchor)}\">{E(section.Title)}</a></li>");
            }

            if (document.SensitiveLeftOut)
            {
                _out.Append("<li class=\"is-out\"><span aria-hidden=\"true\">—</span><span>Certificates and secrets <em>left out</em></span></li>");
            }

            _out.Append("</ol></nav>\n");
        }

        private int _number;

        private void Section(ExportSection section)
        {
            if (section.IsLeftOut)
            {
                _out.Append("<section class=\"d-left-out\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-lock\"/></svg>")
                    .Append($"<span><strong>{E(ExportWording.LeftOutTitle)}</strong> {E(ExportWording.LeftOutText(document))}</span></section>\n");
                return;
            }

            var heading = E($"h-{section.Anchor}");
            var end = section.RecordOnly
                ? "<span class=\"d-local\">Added to this record</span>"
                : section.EndNote is { Length: > 0 } note ? $"<span class=\"d-h2__end\">{E(note)}</span>" : string.Empty;
            _out.Append($"<section class=\"d-sec\" id=\"{E(section.Anchor)}\" aria-labelledby=\"{heading}\">\n")
                .Append($"<h2 class=\"d-h2\" id=\"{heading}\"><span class=\"d-no\">{Number(++_number)}</span>{E(section.Title)}{end}</h2>\n");
            if (section.Blocks.Any(b => b is KnowledgeEntryBlock))
            {
                _out.Append("<div>\n").Append(Blocks(section.Blocks, 3)).Append("</div>\n");
            }
            else
            {
                _out.Append(Blocks(section.Blocks, 3));
            }

            _out.Append("</section>\n");
        }

        private void ExportRecord()
        {
            var format = Facts.Options.Format switch
            {
                ExportFormat.Html => "HTML, one file",
                var other => ExportFormats.Label(other),
            };
            _out.Append("<section class=\"d-xrec\" aria-labelledby=\"xrec-h\">")
                .Append("<div class=\"d-plate__strip\"><span id=\"xrec-h\">Export record</span><span>vitals.export/v1</span></div>\n<dl class=\"d-cells\">\n");
            Cell("Exported", E(ExportText.Moment(Facts.ExportedAt)));
            Cell("By", E(Facts.ExportedBy));
            if (!string.IsNullOrWhiteSpace(theme.OrganizationName))
            {
                Cell("Organization", E(theme.OrganizationName.Trim()));
            }

            Cell("Format", E(format));
            Cell("Included", E(ExportWording.Included(document)));
            Cell("Record last changed", E(ExportWording.LastChanged(document)));
            _out.Append($"</dl>\n<p class=\"d-xrec__note\">{E(ExportWording.CopyNote(document))}</p></section>\n");
        }

        /// <summary>
        /// Blocks in order. Paragraphs, lists, code, quotes and rich-text headings that follow one another share one
        /// prose column; anything with a heading of its own takes <paramref name="level"/>.
        /// </summary>
        private string Blocks(IReadOnlyList<ExportBlock> blocks, int level)
        {
            var html = new StringBuilder();
            var prose = new List<ExportBlock>();
            void FlushProse()
            {
                if (prose.Count > 0)
                {
                    html.Append("<div class=\"d-prose\">").Append(string.Concat(prose.Select(Prose))).Append("</div>\n");
                    prose.Clear();
                }
            }

            foreach (var block in blocks)
            {
                if (block is ParagraphBlock or ListBlock or CodeBlock or QuoteBlock or HeadingBlock)
                {
                    prose.Add(block);
                    continue;
                }

                FlushProse();
                html.Append(block switch
                {
                    KeyValueBlock kv => KeyValues(kv.Rows),
                    TableBlock t => Table(t),
                    CardBlock c => Card(c, level),
                    ImageBlock i => Image(i),
                    FileListBlock f => Files(f),
                    ComponentBlock c => Component(c),
                    KnowledgeEntryBlock k => Entry(k),
                    ValueSlotBlock v => Slot(v),
                    _ => string.Empty,
                });
            }

            FlushProse();
            return html.ToString();
        }

        private string Prose(ExportBlock block) => block switch
        {
            ParagraphBlock p => $"<p>{Inlines(p.Inlines)}</p>",
            HeadingBlock h => h.Level == 1 ? $"<h5 class=\"d-h5\">{E(h.Text)}</h5>" : $"<h6 class=\"d-h6\">{E(h.Text)}</h6>",
            ListBlock l => $"<{(l.Ordered ? "ol" : "ul")}>{string.Concat(l.Items.Select(item => $"<li>{Item(item)}</li>"))}</{(l.Ordered ? "ol" : "ul")}>",
            CodeBlock c => $"<pre class=\"d-pre\"><code>{E(c.Text)}</code></pre>",
            QuoteBlock q => $"<blockquote class=\"d-quote\">{string.Concat(q.Blocks.Select(Prose))}</blockquote>",
            ImageBlock i => Image(i),
            TableBlock t => Table(t),
            _ => string.Empty,
        };

        /// <summary>A list item: its paragraph's text alone, or its blocks.</summary>
        private string Item(IReadOnlyList<ExportBlock> blocks) =>
            blocks is [ParagraphBlock only] ? Inlines(only.Inlines) : string.Concat(blocks.Select(Prose));

        /// <summary>A field's value in a cell: a paragraph's text alone, else its blocks in a prose column.</summary>
        private string Value(IReadOnlyList<ExportBlock> blocks) => blocks switch
        {
            [ParagraphBlock only] => Inlines(only.Inlines),
            [ValueSlotBlock slot] => Slot(slot),
            _ => $"<div class=\"d-prose\">{string.Concat(blocks.Select(b => b is ParagraphBlock or ListBlock or CodeBlock or QuoteBlock or HeadingBlock or ImageBlock or TableBlock ? Prose(b) : Blocks([b], 5)))}</div>",
        };

        private string KeyValues(IReadOnlyList<KeyValueRow> rows) =>
            "<table class=\"d-kv\"><tbody>"
            + string.Concat(rows.Select(r => $"<tr><th scope=\"row\">{E(r.Label)}</th><td>{Value(r.Value)}{(r.Note is { Length: > 0 } note ? $" <small>· {E(note)}</small>" : string.Empty)}</td></tr>"))
            + "</tbody></table>\n";

        internal static string Table(TableBlock table)
        {
            var html = new StringBuilder("<table class=\"d-table d-table--stack\">");
            var headed = table.Columns.Any(c => c.Header.Length > 0);
            if (headed)
            {
                html.Append("<thead><tr>");
                foreach (var column in table.Columns)
                {
                    html.Append($"<th scope=\"col\"{WidthClass(column.Width)}>{E(column.Header)}</th>");
                }

                html.Append("</tr></thead>");
            }

            html.Append("<tbody>");
            foreach (var row in table.Rows)
            {
                if (row is ExportGroupRow group)
                {
                    html.Append($"<tr class=\"d-grp\"><th scope=\"colgroup\" colspan=\"{table.Columns.Count}\">{E(group.Label)}{(group.Note is { } note ? $"<span>{E(note)}</span>" : string.Empty)}</th></tr>");
                }
                else if (row is ExportDataRow data)
                {
                    html.Append("<tr>");
                    for (var i = 0; i < table.Columns.Count; i++)
                    {
                        var column = table.Columns[i];
                        var cell = i < data.Cells.Count ? Inlines(data.Cells[i], inTable: true) : string.Empty;
                        if (column.Width == ColumnWidth.Link && cell.Length > 0)
                        {
                            cell = $"<span class=\"d-label\">{cell}</span>";
                        }

                        html.Append(column.Header.Length > 0 ? $"<td data-k=\"{E(column.Header)}\">{cell}</td>" : $"<td>{cell}</td>");
                    }

                    html.Append("</tr>");
                }
            }

            return html.Append("</tbody></table>\n").ToString();
        }

        private static string WidthClass(ColumnWidth width) => width switch
        {
            ColumnWidth.Ip => " class=\"d-col-ip\"",
            ColumnWidth.Phone => " class=\"d-col-phone\"",
            ColumnWidth.Link => " class=\"d-col-link\"",
            _ => string.Empty,
        };

        private string Card(CardBlock card, int level)
        {
            var id = $"cs-{++_cards}";
            var (icon, kind) = card.Kind == CardKind.Certificate ? ("d-cert", "Certificate") : ("d-key", "Secret");
            var tag = card.Tag is { } t
                ? $"<span class=\"d-tag {(t.Severity == ExpirySeverity.Warning ? "d-tag--warn" : "d-tag--crit")}\"><span>{E(t.Label)}</span><span>{E(t.DaysText)}</span></span>"
                : string.Empty;
            return $"<article class=\"d-cs\" aria-labelledby=\"{id}\"><div class=\"d-cs__head\"><span class=\"d-kind\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#{icon}\"/></svg>{kind}</span>"
                + $"<h{level} class=\"d-cs__name\" id=\"{id}\">{E(card.Title)}</h{level}>{tag}</div>"
                + KeyValues(card.Rows)
                + "</article>\n";
        }

        private static string Slot(ValueSlotBlock slot) =>
            $"<span class=\"d-slot{(slot.Stored ? string.Empty : " d-slot--none")}\"><svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#d-lock\"/></svg>{E(slot.Text)}</span>";

        private string Component(ComponentBlock component)
        {
            var html = new StringBuilder($"<article class=\"d-comp\" aria-labelledby=\"{E(component.Anchor)}\">\n<div class=\"d-comp__head\">")
                .Append($"<span class=\"d-comp__k\">{E(component.Kicker)}</span>")
                .Append($"<div class=\"d-comp__name\"><h3 class=\"d-h3\" id=\"{E(component.Anchor)}\">{E(component.Name)}</h3><span class=\"d-comp__kinds\">")
                .Append(string.Concat(component.Kinds.Select(k => $"<span class=\"d-kind\">{E(k)}</span>")))
                .Append("</span>")
                .Append(component.IsArchived ? "<span class=\"d-archived\">Archived</span>" : string.Empty)
                .Append("</div>");
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                html.Append($"<p class=\"d-comp__desc\">{E(component.ShortDescription)}</p>");
            }

            html.Append("</div>\n");
            foreach (var part in component.Parts)
            {
                html.Append($"<div class=\"d-comp__part\">\n<h4 class=\"d-h4\">{E(part.Title)}</h4>\n").Append(Blocks(part.Blocks, 5)).Append("</div>\n");
            }

            return html.Append("</article>\n").ToString();
        }

        private string Entry(KnowledgeEntryBlock entry)
        {
            var digits = entry.Number.StartsWith("KB-", StringComparison.Ordinal) ? entry.Number[3..] : entry.Number;
            var titleId = $"{entry.Anchor}-t";
            var html = new StringBuilder($"<article class=\"d-kb\" id=\"{E(entry.Anchor)}\" aria-labelledby=\"{E(titleId)}\">")
                .Append($"<span class=\"d-kbplate\" aria-hidden=\"true\"><span>KB</span><span>{E(digits)}</span></span><div>")
                .Append($"<h3 class=\"d-kb__title\" id=\"{E(titleId)}\"><span class=\"d-sr\">{E(entry.Number)} </span>{E(entry.Title)}</h3>")
                .Append("<p class=\"d-kb__meta\">");
            if (entry.RecordName is { } on)
            {
                html.Append($"<span class=\"d-chip\">{E(on)}</span>");
            }

            html.Append($"<span>{E(ExportWording.EntryDate(entry))}</span>");
            if (entry.Tags.Count > 0)
            {
                html.Append($"<span class=\"d-tagword\">{E(string.Join(" · ", entry.Tags))}</span>");
            }

            html.Append("</p><dl class=\"d-kb__body\">");
            foreach (var row in entry.Body)
            {
                html.Append($"<dt class=\"d-label\">{E(row.Label)}</dt><dd>{Value(row.Value)}</dd>");
            }

            return html.Append("</dl></div></article>\n").ToString();
        }

        private static string Image(ImageBlock image)
        {
            var file = image.Attachment;
            if (file.Content is not { } content || !file.IsImage)
            {
                return $"<p class=\"d-see\">See attachment <span class=\"d-mono\">{E(file.FileName)}</span></p>";
            }

            var caption = image.Captioned
                ? $"<figcaption><span class=\"d-ftype d-ftype--img\" aria-hidden=\"true\">{E(ExportImages.Extension(file.FileName))}</span><span class=\"d-mono\">{E(file.FileName)}</span><span>{E(ExportWording.FileFacts(file))}</span></figcaption>"
                : string.Empty;
            return $"<figure class=\"d-fig\"><img src=\"{DataUri(file.ContentType, content)}\" alt=\"{E(image.Alt)}\">{caption}</figure>\n";
        }

        private static string Files(FileListBlock list) =>
            "<ul class=\"d-files\" aria-label=\"Other attachments\">"
            + string.Concat(list.Files.Select(f =>
                $"<li><span class=\"d-ftype\" aria-hidden=\"true\">{E(ExportImages.Extension(f.FileName))}</span><span><span class=\"d-mono\">{E(f.FileName)}</span><small>{E(ExportWording.FileFacts(f))}</small></span><span class=\"d-files__where\">{E(ExportWording.NotCarried(f))}</span></li>"))
            + "</ul>\n";

        /// <summary>
        /// Runs as HTML: each piece of text encoded, styles as the sample's elements, links to checked addresses only (a
        /// link to anything else is its text).
        /// </summary>
        /// <remarks>
        /// Secondary text is small print after something else, or quiet text on its own ("None"). In a table, data in the
        /// monospaced font (a host name, a phone number) keeps to one line.
        /// </remarks>
        internal static string Inlines(IReadOnlyList<ExportInline> inlines, bool inTable = false)
        {
            var html = new StringBuilder();
            for (var i = 0; i < inlines.Count; i++)
            {
                var inline = inlines[i];
                html.Append(inline switch
                {
                    TextRun { Style: TextStyle.Muted } alone when i == 0 => $"<span class=\"d-muted\">{E(alone.Text)}</span>",
                    TextRun mono when inTable && mono.Style == TextStyle.Mono && !mono.Text.Contains(' ', StringComparison.Ordinal) && mono.Text.Length <= 40 => $"<span class=\"d-mono d-nowrap\">{E(mono.Text)}</span>",
                    TextRun run => Styled(E(run.Text), run.Style),
                    LinkRun link when ExportValues.SafeHref(link.Href) is not null => Styled($"<a{((link.Style & TextStyle.Mono) != 0 ? " class=\"d-mono\"" : string.Empty)} href=\"{E(link.Href)}\" rel=\"noreferrer\">{E(link.Text)}</a>", link.Style & ~TextStyle.Mono),
                    LinkRun unsafeLink => Styled(E(unsafeLink.Text), unsafeLink.Style),
                    LineBreak => "<br>",
                    _ => string.Empty,
                });
            }

            return html.ToString();
        }

        private static string Styled(string html, TextStyle style)
        {
            if ((style & TextStyle.Code) != 0)
            {
                html = $"<code>{html}</code>";
            }

            if ((style & TextStyle.Mono) != 0)
            {
                html = $"<span class=\"d-mono\">{html}</span>";
            }

            if ((style & TextStyle.Italic) != 0)
            {
                html = $"<em>{html}</em>";
            }

            if ((style & TextStyle.Bold) != 0)
            {
                html = $"<strong>{html}</strong>";
            }

            if ((style & TextStyle.Muted) != 0)
            {
                html = $"<small>{html}</small>";
            }

            return html;
        }

        private static string Number(int n) => n.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Text for HTML: <c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c>, quotes and apostrophes encoded, so it is text in an element or an attribute.</summary>
    internal static string E(string text) => WebUtility.HtmlEncode(text);

    /// <summary>A data URI for an image whose type the export allows.</summary>
    internal static string DataUri(string contentType, byte[] content) =>
        ExportImages.IsImageType(contentType) || contentType == "font/woff2"
            ? $"data:{contentType};base64,{Convert.ToBase64String(content)}"
            : throw new ArgumentException($"{contentType} is not a type an export embeds.", nameof(contentType));
}
