using System.Text.Json.Nodes;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Validation;

namespace Vitals.Data.Records;

/// <summary>
/// Rewrites lookup codes inside a validated document to the lookup's stored spelling: <c>server.environment</c> and
/// <c>recordLink.linkType</c>, as single values or list items (tables cannot hold either type). SQLite compares text
/// case-sensitively and SQL Server does not, so storing one spelling makes both behave the same.
/// </summary>
internal static class LookupSpelling
{
    private const string ServerType = "server";
    private const string RecordLinkType = "recordLink";
    private const string ListType = "list";

    public static void Apply(RecordDocument document, TemplateDefinition template, DbFieldValidationContext context)
    {
        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            var itemType = definition.Type == ListType ? ItemType(definition.Settings) : null;
            IEnumerable<JsonNode?> values = definition.Type == ListType && value is JsonArray items ? items : Enumerable.Repeat(value, 1);
            switch (itemType ?? definition.Type)
            {
                case ServerType:
                    Fix(values, "environment", context.CanonicalEnvironment);
                    break;
                case RecordLinkType:
                    Fix(values, "linkType", context.CanonicalLinkType);
                    break;
            }
        }
    }

    /// <summary>The list's item type. The setting's name is matched ignoring case: a settings object is not always read from JSON.</summary>
    private static string? ItemType(JsonObject? settings)
    {
        if (settings is null)
        {
            return null;
        }

        foreach (var (name, node) in settings)
        {
            if (string.Equals(name, "itemType", StringComparison.OrdinalIgnoreCase) && node is JsonValue value && value.TryGetValue<string>(out var itemType))
            {
                return itemType;
            }
        }

        return null;
    }

    private static void Fix(IEnumerable<JsonNode?> values, string property, Func<string, string?> canonical)
    {
        foreach (var value in values)
        {
            if (value is JsonObject item
                && item[property] is JsonValue code
                && code.TryGetValue<string>(out var text)
                && canonical(text) is { } stored
                && stored != text)
            {
                item[property] = stored;
            }
        }
    }
}
