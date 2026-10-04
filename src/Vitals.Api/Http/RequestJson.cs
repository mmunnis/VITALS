using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Api.Http;

/// <summary>
/// Checks the free-form JSON in a request (a record's <c>values</c>, a field's <c>settings</c>) before a service sees it.
/// System.Text.Json reads a <see cref="JsonObject"/> lazily: a key that appears twice only throws when the object is
/// first used, deep inside a service (a 500), and an object nobody reads is written back with both copies. Each check
/// uses every object in the tree now and turns a repeated key into an error at the request's own path, as the
/// preferences service does for its body.
/// </summary>
public static class RequestJson
{
    public const string RepeatedKeyMessage = "A key appears twice in the same object. Send each key once.";

    /// <summary>An error at <paramref name="path"/> when any object in <paramref name="node"/> repeats a key; otherwise null.</summary>
    public static FieldError? RepeatedKey(JsonNode? node, string path)
    {
        try
        {
            Materialize(node);
            return null;
        }
        catch (ArgumentException)
        {
            return new FieldError(path, RepeatedKeyMessage);
        }
    }

    /// <summary>Errors at <c>{path}[i].settings</c> for the field definitions whose settings repeat a key.</summary>
    public static IEnumerable<FieldError> RepeatedKeysInSettings(IReadOnlyList<FieldDefinition>? fields, string path) =>
        (fields ?? [])
            .Select((field, i) => RepeatedKey(field?.Settings, $"{path}[{i}].settings"))
            .OfType<FieldError>();

    private static void Materialize(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                _ = obj.Count;
                foreach (var property in obj)
                {
                    Materialize(property.Value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Materialize(item);
                }

                break;
        }
    }
}
