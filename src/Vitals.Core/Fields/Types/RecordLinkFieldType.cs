using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

/// <summary>
/// Value: { id, recordId, linkType }. A one-way reference inside a record's own content.
/// System-to-system relationships shown on both records use the RecordLinks table instead.
/// </summary>
public sealed class RecordLinkFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["recordId", "linkType"];

    public override string Key => "recordLink";

    public override string DisplayName => "Link to a system";

    public override string Description => "A reference to another system or component in VITALS.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        var normalized = ObjectValue.Normalize(value, Strings);
        if (normalized is JsonObject link && JsonRead.Guid(link["recordId"]) is { } recordId)
        {
            link["recordId"] = recordId.ToString();
        }

        return normalized;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject link)
        {
            yield return Error(path, "Expected a link to a system.");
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

        if (JsonRead.Guid(link["recordId"]) is not { } recordId)
        {
            yield return Error(path.Property("recordId"), "Choose a system or component.");
        }
        else if (!context.RecordExists(recordId))
        {
            yield return Error(path.Property("recordId"), "The linked system or component no longer exists.");
        }

        if (JsonRead.String(link["linkType"]) is { } linkType && !context.IsKnownLinkType(linkType))
        {
            yield return Error(path.Property("linkType"), $"{linkType} is not a known link type.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) =>
        value is JsonObject link && JsonRead.Guid(link["recordId"]) is not null;

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "linkType") is { } linkType && !string.IsNullOrWhiteSpace(linkType))
        {
            yield return IndexTerm.Of(IndexTermKind.LinkType, linkType);
        }
    }

    /// <summary>The linked record's name and the link's type ("Riverton ERP · Depends on").</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonObject link || JsonRead.Guid(link["recordId"]) is not { } recordId)
        {
            return [];
        }

        List<ExportInline> inlines = context.RecordNames.TryGetValue(recordId, out var name)
            ? [new TextRun(name, TextStyle.Bold)]
            : [new TextRun("A record that no longer exists", TextStyle.Muted)];
        if (JsonRead.String(link["linkType"]) is { Length: > 0 } code)
        {
            inlines.Add(new TextRun($" · {context.LinkTypeLabels.GetValueOrDefault(code) ?? code}", TextStyle.Muted));
        }

        return ExportValues.Row(definition.Label, inlines);
    }
}
