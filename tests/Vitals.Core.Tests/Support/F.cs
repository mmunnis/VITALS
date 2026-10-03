using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Tests.Support;

/// <summary>Short helpers so tests read like the data they check.</summary>
internal static class F
{
    public static FieldTypeRegistry Registry { get; } = FieldTypeRegistry.CreateDefault();

    public static FieldPath P { get; } = FieldPath.ForValue("f");

    public static JsonNode? J(string json) => JsonNode.Parse(json);

    public static JsonObject Obj(string json) => JsonNode.Parse(json)!.AsObject();

    public static FieldDefinition Def(
        string type,
        string? settingsJson = null,
        string key = "f",
        string label = "Field",
        bool required = false,
        string section = "overview") => new()
    {
        Key = key,
        Section = section,
        Label = label,
        Type = type,
        Required = required,
        Settings = settingsJson is null ? null : Obj(settingsJson),
    };
}
