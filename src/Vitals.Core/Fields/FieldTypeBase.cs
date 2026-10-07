using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Vitals.Core.Export;

namespace Vitals.Core.Fields;

/// <summary>
/// Base for field types with strongly typed settings.
/// Unknown settings are rejected, so a settings property must never be removed once shipped:
/// templates that still carry it would stop validating. Mark it obsolete instead.
/// </summary>
public abstract partial class FieldTypeBase<TSettings> : IFieldType
    where TSettings : class, new()
{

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
            return [DescribeSettingsError(ex, path)];
        }

        return ValidateParsedSettings(parsed, path);
    }

    public virtual JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => value?.DeepClone();

    public abstract IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context);

    public abstract bool HasValue(JsonNode? value, FieldDefinition definition);

    public virtual bool Understands(FieldDefinition definition) => true;

    public virtual IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) => [];

    public virtual IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) => [];

    /// <summary>By default the value's text beside the field's label.</summary>
    public virtual IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, ExportValues.Text(JsonRead.String(value)));

    protected virtual IEnumerable<FieldError> ValidateParsedSettings(TSettings settings, FieldPath path) => [];

    /// <summary>Settings for a definition; invalid settings fall back to defaults (they are reported on template save).</summary>
    protected TSettings SettingsOf(FieldDefinition definition)
    {
        TryGetSettings(definition, out var settings);
        return settings;
    }

    /// <summary>Like <see cref="SettingsOf"/>, but tells the caller whether the settings could be read (false: defaults were substituted).</summary>
    protected bool TryGetSettings(FieldDefinition definition, out TSettings settings)
    {
        try
        {
            settings = Parse(definition.Settings);
            return true;
        }
        catch (JsonException)
        {
            settings = new TSettings();
            return false;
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

    private static FieldError DescribeSettingsError(JsonException ex, FieldPath path)
    {
        // A wrong-typed value reports "$.name"; an unknown property is named in the message.
        var unknown = UnmappedPropertyPattern().Match(ex.Message);
        if (unknown.Success)
        {
            var name = unknown.Groups[1].Value;
            return new FieldError(path.Property(name), $"Unknown setting '{name}'.");
        }

        var segment = ex.Path?.TrimStart('$', '.');
        if (!string.IsNullOrEmpty(segment) && !segment.Contains('.') && !segment.Contains('['))
        {
            return new FieldError(path.Property(segment), "This setting has the wrong type.");
        }

        return new FieldError(path, "These settings are not valid.");
    }

    [GeneratedRegex("^The JSON property '([^']+)' could not be mapped")]
    private static partial Regex UnmappedPropertyPattern();

    private static TSettings Parse(JsonObject? settings) =>
        settings is null ? new TSettings() : settings.Deserialize<TSettings>(FieldSettings.SerializerOptions) ?? new TSettings();
}

public sealed class NoSettings
{
}
