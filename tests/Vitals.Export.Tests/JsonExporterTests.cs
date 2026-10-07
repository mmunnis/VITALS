using System.Text;
using System.Text.Json.Nodes;
using NJsonSchema;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.Json;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>The JSON export (sub-project 3 spec 3a): its envelope, checked against the v1 schema, and what it leaves out.</summary>
public sealed class JsonExporterTests(SampleExports samples) : IClassFixture<SampleExports>
{
    private static readonly Lazy<JsonSchema> Schema = new(() => JsonSchema.FromJsonAsync(JsonExporter.Schema).GetAwaiter().GetResult());

    private static string Text(RenderedExport file) => Encoding.UTF8.GetString(file.Content);

    private static void AssertValid(string json)
    {
        var errors = Schema.Value.Validate(json);
        Assert.True(errors.Count == 0, string.Join("\n", errors.Select(e => $"{e.Path}: {e.Kind}")));
    }

    [Theory]
    [InlineData(SampleData.HarborHr, true, true, true, true)]
    [InlineData(SampleData.HarborHr, false, false, false, false)]
    [InlineData(SampleData.SqlClus01, true, true, true, false)]
    [InlineData(SampleData.PayrollDatabase, true, true, true, true)]
    [InlineData(SampleData.PeopleTrack, true, true, true, false)]
    public async Task Every_export_matches_the_v1_schema(string record, bool components, bool knowledge, bool attachments, bool sensitive)
    {
        var bundle = await samples.BuildAsync(record, new ExportOptions(ExportFormat.Json, components, knowledge, attachments, sensitive));

        AssertValid(Text(JsonExporter.Render(bundle)));
    }

    [Fact]
    public async Task The_envelope_names_its_schema_who_exported_it_when_and_how()
    {
        var file = JsonExporter.Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeSensitive: true)));
        var json = JsonNode.Parse(Text(file))!;

        Assert.Equal(("Harbor-HR-2026-10-03.json", "application/json; charset=utf-8"), (file.FileName, file.ContentType));
        Assert.Equal(("vitals.export/v1", "2026-10-03T14:32:00Z", "Marcus Lee", true), (json["schema"]!.GetValue<string>(), json["exportedAt"]!.GetValue<string>(), json["exportedBy"]!.GetValue<string>(), json["containsSensitive"]!.GetValue<bool>()));
        Assert.Equal("""{"format":"json","includeComponents":true,"includeKnowledge":true,"includeAttachments":true,"includeSensitive":true}""", json["options"]!.ToJsonString());
        Assert.Equal(("Harbor HR", "Vended System", 1), (json["record"]!["name"]!.GetValue<string>(), json["record"]!["template"]!["name"]!.GetValue<string>(), json["record"]!["template"]!["version"]!.GetValue<int>()));
        Assert.Equal(3, json["components"]!.AsArray().Count);
        Assert.Equal(6, json["knowledgeEntries"]!.AsArray().Count);
        Assert.Equal("operations", json["record"]!["extraSections"]![0]!["key"]!.GetValue<string>());
    }

    [Fact]
    public async Task Parts_left_out_are_absent_and_links_are_always_there()
    {
        var json = JsonNode.Parse(Text(JsonExporter.Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, false, false, false, false)))))!.AsObject();

        Assert.False(json.ContainsKey("components"));
        Assert.False(json.ContainsKey("knowledgeEntries"));
        Assert.False(json.ContainsKey("attachments"));
        Assert.False(json["containsSensitive"]!.GetValue<bool>());
        Assert.Equal(4, json["links"]!.AsArray().Count);
        Assert.False(json["record"]!["values"]!.AsObject().ContainsKey("secrets"));
    }

    [Fact]
    public async Task A_components_export_has_no_components_member()
    {
        var json = JsonNode.Parse(Text(JsonExporter.Render(await samples.BuildAsync(SampleData.PayrollExportFeed, new ExportOptions(ExportFormat.Json)))))!.AsObject();

        Assert.False(json.ContainsKey("components"));
        Assert.False(json["options"]!["includeComponents"]!.GetValue<bool>());
        Assert.Equal("component", json["record"]!["kind"]!.GetValue<string>());
    }

    [Fact]
    public async Task Attachments_are_metadata_with_their_sha256_and_secrets_say_only_whether_a_value_is_stored()
    {
        var text = Text(JsonExporter.Render(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json, IncludeSensitive: true))));
        var json = JsonNode.Parse(text)!;

        var file = json["attachments"]![0]!;
        Assert.Equal(("harbor-architecture.png", 2039L), (file["fileName"]!.GetValue<string>(), file["sizeBytes"]!.GetValue<long>()));
        Assert.Matches("^[0-9a-f]{64}$", file["sha256"]!.GetValue<string>());
        Assert.DoesNotContain("iVBOR", text, StringComparison.Ordinal);
        var feed = json["components"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == SampleData.PayrollExportFeed)!;
        Assert.True(feed["values"]!["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("schema", "\"vitals.export/v2\"")]
    [InlineData("exportedAt", "\"yesterday\"")]
    [InlineData("secretValues", "[\"hunter2\"]")]
    [InlineData("containsSensitive", "\"no\"")]
    public async Task A_document_that_breaks_the_schema_is_caught(string member, string value)
    {
        var json = JsonExporter.Envelope(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json)));
        json[member] = JsonNode.Parse(value);

        Assert.NotEmpty(Schema.Value.Validate(json.ToJsonString()));
    }

    [Fact]
    public async Task A_template_version_below_1_is_caught()
    {
        var json = JsonExporter.Envelope(await samples.BuildAsync(SampleData.HarborHr, new ExportOptions(ExportFormat.Json)));
        json["record"]!["template"]!["version"] = 0;

        Assert.NotEmpty(Schema.Value.Validate(json.ToJsonString()));
    }

    [Fact]
    public void The_schema_kept_in_the_repository_is_the_one_served()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Vitals.Export", "Json", "vitals.export.v1.schema.json");

        Assert.Equal(File.ReadAllText(file).ReplaceLineEndings("\n"), JsonExporter.Schema.ReplaceLineEndings("\n"));
        Assert.Equal("vitals.export/v1", JsonNode.Parse(JsonExporter.Schema)!["properties"]!["schema"]!["enum"]![0]!.GetValue<string>());
    }
}
