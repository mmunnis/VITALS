using System.Text.Json.Nodes;
using Vitals.Core.Export;
using Vitals.Core.RichText;

namespace Vitals.Core.Fields.Types;

public sealed class RichTextFieldType : FieldTypeBase<NoSettings>
{
    public const int MaxLength = 200_000;

    public const int MaxDepth = 100;

    private const string RejectedKey = "rejected";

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

        var result = RichTextSanitizer.Process(JsonRead.String(value)!, MaxLength, MaxDepth);
        if (result.Problem != RichTextProblem.None)
        {
            // A non-string marker, so rejected markup can never be persisted by accident. Validate turns it into an error.
            return new JsonObject { [RejectedKey] = result.Problem.ToString() };
        }

        var empty = result.PlainText.Length == 0 && !result.HasImage;
        return empty ? null : JsonValue.Create(result.Html);
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is JsonObject marker && JsonRead.String(marker[RejectedKey]) is { } problem)
        {
            yield return Error(path, problem switch
            {
                nameof(RichTextProblem.TooLong) => "This text is too long.",
                nameof(RichTextProblem.TooDeep) => "This text is nested too deeply.",
                _ => "This text is too complex to process.",
            });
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
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.String(value) is { Length: > 0 };

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } html && RichTextSanitizer.ToPlainText(html) is { Length: > 0 } text)
        {
            yield return new SearchText(text, SearchWeight.Long);
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        RichTextBlocks.Convert(JsonRead.String(value), context) is { Count: > 0 } blocks ? [new KeyValueBlock([new KeyValueRow(definition.Label, blocks)])] : [];
}
