using System.Text.Json;
using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Records;

/// <summary>The JSON stored in Records.Document (spec 4.3).</summary>
public sealed class RecordDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Null collections (from stored or submitted JSON) become empty ones.</summary>
    public JsonObject Values
    {
        get;
        init => field = value ?? new();
    } = new();

    public List<SectionDefinition> ExtraSections
    {
        get;
        init => field = value ?? [];
    } = [];

    public List<FieldDefinition> ExtraFields
    {
        get;
        init => field = value ?? [];
    } = [];

    public static RecordDocument FromJson(string json) =>
        JsonSerializer.Deserialize<RecordDocument>(json, VitalsJson.Options) ?? new RecordDocument();

    public string ToJson() => JsonSerializer.Serialize(this, VitalsJson.Options);

    /// <summary>A structural copy that never throws, whatever the entries hold (null entries from malformed JSON stay null).</summary>
    public RecordDocument Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Values = (JsonObject)Values.DeepClone(),
        ExtraSections = [.. ExtraSections],
        ExtraFields = ExtraFields.Select<FieldDefinition, FieldDefinition>(f => f is null ? null! : f with { Settings = (JsonObject?)f.Settings?.DeepClone() }).ToList(),
    };
}
