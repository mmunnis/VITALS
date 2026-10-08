using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Core.RichText;
using Vitals.Core.Search;
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Templates;

namespace Vitals.Data.Search;

/// <summary>
/// The search documents of systems, read from the database (sub-project 4 spec 4a, "What is indexed"): for each
/// system and each of its components, the record itself (name, aliases, short description, owner), every field value
/// (a list's items one by one), every knowledge entry, and every attachment (its name, and each page of its text).
/// The words come from each field type's <c>GetSearchText</c> and the exact terms from its <c>GetIndexTerms</c>, so a
/// new field type is searchable with no change here. Secret values are never read: a secret contributes only what
/// every reader sees (its name, what uses it, where it lives). A record whose values can't be read is still indexed
/// by its name, and an entry or file that fails is left out, each logged, so one bad row never stops indexing.
/// </summary>
public sealed class SearchDocumentSource(VitalsDbContext db, FieldTypeRegistry registry, ILogger<SearchDocumentSource> logger)
{
    /// <summary>Every system's id, in a fixed order, for a rebuild.</summary>
    public async Task<IReadOnlyList<Guid>> SystemIdsAsync(CancellationToken cancellationToken = default) =>
        await db.Records.OfType<SystemRecord>().AsNoTracking().OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(cancellationToken);

    /// <summary>The systems the given records belong to: a system's own id, a component's system.</summary>
    public async Task<IReadOnlyList<Guid>> SystemsOfAsync(IReadOnlyCollection<Guid> recordIds, CancellationToken cancellationToken = default)
    {
        var ids = recordIds.Distinct().ToList();
        var rows = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id)
            .ToListAsync(cancellationToken);
        return [.. rows.Distinct()];
    }

    /// <summary>Every document of these systems and their components. A system that doesn't exist has none.</summary>
    public async Task<IReadOnlyList<SearchDocument>> ForSystemsAsync(IReadOnlyCollection<Guid> systemIds, CancellationToken cancellationToken = default)
    {
        var ids = systemIds.Distinct().ToList();
        var records = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id) || (r is ComponentRecord && ids.Contains(((ComponentRecord)r).SystemId)))
            .ToListAsync(cancellationToken);
        if (records.Count == 0)
        {
            return [];
        }

        var byId = records.ToDictionary(r => r.Id);
        var recordIds = byId.Keys.ToList();
        var templateIds = records.Select(r => r.TemplateId).Distinct().ToList();
        var definitions = (await db.TemplateVersions
                .AsNoTracking()
                .Where(v => templateIds.Contains(v.TemplateId))
                .Select(v => new { v.TemplateId, v.Version, v.Definition })
                .ToListAsync(cancellationToken))
            .ToDictionary(v => (v.TemplateId, v.Version), v => v.Definition);
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => recordIds.Contains(k.RecordId)).ToListAsync(cancellationToken);
        var attachments = await db.Attachments.AsNoTracking().Where(a => recordIds.Contains(a.RecordId)).ToListAsync(cancellationToken);
        var attachmentIds = attachments.Select(a => a.Id).ToList();
        var texts = (await db.AttachmentText.AsNoTracking().Where(t => attachmentIds.Contains(t.AttachmentId) && t.Text != null).ToListAsync(cancellationToken))
            .ToLookup(t => t.AttachmentId);

        var documents = new List<SearchDocument>();
        var infos = new Dictionary<Guid, SearchRecord>();
        foreach (var record in records)
        {
            try
            {
                var definition = definitions.TryGetValue((record.TemplateId, record.TemplateVersion), out var json)
                    ? TemplateDefinitionJson.Deserialize(json)
                    : new TemplateDefinition();
                var document = RecordDocument.FromJson(record.Document);
                var layout = EffectiveLayout.Build(definition, document);
                var info = infos[record.Id] = Info(record, byId, layout, document);
                var made = new List<SearchDocument> { RecordDocumentOf(record, info) };
                made.AddRange(FieldDocuments(record, info, layout, document));
                documents.AddRange(made);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One record that can't be read (a document or template hand-edited badly, a field type that fails)
                // must not stop every other change from being indexed: it is searchable by its name only.
                logger.LogWarning(ex, "The search documents of record {RecordId} could not be made from its values; it is searchable by its name only.", record.Id);
                var info = infos[record.Id] = Info(record, byId, null, null);
                documents.Add(RecordDocumentOf(record, info));
            }
        }

        documents.AddRange(entries.SelectMany(entry => Safely(entry.Id, () => [KnowledgeDocument(entry, infos[entry.RecordId])])));
        documents.AddRange(attachments.SelectMany(attachment => Safely(attachment.Id, () => [.. AttachmentDocuments(attachment, infos[attachment.RecordId], texts[attachment.Id])])));
        return documents;
    }

    /// <summary>The documents <paramref name="make"/> makes, or none (logged) when it fails.</summary>
    private IEnumerable<SearchDocument> Safely(Guid id, Func<List<SearchDocument>> make)
    {
        try
        {
            return make();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The search document of {Id} could not be made; it is left out of search until it changes.", id);
            return [];
        }
    }

    /// <summary>The record as documents carry it; its environments are the environment codes of its own servers.</summary>
    private SearchRecord Info(RecordEntity record, Dictionary<Guid, RecordEntity> byId, EffectiveLayout? layout, RecordDocument? document)
    {
        var component = record as ComponentRecord;
        var system = component is null ? (SystemRecord)record : byId.GetValueOrDefault(component.SystemId) as SystemRecord;
        var parent = component?.ParentComponentId is { } parentId ? byId.GetValueOrDefault(parentId) : null;
        var environments = layout is null || document is null ? [] : layout.AllFields
            .Where(f => document.Values[f.Definition.Key] is not null && registry.TryGet(f.Definition.Type, out _))
            .SelectMany(f => registry.Get(f.Definition.Type).GetIndexTerms(document.Values[f.Definition.Key], f.Definition))
            .Where(t => t.Kind == IndexTermKind.Environment)
            .Select(t => t.Value)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
        return new SearchRecord(
            record.Id,
            record.Name,
            component is null,
            system?.Id ?? component!.SystemId,
            system?.Name ?? string.Empty,
            parent?.Id,
            parent?.Name,
            system?.TypeCode?.ToLowerInvariant(),
            system?.ClassCode?.ToLowerInvariant(),
            record.TemplateId,
            record.OwnerName,
            environments,
            record.IsArchived);
    }

    private static SearchDocument RecordDocumentOf(RecordEntity record, SearchRecord info)
    {
        var kind = record is SystemRecord ? SearchPartKind.SystemName : SearchPartKind.ComponentName;
        var parts = new List<SearchPart> { new(kind, "Name", record.Name) };
        parts.AddRange(record.Aliases.Select(alias => new SearchPart(kind, "Alias", alias)));
        if (record.ShortDescription is { Length: > 0 } shortDescription)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Short description", shortDescription));
        }

        if (record.OwnerName is { Length: > 0 } owner)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Owner", owner));
        }

        return new SearchDocument
        {
            Id = $"record:{record.Id}",
            Kind = record is SystemRecord ? SearchHitKind.System : SearchHitKind.Component,
            Record = info,
            Title = record.Name,
            Parts = parts,
            Date = record.UpdatedAt,
        };
    }

    /// <summary>A document for each field value, and for each item of a list; values with no words and no exact terms have none.</summary>
    private IEnumerable<SearchDocument> FieldDocuments(RecordEntity record, SearchRecord info, EffectiveLayout layout, RecordDocument document)
    {
        foreach (var section in layout.Sections)
        {
            foreach (var field in section.Fields)
            {
                var definition = field.Definition;
                var value = document.Values[definition.Key];
                if (value is null || !registry.TryGet(definition.Type, out var type))
                {
                    continue;
                }

                if (type is ListFieldType list && list.ItemTypeOf(definition) is not null)
                {
                    var index = 0;
                    foreach (var (item, itemType, itemDefinition) in list.ItemsOf(value, definition))
                    {
                        var itemId = item is JsonObject itemObject && itemObject["id"] is JsonValue idValue && idValue.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id) ? id : (Guid?)null;
                        if (FieldDocument(record, info, section, definition, itemType, itemDefinition, item, itemId, $"{itemId?.ToString() ?? index.ToString(System.Globalization.CultureInfo.InvariantCulture)}") is { } itemDocument)
                        {
                            yield return itemDocument;
                        }

                        index++;
                    }
                }
                else if (FieldDocument(record, info, section, definition, type, definition, value, null, null) is { } fieldDocument)
                {
                    yield return fieldDocument;
                }
            }
        }
    }

    private static SearchDocument? FieldDocument(
        RecordEntity record,
        SearchRecord info,
        EffectiveSection section,
        FieldDefinition field,
        IFieldType type,
        FieldDefinition definition,
        JsonNode? value,
        Guid? itemId,
        string? itemKey)
    {
        var texts = type.GetSearchText(value, definition).Where(t => !string.IsNullOrWhiteSpace(t.Text)).ToList();
        var reason = $"In {field.Label}";
        var parts = texts.Select(t => new SearchPart(t.Weight == SearchWeight.Short ? SearchPartKind.Short : SearchPartKind.Long, reason, t.Text)).ToList();
        var exact = type.GetIndexTerms(value, definition)
            .SelectMany(t => t.Kind switch
            {
                IndexTermKind.Host => ExactTerms.Hosts(t.Value),
                IndexTermKind.Ip => [ExactTerms.Ip(t.Value)],
                IndexTermKind.ExternalId => [ExactTerms.External(t.Value)],
                _ => Enumerable.Empty<ExactTerm?>(),
            })
            .Concat(texts.Where(t => t.Weight == SearchWeight.Short).Select(t => ExactTerms.Thumbprint(t.Text)))
            .OfType<ExactTerm>()
            // Whole names before first labels: a host named as one (an alias "app01") is that host, not another's start.
            .OrderBy(t => t.Of is not null)
            .DistinctBy(t => t.Term)
            .ToList();
        if (parts.Count == 0 && exact.Count == 0)
        {
            return null;
        }

        var itemTitle = itemKey is null ? null : texts.FirstOrDefault(t => t.Weight == SearchWeight.Short)?.Text;
        return new SearchDocument
        {
            Id = itemKey is null ? $"field:{record.Id}:{field.Key}" : $"field:{record.Id}:{field.Key}:{itemKey}",
            Kind = SearchHitKind.Field,
            Record = info,
            Title = itemTitle ?? field.Label,
            Parts = parts,
            Exact = exact,
            Field = new SearchFieldInfo(field.Key, field.Label, section.Section.Title, definition.Type, itemId, itemTitle, HostOf(type, value)),
            Date = record.UpdatedAt,
        };
    }

    /// <summary>
    /// The host a server or host name value names: a server's host with its DNS aliases, environment and addresses as
    /// written, or the host name itself. Null for any other value, and for a server with no host.
    /// </summary>
    private static SearchHostInfo? HostOf(IFieldType type, JsonNode? value) => type switch
    {
        ServerFieldType when value is JsonObject server && Text(server["host"]) is { } host =>
            new SearchHostInfo(host, Texts(server["aliases"]), Text(server["environment"]), Texts(server["ips"])),
        HostNameFieldType when Text(value) is { } name => new SearchHostInfo(name, [], null, []),
        _ => null,
    };

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private static List<string> Texts(JsonNode? node) => node is JsonArray items ? [.. items.Select(Text).OfType<string>()] : [];

    private static SearchDocument KnowledgeDocument(KnowledgeEntryEntity entry, SearchRecord info)
    {
        var parts = new List<SearchPart> { new(SearchPartKind.KnowledgeTitle, "KB title", entry.Title) };
        if (entry.Tags.Count > 0)
        {
            parts.Add(new SearchPart(SearchPartKind.Short, "Tags", string.Join(", ", entry.Tags)));
        }

        foreach (var (label, html) in new[] { ("Symptoms", entry.Symptoms), ("Cause", entry.Cause), ("Solution", entry.Solution) })
        {
            if (html is { Length: > 0 } && RichTextSanitizer.ToPlainText(html) is { Length: > 0 } text)
            {
                parts.Add(new SearchPart(SearchPartKind.Long, $"In {label.ToLowerInvariant()}", text));
            }
        }

        var number = KnowledgeEntryService.FormatNumber(entry.Number);
        return new SearchDocument
        {
            Id = $"kb:{entry.Id}",
            Kind = SearchHitKind.KnowledgeEntry,
            Record = info,
            Title = entry.Title,
            Parts = parts,
            Exact = [ExactTerms.Knowledge(entry.Number)],
            Knowledge = new SearchKnowledgeInfo(entry.Id, entry.Number, number, entry.Title),
            Date = entry.CreatedAt,
        };
    }

    /// <summary>The file's name, then each page, sheet or slide with text.</summary>
    private static IEnumerable<SearchDocument> AttachmentDocuments(AttachmentEntity attachment, SearchRecord info, IEnumerable<AttachmentTextEntity> pages)
    {
        yield return new SearchDocument
        {
            Id = $"file:{attachment.Id}",
            Kind = SearchHitKind.Attachment,
            Record = info,
            Title = attachment.FileName,
            Parts = [new SearchPart(SearchPartKind.Short, "File name", attachment.FileName)],
            Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, 0, null, attachment.SizeBytes),
            Date = attachment.UploadedAt,
        };

        var extension = FileTypes.ExtensionOf(attachment.FileName);
        foreach (var page in pages.Where(p => p.Page > 0 && !string.IsNullOrWhiteSpace(p.Text)).OrderBy(p => p.Page))
        {
            yield return new SearchDocument
            {
                Id = $"file:{attachment.Id}:{page.Page}",
                Kind = SearchHitKind.Attachment,
                Record = info,
                Title = attachment.FileName,
                Parts = [new SearchPart(SearchPartKind.Long, PageReason(attachment.FileName, extension, page), page.Text!)],
                Attachment = new SearchAttachmentInfo(attachment.Id, attachment.FileName, page.Page, page.Name, attachment.SizeBytes),
                Date = attachment.UploadedAt,
            };
        }
    }

    /// <summary>"In runbook.pdf, page 3", "In servers.xlsx, sheet Contacts", "In overview.pptx, slide 2", or "In notes.txt".</summary>
    private static string PageReason(string fileName, string extension, AttachmentTextEntity page) => extension switch
    {
        "pdf" or "docx" => $"In {fileName}, page {page.Page}",
        "xlsx" => page.Name is { Length: > 0 } name ? $"In {fileName}, sheet {name}" : $"In {fileName}, sheet {page.Page}",
        "pptx" => $"In {fileName}, slide {page.Page}",
        _ => $"In {fileName}",
    };
}
