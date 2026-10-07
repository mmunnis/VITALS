using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Vitals.Core.Export;
using MColor = MigraDoc.DocumentObjectModel.Color;

namespace Vitals.Export.Pdf;

/// <summary>
/// The PDF export (sub-project 3 spec 3b): the export document laid out by MigraDoc in the printed look of the approved
/// sample <c>docs/design-samples/sub-project-3/exported-system.html</c>. Letter or A4 pages with the sample's margins;
/// from page 2 a header with the record and the organization; on every page a footer with the export date, the theme's
/// footer line and "Page x of y", and, when sensitive fields are included, the sensitive notice. The contents list the
/// sections with their pages, and the same sections, components and knowledge entries are the file's bookmarks. The
/// theme's fonts are embedded. Links are http, https or mailto only; images are PNG or JPEG of the record's own, within
/// <see cref="ImageSize"/>'s limits, or "See attachment …".
/// </summary>
public static class PdfRenderer
{
    public const string ContentType = "application/pdf";

    public static RenderedExport Render(ExportDocument document, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(theme);
        PdfFonts.Register();
        return new(ExportFileNames.For(document.Title.Name, document.Facts.Day, "pdf"), ContentType, new Writer(document, theme).Write());
    }

    /// <summary>One export's layout. Sizes are points: the sample's pixels times 0.75.</summary>
    private sealed class Writer
    {
        private static readonly MColor Ink = Hex("#111B27");
        private static readonly MColor Steel = Hex("#5A6675");
        private static readonly MColor Hair = Hex("#C9CFD6");
        private static readonly MColor HairStrong = Hex("#A9B2BC");
        private static readonly MColor Edge = Hex("#3B4756");
        private static readonly MColor Panel = Hex("#F7F8F9");
        private static readonly MColor Amber = Hex("#F2A900");
        private static readonly MColor Red = Hex("#C62D1F");
        private static readonly MColor CodeBackground = Hex("#EEF1F4");
        private static readonly MColor White = Hex("#FFFFFF");
        private static readonly MColor OnAccentDim = Hex("#D0D3D8");

        private const string Mono = ExportFonts.MartianMono;
        private const string MonoMedium = ExportFonts.MartianMono + PdfFonts.SemiBold;

        private const double Line = 0.75;
        private const double Line2 = 1.5;
        private const double SectionGap = 15;
        private const double BlockGap = 12;
        private const double ProseGap = 6;
        private const double NumberBox = 24;
        private const double NumberIndent = 33;

        /// <summary>What the pictures of one export may take together when decoded: three of the largest one may.</summary>
        private const long MaxDecodedBytes = 3 * ImageSize.MaxDecodedBytes;

        private readonly ExportDocument _document;
        private readonly ExportTheme _theme;
        private readonly Document _doc = new();
        private readonly MColor _accent;
        private readonly string _head;
        private readonly string _headSemi;
        private readonly string _body;
        private readonly string _bodySemi;
        private readonly double _width;
        private readonly XGraphics _measure = XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
        private readonly Dictionary<DocumentObject, string> _numbers = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<DocumentObject, (string Title, int Level)> _outlines = new(ReferenceEqualityComparer.Instance);
        private Section _section = null!;
        private long _decoded;

        public Writer(ExportDocument document, ExportTheme theme)
        {
            _document = document;
            _theme = theme;
            _accent = Hex(theme.SafeAccent);
            _head = theme.SafeHeadingFont;
            _headSemi = _head + PdfFonts.SemiBold;
            _body = theme.SafeBodyFont;
            _bodySemi = _body + PdfFonts.SemiBold;
            _width = ExportPage.TextWidthPt(theme.Paper);
        }

        private ExportTitle Title => _document.Title;

        private ExportFacts Facts => _document.Facts;

        public byte[] Write()
        {
            _doc.Info.Title = Printed.Clean(Title.Name);
            _doc.Info.Author = Printed.Clean(Facts.ExportedBy);
            _doc.Info.Subject = Printed.Clean($"{Title.KindText} · {_theme.OrganizationText}");
            var normal = _doc.Styles[StyleNames.Normal]!;
            normal.Font.Name = _body;
            normal.Font.Size = 10.5;
            normal.Font.Color = Ink;
            normal.ParagraphFormat.LineSpacingRule = LineSpacingRule.Multiple;
            normal.ParagraphFormat.LineSpacing = 1.2;
            normal.ParagraphFormat.WidowControl = true;

            _section = _doc.AddSection();
            var (width, height) = ExportPage.SizeMm(_theme.Paper);
            var setup = _section.PageSetup;
            setup.PageFormat = _theme.Paper == PaperSize.A4 ? PageFormat.A4 : PageFormat.Letter;
            setup.PageWidth = Unit.FromMillimeter(width);
            setup.PageHeight = Unit.FromMillimeter(height);
            setup.TopMargin = Unit.FromMillimeter(ExportPage.TopMm);
            setup.BottomMargin = Unit.FromMillimeter(ExportPage.BottomMm);
            setup.LeftMargin = Unit.FromMillimeter(ExportPage.SideMm);
            setup.RightMargin = Unit.FromMillimeter(ExportPage.SideMm);
            setup.HeaderDistance = Unit.FromMillimeter(9);
            setup.FooterDistance = Unit.FromMillimeter(11);
            setup.DifferentFirstPageHeaderFooter = true;
            Headers();

            RunningHead();
            Plate();
            if (Facts.ContainsSensitive)
            {
                Gap(SectionGap);
                Notice();
            }

            Gap(SectionGap);
            Contents();
            var number = 0;
            foreach (var section in _document.Sections)
            {
                Section(section, section.IsLeftOut ? 0 : ++number);
            }

            Gap(SectionGap);
            ExportRecord();

            var renderer = new PdfDocumentRenderer { Document = _doc, Language = "en" };
            renderer.RenderDocument();
            Decorate(renderer);
            var pdf = renderer.PdfDocument;
            pdf.Info.Creator = "VITALS";
            pdf.Info.CreationDate = Facts.ExportedAt;
            pdf.Info.ModificationDate = Facts.ExportedAt;
            using var stream = new MemoryStream();
            pdf.Save(stream, closeStream: false);
            return stream.ToArray();
        }

        // ---------------------------------------------------------------- pages

        /// <summary>From page 2 the record and the organization; on every page the sensitive notice (when it applies) and the footer.</summary>
        private void Headers()
        {
            if (Facts.ContainsSensitive)
            {
                HeaderRow(_section.Headers.FirstPage, first: true);
            }

            HeaderRow(_section.Headers.Primary, first: false);
            Footer(_section.Footers.FirstPage);
            Footer(_section.Footers.Primary);
        }

        private void HeaderRow(HeaderFooter header, bool first)
        {
            var center = Facts.ContainsSensitive ? ExportPage.Points(62) : 0;
            var side = (_width - center) / 2;
            var table = header.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.LeftPadding = table.RightPadding = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.AddColumn(side);
            if (center > 0)
            {
                table.AddColumn(center);
            }

            table.AddColumn(side);
            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Bottom;
            if (!first)
            {
                Run(row.Cells[0].AddParagraph(), Printed.Clip(ExportWording.PageHeader(_document), 70).ToUpperInvariant(), _headSemi, 8, Steel);
                var right = row.Cells[center > 0 ? 2 : 1].AddParagraph();
                right.Format.Alignment = ParagraphAlignment.Right;
                Logo(right, 10);
                Run(right, Printed.Clip(_theme.OrganizationText, 40).ToUpperInvariant(), _headSemi, 8, Ink);
            }

            if (center > 0)
            {
                var notice = row.Cells[1].AddParagraph();
                notice.Format.Alignment = ParagraphAlignment.Center;
                notice.Format.Borders.Bottom.Width = 2.8;
                notice.Format.Borders.Bottom.Color = Amber;
                notice.Format.Borders.DistanceFromBottom = 2;
                Run(notice, ExportWording.SensitiveHeader.ToUpperInvariant(), _head, 7.5, Ink, bold: true);
            }
        }

        private void Footer(HeaderFooter footer)
        {
            var paragraph = footer.AddParagraph();
            paragraph.Format.TabStops.AddTabStop(_width, TabAlignment.Right);
            Run(paragraph, Printed.Clip(ExportWording.PageFooter(_document, _theme), 110), _body, 7.5, Steel);
            paragraph.AddTab();
            var page = paragraph.AddFormattedText();
            page.Font.Name = MonoMedium;
            page.Font.Size = 7.5;
            page.Font.Color = Ink;
            page.AddText("Page ");
            page.AddPageField();
            page.AddText(" of ");
            page.AddNumPagesField();
        }

        /// <summary>
        /// After layout: each section heading gets the sample's number plate (the accent behind white figures) and its rule
        /// across the plate's column, and the sections, components and knowledge entries become the file's bookmarks.
        /// MigraDoc can't shade part of a line, so the plates are drawn on the laid-out pages.
        /// </summary>
        private void Decorate(PdfDocumentRenderer renderer)
        {
            var pdf = renderer.PdfDocument;
            var font = new XFont(MonoMedium, 8.25);
            var accent = XColor.FromArgb((int)_accent.R, (int)_accent.G, (int)_accent.B);
            var ink = XColor.FromArgb((int)Ink.R, (int)Ink.G, (int)Ink.B);
            var parents = new PdfOutline?[4];
            var outlined = new HashSet<DocumentObject>(ReferenceEqualityComparer.Instance);
            var layout = renderer.DocumentRenderer ?? throw new InvalidOperationException("The document was not laid out.");
            for (var n = 1; n <= pdf.PageCount; n++)
            {
                var page = pdf.Pages[n - 1];
                using var graphics = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);
                foreach (var info in layout.GetRenderInfoFromPage(n) ?? [])
                {
                    var area = info.LayoutInfo.ContentArea;
                    if (_numbers.TryGetValue(info.DocumentObject, out var number))
                    {
                        var x = area.X.Point;
                        var y = area.Y.Point;
                        graphics.DrawRectangle(new XSolidBrush(ink), x, y, NumberIndent, 2.25);
                        var top = y + 2.25 + 9 + 2.5;
                        var box = new XRect(x, top, NumberBox, 14);
                        graphics.DrawRectangle(new XSolidBrush(accent), box);
                        graphics.DrawString(number, font, XBrushes.White, box, XStringFormats.Center);
                    }

                    if (_outlines.TryGetValue(info.DocumentObject, out var outline) && outlined.Add(info.DocumentObject))
                    {
                        var level = Math.Clamp(outline.Level, 1, 3);
                        var parent = level == 1 ? null : parents[level - 1] ?? parents[1];
                        var into = parent is null ? pdf.Outlines : parent.Outlines;
                        var added = into.Add(outline.Title, page, level == 1);
                        added.PageDestinationType = PdfPageDestinationType.Xyz;
                        added.Top = area.Y.Point;
                        parents[level] = added;
                        for (var deeper = level + 1; deeper < parents.Length; deeper++)
                        {
                            parents[deeper] = null;
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- the top of the file

        /// <summary>Page 1's running head: the organization (and logo) left, the kind of record and the export date right.</summary>
        private void RunningHead()
        {
            var paragraph = _section.AddParagraph();
            paragraph.Format.TabStops.AddTabStop(_width, TabAlignment.Right);
            paragraph.Format.Borders.Bottom.Width = Line;
            paragraph.Format.Borders.Bottom.Color = Hair;
            paragraph.Format.Borders.DistanceFromBottom = 6;
            Logo(paragraph, 21);

            Run(paragraph, Printed.Clip(_theme.OrganizationText, 60).ToUpperInvariant(), _headSemi, 9, Ink);
            paragraph.AddTab();
            Run(paragraph, ExportWording.RunningHead(_document).ToUpperInvariant(), _headSemi, 8.25, Steel);
        }

        /// <summary>The theme's logo, at most <paramref name="height"/> points high and 120 wide, when PDFsharp opens it.</summary>
        private void Logo(Paragraph paragraph, double height)
        {
            if (_theme.SafeLogo is not { } logo || ImageSize.Read(logo.Content, logo.ContentType) is not { } size || !Opens(logo.Content, size))
            {
                return;
            }

            var scale = Math.Min(height / size.Height, 120.0 / size.Width);
            var image = paragraph.AddImage(Base64(logo.Content));
            image.Width = size.Width * scale;
            image.Height = size.Height * scale;
            image.LockAspectRatio = true;
            paragraph.AddText(" ");
        }

        /// <summary>The title block: the sample's data plate, a table with the class in the accent.</summary>
        private void Plate()
        {
            Gap(SectionGap);
            var cells = new List<(string Label, Action<Cell> Value)>();
            // A pinned value too long for a cell of the plate (which keeps to one page) follows the plate instead.
            var below = Title.Pinned.Where(p => !Printed.FitsInRow(p.Value) || ExportValues.PlainText(p.Value.OfType<ParagraphBlock>().SelectMany(b => b.Inlines)).Length > 300).ToList();
            foreach (var pinned in Title.Pinned.Except(below))
            {
                cells.Add((pinned.Label, cell => CellBlocks(cell, pinned.Value, (_width - 99) / 3 - 30, 10.5, semibold: true)));
            }

            if (Title.TypeLabel is { } type)
            {
                cells.Add(("Type", cell => Fact(cell, type, null)));
            }

            if (Title.OwnerName is { } owner)
            {
                cells.Add(("Owner", cell => Fact(cell, owner, Title.OwnerEmail)));
            }

            cells.Add(("Template", cell => Fact(cell, $"{Title.TemplateName} (v{Title.TemplateVersion})", null)));
            cells.Add(("Last reviewed", cell => Fact(cell, Title.LastReviewedAt is { } at ? ExportText.Day(at) : ExportWording.LastReviewed(Title, Facts.Day), Title.LastReviewedAt is null ? null : ExportWording.LastReviewed(Title, Facts.Day))));
            var note = ExportWording.NextReviewNote(Title);
            cells.Add(("Next review due", cell => Fact(cell, ExportText.Day(Title.NextReviewDue), note.Length > 0 ? note : null)));
            var factRows = (cells.Count + 2) / 3;

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.LeftPadding = table.RightPadding = 0;
            var fact = (_width - 99) / 3;
            table.AddColumn(99);
            table.AddColumn(fact);
            table.AddColumn(fact);
            table.AddColumn(fact);

            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.Cells[0].MergeRight = 3;
            Pad(strip, 3, 3);
            var stripText = strip.Cells[0].AddParagraph();
            stripText.Format.LeftIndent = 12;
            stripText.Format.RightIndent = 12;
            stripText.Format.TabStops.AddTabStop((_width - 24) / 2, TabAlignment.Center);
            stripText.Format.TabStops.AddTabStop(_width - 24, TabAlignment.Right);
            Run(stripText, $"VITALS · {Title.KindText}".ToUpperInvariant(), _headSemi, 7.9, Steel);
            stripText.AddTab();
            Run(stripText, $"{Title.TemplateName} template v{Title.TemplateVersion}".ToUpperInvariant(), _headSemi, 7.9, Steel);
            stripText.AddTab();
            Run(stripText, $"Exported {ExportText.Moment(Facts.ExportedAt)}".ToUpperInvariant(), _headSemi, 7.9, Steel);
            strip.Cells[0].Borders.Bottom.Width = Line;
            strip.Cells[0].Borders.Bottom.Color = Hair;

            var titleRow = table.AddRow();
            var classCell = titleRow.Cells[0];
            classCell.MergeDown = factRows;
            classCell.Shading.Color = _accent;
            classCell.VerticalAlignment = VerticalAlignment.Center;
            classCell.Borders.Right.Width = Line2;
            classCell.Borders.Right.Color = Edge;
            var k = classCell.AddParagraph();
            k.Format.LeftIndent = 9;
            Run(k, "CLASS", _head, 7.9, OnAccentDim, bold: true);
            var letter = classCell.AddParagraph();
            letter.Format.Alignment = ParagraphAlignment.Center;
            letter.Format.LineSpacingRule = LineSpacingRule.Exactly;
            letter.Format.LineSpacing = 64;
            letter.Format.SpaceBefore = 6;
            Run(letter, Title.ClassCode ?? "–", _head, 66, White, bold: true);
            var cycle = classCell.AddParagraph();
            cycle.Format.Alignment = ParagraphAlignment.Center;
            cycle.Format.SpaceBefore = 3;
            Run(cycle, ExportWording.ReviewCycle(Title).ToUpperInvariant(), _head, 7.9, OnAccentDim, bold: true);

            var main = titleRow.Cells[1];
            main.MergeRight = 2;
            Pad(titleRow, 12, 12);
            main.Borders.Bottom.Width = Line;
            main.Borders.Bottom.Color = Hair;
            if (!Title.IsSystem)
            {
                var parent = main.AddParagraph();
                Indent(parent, 15);
                parent.Format.SpaceAfter = 6;
                Run(parent, "COMPONENT OF ", _head, 7.9, _accent, bold: true);
                Run(parent, (Title.ParentName is null ? Title.SystemName ?? string.Empty : $"{Title.ParentName} in {Title.SystemName}").ToUpperInvariant(), _head, 9.75, Ink, bold: true);
            }

            var name = main.AddParagraph();
            Indent(name, 15);
            name.Format.LineSpacingRule = LineSpacingRule.Exactly;
            name.Format.LineSpacing = 34;
            Run(name, Title.Name, _head, 34.5, Ink, bold: true);
            if (Title.IsArchived)
            {
                var archived = main.AddParagraph();
                Indent(archived, 15);
                archived.Format.SpaceBefore = 6;
                Run(archived, "ARCHIVED", _head, 9, Ink, bold: true);
            }

            if (Title.Aliases.Count > 0)
            {
                var aka = main.AddParagraph();
                Indent(aka, 15);
                aka.Format.SpaceBefore = 6;
                Run(aka, "Also known as  ", _body, 9.75, Steel);
                Run(aka, string.Join("  ·  ", Title.Aliases), _body, 9.75, Ink);
            }

            if (!string.IsNullOrWhiteSpace(Title.ShortDescription))
            {
                var description = main.AddParagraph();
                Indent(description, 15);
                description.Format.SpaceBefore = 6;
                Run(description, Printed.Clean(Title.ShortDescription), _body, 11.25, Ink);
            }

            for (var r = 0; r < factRows; r++)
            {
                var row = table.AddRow();
                Pad(row, 9, 9);
                for (var c = 0; c < 3; c++)
                {
                    var cell = row.Cells[c + 1];
                    if (c < 2)
                    {
                        cell.Borders.Right.Width = Line;
                        cell.Borders.Right.Color = Hair;
                    }

                    if (r < factRows - 1)
                    {
                        cell.Borders.Bottom.Width = Line;
                        cell.Borders.Bottom.Color = Hair;
                    }

                    if ((r * 3) + c < cells.Count)
                    {
                        var (label, value) = cells[(r * 3) + c];
                        var labelText = Label(cell.AddParagraph(), label);
                        Indent(labelText, 15);
                        labelText.Format.SpaceAfter = 3;
                        value(cell);
                        foreach (var paragraph in cell.Elements.OfType<Paragraph>())
                        {
                            Indent(paragraph, 15);
                        }
                    }
                }
            }

            var foot = table.AddRow();
            foot.Shading.Color = Panel;
            foot.Cells[0].MergeRight = 3;
            foot.Cells[0].Borders.Top.Width = Line2;
            foot.Cells[0].Borders.Top.Color = Edge;
            Pad(foot, 6, 6);
            var included = foot.Cells[0].AddParagraph();
            Indent(included, 12);
            Run(included, "IN THIS FILE", _headSemi, 9, Steel);
            foreach (var (text, on) in ExportWording.InThisFile(_document))
            {
                Run(included, "     ", _body, 9.75, Steel);
                Run(included, text, _body, 9.75, on ? Ink : Steel);
            }

            Outline(table, Edge, Line2);
            Together(table);
            if (below.Count > 0)
            {
                Gap(SectionGap);
                KeyValues(below, 2);
            }
        }

        /// <summary>A fact in the plate: its value in the body font's semibold, and small print under it.</summary>
        private void Fact(Cell cell, string value, string? small)
        {
            Run(cell.AddParagraph(), Printed.Breakable(Printed.Clean(value)), _bodySemi, 10.5, Ink);
            if (small is not null)
            {
                Run(cell.AddParagraph(), Printed.Breakable(Printed.Clean(small)), _body, 9.75, Steel);
            }
        }

        /// <summary>The sensitive notice at the top: the sample's amber key beside its text.</summary>
        private void Notice()
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 9;
            table.LeftPadding = table.RightPadding = 12;
            table.AddColumn(72);
            table.AddColumn(_width - 72);
            var row = table.AddRow();
            row.Cells[0].Shading.Color = Amber;
            row.Cells[0].VerticalAlignment = VerticalAlignment.Center;
            row.Cells[0].Borders.Right.Width = Line2;
            row.Cells[0].Borders.Right.Color = Edge;
            var key = row.Cells[0].AddParagraph();
            key.Format.Alignment = ParagraphAlignment.Center;
            Run(key, "SENSITIVE", _head, 7.9, Ink, bold: true);
            Run(row.Cells[1].AddParagraph(), ExportWording.SensitiveTitle, _body, 11.25, Ink, bold: true);
            var text = row.Cells[1].AddParagraph();
            text.Format.SpaceBefore = 3;
            Run(text, ExportWording.SensitiveText(_theme), _body, 9.75, Steel);
            Outline(table, Edge, Line2);
            Together(table);
        }

        /// <summary>The contents: the numbered sections in three columns, each with its page, and what was left out.</summary>
        private void Contents()
        {
            var entries = new List<Action<Paragraph>>();
            var number = 0;
            foreach (var section in _document.Numbered)
            {
                var n = ++number;
                entries.Add(paragraph =>
                {
                    Run(paragraph, n.ToString("00", CultureInfo.InvariantCulture), MonoMedium, 8.25, Steel);
                    paragraph.AddTab();
                    var link = paragraph.AddHyperlink(Bookmark(n)).AddFormattedText();
                    link.Font.Size = 9.75;
                    link.Font.Color = Ink;
                    Fill(link, Printed.Clean(section.Title));
                    paragraph.AddTab();
                    var page = paragraph.AddFormattedText();
                    page.Font.Name = Mono;
                    page.Font.Size = 8.25;
                    page.Font.Color = Steel;
                    page.AddPageRefField(Bookmark(n));
                });
            }

            if (_document.SensitiveLeftOut)
            {
                entries.Add(paragraph =>
                {
                    Run(paragraph, "—", _body, 8.25, Steel);
                    paragraph.AddTab();
                    Run(paragraph, "Certificates and secrets ", _body, 9.75, Steel);
                    Run(paragraph, "left out", _body, 9, Steel);
                });
            }

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 9;
            table.LeftPadding = 0;
            table.RightPadding = 12;
            const double labelWidth = 66;
            var column = (_width - labelWidth) / 3;
            table.AddColumn(labelWidth);
            table.AddColumn(column);
            table.AddColumn(column);
            table.AddColumn(column);
            var row = table.AddRow();
            Label(row.Cells[0].AddParagraph(), "Contents");
            var perColumn = Math.Max(1, (entries.Count + 2) / 3);
            for (var i = 0; i < entries.Count; i++)
            {
                var paragraph = row.Cells[1 + (i / perColumn)].AddParagraph();
                paragraph.Format.LeftIndent = 18;
                paragraph.Format.FirstLineIndent = -18;
                paragraph.Format.SpaceAfter = 2;
                paragraph.Format.TabStops.AddTabStop(18);
                paragraph.Format.TabStops.AddTabStop(column - 12, TabAlignment.Right);
                entries[i](paragraph);
            }

            foreach (var cell in row.Cells.Cast<Cell>())
            {
                cell.Borders.Top.Width = Line;
                cell.Borders.Top.Color = Hair;
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }
        }

        // ---------------------------------------------------------------- sections

        private void Section(ExportSection section, int number)
        {
            if (section.IsLeftOut)
            {
                Gap(SectionGap);
                var plate = _section.AddTable();
                plate.Borders.Visible = false;
                plate.Rows.LeftIndent = 0;
                plate.TopPadding = plate.BottomPadding = 9;
                plate.LeftPadding = plate.RightPadding = 12;
                plate.AddColumn(_width);
                var text = plate.AddRow().Cells[0].AddParagraph();
                Run(text, ExportWording.LeftOutTitle, _body, 9.75, Steel, bold: true);
                Run(text, " " + ExportWording.LeftOutText(_document), _body, 9.75, Steel);
                Outline(plate, HairStrong, Line, BorderStyle.DashLargeGap);
                Together(plate);
                return;
            }

            var heading = _section.AddParagraph();
            heading.Format.SpaceBefore = SectionGap + 3;
            heading.Format.SpaceAfter = BlockGap;
            heading.Format.KeepWithNext = true;
            heading.Format.KeepTogether = true;
            heading.Format.Borders.Top.Width = 2.25;
            heading.Format.Borders.Top.Color = Ink;
            heading.Format.Borders.DistanceFromTop = 9;
            heading.Format.LeftIndent = NumberIndent;
            heading.Format.TabStops.AddTabStop(_width - NumberIndent, TabAlignment.Right);
            heading.AddBookmark(Bookmark(number));
            Run(heading, Printed.Clean(section.Title).ToUpperInvariant(), _head, 16.5, Ink, bold: true);
            if (section.RecordOnly)
            {
                heading.AddTab();
                Run(heading, "ADDED TO THIS RECORD", _headSemi, 8.25, Steel);
            }
            else if (section.EndNote is { Length: > 0 } note)
            {
                heading.AddTab();
                Run(heading, note, _body, 9.75, Steel);
            }

            _numbers[heading] = number.ToString("00", CultureInfo.InvariantCulture);
            _outlines[heading] = ($"{number:00} {section.Title}", 1);
            Blocks(section.Blocks, 2, first: true);
        }

        /// <summary>
        /// Blocks in order, the sample's spacing between them: prose that follows prose is closer. Anything with a heading
        /// of its own is a bookmark at <paramref name="level"/>.
        /// </summary>
        private void Blocks(IReadOnlyList<ExportBlock> blocks, int level, bool first)
        {
            ExportBlock? previous = null;
            foreach (var block in blocks)
            {
                if (!first || previous is not null)
                {
                    Gap(previous is not null && IsProse(previous) && IsProse(block) ? ProseGap : block is ComponentBlock ? 0 : BlockGap);
                }

                switch (block)
                {
                    case KeyValueBlock kv:
                        KeyValues(kv.Rows, level);
                        break;
                    case TableBlock table:
                        DataTable(table);
                        break;
                    case CardBlock card:
                        Card(card, level);
                        break;
                    case ImageBlock image:
                        Figure(image);
                        break;
                    case FileListBlock files:
                        Files(files);
                        break;
                    case ComponentBlock component:
                        Component(component, level, previous is ComponentBlock);
                        break;
                    case KnowledgeEntryBlock entry:
                        Entry(entry, level);
                        break;
                    default:
                        Prose(_section.Elements, block, _width, 10.5, 0);
                        break;
                }

                previous = block;
            }
        }

        private static bool IsProse(ExportBlock block) => block is ParagraphBlock or HeadingBlock or ListBlock or CodeBlock or QuoteBlock or ValueSlotBlock;

        /// <summary>A block that reads as text in a column: paragraphs, rich-text headings, lists, code, quotes and value slots.</summary>
        private void Prose(DocumentElements target, ExportBlock block, double width, double size, int depth)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    Inlines(Indented(target.AddParagraph(), depth), paragraph.Inlines, size);
                    break;
                case HeadingBlock heading:
                    var h = Indented(target.AddParagraph(), depth);
                    h.Format.KeepWithNext = true;
                    h.Format.SpaceBefore = 3;
                    Run(h, Printed.Clean(heading.Text), heading.Level == 1 ? _body : _bodySemi, heading.Level == 1 ? size + 0.75 : size, heading.Level == 1 ? Ink : Steel, bold: heading.Level == 1);
                    break;
                case ListBlock list:
                    List(target, list, width, size, depth);
                    break;
                case CodeBlock code:
                    var pre = Indented(target.AddParagraph(), depth);
                    pre.Format.Shading.Color = CodeBackground;
                    pre.Format.Borders.Width = Line;
                    pre.Format.Borders.Color = Hair;
                    pre.Format.Borders.Distance = 6;
                    pre.Format.LeftIndent = (depth * 15) + 6;
                    pre.Format.RightIndent = 6;
                    pre.Format.SpaceBefore = 3;
                    pre.Format.SpaceAfter = 3;
                    var lines = code.Text.ReplaceLineEndings("\n").Split('\n');
                    for (var i = 0; i < lines.Length; i++)
                    {
                        if (i > 0)
                        {
                            pre.AddLineBreak();
                        }

                        var line = Printed.Clean(lines[i]);
                        var indent = line.Length - line.TrimStart(' ').Length;
                        Run(pre, new string('\u00A0', indent) + line.TrimStart(' '), Mono, size - 1.5, Ink);
                    }

                    break;
                case QuoteBlock quote:
                    foreach (var inner in quote.Blocks)
                    {
                        var before = target.Count;
                        Prose(target, inner, width, size, depth);
                        for (var i = before; i < target.Count; i++)
                        {
                            if (target[i] is Paragraph p)
                            {
                                p.Format.Borders.Left.Width = 2.25;
                                p.Format.Borders.Left.Color = HairStrong;
                                p.Format.Borders.DistanceFromLeft = 9;
                                p.Format.LeftIndent = (depth * 15) + 11.25;
                                p.Format.Font.Color = Steel;
                            }
                        }
                    }

                    break;
                case ValueSlotBlock slot:
                    Slot(target, slot, width, depth);
                    break;
                case ImageBlock image:
                    InlineImage(target, image, width - (depth * 15));
                    break;
                default:
                    foreach (var line in Flat(block))
                    {
                        Inlines(Indented(target.AddParagraph(), depth), line, size);
                    }

                    break;
            }
        }

        private static Paragraph Indented(Paragraph paragraph, int depth)
        {
            paragraph.Format.LeftIndent = depth * 15;
            return paragraph;
        }

        /// <summary>A list as the sample's: bullets or numbers hanging in the margin, a list in an item one step in.</summary>
        private void List(DocumentElements target, ListBlock list, double width, double size, int depth)
        {
            var n = 0;
            foreach (var item in list.Items)
            {
                n++;
                var marker = list.Ordered ? $"{n.ToString(CultureInfo.InvariantCulture)}." : "•";
                var first = true;
                foreach (var block in item)
                {
                    if (first && block is ParagraphBlock paragraph)
                    {
                        var p = target.AddParagraph();
                        p.Format.LeftIndent = (depth + 1) * 15;
                        p.Format.FirstLineIndent = -15;
                        p.Format.TabStops.AddTabStop((depth + 1) * 15);
                        p.Format.SpaceAfter = 3;
                        Run(p, marker, _body, size, Ink);
                        p.AddTab();
                        Inlines(p, paragraph.Inlines, size);
                    }
                    else if (block is ListBlock inner)
                    {
                        List(target, inner, width, size, depth + 1);
                    }
                    else
                    {
                        if (first)
                        {
                            var p = target.AddParagraph();
                            p.Format.LeftIndent = (depth + 1) * 15;
                            p.Format.FirstLineIndent = -15;
                            Run(p, marker, _body, size, Ink);
                        }

                        Prose(target, block, width, size, depth + 1);
                    }

                    first = false;
                }
            }
        }

        /// <summary>A secret's value slot: the sample's dashed box around "Value stored in VITALS", never the value.</summary>
        private void Slot(DocumentElements target, ValueSlotBlock slot, double width, int depth)
        {
            var paragraph = target.AddParagraph();
            var font = slot.Stored ? _bodySemi : _body;
            var text = _measure.MeasureString(slot.Text, new XFont(font, 9.75)).Width;
            paragraph.Format.LeftIndent = (depth * 15) + 6;
            paragraph.Format.RightIndent = Math.Max(0, width - (depth * 15) - text - 12);
            paragraph.Format.Borders.Width = Line;
            paragraph.Format.Borders.Color = Steel;
            paragraph.Format.Borders.Style = BorderStyle.DashSmallGap;
            paragraph.Format.Borders.Distance = 3;
            paragraph.Format.SpaceBefore = 3;
            paragraph.Format.SpaceAfter = 3;
            Run(paragraph, slot.Text, font, 9.75, slot.Stored ? Ink : Steel);
        }

        /// <summary>
        /// Fields as label and value: the sample's two-column table, label 30 %. A row never splits across pages and
        /// MigraDoc can't put a table in a table, so a field whose value is long, holds a picture, or holds rows of its own
        /// (<see cref="Printed.FitsInRow"/>) ends the table: its label, then its blocks, flowing over pages.
        /// </summary>
        private void KeyValues(IReadOnlyList<KeyValueRow> rows, int level)
        {
            Table? table = null;
            var first = true;
            foreach (var row in rows)
            {
                if (Printed.FitsInRow(row.Value))
                {
                    if (table is null)
                    {
                        if (!first)
                        {
                            Gap(BlockGap);
                        }

                        table = KeyValueTable(_section.Elements, _width);
                    }

                    KeyValueRow(table, row, _width);
                }
                else
                {
                    if (!first)
                    {
                        Gap(BlockGap);
                    }

                    table = null;
                    Flowing(row, level);
                }

                first = false;
            }
        }

        /// <summary>A field too long for a row: its label, kept with its blocks, which flow over pages, then its note.</summary>
        private void Flowing(KeyValueRow row, int level)
        {
            var label = Label(_section.AddParagraph(), row.Label);
            label.Format.KeepWithNext = true;
            label.Format.SpaceAfter = 6;
            Blocks(row.Value, level, first: true);
            if (row.Note is { Length: > 0 } note)
            {
                Run(_section.AddParagraph(), note, _body, 9.75, Steel);
            }
        }

        private Table KeyValueTable(DocumentElements target, double width)
        {
            var table = target.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 0;
            table.AddColumn(width * 0.3).RightPadding = 12;
            table.AddColumn(width * 0.7);
            return table;
        }

        private void KeyValueRow(Table table, KeyValueRow row, double width)
        {
            var line = table.AddRow();
            if (table.Rows.Count == 1)
            {
                foreach (var cell in line.Cells.Cast<Cell>())
                {
                    cell.Borders.Top.Width = Line;
                    cell.Borders.Top.Color = Hair;
                }
            }

            foreach (var cell in line.Cells.Cast<Cell>())
            {
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }

            Label(line.Cells[0].AddParagraph(), row.Label);
            CellBlocks(line.Cells[1], row.Value, (width * 0.7) - table.Columns[1].LeftPadding.Point, 10.5);
            Note(line.Cells[1], row.Note);
        }

        private void Note(Cell cell, string? note)
        {
            if (note is { Length: > 0 } && cell.Elements.Count > 0 && cell.Elements[^1] is Paragraph last)
            {
                Run(last, $" · {note}", _body, 9.75, Steel);
            }
        }

        /// <summary>A cell's blocks: prose as it is, anything with rows of its own as lines of text (a cell holds no table).</summary>
        private void CellBlocks(Cell cell, IReadOnlyList<ExportBlock> blocks, double width, double size, bool semibold = false)
        {
            var first = true;
            foreach (var block in blocks)
            {
                var before = cell.Elements.Count;
                if (IsProse(block) || block is ImageBlock)
                {
                    Prose(cell.Elements, block, width, size, 0);
                }
                else
                {
                    foreach (var line in Flat(block))
                    {
                        Inlines(cell.AddParagraph(), line, size);
                    }
                }

                if (!first && before < cell.Elements.Count && cell.Elements[before] is Paragraph spaced)
                {
                    spaced.Format.SpaceBefore = Math.Max(spaced.Format.SpaceBefore.Point, ProseGap);
                }

                first = false;
            }

            if (semibold)
            {
                foreach (var paragraph in cell.Elements.OfType<Paragraph>())
                {
                    paragraph.Format.Font.Name = _bodySemi;
                }
            }
        }

        /// <summary>Blocks that hold rows, as lines of text: "Label: value", a table's cells joined with " · ".</summary>
        private static IEnumerable<IReadOnlyList<ExportInline>> Flat(ExportBlock block)
        {
            switch (block)
            {
                case KeyValueBlock kv:
                    foreach (var row in kv.Rows)
                    {
                        var lines = row.Value.SelectMany(Flat).ToList();
                        yield return [new TextRun($"{row.Label}: ", TextStyle.Bold), .. lines.FirstOrDefault() ?? []];
                        foreach (var line in lines.Skip(1))
                        {
                            yield return line;
                        }
                    }

                    break;
                case TableBlock table:
                    foreach (var row in table.Rows)
                    {
                        if (row is ExportGroupRow group)
                        {
                            yield return [new TextRun(group.Label + (group.Note is null ? string.Empty : $" · {group.Note}"), TextStyle.Bold)];
                        }
                        else if (row is ExportDataRow data)
                        {
                            var joined = new List<ExportInline>();
                            for (var i = 0; i < data.Cells.Count; i++)
                            {
                                if (data.Cells[i].Count == 0)
                                {
                                    continue;
                                }

                                if (joined.Count > 0)
                                {
                                    joined.Add(new TextRun(" · ", TextStyle.Muted));
                                }

                                joined.AddRange(data.Cells[i].Select(inline => inline is LineBreak ? new TextRun(", ") : inline));
                            }

                            yield return joined;
                        }
                    }

                    break;
                case ParagraphBlock paragraph:
                    yield return paragraph.Inlines;
                    break;
                case HeadingBlock heading:
                    yield return [new TextRun(heading.Text, TextStyle.Bold)];
                    break;
                case ListBlock list:
                    foreach (var line in list.Items.SelectMany(item => item.SelectMany(Flat)))
                    {
                        yield return [new TextRun("• "), .. line];
                    }

                    break;
                case CodeBlock code:
                    foreach (var line in code.Text.ReplaceLineEndings("\n").Split('\n'))
                    {
                        yield return [new TextRun(line, TextStyle.Code)];
                    }

                    break;
                case QuoteBlock quote:
                    foreach (var line in quote.Blocks.SelectMany(Flat))
                    {
                        yield return line;
                    }

                    break;
                case ValueSlotBlock slot:
                    yield return [new TextRun(slot.Text, TextStyle.Bold)];
                    break;
                case CardBlock card:
                    yield return [new TextRun($"{(card.Kind == CardKind.Certificate ? "Certificate" : "Secret")}: {card.Title}", TextStyle.Bold)];
                    foreach (var line in Flat(new KeyValueBlock(card.Rows)))
                    {
                        yield return line;
                    }

                    break;
                case ImageBlock image:
                    yield return [new TextRun($"See attachment {image.Attachment.FileName}", TextStyle.Muted)];
                    break;
                case FileListBlock files:
                    foreach (var file in files.Files)
                    {
                        yield return [new TextRun(file.FileName, TextStyle.Mono), new TextRun($" · {ExportWording.FileFacts(file)}", TextStyle.Muted)];
                    }

                    break;
            }
        }

        /// <summary>
        /// A data table: header row repeated on each page, group rows across every column, a row never split. Columns are
        /// sized as a browser would: each wants its longest line, and when they don't fit, the room is shared out above
        /// each column's longest word.
        /// </summary>
        private void DataTable(TableBlock block)
        {
            if (!Printed.CellsFit(block))
            {
                // A row never splits, and a cell longer than a page would be cut off: the table is written as lines.
                foreach (var line in Flat(block))
                {
                    Inlines(_section.AddParagraph(), line, 9.75);
                }

                return;
            }

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 6;
            var widths = TableWidths.For(block, _width, _theme);
            for (var i = 0; i < block.Columns.Count; i++)
            {
                var column = table.AddColumn(widths[i]);
                if (i == block.Columns.Count - 1)
                {
                    column.RightPadding = 0;
                }
            }

            if (block.Columns.Any(c => c.Header.Length > 0))
            {
                var header = table.AddRow();
                header.HeadingFormat = true;
                header.TopPadding = header.BottomPadding = 3;
                for (var i = 0; i < block.Columns.Count; i++)
                {
                    Label(header.Cells[i].AddParagraph(), block.Columns[i].Header);
                    header.Cells[i].Borders.Bottom.Width = Line2;
                    header.Cells[i].Borders.Bottom.Color = Ink;
                }
            }

            foreach (var row in block.Rows)
            {
                var line = table.AddRow();
                if (row is ExportGroupRow group)
                {
                    line.Cells[0].MergeRight = block.Columns.Count - 1;
                    line.TopPadding = 9;
                    line.BottomPadding = 3;
                    line.KeepWith = 1;
                    var text = line.Cells[0].AddParagraph();
                    Run(text, group.Label.ToUpperInvariant(), _head, 9.75, Ink, bold: true);
                    if (group.Note is { } note)
                    {
                        Run(text, "  " + note, _body, 9, Steel);
                    }

                    line.Cells[0].Borders.Bottom.Width = Line;
                    line.Cells[0].Borders.Bottom.Color = HairStrong;
                }
                else if (row is ExportDataRow data)
                {
                    for (var i = 0; i < block.Columns.Count; i++)
                    {
                        line.Cells[i].Borders.Bottom.Width = Line;
                        line.Cells[i].Borders.Bottom.Color = Hair;
                        if (i < data.Cells.Count && data.Cells[i].Count > 0)
                        {
                            Inlines(line.Cells[i].AddParagraph(), data.Cells[i], 9.75, inTable: true);
                        }
                    }
                }
            }

            if (table.Rows.Count > 0 && table.Rows[^1] is { } last && block.Rows.Count > 0 && block.Rows[^1] is ExportGroupRow)
            {
                last.KeepWith = 0;
            }
        }

        private double Measure(string text, string font, double size) =>
            text.Length == 0 ? 0 : _measure.MeasureString(text, new XFont(font, size)).Width;

        /// <summary>A certificate or secret: a card with its kind, its name, its expiry tag and its rows, kept on one page.</summary>
        private void Card(CardBlock card, int level)
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 9;
            table.RightPadding = 9;
            var tag = card.Tag is null ? 0 : 84;
            var label = _width * 0.3;
            table.AddColumn(label);
            table.AddColumn(_width - label - tag);
            if (tag > 0)
            {
                table.AddColumn(tag);
            }

            var columns = table.Columns.Count;
            var head = table.AddRow();
            head.Shading.Color = Panel;
            head.VerticalAlignment = VerticalAlignment.Center;
            var kind = head.Cells[0].AddParagraph();
            Run(kind, card.Kind == CardKind.Certificate ? "CERTIFICATE" : "SECRET", _headSemi, 9, Steel);
            Run(head.Cells[1].AddParagraph(), Printed.Clean(card.Title), MonoMedium, 9, Ink);
            if (card.Tag is { } expiry)
            {
                var cell = head.Cells[2];
                cell.Shading.Color = expiry.Severity == ExpirySeverity.Warning ? Amber : Red;
                var text = cell.AddParagraph();
                text.Format.Alignment = ParagraphAlignment.Center;
                var color = expiry.Severity == ExpirySeverity.Warning ? Ink : White;
                Run(text, expiry.Label.ToUpperInvariant() + "  ", _head, 8.25, color, bold: true);
                Run(text, expiry.DaysText, MonoMedium, 8.25, color);
            }

            foreach (var c in head.Cells.Cast<Cell>())
            {
                c.Borders.Bottom.Width = Line;
                c.Borders.Bottom.Color = Hair;
            }

            // The rows up to the first too long for a row; that one and the rest follow the card, in order.
            var rows = card.Rows.TakeWhile(r => Printed.FitsInRow(r.Value)).ToList();
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var line = table.AddRow();
                line.Cells[1].MergeRight = columns - 2;
                if (i < rows.Count - 1)
                {
                    line.Cells[0].Borders.Bottom.Width = Line;
                    line.Cells[0].Borders.Bottom.Color = Hair;
                    line.Cells[1].Borders.Bottom.Width = Line;
                    line.Cells[1].Borders.Bottom.Color = Hair;
                }

                Label(line.Cells[0].AddParagraph(), row.Label);
                CellBlocks(line.Cells[1], row.Value, _width - label - 18, 10.5);
                Note(line.Cells[1], row.Note);
            }

            Outline(table, HairStrong, Line);
            Together(table);
            _outlines[table] = ($"{(card.Kind == CardKind.Certificate ? "Certificate" : "Secret")}: {card.Title}", level);
            if (rows.Count < card.Rows.Count)
            {
                Gap(BlockGap);
                KeyValues(card.Rows.Skip(rows.Count).ToList(), level + 1);
            }
        }

        /// <summary>An image in place: scaled to the width (and to fit a page), with its caption in the Attachments section.</summary>
        private void Figure(ImageBlock image)
        {
            if (Picture(image) is not { } picture)
            {
                SeeAttachment(_section.Elements, image);
                return;
            }

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.LeftPadding = table.RightPadding = 0;
            table.AddColumn(_width);
            var row = table.AddRow();
            row.Shading.Color = Panel;
            var holder = row.Cells[0].AddParagraph();
            holder.Format.Alignment = ParagraphAlignment.Center;
            Place(holder, picture, _width - 2);
            if (image.Captioned)
            {
                var caption = table.AddRow();
                caption.Shading.Color = White;
                caption.TopPadding = caption.BottomPadding = 6;
                caption.Cells[0].Borders.Top.Width = Line;
                caption.Cells[0].Borders.Top.Color = Hair;
                var text = caption.Cells[0].AddParagraph();
                Indent(text, 9);
                var file = image.Attachment;
                Run(text, ExportImages.Extension(file.FileName).ToUpperInvariant(), _head, 7.9, _accent, bold: true);
                Run(text, "   ", _body, 9.75, Steel);
                Run(text, Printed.Clean(file.FileName), Mono, 9, Ink);
                Run(text, "   " + ExportWording.FileFacts(file), _body, 9.75, Steel);
            }

            Outline(table, Hair, Line);
            Together(table);
        }

        /// <summary>An image inside text or a cell: scaled to the column, never captioned.</summary>
        private void InlineImage(DocumentElements target, ImageBlock image, double width)
        {
            if (Picture(image) is not { } picture)
            {
                SeeAttachment(target, image);
                return;
            }

            Place(target.AddParagraph(), picture, width);
        }

        private void Place(Paragraph paragraph, (byte[] Content, ImageSize Size) picture, double width)
        {
            var natural = picture.Size.Width * 0.75;
            var scale = width / natural;
            var maxHeight = ExportPage.TextHeightPt(_theme.Paper) * 0.8;
            if (picture.Size.Height * 0.75 * scale > maxHeight)
            {
                scale = maxHeight / (picture.Size.Height * 0.75);
            }

            var placed = paragraph.AddImage(Base64(picture.Content));
            placed.Width = natural * scale;
            placed.Height = picture.Size.Height * 0.75 * scale;
            placed.LockAspectRatio = true;
        }

        /// <summary>
        /// The picture when PDF can show it: a PNG or JPEG within <see cref="ImageSize"/>'s limits that PDFsharp opens,
        /// while the export's pictures stay within <see cref="MaxDecodedBytes"/> together (each is decoded when the page
        /// is drawn). Anything else (no content, GIF, WebP, too large, damaged, past the budget) is "See attachment …".
        /// </summary>
        private (byte[] Content, ImageSize Size)? Picture(ImageBlock image)
        {
            var file = image.Attachment;
            if (file.Content is not { } content || !ExportImages.ShowsInPlace(ExportFormat.Pdf, file.ContentType) || ImageSize.Read(content, file.ContentType) is not { } size
                || _decoded + size.DecodedBytes > MaxDecodedBytes || !Opens(content, size))
            {
                return null;
            }

            _decoded += size.DecodedBytes;
            return (content, size);
        }

        /// <summary>Whether PDFsharp opens the picture as the size its header says (a damaged file is never placed).</summary>
        private static bool Opens(byte[] content, ImageSize size)
        {
            try
            {
                using var stream = new MemoryStream(content, writable: false);
                using var image = XImage.FromStream(stream);
                return image.PixelWidth == size.Width && image.PixelHeight == size.Height;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return false;
            }
        }

        private void SeeAttachment(DocumentElements target, ImageBlock image)
        {
            var paragraph = target.AddParagraph();
            Run(paragraph, "See attachment ", _body, 9.75, Steel);
            Run(paragraph, Printed.Clean(image.Attachment.FileName), Mono, 9, Steel);
        }

        /// <summary>Attachments listed by name: a type plate, the name and its facts, and where the file is.</summary>
        private void Files(FileListBlock list)
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 9;
            table.AddColumn(33);
            table.AddColumn(_width - 33 - 120);
            table.AddColumn(120).RightPadding = 0;
            foreach (var file in list.Files)
            {
                var row = table.AddRow();
                row.VerticalAlignment = VerticalAlignment.Center;
                foreach (var cell in row.Cells.Cast<Cell>())
                {
                    cell.Borders.Bottom.Width = Line;
                    cell.Borders.Bottom.Color = Hair;
                    if (table.Rows.Count == 1)
                    {
                        cell.Borders.Top.Width = Line;
                        cell.Borders.Top.Color = Hair;
                    }
                }

                var type = row.Cells[0].AddParagraph();
                type.Format.Alignment = ParagraphAlignment.Center;
                type.Format.Borders.Width = Line;
                type.Format.Borders.Color = Edge;
                type.Format.Borders.Distance = 3;
                type.Format.LeftIndent = 2;
                type.Format.RightIndent = 2;
                Run(type, ExportImages.Extension(file.FileName).ToUpperInvariant(), _head, 7.9, Ink, bold: true);
                Run(row.Cells[1].AddParagraph(), Printed.Clean(file.FileName), Mono, 9, Ink);
                Run(row.Cells[1].AddParagraph(), ExportWording.FileFacts(file), _body, 9, Steel);
                var where = row.Cells[2].AddParagraph();
                where.Format.Alignment = ParagraphAlignment.Right;
                Run(where, ExportWording.NotCarried(file), _body, 9, Steel);
            }
        }

        /// <summary>A component: its kicker, its name with its kinds, its description, then its own parts.</summary>
        private void Component(ComponentBlock component, int level, bool afterAnother)
        {
            var kicker = _section.AddParagraph();
            kicker.Format.KeepWithNext = true;
            if (afterAnother)
            {
                kicker.Format.SpaceBefore = 15;
                kicker.Format.Borders.Top.Width = Line;
                kicker.Format.Borders.Top.Color = HairStrong;
                kicker.Format.Borders.Top.Style = BorderStyle.DashLargeGap;
                kicker.Format.Borders.DistanceFromTop = 15;
            }
            else
            {
                kicker.Format.SpaceBefore = 6;
            }

            Run(kicker, component.Kicker.ToUpperInvariant(), _headSemi, 7.9, Steel);
            var name = _section.AddParagraph();
            name.Format.KeepWithNext = true;
            name.Format.SpaceBefore = 3;
            Run(name, Printed.Clean(component.Name), _head, 24, Ink, bold: true);
            if (component.Kinds.Count > 0)
            {
                Run(name, "   " + string.Join("  ·  ", component.Kinds).ToUpperInvariant(), _headSemi, 9, Steel);
            }

            if (component.IsArchived)
            {
                Run(name, "   ARCHIVED", _head, 9, Ink, bold: true);
            }

            _outlines[name] = (component.Name, level);
            if (!string.IsNullOrWhiteSpace(component.ShortDescription))
            {
                var description = _section.AddParagraph();
                description.Format.KeepWithNext = true;
                description.Format.SpaceBefore = 3;
                Run(description, Printed.Clean(component.ShortDescription), _body, 10.5, Steel);
            }

            foreach (var part in component.Parts)
            {
                var heading = _section.AddParagraph();
                heading.Format.KeepWithNext = true;
                heading.Format.KeepTogether = true;
                heading.Format.SpaceBefore = BlockGap;
                heading.Format.SpaceAfter = ProseGap;
                heading.Format.Borders.Bottom.Width = Line;
                heading.Format.Borders.Bottom.Color = Hair;
                heading.Format.Borders.DistanceFromBottom = 3;
                Run(heading, Printed.Clean(part.Title).ToUpperInvariant(), _head, 9.75, Steel, bold: true);
                Blocks(part.Blocks, level + 1, first: true);
            }
        }

        /// <summary>A knowledge entry: the KB plate beside its title, filing, tags and parts, kept on one page.</summary>
        private void Entry(KnowledgeEntryBlock entry, int level)
        {
            var digits = entry.Number.StartsWith("KB-", StringComparison.Ordinal) ? entry.Number[3..] : entry.Number;
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = 0;
            table.BottomPadding = 6;
            table.LeftPadding = 0;
            table.RightPadding = 0;
            const double plate = 48;
            const double gap = 12;
            const double label = 66;
            table.AddColumn(plate);
            table.AddColumn(gap);
            table.AddColumn(label).RightPadding = 9;
            table.AddColumn(_width - plate - gap - label);

            var top = table.AddRow();
            top.Cells[0].Shading.Color = _accent;
            Box(top.Cells[0], Edge, Line2, bottom: false);
            top.Cells[0].VerticalAlignment = VerticalAlignment.Center;
            var kb = top.Cells[0].AddParagraph();
            kb.Format.Alignment = ParagraphAlignment.Center;
            Run(kb, "KB", _head, 7.9, White, bold: true);
            top.Cells[2].MergeRight = 1;
            Run(top.Cells[2].AddParagraph(), Printed.Clean(entry.Title), _bodySemi, 11.25, Ink);

            var meta = table.AddRow();
            Box(meta.Cells[0], Edge, Line2, top: false);
            meta.Cells[0].VerticalAlignment = VerticalAlignment.Center;
            meta.TopPadding = 3;
            var number = meta.Cells[0].AddParagraph();
            number.Format.Alignment = ParagraphAlignment.Center;
            Run(number, digits, MonoMedium, 10.5, Ink);
            meta.Cells[2].MergeRight = 1;
            var facts = meta.Cells[2].AddParagraph();
            if (entry.RecordName is { } on)
            {
                Run(facts, Printed.Clean(on), _bodySemi, 9, Ink);
                Run(facts, "   ", _body, 9.75, Steel);
            }

            Run(facts, ExportWording.EntryDate(entry), _body, 9.75, Steel);
            if (entry.Tags.Count > 0)
            {
                Run(facts, "   " + string.Join(" · ", entry.Tags), Mono, 8.25, Steel);
            }

            // The parts up to the first too long for a row; that one and the rest follow the entry, in order.
            var parts = entry.Body.TakeWhile(p => Printed.FitsInRow(p.Value)).ToList();
            foreach (var part in parts)
            {
                var row = table.AddRow();
                row.TopPadding = 6;
                Label(row.Cells[2].AddParagraph(), part.Label);
                CellBlocks(row.Cells[3], part.Value, _width - plate - gap - label, 10.5);
            }

            foreach (var cell in table.Rows[^1].Cells.Cast<Cell>().Skip(2))
            {
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }

            table.Rows[^1].BottomPadding = 12;
            Together(table);
            _outlines[table] = ($"{entry.Number} {entry.Title}", level);
            if (parts.Count < entry.Body.Count)
            {
                Gap(BlockGap);
                KeyValues(entry.Body.Skip(parts.Count).ToList(), level + 1);
            }
        }

        /// <summary>The export record at the end: when, by whom, the format, what was included, and the record's last change.</summary>
        private void ExportRecord()
        {
            var cells = new List<(string Label, string Value)>
            {
                ("Exported", ExportText.Moment(Facts.ExportedAt)),
                ("By", Facts.ExportedBy),
            };
            if (!string.IsNullOrWhiteSpace(_theme.OrganizationName))
            {
                cells.Add(("Organization", _theme.OrganizationName.Trim()));
            }

            cells.Add(("Format", ExportWording.PrintedFormat(Facts.Options.Format, _theme)));
            cells.Add(("Included", ExportWording.Included(_document)));
            cells.Add(("Record last changed", ExportWording.LastChanged(_document)));

            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 6;
            table.LeftPadding = table.RightPadding = 12;
            var third = _width / 3;
            table.AddColumn(third);
            table.AddColumn(third);
            table.AddColumn(third);
            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.TopPadding = strip.BottomPadding = 3;
            strip.Cells[1].MergeRight = 1;
            foreach (var cell in strip.Cells.Cast<Cell>())
            {
                cell.Borders.Bottom.Width = Line;
                cell.Borders.Bottom.Color = Hair;
            }

            Run(strip.Cells[0].AddParagraph(), "EXPORT RECORD", _headSemi, 7.9, Steel);
            var schema = strip.Cells[1].AddParagraph();
            schema.Format.Alignment = ParagraphAlignment.Right;
            Run(schema, "VITALS.EXPORT/V1", _headSemi, 7.9, Steel);
            for (var r = 0; r < (cells.Count + 2) / 3; r++)
            {
                var row = table.AddRow();
                for (var c = 0; c < 3; c++)
                {
                    var cell = row.Cells[c];
                    if (c < 2)
                    {
                        cell.Borders.Right.Width = Line;
                        cell.Borders.Right.Color = Hair;
                    }

                    cell.Borders.Bottom.Width = Line;
                    cell.Borders.Bottom.Color = Hair;
                    if ((r * 3) + c < cells.Count)
                    {
                        var (label, value) = cells[(r * 3) + c];
                        Label(cell.AddParagraph(), label).Format.SpaceAfter = 3;
                        Run(cell.AddParagraph(), Printed.Clean(value), _bodySemi, 9.75, Ink);
                    }
                }
            }

            var note = table.AddRow();
            note.Shading.Color = Panel;
            note.Cells[0].MergeRight = 2;
            Run(note.Cells[0].AddParagraph(), ExportWording.CopyNote(_document), _body, 9.75, Steel);
            Outline(table, Edge, Line2);
            Together(table);
        }

        // ---------------------------------------------------------------- text

        /// <summary>Runs as MigraDoc text: each style its font, links to checked addresses only (and in the text's colour, as printed).</summary>
        private void Inlines(Paragraph paragraph, IReadOnlyList<ExportInline> inlines, double size, bool inTable = false)
        {
            for (var i = 0; i < inlines.Count; i++)
            {
                switch (inlines[i])
                {
                    case TextRun run:
                        // In a table, data in the monospaced font keeps to one line, as the column was sized for it.
                        var keep = inTable && (run.Style & TextStyle.Mono) != 0 && !run.Text.Contains(' ', StringComparison.Ordinal) && run.Text.Length <= 40;
                        Fill(Styled(paragraph.AddFormattedText(), run.Style, size, i == 0 && inlines.Count == 1), keep ? Printed.Clean(run.Text) : Printed.Breakable(Printed.Clean(run.Text)));
                        break;
                    case LinkRun link when ExportValues.SafeHref(link.Href) is { } href:
                        var hyperlink = paragraph.AddHyperlink(href, HyperlinkType.Web);
                        Fill(Styled(hyperlink.AddFormattedText(), link.Style, size, alone: false), Printed.Breakable(Printed.Clean(link.Text)));
                        break;
                    case LinkRun unsafeLink:
                        Fill(Styled(paragraph.AddFormattedText(), unsafeLink.Style, size, alone: false), Printed.Breakable(Printed.Clean(unsafeLink.Text)));
                        break;
                    case LineBreak:
                        paragraph.AddLineBreak();
                        break;
                }
            }
        }

        private FormattedText Styled(FormattedText text, TextStyle style, double size, bool alone)
        {
            text.Font.Size = size;
            if ((style & (TextStyle.Mono | TextStyle.Code)) != 0)
            {
                text.Font.Name = Mono;
                text.Font.Size = size - 1.5;
            }

            if ((style & TextStyle.Bold) != 0)
            {
                text.Font.Bold = true;
            }

            if ((style & TextStyle.Italic) != 0)
            {
                text.Font.Italic = true;
            }

            if ((style & TextStyle.Muted) != 0)
            {
                text.Font.Color = Steel;
                if (!alone)
                {
                    text.Font.Size = Math.Min(text.Font.Size.Point, 9.75);
                }
            }

            return text;
        }

        /// <summary>
        /// Text into a run, each character in a face that can draw it: the run's own face, else Martian Mono (which also has
        /// Cyrillic, arrows and check marks), else "?" (PDFsharp would draw a box the width of nothing, over the next
        /// letter). Break points (zero-width spaces) are kept: PDFsharp breaks lines there and draws nothing.
        /// </summary>
        private void Fill(FormattedText run, string text)
        {
            var face = PdfFonts.FaceOf(string.IsNullOrEmpty(run.Font.Name) ? _body : run.Font.Name, run.Font.Bold);
            var mono = PdfFonts.FaceOf(Mono, run.Font.Bold);
            var plain = new System.Text.StringBuilder();
            var fallback = new System.Text.StringBuilder();
            void Flush()
            {
                if (plain.Length > 0)
                {
                    run.AddText(plain.ToString());
                    plain.Clear();
                }

                if (fallback.Length > 0)
                {
                    run.AddFormattedText(fallback.ToString()).Font.Name = Mono;
                    fallback.Clear();
                }
            }

            for (var i = 0; i < text.Length; i++)
            {
                var point = char.ConvertToUtf32(text, i);
                var character = char.ConvertFromUtf32(point);
                i += character.Length - 1;
                if (point is 0x200B or ' ' || PdfFonts.Covers(face, point))
                {
                    if (fallback.Length > 0)
                    {
                        Flush();
                    }

                    plain.Append(character);
                }
                else
                {
                    if (plain.Length > 0)
                    {
                        Flush();
                    }

                    if (PdfFonts.Covers(mono, point))
                    {
                        fallback.Append(character);
                    }
                    else
                    {
                        plain.Append('?');
                    }
                }
            }

            Flush();
        }

        /// <summary>A label: the heading font's semibold, small capitals in the steel colour.</summary>
        private Paragraph Label(Paragraph paragraph, string text)
        {
            Run(paragraph, Printed.Clean(text).ToUpperInvariant(), _headSemi, 9, Steel);
            return paragraph;
        }

        private FormattedText Run(Paragraph paragraph, string text, string font, double size, MColor color, bool bold = false)
        {
            var run = paragraph.AddFormattedText();
            run.Font.Name = font;
            run.Font.Size = size;
            run.Font.Color = color;
            run.Font.Bold = bold;
            Fill(run, Printed.Clean(text));
            return run;
        }

        /// <summary>An empty line of the given height: the space between blocks, kept with what follows.</summary>
        private void Gap(double points)
        {
            if (points <= 0)
            {
                return;
            }

            var gap = _section.AddParagraph();
            gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
            gap.Format.LineSpacing = points;
            gap.Format.Font.Size = 1;
            gap.Format.KeepWithNext = true;
        }

        private static void Indent(Paragraph paragraph, double points)
        {
            paragraph.Format.LeftIndent = points;
            paragraph.Format.RightIndent = points;
        }

        private static void Pad(Row row, double top, double bottom)
        {
            row.TopPadding = top;
            row.BottomPadding = bottom;
        }

        /// <summary>A border around a table's outside edge (MigraDoc's table borders are every cell's).</summary>
        private static void Outline(Table table, MColor color, double width, BorderStyle style = BorderStyle.Single)
        {
            static void Set(Border border, MColor color, double width, BorderStyle style)
            {
                border.Width = width;
                border.Color = color;
                border.Style = style;
            }

            var columns = table.Columns.Count;
            for (var r = 0; r < table.Rows.Count; r++)
            {
                var row = table.Rows[r];
                Set(row.Cells[0].Borders.Left, color, width, style);
                for (var c = 0; c < columns; c++)
                {
                    var cell = row.Cells[c];
                    if (r == 0)
                    {
                        Set(cell.Borders.Top, color, width, style);
                    }

                    if (r + cell.MergeDown == table.Rows.Count - 1)
                    {
                        Set(cell.Borders.Bottom, color, width, style);
                    }

                    if (c + cell.MergeRight == columns - 1)
                    {
                        Set(cell.Borders.Right, color, width, style);
                    }
                }
            }
        }

        /// <summary>Keeps a table on one page when it fits: its first row is kept with every row after it.</summary>
        private static void Together(Table table)
        {
            if (table.Rows.Count > 1)
            {
                table.Rows[0].KeepWith = table.Rows.Count - 1;
            }
        }

        /// <summary>Lines on a cell's sides, each set on its own (a table's default borders are off).</summary>
        private static void Box(Cell cell, MColor color, double width, bool top = true, bool bottom = true)
        {
            foreach (var border in new[] { cell.Borders.Left, cell.Borders.Right }.Concat(top ? [cell.Borders.Top] : []).Concat(bottom ? [cell.Borders.Bottom] : []))
            {
                border.Width = width;
                border.Color = color;
            }
        }

        private static string Bookmark(int number) => $"vitals-s{number}";

        private static string Base64(byte[] content) => "base64:" + Convert.ToBase64String(content);

        private static MColor Hex(string hex) => MColor.FromRgb(
            byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }
}
