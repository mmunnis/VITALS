using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.RichText;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class RichTextFieldTypeTests
{
    private readonly RichTextFieldType _type = new();

    [Fact]
    public void Normalize_sanitizes()
    {
        var value = _type.Normalize(F.J("\"<p onclick=\\\"x()\\\">Hi</p>\""), F.Def("richText"));
        Assert.Equal("<p>Hi</p>", value!.GetValue<string>());
    }

    [Fact]
    public void Empty_markup_is_no_value()
    {
        Assert.Null(_type.Normalize(F.J("\"<p> </p>\""), F.Def("richText")));
    }

    [Fact]
    public void Search_text_is_plain_and_long()
    {
        var text = Assert.Single(_type.GetSearchText(F.J("\"<p>Northwind hosts the application.</p>\""), F.Def("richText")));
        Assert.Equal(new SearchText("Northwind hosts the application.", SearchWeight.Long), text);
    }

    [Fact]
    public void Non_text_is_rejected()
    {
        Assert.Equal("Expected formatted text.", Assert.Single(_type.Validate(F.J("5"), F.Def("richText"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Very_deep_nesting_normalizes_without_overflowing_and_is_rejected_as_too_deep()
    {
        var html = string.Concat(Enumerable.Repeat("<em>", 20_000)) + "x";
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(html), F.Def("richText"));
        Assert.IsType<System.Text.Json.Nodes.JsonObject>(value);
        Assert.Equal("This text is nested too deeply.", Assert.Single(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Oversized_text_is_not_parsed_and_is_rejected()
    {
        var raw = "<script>x</script>" + new string('a', RichTextFieldType.MaxLength);
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(raw), F.Def("richText"));
        Assert.IsType<System.Text.Json.Nodes.JsonObject>(value);
        Assert.Equal("This text is too long.", Assert.Single(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Deeply_nested_divs_are_rejected_quickly()
    {
        var html = string.Concat(Enumerable.Repeat("<div>", 39_000)) + "x";
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(html), F.Def("richText"));
        var errors = _type.Validate(value, F.Def("richText"), F.P, FakeContext.Default).ToList();
        stopwatch.Stop();
        Assert.True(stopwatch.ElapsedMilliseconds < 5000, $"took {stopwatch.ElapsedMilliseconds} ms");
        Assert.IsType<System.Text.Json.Nodes.JsonObject>(value);
        Assert.Equal("This text is nested too deeply.", Assert.Single(errors).Message);
    }

    [Fact]
    public void A_realistic_nested_document_is_accepted_unchanged()
    {
        var list = string.Concat(Enumerable.Repeat("<ul><li>item", 10)) + string.Concat(Enumerable.Repeat("</li></ul>", 10));
        var html = $"<table><tbody><tr><td>{list}</td></tr></tbody></table>";
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(html), F.Def("richText"));
        Assert.Equal(html, value!.GetValue<string>());
        Assert.Empty(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default));
    }

    [Fact]
    public void Unclosed_paragraphs_are_not_treated_as_nesting()
    {
        var html = string.Concat(Enumerable.Repeat("<p>a", 5_000));
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(html), F.Def("richText"));
        Assert.Empty(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default));
    }

    [Theory]
    [InlineData("", "<div><style></div></style>", "")]
    [InlineData("<!-->", "<div>", "")]
    [InlineData("<!--->", "<div>", "")]
    [InlineData("<div a\">", "<div>", "<div a\">")]
    [InlineData("<div t=x'y>", "<div>", "")]
    [InlineData("", "<div/>", "")]
    [InlineData("", "<em/>", "")]
    [InlineData("", "<div a=/>", "")]
    [InlineData("", "<div></x>", "")]
    [InlineData("", "<div></span>", "")]
    [InlineData("", "<div><title></div></title>", "")]
    [InlineData("", "<div><textarea></div></textarea>", "")]
    public void Crafted_payloads_that_evade_the_scanner_are_still_rejected_within_budget(string prefix, string unit, string suffix)
    {
        // A short budget keeps the theory fast; the default budget is covered by one separate test below.
        var original = RichTextSanitizer.ParseBudget;
        try
        {
            RichTextSanitizer.ParseBudget = TimeSpan.FromMilliseconds(200);
            AssertCraftedPayloadIsRejectedQuickly(prefix, unit, suffix);
        }
        finally
        {
            RichTextSanitizer.ParseBudget = original;
        }
    }

    [Fact]
    public void A_crafted_payload_is_rejected_within_the_default_budget()
    {
        AssertCraftedPayloadIsRejectedQuickly("", "<div></x>", "");
    }

    private void AssertCraftedPayloadIsRejectedQuickly(string prefix, string unit, string suffix)
    {
        var html = prefix + string.Concat(Enumerable.Repeat(unit, (190_000 - prefix.Length - suffix.Length) / unit.Length)) + suffix;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(html), F.Def("richText"));
        var errors = _type.Validate(value, F.Def("richText"), F.P, FakeContext.Default).ToList();
        stopwatch.Stop();
        Assert.True(stopwatch.ElapsedMilliseconds < 5000, $"took {stopwatch.ElapsedMilliseconds} ms");
        Assert.IsType<System.Text.Json.Nodes.JsonObject>(value);
        Assert.Contains(Assert.Single(errors).Message, new[] { "This text is nested too deeply.", "This text is too complex to process." });
    }

    [Fact]
    public void A_parse_that_exceeds_the_time_budget_is_rejected_as_too_complex()
    {
        var html = string.Concat(Enumerable.Repeat("<p>Row <strong>text</strong> here</p>", 4_000));
        var original = RichTextSanitizer.ParseBudget;
        try
        {
            RichTextSanitizer.ParseBudget = TimeSpan.Zero;
            var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(html), F.Def("richText"));
            Assert.IsType<System.Text.Json.Nodes.JsonObject>(value);
            Assert.Equal("This text is too complex to process.", Assert.Single(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default)).Message);
        }
        finally
        {
            RichTextSanitizer.ParseBudget = original;
        }
    }

    [Fact]
    public void Non_ascii_text_survives_unchanged()
    {
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create("<p>Caf\u00e9 \u2713 \u65e5\u672c\U0001F600</p>"), F.Def("richText"));
        Assert.Equal("<p>Caf\u00e9 \u2713 \u65e5\u672c\U0001F600</p>", value!.GetValue<string>());
    }
}
