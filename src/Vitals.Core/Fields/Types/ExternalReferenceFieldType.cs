using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class ExternalReferenceSettings
{
    /// <summary>Name of the other system, for example "ServiceNow CI". Prefills the value's source.</summary>
    public string? Source { get; init; }
}

/// <summary>Value: { id, source, externalId, name, url }. Used for ServiceNow CIs and similar IDs.</summary>
public sealed class ExternalReferenceFieldType : FieldTypeBase<ExternalReferenceSettings>
{
    private static readonly string[] Strings = ["source", "externalId", "name", "url"];

    public override string Key => "externalReference";

    public override string DisplayName => "External reference";

    public override string Description => "An ID in another system, such as a ServiceNow configuration item.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        var normalized = ObjectValue.Normalize(value, Strings);
        if (normalized is not JsonObject reference)
        {
            return normalized;
        }

        if (reference["externalId"] is null && reference["name"] is null && reference["url"] is null)
        {
            return null;
        }

        if (reference["source"] is null && SettingsOf(definition).Source?.Trim() is { Length: > 0 } source)
        {
            reference["source"] = source;
        }

        return reference;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject reference)
        {
            yield return Error(path, "Expected an external reference.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(reference, Strings, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(reference, Strings, [], path))
        {
            yield return error;
        }

        if (reference["externalId"] is null)
        {
            yield return Error(path.Property("externalId"), "Enter the ID.");
        }

        if (JsonRead.String(reference["url"]) is { } url && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("url"), Validators.HttpUrlMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "externalId"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "source", "externalId", "name");

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "externalId") is { Length: > 0 } id)
        {
            yield return IndexTerm.Of(IndexTermKind.ExternalId, id);
        }
    }

    /// <summary>The ID, its name under it, and its address.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (ObjectValue.Str(value, "externalId") is not { Length: > 0 } id)
        {
            return [];
        }

        List<ExportInline> inlines = [new TextRun(id, TextStyle.Mono)];
        if (ObjectValue.Str(value, "name") is { Length: > 0 } name)
        {
            inlines.AddRange([LineBreak.Instance, new TextRun(name, TextStyle.Muted)]);
        }

        if (ObjectValue.Str(value, "url") is { Length: > 0 } url)
        {
            inlines.AddRange([LineBreak.Instance, ExportValues.Link(url, url, TextStyle.Mono)]);
        }

        return ExportValues.Row(definition.Label, inlines);
    }
}
