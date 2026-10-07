using System.IO.Compression;
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.Markdown;

/// <summary>
/// The Markdown export (sub-project 3 spec 3a): one <c>.md</c> file in the order and with the headings of every format.
/// With attachments included and any file carried, it is a <c>.zip</c> holding the <c>.md</c> and an <c>attachments/</c>
/// folder, and images are referenced relatively. Every piece of text is escaped (<see cref="MarkdownText"/>); rich text
/// arrives as blocks, so its headings, lists, links, code, bold and italic become Markdown's own.
/// </summary>
public static class MarkdownRenderer
{
    public const string ContentType = "text/markdown; charset=utf-8";

    public const string ZipContentType = "application/zip";

    public const string AttachmentsFolder = "attachments/";

    public static RenderedExport Render(ExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var files = Carried(document);
        var mdName = ExportFileNames.For(document.Title.Name, document.Facts.Day, "md");
        var text = new Writer(document, files).Write();
        if (files.Count == 0)
        {
            return new RenderedExport(mdName, ContentType, Encoding.UTF8.GetBytes(text));
        }

        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            var stamp = new DateTimeOffset(DateTime.SpecifyKind(document.Facts.ExportedAt, DateTimeKind.Utc));
            Add(archive, mdName, Encoding.UTF8.GetBytes(text), stamp);
            foreach (var (attachment, path) in files.Values.DistinctBy(f => f.Path))
            {
                Add(archive, path, attachment.Content!, stamp);
            }
        }

        return new RenderedExport(ExportFileNames.For(document.Title.Name, document.Facts.Day, "zip"), ZipContentType, zip.ToArray());
    }

    /// <summary>The Markdown text alone, as it is in the file or in the zip.</summary>
    public static string Text(ExportDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new Writer(document, Carried(document)).Write();
    }

    private static void Add(ZipArchive archive, string name, byte[] content, DateTimeOffset stamp)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = stamp;
        using var stream = entry.Open();
        stream.Write(content);
    }

    /// <summary>
    /// The files this export carries (attachments chosen and read), each with its path in the zip: the file's name with
    /// only safe characters, made unique, under <see cref="AttachmentsFolder"/>.
    /// </summary>
    private static Dictionary<Guid, (ExportAttachment Attachment, string Path)> Carried(ExportDocument document)
    {
        var result = new Dictionary<Guid, (ExportAttachment, string)>();
        if (!document.Facts.Options.IncludeAttachments)
        {
            return result;
        }

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Attachments(document.Sections.SelectMany(s => s.Blocks)).Where(f => f.Content is not null))
        {
            if (result.ContainsKey(file.Id))
            {
                continue;
            }

            var name = SafeName(file.FileName);
            var stem = Path.GetFileNameWithoutExtension(name);
            var extension = Path.GetExtension(name);
            for (var n = 2; !taken.Add(name); n++)
            {
                name = $"{stem}-{n}{extension}";
            }

            result[file.Id] = (file, AttachmentsFolder + name);
        }

        return result;
    }

    private static IEnumerable<ExportAttachment> Attachments(IEnumerable<ExportBlock> blocks) => blocks.SelectMany(b => b switch
    {
        ImageBlock image => [image.Attachment],
        FileListBlock list => list.Files,
        ComponentBlock component => Attachments(component.Parts.SelectMany(p => p.Blocks)),
        KeyValueBlock kv => Attachments(kv.Rows.SelectMany(r => r.Value)),
        ListBlock list => Attachments(list.Items.SelectMany(i => i)),
        QuoteBlock quote => Attachments(quote.Blocks),
        KnowledgeEntryBlock entry => Attachments(entry.Body.SelectMany(r => r.Value)),
        _ => [],
    });

    /// <summary>Letters, digits, dots, hyphens and underscores; anything else a hyphen. Never empty, never only dots.</summary>
    internal static string SafeName(string fileName)
    {
        var builder = new StringBuilder();
        foreach (var c in fileName)
        {
            builder.Append(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-');
        }

        var name = builder.ToString().Trim('.', '-');
        if (name.Length > 100)
        {
            var extension = Path.GetExtension(name);
            extension = extension.Length > 16 ? string.Empty : extension;
            name = name[..(100 - extension.Length)].TrimEnd('.', '-') + extension;
        }

        return name.Length == 0 ? "file" : name;
    }

    /// <summary>Writes one document. Blank lines separate blocks; headings follow the document's depth.</summary>
    internal sealed class Writer(ExportDocument document, Dictionary<Guid, (ExportAttachment Attachment, string Path)> files)
    {
        private readonly StringBuilder _out = new();

        public string Write()
        {
            Title();
            if (document.Facts.ContainsSensitive)
            {
                Paragraph($"> **{MarkdownText.Escape(ExportWording.SensitiveTitle)}**\\\n> {MarkdownText.Escape(ExportWording.SensitiveText(null))}");
            }

            var contents = document.Numbered.Select(s => MarkdownText.Escape(s.Title)).ToList();
            if (document.SensitiveLeftOut)
            {
                contents.Add("*Certificates and secrets left out*");
            }

            Paragraph($"**Contents:** {string.Join(" · ", contents)}");
            foreach (var section in document.Sections)
            {
                Section(section);
            }

            ExportRecord();
            return _out.ToString().TrimEnd('\n') + "\n";
        }

        private void Title()
        {
            var title = document.Title;
            var facts = document.Facts;
            Paragraph($"# {Heading(title.Name)}");
            Paragraph($"*{MarkdownText.Escape($"{title.KindText} · {title.TemplateName} template v{title.TemplateVersion} · Exported {ExportText.Moment(facts.ExportedAt)}")}*");
            if (title.IsArchived)
            {
                Paragraph($"**Archived.** {MarkdownText.Escape("This record is archived in VITALS.")}");
            }

            if (!string.IsNullOrWhiteSpace(title.ShortDescription))
            {
                Paragraph(MarkdownText.Escape(title.ShortDescription, lineStart: true));
            }

            var items = new List<string>();
            if (!title.IsSystem)
            {
                items.Add(Item("Component of", MarkdownText.Escape(title.ParentName is null ? title.SystemName ?? string.Empty : $"{title.ParentName} in {title.SystemName}")));
            }

            if (title.Aliases.Count > 0)
            {
                items.Add(Item("Also known as", MarkdownText.Escape(string.Join(", ", title.Aliases))));
            }

            if (title.ClassCode is not null)
            {
                items.Add(Item("Class", MarkdownText.Escape($"{title.ClassCode}, {ExportWording.ReviewCycle(title)}")));
            }

            items.AddRange(title.Pinned.Select(row => Item(row.Label, OneLine(row))));
            if (title.TypeLabel is not null)
            {
                items.Add(Item("Type", MarkdownText.Escape(title.TypeLabel)));
            }

            if (title.OwnerName is not null)
            {
                items.Add(Item("Owner", MarkdownText.Escape(title.OwnerEmail is null ? title.OwnerName : $"{title.OwnerName} · {title.OwnerEmail}")));
            }

            items.Add(Item("Template", MarkdownText.Escape($"{title.TemplateName} (v{title.TemplateVersion})")));
            items.Add(Item("Last reviewed", MarkdownText.Escape(title.LastReviewedAt is { } at ? $"{ExportText.Day(at)} {ExportWording.LastReviewed(title, facts.Day)}" : ExportWording.LastReviewed(title, facts.Day))));
            var note = ExportWording.NextReviewNote(title);
            items.Add(Item("Next review due", MarkdownText.Escape(note.Length > 0 ? $"{ExportText.Day(title.NextReviewDue)} · {note}" : ExportText.Day(title.NextReviewDue))));
            items.Add(Item("In this file", MarkdownText.Escape(ExportWording.Included(document))));
            Paragraph(string.Join("\n", items));
        }

        private static string Item(string label, string value) => $"- **{MarkdownText.Escape(label)}:** {value}";

        private void Section(ExportSection section)
        {
            if (section.IsLeftOut)
            {
                Paragraph($"> **{MarkdownText.Escape(ExportWording.LeftOutTitle)}** {MarkdownText.Escape(ExportWording.LeftOutText(document))}");
                return;
            }

            Paragraph($"## {Heading(section.Title)}");
            if (section.RecordOnly)
            {
                Paragraph("*Added to this record*");
            }

            if (section.EndNote is { Length: > 0 } end)
            {
                Paragraph($"*{MarkdownText.Escape(end)}*");
            }

            Blocks(section.Blocks, 2);
        }

        private void ExportRecord()
        {
            var facts = document.Facts;
            Paragraph("---");
            Paragraph($"**Export record** · {MarkdownText.Escape("vitals.export/v1")}");
            Paragraph(string.Join("\n", new[]
            {
                Item("Exported", MarkdownText.Escape(ExportText.Moment(facts.ExportedAt))),
                Item("By", MarkdownText.Escape(facts.ExportedBy)),
                Item("Format", MarkdownText.Escape(files.Count > 0 ? "Markdown, in a .zip with its attachments" : "Markdown")),
                Item("Included", MarkdownText.Escape(ExportWording.Included(document))),
                Item("Record last changed", MarkdownText.Escape(ExportWording.LastChanged(document))),
            }));
            Paragraph(MarkdownText.Escape(ExportWording.CopyNote(document), lineStart: true));
        }

        /// <summary>Blocks under a heading of level <paramref name="depth"/>: anything with a heading of its own goes one deeper.</summary>
        private void Blocks(IEnumerable<ExportBlock> blocks, int depth)
        {
            foreach (var block in blocks)
            {
                Paragraph(Block(block, depth));
            }
        }

        private string Block(ExportBlock block, int depth) => block switch
        {
            ParagraphBlock p => MarkdownText.Inlines(p.Inlines),
            HeadingBlock h => $"{new string('#', Math.Min(6, 4 + h.Level))} {Heading(h.Text)}",
            ListBlock l => List(l, depth),
            CodeBlock c => Fenced(c.Text),
            QuoteBlock q => string.Join("\n", Join(q.Blocks.Select(b => Block(b, depth))).Split('\n').Select(line => line.Length == 0 ? ">" : $"> {line}")),
            KeyValueBlock kv => Join(kv.Rows.Select(row => Row(row, depth))),
            TableBlock t => Table(t),
            CardBlock c => Card(c, depth + 1),
            ValueSlotBlock v => MarkdownText.Escape(v.Text),
            ImageBlock i => Image(i),
            FileListBlock f => string.Join("\n", f.Files.Select(File)),
            ComponentBlock c => Component(c, depth + 1),
            KnowledgeEntryBlock k => Entry(k, depth + 1),
            _ => string.Empty,
        };

        /// <summary>"**Label:** value", or the label alone above a value of several blocks.</summary>
        private string Row(KeyValueRow row, int depth)
        {
            var note = row.Note is { Length: > 0 } n ? $" · *{MarkdownText.Escape(n)}*" : string.Empty;
            if (row.Value is [ParagraphBlock or ValueSlotBlock])
            {
                return $"**{MarkdownText.Escape(row.Label)}:** {RowText(row)}{note}";
            }

            return Join(row.Value.Select(b => Block(b, depth)).Prepend($"**{MarkdownText.Escape(row.Label)}:**{note}"));
        }

        /// <summary>A row's value on one line, its line breaks read as " · " (the title block's list).</summary>
        private static string OneLine(KeyValueRow row) =>
            MarkdownText.Inlines(row.Value.OfType<ParagraphBlock>().SelectMany(p => p.Inlines).Select(i => i is LineBreak ? new TextRun(" · ") : i).ToList());

        private static string RowText(KeyValueRow row) => row.Value switch
        {
            [ParagraphBlock p] => MarkdownText.Inlines(p.Inlines),
            [ValueSlotBlock v] => MarkdownText.Escape(v.Text),
            _ => string.Join(" ", row.Value.OfType<ParagraphBlock>().Select(p => MarkdownText.Inlines(p.Inlines))),
        };

        private string List(ListBlock list, int depth)
        {
            var lines = new List<string>();
            for (var i = 0; i < list.Items.Count; i++)
            {
                var marker = list.Ordered ? $"{i + 1}. " : "- ";
                var body = Join(list.Items[i].Select(b => Block(b, depth))).Split('\n');
                lines.Add(marker + body[0]);
                lines.AddRange(body.Skip(1).Select(line => line.Length == 0 ? string.Empty : new string(' ', marker.Length) + line));
            }

            return string.Join("\n", lines);
        }

        private static string Fenced(string code)
        {
            // Longer than any run of backticks in the code, wherever it is: a closing fence may be indented.
            var longest = MarkdownText.LongestBacktickRun(code);
            var fence = new string('`', Math.Max(3, longest + 1));
            return $"{fence}\n{code}\n{fence}";
        }

        internal static string Table(TableBlock table)
        {
            var width = table.Columns.Count;
            var lines = new List<string>
            {
                "| " + string.Join(" | ", table.Columns.Select(c => c.Header.Length == 0 ? " " : MarkdownText.Escape(c.Header))) + " |",
                "| " + string.Join(" | ", table.Columns.Select(_ => "---")) + " |",
            };
            foreach (var row in table.Rows)
            {
                var cells = row switch
                {
                    ExportGroupRow group => [$"**{MarkdownText.Escape(group.Label)}**{(group.Note is { } note ? $" · {MarkdownText.Escape(note)}" : string.Empty)}", .. Enumerable.Repeat(" ", width - 1)],
                    ExportDataRow data => data.Cells.Select(cell => cell.Count == 0 ? " " : MarkdownText.Inlines(cell, inTable: true)).ToList(),
                    _ => [],
                };
                lines.Add("| " + string.Join(" | ", cells) + " |");
            }

            return string.Join("\n", lines);
        }

        private string Card(CardBlock card, int level)
        {
            var parts = new List<string> { $"{new string('#', Math.Min(6, level))} {Heading($"{card.Kind}: {card.Title}")}" };
            if (card.Tag is { } tag)
            {
                parts.Add($"**{MarkdownText.Escape($"{tag.Label} {tag.DaysText}")}**");
            }

            parts.AddRange(card.Rows.Select(row => Row(row, level)));
            return Join(parts);
        }

        private string Component(ComponentBlock component, int level)
        {
            var parts = new List<string> { $"{new string('#', Math.Min(6, level))} {Heading(component.Name)}" };
            var kicker = string.Join(" · ", new[] { component.Kicker }.Concat(component.Kinds).Concat(component.IsArchived ? ["Archived"] : []));
            parts.Add($"*{MarkdownText.Escape(kicker)}*");
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                parts.Add(MarkdownText.Escape(component.ShortDescription, lineStart: true));
            }

            foreach (var part in component.Parts)
            {
                parts.Add($"{new string('#', Math.Min(6, level + 1))} {Heading(part.Title)}");
                parts.AddRange(part.Blocks.Select(b => Block(b, level + 1)));
            }

            return Join(parts);
        }

        private string Entry(KnowledgeEntryBlock entry, int level)
        {
            var meta = new List<string>();
            if (entry.RecordName is { } on)
            {
                meta.Add(on);
            }

            meta.Add(ExportWording.EntryDate(entry));
            if (entry.Tags.Count > 0)
            {
                meta.Add($"Tags: {string.Join(", ", entry.Tags)}");
            }

            return Join(new[]
                {
                    $"{new string('#', Math.Min(6, level))} {Heading($"{entry.Number} {entry.Title}")}",
                    $"*{MarkdownText.Escape(string.Join(" · ", meta))}*",
                }
                .Concat(entry.Body.Select(row => Row(row, level))));
        }

        private string Image(ImageBlock image)
        {
            if (!files.TryGetValue(image.Attachment.Id, out var file))
            {
                return $"*{MarkdownText.Escape($"See attachment {image.Attachment.FileName}")}*";
            }

            var picture = $"![{MarkdownText.Escape(image.Alt)}]({MarkdownText.Target(file.Path)})";
            return image.Captioned ? $"{picture}\n\n{MarkdownText.Code(image.Attachment.FileName)} · {MarkdownText.Escape(ExportWording.FileFacts(image.Attachment))}" : picture;
        }

        private string File(ExportAttachment attachment)
        {
            var where = files.TryGetValue(attachment.Id, out var file)
                ? $"[{MarkdownText.Escape(file.Path)}]({MarkdownText.Target(file.Path)})"
                : MarkdownText.Escape(ExportWording.NotCarried(attachment));
            return $"- {MarkdownText.Code(attachment.FileName)} · {MarkdownText.Escape(ExportWording.FileFacts(attachment))} · {where}";
        }

        private static string Heading(string text) => MarkdownText.Escape(text);

        private static string Join(IEnumerable<string> parts) => string.Join("\n\n", parts.Where(p => p.Length > 0));

        private void Paragraph(string text)
        {
            if (text.Length > 0)
            {
                _out.Append(text).Append("\n\n");
            }
        }
    }
}
