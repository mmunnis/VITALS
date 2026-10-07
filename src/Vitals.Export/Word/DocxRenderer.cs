using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Vitals.Core.Export;
using A = DocumentFormat.OpenXml.Drawing;
using Ap = DocumentFormat.OpenXml.ExtendedProperties;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Vitals.Export.Word;

/// <summary>
/// The Word export (sub-project 3 spec 3b): the export document as a .docx made with the Open XML SDK, in the approved
/// sample's mapping (<c>docs/design-samples/sub-project-3/exported-system.html</c>, "Show Word and PDF mapping"). Real
/// heading styles (Title for the record, Heading 1 for a section, Heading 2 for a component, a knowledge entry or a
/// certificate or secret, Heading 3 for a component's part), so the navigation pane and the table of contents work; Word
/// tables for the plate, fields and data; numbered and bulleted lists; inline pictures; document properties holding the
/// title, the author and the organization. A page header from page 2, a footer on every page. Every piece of text is
/// written as text (the SDK escapes it); links are http, https or mailto only; pictures are PNG, JPEG or GIF of the
/// record's own, within <see cref="ImageSize"/>'s limits, or "See attachment …". The only fields are the contents, PAGE
/// and NUMPAGES, which the renderer writes itself.
/// </summary>
public static class DocxRenderer
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static RenderedExport Render(ExportDocument document, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(theme);
        return new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "docx"), ContentType, new Writer(document, theme).Write());
    }

    /// <summary>One export's document. Sizes are twips (twentieths of a point) and half-points, as WordprocessingML has them.</summary>
    internal sealed class Writer
    {
        private const long EmuPerPixel = 9525;
        private const long EmuPerTwip = 635;

        private readonly ExportDocument _document;
        private readonly ExportTheme _theme;
        private readonly int _width;
        private readonly string _accent;
        private readonly string _head;
        private readonly string _mono = ExportFonts.MartianMono;
        private MainDocumentPart _main = null!;
        private readonly List<bool> _lists = [];
        private readonly Dictionary<Guid, string> _parts = [];
        private uint _pictures;
        private int _bookmarks;

        public Writer(ExportDocument document, ExportTheme theme)
        {
            _document = document;
            _theme = theme;
            _width = (int)Math.Round(ExportPage.TextWidthPt(theme.Paper) * 20);
            _accent = theme.SafeAccent.TrimStart('#');
            _head = theme.SafeHeadingFont;
        }

        private ExportTitle Title => _document.Title;

        private ExportFacts Facts => _document.Facts;

        public byte[] Write()
        {
            using var stream = new MemoryStream();
            using (var package = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
            {
                _main = package.AddMainDocumentPart();
                var body = new Body();
                _main.Document = new Document(body);

                RunningHead(body);
                Plate(body);
                if (Facts.ContainsSensitive)
                {
                    Notice(body);
                }

                Contents(body);
                var number = 0;
                foreach (var section in _document.Sections)
                {
                    Section(body, section, section.IsLeftOut ? 0 : ++number);
                }

                ExportRecord(body);
                body.Append(SectionProperties());

                _main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(DocxStyles.Styles(_theme, _width));
                _main.AddNewPart<NumberingDefinitionsPart>().Numbering = new Numbering(DocxStyles.Numbering(_lists));
                _main.AddNewPart<DocumentSettingsPart>().Settings = new Settings(DocxStyles.Settings);
                _main.AddNewPart<FontTablePart>().Fonts = new Fonts(DocxStyles.Fonts(_theme));

                package.PackageProperties.Title = Printed.Clean(Title.Name);
                package.PackageProperties.Creator = Printed.Clean(Facts.ExportedBy);
                package.PackageProperties.LastModifiedBy = Printed.Clean(Facts.ExportedBy);
                package.PackageProperties.Subject = Title.KindText;
                package.PackageProperties.Created = Facts.ExportedAt;
                package.PackageProperties.Modified = Facts.ExportedAt;
                var app = package.AddExtendedFilePropertiesPart();
                app.Properties = new Ap.Properties(new Ap.Application("VITALS"));
                if (!string.IsNullOrWhiteSpace(_theme.OrganizationName))
                {
                    app.Properties.Append(new Ap.Company(Printed.Clean(_theme.OrganizationName.Trim())));
                }
            }

            return stream.ToArray();
        }

        // ---------------------------------------------------------------- pages

        /// <summary>The page: the theme's paper and the sample's margins, a different first page (no header there), the header and footer.</summary>
        private SectionProperties SectionProperties()
        {
            var (width, height) = ExportPage.SizeMm(_theme.Paper);
            var header = _main.AddNewPart<HeaderPart>();
            header.Header = new Header(HeaderParagraph());
            var first = _main.AddNewPart<HeaderPart>();
            first.Header = new Header(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Header" })));
            var footer = _main.AddNewPart<FooterPart>();
            footer.Footer = new Footer(FooterParagraph());
            var firstFooter = _main.AddNewPart<FooterPart>();
            firstFooter.Footer = new Footer(FooterParagraph());
            return new SectionProperties(
                new HeaderReference { Type = HeaderFooterValues.Default, Id = _main.GetIdOfPart(header) },
                new HeaderReference { Type = HeaderFooterValues.First, Id = _main.GetIdOfPart(first) },
                new FooterReference { Type = HeaderFooterValues.Default, Id = _main.GetIdOfPart(footer) },
                new FooterReference { Type = HeaderFooterValues.First, Id = _main.GetIdOfPart(firstFooter) },
                new PageSize { Width = (uint)Twips(width), Height = (uint)Twips(height) },
                new PageMargin
                {
                    Top = Twips(ExportPage.TopMm),
                    Bottom = Twips(ExportPage.BottomMm),
                    Left = (uint)Twips(ExportPage.SideMm),
                    Right = (uint)Twips(ExportPage.SideMm),
                    Header = (uint)Twips(9),
                    Footer = (uint)Twips(10),
                    Gutter = 0U,
                },
                new TitlePage());
        }

        private Paragraph HeaderParagraph()
        {
            var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Header" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width })));
            paragraph.Append(Text(Printed.Clip(ExportWording.PageHeader(_document), 70)));
            paragraph.Append(new Run(new TabChar()));
            paragraph.Append(Text(Printed.Clip(_theme.OrganizationText, 40), Props(color: DocxStyles.Ink)));
            return paragraph;
        }

        private Paragraph FooterParagraph()
        {
            var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Footer" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width })));
            paragraph.Append(Text(Printed.Clip(ExportWording.PageFooter(_document, _theme), 110)));
            paragraph.Append(new Run(new TabChar()));
            RunProperties Page() => Props(font: _mono, size: 15, color: DocxStyles.Ink);
            paragraph.Append(Text("Page ", Page()));
            paragraph.Append(Field("PAGE", "1", Page()));
            paragraph.Append(Text(" of ", Page()));
            paragraph.Append(Field("NUMPAGES", "1", Page()));
            return paragraph;
        }

        /// <summary>A simple field (PAGE, NUMPAGES) with its last result, which Word refreshes.</summary>
        private static SimpleField Field(string instruction, string result, RunProperties properties) =>
            new(new Run(properties, new Text(result))) { Instruction = $" {instruction} " };

        // ---------------------------------------------------------------- the top of the file

        /// <summary>Page 1's running head: the organization left, the kind of record and the export date right.</summary>
        private void RunningHead(Body body)
        {
            var paragraph = new Paragraph(new ParagraphProperties(
                new ParagraphStyleId { Val = "Header" },
                new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 6, Color = DocxStyles.Hair }),
                new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width }),
                new SpacingBetweenLines { After = "240" }));
            if (_theme.SafeLogo is { } logo && ImageSize.Read(logo.Content, logo.ContentType) is { } size)
            {
                var scale = Math.Min(28.0 / size.Height, 160.0 / size.Width);
                paragraph.Append(new Run(Picture(logo.Content, logo.ContentType, (long)(size.Width * scale * EmuPerPixel), (long)(size.Height * scale * EmuPerPixel), string.Empty, "Logo", null)));
                paragraph.Append(Text(" "));
            }

            paragraph.Append(Text(Printed.Clip(_theme.OrganizationText, 60), Props(color: DocxStyles.Ink, size: 18)));
            paragraph.Append(new Run(new TabChar()));
            paragraph.Append(Text(ExportWording.RunningHead(_document)));
            body.Append(paragraph);
        }

        /// <summary>The title block: a VITALS Plate table, the class shaded with the accent, the facts a grid of three.</summary>
        private void Plate(Body body)
        {
            var facts = new List<(string Label, IEnumerable<OpenXmlElement> Value)>();
            // A pinned value too long for a cell of the plate (which keeps to one page) follows the plate instead.
            var below = Title.Pinned.Where(p => !Printed.FitsInRow(p.Value) || ExportValues.PlainText(p.Value.OfType<ParagraphBlock>().SelectMany(b => b.Inlines)).Length > 300).ToList();
            foreach (var pinned in Title.Pinned.Except(below))
            {
                facts.Add((pinned.Label, CellContent(pinned.Value, (_width - 1980) / 3, semibold: true)));
            }

            if (Title.TypeLabel is { } type)
            {
                facts.Add(("Type", Fact(type, null)));
            }

            if (Title.OwnerName is { } owner)
            {
                facts.Add(("Owner", Fact(owner, Title.OwnerEmail)));
            }

            facts.Add(("Template", Fact($"{Title.TemplateName} (v{Title.TemplateVersion})", null)));
            facts.Add(("Last reviewed", Title.LastReviewedAt is { } at ? Fact(ExportText.Day(at), ExportWording.LastReviewed(Title, Facts.Day)) : Fact(ExportWording.LastReviewed(Title, Facts.Day), null)));
            var note = ExportWording.NextReviewNote(Title);
            facts.Add(("Next review due", Fact(ExportText.Day(Title.NextReviewDue), note.Length > 0 ? note : null)));

            var classWidth = 1980;
            var factWidth = (_width - classWidth) / 3;
            var table = NewTable("VitalsPlate", [classWidth, factWidth, factWidth, factWidth]);

            var stripText = new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new Tabs(new TabStop { Val = TabStopValues.Center, Position = (_width - 400) / 2 }, new TabStop { Val = TabStopValues.Right, Position = _width - 400 })),
                Text($"VITALS · {Title.KindText}", Props(size: 16)),
                new Run(new TabChar()),
                Text($"{Title.TemplateName} template v{Title.TemplateVersion}", Props(size: 16)),
                new Run(new TabChar()),
                Text($"Exported {ExportText.Moment(Facts.ExportedAt)}", Props(size: 16)));
            table.Append(new TableRow(Cell(_width, [stripText], span: 4, fill: DocxStyles.Panel, margins: (60, 60))));

            var title = new List<OpenXmlElement>();
            if (!Title.IsSystem)
            {
                var parent = Title.ParentName is null ? Title.SystemName : $"{Title.ParentName} in {Title.SystemName}";
                title.Add(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "80" }),
                    Text("Component of ", Props(color: "FFFFFF", fill: _accent, bold: true)),
                    Text(" " + (parent ?? string.Empty), Props(color: DocxStyles.Ink, bold: true, size: 20))));
            }

            title.Add(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Title" }), Text(Title.Name)));
            if (Title.IsArchived)
            {
                title.Add(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "80" }), Text("Archived", Props(color: DocxStyles.Ink, bold: true, fill: "E6E9EC"))));
            }

            if (Title.Aliases.Count > 0)
            {
                title.Add(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }),
                    Text("Also known as  "),
                    Text(string.Join("  ·  ", Title.Aliases), Props(color: DocxStyles.Ink))));
            }

            if (!string.IsNullOrWhiteSpace(Title.ShortDescription))
            {
                title.Add(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(Title.ShortDescription, Props(size: 23))));
            }

            var classCell = Cell(classWidth, ClassBlock(), fill: _accent, merge: MergedCellValues.Restart, align: TableVerticalAlignmentValues.Center);
            table.Append(new TableRow(classCell, Cell(_width - classWidth, title, span: 3)));
            for (var r = 0; r < (facts.Count + 2) / 3; r++)
            {
                var row = new TableRow(Cell(classWidth, [new Paragraph()], fill: _accent, merge: MergedCellValues.Continue));
                for (var c = 0; c < 3; c++)
                {
                    var index = (r * 3) + c;
                    var content = new List<OpenXmlElement> { Label(index < facts.Count ? facts[index].Label : string.Empty) };
                    if (index < facts.Count)
                    {
                        content.AddRange(facts[index].Value);
                    }

                    row.Append(Cell(factWidth, content));
                }

                table.Append(row);
            }

            var included = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text("In this file   ", Props(font: _head, caps: true, size: 18)));
            foreach (var (text, on) in ExportWording.InThisFile(_document))
            {
                included.Append(Text(on ? "■ " : "□ ", Props(color: on ? DocxStyles.Ink : DocxStyles.Steel, size: 14)));
                included.Append(Text(text + "     ", Props(color: on ? DocxStyles.Ink : DocxStyles.Steel)));
            }

            table.Append(new TableRow(Cell(_width, [included], span: 4, fill: DocxStyles.Panel, margins: (80, 80), top: (DocxStyles.Edge, 12))));
            Whole(table);
            KeepTogether(table);
            body.Append(table);
            body.Append(Spacer());
            if (below.Count > 0)
            {
                body.Append(KeyValues(below, _width, depth: 0));
                body.Append(Spacer());
            }
        }

        private IEnumerable<OpenXmlElement> ClassBlock()
        {
            var dim = Props(color: "D0D3D8", bold: true, size: 16, caps: true, font: _head);
            yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text("Class", dim));
            yield return new Paragraph(
                new ParagraphProperties(new SpacingBetweenLines { Before = "120", After = "60", Line = "240", LineRule = LineSpacingRuleValues.Auto }, new Justification { Val = JustificationValues.Center }),
                Text(Title.ClassCode ?? "–", Props(font: _head, bold: true, size: 132, color: "FFFFFF")));
            yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Center }), Text(ExportWording.ReviewCycle(Title), dim));
        }

        private IEnumerable<OpenXmlElement> Fact(string value, string? small)
        {
            yield return new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(value, Props(bold: true)));
            if (small is not null)
            {
                yield return new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(small));
            }
        }

        /// <summary>The sensitive notice at the top of the document: a shaded one-cell table.</summary>
        private void Notice(Body body)
        {
            var table = NewTable(null, [_width]);
            table.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.Edge, 12, left: (DocxStyles.Amber, 48));
            var content = new List<OpenXmlElement>
            {
                new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "40" }), Text("Sensitive", Props(color: DocxStyles.Ink, bold: true))),
                new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "40" }), Text(ExportWording.SensitiveTitle, Props(bold: true, size: 23))),
                new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(ExportWording.SensitiveText(_theme))),
            };
            table.Append(new TableRow(Cell(_width, content, fill: DocxStyles.AmberSoft, margins: (160, 160), sides: 200)));
            body.Append(table);
            body.Append(Spacer());
        }

        /// <summary>
        /// The contents: a table-of-contents field built from Heading 1 and 2, which Word fills with page numbers when it
        /// opens the file. Until then (and in readers that don't update fields) it lists the sections and what they hold.
        /// </summary>
        private void Contents(Body body)
        {
            body.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "TOCHeading" }), Text("Contents")));
            var entries = new List<(string Text, int Level, string Anchor)>();
            var number = 0;
            foreach (var section in _document.Numbered)
            {
                entries.Add(($"{++number:00} {section.Title}", 1, Bookmark(number)));
                foreach (var block in section.Blocks)
                {
                    if (Heading2(block) is { } heading)
                    {
                        entries.Add((heading, 2, string.Empty));
                    }
                }
            }

            for (var i = 0; i < entries.Count; i++)
            {
                var (text, level, anchor) = entries[i];
                var paragraph = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = level == 1 ? "TOC1" : "TOC2" }));
                if (i == 0)
                {
                    paragraph.Append(
                        new Run(new FieldChar { FieldCharType = FieldCharValues.Begin, Dirty = true }),
                        new Run(new FieldCode(" TOC \\o \"1-2\" \\h \\z \\u ") { Space = SpaceProcessingModeValues.Preserve }),
                        new Run(new FieldChar { FieldCharType = FieldCharValues.Separate }));
                }

                paragraph.Append(anchor.Length > 0 ? new Hyperlink(Text(text)) { Anchor = anchor, History = true } : Text(text));
                if (i == entries.Count - 1)
                {
                    paragraph.Append(new Run(new FieldChar { FieldCharType = FieldCharValues.End }));
                }

                body.Append(paragraph);
            }

            if (_document.SensitiveLeftOut)
            {
                body.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }), Text("— Certificates and secrets left out")));
            }
        }

        /// <summary>What a block's Heading 2 says, for the contents until Word updates them.</summary>
        private static string? Heading2(ExportBlock block) => block switch
        {
            ComponentBlock component => component.Name,
            KnowledgeEntryBlock entry => $"{entry.Number} {entry.Title}",
            CardBlock card => $"{CardKindText(card)} {card.Title}",
            _ => null,
        };

        // ---------------------------------------------------------------- sections

        private void Section(Body body, ExportSection section, int number)
        {
            if (section.IsLeftOut)
            {
                var plate = NewTable(null, [_width]);
                plate.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.HairStrong, 4, dashed: true);
                plate.Append(new TableRow(Cell(_width, [new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }),
                    Text(ExportWording.LeftOutTitle, Props(bold: true)),
                    Text(" " + ExportWording.LeftOutText(_document)))], margins: (120, 120), sides: 200)));
                body.Append(Spacer());
                body.Append(plate);
                return;
            }

            var id = ++_bookmarks;
            body.Append(new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                new BookmarkStart { Id = id.ToString(CultureInfo.InvariantCulture), Name = Bookmark(number) },
                new Run(new RunProperties(new RunStyle { Val = "VitalsNumber" }), new Text($" {number:00} ") { Space = SpaceProcessingModeValues.Preserve }),
                Text(" "),
                Text(section.Title),
                new BookmarkEnd { Id = id.ToString(CultureInfo.InvariantCulture) }));
            if (section.RecordOnly || section.EndNote is { Length: > 0 })
            {
                body.Append(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new KeepNext(), new SpacingBetweenLines { Before = "0", After = "120" }),
                    section.RecordOnly ? Text("Added to this record", Props(font: _head, caps: true)) : Text(section.EndNote!)));
            }

            Blocks(body, section.Blocks, _width, depth: 0);
        }

        /// <summary>Blocks in order, into the body or a table cell <paramref name="width"/> twips wide.</summary>
        private void Blocks(OpenXmlCompositeElement into, IReadOnlyList<ExportBlock> blocks, int width, int depth)
        {
            ExportBlock? previous = null;
            foreach (var block in blocks)
            {
                switch (block)
                {
                    case KeyValueBlock kv:
                        into.Append(KeyValues(kv.Rows, width, depth));
                        into.Append(Spacer());
                        break;
                    case TableBlock table:
                        into.Append(DataTable(table, width));
                        into.Append(Spacer());
                        break;
                    case CardBlock card:
                        Card(into, card, width, depth);
                        break;
                    case ComponentBlock component:
                        Component(into, component, depth, previous is ComponentBlock);
                        break;
                    case KnowledgeEntryBlock entry:
                        Entry(into, entry, width, depth);
                        break;
                    case FileListBlock files:
                        into.Append(Files(files, width));
                        into.Append(Spacer());
                        break;
                    case ImageBlock image:
                        Figure(into, image, width);
                        break;
                    default:
                        into.Append(Prose(block, width, 0));
                        break;
                }

                previous = block;
            }
        }

        /// <summary>Paragraphs, rich-text headings, lists, code, quotes and value slots.</summary>
        private IEnumerable<OpenXmlElement> Prose(ExportBlock block, int width, int level, string? style = null)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    yield return Paragraph(style, paragraph.Inlines);
                    break;
                case HeadingBlock heading:
                    yield return new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = heading.Level == 1 ? "Heading4" : "Heading5" }), Text(heading.Text));
                    break;
                case ListBlock list:
                    foreach (var element in List(list, width, level))
                    {
                        yield return element;
                    }

                    break;
                case CodeBlock code:
                    var pre = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCode" }));
                    var lines = code.Text.ReplaceLineEndings("\n").Split('\n');
                    for (var i = 0; i < lines.Length; i++)
                    {
                        var run = new Run(new Text(Printed.Clean(lines[i])) { Space = SpaceProcessingModeValues.Preserve });
                        if (i > 0)
                        {
                            run.PrependChild(new Break());
                        }

                        pre.Append(run);
                    }

                    yield return pre;
                    break;
                case QuoteBlock quote:
                    foreach (var inner in quote.Blocks)
                    {
                        foreach (var element in Prose(inner, width, level, "VitalsQuote"))
                        {
                            yield return element;
                        }
                    }

                    break;
                case ValueSlotBlock slot:
                    yield return Slot(slot);
                    break;
                case ImageBlock image:
                    yield return InlinePicture(image, width);
                    break;
                default:
                    break;
            }
        }

        /// <summary>A list: Word numbering, a list of its own so numbers start at 1, a list in an item one level in.</summary>
        private IEnumerable<OpenXmlElement> List(ListBlock list, int width, int level)
        {
            _lists.Add(list.Ordered);
            var numId = _lists.Count;
            foreach (var item in list.Items)
            {
                var first = true;
                foreach (var block in item)
                {
                    if (block is ListBlock inner)
                    {
                        foreach (var element in List(inner, width, Math.Min(level + 1, 8)))
                        {
                            yield return element;
                        }
                    }
                    else if (first && block is ParagraphBlock paragraph)
                    {
                        var p = Paragraph("ListParagraph", paragraph.Inlines);
                        p.ParagraphProperties!.NumberingProperties = new NumberingProperties(new NumberingLevelReference { Val = level }, new NumberingId { Val = numId });
                        yield return p;
                    }
                    else
                    {
                        foreach (var element in Prose(block, width, level))
                        {
                            if (element is Paragraph p)
                            {
                                p.ParagraphProperties ??= new ParagraphProperties();
                                p.ParagraphProperties.Indentation = new Indentation { Left = ((level + 1) * 360).ToString(CultureInfo.InvariantCulture) };
                            }

                            yield return element;
                        }
                    }

                    first = false;
                }
            }
        }

        /// <summary>A secret's value slot: "Value stored in VITALS" in a dashed box, never the value.</summary>
        private Paragraph Slot(ValueSlotBlock slot) =>
            new(
                new ParagraphProperties(new SpacingBetweenLines { After = "0" }),
                Text(" " + slot.Text + " ", Props(bold: slot.Stored, color: slot.Stored ? DocxStyles.Ink : DocxStyles.Steel, size: 19, border: true)));

        /// <summary>Fields as label and value: a VITALS Fields table, label 30 %, label in the heading font.</summary>
        private Table KeyValues(IReadOnlyList<KeyValueRow> rows, int width, int depth)
        {
            var label = width * 3 / 10;
            var table = NewTable("VitalsFields", [label, width - label]);
            foreach (var row in rows)
            {
                var value = CellContent(row.Value, width - label).ToList();
                if (row.Note is { Length: > 0 } note && value.LastOrDefault() is Paragraph last)
                {
                    last.Append(Text($" · {note}", Props(color: DocxStyles.Steel, size: 19)));
                }

                // A long value may run over pages: only a short row is kept whole.
                var line = new TableRow(Cell(label, [Label(row.Label)]), Cell(width - label, value));
                if (Printed.FitsInRow(row.Value))
                {
                    line.PrependChild(new TableRowProperties(new CantSplit()));
                }

                table.Append(line);
            }

            return table;
        }

        /// <summary>A cell's blocks: anything a cell can hold, including a table (Word nests them).</summary>
        private List<OpenXmlElement> CellContent(IReadOnlyList<ExportBlock> blocks, int width, bool semibold = false)
        {
            var cell = new TableCell();
            Blocks(cell, blocks, width, depth: 1);
            var content = cell.ChildElements.Select(e => e.CloneNode(true)).ToList();
            while (content.Count > 1 && content[^1] is Paragraph { ChildElements.Count: <= 1 } spacer && spacer.InnerText.Length == 0)
            {
                content.RemoveAt(content.Count - 1);
            }

            if (content.Count == 0 || content[^1] is Table)
            {
                content.Add(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0", Line = "20", LineRule = LineSpacingRuleValues.Exact })));
            }

            foreach (var paragraph in content.OfType<Paragraph>())
            {
                paragraph.ParagraphProperties ??= new ParagraphProperties();
                paragraph.ParagraphProperties.ParagraphStyleId ??= new ParagraphStyleId { Val = "VitalsCell" };
                if (semibold)
                {
                    foreach (var run in paragraph.Descendants<Run>())
                    {
                        run.RunProperties ??= new RunProperties();
                        run.RunProperties.Bold ??= new Bold();
                    }
                }
            }

            return content;
        }

        /// <summary>A data table (style VITALS Table): its header row repeats on each page, a row never splits, a row per group heads its rows.</summary>
        private Table DataTable(TableBlock block, int width)
        {
            var widths = TableWidths.For(block, width / 20.0, _theme).Select(w => (int)Math.Floor(w * 20)).ToArray();
            var table = NewTable("VitalsTable", widths);
            if (block.Columns.Any(c => c.Header.Length > 0))
            {
                var header = new TableRow(new TableRowProperties(new CantSplit(), new TableHeader()));
                for (var i = 0; i < block.Columns.Count; i++)
                {
                    header.Append(Cell(widths[i], [Label(block.Columns[i].Header)], bottom: (DocxStyles.Ink, 12)));
                }

                table.Append(header);
            }

            foreach (var row in block.Rows)
            {
                var line = new TableRow();
                if (row is ExportGroupRow || (row is ExportDataRow cells && cells.Cells.All(c => ExportValues.PlainText(c).Length <= Printed.CellCharacters)))
                {
                    line.Append(new TableRowProperties(new CantSplit()));
                }

                if (row is ExportGroupRow group)
                {
                    var text = new Paragraph(
                        new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCell" }, new KeepNext(), new SpacingBetweenLines { Before = "120", After = "0" }),
                        Text(group.Label, Props(font: _head, bold: true, caps: true, size: 20)));
                    if (group.Note is { } note)
                    {
                        text.Append(Text("  " + note, Props(color: DocxStyles.Steel, size: 18)));
                    }

                    line.Append(Cell(widths.Sum(), [text], span: block.Columns.Count, bottom: (DocxStyles.HairStrong, 4)));
                }
                else if (row is ExportDataRow data)
                {
                    for (var i = 0; i < block.Columns.Count; i++)
                    {
                        line.Append(Cell(widths[i], [Paragraph("VitalsCell", i < data.Cells.Count ? data.Cells[i] : [], small: true)]));
                    }
                }

                table.Append(line);
            }

            return table;
        }

        /// <summary>A certificate or secret: Heading 2 for its subject (the expiry tag a shaded run), then a VITALS Fields table.</summary>
        private void Card(OpenXmlCompositeElement into, CardBlock card, int width, int depth)
        {
            var heading = new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }),
                Text(CardKindText(card) + "  ", Props(font: _head, caps: true, color: DocxStyles.Steel, size: 18, bold: false)),
                Text(card.Title, Props(font: _mono, size: 20)));
            if (card.Tag is { } tag)
            {
                var (fill, color) = tag.Severity == ExpirySeverity.Warning ? (DocxStyles.Amber, DocxStyles.Ink) : (DocxStyles.Red, "FFFFFF");
                heading.Append(Text("  "));
                heading.Append(Text($" {tag.Label} ", Props(font: _head, caps: true, size: 17, fill: fill, color: color)));
                heading.Append(Text($"{tag.DaysText} ", Props(font: _mono, size: 17, fill: fill, color: color, bold: false)));
            }

            into.Append(heading);
            var table = KeyValues(card.Rows, width, depth);
            KeepTogether(table);
            into.Append(table);
            into.Append(Spacer());
        }

        private static string CardKindText(CardBlock card) => card.Kind == CardKind.Certificate ? "Certificate" : "Secret";

        /// <summary>A component: a kicker, Heading 2 for its name with its kinds, its description, Heading 3 for each part.</summary>
        private void Component(OpenXmlCompositeElement into, ComponentBlock component, int depth, bool afterAnother)
        {
            var kicker = new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new KeepNext());
            if (afterAnother)
            {
                kicker.Append(new ParagraphBorders(new TopBorder { Val = BorderValues.Dashed, Size = 4, Space = 12, Color = DocxStyles.HairStrong }));
            }

            kicker.Append(new SpacingBetweenLines { Before = afterAnother ? "360" : "120", After = "0" });
            into.Append(new Paragraph(kicker, Text(component.Kicker, Props(size: 16))));
            var name = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }, new SpacingBetweenLines { Before = "40" }), Text(component.Name, Props(size: 48)));
            if (component.Kinds.Count > 0)
            {
                name.Append(Text("   " + string.Join("  ·  ", component.Kinds), Props(caps: true, color: DocxStyles.Steel, size: 18, bold: false)));
            }

            if (component.IsArchived)
            {
                name.Append(Text("   Archived", Props(caps: true, size: 18)));
            }

            into.Append(name);
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                into.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new KeepNext()), Text(component.ShortDescription, Props(size: 21))));
            }

            foreach (var part in component.Parts)
            {
                into.Append(new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "Heading3" }), Text(part.Title)));
                Blocks(into, part.Blocks, _width, depth + 1);
            }
        }

        /// <summary>A knowledge entry: Heading 2 with "KB-0031" as text; its filing and tags; Symptoms, Cause and Solution as a VITALS Fields table.</summary>
        private void Entry(OpenXmlCompositeElement into, KnowledgeEntryBlock entry, int width, int depth)
        {
            into.Append(new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Heading2" }),
                Text($" {entry.Number} ", Props(font: _mono, size: 19, color: "FFFFFF", fill: _accent, bold: false)),
                Text("  " + entry.Title, Props(font: _theme.SafeBodyFont, size: 23))));
            var meta = new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new KeepNext()));
            if (entry.RecordName is { } on)
            {
                meta.Append(Text(on + "   ", Props(bold: true, color: DocxStyles.Ink)));
            }

            meta.Append(Text(ExportWording.EntryDate(entry)));
            if (entry.Tags.Count > 0)
            {
                meta.Append(Text("   " + string.Join(" · ", entry.Tags), Props(font: _mono, size: 17)));
            }

            into.Append(meta);
            var table = KeyValues(entry.Body, width, depth);
            KeepTogether(table);
            into.Append(table);
            into.Append(Spacer());
        }

        /// <summary>Attachments listed by name: their type, name and facts, and where the file is.</summary>
        private Table Files(FileListBlock list, int width)
        {
            var widths = new[] { 720, width - 720 - 2400, 2400 };
            var table = NewTable("VitalsTable", widths);
            foreach (var file in list.Files)
            {
                table.Append(new TableRow(
                    new TableRowProperties(new CantSplit()),
                    Cell(widths[0], [new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCell" }), Text(ExportImages.Extension(file.FileName), Props(font: _head, bold: true, caps: true, size: 16, border: true)))]),
                    Cell(widths[1], [
                        new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsCell" }, new SpacingBetweenLines { After = "0" }), Text(file.FileName, Props(font: _mono, size: 18))),
                        new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(ExportWording.FileFacts(file))),
                    ]),
                    Cell(widths[2], [new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new Justification { Val = JustificationValues.Right }), Text(ExportWording.NotCarried(file)))])));
            }

            return table;
        }

        /// <summary>An image in place: an inline picture scaled to the width, with the alt text; its caption in the Attachments section.</summary>
        private void Figure(OpenXmlCompositeElement into, ImageBlock image, int width)
        {
            var picture = InlinePicture(image, width);
            if (image.Captioned && Shown(image) is not null)
            {
                picture.ParagraphProperties!.KeepNext = new KeepNext();
                into.Append(picture);
                var file = image.Attachment;
                into.Append(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }),
                    Text(ExportImages.Extension(file.FileName) + "  ", Props(font: _head, bold: true, caps: true, color: _accent)),
                    Text(file.FileName, Props(font: _mono, size: 18, color: DocxStyles.Ink)),
                    Text("  " + ExportWording.FileFacts(file))));
            }
            else
            {
                into.Append(picture);
            }
        }

        private Paragraph InlinePicture(ImageBlock image, int width)
        {
            if (Shown(image) is not { } size)
            {
                return new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }),
                    Text("See attachment "),
                    Text(image.Attachment.FileName, Props(font: _mono, size: 18)));
            }

            var cx = width * EmuPerTwip;
            var cy = cx * size.Height / size.Width;
            var most = (long)(ExportPage.TextHeightPt(_theme.Paper) * 20 * 0.8) * EmuPerTwip;
            if (cy > most)
            {
                cx = cx * most / cy;
                cy = most;
            }

            return new Paragraph(
                new ParagraphProperties(new SpacingBetweenLines { After = "60" }),
                new Run(Picture(image.Attachment.Content!, image.Attachment.ContentType, cx, cy, image.Alt, image.Attachment.FileName, image.Attachment.Id)));
        }

        /// <summary>The image's size when Word can show it: a PNG, JPEG or GIF with content, within <see cref="ImageSize"/>'s limits.</summary>
        private static ImageSize? Shown(ImageBlock image)
        {
            var file = image.Attachment;
            return file.Content is { } content && ExportImages.ShowsInPlace(ExportFormat.Word, file.ContentType) ? ImageSize.Read(content, file.ContentType) : null;
        }

        /// <summary>A picture inline in the text: the image part and its drawing, with its alt text as the description.</summary>
        /// <remarks>An attachment shown more than once is one image part, used by each drawing.</remarks>
        private Drawing Picture(byte[] content, string contentType, long cx, long cy, string alt, string name, Guid? attachment)
        {
            if (attachment is not { } key || !_parts.TryGetValue(key, out var relationship))
            {
                var part = _main.AddImagePart(contentType switch
                {
                    "image/png" => ImagePartType.Png,
                    "image/jpeg" => ImagePartType.Jpeg,
                    "image/gif" => ImagePartType.Gif,
                    _ => throw new ArgumentException($"{contentType} is not a type a Word export embeds.", nameof(contentType)),
                });
                using (var stream = new MemoryStream(content, writable: false))
                {
                    part.FeedData(stream);
                }

                relationship = _main.GetIdOfPart(part);
                if (attachment is { } fileId)
                {
                    _parts[fileId] = relationship;
                }
            }

            var id = ++_pictures;
            return new Drawing(new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = id, Name = $"Picture {id}", Description = Printed.Clean(alt) },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(new A.GraphicData(
                    new PIC.Picture(
                        new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = 0U, Name = Printed.Clean(name) }, new PIC.NonVisualPictureDrawingProperties()),
                        new PIC.BlipFill(new A.Blip { Embed = relationship }, new A.Stretch(new A.FillRectangle())),
                        new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = cx, Cy = cy }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });
        }

        /// <summary>The export record at the end: when, by whom, the format, what was included, and the record's last change.</summary>
        private void ExportRecord(Body body)
        {
            var cells = new List<(string Label, string Value)> { ("Exported", ExportText.Moment(Facts.ExportedAt)), ("By", Facts.ExportedBy) };
            if (!string.IsNullOrWhiteSpace(_theme.OrganizationName))
            {
                cells.Add(("Organization", _theme.OrganizationName.Trim()));
            }

            cells.Add(("Format", ExportWording.PrintedFormat(Facts.Options.Format, _theme)));
            cells.Add(("Included", ExportWording.Included(_document)));
            cells.Add(("Record last changed", ExportWording.LastChanged(_document)));
            var third = _width / 3;
            var table = NewTable("VitalsPlate", [third, third, _width - (2 * third)]);
            table.Append(new TableRow(Cell(_width, [new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = _width - 400 })),
                Text("Export record", Props(size: 16)),
                new Run(new TabChar()),
                Text("vitals.export/v1", Props(size: 16)))], span: 3, fill: DocxStyles.Panel, margins: (60, 60))));
            for (var r = 0; r < (cells.Count + 2) / 3; r++)
            {
                var row = new TableRow();
                for (var c = 0; c < 3; c++)
                {
                    var index = (r * 3) + c;
                    row.Append(Cell(c == 2 ? _width - (2 * third) : third, index < cells.Count
                        ? [Label(cells[index].Label), new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(cells[index].Value, Props(size: 19, bold: true)))]
                        : [new Paragraph()]));
                }

                table.Append(row);
            }

            table.Append(new TableRow(Cell(_width, [new Paragraph(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsSmall" }, new SpacingBetweenLines { After = "0" }), Text(ExportWording.CopyNote(_document)))], span: 3, fill: DocxStyles.Panel)));
            Whole(table);
            KeepTogether(table);
            body.Append(Spacer());
            body.Append(table);
        }

        // ---------------------------------------------------------------- building blocks

        /// <summary>A paragraph of runs: each style its run properties, links to checked addresses only.</summary>
        private Paragraph Paragraph(string? style, IReadOnlyList<ExportInline> inlines, bool small = false)
        {
            var paragraph = new Paragraph(new ParagraphProperties());
            if (style is not null)
            {
                paragraph.ParagraphProperties!.ParagraphStyleId = new ParagraphStyleId { Val = style };
            }

            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case TextRun run:
                        paragraph.Append(Text(run.Text, Styled(run.Style, small)));
                        break;
                    case LinkRun link when ExportValues.SafeHref(link.Href) is { } href:
                        var relationship = _main.AddHyperlinkRelationship(new Uri(href, UriKind.Absolute), isExternal: true);
                        var properties = Styled(link.Style, small);
                        properties.RunStyle = new RunStyle { Val = "Hyperlink" };
                        paragraph.Append(new Hyperlink(Text(link.Text, properties)) { Id = relationship.Id, History = true });
                        break;
                    case LinkRun unsafeLink:
                        paragraph.Append(Text(unsafeLink.Text, Styled(unsafeLink.Style, small)));
                        break;
                    case LineBreak:
                        paragraph.Append(new Run(new Break()));
                        break;
                }
            }

            return paragraph;
        }

        private RunProperties Styled(TextStyle style, bool small)
        {
            var properties = new RunProperties();
            if ((style & TextStyle.Code) != 0)
            {
                properties.RunStyle = new RunStyle { Val = "VitalsCodeChar" };
            }
            else if ((style & TextStyle.Mono) != 0)
            {
                properties.RunStyle = new RunStyle { Val = "VitalsMono" };
            }

            if ((style & TextStyle.Bold) != 0)
            {
                properties.Bold = new Bold();
            }

            if ((style & TextStyle.Italic) != 0)
            {
                properties.Italic = new Italic();
            }

            if ((style & TextStyle.Muted) != 0)
            {
                properties.Color = new Color { Val = DocxStyles.Steel };
                properties.FontSize = new FontSize { Val = "18" };
            }
            else if (small)
            {
                properties.FontSize = new FontSize { Val = (style & (TextStyle.Mono | TextStyle.Code)) == 0 ? "19" : "16" };
            }

            return properties;
        }

        /// <summary>Run properties in schema order: font, bold, caps, colour, size, border, shading.</summary>
        internal static RunProperties Props(string? font = null, int? size = null, bool? bold = null, bool caps = false, string? color = null, string? fill = null, bool border = false)
        {
            var properties = new RunProperties();
            if (font is not null)
            {
                properties.RunFonts = new RunFonts { Ascii = font, HighAnsi = font, ComplexScript = font };
            }

            if (bold is { } b)
            {
                properties.Bold = new Bold { Val = b };
            }

            if (caps)
            {
                properties.Caps = new Caps();
            }

            if (color is not null)
            {
                properties.Color = new Color { Val = color };
            }

            if (size is { } s)
            {
                properties.FontSize = new FontSize { Val = s.ToString(CultureInfo.InvariantCulture) };
            }

            if (border)
            {
                properties.Border = new Border { Val = BorderValues.Dashed, Size = 4, Space = 0, Color = DocxStyles.Steel };
            }

            if (fill is not null)
            {
                properties.Shading = new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = fill };
            }

            return properties;
        }

        /// <summary>A run of text, kept as written: XML can't hold control characters, so they are dropped.</summary>
        internal static Run Text(string text, RunProperties? properties = null)
        {
            var run = new Run(new Text(Printed.Clean(text)) { Space = SpaceProcessingModeValues.Preserve });
            if (properties is not null)
            {
                run.PrependChild(properties.Parent is null ? properties : (RunProperties)properties.CloneNode(true));
            }

            return run;
        }

        private static Paragraph Label(string text) =>
            new(new ParagraphProperties(new ParagraphStyleId { Val = "VitalsLabel" }, new SpacingBetweenLines { After = "40" }), Text(text));

        /// <summary>An empty paragraph between blocks (Word puts two tables together otherwise).</summary>
        private static Paragraph Spacer() =>
            new(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0", Line = "200", LineRule = LineSpacingRuleValues.Exact }));

        /// <summary>A table of fixed column widths, in twips, in a style of the file's.</summary>
        internal static Table NewTable(string? style, int[] widths)
        {
            var properties = new TableProperties(
                new TableWidth { Width = widths.Sum().ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                new TableLook { Val = "04A0", FirstRow = true, NoVerticalBand = true });
            if (style is not null)
            {
                properties.TableStyle = new TableStyle { Val = style };
            }

            return new Table(properties, new TableGrid(widths.Select(w => new GridColumn { Width = w.ToString(CultureInfo.InvariantCulture) })));
        }

        /// <summary>Table borders: all sides in one colour (dashed for the left-out plate), and a thicker left side when asked.</summary>
        private static TableBorders Borders(string color, uint size, (string Color, uint Size)? left = null, bool dashed = false)
        {
            var style = dashed ? BorderValues.Dashed : BorderValues.Single;
            return new TableBorders(
                new TopBorder { Val = style, Size = size, Space = 0, Color = color },
                new LeftBorder { Val = style, Size = left?.Size ?? size, Space = 0, Color = left?.Color ?? color },
                new BottomBorder { Val = style, Size = size, Space = 0, Color = color },
                new RightBorder { Val = style, Size = size, Space = 0, Color = color });
        }

        internal static TableCell Cell(
            int width,
            IEnumerable<OpenXmlElement> content,
            int span = 1,
            string? fill = null,
            MergedCellValues? merge = null,
            TableVerticalAlignmentValues? align = null,
            (int Top, int Bottom)? margins = null,
            int? sides = null,
            (string Color, uint Size)? top = null,
            (string Color, uint Size)? bottom = null)
        {
            var properties = new TableCellProperties(new TableCellWidth { Width = width.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa });
            if (span > 1)
            {
                properties.GridSpan = new GridSpan { Val = span };
            }

            if (merge is { } m)
            {
                properties.VerticalMerge = new VerticalMerge { Val = m };
            }

            if (top is not null || bottom is not null)
            {
                var borders = new TableCellBorders();
                if (top is { } t)
                {
                    borders.TopBorder = new TopBorder { Val = BorderValues.Single, Size = t.Size, Space = 0, Color = t.Color };
                }

                if (bottom is { } b)
                {
                    borders.BottomBorder = new BottomBorder { Val = BorderValues.Single, Size = b.Size, Space = 0, Color = b.Color };
                }

                properties.TableCellBorders = borders;
            }

            if (fill is not null)
            {
                properties.Shading = new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = fill };
            }

            if (margins is not null || sides is not null)
            {
                var (above, below) = margins ?? (100, 60);
                properties.TableCellMargin = new TableCellMargin(
                    new TopMargin { Width = above.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = (sides ?? 200).ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = below.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = (sides ?? 200).ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa });
            }

            if (align is { } a)
            {
                properties.TableCellVerticalAlignment = new TableCellVerticalAlignment { Val = a };
            }

            var cell = new TableCell(properties);
            var any = false;
            foreach (var element in content)
            {
                cell.Append(element);
                any = true;
            }

            if (!any || cell.LastChild is Table)
            {
                cell.Append(new Paragraph());
            }

            return cell;
        }

        /// <summary>Marks every row of a table of short rows (the plate, the export record) as one that never splits.</summary>
        private static void Whole(Table table)
        {
            foreach (var row in table.Elements<TableRow>())
            {
                row.PrependChild(new TableRowProperties(new CantSplit()));
            }
        }

        /// <summary>
        /// Keeps a table on one page when every row is short enough to keep whole: every row is kept with the next (Word's
        /// way). A table with a long row runs over pages as it must.
        /// </summary>
        private static void KeepTogether(Table table)
        {
            var rows = table.Elements<TableRow>().ToList();
            if (rows.Any(row => row.TableRowProperties?.GetFirstChild<CantSplit>() is null))
            {
                return;
            }

            foreach (var row in rows.Take(rows.Count - 1))
            {
                foreach (var properties in row.Descendants<Paragraph>().Select(p => p.ParagraphProperties ??= new ParagraphProperties()))
                {
                    properties.KeepNext = new KeepNext();
                }
            }
        }

        private static string Bookmark(int number) => $"vitals_s{number}";

        internal static int Twips(double mm) => (int)Math.Round(mm * 1440 / 25.4);
    }
}
