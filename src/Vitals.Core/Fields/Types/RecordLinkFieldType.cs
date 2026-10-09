using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class RecordLinkSettings
{
    /// <summary>
    /// The link types (lookup codes) the field allows, or null for any. The edit page offers only these, and a value with
    /// another link type is an error (kept, and the edit page asks for another).
    /// </summary>
    public IReadOnlyList<string>? LinkTypes { get; init; }
}

/// <summary>
/// Value: { id, recordId, linkType }. A one-way reference inside a record's own content.
/// System-to-system relationships shown on both records use the RecordLinks table instead.
/// </summary>
public sealed class RecordLinkFieldType : FieldTypeBase<RecordLinkSettings>
{
    /// <summary>The longest list of allowed link types a field may have.</summary>
    public const int MaxLinkTypes = 50;

    /// <summary>The longest lookup code (the LookupValues table's Code column).</summary>
    public const int MaxCodeLength = 100;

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

        if (JsonRead.String(link["linkType"]) is { } linkType)
        {
            if (!context.IsKnownLinkType(linkType))
            {
                yield return Error(path.Property("linkType"), $"{linkType} is not a known link type.");
            }
            else if (SettingsOf(definition).LinkTypes is { } allowed && !allowed.Contains(linkType, StringComparer.OrdinalIgnoreCase))
            {
                yield return Error(path.Property("linkType"), "This field doesn’t allow this link type. Choose one it allows.");
            }
        }
    }

    protected override IEnumerable<FieldError> ValidateParsedSettings(RecordLinkSettings settings, FieldPath path)
    {
        if (settings.LinkTypes is not { } linkTypes)
        {
            yield break;
        }

        var listPath = path.Property("linkTypes");
        if (linkTypes.Count == 0)
        {
            yield return Error(listPath, "Allow at least one link type, or leave the setting out to allow them all.");
            yield break;
        }

        if (linkTypes.Count > MaxLinkTypes)
        {
            yield return Error(listPath, $"Allow at most {MaxLinkTypes} link types.");
            yield break;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < linkTypes.Count; i++)
        {
            var code = linkTypes[i];
            if (string.IsNullOrWhiteSpace(code) || code.Length > MaxCodeLength)
            {
                yield return Error(listPath.Index(i), "Choose a link type from the Link types list.");
            }
            else if (!seen.Add(code))
            {
                yield return Error(listPath.Index(i), "This link type is listed twice.");
            }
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
