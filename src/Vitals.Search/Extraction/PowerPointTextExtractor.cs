using System.Text;
using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;

namespace Vitals.Search.Extraction;

/// <summary>
/// PowerPoint presentations: each slide's text, in the presentation's order, a paragraph a line. A slide that unpacks
/// past the cap keeps the slides read before.
/// </summary>
public sealed class PowerPointTextExtractor : ITextExtractor
{
    private const string P = "http://schemas.openxmlformats.org/presentationml/2006/main";
    private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public IReadOnlyList<string> Extensions { get; } = ["pptx"];

    public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
    {
        OfficePackage.Check(content, budget);
        using var document = PresentationDocument.Open(new MemoryStream(content, writable: false), isEditable: false);
        var presentation = document.PresentationPart ?? throw new InvalidDataException("The presentation has no slides.");
        var pages = new List<ExtractedPage>();
        var buffer = new char[4096];
        var number = 0;
        foreach (var id in SlideIds(presentation, budget))
        {
            number++;
            if (budget.Full || budget.Stopped)
            {
                break;
            }

            if (presentation.TryGetPartById(id, out var part) && part is SlidePart slide)
            {
                var page = new StringBuilder();
                try
                {
                    ReadSlide(slide, page, budget, buffer);
                }
                catch (TooLargeWhenUnpackedException) when (pages.Count > 0 || page.Length > 0)
                {
                    WordTextExtractor.Finish(pages, page, number);
                    break;
                }

                WordTextExtractor.Finish(pages, page, number);
            }
        }

        return pages;
    }

    private static List<string> SlideIds(PresentationPart presentation, TextBudget budget)
    {
        var ids = new List<string>();
        var nodes = 0;
        using var reader = OfficePackage.Read(presentation, budget);
        while (reader.Read() && !OfficePackage.TimeUp(ref nodes, budget))
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == P && reader.LocalName == "sldId"
                && reader.GetAttribute("id", R) is { Length: > 0 } id)
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private static void ReadSlide(SlidePart slide, StringBuilder page, TextBudget budget, char[] buffer)
    {
        var inText = false;
        var nodes = 0;
        using var reader = OfficePackage.Read(slide, budget);
        while (reader.Read() && !budget.Full && !OfficePackage.TimeUp(ref nodes, budget))
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.NamespaceURI == A:
                    if (reader.LocalName == "t")
                    {
                        inText = !reader.IsEmptyElement;
                    }
                    else if (reader.LocalName == "br")
                    {
                        budget.Append(page, "\n");
                    }

                    break;
                case XmlNodeType.EndElement when reader.NamespaceURI == A:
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
}
