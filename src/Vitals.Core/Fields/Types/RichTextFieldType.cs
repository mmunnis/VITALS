using System.Text.Json.Nodes;
using Vitals.Core.RichText;

namespace Vitals.Core.Fields.Types;

public sealed class RichTextFieldType : FieldTypeBase<NoSettings>
{
    public const int MaxLength = 200_000;

    public const int MaxDepth = 100;

    public override string Key => "richText";

    public override string DisplayName => "Rich text";

    public override string Description => "Formatted notes and procedures with headings, lists, links, code and tables.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (!JsonRead.IsString(value))
        {
            return value?.DeepClone();
        }

        var raw = JsonRead.String(value)!;
        if (raw.Length > MaxLength || RichTextSanitizer.EstimateDepth(raw) > MaxDepth)
        {
            // Too long or too deeply nested: skip parsing; Validate rejects it so it is never stored.
            return JsonValue.Create(raw);
        }

        var html = RichTextSanitizer.Sanitize(raw);
        var analysis = RichTextSanitizer.Analyze(html);
        var empty = analysis.PlainText.Length == 0 && !analysis.HasImage;
        return empty ? null : JsonValue.Create(html);
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var html = JsonRead.String(value);
        if (html is null)
        {
            yield return Error(path, "Expected formatted text.");
        }
        else if (html.Length > MaxLength)
        {
            yield return Error(path, "This text is too long.");
        }
        else if (RichTextSanitizer.EstimateDepth(html) > MaxDepth)
        {
            yield return Error(path, "This text is nested too deeply.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.String(value) is { Length: > 0 };

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } html && RichTextSanitizer.ToPlainText(html) is { Length: > 0 } text)
        {
            yield return new SearchText(text, SearchWeight.Long);
        }
    }
}
