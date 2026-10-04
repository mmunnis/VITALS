using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class TextSettings
{
    public int? MaxLength { get; init; }

    /// <summary>Editor hint only; not enforced on the server.</summary>
    public bool Multiline { get; init; }
}

public sealed class TextFieldType : FieldTypeBase<TextSettings>
{
    public const int DefaultMaxLength = 4000;
    public const int ShortTextLimit = 200;

    public override string Key => "text";

    public override string DisplayName => "Text";

    public override string Description => "Plain text, on one line or several.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var s = JsonRead.String(value);
        if (s is null)
        {
            yield return Error(path, "Expected text.");
            yield break;
        }

        var max = SettingsOf(definition).MaxLength ?? DefaultMaxLength;
        if (s.Length > max)
        {
            yield return Error(path, $"Must be {max} characters or fewer.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(JsonRead.String(value));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return new SearchText(s, s.Length <= ShortTextLimit ? SearchWeight.Short : SearchWeight.Long);
        }
    }

    protected override IEnumerable<FieldError> ValidateParsedSettings(TextSettings settings, FieldPath path)
    {
        if (settings.MaxLength is < 1)
        {
            yield return Error(path.Property("maxLength"), "Must be at least 1.");
        }
        else if (settings.MaxLength > TextFieldType.DefaultMaxLength)
        {
            yield return Error(path.Property("maxLength"), $"Must be at most {TextFieldType.DefaultMaxLength}.");
        }
    }
}
