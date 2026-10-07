using System.Globalization;
using System.Text.RegularExpressions;
using PdfSharp.Drawing;
using Vitals.Core.Export;
using Vitals.Export.Pdf;

namespace Vitals.Export;

public enum PaperSize
{
    Letter,
    A4,
}

/// <summary>A logo for the running head: a PNG or JPEG image (sub-project 3 spec 7a: at most 1 MB, set in 3c).</summary>
public sealed record ExportLogo(byte[] Content, string ContentType);

/// <summary>
/// How HTML (and, from 3b, Word and PDF) exports look (sub-project 3 spec 3c): the organization, an optional logo, the
/// accent (the fill behind white text), the heading and body fonts from those VITALS ships, a footer line and the paper
/// size. <see cref="Default"/> is Direction A with no organization, on Letter paper. The Export theme page (3c) stores
/// one (<see cref="ThemeRules"/>), and every export is made with the stored one. Renderers never trust it: an accent
/// that isn't <c>#RRGGBB</c> or a font VITALS doesn't ship falls back to the default.
/// </summary>
public sealed partial record ExportTheme
{
    public const string DefaultAccent = ThemeRules.DefaultAccent;

    public static ExportTheme Default { get; } = new();

    public string? OrganizationName { get; init; }

    public ExportLogo? Logo { get; init; }

    public string Accent { get; init; } = DefaultAccent;

    public string HeadingFont { get; init; } = ExportFonts.BarlowCondensed;

    public string BodyFont { get; init; } = ExportFonts.PublicSans;

    public string? FooterLine { get; init; }

    public PaperSize Paper { get; init; } = PaperSize.Letter;

    /// <summary>The accent when it is a <c>#RRGGBB</c> colour, else the default.</summary>
    public string SafeAccent => HexColour().IsMatch(Accent ?? string.Empty) ? Accent!.ToUpperInvariant() : DefaultAccent;

    public string SafeHeadingFont => ExportFonts.Families.Contains(HeadingFont) ? HeadingFont : ExportFonts.BarlowCondensed;

    public string SafeBodyFont => ExportFonts.Families.Contains(BodyFont) ? BodyFont : ExportFonts.PublicSans;

    /// <summary>The organization, or "VITALS" when the theme names none.</summary>
    public string OrganizationText => string.IsNullOrWhiteSpace(OrganizationName) ? "VITALS" : OrganizationName.Trim();

    /// <summary>A PNG or JPEG logo, or null.</summary>
    public ExportLogo? SafeLogo => Logo is { Content.Length: > 0 } logo && logo.ContentType is "image/png" or "image/jpeg" ? logo : null;

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColour();
}

/// <summary>The fonts VITALS ships (the app's own, from @fontsource, under the SIL Open Font License 1.1).</summary>
public static class ExportFonts
{
    public const string BarlowCondensed = "Barlow Condensed";
    public const string PublicSans = "Public Sans";
    public const string MartianMono = "Martian Mono";

    /// <summary>The families a theme may choose for headings and body text.</summary>
    public static IReadOnlyList<string> Families => ThemeRules.Fonts;

    /// <summary>The fallbacks after each family, as the app's tokens have them.</summary>
    public static string Stack(string family) => family switch
    {
        BarlowCondensed => "\"Barlow Condensed\", \"Arial Narrow\", \"Roboto Condensed\", sans-serif",
        MartianMono => "\"Martian Mono\", ui-monospace, \"SF Mono\", Menlo, Consolas, monospace",
        _ => "\"Public Sans\", system-ui, -apple-system, \"Segoe UI\", Roboto, Arial, sans-serif",
    };
}

/// <summary>
/// What a logo needs beyond being a PNG or JPEG of at most 1 MB (sub-project 3 spec 7a): a picture that decodes, at most
/// <see cref="ThemeRules.MaxLogoSide"/> pixels a side, so no export or preview has to decode a huge or damaged one.
/// </summary>
public static class ExportLogos
{
    /// <summary>Why <paramref name="content"/> can't be the theme's logo, or null.</summary>
    public static string? Refusal(byte[] content, string contentType)
    {
        ArgumentNullException.ThrowIfNull(content);
        var unreadable = $"The logo can't be read as a {(contentType == "image/png" ? "PNG" : "JPEG")} picture. Save it again, about 600 px wide, and upload that.";
        if (ImageSize.Read(content, contentType) is not { } size)
        {
            return unreadable;
        }

        if (size.Width > ThemeRules.MaxLogoSide || size.Height > ThemeRules.MaxLogoSide)
        {
            return string.Create(CultureInfo.InvariantCulture, $"The logo is {size.Width:N0} × {size.Height:N0} pixels; it can be up to {ThemeRules.MaxLogoSide:N0} a side. Save a smaller copy, about 600 px wide, and upload that.");
        }

        // The whole picture must decode, as the PDF's running head will decode it (a damaged file is refused here, not
        // shown broken in every HTML and Word export).
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            lock (PdfFonts.Layout)
            {
                using var image = XImage.FromStream(stream);
                return image.PixelWidth == size.Width && image.PixelHeight == size.Height ? null : unreadable;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return unreadable;
        }
    }
}
