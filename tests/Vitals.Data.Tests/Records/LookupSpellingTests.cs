using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;
using Vitals.Data.Validation;

namespace Vitals.Data.Tests.Records;

public sealed class LookupSpellingTests : IAsyncLifetime
{
    private readonly TestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await using var db = _database.CreateContext();
        await TestData.AddDefaultLookupsAsync(db);
    }

    public Task DisposeAsync()
    {
        _database.Dispose();
        return Task.CompletedTask;
    }

    private static FieldDefinition Field(string key, string type, JsonObject? settings = null) =>
        new() { Key = key, Section = "overview", Label = key, Type = type, Settings = settings };

    private async Task<RecordDocument> ApplyAsync(RecordDocument document, params FieldDefinition[] fields)
    {
        await using var db = _database.CreateContext();
        var context = await DbFieldValidationContext.CreateAsync(db, null, document);
        LookupSpelling.Apply(document, new TemplateDefinition { Fields = [.. fields] }, context);
        return document;
    }

    private static RecordDocument Doc(string valuesJson) => new() { Values = JsonNode.Parse(valuesJson)!.AsObject() };

    [Fact]
    public async Task A_lists_item_type_setting_is_read_ignoring_case()
    {
        // The settings object is built by hand, so its property lookups are case-sensitive, unlike one read from JSON.
        var document = await ApplyAsync(
            Doc("""{ "hosts": [ { "host": "hrapp-p01", "environment": "PRODUCTION" } ] }"""),
            Field("hosts", "list", new JsonObject { ["ItemType"] = "server" }));

        Assert.Equal("Production", document.Values["hosts"]![0]!["environment"]!.GetValue<string>());
    }
}
