using System.Text.Json.Nodes;
using Vitals.Core.Export;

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
        if (value is not JsonObject source)
        {
            return value?.DeepClone();
        }

        switch (source["attachmentIds"])
        {
            case null:
                return null;
            case JsonArray ids:
                var seen = new HashSet<Guid>();
                var items = new List<JsonNode?>();
                foreach (var item in ids)
                {
                    if (JsonRead.Guid(item) is { } id)
                    {
                        if (seen.Add(id))
                        {
                            items.Add(JsonValue.Create(id.ToString()));
                        }
                    }
                    else if (JsonRead.IsString(item) && JsonRead.TrimmedString(item) is null)
                    {
                        // blank entries carry nothing
                    }
                    else if (item is not null)
                    {
                        items.Add(JsonRead.TrimmedString(item) is { } text ? JsonValue.Create(text) : item.DeepClone());
                    }
                }

                return items.Count == 0 ? null : new JsonObject { ["attachmentIds"] = new JsonArray(items.ToArray()) };
            default:
                return value.DeepClone();
        }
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

    /// <summary>The files' names; the files themselves are in the Attachments section when attachments are included.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonObject attachment || attachment["attachmentIds"] is not JsonArray ids)
        {
            return [];
        }

        var names = ids
            .Select(JsonRead.Guid)
            .OfType<Guid>()
            .Select(id => context.Attachments.TryGetValue(id, out var file)
                ? (IReadOnlyList<ExportInline>)[new TextRun(file.FileName, TextStyle.Mono)]
                : [new TextRun("A file that is no longer attached", TextStyle.Muted)]);
        return ExportValues.Row(definition.Label, ExportValues.Lines(names));
    }
}
