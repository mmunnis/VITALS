using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// Word documents: the body's text, paragraph by paragraph. Word records where its pages broke when it last laid the
/// document out (<c>w:lastRenderedPageBreak</c>), so the text is split into those pages; a document without them is
/// one page. A body that unpacks past the cap keeps the pages read before.
/// </summary>
public sealed class WordTextExtractor : ITextExtractor
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public IReadOnlyList<string> Extensions { get; } = ["docx"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        OfficePackage.Check(content, budget);
        using var document = WordprocessingDocument.Open(new MemoryStream(content, writable: false), isEditable: false);
        var body = document.MainDocumentPart ?? throw new InvalidDataException("The document has no body.");
        var pages = new List<ExtractedPage>();
        var page = new StringBuilder();
        var buffer = new char[4096];
        var number = 1;
        var inText = false;
        var nodes = 0;
        try
        {
            using var reader = OfficePackage.Read(body, budget);
            while (reader.Read() && !budget.Full && !OfficePackage.TimeUp(ref nodes, budget))
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element when reader.NamespaceURI == W:
                        switch (reader.LocalName)
                        {
                            case "t":
                                inText = !reader.IsEmptyElement;
                                break;
                            case "tab":
                                budget.Append(page, "\t");
                                break;
                            case "br" or "cr":
                                budget.Append(page, "\n");
                                break;
                            case "lastRenderedPageBreak":
                                Finish(pages, page, number++);
                                break;
                        }

                        break;
                    case XmlNodeType.EndElement when reader.NamespaceURI == W:
                        if (reader.LocalName == "t")
                        {
                            inText = false;
                        }
                        else if (reader.LocalName == "p")
                        {
                            budget.Append(page, "\n");
                        }

                        break;
                    case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace when inText:
                        OfficePackage.AppendValue(reader, page, budget, buffer);
                        break;
                }
            }
        }
        catch (TooLargeWhenUnpackedException) when (pages.Count > 0 || page.Length > 0)
        {
            // Keep what was read before the cap.
        }

        Finish(pages, page, number);
        return pages;
    }

    /// <summary>Ends a page: kept when it has text (a page of pictures only is skipped but still counted).</summary>
    internal static void Finish(List<ExtractedPage> pages, StringBuilder page, int number, string? name = null)
    {
        var text = page.ToString().Trim();
        if (text.Length > 0)
        {
            pages.Add(new ExtractedPage(number, name, text));
        }

        page.Clear();
    }
}
