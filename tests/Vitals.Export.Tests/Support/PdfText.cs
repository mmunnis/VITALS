using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Vitals.Export.Tests.Support;

/// <summary>
/// A PDF export read back with PdfPig (Apache-2.0, tests only): each page's words joined by spaces, so a test can look
/// for a phrase on a page whatever the lines and columns.
/// </summary>
internal sealed class PdfText : IDisposable
{
    private readonly PdfDocument _pdf;

    public PdfText(byte[] content)
    {
        _pdf = PdfDocument.Open(content);
        Pages = _pdf.GetPages().Select(Words).ToList();
    }

    public PdfDocument Document => _pdf;

    public IReadOnlyList<string> Pages { get; }

    public string All => string.Join("\n", Pages);

    public void Dispose() => _pdf.Dispose();

    private static string Words(Page page) => string.Join(" ", page.GetWords().Select(w => w.Text));
}
