using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Core.Tests.Records;

public class RecordDocumentTests
{
    [Fact]
    public void Round_trips_through_json()
    {
        var document = new RecordDocument
        {
            Values = new JsonObject { ["longDescription"] = "<p>Northwind hosts the application.</p>" },
            ExtraSections = [new SectionDefinition { Key = "operations", Title = "Operations", Order = 90 }],
            ExtraFields = [new FieldDefinition { Key = "maintenanceWindow", Section = "operations", Label = "Maintenance window", Type = "text" }],
        };

        var json = document.ToJson();
        var copy = RecordDocument.FromJson(json);

        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"settings\":null", json, StringComparison.Ordinal);
        Assert.Equal("<p>Northwind hosts the application.</p>", copy.Values["longDescription"]!.GetValue<string>());
        Assert.Equal("maintenanceWindow", Assert.Single(copy.ExtraFields).Key);
    }

    [Fact]
    public void Clone_is_independent()
    {
        var document = new RecordDocument { Values = new JsonObject { ["a"] = "1" } };
        var clone = document.Clone();
        clone.Values["a"] = "2";
        Assert.Equal("1", document.Values["a"]!.GetValue<string>());
    }

    [Fact]
    public void Null_collections_become_empty()
    {
        var document = RecordDocument.FromJson("""{"values":null,"extraSections":null,"extraFields":null}""");
        Assert.Empty(document.Values);
        Assert.Empty(document.ExtraSections);
        Assert.Empty(document.ExtraFields);
    }

    [Fact]
    public void Clone_copies_structure_and_keeps_null_entries()
    {
        var document = RecordDocument.FromJson("""{"extraSections":[null,{"key":"ops","title":null}],"extraFields":[null,{"key":null,"section":null,"label":null,"type":null,"settings":{"a":1}}]}""");

        var clone = document.Clone();

        Assert.Equal(2, clone.ExtraSections.Count);
        Assert.Null(clone.ExtraSections[0]);
        Assert.Equal(2, clone.ExtraFields.Count);
        Assert.Null(clone.ExtraFields[0]);
        Assert.NotSame(document.ExtraFields[1]!.Settings, clone.ExtraFields[1]!.Settings);
        Assert.Equal(1, clone.ExtraFields[1]!.Settings!["a"]!.GetValue<int>());
    }
}
