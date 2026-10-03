using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { attachmentIds: [guid…] }. Files themselves live in the Attachments table and on disk.</summary>
public sealed class AttachmentFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "attachment";

    public override string DisplayName => "Attachment";

    public override string Description => "Files such as diagrams, PDFs and images. Images show inline.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonObject source || source["attachmentIds"] is not JsonArray ids)
        {
            return value?.DeepClone();
        }

        var distinct = ids.Select(JsonRead.TrimmedString).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0)
        {
            return null;
        }

        return new JsonObject
        {
            ["attachmentIds"] = new JsonArray(distinct.Select(id => (JsonNode?)JsonValue.Create(id)).ToArray()),
        };
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject attachment || attachment["attachmentIds"] is not JsonArray ids)
        {
            yield return Error(path, "Expected a list of attachments.");
            yield break;
        }

        for (var i = 0; i < ids.Count; i++)
        {
            var itemPath = path.Property("attachmentIds").Index(i);
            if (JsonRead.Guid(ids[i]) is not { } id)
            {
                yield return Error(itemPath, "Expected an attachment id.");
            }
            else if (!context.IsRecordAttachment(id))
            {
                yield return Error(itemPath, "This attachment does not belong to this record.");
            }
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) =>
        value is JsonObject attachment && attachment["attachmentIds"] is JsonArray { Count: > 0 };
}
