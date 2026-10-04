using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>
/// Whether definition <c>b</c> can hold the values stored under the earlier definition <c>a</c>:
/// same type, same list item type, and for tables every column of <c>a</c> still exists in <c>b</c> with the same type.
/// Decision: a new template version may ADD table columns but may NOT REMOVE a column that existed in any earlier
/// version, because removing it would silently drop that data on the next save.
/// Callers pass the earlier (or "from") definition as <c>a</c> and the new (or "to") definition as <c>b</c>.
/// </summary>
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
            "table" => EveryColumnKept(Columns(a), Columns(b)),
            _ => true,
        };
    }

    private static string? ItemType(FieldDefinition definition) => JsonRead.String(definition.Settings?["itemType"]);

    private static bool EveryColumnKept(Dictionary<string, string> earlier, Dictionary<string, string> later) =>
        earlier.All(column => later.TryGetValue(column.Key, out var type) && type == column.Value);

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
