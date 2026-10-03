using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>Whether two definitions store values of the same shape (same type, list item type, shared table column types).</summary>
public static class FieldShape
{
    public static bool SameShape(FieldDefinition a, FieldDefinition b)
    {
        if (!string.Equals(a.Type, b.Type, StringComparison.Ordinal))
        {
            return false;
        }

        return a.Type switch
        {
            "list" => string.Equals(ItemType(a), ItemType(b), StringComparison.Ordinal),
            "table" => SharedColumnsMatch(Columns(a), Columns(b)),
            _ => true,
        };
    }

    private static string? ItemType(FieldDefinition definition) => JsonRead.String(definition.Settings?["itemType"]);

    private static bool SharedColumnsMatch(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Keys.Intersect(b.Keys, StringComparer.Ordinal).All(key => a[key] == b[key]);

    private static Dictionary<string, string> Columns(FieldDefinition definition)
    {
        var columns = new Dictionary<string, string>(StringComparer.Ordinal);
        if (definition.Settings?["columns"] is JsonArray array)
        {
            foreach (var column in array.OfType<JsonObject>())
            {
                if (JsonRead.String(column["key"]) is { } key && JsonRead.String(column["type"]) is { } type)
                {
                    columns[key] = type;
                }
            }
        }

        return columns;
    }
}
