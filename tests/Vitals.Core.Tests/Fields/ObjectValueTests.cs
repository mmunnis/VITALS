using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields;

public class ObjectValueTests
{
    private static readonly string[] Names = ["name", "note"];

    [Fact]
    public void Normalize_keeps_a_valid_incoming_id()
    {
        var id = Guid.NewGuid();
        var result = ObjectValue.Normalize(F.J($$"""{"id":"{{id}}","name":" Ann "}"""), Names)!.AsObject();
        Assert.Equal(id, ObjectValue.IdOf(result));
        Assert.Equal("Ann", result["name"]!.GetValue<string>());
    }

    [Fact]
    public void Normalize_assigns_an_id_when_missing()
    {
        var result = ObjectValue.Normalize(F.J("""{"name":"Ann"}"""), Names)!;
        Assert.NotNull(ObjectValue.IdOf(result));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"other":"x","extra":1}""")]
    [InlineData("""{"name":"   ","note":""}""")]
    public void Normalize_returns_null_when_nothing_meaningful_remains(string json)
    {
        Assert.Null(ObjectValue.Normalize(F.J(json), Names));
    }

    [Fact]
    public void Normalize_keeps_wrong_typed_known_properties_so_validation_can_report_them()
    {
        var result = ObjectValue.Normalize(F.J("""{"name":5}"""), Names)!.AsObject();
        Assert.Equal(5, result["name"]!.GetValue<int>());

        var error = Assert.Single(ObjectValue.WrongTypeErrors(result, Names, F.P));
        Assert.Equal("values.f.name", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void WrongTypeErrors_ignores_missing_and_text_properties()
    {
        Assert.Empty(ObjectValue.WrongTypeErrors(F.Obj("""{"name":"x"}"""), Names, F.P));
    }

    [Fact]
    public void Normalize_counts_copy_other_content_only_when_it_reports_content()
    {
        var withContent = ObjectValue.Normalize(
            F.J("""{"count":3}"""),
            Names,
            (source, result) =>
            {
                result["count"] = source["count"]!.DeepClone();
                return true;
            })!.AsObject();
        Assert.Equal(3, withContent["count"]!.GetValue<int>());

        Assert.Null(ObjectValue.Normalize(F.J("""{"count":3}"""), Names, (_, _) => false));
    }

    [Fact]
    public void Normalize_returns_a_clone_of_non_object_input()
    {
        var input = F.J("\"just text\"")!;
        var result = ObjectValue.Normalize(input, Names)!;
        Assert.Equal("just text", result.GetValue<string>());
        Assert.NotSame(input, result);
        Assert.Null(ObjectValue.Normalize(null, Names));
    }

    [Fact]
    public void IdOf_reads_a_guid_id_only()
    {
        var id = Guid.NewGuid();
        Assert.Equal(id, ObjectValue.IdOf(F.J($$"""{"id":"{{id}}"}""")));
        Assert.Null(ObjectValue.IdOf(F.J("""{"id":"nope"}""")));
        Assert.Null(ObjectValue.IdOf(F.J("""{"name":"x"}""")));
        Assert.Null(ObjectValue.IdOf(F.J("\"x\"")));
    }

    [Fact]
    public void Short_skips_blank_and_missing_properties()
    {
        var value = F.J("""{"name":"Ann","note":"","other":"x"}""");
        var texts = ObjectValue.Short(value, "name", "note", "missing").ToList();
        var text = Assert.Single(texts);
        Assert.Equal("Ann", text.Text);
        Assert.Equal(SearchWeight.Short, text.Weight);
    }
}
