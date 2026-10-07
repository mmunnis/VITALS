using System.Globalization;
using System.Text.RegularExpressions;

namespace Vitals.Core.Export;

/// <summary>
/// What an export theme may hold (sub-project 3 spec 3c and 7a): an organization name and a footer line of one line each,
/// an accent that white text is readable on (WCAG 2.2 AA, 4.5:1 or more), heading and body fonts from those VITALS ships,
/// Letter or A4 paper, and a PNG or JPEG logo of at most 1 MB. The API and the Export theme page check the same rules.
/// </summary>
public static partial class ThemeRules
{
    public const int MaxOrganizationLength = 80;

    public const int MaxFooterLength = 120;

    /// <summary>The contrast white text needs on the accent (WCAG 2.2 AA for normal text).</summary>
    public const double MinContrast = 4.5;

    public const long MaxLogoBytes = 1024 * 1024;

    /// <summary>
    /// A logo wider or taller than this many pixels is refused: it is printed about 7 mm high, and a larger one would only
    /// cost memory wherever it is decoded (16 MB at most).
    /// </summary>
    public const int MaxLogoSide = 2000;

    public const string DefaultAccent = "#111B27";

    public const string BarlowCondensed = "Barlow Condensed";

    public const string PublicSans = "Public Sans";

    public const string Letter = "letter";

    public const string A4 = "a4";

    /// <summary>The families a theme may choose for headings and body text.</summary>
    public static IReadOnlyList<string> Fonts { get; } = [BarlowCondensed, PublicSans];

    /// <summary>The paper sizes, as the API names them.</summary>
    public static IReadOnlyList<string> Papers { get; } = [Letter, A4];

    /// <summary>The logo's file types: PNG and JPEG (SVG is never embedded).</summary>
    public static IReadOnlyList<string> LogoExtensions { get; } = ["png", "jpg", "jpeg"];

    /// <summary>True for <c>#RRGGBB</c>.</summary>
    public static bool IsColour(string? value) => value is not null && HexColour().IsMatch(value);

    /// <summary>The contrast of white text on <paramref name="hex"/> (from 1 to 21), or null when it isn't <c>#RRGGBB</c>.</summary>
    public static double? ContrastWithWhite(string? hex)
    {
        if (!IsColour(hex))
        {
            return null;
        }

        static double Channel(string hex, int at)
        {
            var c = int.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        var luminance = (0.2126 * Channel(hex!, 1)) + (0.7152 * Channel(hex!, 3)) + (0.0722 * Channel(hex!, 5));
        return 1.05 / (luminance + 0.05);
    }

    /// <summary>"17.3:1": the ratio as the Export theme page shows it, rounded down so a ratio just short of 4.5 never reads "4.5:1".</summary>
    public static string RatioText(double ratio) => (Math.Floor(ratio * 10) / 10).ToString("0.0", CultureInfo.InvariantCulture) + ":1";

    /// <summary>
    /// A line of text a theme may hold: no control characters or line and paragraph separators, and nothing that is
    /// invisible or changes what the reader sees (format characters such as bidirectional overrides and zero-width
    /// spaces, noncharacters, unpaired surrogates).
    /// </summary>
    public static bool IsOneLine(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
                continue;
            }

            if (char.IsSurrogate(c) || c is '\uFFFE' or '\uFFFF'
                || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColour();
}
