using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, url, label }. A plain string is accepted as the url.</summary>
public sealed class UrlFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["url", "label"];

    public override string Key => "url";

    public override string DisplayName => "Link";

    public override string Description => "A web address with an optional label.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.IsString(value))
        {
            value = new JsonObject { ["url"] = JsonRead.String(value) };
        }

        return ObjectValue.Normalize(value, Strings);
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject link)
        {
            yield return Error(path, "Expected a link.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(link, Strings, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(link, Strings, [], path))
        {
            yield return error;
        }

        var url = JsonRead.String(link["url"]);
        if (url is null && JsonRead.String(link["label"]) is not null)
        {
            yield return Error(path.Property("url"), "Enter the address for this link.");
        }
        else if (url is not null && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("url"), Validators.HttpUrlMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "url"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "label", "url");
}
