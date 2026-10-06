using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

internal static class JsonRead
{
    public static bool IsString(JsonNode? node) => node is JsonValue v && v.GetValueKind() == JsonValueKind.String;

    public static string? String(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.String
            ? (v.TryGetValue<string>(out var s) ? s : JsonSerializer.Deserialize<string>(v.ToJsonString()))
            : null;

    public static string? TrimmedString(JsonNode? node)
    {
        var s = String(node)?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

    /// <summary>A JSON array of strings as a list; null when it is not one.</summary>
    public static IReadOnlyList<string>? Strings(JsonNode? node) =>
        node is JsonArray array && array.All(IsString) ? array.Select(item => String(item)!).ToList() : null;

    public static Guid? Guid(JsonNode? node) => System.Guid.TryParse(String(node), out var g) ? g : null;

    public static decimal? Decimal(JsonNode? node) =>
        node is JsonValue v
        && v.GetValueKind() == JsonValueKind.Number
        && decimal.TryParse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? d
            : null;

    public static bool IsBoolean(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() is JsonValueKind.True or JsonValueKind.False;
}
