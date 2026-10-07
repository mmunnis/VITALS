using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Vitals.Core;
using Vitals.Core.Export;

namespace Vitals.Export.Json;

/// <summary>
/// The JSON export (sub-project 3 spec 3a): the record written directly from the stored data, in an envelope that names
/// its schema, <see cref="SchemaId"/>, so it stays complete and can be imported later. Components, knowledge entries
/// and attachments appear only when chosen; attachments are metadata with their SHA-256, never file contents; secrets
/// carry <c>hasStoredValue</c>, never a value. The JSON Schema is <see cref="Schema"/>; changing the format means a new
/// version.
/// </summary>
public static class JsonExporter
{
    public const string SchemaId = "vitals.export/v1";

    public const string ContentType = "application/json; charset=utf-8";

    private const string SchemaResource = "Vitals.Export.vitals.export.v1.schema.json";

    /// <summary>Letters of every language stay readable; quotes, angle brackets and control characters are escaped.</summary>
    private static readonly JsonSerializerOptions Written = new(VitalsJson.Options)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private static readonly Lazy<string> SchemaText = new(() =>
    {
        using var stream = typeof(JsonExporter).Assembly.GetManifestResourceStream(SchemaResource)
            ?? throw new InvalidOperationException("The JSON export's schema is missing from the Vitals.Export assembly.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    });

    /// <summary>The JSON Schema of version 1 (draft-07), as it is kept in the repository.</summary>
    public static string Schema => SchemaText.Value;

    public static RenderedExport Render(ExportBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var json = Envelope(bundle).ToJsonString(Written);
        return new RenderedExport(
            ExportFileNames.For(bundle.Data.Record.Name, bundle.Facts.Day, "json"),
            ContentType,
            Encoding.UTF8.GetBytes(json + "\n"));
    }

    /// <summary>How every JSON export is written: indented, letters of every language readable, the rest escaped.</summary>
    internal static JsonWriterOptions WriterOptions => new() { Indented = true, Encoder = Written.Encoder };

    /// <summary>The envelope: schema, when, by whom, the options, whether it holds sensitive fields, then the content.</summary>
    public static JsonObject Envelope(ExportBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var facts = bundle.Facts;
        var options = facts.Options;
        var data = bundle.Data;
        var isSystem = data.Record.Kind == "system";
        var envelope = new JsonObject
        {
            ["schema"] = SchemaId,
            ["exportedAt"] = facts.ExportedAt,
            ["exportedBy"] = facts.ExportedBy,
            ["options"] = new JsonObject
            {
                ["format"] = ExportFormats.Name(options.Format),
                ["includeComponents"] = isSystem && options.IncludeComponents,
                ["includeKnowledge"] = options.IncludeKnowledge,
                ["includeAttachments"] = options.IncludeAttachments,
                ["includeSensitive"] = options.IncludeSensitive,
            },
            ["containsSensitive"] = facts.ContainsSensitive,
            ["record"] = Record(data.Record),
        };

        if (isSystem && options.IncludeComponents)
        {
            envelope["components"] = new JsonArray([.. data.Components.Select(c => (JsonNode)Record(c))]);
        }

        if (options.IncludeKnowledge)
        {
            envelope["knowledgeEntries"] = new JsonArray([.. data.KnowledgeEntries.Select(k => (JsonNode)Knowledge(k))]);
        }

        envelope["links"] = new JsonArray([.. data.Links.Select(l => (JsonNode)Link(l))]);
        if (options.IncludeAttachments)
        {
            envelope["attachments"] = new JsonArray([.. data.Attachments.Select(a => (JsonNode)Attachment(a))]);
        }

        return envelope;
    }

    private static JsonObject Record(ExportedRecord record)
    {
        var json = new JsonObject
        {
            ["id"] = record.Id,
            ["kind"] = record.Kind,
        };
        Add(json, "systemId", record.SystemId);
        Add(json, "parentComponentId", record.ParentComponentId);
        if (record.Kind == "component")
        {
            json["sortOrder"] = record.SortOrder;
        }

        json["name"] = record.Name;
        Add(json, "shortDescription", record.ShortDescription);
        json["aliases"] = new JsonArray([.. record.Aliases.Select(a => (JsonNode?)a)]);
        Add(json, "typeCode", record.TypeCode);
        Add(json, "classCode", record.ClassCode);
        Add(json, "ownerName", record.OwnerName);
        Add(json, "ownerEmail", record.OwnerEmail);
        json["template"] = new JsonObject { ["id"] = record.TemplateId, ["name"] = record.TemplateName, ["version"] = record.TemplateVersion };
        json["values"] = record.Values.DeepClone();
        json["extraSections"] = JsonSerializer.SerializeToNode(record.ExtraSections, VitalsJson.Options);
        json["extraFields"] = JsonSerializer.SerializeToNode(record.ExtraFields, VitalsJson.Options);
        Add(json, "lastReviewedAt", record.LastReviewedAt);
        Add(json, "lastReviewedBy", record.LastReviewedBy);
        json["nextReviewDue"] = record.NextReviewDue.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        json["isArchived"] = record.IsArchived;
        json["createdAt"] = record.CreatedAt;
        json["createdBy"] = record.CreatedBy;
        json["updatedAt"] = record.UpdatedAt;
        json["updatedBy"] = record.UpdatedBy;
        return json;
    }

    private static JsonObject Knowledge(ExportedKnowledgeEntry entry)
    {
        var json = new JsonObject
        {
            ["id"] = entry.Id,
            ["number"] = entry.Number,
            ["displayNumber"] = entry.DisplayNumber,
            ["recordId"] = entry.RecordId,
            ["title"] = entry.Title,
        };
        Add(json, "symptoms", entry.Symptoms);
        Add(json, "cause", entry.Cause);
        json["solution"] = entry.Solution;
        json["tags"] = new JsonArray([.. entry.Tags.Select(t => (JsonNode?)t)]);
        json["createdAt"] = entry.CreatedAt;
        json["createdBy"] = entry.CreatedBy;
        json["updatedAt"] = entry.UpdatedAt;
        json["updatedBy"] = entry.UpdatedBy;
        return json;
    }

    private static JsonObject Link(ExportedLink link)
    {
        var json = new JsonObject
        {
            ["id"] = link.Id,
            ["fromRecordId"] = link.FromRecordId,
            ["toRecordId"] = link.ToRecordId,
            ["linkTypeCode"] = link.LinkTypeCode,
        };
        Add(json, "note", link.Note);
        return json;
    }

    private static JsonObject Attachment(ExportAttachment attachment) => new()
    {
        ["id"] = attachment.Id,
        ["recordId"] = attachment.RecordId,
        ["fileName"] = attachment.FileName,
        ["contentType"] = attachment.ContentType,
        ["sizeBytes"] = attachment.SizeBytes,
        ["sha256"] = attachment.Sha256,
        ["uploadedAt"] = attachment.UploadedAt,
        ["uploadedBy"] = attachment.UploadedBy,
    };

    private static void Add<T>(JsonObject json, string name, T? value)
    {
        if (value is not null)
        {
            json[name] = JsonValue.Create(value);
        }
    }
}
