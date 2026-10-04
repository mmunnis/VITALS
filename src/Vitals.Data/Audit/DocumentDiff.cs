using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitals.Data.Audit;

/// <summary>
/// What changed in a record document (spec 4.8): each field key whose value changed, with its old and new value, and
/// the record-only sections and fields when they changed. Values are compared as JSON, so a save that rewrites the same
/// content changes nothing.
/// </summary>
internal static class DocumentDiff
{
    private static readonly string[] Definitions = ["extraSections", "extraFields"];

    /// <summary>The changes, or null when there are none. <paramref name="before"/> is null for a new record.</summary>
    public static JsonObject? Of(string? before, string? after)
    {
        var old = Parse(before);
        var current = Parse(after);
        var result = new JsonObject();

        var oldValues = old?["values"] as JsonObject;
        var newValues = current?["values"] as JsonObject;
        var values = new JsonObject();
        var keys = (newValues?.Select(p => p.Key) ?? []).Concat(oldValues?.Select(p => p.Key) ?? []).Distinct(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            var was = oldValues?[key];
            var now = newValues?[key];
            if (!JsonNode.DeepEquals(was, now))
            {
                values[key] = AuditCapture.Pair(old is not null, was, current is not null, now);
            }
        }

        if (values.Count > 0)
        {
            result["values"] = values;
        }

        foreach (var part in Definitions)
        {
            var was = old?[part];
            var now = current?[part];
            if (!JsonNode.DeepEquals(Empty(was), Empty(now)))
            {
                result[part] = AuditCapture.Pair(old is not null, was, current is not null, now);
            }
        }

        return result.Count == 0 ? null : result;
    }

    private static JsonObject? Parse(string? json)
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>A missing list and an empty one are the same thing.</summary>
    private static JsonNode? Empty(JsonNode? node) => node is JsonArray { Count: 0 } ? null : node;
}
