using System.Globalization;
using System.Text;
using Vitals.Core.Export;

namespace Vitals.Export.Html;

/// <summary>
/// The stylesheet an HTML export carries: the embedded fonts as <c>@font-face</c> rules with <c>data:</c> URIs, the
/// export theme stylesheet (<c>export.css</c>, from the approved sample), the theme's values, and the <c>@page</c> rules
/// written for this export (its name, the organization, the date and the footer line in the page margins). Text that
/// goes into a CSS string is escaped, so nothing in a record or a theme can end the string or the style element.
/// </summary>
internal static class HtmlStyles
{
    private const string SheetResource = "Vitals.Export.Html.export.css";

    private const string OnCallResource = "Vitals.Export.Html.on-call.css";

    private static readonly Lazy<string> StaticSheet = new(() => Resource(SheetResource));

    private static readonly Lazy<string> OnCallSheet = new(() => Resource(OnCallResource));

    /// <summary>The fonts VITALS ships, each family's weights as the app's tokens use them.</summary>
    private static readonly (string Family, int Weight, string File)[] Faces =
    [
        (ExportFonts.BarlowCondensed, 500, "barlow-condensed-latin-500-normal.woff2"),
        (ExportFonts.BarlowCondensed, 600, "barlow-condensed-latin-600-normal.woff2"),
        (ExportFonts.BarlowCondensed, 700, "barlow-condensed-latin-700-normal.woff2"),
        (ExportFonts.MartianMono, 400, "martian-mono-latin-400-normal.woff2"),
        (ExportFonts.MartianMono, 500, "martian-mono-latin-500-normal.woff2"),
        (ExportFonts.PublicSans, 400, "public-sans-latin-400-normal.woff2"),
        (ExportFonts.PublicSans, 500, "public-sans-latin-500-normal.woff2"),
        (ExportFonts.PublicSans, 600, "public-sans-latin-600-normal.woff2"),
        (ExportFonts.PublicSans, 700, "public-sans-latin-700-normal.woff2"),
    ];

    private static readonly Lazy<Dictionary<string, string>> FontData = new(() =>
        Faces.ToDictionary(f => f.File, f => Convert.ToBase64String(Bytes($"Vitals.Export.Fonts.{f.File}"))));

    public static string Sheet(ExportDocument document, ExportTheme theme)
    {
        var css = Fonts(theme);
        css.Append(StaticSheet.Value.TrimEnd()).Append("\n\n/* The theme */\n").Append(ThemeRule(theme));
        css.Append(Pages(document, theme));
        return css.ToString();
    }

    /// <summary>
    /// The on-call summary's stylesheet (sub-project 3c): the fonts, the export's stylesheet and the on-call one
    /// (<c>on-call.css</c>), the theme's values, and one page whose margins hold who exported it and "Check VITALS for
    /// anything newer".
    /// </summary>
    public static string OnCall(string footer, ExportTheme theme)
    {
        var head = $"\"{theme.SafeHeadingFont}\", \"Arial Narrow\", sans-serif";
        var css = Fonts(theme);
        css.Append(StaticSheet.Value.TrimEnd()).Append("\n\n").Append(OnCallSheet.Value.TrimEnd()).Append("\n\n/* The theme */\n").Append(ThemeRule(theme));
        css.Append("\n/* The page, written for this summary */\n")
            .Append($"@page {{\n  size: {(theme.Paper == PaperSize.A4 ? "A4" : "letter")};\n  margin: 10mm 13mm 13mm;\n")
            .Append($"  @bottom-left {{ content: {Quote(footer)}; font: 400 7.5pt \"{theme.SafeBodyFont}\", Arial, sans-serif; color: #5A6675; vertical-align: top; padding-top: 2mm; }}\n")
            .Append($"  @bottom-right {{ content: \"Check VITALS for anything newer\"; font: 600 7.5pt {head}; letter-spacing: 0.1em; text-transform: uppercase; color: #111B27; vertical-align: top; padding-top: 2mm; }}\n")
            .Append("}\n");
        return css.ToString();
    }

    /// <summary>The <c>@font-face</c> rules of the theme's fonts and Martian Mono, each a <c>data:</c> URI.</summary>
    private static StringBuilder Fonts(ExportTheme theme)
    {
        var families = new HashSet<string> { theme.SafeHeadingFont, theme.SafeBodyFont, ExportFonts.MartianMono };
        var css = new StringBuilder();
        foreach (var face in Faces.Where(f => families.Contains(f.Family)))
        {
            css.Append(CultureInfo.InvariantCulture, $"@font-face {{ font-family: \"{face.Family}\"; font-style: normal; font-weight: {face.Weight}; font-display: swap; src: url(data:font/woff2;base64,{FontData.Value[face.File]}) format(\"woff2\"); }}\n");
        }

        return css;
    }

    /// <summary>The theme's values: the accent (white text on it) and the heading and body fonts.</summary>
    private static string ThemeRule(ExportTheme theme) =>
        string.Create(CultureInfo.InvariantCulture, $".doc {{ --d-accent: {theme.SafeAccent}; --d-on-accent: #FFFFFF; --d-f-head: {ExportFonts.Stack(theme.SafeHeadingFont)}; --d-f-body: {ExportFonts.Stack(theme.SafeBodyFont)}; }}\n");

    /// <summary>The page margin boxes: from page 2 the record and the organization; on every page the export and page x of y.</summary>
    private static string Pages(ExportDocument document, ExportTheme theme)
    {
        var head = $"\"{theme.SafeHeadingFont}\", \"Arial Narrow\", sans-serif";
        var footer = ExportWording.PageFooter(document, theme);
        var size = theme.Paper == PaperSize.A4 ? "A4" : "letter";
        return "\n/* Pages, written for this export */\n"
            + $"@page {{\n  size: {size};\n  margin: 18mm 16mm 20mm;\n"
            + $"  @top-left {{ content: {Quote($"{document.Title.Name} · {document.Title.KindText}")}; font: 600 8pt {head}; letter-spacing: 0.12em; text-transform: uppercase; color: #5A6675; vertical-align: bottom; padding-bottom: 3mm; }}\n"
            + $"  @top-right {{ content: {Quote(theme.OrganizationText)}; font: 600 8pt {head}; letter-spacing: 0.12em; text-transform: uppercase; color: #111B27; vertical-align: bottom; padding-bottom: 3mm; }}\n"
            + $"  @bottom-left {{ content: {Quote(footer)}; font: 400 7.5pt \"{theme.SafeBodyFont}\", Arial, sans-serif; color: #5A6675; vertical-align: top; padding-top: 3mm; }}\n"
            + "  @bottom-right { content: \"Page \" counter(page) \" of \" counter(pages); font: 500 7.5pt \"Martian Mono\", Consolas, monospace; color: #111B27; vertical-align: top; padding-top: 3mm; }\n"
            + "}\n"
            + "@page :first {\n  @top-left { content: none; }\n  @top-right { content: none; }\n}\n"
            + $"@page sensitive {{\n  @top-center {{ content: \"▲  Contains sensitive fields (metadata only)\"; font: 700 7.5pt {head}; letter-spacing: 0.1em; text-transform: uppercase; color: #111B27; vertical-align: bottom; padding-bottom: 2.5mm; border-bottom: 1mm solid #F2A900; width: 62mm; }}\n}}\n";
    }

    /// <summary>
    /// A CSS string holding <paramref name="text"/> exactly: quotes, backslashes, angle brackets, ampersands and control
    /// characters are written as escapes, so the string can't end early and no <c>&lt;/style&gt;</c> can appear.
    /// </summary>
    internal static string Quote(string text)
    {
        var css = new StringBuilder("\"");
        foreach (var c in text)
        {
            if (c is '"' or '\\' or '<' or '>' or '&' or '\'' || char.IsControl(c))
            {
                css.Append('\\').Append(((int)c).ToString("X", CultureInfo.InvariantCulture)).Append(' ');
            }
            else
            {
                css.Append(c);
            }
        }

        return css.Append('"').ToString();
    }

    private static string Resource(string name)
    {
        using var reader = new StreamReader(new MemoryStream(Bytes(name)), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Bytes(string name)
    {
        using var stream = typeof(HtmlStyles).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing from the Vitals.Export assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
