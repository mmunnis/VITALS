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
}
