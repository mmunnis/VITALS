namespace Vitals.Export.Tests;

/// <summary>Safe download names (sub-project 3 spec 5).</summary>
public class ExportFileNamesTests
{
    private static readonly DateOnly Day = new(2026, 10, 6);

    [Theory]
    [InlineData("Harbor HR", "Harbor-HR-2026-10-06.html")]
    [InlineData("SQLCLUS01", "SQLCLUS01-2026-10-06.html")]
    [InlineData("  Payroll / export: feed?  ", "Payroll-export-feed-2026-10-06.html")]
    [InlineData("Café Système", "Cafe-Systeme-2026-10-06.html")]
    [InlineData("../../etc/passwd", "etc-passwd-2026-10-06.html")]
    [InlineData("<script>alert(1)</script>", "script-alert-1-script-2026-10-06.html")]
    [InlineData("\"quoted\"\r\nname", "quoted-name-2026-10-06.html")]
    [InlineData("日本語", "export-2026-10-06.html")]
    [InlineData("", "export-2026-10-06.html")]
    public void Names_keep_letters_and_digits_only(string name, string expected) => Assert.Equal(expected, ExportFileNames.For(name, Day, "html"));

    [Fact]
    public void Long_names_are_cut_at_80_characters()
    {
        var name = ExportFileNames.For(new string('a', 200), Day, "md");

        Assert.Equal(80 + "-2026-10-06.md".Length, name.Length);
    }
}
