using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Vitals.Core.Export;
using Vitals.Export.Word;
using static Vitals.Export.Word.DocxRenderer.Writer;
using A = DocumentFormat.OpenXml.Drawing;
using Ap = DocumentFormat.OpenXml.ExtendedProperties;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as a Word document (sub-project 3 spec 3c; the export dialog sample's "One page you can edit"):
/// the same page as the PDF, with its caps, sizes, margins and foot, laid out as Word tables a person can edit. The
/// boxes are table cells; a watched date's tag, a system's class and a KB plate are shaded runs. The styles, fonts and
/// their fallbacks are the Word export's (<see cref="DocxStyles"/>). Every piece of text is written as text; links are
/// http, https or mailto only. Unlike a record's export it has no fields, so Word opens it without asking to update any.
/// </summary>
internal static class OnCallWord
{
    public const string ContentType = DocxRenderer.ContentType;

    /// <summary>No fields to update; the file opens in Word's current mode.</summary>
    private const string Settings = """
        <w:settings xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
          <w:defaultTabStop w:val="720"/>
          <w:characterSpacingControl w:val="doNotCompress"/>
          <w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat>
        </w:settings>
        """;

    public static byte[] Render(OnCallPage page, ExportTheme theme)
    {
        using var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            var writer = new Writer(page, theme, main);
            main.Document = new Document(writer.Body());
            var width = writer.Width;
            main.AddNewPart<StyleDefinitionsPart>().Styles = new Styles(DocxStyles.Styles(theme, width));
            main.AddNewPart<DocumentSettingsPart>().Settings = new Settings(Settings);
            main.AddNewPart<FontTablePart>().Fonts = new Fonts(DocxStyles.Fonts(theme));

            var summary = page.Summary;
            package.PackageProperties.Title = Printed.Clean($"{summary.Name} · On-call summary");
            package.PackageProperties.Creator = Printed.Clean(summary.Facts.ExportedBy);
            package.PackageProperties.LastModifiedBy = Printed.Clean(summary.Facts.ExportedBy);
            package.PackageProperties.Subject = "On-call summary";
            package.PackageProperties.Created = summary.Facts.ExportedAt;
            package.PackageProperties.Modified = summary.Facts.ExportedAt;
            var app = package.AddExtendedFilePropertiesPart();
            app.Properties = new Ap.Properties(new Ap.Application("VITALS"));
            if (!string.IsNullOrWhiteSpace(theme.OrganizationName))
            {
                app.Properties.Append(new Ap.Company(Printed.Clean(theme.OrganizationName.Trim())));
            }
        }

        return stream.ToArray();
    }

    private sealed class Writer(OnCallPage page, ExportTheme theme, MainDocumentPart main)
    {
        private const string White = "FFFFFF";
        private const string Dim = "D0D3D8";
        private const string Mono = ExportFonts.MartianMono;

        private readonly string _accent = theme.SafeAccent.TrimStart('#');
        private readonly string _head = theme.SafeHeadingFont;
        private uint _pictures;

        /// <summary>The width text runs across, in twips.</summary>
        public int Width { get; } = Twips(ExportPage.SizeMm(theme.Paper).Width - (2 * OnCallPdf.SideMm));

        private OnCallSummary Summary => page.Summary;

        public Body Body()
        {
            var body = new Body();
            body.Append(Header());
            body.Append(Gap());
            body.Append(Boxes());
            body.Append(Gap());
            body.Append(WhoToCall());
            if (page.Servers is not null || page.ServerCount > 0)
            {
                body.Append(Gap());
                body.Append(Label(Summary.ServersTitle));
                if (page.Servers is { Rows.Count: > 0 } servers)
                {
                    body.Append(Servers(servers));
                    if (page.MoreServers > 0)
                    {
                        body.Append(More(page.MoreServers));
                    }
                }
                else
                {
                    body.Append(SmallPara(ExportText.Count(page.ServerCount, "server", "servers") + " in VITALS"));
                }
            }

            if (page.Problems.Count > 0)
            {
                body.Append(Gap());
                body.Append(new Paragraph(
                    new ParagraphProperties(new KeepNext(), new SpacingBetweenLines { After = "40" }),
                    Text("TOP PROBLEMS", Props(font: _head, size: 17, bold: true)),
                    Text("  ·  " + OnCallText.ProblemsNote.ToUpperInvariant(), Props(font: _head, size: 16, color: DocxStyles.Steel))));
                foreach (var problem in page.Problems)
                {
                    body.Append(Problem(problem));
                }

                if (page.MoreProblems > 0)
                {
                    body.Append(More(page.MoreProblems));
                }
            }

            body.Append(SectionProperties());
            return body;
        }

        // ---------------------------------------------------------------- the page

        private SectionProperties SectionProperties()
        {
            var (width, height) = ExportPage.SizeMm(theme.Paper);
            var footer = main.AddNewPart<FooterPart>();
            footer.Footer = new Footer(new Paragraph(
                new ParagraphProperties(new ParagraphStyleId { Val = "Footer" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = Width })),
                Text(OnCallText.FooterLeft(Summary, theme), Props(size: 15, color: DocxStyles.Steel)),
                new Run(new TabChar()),
                Text(OnCallText.FooterRight.ToUpperInvariant(), Props(font: _head, size: 15, bold: true, color: DocxStyles.Ink))));
            return new SectionProperties(
                new FooterReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(footer) },
                new PageSize { Width = (uint)Twips(width), Height = (uint)Twips(height) },
                new PageMargin
                {
                    Top = Twips(OnCallPdf.TopMm),
                    Bottom = Twips(OnCallPdf.BottomMm),
                    Left = (uint)Twips(OnCallPdf.SideMm),
                    Right = (uint)Twips(OnCallPdf.SideMm),
                    Header = (uint)Twips(6),
                    Footer = (uint)Twips(6),
                    Gutter = 0U,
                });
        }

        // ---------------------------------------------------------------- the header plate

        private Table Header()
        {
            const int Key = 2320;
            const int Class = 1240;
            var table = NewTable(null, [Key, Width - Key - Class, Class]);
            table.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.Edge, 12);

            var strip = new Paragraph(
                new ParagraphProperties(new Tabs(new TabStop { Val = TabStopValues.Right, Position = Width - 400 }), new SpacingBetweenLines { After = "0" }));
            if (Logo() is { } logo)
            {
                strip.Append(new Run(logo), Text(" "));
            }

            strip.Append(
                Text(theme.OrganizationText.ToUpperInvariant(), Props(font: _head, size: 16, bold: true)),
                new Run(new TabChar()),
                Text(OnCallText.Strip(Summary).ToUpperInvariant(), Props(font: _head, size: 16, color: DocxStyles.Steel)));
            table.Append(new TableRow(Cell(Width, [strip], span: 3, fill: DocxStyles.Panel, margins: (60, 60), bottom: (DocxStyles.Hair, 4))));

            var about = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
            foreach (var (text, strong) in OnCallText.About(Summary))
            {
                about.Append(Text(text, strong ? Props(size: 18, bold: true) : Props(size: 18, color: DocxStyles.Steel)));
            }

            table.Append(new TableRow(
                Cell(Key, [
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "40" }), Text("ON CALL", Props(font: _head, size: 48, bold: true, color: White))),
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(Summary.KindText.ToUpperInvariant(), Props(font: _head, size: 16, bold: true, color: Dim))),
                ], fill: _accent, align: TableVerticalAlignmentValues.Center, margins: (180, 180)),
                Cell(Width - Key - Class, [
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "60", Line = "216", LineRule = LineSpacingRuleValues.Auto }), Text(Summary.Name, Props(font: _head, size: 60, bold: true))),
                    about,
                ], margins: (180, 180)),
                Cell(Class, [
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "60" }, new Justification { Val = JustificationValues.Center }), Text($" {Summary.ClassCode ?? "–"} ", Props(font: _head, size: 48, bold: true, color: White, fill: _accent))),
                    new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Center }), Text("CLASS", Props(font: _head, size: 16, bold: true, color: DocxStyles.Steel))),
                ], align: TableVerticalAlignmentValues.Center, margins: (180, 180), sides: 120)));
            return table;
        }

        /// <summary>The theme's logo in the strip, at most 13 points high and 80 wide.</summary>
        private Drawing? Logo()
        {
            if (theme.SafeLogo is not { } logo || ImageSize.Read(logo.Content, logo.ContentType) is not { } size)
            {
                return null;
            }

            const long EmuPerPoint = 12700;
            var scale = Math.Min(13.0 / size.Height, 80.0 / size.Width);
            var cx = (long)(size.Width * scale * EmuPerPoint);
            var cy = (long)(size.Height * scale * EmuPerPoint);
            var part = main.AddImagePart(logo.ContentType == "image/png" ? ImagePartType.Png : ImagePartType.Jpeg);
            using (var stream = new MemoryStream(logo.Content, writable: false))
            {
                part.FeedData(stream);
            }

            var id = ++_pictures;
            return new Drawing(new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = id, Name = "Logo", Description = string.Empty },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(new A.GraphicData(
                    new PIC.Picture(
                        new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = 0U, Name = "Logo" }, new PIC.NonVisualPictureDrawingProperties()),
                        new PIC.BlipFill(new A.Blip { Embed = main.GetIdOfPart(part) }, new A.Stretch(new A.FillRectangle())),
                        new PIC.ShapeProperties(new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = cx, Cy = cy }), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });
        }

        // ---------------------------------------------------------------- the boxes

        /// <summary>The row of boxes: one cell each, with a gap between, as tall as the tallest.</summary>
        private Table Boxes()
        {
            var boxes = new List<(double Weight, List<OpenXmlElement> Content)>();
            if (Summary.Connect is { } connect)
            {
                var content = new List<OpenXmlElement> { BoxLabel("Connect to"), Para(Text(connect.Host, Props(font: Mono, size: 19, bold: true))), SmallPara(connect.Note) };
                if (Summary.ProductionUrl is { } also)
                {
                    content.Add(BoxLabel("Production URL", before: 120));
                    content.Add(Para(LinkRun(also.Href, also.Text, Props(font: Mono, size: 19, bold: true))));
                }

                boxes.Add((1.4, content));
            }
            else if (Summary.ProductionUrl is { } url)
            {
                boxes.Add((1, [BoxLabel("Production URL"), Para(LinkRun(url.Href, url.Text, Props(font: Mono, size: 19, bold: true)))]));
            }

            if (page.Needs is { } needs)
            {
                var content = new List<OpenXmlElement> { BoxLabel(Summary.NeedsTitle ?? "Systems that need it") };
                foreach (var system in needs)
                {
                    content.Add(Para(
                        Text($" {system.ClassCode ?? "–"} ", Props(font: _head, size: 19, bold: true, color: White, fill: _accent)),
                        Text("  " + system.Name, Props(size: 19, bold: true))));
                    if (system.Via is { } via)
                    {
                        content.Add(SmallPara(via));
                    }
                }

                if (needs.Count == 0)
                {
                    content.Add(SmallPara(Summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet."));
                }

                content.Add(More(page.MoreNeeds));
                boxes.Add((1, content));
            }

            var watch = new List<OpenXmlElement> { BoxLabel(OnCallText.WatchTitle) };
            var today = Summary.Facts.Day;
            foreach (var item in page.Watch)
            {
                var critical = item.IsCritical(today);
                var tag = Props(font: _head, size: 16, bold: true, color: critical ? White : DocxStyles.Ink, fill: critical ? DocxStyles.Red : DocxStyles.Amber);
                watch.Add(Para(
                    Text($" {item.KindText.ToUpperInvariant()}  {item.DaysText(today)} ", tag),
                    Text("  " + item.Name, Props(font: Mono, size: 17))));
                watch.Add(SmallPara(OnCallText.When(item)));
            }

            if (page.Watch.Count == 0)
            {
                var quiet = OnCallText.Quiet(Summary);
                watch.Add(Para(Text(quiet[0], Props(size: 18))));
                watch.AddRange(quiet.Skip(1).Select(SmallPara));
            }

            watch.Add(More(page.MoreWatch));
            boxes.Add((1, watch));

            const int Gap = 240;
            var gaps = (boxes.Count - 1) * Gap;
            var weights = boxes.Sum(b => b.Weight);
            var widths = new List<int>();
            for (var i = 0; i < boxes.Count; i++)
            {
                if (i > 0)
                {
                    widths.Add(Gap);
                }

                widths.Add(i == boxes.Count - 1 ? Width - gaps - widths.Where((_, k) => k % 2 == 0).Sum() : (int)((Width - gaps) * boxes[i].Weight / weights));
            }

            var table = NewTable(null, [.. widths]);
            var row = new TableRow();
            for (var i = 0; i < boxes.Count; i++)
            {
                if (i > 0)
                {
                    row.Append(Cell(Gap, [new Paragraph()]));
                }

                var cell = Cell(widths[i * 2], boxes[i].Content.Where(e => e is not Paragraph { HasChildren: false }), margins: (160, 160), sides: 200);
                cell.TableCellProperties!.TableCellBorders = new TableCellBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong },
                    new LeftBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong },
                    new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong },
                    new RightBorder { Val = BorderValues.Single, Size = 4, Space = 0, Color = DocxStyles.HairStrong });
                row.Append(cell);
            }

            table.Append(row);
            return table;
        }

        private Paragraph BoxLabel(string text, int before = 0) =>
            new(new ParagraphProperties(new SpacingBetweenLines { Before = before.ToString(CultureInfo.InvariantCulture), After = "80" }), Text(text.ToUpperInvariant(), Props(font: _head, size: 17, bold: true)));

        // ---------------------------------------------------------------- who to call

        private Table WhoToCall()
        {
            const int Number = 840;
            const int Tel = 3800;
            var table = NewTable(null, [Number, Width - Number - Tel, Tel]);
            table.GetFirstChild<TableProperties>()!.TableBorders = Borders(DocxStyles.Edge, 12);
            var title = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text("WHO TO CALL", Props(font: _head, size: 18, bold: true)));
            if (Summary.ContactsFrom is { } from)
            {
                title.Append(Text($"  ·  FROM {from.ToUpperInvariant()}", Props(font: _head, size: 18, color: DocxStyles.Steel)));
            }

            table.Append(new TableRow(
                Cell(Width - Tel, [title], span: 2, fill: DocxStyles.Panel, margins: (60, 60), sides: 240, bottom: (DocxStyles.Hair, 4)),
                Cell(Tel, [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Right }), Text("IN THIS ORDER", Props(font: _head, size: 18, color: DocxStyles.Steel)))], fill: DocxStyles.Panel, margins: (60, 60), sides: 240, bottom: (DocxStyles.Hair, 4))));
            for (var i = 0; i < page.Contacts.Count; i++)
            {
                var contact = page.Contacts[i];
                var rule = i < page.Contacts.Count - 1 || page.MoreContacts > 0 ? (DocxStyles.Hair, 4u) : ((string, uint)?)null;
                var role = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
                if (contact.Role is { } text)
                {
                    role.Append(Text(text + " · ", Props(size: 18, color: DocxStyles.Steel)));
                }

                role.Append(Text(contact.IsInternal ? "Internal" : "External", Props(size: 18, color: contact.IsInternal ? DocxStyles.Steel : DocxStyles.Ink)));
                var tel = new List<OpenXmlElement>();
                if (contact.Phone is { } phone)
                {
                    tel.Add(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Right }), Text(phone, Props(font: Mono, size: 25, bold: true))));
                }

                if (contact.Reach is { } reach)
                {
                    tel.Add(new Paragraph(
                        new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Right }),
                        reach is LinkRun link ? LinkRun(link.Href, link.Text, Props(font: Mono, size: 15, color: DocxStyles.Steel)) : Text(ExportValues.PlainText([reach]), Props(font: Mono, size: 15, color: DocxStyles.Steel))));
                }

                table.Append(new TableRow(
                    Cell(Number, [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }, new Justification { Val = JustificationValues.Center }), Text((i + 1).ToString(CultureInfo.InvariantCulture), Props(font: _head, size: 48, bold: true, color: i == 0 ? White : DocxStyles.Ink)))], fill: i == 0 ? _accent : null, align: TableVerticalAlignmentValues.Center, margins: (60, 60), sides: 60, bottom: rule),
                    Cell(Width - Number - Tel, [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(contact.Name, Props(size: 23, bold: true))), role], align: TableVerticalAlignmentValues.Center, margins: (60, 60), sides: 240, bottom: rule),
                    Cell(Tel, tel, align: TableVerticalAlignmentValues.Center, margins: (60, 60), sides: 240, bottom: rule)));
            }

            if (page.Contacts.Count == 0 || page.MoreContacts > 0)
            {
                table.Append(new TableRow(
                    Cell(Number, [new Paragraph()], margins: (60, 60)),
                    Cell(Width - Number, [SmallPara(page.Contacts.Count == 0 ? "No support contacts recorded yet." : OnCallPage.More(page.MoreContacts))], span: 2, margins: (60, 60), sides: 240)));
            }

            return table;
        }

        // ---------------------------------------------------------------- servers and problems

        private Table Servers(TableBlock servers)
        {
            var widths = TableWidths.For(servers, Width / 20.0, theme).Select(w => (int)Math.Round(w * 20)).ToArray();
            var table = NewTable("VitalsTable", widths);
            var header = new TableRow(new TableRowProperties(new TableHeader()));
            for (var c = 0; c < servers.Columns.Count; c++)
            {
                header.Append(Cell(widths[c], [new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(servers.Columns[c].Header.ToUpperInvariant(), Props(font: _head, size: 16, bold: true, color: DocxStyles.Steel)))], margins: (40, 60), sides: 0, bottom: (DocxStyles.Ink, 12)));
            }

            table.Append(header);
            foreach (var row in servers.Rows)
            {
                if (row is ExportGroupRow group)
                {
                    var paragraph = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }), Text(group.Label.ToUpperInvariant(), Props(font: _head, size: 17, bold: true)));
                    if (group.Note is { } note)
                    {
                        paragraph.Append(Text("   " + note, Props(size: 17, color: DocxStyles.Steel)));
                    }

                    table.Append(new TableRow(Cell(widths.Sum(), [paragraph], span: widths.Length, margins: (80, 40), sides: 0)));
                }
                else if (row is ExportDataRow data)
                {
                    var line = new TableRow();
                    for (var c = 0; c < servers.Columns.Count; c++)
                    {
                        line.Append(Cell(widths[c], [Inline(c < data.Cells.Count ? data.Cells[c] : [], 17)], margins: (40, 40), sides: 0));
                    }

                    table.Append(line);
                }
            }

            return table;
        }

        /// <summary>A problem: its KB plate, title and record, then its fix.</summary>
        private Paragraph[] Problem(OnCallProblem problem)
        {
            var digits = problem.Number.StartsWith("KB-", StringComparison.Ordinal) ? problem.Number[3..] : problem.Number;
            var title = new Paragraph(
                new ParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = "100", After = "20" }),
                Text(" KB ", Props(font: _head, size: 14, bold: true, color: White, fill: _accent)),
                Text($" {digits} ", Props(font: Mono, size: 15, bold: true, border: true)),
                Text("   " + problem.Title, Props(size: 19, bold: true)),
                Text($"   {problem.RecordName} · {ExportText.Day(problem.CreatedAt)}", Props(size: 16, color: DocxStyles.Steel)));
            var fix = Inline(problem.Fix, 18);
            fix.ParagraphProperties = new ParagraphProperties(
                new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Size = 4, Space = 4, Color = DocxStyles.Hair }),
                new SpacingBetweenLines { After = "60" },
                new Indentation { Left = "880" });
            fix.InsertAfter(Text("FIX  ", Props(font: _head, size: 16, bold: true, color: DocxStyles.Steel)), fix.ParagraphProperties);
            return [title, fix];
        }

        // ---------------------------------------------------------------- text

        private static Paragraph Para(params OpenXmlElement[] runs) =>
            new([new ParagraphProperties(new SpacingBetweenLines { After = "20" }), .. runs]);

        private static Paragraph SmallPara(string text) =>
            new(new ParagraphProperties(new SpacingBetweenLines { After = "60" }), Text(text, Props(size: 17, color: DocxStyles.Steel)));

        /// <summary>"and 3 more in VITALS", or an empty paragraph (left out of boxes) when nothing was cut.</summary>
        private static Paragraph More(int count) => count > 0 ? SmallPara(OnCallPage.More(count)) : new Paragraph();

        private Paragraph Label(string text) =>
            new(new ParagraphProperties(new KeepNext(), new SpacingBetweenLines { After = "40" }), Text(text.ToUpperInvariant(), Props(font: _head, size: 17, bold: true)));

        private static Paragraph Gap() =>
            new(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = "0", Line = "120", LineRule = LineSpacingRuleValues.Exact }));

        /// <summary>Runs as Word text: code and data in Martian Mono (code shaded), links to checked addresses only.</summary>
        private Paragraph Inline(IReadOnlyList<ExportInline> inlines, int size)
        {
            var paragraph = new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" }));
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case TextRun run:
                        var mono = (run.Style & (TextStyle.Mono | TextStyle.Code)) != 0;
                        var properties = Props(font: mono ? Mono : null, size: mono ? size - 2 : size, bold: (run.Style & TextStyle.Bold) != 0 ? true : null, color: (run.Style & TextStyle.Muted) != 0 ? DocxStyles.Steel : null, fill: (run.Style & TextStyle.Code) != 0 ? DocxStyles.CodeBackground : null);
                        paragraph.Append(Text(run.Text, properties));
                        break;
                    case LinkRun link:
                        paragraph.Append(LinkRun(link.Href, link.Text, Props(font: (link.Style & TextStyle.Mono) != 0 ? Mono : null, size: size)));
                        break;
                    case LineBreak:
                        paragraph.Append(new Run(new Break()));
                        break;
                }
            }

            return paragraph;
        }

        /// <summary>A link (an external relationship) when the address is http, https or mailto; else its text.</summary>
        private OpenXmlElement LinkRun(string href, string text, RunProperties properties)
        {
            if (ExportValues.SafeHref(href) is not { } safe)
            {
                return Text(text, properties);
            }

            var relationship = main.AddHyperlinkRelationship(new Uri(safe, UriKind.Absolute), isExternal: true);
            properties.RunStyle = new RunStyle { Val = "Hyperlink" };
            return new Hyperlink(Text(text, properties)) { Id = relationship.Id, History = true };
        }

        private static TableBorders Borders(string color, uint size) => new(
            new TopBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color },
            new LeftBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color },
            new BottomBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color },
            new RightBorder { Val = BorderValues.Single, Size = size, Space = 0, Color = color });
    }
}
