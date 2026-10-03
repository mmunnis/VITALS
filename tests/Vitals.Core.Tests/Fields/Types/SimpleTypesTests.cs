using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class TextFieldTypeTests
{
    private readonly TextFieldType _type = new();

    [Fact]
    public void Normalize_trims_and_drops_blank_text()
    {
        Assert.Equal("hi", _type.Normalize(F.J("\"  hi  \""), F.Def("text"))!.GetValue<string>());
        Assert.Null(_type.Normalize(F.J("\"   \""), F.Def("text")));
    }

    [Fact]
    public void Validate_rejects_non_text()
    {
        var error = Assert.Single(_type.Validate(F.J("5"), F.Def("text"), F.P, FakeContext.Default));
        Assert.Equal("values.f", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Validate_enforces_max_length()
    {
        var def = F.Def("text", """{"maxLength":5}""");
        var error = Assert.Single(_type.Validate(F.J("\"toolong\""), def, F.P, FakeContext.Default));
        Assert.Equal("Must be 5 characters or fewer.", error.Message);
    }

    [Fact]
    public void HasValue_is_false_for_missing_text()
    {
        Assert.False(_type.HasValue(null, F.Def("text")));
        Assert.True(_type.HasValue(F.J("\"x\""), F.Def("text")));
    }

    [Fact]
    public void Search_weight_depends_on_length()
    {
        Assert.Equal(SearchWeight.Short, Assert.Single(_type.GetSearchText(F.J("\"short\""), F.Def("text"))).Weight);
        var longText = JsonValue.Create(new string('x', 201));
        Assert.Equal(SearchWeight.Long, Assert.Single(_type.GetSearchText(longText, F.Def("text"))).Weight);
    }

    [Fact]
    public void Settings_are_validated()
    {
        var path = FieldPath.Root("settings");
        Assert.Single(_type.ValidateSettings(F.Obj("""{"maxLength":0}"""), path));
        Assert.Empty(_type.ValidateSettings(F.Obj("""{"maxLength":10,"multiline":true}"""), path));
    }

    [Fact]
    public void Unknown_settings_are_reported_by_name()
    {
        var error = Assert.Single(_type.ValidateSettings(F.Obj("""{"bogus":1}"""), FieldPath.Root("settings")));
        Assert.Equal("settings.bogus", error.Path);
        Assert.Equal("Unknown setting 'bogus'.", error.Message);
    }

    [Theory]
    [InlineData("""{"maxLength":true}""")]
    [InlineData("""{"maxLength":"nope"}""")]
    [InlineData("""{"maxLength":"5"}""")]
    public void Wrongly_typed_settings_are_reported_by_name(string json)
    {
        var error = Assert.Single(_type.ValidateSettings(F.Obj(json), FieldPath.Root("settings")));
        Assert.Equal("settings.maxLength", error.Path);
        Assert.Equal("This setting has the wrong type.", error.Message);
    }

    [Fact]
    public void Max_length_is_capped()
    {
        var error = Assert.Single(_type.ValidateSettings(F.Obj("""{"maxLength":4001}"""), FieldPath.Root("settings")));
        Assert.Equal("settings.maxLength", error.Path);
        Assert.Equal("Must be at most 4000.", error.Message);
        Assert.Empty(_type.ValidateSettings(F.Obj("""{"maxLength":4000}"""), FieldPath.Root("settings")));
    }
}

public class NumberFieldTypeTests
{
    private readonly NumberFieldType _type = new();

    [Fact]
    public void Validate_rejects_text()
    {
        Assert.Equal("Expected a number.", Assert.Single(_type.Validate(F.J("\"5\""), F.Def("number"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Validate_enforces_limits()
    {
        var def = F.Def("number", """{"min":1,"max":10}""");
        Assert.Equal("Must be at least 1.", Assert.Single(_type.Validate(F.J("0"), def, F.P, FakeContext.Default)).Message);
        Assert.Equal("Must be at most 10.", Assert.Single(_type.Validate(F.J("11"), def, F.P, FakeContext.Default)).Message);
        Assert.Empty(_type.Validate(F.J("5.5"), def, F.P, FakeContext.Default));
    }

    [Fact]
    public void Settings_min_cannot_exceed_max()
    {
        Assert.Single(_type.ValidateSettings(F.Obj("""{"min":5,"max":1}"""), FieldPath.Root("settings")));
    }

    [Fact]
    public void HasValue_only_for_numbers()
    {
        Assert.True(_type.HasValue(F.J("0"), F.Def("number")));
        Assert.False(_type.HasValue(F.J("\"0\""), F.Def("number")));
    }
}

public class DateFieldTypeTests
{
    private readonly DateFieldType _type = new();

    [Fact]
    public void Validate_requires_iso_dates()
    {
        Assert.Empty(_type.Validate(F.J("\"2026-10-15\""), F.Def("date"), F.P, FakeContext.Default));
        Assert.Equal(Validators.DateMessage, Assert.Single(_type.Validate(F.J("\"10/15/2026\""), F.Def("date"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void Watched_dates_only_when_the_field_is_watched()
    {
        var watched = F.Def("date", """{"watch":true}""", key: "renewalDate", label: "Renewal date");
        var date = Assert.Single(_type.GetWatchedDates(F.J("\"2027-06-30\""), watched));
        Assert.Equal(new WatchedDate("renewalDate", null, WatchKind.Date, "Renewal date", new DateOnly(2027, 6, 30)), date);
        Assert.Empty(_type.GetWatchedDates(F.J("\"2027-06-30\""), F.Def("date")));
    }
}

public class CheckboxFieldTypeTests
{
    private readonly CheckboxFieldType _type = new();

    [Fact]
    public void Validate_requires_a_boolean()
    {
        Assert.Empty(_type.Validate(F.J("true"), F.Def("checkbox"), F.P, FakeContext.Default));
        Assert.Equal("Expected true or false.", Assert.Single(_type.Validate(F.J("\"yes\""), F.Def("checkbox"), F.P, FakeContext.Default)).Message);
    }

    [Fact]
    public void False_counts_as_a_value()
    {
        Assert.True(_type.HasValue(F.J("false"), F.Def("checkbox")));
    }
}
