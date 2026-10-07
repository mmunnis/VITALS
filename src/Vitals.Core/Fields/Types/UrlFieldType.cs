using System.Text.Json.Nodes;
using Vitals.Core.Export;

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

    /// <summary>
    /// The label, then the address as a link (an address that isn't http or https stays text); a label that is the address
    /// without its scheme is the link's text.
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, Inlines(value));

    internal static IReadOnlyList<ExportInline> Inlines(JsonNode? value)
    {
        if (ObjectValue.Str(value, "url") is not { Length: > 0 } url)
        {
            return [];
        }

        // A label that is just the address without its scheme (support.northwind.example) names the link itself.
        var label = ObjectValue.Str(value, "label")?.Trim();
        var bare = url.Trim();
        bare = bare[(bare.IndexOf("://", StringComparison.Ordinal) is var at and >= 0 ? at + 3 : 0)..].TrimEnd('/');
        if (string.IsNullOrEmpty(label) || string.Equals(label, url.Trim(), StringComparison.Ordinal))
        {
            return [ExportValues.Link(url, url, TextStyle.Mono)];
        }

        return string.Equals(label, bare, StringComparison.OrdinalIgnoreCase)
            ? [ExportValues.Link(url, label)]
            : [new TextRun(label), LineBreak.Instance, ExportValues.Link(url, url, TextStyle.Mono)];
    }
}
