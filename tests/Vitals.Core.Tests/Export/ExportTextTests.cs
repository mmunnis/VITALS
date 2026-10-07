using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>How exports write dates, numbers, sizes and expiry tags, and how neighbouring rows merge.</summary>
public class ExportTextTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);

    private static KeyValueBlock Row(string label, string text) => new([new KeyValueRow(label, [new ParagraphBlock([new TextRun(text)])])]);

    [Theory]
    [InlineData("2026-10-03", ExpirySeverity.Critical, 0)]
    [InlineData("2026-10-10", ExpirySeverity.Critical, 7)]
    [InlineData("2026-10-11", ExpirySeverity.Warning, 8)]
    [InlineData("2026-11-02", ExpirySeverity.Warning, 30)]
    [InlineData("2026-09-30", ExpirySeverity.Expired, 3)]
    public void Expiry_tags_are_red_within_7_days_or_past_and_amber_within_30(string expiresOn, ExpirySeverity severity, int days)
    {
        Assert.Equal(new ExpiryTag(severity, days), ExpiryTag.For(DateOnly.Parse(expiresOn), Today));
        Assert.Null(ExpiryTag.For(new DateOnly(2026, 11, 3), Today));
    }

    [Fact]
    public void Merge_joins_neighbouring_rows_into_one_block()
    {
        var merged = ExportValues.Merge([Row("A", "a"), Row("B", "b"), new ParagraphBlock([new TextRun("c")]), Row("D", "d")]);

        Assert.Equal(3, merged.Count);
        Assert.Equal(["A", "B"], Assert.IsType<KeyValueBlock>(merged[0]).Rows.Select(r => r.Label));
    }

    [Theory]
    [InlineData(900L, "900 bytes")]
    [InlineData(2039L, "2 KB")]
    [InlineData(188_416L, "184 KB")]
    [InlineData(1_258_291L, "1.2 MB")]
    [InlineData(26_214_400L, "25 MB")]
    public void Sizes_read_as_people_say_them(long bytes, string expected) => Assert.Equal(expected, ExportText.Size(bytes));

    [Fact]
    public void Times_are_written_in_utc_and_the_same_in_every_culture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            Assert.Equal("Oct 3, 2026 at 14:32 UTC", ExportText.Moment(new DateTime(2026, 10, 3, 14, 32, 0, DateTimeKind.Utc)));
            Assert.Equal("1,900", ExportText.Number(1900));
            Assert.Equal("-1,234.5", ExportText.Number(-1234.5m));
            Assert.Equal("-0.5", ExportText.Number(-0.5m));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("https://harbor.riverton.example", "https://harbor.riverton.example/")]
    [InlineData("mailto:dana@riverton.example", "mailto:dana@riverton.example")]
    [InlineData("http://user:pw@example.org", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("ftp://files.example.org", null)]
    [InlineData("/relative", null)]
    public void Only_web_and_mail_addresses_may_be_links(string href, string? expected) => Assert.Equal(expected, ExportValues.SafeHref(href));
}
