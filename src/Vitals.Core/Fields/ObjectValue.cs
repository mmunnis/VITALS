using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>Helpers for object-shaped values (contact, server, secret…). Every object value carries an "id".</summary>
internal static class ObjectValue
{
    public const string IdProperty = "id";

    /// <summary>Longest allowed value for a short text property of an object value.</summary>
    public const int ShortTextMax = 500;

    /// <summary>Longest allowed value for a long text property (notes) of an object value.</summary>
    public const int LongTextMax = 4000;

    /// <summary>
    /// Rebuilds an object keeping only known properties. Strings are trimmed (blank strings dropped).
    /// <paramref name="copyOther"/> copies non-string properties and returns true if it added content.
    /// Returns null when nothing meaningful remains. Non-object input is cloned so validation can report it.
    /// </summary>
    public static JsonNode? Normalize(
        JsonNode? value,
        IReadOnlyList<string> stringProperties,
        Func<JsonObject, JsonObject, bool>? copyOther = null)
    {
        if (value is null)
        {
            return null;
        }

        if (value is not JsonObject source)
        {
            return value.DeepClone();
        }

        var result = new JsonObject();
        var hasContent = false;
        foreach (var name in stringProperties)
        {
            var node = source[name];
            if (JsonRead.TrimmedString(node) is { } s)
            {
                result[name] = s;
                hasContent = true;
            }
            else if (node is not null && !JsonRead.IsString(node))
            {
                result[name] = node.DeepClone();
                hasContent = true;
            }
        }

        if (copyOther is not null && copyOther(source, result))
        {
            hasContent = true;
        }

        if (!hasContent)
        {
            return null;
        }

        result[IdProperty] = (JsonRead.Guid(source[IdProperty]) ?? Guid.NewGuid()).ToString();
        return result;
    }

    public static Guid? IdOf(JsonNode? value) => value is JsonObject o ? JsonRead.Guid(o[IdProperty]) : null;

    public static string? Str(JsonNode? value, string property) => value is JsonObject o ? JsonRead.String(o[property]) : null;

    public static IEnumerable<FieldError> WrongTypeErrors(JsonObject value, IEnumerable<string> stringProperties, FieldPath path)
    {
        foreach (var name in stringProperties)
        {
            if (value[name] is { } node && !JsonRead.IsString(node))
            {
                yield return new FieldError(path.Property(name), "Expected text.");
            }
        }
    }

    /// <summary>
    /// Reports text longer than the limit: <see cref="ShortTextMax"/> for the short properties,
    /// <see cref="LongTextMax"/> for the long ones. Non-string values are left to <see cref="WrongTypeErrors"/>.
    /// </summary>
    public static IEnumerable<FieldError> LengthErrors(
        JsonObject value,
        IEnumerable<string> shortProperties,
        IEnumerable<string> longProperties,
        FieldPath path)
    {
        foreach (var name in shortProperties)
        {
            if (TooLong(value, name, ShortTextMax))
            {
                yield return new FieldError(path.Property(name), $"Must be {ShortTextMax} characters or fewer.");
            }
        }

        foreach (var name in longProperties)
        {
            if (TooLong(value, name, LongTextMax))
            {
                yield return new FieldError(path.Property(name), $"Must be {LongTextMax} characters or fewer.");
            }
        }
    }

    private static bool TooLong(JsonObject value, string name, int max) =>
        JsonRead.String(value[name]) is { } text && text.Length > max;

    public static IEnumerable<SearchText> Short(JsonNode? value, params string[] properties)
    {
        foreach (var name in properties)
        {
            if (Str(value, name) is { Length: > 0 } s)
            {
                yield return new SearchText(s, SearchWeight.Short);
            }
        }
    }
}
