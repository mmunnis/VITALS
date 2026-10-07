using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class ListSettings
{
    public string? ItemType { get; init; }

    public JsonObject? ItemSettings { get; init; }
}

/// <summary>A repeating list of one type. Lists cannot hold lists or tables (one level of repetition).</summary>
public sealed class ListFieldType(FieldTypeRegistry registry) : FieldTypeBase<ListSettings>
{
    public override string Key => "list";

    public override string DisplayName => "List";

    public override string Description => "A repeating list of one kind of value, such as servers or contacts.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        // Without a usable item type (including one this build does not know) the value is kept as it is.
        if (value is not JsonArray array || Item(definition) is not { } item)
        {
            return value?.DeepClone();
        }

        var result = new JsonArray();
        foreach (var element in array)
        {
            if (item.Type.Normalize(element, item.Definition) is { } normalized)
            {
                result.Add(normalized);
            }
        }

        return result.Count == 0 ? null : result;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonArray array)
        {
            yield return Error(path, "Expected a list.");
            yield break;
        }

        if (Item(definition) is not { } item)
        {
            // An item type this build does not know (for example after a downgrade) is read-only, not an error.
            if (!HasUnknownItemType(definition))
            {
                yield return Error(path, "This list's item type is not configured.");
            }

            yield break;
        }

        var seen = new HashSet<Guid>();
        for (var i = 0; i < array.Count; i++)
        {
            var id = ObjectValue.IdOf(array[i]);
            var itemPath = id is { } itemId ? path.Item(itemId) : path.Index(i);
            if (id is { } duplicate && !seen.Add(duplicate))
            {
                yield return Error(itemPath, "Two items share the same id.");
            }

            foreach (var error in item.Type.Validate(array[i], item.Definition, itemPath, context))
            {
                yield return error;
            }
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => value is JsonArray { Count: > 0 };

    /// <summary>The type of the list's items, or null when it is missing, unknown to this build, or not allowed in a list.</summary>
    public IFieldType? ItemTypeOf(FieldDefinition definition) => Item(definition)?.Type;

    /// <summary>
    /// Each item of a list value with its type and its definition (search indexes a list's items one by one); none when
    /// the value isn't a list or the item type isn't usable.
    /// </summary>
    public IEnumerable<(JsonNode? Value, IFieldType Type, FieldDefinition Definition)> ItemsOf(JsonNode? value, FieldDefinition definition) =>
        value is JsonArray array && Item(definition) is { } item
            ? array.Select(element => (element, item.Type, item.Definition))
            : [];

    /// <summary>An unregistered item type makes the list read-only; a missing, list or table item type is a configuration error instead.</summary>
    public override bool Understands(FieldDefinition definition) => !HasUnknownItemType(definition);

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) =>
        Each(value, definition, (type, element, itemDefinition) => type.GetSearchText(element, itemDefinition));

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) =>
        Each(value, definition, (type, element, itemDefinition) => type.GetWatchedDates(element, itemDefinition));

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) =>
        Each(value, definition, (type, element, itemDefinition) => type.GetIndexTerms(element, itemDefinition));

    protected override IEnumerable<FieldError> ValidateParsedSettings(ListSettings settings, FieldPath path)
    {
        var itemPath = path.Property("itemType");
        if (string.IsNullOrWhiteSpace(settings.ItemType))
        {
            yield return Error(itemPath, "Choose the type of item this list holds.");
            yield break;
        }

        if (!registry.TryGet(settings.ItemType, out var itemType))
        {
            yield return Error(itemPath, $"Unknown field type '{settings.ItemType}'.");
            yield break;
        }

        if (itemType is ListFieldType or TableFieldType)
        {
            yield return Error(itemPath, "A list cannot hold lists or tables.");
            yield break;
        }

        foreach (var error in itemType.ValidateSettings(settings.ItemSettings, path.Property("itemSettings")))
        {
            yield return error;
        }
    }

    private (IFieldType Type, FieldDefinition Definition)? Item(FieldDefinition definition)
    {
        var settings = SettingsOf(definition);
        if (settings.ItemType is null || !registry.TryGet(settings.ItemType, out var type) || type is ListFieldType or TableFieldType)
        {
            return null;
        }

        return (type, definition with { Type = settings.ItemType, Settings = settings.ItemSettings });
    }

    /// <summary>True when an item type is named but not registered; list and table are registered, so they never count.</summary>
    private bool HasUnknownItemType(FieldDefinition definition) =>
        SettingsOf(definition).ItemType is { } itemType
        && !string.IsNullOrWhiteSpace(itemType)
        && !registry.TryGet(itemType, out _);

    private IEnumerable<T> Each<T>(JsonNode? value, FieldDefinition definition, Func<IFieldType, JsonNode?, FieldDefinition, IEnumerable<T>> select) =>
        value is JsonArray array && Item(definition) is { } item
            ? array.SelectMany(element => select(item.Type, element, item.Definition))
            : [];

    /// <summary>
    /// Servers and contacts as tables, certificates and secrets as cards (when sensitive fields are included), and any
    /// other items as one label with a line per item. Items of a type this build does not know are shown as their JSON.
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonArray array || array.Count == 0)
        {
            return [];
        }

        if (Item(definition) is not { } item)
        {
            return ExportValues.Row(definition.Label, ExportValues.Text(value.ToJsonString(), TextStyle.Mono));
        }

        return item.Type switch
        {
            ServerFieldType => [ServerFieldType.Table([.. array], item.Definition)],
            ContactFieldType => [ContactFieldType.Table(array)],
            SecretFieldType or CertificateFieldType => [.. array.SelectMany(element => item.Type.Export(element, item.Definition, context))],
            _ => ExportValues.Row(definition.Label, ExportValues.Lines(array.Select(element => ExportValues.InlinesOf(item.Type.Export(element, item.Definition, context))))),
        };
    }
}
