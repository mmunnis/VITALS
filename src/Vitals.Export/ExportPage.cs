namespace Vitals.Export;

/// <summary>
/// The printed page of Word and PDF exports, as the approved sample's print rules have it: the theme's paper (Letter or
/// A4), margins of 18 mm at the top, 16 mm at the sides and 20 mm at the bottom.
/// </summary>
internal static class ExportPage
{
    public const double TopMm = 18;

    public const double SideMm = 16;

    public const double BottomMm = 20;

    /// <summary>The paper's width and height in millimetres.</summary>
    public static (double Width, double Height) SizeMm(PaperSize paper) => paper == PaperSize.A4 ? (210, 297) : (215.9, 279.4);

    /// <summary>The width text runs across, in points.</summary>
    public static double TextWidthPt(PaperSize paper) => Points(SizeMm(paper).Width - (2 * SideMm));

    /// <summary>The height text runs down, in points.</summary>
    public static double TextHeightPt(PaperSize paper) => Points(SizeMm(paper).Height - TopMm - BottomMm);

    public static double Points(double mm) => mm * 72 / 25.4;
}
