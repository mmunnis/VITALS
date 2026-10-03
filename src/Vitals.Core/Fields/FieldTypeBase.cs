using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vitals.Core.Fields;

/// <summary>Base for field types with strongly typed settings.</summary>
public abstract class FieldTypeBase<TSettings> : IFieldType
    where TSettings : class, new()
{
    private static readonly JsonSerializerOptions SettingsOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public abstract string Key { get; }

    public abstract string DisplayName { get; }

    public abstract string Description { get; }

    public virtual bool IsSensitive => false;

    public virtual bool IsScalar => true;

    public Type SettingsType => typeof(TSettings);

    public IEnumerable<FieldError> ValidateSettings(JsonObject? settings, FieldPath path)
    {
        TSettings parsed;
        try
        {
            parsed = Parse(settings);
        }
        catch (JsonException ex)
        {
            return [new FieldError(path, $"Invalid settings: {ex.Message}")];
        }

        return ValidateParsedSettings(parsed, path);
    }

    public virtual JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => value?.DeepClone();

    public abstract IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context);

    public abstract bool HasValue(JsonNode? value, FieldDefinition definition);

    public virtual IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) => [];

    protected virtual IEnumerable<FieldError> ValidateParsedSettings(TSettings settings, FieldPath path) => [];

    /// <summary>Settings for a definition; invalid settings fall back to defaults (they are reported on template save).</summary>
    protected TSettings SettingsOf(FieldDefinition definition)
    {
        try
        {
            return Parse(definition.Settings);
        }
        catch (JsonException)
        {
            return new TSettings();
        }
    }

    /// <summary>Trims a string value; blank becomes null; non-strings are cloned so validation can report them.</summary>
    protected static JsonNode? NormalizeString(JsonNode? value)
    {
        if (!JsonRead.IsString(value))
        {
            return value?.DeepClone();
        }

        var s = JsonRead.TrimmedString(value);
        return s is null ? null : JsonValue.Create(s);
    }

    protected static FieldError Error(FieldPath path, string message) => new(path, message);

    private static TSettings Parse(JsonObject? settings) =>
        settings is null ? new TSettings() : settings.Deserialize<TSettings>(SettingsOptions) ?? new TSettings();
}

public sealed class NoSettings
{
}
