using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class ListFieldTypeTests
{
    private readonly IFieldType _type = F.Registry.Get("list");
    private readonly FieldDefinition _servers = F.Def("list", """{"itemType":"server"}""", key: "environments");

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
}
