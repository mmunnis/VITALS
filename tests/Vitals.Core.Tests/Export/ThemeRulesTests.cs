using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>What an export theme may hold (sub-project 3 spec 3c and 7a).</summary>
public class ThemeRulesTests
{
    [Theory]
    [InlineData("#111B27", "17.3:1")]
    [InlineData("#17406e", "10.5:1")]
    [InlineData("#1D4E89", "8.3:1")]
    [InlineData("#1F7A5A", "5.2:1")]
    [InlineData("#767676", "4.5:1")]
    [InlineData("#777777", "4.4:1")]
    [InlineData("#F2A900", "2.0:1")]
    [InlineData("#FFFFFF", "1.0:1")]
    [InlineData("#000000", "21.0:1")]
    public void The_contrast_of_white_text_is_wcags_rounded_down(string accent, string text) =>
        Assert.Equal(text, ThemeRules.RatioText(ThemeRules.ContrastWithWhite(accent)!.Value));

    [Theory]
    [InlineData("#767676", true)]
    [InlineData("#777777", false)]
    [InlineData("#F2A900", false)]
    public void White_text_needs_4_5_to_1(string accent, bool readable) =>
        Assert.Equal(readable, ThemeRules.ContrastWithWhite(accent) >= ThemeRules.MinContrast);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("111B27")]
    [InlineData("#111B2")]
    [InlineData("#111B27 ")]
    [InlineData("#GGGGGG")]
    [InlineData("red")]
    [InlineData("#111B27; } body { display: none")]
    public void Only_hash_and_six_hex_digits_is_a_colour(string? value)
    {
        Assert.False(ThemeRules.IsColour(value));
        Assert.Null(ThemeRules.ContrastWithWhite(value));
    }

    [Fact]
    public void The_fonts_papers_and_logo_types_are_the_shipped_ones()
    {
        Assert.Equal(["Barlow Condensed", "Public Sans"], ThemeRules.Fonts);
        Assert.Equal(["letter", "a4"], ThemeRules.Papers);
        Assert.Equal(["png", "jpg", "jpeg"], ThemeRules.LogoExtensions);
        Assert.Equal((80, 120, 1024 * 1024L, 2000), (ThemeRules.MaxOrganizationLength, ThemeRules.MaxFooterLength, ThemeRules.MaxLogoBytes, ThemeRules.MaxLogoSide));
    }

    [Theory]
    [InlineData("Riverton County IT · Internal use", true)]
    [InlineData("Ríverton Ñ 🏛 IT", true)]
    [InlineData("Two\nlines", false)]
    [InlineData("A tab\there", false)]
    [InlineData("Line\u2028separator", false)]
    [InlineData("Paragraph\u2029separator", false)]
    [InlineData("Riverton \u202Eti ytnuoC", false)]
    [InlineData("Zero\u200Bwidth", false)]
    [InlineData("Non\uFFFEcharacter", false)]
    public void A_theme_line_is_one_line_of_visible_text(string text, bool oneLine) => Assert.Equal(oneLine, ThemeRules.IsOneLine(text));

    [Fact]
    public void Half_a_surrogate_pair_is_not_text() => Assert.False(ThemeRules.IsOneLine("Half " + '\uD83C' + " pair"));
}
