using System.Text.Json.Nodes;
using Vitals.Core.Export;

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

    /// <summary>
    /// False when this build cannot fully interpret values of this definition (for example a list whose item type is not registered).
    /// Such values are read-only and carried forward from the stored record.
    /// </summary>
    bool Understands(FieldDefinition definition);

    IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition);

    IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition);

    IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition);

    /// <summary>
    /// The value as export blocks (sub-project 3 spec 4): usually one label-and-value row, a table for lists of servers
    /// and contacts, a card for a certificate or secret (only when <see cref="ExportContext.IncludeSensitive"/>), and
    /// nothing for no value. Renderers only ever see these blocks.
    /// </summary>
    IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context);
}
