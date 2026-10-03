using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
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
        Assert.Contains("x", value!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("This text is nested too deeply.", Assert.Single(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Oversized_text_is_not_parsed_and_is_rejected()
    {
        var raw = "<script>x</script>" + new string('a', RichTextFieldType.MaxLength);
        var value = _type.Normalize(System.Text.Json.Nodes.JsonValue.Create(raw), F.Def("richText"));
        Assert.Equal(raw, value!.GetValue<string>());
        Assert.Equal("This text is too long.", Assert.Single(_type.Validate(value, F.Def("richText"), F.P, FakeContext.Default)).Message);
    }
}
