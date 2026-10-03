using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

internal static class JsonRead
{
    public static bool IsString(JsonNode? node) => node is JsonValue v && v.GetValueKind() == JsonValueKind.String;

    public static string? String(JsonNode? node) => IsString(node) ? node!.GetValue<string>() : null;

    public static string? TrimmedString(JsonNode? node)
    {
        var s = String(node)?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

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
