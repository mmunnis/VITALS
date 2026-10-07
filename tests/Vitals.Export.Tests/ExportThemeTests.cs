namespace Vitals.Export.Tests;

/// <summary>The theme's default, and how a theme that holds something unexpected is made safe.</summary>
public class ExportThemeTests
{
    [Fact]
    public void The_default_is_direction_a_on_letter_paper_with_no_organization()
    {
        var theme = ExportTheme.Default;

        Assert.Equal(("#111B27", "Barlow Condensed", "Public Sans", PaperSize.Letter, "VITALS"), (theme.SafeAccent, theme.SafeHeadingFont, theme.SafeBodyFont, theme.Paper, theme.OrganizationText));
    }

    [Theory]
    [InlineData("#1d4e89", "#1D4E89")]
    [InlineData("red", "#111B27")]
    [InlineData("#111B27; } body { display: none", "#111B27")]
    [InlineData("", "#111B27")]
    public void Only_a_hex_colour_is_an_accent(string accent, string expected) => Assert.Equal(expected, (ExportTheme.Default with { Accent = accent }).SafeAccent);

    [Fact]
    public void Fonts_and_logos_outside_what_vitals_ships_fall_back()
    {
        var theme = ExportTheme.Default with { HeadingFont = "Comic Sans\"; }", BodyFont = "Barlow Condensed", Logo = new ExportLogo([1, 2], "image/svg+xml") };

        Assert.Equal(("Barlow Condensed", "Barlow Condensed", null), (theme.SafeHeadingFont, theme.SafeBodyFont, theme.SafeLogo));
    }

    [Fact]
    public void A_theme_chooses_from_the_fonts_the_theme_rules_name() => Assert.Equal(Vitals.Core.Export.ThemeRules.Fonts, ExportFonts.Families);

    [Fact]
    public void A_logo_is_a_picture_that_decodes_at_most_2000_pixels_a_side()
    {
        var logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAALklEQVR42mMQd8gjCf2nMWAYddCogwbSQaTqJQYNLweNpqHRNDSahkYdNBwdBAAjEcbM4FA2JQAAAABJRU5ErkJggg==");
        byte[] wide = [.. logo[..16], 0, 0, 0x23, 0x28, 0, 0, 0, 0xC8, 8, 2, 0, 0, 0];
        var damaged = logo.ToArray();
        damaged[45] ^= 0xFF;

        Assert.Null(ExportLogos.Refusal(logo, "image/png"));
        Assert.Equal("The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that.", ExportLogos.Refusal(wide, "image/png"));
        Assert.Equal("The logo can't be read as a PNG picture. Save it again, about 600 px wide, and upload that.", ExportLogos.Refusal(damaged, "image/png"));
        Assert.Equal("The logo can't be read as a JPEG picture. Save it again, about 600 px wide, and upload that.", ExportLogos.Refusal(logo, "image/jpeg"));
    }
}
