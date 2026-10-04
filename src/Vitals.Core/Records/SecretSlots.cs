using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;

namespace Vitals.Core.Records;

/// <summary>A secret value in a record document: the field it is in and its own id (spec 4.3, 4.7).</summary>
public readonly record struct SecretSlot(string FieldKey, Guid ValueId);

/// <summary>
/// Where a record document holds secrets: fields of type <c>secret</c> and items of lists of secrets, in the record's
/// effective layout (template and record-only fields alike). Stored values (the <c>SecretValues</c> table) belong to
/// these slots; a value whose slot disappears from the document is deleted with the save.
/// </summary>
public static class SecretSlots
{
    /// <summary>Added to each secret value in read models only; never stored, and dropped when a client sends it back.</summary>
    public const string HasStoredValueProperty = "hasStoredValue";

    /// <summary>The secret values in <paramref name="document"/>, in layout order. Values without a usable id are skipped.</summary>
    public static IReadOnlyList<SecretSlot> Find(RecordDocument document, EffectiveLayout layout, FieldTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Secrets(document.Values, layout, registry)
            .Select(s => ObjectValue.IdOf(s.Value) is { } id ? new SecretSlot(s.FieldKey, id) : (SecretSlot?)null)
            .OfType<SecretSlot>()
            .ToList();
    }

    /// <summary>The secret value at <paramref name="slot"/> (its name, used by, location…), or null when the document has no such secret.</summary>
    public static JsonObject? Locate(RecordDocument document, EffectiveLayout layout, FieldTypeRegistry registry, SecretSlot slot)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Secrets(document.Values, layout, registry)
            .FirstOrDefault(s => s.FieldKey == slot.FieldKey && ObjectValue.IdOf(s.Value) == slot.ValueId)
            .Value;
    }

    /// <summary>
    /// A copy of <paramref name="values"/> in which every secret value carries <c>hasStoredValue</c>: true when its slot
    /// is in <paramref name="stored"/>. The input is not changed.
    /// </summary>
    public static JsonObject WithStoredState(JsonObject values, EffectiveLayout layout, FieldTypeRegistry registry, IReadOnlySet<SecretSlot> stored)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(stored);
        var copy = (JsonObject)values.DeepClone();
        foreach (var (fieldKey, secret) in Secrets(copy, layout, registry))
        {
            secret[HasStoredValueProperty] = ObjectValue.IdOf(secret) is { } id && stored.Contains(new SecretSlot(fieldKey, id));
        }

        return copy;
    }

    private static IEnumerable<(string FieldKey, JsonObject Value)> Secrets(JsonObject values, EffectiveLayout layout, FieldTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(registry);
        foreach (var field in layout.AllFields)
        {
            var definition = field.Definition;
            if (!registry.TryGet(definition.Type, out var type))
            {
                continue;
            }

            switch (type, values[definition.Key])
            {
                case (SecretFieldType, JsonObject secret):
                    yield return (definition.Key, secret);
                    break;
                case (ListFieldType list, JsonArray items) when list.ItemTypeOf(definition) is SecretFieldType:
                    foreach (var item in items.OfType<JsonObject>())
                    {
                        yield return (definition.Key, item);
                    }

                    break;
            }
        }
    }
}
