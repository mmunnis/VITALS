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

    [Fact]
    public async Task A_list_of_record_links_takes_the_link_types_spelling()
    {
        var document = await ApplyAsync(
            Doc("""{ "related": [ { "recordId": "6d6e3a3e-5d52-4a6b-9a0f-0d3a1f0a9c11", "linkType": "DEPENDS-ON" }, { "recordId": "6d6e3a3e-5d52-4a6b-9a0f-0d3a1f0a9c12", "linkType": "Replaced-By" } ] }"""),
            Field("related", "list", new JsonObject { ["itemType"] = "recordLink" }));

        Assert.Equal(["depends-on", "replaced-by"], document.Values["related"]!.AsArray().Select(i => i!["linkType"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_single_server_field_takes_the_environments_spelling_and_an_unknown_one_is_left_alone()
    {
        var known = await ApplyAsync(
            Doc("""{ "primary": { "host": "hrapp-t01", "environment": "integration" } }"""),
            Field("primary", "server"));
        var unknown = await ApplyAsync(
            Doc("""{ "primary": { "host": "hrapp-t01", "environment": "Staging" } }"""),
            Field("primary", "server"));

        Assert.Equal("Integration", known.Values["primary"]!["environment"]!.GetValue<string>());
        Assert.Equal("Staging", unknown.Values["primary"]!["environment"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_record_only_field_takes_the_lookups_spelling_too()
    {
        var document = new RecordDocument
        {
            Values = JsonNode.Parse("""{ "extra": { "host": "hrapp-d01", "environment": "development" } }""")!.AsObject(),
            ExtraFields = [Field("extra", "server")],
        };

        await ApplyAsync(document);

        Assert.Equal("Development", document.Values["extra"]!["environment"]!.GetValue<string>());
    }
}
