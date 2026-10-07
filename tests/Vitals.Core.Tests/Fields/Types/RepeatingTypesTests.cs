using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class ListFieldTypeTests
{
    private readonly IFieldType _type = F.Registry.Get("list");
    private readonly FieldDefinition _servers = F.Def("list", """{"itemType":"server"}""", key: "environments");

    [Fact]
    public void A_lists_items_come_one_by_one_with_their_type_and_definition()
    {
        var list = Assert.IsType<ListFieldType>(_type);
        var value = _type.Normalize(F.J("""[{"host":"hrapp01"},{"host":"hrdb01"}]"""), _servers);

        var items = list.ItemsOf(value, _servers).ToList();

        Assert.Equal(["hrapp01", "hrdb01"], items.Select(i => i.Value!["host"]!.GetValue<string>()));
        Assert.All(items, i => Assert.Equal(("server", "server", "environments"), (i.Type.Key, i.Definition.Type, i.Definition.Key)));
        Assert.Empty(list.ItemsOf(F.J("\"not a list\""), _servers));
        Assert.Empty(list.ItemsOf(value, F.Def("list", """{"itemType":"hologram"}""")));
    }

    [Fact]
    public void Items_are_normalized_and_empty_items_dropped()
    {
        var value = Assert.IsType<JsonArray>(_type.Normalize(F.J("""[{"host":"hrapp-p01"},{}]"""), _servers));
        var item = Assert.IsType<JsonObject>(Assert.Single(value));
        Assert.True(item.ContainsKey("id"));
    }

    [Fact]
    public void Item_errors_use_the_item_id()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","host":"hrapp-p01","ips":["10.20.4.311"]}]"""), _servers);
        var error = Assert.Single(_type.Validate(value, _servers, FieldPath.ForValue("environments"), FakeContext.Default));
        Assert.Equal($"values.environments[{id}].ips[0]", error.Path);
    }

    [Fact]
    public void Duplicate_item_ids_are_rejected()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","host":"a"},{"id":"{{id}}","host":"b"}]"""), _servers);
        Assert.Contains(_type.Validate(value, _servers, F.P, FakeContext.Default), e => e.Message == "Two items share the same id.");
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"itemType":"hologram"}""")]
    [InlineData("""{"itemType":"list"}""")]
    [InlineData("""{"itemType":"table"}""")]
    public void Invalid_item_types_are_rejected(string settings)
    {
        Assert.NotEmpty(_type.ValidateSettings(F.Obj(settings), FieldPath.Root("settings")));
    }

    [Fact]
    public void An_item_type_this_build_does_not_know_keeps_the_value_and_blocks_nothing()
    {
        var registry = new FieldTypeRegistry();
        registry.Add(new TextFieldType());
        var type = new ListFieldType(registry);
        var definition = F.Def("list", """{"itemType":"hologram"}""", key: "holograms");
        var input = F.J("""[{"id":"a1","anything":"kept"}]""");

        var normalized = type.Normalize(input, definition);

        Assert.Equal(input!.ToJsonString(), normalized!.ToJsonString());
        Assert.NotSame(input, normalized);
        Assert.Empty(type.Validate(normalized, definition, FieldPath.ForValue("holograms"), FakeContext.Default));
        Assert.Empty(type.GetSearchText(normalized, definition));
        Assert.Empty(type.GetWatchedDates(normalized, definition));
        Assert.Empty(type.GetIndexTerms(normalized, definition));
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"itemType":"  "}""")]
    [InlineData("""{"itemType":"list"}""")]
    [InlineData("""{"itemType":"table"}""")]
    public void A_missing_or_nested_item_type_is_still_an_error_on_validate(string settings)
    {
        var definition = F.Def("list", settings);
        var error = Assert.Single(_type.Validate(F.J("""[{"host":"a"}]"""), definition, F.P, FakeContext.Default));
        Assert.Equal("This list's item type is not configured.", error.Message);
    }

    [Theory]
    [InlineData("""{"itemType":"server"}""", true)]
    [InlineData("""{"itemType":"hologram"}""", false)]
    [InlineData("""{}""", true)]
    [InlineData("""{"itemType":"  "}""", true)]
    [InlineData("""{"itemType":"list"}""", true)]
    [InlineData("""{"itemType":"table"}""", true)]
    [InlineData("""{"itemType":5}""", true)]
    public void A_list_understands_its_definition_unless_the_item_type_is_unregistered(string settings, bool expected)
    {
        Assert.Equal(expected, _type.Understands(F.Def("list", settings)));
    }

    [Fact]
    public void Watched_dates_come_from_every_item()
    {
        var certificates = F.Def("list", """{"itemType":"certificate"}""", key: "certificates");
        var value = _type.Normalize(F.J("""[{"subject":"a","expiresOn":"2026-10-15"},{"subject":"b","expiresOn":"2027-01-01"}]"""), certificates);
        Assert.Equal(2, _type.GetWatchedDates(value, certificates).Count());
    }
}

public class TableFieldTypeTests
{
    private readonly IFieldType _type = F.Registry.Get("table");

    private readonly FieldDefinition _ports = F.Def(
        "table",
        """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"protocol","label":"Protocol","type":"text"},{"key":"renewal","label":"Renewal","type":"date","settings":{"watch":true}}]}""",
        key: "ports");

    [Fact]
    public void Rows_keep_known_columns_and_get_ids()
    {
        var value = Assert.IsType<JsonArray>(_type.Normalize(F.J("""[{"port":443,"protocol":" tcp ","extra":"x"},{"protocol":"  "}]"""), _ports));
        var row = Assert.IsType<JsonObject>(Assert.Single(value));
        Assert.Equal("tcp", row["protocol"]!.GetValue<string>());
        Assert.False(row.ContainsKey("extra"));
        Assert.True(row.ContainsKey("id"));
    }

    [Fact]
    public void Cell_errors_use_row_id_and_column_key()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","port":"https"}]"""), _ports);
        var error = Assert.Single(_type.Validate(value, _ports, FieldPath.ForValue("ports"), FakeContext.Default));
        Assert.Equal($"values.ports[{id}].port", error.Path);
    }

    [Fact]
    public void Watched_cell_dates_carry_the_row_id()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","renewal":"2027-03-01"}]"""), _ports);
        Assert.Equal(id, Assert.Single(_type.GetWatchedDates(value, _ports)).ValueId);
    }

    [Theory]
    [InlineData("""{"columns":[]}""")]
    [InlineData("""{"columns":[{"key":"id","label":"Id","type":"text"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"secret"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"richText"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"text"},{"key":"a","label":"B","type":"text"}]}""")]
    public void Invalid_columns_are_rejected(string settings)
    {
        Assert.NotEmpty(_type.ValidateSettings(F.Obj(settings), FieldPath.Root("settings")));
    }

    [Fact]
    public void A_null_columns_setting_is_a_settings_error_not_an_exception()
    {
        var error = Assert.Single(_type.ValidateSettings(F.Obj("""{"columns":null}"""), FieldPath.Root("settings")));
        Assert.Equal("settings.columns", error.Path);
        Assert.Equal("This setting has the wrong type.", error.Message);
    }

    [Fact]
    public void A_null_column_is_reported()
    {
        var error = Assert.Single(_type.ValidateSettings(F.Obj("""{"columns":[null]}"""), FieldPath.Root("settings")));
        Assert.Equal("settings.columns[0]", error.Path);
        Assert.Equal("Expected a column.", error.Message);
    }

    [Theory]
    [InlineData("""{"columns":[{"key":"a","label":"A"}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":null}]}""")]
    [InlineData("""{"columns":[{"key":"a","label":"A","type":"  "}]}""")]
    public void A_column_without_a_type_is_reported(string settings)
    {
        var error = Assert.Single(_type.ValidateSettings(F.Obj(settings), FieldPath.Root("settings")));
        Assert.Equal("settings.columns[0].type", error.Path);
        Assert.Equal("Choose a column type.", error.Message);
    }

    [Fact]
    public void Columns_with_missing_types_or_null_entries_do_not_break_values()
    {
        var broken = F.Def("table", """{"columns":[null,{"key":"a","label":"A"},{"key":"port","label":"Port","type":"number"}]}""");
        var value = _type.Normalize(F.J("""[{"port":443}]"""), broken);
        Assert.Empty(_type.Validate(value, broken, F.P, FakeContext.Default));
        Assert.True(_type.HasValue(value, broken));
    }

    [Fact]
    public void Cells_of_column_types_this_build_does_not_know_pass_through()
    {
        var registry = new FieldTypeRegistry();
        registry.Add(new TableFieldType(registry));
        registry.Add(new TextFieldType());
        var type = registry.Get("table");
        var definition = F.Def(
            "table",
            """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"note","label":"Note","type":"text"},{"key":"x","label":"X","type":"hologram"}]}""");

        var id = Guid.NewGuid();
        var value = Assert.IsType<JsonArray>(type.Normalize(F.J($$"""[{"id":"{{id}}","port":443,"note":" hi ","x":{"a":1} },{"port":80}]"""), definition));
        Assert.Equal(2, value.Count);
        var first = Assert.IsType<JsonObject>(value[0]);
        Assert.Equal(443, first["port"]!.GetValue<int>());
        Assert.Equal("hi", first["note"]!.GetValue<string>());
        Assert.Equal(1, first["x"]!["a"]!.GetValue<int>());
        Assert.Equal(80, value[1]!["port"]!.GetValue<int>());

        Assert.Empty(type.Validate(value, definition, F.P, FakeContext.Default));
        Assert.Equal("hi", Assert.Single(type.GetSearchText(value, definition)).Text);
        Assert.Empty(type.GetWatchedDates(value, definition));
    }

    [Fact]
    public void Null_rows_are_dropped_and_non_object_rows_are_reported()
    {
        var value = Assert.IsType<JsonArray>(_type.Normalize(F.J("""[null,{"port":1},"oops"]"""), _ports));
        Assert.Equal(2, value.Count);
        var error = Assert.Single(_type.Validate(value, _ports, F.P, FakeContext.Default));
        Assert.Equal("values.f[1]", error.Path);
        Assert.Equal("Expected a row.", error.Message);
    }

    [Fact]
    public void Duplicate_row_ids_are_reported()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""[{"id":"{{id}}","port":1},{"id":"{{id}}","port":2}]"""), _ports);
        Assert.Contains(_type.Validate(value, _ports, F.P, FakeContext.Default), e => e.Message == "Two rows share the same id.");
    }

    [Fact]
    public void Search_text_and_index_terms_come_from_every_cell()
    {
        var definition = F.Def(
            "table",
            """{"columns":[{"key":"name","label":"Name","type":"text"},{"key":"address","label":"Address","type":"ipAddress"}]}""");
        var value = _type.Normalize(F.J("""[{"name":"web","address":"10.0.0.1"},{"name":"db","address":"10.0.0.2"}]"""), definition);
        Assert.Equal(["web", "10.0.0.1", "db", "10.0.0.2"], _type.GetSearchText(value, definition).Select(t => t.Text));
        Assert.Equal(["10.0.0.1", "10.0.0.2"], _type.GetIndexTerms(value, definition).Select(t => t.Value));
    }
}

public class TableWithUnreadableSettingsTests
{
    private readonly IFieldType _type = F.Registry.Get("table");

    [Theory]
    [InlineData("""{"columns":[{"key":"port","label":"Port","type":"number"}],"futureSetting":true}""")]
    [InlineData("""{"columns":[]}""")]
    [InlineData("""{"columns":[null]}""")]
    public void Rows_are_kept_and_the_missing_configuration_is_reported(string settings)
    {
        var definition = F.Def("table", settings, key: "ports");
        var id = Guid.NewGuid();
        var input = F.J($$"""[{"id":"{{id}}","port":443,"note":"keep me"}]""");

        var value = _type.Normalize(input, definition);

        Assert.Equal(input!.ToJsonString(), value!.ToJsonString());
        var error = Assert.Single(_type.Validate(value, definition, FieldPath.ForValue("ports"), FakeContext.Default));
        Assert.Equal("values.ports", error.Path);
        Assert.Equal("This table's columns are not configured.", error.Message);
    }

    [Theory]
    [InlineData("""{"columns":[{"key":"port","label":"Port","type":"number"}]}""", true)]
    [InlineData("""{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"x","label":"X","type":"hologram"}]}""", false)]
    [InlineData("""{"columns":[null,{"key":"port","label":"Port","type":"number"}]}""", true)]
    [InlineData("""{"columns":[{"key":"port","label":"Port","type":"  "}]}""", true)]
    [InlineData("""{"columns":[{"key":"port","label":"Port"}]}""", true)]
    [InlineData("""{"columns":[]}""", true)]
    [InlineData("""{"columns":[{"key":"port","label":"Port","type":"number"}],"futureSetting":true}""", true)]
    public void A_table_understands_its_definition_unless_a_column_type_is_unregistered(string settings, bool expected)
    {
        Assert.Equal(expected, _type.Understands(F.Def("table", settings)));
    }

    [Fact]
    public void A_column_required_flag_is_an_unknown_setting()
    {
        var errors = _type.ValidateSettings(F.Obj("""{"columns":[{"key":"port","label":"Port","type":"number","required":true}]}"""), FieldPath.Root("settings"));
        var error = Assert.Single(errors);
        Assert.Contains("required", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_array_normalizes_to_no_value_even_when_settings_are_unreadable()
    {
        var definition = F.Def("table", """{"columns":[],"futureSetting":true}""", key: "ports");
        Assert.Null(_type.Normalize(F.J("[]"), definition));
    }

    [Fact]
    public void An_empty_table_with_unreadable_settings_is_not_an_error()
    {
        var definition = F.Def("table", """{"columns":[],"futureSetting":true}""", key: "ports");
        Assert.Empty(_type.Validate(null, definition, FieldPath.ForValue("ports"), FakeContext.Default));
    }
}
