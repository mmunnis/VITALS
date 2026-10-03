using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>
/// One kind of field. Adding a type means adding one class (and later one Angular editor).
/// Callers always <see cref="Normalize"/> a value before calling the other methods.
/// </summary>
public interface IFieldType
{
    string Key { get; }

    string DisplayName { get; }

    /// <summary>Shown in the "Add field" picker.</summary>
    string Description { get; }

    /// <summary>Governs exports and value display only; sensitive types still contribute non-secret text to search.</summary>
    bool IsSensitive { get; }

    /// <summary>True when the type may be a table column.</summary>
    bool IsScalar { get; }

    Type SettingsType { get; }

    IEnumerable<FieldError> ValidateSettings(JsonObject? settings, FieldPath path);

    /// <summary>Returns a new, detached node: trimmed, unknown properties removed, ids assigned. Null means "no value".</summary>
    JsonNode? Normalize(JsonNode? value, FieldDefinition definition);

    IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context);

    /// <summary>Used for the required flag (a completeness rule, never a save blocker).</summary>
    bool HasValue(JsonNode? value, FieldDefinition definition);

    IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition);

    IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition);

    IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition);
}
