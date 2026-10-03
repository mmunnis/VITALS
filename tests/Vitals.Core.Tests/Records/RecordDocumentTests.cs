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
}
