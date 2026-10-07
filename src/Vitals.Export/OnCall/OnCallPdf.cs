using System.Globalization;
using System.Text;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using Vitals.Core.Export;
using Vitals.Export.Pdf;
using MColor = MigraDoc.DocumentObjectModel.Color;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as one printed page (sub-project 3 spec 3c; the approved sample
/// <c>docs/design-samples/sub-project-3/on-call-summary.html</c>, printed): the header plate (organization, "On call",
/// the record and its class), the boxes (where to connect or the production URL, the systems that need it, what expires
/// within 30 days), who to call in order, the servers and the newest problems with their fixes, and in the page's foot
/// who exported it and "Check VITALS for anything newer". The theme's paper, fonts and accent; the sample's print sizes
/// (its pixels times 0.75) and margins (10 mm at the top, 13 mm at the sides and the bottom). Links are http, https or
/// mailto only.
/// </summary>
internal static class OnCallPdf
{
    public const string ContentType = "application/pdf";

    public static byte[] Render(OnCallPage page, ExportTheme theme)
    {
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            var writer = new Writer(page, theme);
            var renderer = new PdfDocumentRenderer { Document = writer.Build(), Language = "en" };
            renderer.RenderDocument();
            var pdf = renderer.PdfDocument;
            var facts = page.Summary.Facts;
            pdf.Info.Creator = "VITALS";
            pdf.Info.CreationDate = facts.ExportedAt;
            pdf.Info.ModificationDate = facts.ExportedAt;
            using var stream = new MemoryStream();
            pdf.Save(stream, closeStream: false);
            return stream.ToArray();
        }
    }

    /// <summary>How many pages the page takes when laid out (one, unless it is still too long).</summary>
    public static int PageCount(OnCallPage page, ExportTheme theme)
    {
        PdfFonts.Register();
        lock (PdfFonts.Layout)
        {
            var renderer = new DocumentRenderer(new Writer(page, theme).Build());
            renderer.PrepareDocument();
            return renderer.FormattedDocument!.PageCount;
        }
    }

    /// <summary>The page's margins and footer, in millimetres (the sample's @page rule).</summary>
    internal const double TopMm = 10;

    internal const double SideMm = 13;

    internal const double BottomMm = 13;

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
        private static readonly MColor White = Hex("#FFFFFF");
        private static readonly MColor OnAccentDim = Hex("#D0D3D8");

        private const string Mono = ExportFonts.MartianMono;
        private const string MonoMedium = ExportFonts.MartianMono + PdfFonts.SemiBold;
        private const double Line = 0.75;
        private const double Line2 = 1.5;
        private const double Gap = 6;
        private const double BoxGap = 12;

        private readonly OnCallPage _page;
        private readonly ExportTheme _theme;
        private readonly Document _doc = new();
        private readonly MColor _accent;
        private readonly string _head;
        private readonly string _headSemi;
        private readonly string _body;
        private readonly string _bodySemi;
        private readonly double _width;
        private readonly XGraphics _measure = XGraphics.CreateMeasureContext(new XSize(2000, 2000), XGraphicsUnit.Point, XPageDirection.Downwards);
        private Section _section = null!;

        public Writer(OnCallPage page, ExportTheme theme)
        {
            _page = page;
            _theme = theme;
            _accent = Hex(theme.SafeAccent);
            _head = theme.SafeHeadingFont;
            _headSemi = _head + PdfFonts.SemiBold;
            _body = theme.SafeBodyFont;
            _bodySemi = _body + PdfFonts.SemiBold;
            _width = ExportPage.Points(ExportPage.SizeMm(theme.Paper).Width - (2 * SideMm));
        }

        private OnCallSummary Summary => _page.Summary;

        public Document Build()
        {
            _doc.Info.Title = Printed.Clean($"{Summary.Name} · On-call summary");
            _doc.Info.Author = Printed.Clean(Summary.Facts.ExportedBy);
            _doc.Info.Subject = Printed.Clean($"On-call summary · {_theme.OrganizationText}");
            var normal = _doc.Styles[StyleNames.Normal]!;
            normal.Font.Name = _body;
            normal.Font.Size = 9;
            normal.Font.Color = Ink;
            normal.ParagraphFormat.LineSpacingRule = LineSpacingRule.Multiple;
            normal.ParagraphFormat.LineSpacing = 1.15;

            _section = _doc.AddSection();
            var (width, height) = ExportPage.SizeMm(_theme.Paper);
            var setup = _section.PageSetup;
            setup.PageFormat = _theme.Paper == PaperSize.A4 ? PageFormat.A4 : PageFormat.Letter;
            setup.PageWidth = Unit.FromMillimeter(width);
            setup.PageHeight = Unit.FromMillimeter(height);
            setup.TopMargin = Unit.FromMillimeter(TopMm);
            setup.BottomMargin = Unit.FromMillimeter(BottomMm);
            setup.LeftMargin = Unit.FromMillimeter(SideMm);
            setup.RightMargin = Unit.FromMillimeter(SideMm);
            setup.FooterDistance = Unit.FromMillimeter(6);
            Footer();

            Header();
            Space(Gap);
            Boxes();
            Space(Gap);
            WhoToCall();
            if (_page.Servers is not null || _page.ServerCount > 0)
            {
                Space(Gap);
                Servers();
            }

            if (_page.Problems.Count > 0)
            {
                Space(Gap);
                Problems();
            }

            return _doc;
        }

        /// <summary>
        /// The page's foot: who exported it and when, and the theme's footer line (on two lines when it is long); on the
        /// right "Check VITALS for anything newer".
        /// </summary>
        private void Footer()
        {
            var table = _section.Footers.Primary.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.LeftPadding = table.RightPadding = table.TopPadding = table.BottomPadding = 0;
            table.AddColumn(_width - 150);
            table.AddColumn(150);
            var row = table.AddRow();
            Run(row.Cells[0].AddParagraph(), OnCallText.FooterLeft(Summary, _theme), _body, 7.5, Steel);
            var right = row.Cells[1].AddParagraph();
            right.Format.Alignment = ParagraphAlignment.Right;
            Run(right, OnCallText.FooterRight.ToUpperInvariant(), _headSemi, 7.5, Ink);
        }

        // ---------------------------------------------------------------- the header plate

        private void Header()
        {
            var table = Table();
            table.AddColumn(116);
            table.AddColumn(_width - 116 - 62);
            table.AddColumn(62);

            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.TopPadding = strip.BottomPadding = 3;
            strip.Cells[0].MergeRight = 2;
            Rule(strip.Cells[0], Hair);
            var head = strip.Cells[0].AddParagraph();
            head.Format.TabStops.AddTabStop(_width - 24, TabAlignment.Right);
            Logo(head);
            Run(head, Printed.Clip(_theme.OrganizationText, 60).ToUpperInvariant(), _headSemi, 7.875, Ink);
            head.AddTab();
            Run(head, OnCallText.Strip(Summary).ToUpperInvariant(), _headSemi, 7.875, Steel);

            var row = table.AddRow();
            row.VerticalAlignment = VerticalAlignment.Center;
            var key = row.Cells[0];
            key.Shading.Color = _accent;
            key.Borders.Right.Width = Line2;
            key.Borders.Right.Color = Edge;
            Run(key.AddParagraph(), "ON CALL", _head, 24, White, bold: true).Font.Bold = true;
            Run(key.AddParagraph(), Summary.KindText.ToUpperInvariant(), _headSemi, 7.875, OnAccentDim);

            var title = row.Cells[1];
            var name = title.AddParagraph();
            name.Format.SpaceAfter = 3;
            name.Format.LineSpacingRule = LineSpacingRule.Multiple;
            name.Format.LineSpacing = 0.95;
            Run(name, Summary.Name, _head, 30, Ink, bold: true);
            var about = title.AddParagraph();
            foreach (var (text, strong) in OnCallText.About(Summary))
            {
                Run(about, text, strong ? _bodySemi : _body, 9, strong ? Ink : Steel);
            }

            var cls = row.Cells[2];
            cls.Borders.Left.Width = Line;
            cls.Borders.Left.Color = Hair;
            var letter = cls.AddParagraph();
            letter.Format.Alignment = ParagraphAlignment.Center;
            letter.Format.Shading.Color = _accent;
            letter.Format.LeftIndent = letter.Format.RightIndent = 3;
            letter.Format.LineSpacingRule = LineSpacingRule.Exactly;
            letter.Format.LineSpacing = 36;
            Run(letter, Summary.ClassCode ?? "–", _head, 24, White, bold: true);
            var under = cls.AddParagraph();
            under.Format.Alignment = ParagraphAlignment.Center;
            under.Format.SpaceBefore = 3;
            Run(under, "CLASS", _headSemi, 7.875, Steel);

            row.TopPadding = 9;
            row.BottomPadding = 9;
            Outline(table, Edge, Line2);
        }

        /// <summary>The theme's logo, at most 10 points high and 60 wide (the renderer has checked that it reads as a picture).</summary>
        private void Logo(Paragraph paragraph)
        {
            if (_theme.SafeLogo is not { } logo || ImageSize.Read(logo.Content, logo.ContentType) is not { } size)
            {
                return;
            }

            var scale = Math.Min(10.0 / size.Height, 60.0 / size.Width);
            var image = paragraph.AddImage("base64:" + Convert.ToBase64String(logo.Content));
            image.Width = size.Width * scale;
            image.Height = size.Height * scale;
            image.LockAspectRatio = true;
            paragraph.AddText(" ");
        }

        // ---------------------------------------------------------------- the boxes

        /// <summary>One box of the row: its sub-columns' widths (weights of the box), its label, and its lines (rows).</summary>
        private sealed record Box(double Weight, double[] Columns, string Label, List<Action<Row, int>> Lines);

        /// <summary>
        /// The row of boxes, as one table: each box is a group of columns with a gap between boxes, its label in the first
        /// row and a line a row (so a watched date's tag and a system's class can be shaded cells); a box with fewer lines
        /// fills the rows under it.
        /// </summary>
        private void Boxes()
        {
            var boxes = new List<Box>();
            if (Summary.Connect is { } connect)
            {
                // A database server with a production URL too: the URL goes under where to connect, in the same box.
                boxes.Add(new Box(1.4, [1], "Connect to", [(row, at) =>
                {
                    Lines(row.Cells[at], (connect.Host, MonoMedium, 9.75, Ink), (connect.Note, _body, 8.25, Steel));
                    if (Summary.ProductionUrl is { } also)
                    {
                        var label = row.Cells[at].AddParagraph();
                        label.Format.SpaceBefore = 6;
                        Run(label, "PRODUCTION URL", _head, 8.25, Ink, bold: true);
                        Link(row.Cells[at].AddParagraph(), also.Href, also.Text, MonoMedium, 9.75);
                    }
                }]));
            }
            else if (Summary.ProductionUrl is { } url)
            {
                boxes.Add(new Box(1, [1], "Production URL", [(row, at) => Link(row.Cells[at].AddParagraph(), url.Href, url.Text, MonoMedium, 9.75)]));
            }

            if (_page.Needs is { } needs)
            {
                var lines = needs.Select(system => (Action<Row, int>)((row, at) =>
                {
                    Square(row.Cells[at], system.ClassCode ?? "–");
                    Lines(row.Cells[at + 1], (system.Name, _bodySemi, 9.75, Ink), (system.Via ?? string.Empty, _body, 8.25, Steel));
                })).ToList();
                if (needs.Count == 0)
                {
                    lines.Add((row, at) => Lines(Merged(row, at), (Summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet.", _body, 8.25, Steel)));
                }

                if (_page.MoreNeeds > 0)
                {
                    lines.Add((row, at) => Lines(Merged(row, at), (OnCallPage.More(_page.MoreNeeds), _body, 8.25, Steel)));
                }

                boxes.Add(new Box(1, [28, 1], Summary.NeedsTitle ?? "Systems that need it", lines));
            }

            var watch = _page.Watch.Select(item => (Action<Row, int>)((row, at) =>
            {
                Tag(row.Cells[at], item);
                Lines(row.Cells[at + 1], (item.Name, Mono, 8.25, Ink), (OnCallText.When(item), _body, 8.25, Steel));
            })).ToList();
            if (_page.Watch.Count == 0)
            {
                watch.Add((row, at) => Lines(Merged(row, at), OnCallText.Quiet(Summary).Select((text, i) => (text, _body, i == 0 ? 9 : 8.25, i == 0 ? Ink : Steel)).ToArray()));
            }

            if (_page.MoreWatch > 0)
            {
                watch.Add((row, at) => Lines(Merged(row, at), (OnCallPage.More(_page.MoreWatch), _body, 8.25, Steel)));
            }

            boxes.Add(new Box(1, [70, 1], OnCallText.WatchTitle, watch));

            var table = Table();
            var gaps = (boxes.Count - 1) * BoxGap;
            var weights = boxes.Sum(b => b.Weight);
            var starts = new List<int>();
            foreach (var (box, index) in boxes.Select((b, i) => (b, i)))
            {
                if (index > 0)
                {
                    table.AddColumn(BoxGap).LeftPadding = 0;
                }

                starts.Add(table.Columns.Count);
                var width = (_width - gaps) * box.Weight / weights;
                var fixedWidth = box.Columns.Where(c => c > 1).Sum();
                foreach (var (part, i) in box.Columns.Select((c, i) => (c, i)))
                {
                    var column = table.AddColumn(part > 1 ? part : width - fixedWidth);
                    column.LeftPadding = i == 0 ? 9 : 3;
                    column.RightPadding = i == box.Columns.Length - 1 ? 9 : 3;
                }
            }

            var rows = 1 + boxes.Max(b => b.Lines.Count);
            for (var r = 0; r < rows; r++)
            {
                var row = table.AddRow();
                row.TopPadding = r == 0 ? 7 : 2;
                row.BottomPadding = r == rows - 1 ? 7 : 2;
                row.VerticalAlignment = VerticalAlignment.Top;
            }

            for (var b = 0; b < boxes.Count; b++)
            {
                var box = boxes[b];
                var start = starts[b];
                var label = table.Rows[0].Cells[start];
                label.MergeRight = box.Columns.Length - 1;
                Run(label.AddParagraph(), box.Label.ToUpperInvariant(), _head, 8.25, Ink, bold: true);
                for (var l = 0; l < box.Lines.Count; l++)
                {
                    box.Lines[l](table.Rows[l + 1], start);
                }

                // A box with fewer lines than the row's tallest: its last line (or an empty cell) takes the rows under it.
                var last = box.Lines.Count;
                if (last < rows - 1)
                {
                    var cell = table.Rows[Math.Max(1, last)].Cells[start];
                    if (last > 0 && box.Columns.Length == 1)
                    {
                        cell.MergeDown = rows - 1 - last;
                    }
                    else
                    {
                        var filler = table.Rows[last + 1].Cells[start];
                        filler.MergeRight = box.Columns.Length - 1;
                        filler.MergeDown = rows - 2 - last;
                    }
                }

                OutlineRange(table, start, start + box.Columns.Length - 1, HairStrong, Line);
            }
        }

        /// <summary>The cell across a box's columns, for a line that isn't split into a tag (or class) and text.</summary>
        private static Cell Merged(Row row, int at)
        {
            var cell = row.Cells[at];
            cell.MergeRight = 1;
            return cell;
        }

        /// <summary>A watched date's tag, as tall as its line: amber up to 30 days, red up to 7 or past, "CERT  12 d".</summary>
        private void Tag(Cell cell, OnCallWatch item)
        {
            var critical = item.IsCritical(Summary.Facts.Day);
            var color = critical ? White : Ink;
            var paragraph = cell.AddParagraph();
            paragraph.Format.Alignment = ParagraphAlignment.Center;
            paragraph.Format.Shading.Color = critical ? Red : Amber;
            paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
            paragraph.Format.LineSpacing = 13;
            Run(paragraph, item.KindText.ToUpperInvariant() + "  ", _head, 7.875, color, bold: true);
            Run(paragraph, item.DaysText(Summary.Facts.Day), MonoMedium, 7.5, color);
        }

        /// <summary>A system's class letter on a small square of the accent.</summary>
        private void Square(Cell cell, string code)
        {
            var paragraph = cell.AddParagraph();
            paragraph.Format.Alignment = ParagraphAlignment.Center;
            paragraph.Format.Shading.Color = _accent;
            paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
            paragraph.Format.LineSpacing = 15;
            Run(paragraph, code, _head, 9.75, White, bold: true);
        }

        // ---------------------------------------------------------------- who to call

        private void WhoToCall()
        {
            var table = Table();
            table.AddColumn(42).LeftPadding = 0;
            table.AddColumn(_width - 42 - 190).LeftPadding = 12;
            table.AddColumn(190).RightPadding = 12;

            var strip = table.AddRow();
            strip.Shading.Color = Panel;
            strip.TopPadding = strip.BottomPadding = 3;
            strip.Cells[0].MergeRight = 1;
            var title = strip.Cells[0].AddParagraph();
            title.Format.LeftIndent = 12;
            Run(title, "WHO TO CALL", _head, 9, Ink, bold: true);
            if (Summary.ContactsFrom is { } from)
            {
                Run(title, $"  ·  FROM {from.ToUpperInvariant()}", _headSemi, 9, Steel);
            }

            var order = strip.Cells[2].AddParagraph();
            order.Format.Alignment = ParagraphAlignment.Right;
            Run(order, "IN THIS ORDER", _headSemi, 9, Steel);
            foreach (var cell in strip.Cells.Cast<Cell>())
            {
                Rule(cell, Hair);
            }

            for (var i = 0; i < _page.Contacts.Count; i++)
            {
                var contact = _page.Contacts[i];
                var row = table.AddRow();
                row.VerticalAlignment = VerticalAlignment.Center;
                row.TopPadding = row.BottomPadding = 3;
                var n = row.Cells[0];
                n.Borders.Right.Width = Line;
                n.Borders.Right.Color = i == 0 ? _accent : Hair;
                if (i == 0)
                {
                    n.Shading.Color = _accent;
                }

                var number = n.AddParagraph();
                number.Format.Alignment = ParagraphAlignment.Center;
                Run(number, (i + 1).ToString(CultureInfo.InvariantCulture), _head, 24, i == 0 ? White : Ink, bold: true);

                var who = row.Cells[1];
                Run(who.AddParagraph(), contact.Name, _bodySemi, 11.25, Ink);
                var role = who.AddParagraph();
                if (contact.Role is { } text)
                {
                    Run(role, text + " · ", _body, 9, Steel);
                }

                Run(role, contact.IsInternal ? "Internal" : "External", _body, 9, contact.IsInternal ? Steel : Ink);

                var tel = row.Cells[2];
                if (contact.Phone is { } phone)
                {
                    var p = tel.AddParagraph();
                    p.Format.Alignment = ParagraphAlignment.Right;
                    Run(p, phone, MonoMedium, 12.75, Ink);
                }

                if (contact.Reach is { } reach)
                {
                    var p = tel.AddParagraph();
                    p.Format.Alignment = ParagraphAlignment.Right;
                    if (reach is LinkRun link)
                    {
                        Link(p, link.Href, link.Text, Mono, 7.5, Steel);
                    }
                    else
                    {
                        Run(p, ExportValues.PlainText([reach]), Mono, 7.5, Steel);
                    }
                }

                if (i < _page.Contacts.Count - 1 || _page.MoreContacts > 0)
                {
                    foreach (var cell in row.Cells.Cast<Cell>())
                    {
                        Rule(cell, Hair);
                    }
                }
            }

            if (_page.Contacts.Count == 0 || _page.MoreContacts > 0)
            {
                var row = table.AddRow();
                row.TopPadding = row.BottomPadding = 4;
                var cell = row.Cells[1];
                cell.MergeRight = 1;
                Run(cell.AddParagraph(), _page.Contacts.Count == 0 ? "No support contacts recorded yet." : OnCallPage.More(_page.MoreContacts), _body, 8.25, Steel);
            }

            Outline(table, Edge, Line2);
        }

        // ---------------------------------------------------------------- servers and problems

        private void Servers()
        {
            var label = _section.AddParagraph();
            label.Format.SpaceAfter = 3;
            label.Format.KeepWithNext = true;
            Run(label, Summary.ServersTitle.ToUpperInvariant(), _head, 8.25, Ink, bold: true);
            if (_page.Servers is not { Rows.Count: > 0 } servers)
            {
                Run(_section.AddParagraph(), ExportText.Count(_page.ServerCount, "server", "servers") + " in VITALS", _body, 8.25, Steel);
                return;
            }

            var widths = TableWidths.For(servers, _width, _theme);
            var table = Table();
            foreach (var width in widths)
            {
                var column = table.AddColumn(width);
                column.LeftPadding = 0;
                column.RightPadding = 6;
            }

            var header = table.AddRow();
            header.HeadingFormat = true;
            header.BottomPadding = 3;
            for (var c = 0; c < servers.Columns.Count; c++)
            {
                Run(header.Cells[c].AddParagraph(), servers.Columns[c].Header.ToUpperInvariant(), _headSemi, 7.875, Steel);
                header.Cells[c].Borders.Bottom.Width = Line2;
                header.Cells[c].Borders.Bottom.Color = Ink;
            }

            foreach (var row in servers.Rows)
            {
                var line = table.AddRow();
                line.TopPadding = line.BottomPadding = 2;
                if (row is ExportGroupRow group)
                {
                    line.TopPadding = 4;
                    line.Cells[0].MergeRight = servers.Columns.Count - 1;
                    var paragraph = line.Cells[0].AddParagraph();
                    Run(paragraph, group.Label.ToUpperInvariant(), _head, 8.25, Ink, bold: true);
                    if (group.Note is { } note)
                    {
                        Run(paragraph, "   " + note, _body, 8.25, Steel);
                    }
                }
                else if (row is ExportDataRow data)
                {
                    for (var c = 0; c < servers.Columns.Count && c < data.Cells.Count; c++)
                    {
                        Inlines(line.Cells[c].AddParagraph(), data.Cells[c], 8.25);
                    }
                }

                foreach (var cell in line.Cells.Cast<Cell>())
                {
                    Rule(cell, Hair);
                }
            }

            if (_page.MoreServers > 0)
            {
                Run(_section.AddParagraph(), OnCallPage.More(_page.MoreServers), _body, 8.25, Steel).Bold = false;
            }
        }

        private void Problems()
        {
            var label = _section.AddParagraph();
            label.Format.SpaceAfter = 2;
            label.Format.KeepWithNext = true;
            Run(label, "TOP PROBLEMS", _head, 8.25, Ink, bold: true);
            Run(label, "  ·  " + OnCallText.ProblemsNote.ToUpperInvariant(), _headSemi, 7.875, Steel);

            var table = Table();
            var plate = table.AddColumn(15);
            plate.LeftPadding = plate.RightPadding = 0;
            var number = table.AddColumn(29);
            number.LeftPadding = number.RightPadding = 0;
            table.AddColumn(_width - 44).LeftPadding = 9;
            for (var i = 0; i < _page.Problems.Count; i++)
            {
                var problem = _page.Problems[i];
                var top = table.AddRow();
                top.TopPadding = 5;

                // The KB plate: "KB" on the accent, then the number, framed; as tall as one line whatever the title's.
                var k = top.Cells[0].AddParagraph();
                k.Format.Alignment = ParagraphAlignment.Center;
                k.Format.Shading.Color = _accent;
                Plate(k);
                Run(k, "KB", _head, 6.75, White, bold: true);
                var d = top.Cells[1].AddParagraph();
                d.Format.Alignment = ParagraphAlignment.Center;
                Plate(d);
                Run(d, problem.Number.StartsWith("KB-", StringComparison.Ordinal) ? problem.Number[3..] : problem.Number, MonoMedium, 7.5, Ink);

                var title = top.Cells[2].AddParagraph();
                Run(title, problem.Title, _bodySemi, 9.75, Ink);
                Run(title, $"   {problem.RecordName} · {ExportText.Day(problem.CreatedAt)}", _body, 8.25, Steel);

                var fix = table.AddRow();
                fix.TopPadding = 1;
                fix.BottomPadding = 5;
                var text = fix.Cells[2].AddParagraph();
                Run(text, "FIX  ", _head, 7.875, Steel, bold: true);
                Inlines(text, problem.Fix, 9);
                if (i < _page.Problems.Count - 1 || _page.MoreProblems > 0)
                {
                    foreach (var cell in fix.Cells.Cast<Cell>())
                    {
                        Rule(cell, Hair);
                    }
                }

                top.KeepWith = 1;
            }

            if (_page.MoreProblems > 0)
            {
                var more = table.AddRow();
                more.TopPadding = 4;
                more.Cells[2].AddParagraph().AddFormattedText(OnCallPage.More(_page.MoreProblems)).Font.Color = Steel;
            }
        }

        /// <summary>One half of a KB plate: one line high, framed in the edge colour.</summary>
        private static void Plate(Paragraph paragraph)
        {
            paragraph.Format.LineSpacingRule = LineSpacingRule.Exactly;
            paragraph.Format.LineSpacing = 12;
            foreach (var border in new[] { paragraph.Format.Borders.Top, paragraph.Format.Borders.Bottom, paragraph.Format.Borders.Left, paragraph.Format.Borders.Right })
            {
                border.Width = Line;
                border.Color = Edge;
            }
        }

        // ---------------------------------------------------------------- text

        /// <summary>Paragraphs in a cell, one for each (text, font, size, colour).</summary>
        private void Lines(Cell cell, params (string Text, string Font, double Size, MColor Color)[] lines)
        {
            foreach (var (text, font, size, color) in lines.Where(l => l.Text.Length > 0))
            {
                Run(cell.AddParagraph(), text, font, size, color);
            }
        }

        private void Inlines(Paragraph paragraph, IReadOnlyList<ExportInline> inlines, double size)
        {
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case TextRun run:
                        var mono = (run.Style & (TextStyle.Mono | TextStyle.Code)) != 0;
                        var formatted = Run(paragraph, run.Text, mono ? Mono : _body, mono ? size - 0.75 : size, (run.Style & TextStyle.Muted) != 0 ? Steel : Ink);
                        formatted.Bold = (run.Style & TextStyle.Bold) != 0;
                        formatted.Italic = (run.Style & TextStyle.Italic) != 0;
                        break;
                    case LinkRun link:
                        Link(paragraph, link.Href, link.Text, (link.Style & TextStyle.Mono) != 0 ? Mono : _body, size, Ink);
                        break;
                    case LineBreak:
                        paragraph.AddText(" ");
                        break;
                }
            }
        }

        /// <summary>A link when the address is http, https or mailto, else its text.</summary>
        private void Link(Paragraph paragraph, string href, string text, string font, double size, MColor? color = null)
        {
            if (ExportValues.SafeHref(href) is { } safe)
            {
                var hyperlink = paragraph.AddHyperlink(safe, HyperlinkType.Web);
                var run = hyperlink.AddFormattedText();
                run.Font.Name = font;
                run.Font.Size = size;
                run.Font.Color = color ?? Ink;
                PdfRuns.Fill(run, Wrappable(paragraph, text, font, size, bold: false), _body);
            }
            else
            {
                Run(paragraph, text, font, size, color ?? Ink);
            }
        }

        private FormattedText Run(Paragraph paragraph, string text, string font, double size, MColor color, bool bold = false)
        {
            var run = paragraph.AddFormattedText();
            run.Font.Name = font;
            run.Font.Size = size;
            run.Font.Color = color;
            run.Font.Bold = bold;
            PdfRuns.Fill(run, Wrappable(paragraph, text, font, size, bold), _body);
            return run;
        }

        /// <summary>
        /// The text, cleaned, with places a line may break: PDF lines break only at spaces, so a long word gets break
        /// points after its punctuation (<see cref="Printed.Breakable(string)"/>), and a word still wider than the room the
        /// paragraph has (a name of 64 W's, an address without dots) a break point after every character, so it wraps
        /// at the edge instead of running off the page. Words that fit are never broken.
        /// </summary>
        private string Wrappable(Paragraph paragraph, string text, string font, double size, bool bold)
        {
            var clean = Printed.Breakable(Printed.Clean(text));
            var room = Room(paragraph);
            var xfont = new XFont(font, size, bold ? XFontStyleEx.Bold : XFontStyleEx.Regular);
            var result = new StringBuilder(clean.Length);
            var word = new StringBuilder();
            void Flush()
            {
                if (word.Length > 0 && _measure.MeasureString(word.ToString(), xfont).Width > room)
                {
                    for (var i = 0; i < word.Length; i++)
                    {
                        result.Append(word[i]);
                        if (!char.IsHighSurrogate(word[i]))
                        {
                            result.Append('\u200B');
                        }
                    }
                }
                else
                {
                    result.Append(word);
                }

                word.Clear();
            }

            foreach (var c in clean)
            {
                if (c is ' ' or '\u200B')
                {
                    Flush();
                    result.Append(c);
                }
                else
                {
                    word.Append(c);
                }
            }

            Flush();
            return result.ToString();
        }

        /// <summary>
        /// The width a paragraph's lines have: its cell's columns (the cells it is merged across), or the page's, less
        /// the widest padding the page uses on each side (12 points) and the paragraph's indents.
        /// </summary>
        private double Room(Paragraph paragraph)
        {
            var width = _width;
            if (DocumentRelations.GetParentOfType(paragraph, typeof(Cell)) is Cell { Table: { } table, Column: { } column } cell)
            {
                width = 0;
                for (var c = column.Index; c <= column.Index + cell.MergeRight && c < table.Columns.Count; c++)
                {
                    width += table.Columns[c].Width.Point;
                }

                width -= 24;
            }

            return Math.Max(12, width - paragraph.Format.LeftIndent.Point - paragraph.Format.RightIndent.Point);
        }

        private Table Table()
        {
            var table = _section.AddTable();
            table.Borders.Visible = false;
            table.Rows.LeftIndent = 0;
            table.TopPadding = table.BottomPadding = 0;
            table.LeftPadding = table.RightPadding = 9;
            return table;
        }

        /// <summary>An empty line of the given height between blocks.</summary>
        private void Space(double points)
        {
            var gap = _section.AddParagraph();
            gap.Format.LineSpacingRule = LineSpacingRule.Exactly;
            gap.Format.LineSpacing = points;
            gap.Format.Font.Size = 1;
        }

        private static void Rule(Cell cell, MColor color)
        {
            cell.Borders.Bottom.Width = Line;
            cell.Borders.Bottom.Color = color;
        }

        /// <summary>A border around a table's outside edge.</summary>
        private static void Outline(Table table, MColor color, double width) => OutlineRange(table, 0, table.Columns.Count - 1, color, width);

        /// <summary>A border around columns <paramref name="first"/> to <paramref name="last"/> of every row (one box of the row).</summary>
        private static void OutlineRange(Table table, int first, int last, MColor color, double width)
        {
            static void Set(Border border, MColor color, double width)
            {
                border.Width = width;
                border.Color = color;
            }

            for (var r = 0; r < table.Rows.Count; r++)
            {
                var row = table.Rows[r];
                Set(row.Cells[first].Borders.Left, color, width);
                for (var c = first; c <= last; c++)
                {
                    var cell = row.Cells[c];
                    if (r == 0)
                    {
                        Set(cell.Borders.Top, color, width);
                    }

                    if (r + cell.MergeDown == table.Rows.Count - 1)
                    {
                        Set(cell.Borders.Bottom, color, width);
                    }

                    if (c + cell.MergeRight == last)
                    {
                        Set(cell.Borders.Right, color, width);
                    }
                }
            }
        }

        private static MColor Hex(string hex) => MColor.FromRgb(
            byte.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }
}
