using System.Security.Cryptography;
using Vitals.Export.Pdf;

namespace Vitals.Export.Tests;

/// <summary>The TrueType fonts PDF exports embed (sub-project 3 spec 8): the files as they came from upstream, and how families resolve.</summary>
public class PdfFontsTests
{
    [Fact]
    public void Every_face_is_the_upstream_truetype_file()
    {
        Assert.Equal(8, PdfFonts.Files.Count);
        foreach (var (face, sha256) in PdfFonts.Files)
        {
            var bytes = PdfFonts.Read(face);
            Assert.Equal([0, 1, 0, 0], bytes[..4]);
            Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }
    }

    [Theory]
    [InlineData("Barlow Condensed", false, "BarlowCondensed-Medium")]
    [InlineData("Barlow Condensed", true, "BarlowCondensed-Bold")]
    [InlineData("Barlow Condensed SemiBold", false, "BarlowCondensed-SemiBold")]
    [InlineData("Public Sans", false, "PublicSans-Regular")]
    [InlineData("Public Sans SemiBold", false, "PublicSans-SemiBold")]
    [InlineData("Public Sans", true, "PublicSans-Bold")]
    [InlineData("Martian Mono", false, "MartianMono-StdRg")]
    [InlineData("Martian Mono SemiBold", false, "MartianMono-StdMd")]
    [InlineData("Arial", false, "PublicSans-Regular")]
    [InlineData("Courier New", true, "PublicSans-Bold")]
    public void Families_resolve_to_the_faces_vitals_ships(string family, bool bold, string face)
    {
        var resolved = PdfFonts.Instance.ResolveTypeface(family, bold, italic: false)!;

        Assert.Equal(face, resolved.FaceName);
        Assert.NotNull(PdfFonts.Instance.GetFont(resolved.FaceName));
    }

    [Theory]
    [InlineData("PublicSans-Regular", 565, "é’", "→ЖΩ✓😀")]
    [InlineData("BarlowCondensed-Bold", 526, "é’Ω", "→Жα✓")]
    [InlineData("MartianMono-StdRg", 638, "é’→Ж✓", "Ωα😀")]
    public void Each_face_knows_the_characters_it_can_draw(string face, int count, string drawn, string missing)
    {
        Assert.Equal(count, PdfFonts.CodePoints(PdfFonts.Read(face)).Count);
        Assert.All(drawn.EnumerateRunes(), rune => Assert.True(PdfFonts.Covers(face, rune.Value), rune.ToString()));
        Assert.All(missing.EnumerateRunes(), rune => Assert.False(PdfFonts.Covers(face, rune.Value), rune.ToString()));
    }

    [Fact]
    public void Italics_are_slanted_and_unknown_faces_have_no_file()
    {
        Assert.True(PdfFonts.Instance.ResolveTypeface("Public Sans", false, italic: true)!.MustSimulateItalic);
        Assert.Null(PdfFonts.Instance.GetFont("../../etc/passwd"));
    }
}
