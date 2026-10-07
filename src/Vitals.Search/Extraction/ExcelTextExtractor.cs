using System.Globalization;
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Excel workbooks: each sheet, in the workbook's order and with its name, a row a line and its cells separated by
/// tabs. Cells hold shared strings, inline strings, formula results or numbers as stored (dates are serial numbers).
/// A cell holds at most Excel's own 32,767 characters, and the shared strings at most four times the text cap; past
/// either the file is reported as cut. A sheet that unpacks past the cap keeps the sheets read before.
/// </summary>
public sealed class ExcelTextExtractor : ITextExtractor
{
    /// <summary>The most characters Excel itself puts in a cell.</summary>
    public const int MaxCell = 32_767;

    private const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public IReadOnlyList<string> Extensions { get; } = ["xlsx"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        OfficePackage.Check(content, budget);
        using var document = SpreadsheetDocument.Open(new MemoryStream(content, writable: false), isEditable: false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("The workbook has no sheets.");
        var buffer = new char[4096];
        var strings = SharedStrings(workbook, budget, buffer);
        var pages = new List<ExtractedPage>();
        var number = 0;
        foreach (var (name, id) in Sheets(workbook, budget))
        {
            number++;
            if (budget.Full || budget.Stopped)
            {
                break;
            }

            if (workbook.TryGetPartById(id, out var part) && part is WorksheetPart sheet)
            {
                var page = new StringBuilder();
                try
                {
                    ReadSheet(sheet, strings, page, budget, buffer);
                }
                catch (TooLargeWhenUnpackedException) when (pages.Count > 0 || page.Length > 0)
                {
                    WordTextExtractor.Finish(pages, page, number, name);
                    break;
                }

                WordTextExtractor.Finish(pages, page, number, name);
            }
        }

        return pages;
    }

    /// <summary>The sheets in the workbook's order: their names and relationship ids.</summary>
    private static List<(string Name, string Id)> Sheets(WorkbookPart workbook, TextBudget budget)
    {
        var sheets = new List<(string, string)>();
        var nodes = 0;
        using var reader = OfficePackage.Read(workbook, budget);
        while (reader.Read() && !OfficePackage.TimeUp(ref nodes, budget))
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == S && reader.LocalName == "sheet"
                && reader.GetAttribute("id", R) is { Length: > 0 } id)
            {
                sheets.Add((reader.GetAttribute("name") ?? string.Empty, id));
            }
        }

        return sheets;
    }

    /// <summary>
    /// The shared strings, in order (phonetic guides left out). At most four times the text cap is held: a string past
    /// that reads as empty, and the file is reported as cut.
    /// </summary>
    private static List<string> SharedStrings(WorkbookPart workbook, TextBudget budget, char[] buffer)
    {
        var strings = new List<string>();
        if (workbook.SharedStringTablePart is not { } part)
        {
            return strings;
        }

        long room = (long)budget.Limits.MaxTextCharacters * 4;
        var current = new StringBuilder();
        var inText = false;
        var phonetic = 0;
        var nodes = 0;
        using var reader = OfficePackage.Read(part, budget);
        while (reader.Read() && !OfficePackage.TimeUp(ref nodes, budget))
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.NamespaceURI == S:
                    if (reader.LocalName == "rPh" && !reader.IsEmptyElement)
                    {
                        phonetic++;
                    }
                    else if (reader.LocalName == "t")
                    {
                        inText = !reader.IsEmptyElement && phonetic == 0;
                    }

                    break;
                case XmlNodeType.EndElement when reader.NamespaceURI == S:
                    switch (reader.LocalName)
                    {
                        case "rPh":
                            phonetic--;
                            break;
                        case "t":
                            inText = false;
                            break;
                        case "si":
                            room -= current.Length;
                            strings.Add(room >= 0 ? current.ToString() : string.Empty);
                            if (room < 0)
                            {
                                budget.MarkCut();
                            }

                            current.Clear();
                            break;
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inText:
                    OfficePackage.AppendValue(reader, current, room > 0 ? MaxCell : 0, budget, buffer);
                    break;
            }
        }

        return strings;
    }

    private static void ReadSheet(WorksheetPart sheet, List<string> strings, StringBuilder page, TextBudget budget, char[] buffer)
    {
        string? type = null;
        var value = new StringBuilder();
        var inValue = false;
        var cellsInRow = 0;
        var nodes = 0;
        using var reader = OfficePackage.Read(sheet, budget);
        while (reader.Read() && !budget.Full && !OfficePackage.TimeUp(ref nodes, budget))
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.NamespaceURI == S:
                    switch (reader.LocalName)
                    {
                        case "c":
                            type = reader.GetAttribute("t");
                            value.Clear();
                            break;
                        case "v" or "t":
                            inValue = !reader.IsEmptyElement;
                            break;
                    }

                    break;
                case XmlNodeType.EndElement when reader.NamespaceURI == S:
                    switch (reader.LocalName)
                    {
                        case "v" or "t":
                            inValue = false;
                            break;
                        case "c":
                            var text = type == "s"
                                ? int.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < strings.Count ? strings[index] : string.Empty
                                : value.ToString();
                            if (text.Length > 0)
                            {
                                budget.Append(page, cellsInRow++ > 0 ? "\t" : string.Empty);
                                budget.Append(page, text);
                            }

                            break;
                        case "row":
                            if (cellsInRow > 0)
                            {
                                budget.Append(page, "\n");
                            }

                            cellsInRow = 0;
                            break;
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inValue:
                    OfficePackage.AppendValue(reader, value, MaxCell, budget, buffer);
                    break;
            }
        }
    }
}
