using System.Text.Json;
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Records;

/// <summary>The JSON stored in Records.Document (spec 4.3).</summary>
public sealed class RecordDocument
{
    public int SchemaVersion { get; init; } = 1;

    public JsonObject Values { get; init; } = new();

    public List<SectionDefinition> ExtraSections { get; init; } = [];

    public List<FieldDefinition> ExtraFields { get; init; } = [];

    public static RecordDocument FromJson(string json) =>
        JsonSerializer.Deserialize<RecordDocument>(json, VitalsJson.Options) ?? new RecordDocument();

    public string ToJson() => JsonSerializer.Serialize(this, VitalsJson.Options);

    public RecordDocument Clone() => FromJson(ToJson());
}
