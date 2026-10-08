using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;

namespace Vitals.Data.Export;

/// <summary>
/// Builds one export of a system or component from the stored record (sub-project 3 spec 4): the
/// <see cref="ExportDocument"/> every format but JSON renders, and the <see cref="ExportData"/> JSON writes. It reads the
/// record through <see cref="RecordService"/>, the chosen components, knowledge entries, links and attachments through
/// their services, and attachment files through <see cref="AttachmentService"/> (the attachment store), images capped
/// per image and per export. It never reads a secret's value: a secret only says whether a value is stored, as every
/// record read does. Sensitive fields (secrets and certificates) are left out unless chosen, and the document then says
/// so. <see cref="AuditAsync"/> writes the <c>Export</c> audit event once the file is made.
/// </summary>
public sealed class ExportBuilder(
    VitalsDbContext db,
    RecordService records,
    KnowledgeEntryService knowledge,
    LinkService links,
    AttachmentService attachments,
    FieldTypeRegistry registry,
    ReviewScheduleService reviewSchedule,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<ExportBuilder> logger)
{
    public const string LeftOutTitle = "Certificates and secrets were left out of this export.";

    public async Task<OperationResult<ExportBundle>> BuildAsync(Guid recordId, ExportOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var read = await records.GetAsync(recordId, null, cancellationToken);
        if (!read.IsOk)
        {
            return OperationResult<ExportBundle>.NotFound(read.Message!);
        }

        var record = read.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var isSystem = record.Kind == RecordKind.System;
        var includeComponents = isSystem && options.IncludeComponents;

        var components = new List<RecordDetails>();
        foreach (var node in includeComponents ? InTreeOrder(record.Components) : [])
        {
            if ((await records.GetAsync(node.Id, RecordKind.Component, cancellationToken)) is { IsOk: true } component)
            {
                components.Add(component.Value);
            }
        }

        var lookups = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemType || l.Category == LookupCategories.LinkType)
            .ToListAsync(cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var classCode = isSystem
            ? record.ClassCode
            : await db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => s.Id == record.SystemId).Select(s => s.ClassCode).SingleOrDefaultAsync(cancellationToken);

        var entries = options.IncludeKnowledge
            ? (await knowledge.ListForRecordAsync(record.Id, includeComponents: true, cancellationToken)).Value ?? []
            : [];
        var linkViews = (await links.ListForRecordAsync(record.Id, includeComponents, cancellationToken)).Value ?? [];
        var others = await OthersAsync(linkViews, cancellationToken);

        var exported = new[] { record }.Concat(components).ToList();
        var files = await AttachmentsAsync(exported, options, cancellationToken);
        var names = await RecordNamesAsync(exported, cancellationToken);
        var linkTypes = LinkService.ByCode(lookups.Where(l => l.Category == LookupCategories.LinkType)).ToDictionary(t => t.Key, t => t.Value.Label, StringComparer.OrdinalIgnoreCase);
        ExportContext ContextFor(RecordDetails r) => new()
        {
            Today = today,
            IncludeSensitive = options.IncludeSensitive,
            IncludeAttachments = options.IncludeAttachments,
            Attachments = files.Where(f => f.RecordId == r.Id).ToDictionary(f => f.Id),
            RecordNames = names,
            LinkTypeLabels = linkTypes,
        };

        var leftOut = false;
        var sections = new List<ExportSection>();
        foreach (var section in Sections(record, ContextFor(record), options, pinnedInTitle: true))
        {
            leftOut |= section.LeftOut;
            if (section.Section is { } shown)
            {
                sections.Add(shown);
            }
            else if (section.LeftOut && !sections.Any(s => s.IsLeftOut))
            {
                sections.Add(new ExportSection(ExportAnchors.LeftOut, "Certificates and secrets", []) { IsLeftOut = true });
            }
        }

        if (components.Count > 0)
        {
            var blocks = new List<ExportBlock>();
            foreach (var (component, index) in components.Select((c, i) => (c, i)))
            {
                var parts = new List<ExportPart>();
                foreach (var section in Sections(component, ContextFor(component), options, pinnedInTitle: false))
                {
                    leftOut |= section.LeftOut;
                    if (section.Section is { } shown)
                    {
                        parts.Add(new ExportPart(shown.Title, shown.Blocks));
                    }
                }

                if (LinksTable(linkViews.Where(l => l.RecordId == component.Id), others) is { } componentLinks)
                {
                    parts.Add(new ExportPart("Links", [componentLinks]));
                }

                if (options.IncludeAttachments && AttachmentBlocks(files.Where(f => f.RecordId == component.Id).ToList()) is { Count: > 0 } componentFiles)
                {
                    parts.Add(new ExportPart("Attachments", componentFiles));
                }

                var parent = component.ParentComponentId is { } parentId ? components.FirstOrDefault(c => c.Id == parentId)?.Name ?? record.Name : record.Name;
                blocks.Add(new ComponentBlock(
                    $"c-{index + 1}",
                    component.Name,
                    $"Component of {parent} · {component.TemplateName} template v{component.TemplateVersion}",
                    new[] { component.TemplateName, TypeLabel(lookups, component.TypeCode) }.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    parts)
                {
                    ShortDescription = component.ShortDescription,
                    IsArchived = component.IsArchived,
                });
            }

            sections.Add(new ExportSection(ExportAnchors.Components, "Components", blocks) { EndNote = ExportText.Count(components.Count, "component", "components") });
        }

        if (entries.Count > 0)
        {
            // Each entry's rich text with its own record's files (an entry on a component that isn't exported has none here).
            ExportContext EntryContext(Guid id) => ContextFor(exported.FirstOrDefault(r => r.Id == id) ?? record);
            sections.Add(new ExportSection(
                ExportAnchors.Knowledge,
                "Common problems and solutions",
                entries.Select(e => (ExportBlock)new KnowledgeEntryBlock(
                    e.DisplayNumber,
                    e.Title,
                    e.CreatedAt,
                    e.CreatedBy,
                    e.Tags,
                    new[] { ("Symptoms", e.Symptoms), ("Cause", e.Cause), ("Solution", (string?)e.Solution) }
                        .Select(part => new KeyValueRow(part.Item1, RichTextBlocks.Convert(part.Item2, EntryContext(e.RecordId))))
                        .Where(row => row.Value.Count > 0)
                        .ToList())
                {
                    RecordName = e.RecordId == record.Id ? null : e.RecordName,
                }).ToList())
            {
                EndNote = $"{ExportText.Count(entries.Count, "entry", "entries")}, newest first",
            });
        }

        if (LinksTable(linkViews.Where(l => l.RecordId == record.Id), others) is { } ownLinks)
        {
            sections.Add(new ExportSection(ExportAnchors.Links, "Links", [ownLinks]));
        }

        var ownFiles = files.Where(f => f.RecordId == record.Id).ToList();
        if (options.IncludeAttachments && ownFiles.Count > 0)
        {
            sections.Add(new ExportSection(ExportAnchors.Attachments, "Attachments", AttachmentBlocks(ownFiles)) { EndNote = FilesNote(ownFiles, options) });
        }

        var title = new ExportTitle
        {
            IsSystem = isSystem,
            Name = record.Name,
            SystemName = record.SystemName,
            ParentName = record.ParentComponentId is { } parentComponent ? await db.Records.AsNoTracking().Where(r => r.Id == parentComponent).Select(r => r.Name).SingleOrDefaultAsync(cancellationToken) : null,
            Aliases = record.Aliases,
            ShortDescription = record.ShortDescription,
            ClassCode = classCode,
            ReviewCycleDays = cycles.ForClass(classCode) ?? cycles.DefaultCycleDays,
            TypeLabel = TypeLabel(lookups, record.TypeCode),
            OwnerName = record.OwnerName,
            OwnerEmail = record.OwnerEmail,
            TemplateName = record.TemplateName,
            TemplateVersion = record.TemplateVersion,
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            Pinned = Pinned(record, ContextFor(record), options),
        };
        var facts = new ExportFacts(now, UserStamp.Name(user), options, record.UpdatedAt, record.UpdatedBy);
        var document = new ExportDocument(title, facts, sections) { SensitiveLeftOut = leftOut };

        var data = new ExportData(
            Stored(record, options),
            [.. components.Select(c => Stored(c, options))],
            [.. entries.Select(e => new ExportedKnowledgeEntry(e.Id, e.Number, e.DisplayNumber, e.RecordId, e.Title, e.Symptoms, e.Cause, e.Solution, e.Tags, e.CreatedAt, e.CreatedBy, e.UpdatedAt, e.UpdatedBy))],
            [.. linkViews
                .Select(l => l.Direction == LinkDirection.Outgoing
                    ? new ExportedLink(l.Id, l.RecordId, l.OtherRecordId, l.LinkTypeCode, l.Note)
                    : new ExportedLink(l.Id, l.OtherRecordId, l.RecordId, l.LinkTypeCode, l.Note))
                .DistinctBy(l => l.Id)],
            options.IncludeAttachments ? [.. files.Select(f => f with { Content = null })] : []);
        return OperationResult<ExportBundle>.Ok(new ExportBundle(document, data));
    }

    /// <summary>
    /// The Export audit event (sub-project 3 spec 3a): who exported which record, in which format, with which options and
    /// under which file name, and whether sensitive fields were included. Written once the file has been made.
    /// </summary>
    public Task AuditAsync(ExportBundle bundle, string fileName, CancellationToken cancellationToken = default) =>
        AuditExportAsync(bundle, fileName, null, cancellationToken);

    /// <summary>
    /// The Export audit event of a system exported in a bulk export (sub-project 3 spec 9: each one is audited), as
    /// <see cref="AuditAsync"/> writes it for a single export, with the bulk export's id. Its file name is the one it has
    /// in the .zip.
    /// </summary>
    public Task AuditInBulkAsync(ExportBundle bundle, string fileName, Guid bulkExportId, CancellationToken cancellationToken = default) =>
        AuditExportAsync(bundle, fileName, bulkExportId, cancellationToken);

    private async Task AuditExportAsync(ExportBundle bundle, string fileName, Guid? bulkExportId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var record = bundle.Data.Record;
        var options = bundle.Facts.Options;
        var changes = new JsonObject
        {
            ["format"] = ExportFormats.Name(options.Format),
            ["fileName"] = fileName,
            ["includeComponents"] = options.IncludeComponents && record.Kind == "system",
            ["includeKnowledge"] = options.IncludeKnowledge,
            ["includeAttachments"] = options.IncludeAttachments,
            ["includeSensitive"] = options.IncludeSensitive,
        };
        if (bulkExportId is { } job)
        {
            changes["bulkExport"] = job.ToString();
        }

        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = record.Kind == "system" ? AuditEntityTypes.System : AuditEntityTypes.Component,
            EntityId = record.Id.ToString(),
            RecordId = record.Id,
            Action = AuditAction.Export,
            Changes = changes.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The systems a bulk export of every system holds (sub-project 3c), by name: the active ones, and the archived ones
    /// too when asked.
    /// </summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> SystemsAsync(bool includeArchived, CancellationToken cancellationToken = default)
    {
        var systems = await db.Records.OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => includeArchived || !s.IsArchived)
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(cancellationToken);
        return [.. systems.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Select(s => (s.Id, s.Name))];
    }

    /// <summary>
    /// The chosen systems of a bulk export (sub-project 3 spec 9), by name: those of the ids that are systems, archived or
    /// not. An id that isn't a system (unknown, deleted, or a component) is left out, so the caller can say which.
    /// </summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> SystemsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var systems = await db.Records.OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(cancellationToken);
        return [.. systems.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Select(s => (s.Id, s.Name))];
    }

    /// <summary>
    /// An audit event of a bulk export (sub-project 3c, 9): <see cref="AuditAction.Create"/> when it is asked for,
    /// <see cref="AuditAction.Export"/> when its file is downloaded, each with what it holds.
    /// </summary>
    public async Task AuditBulkAsync(Guid jobId, AuditAction action, JsonObject changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = AuditEntityTypes.BulkExport,
            EntityId = jobId.ToString(),
            Action = action,
            Changes = changes.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A record's sections as the export shows them, each with whether something sensitive was left out of it.</summary>
    private IEnumerable<(ExportSection? Section, bool LeftOut)> Sections(RecordDetails record, ExportContext context, ExportOptions options, bool pinnedInTitle)
    {
        foreach (var section in record.Layout.Sections)
        {
            var fields = section.Fields
                .Where(f => !(pinnedInTitle && f.Definition.Pinned) && HasValue(f.Definition, record.ReadValues[f.Definition.Key]))
                .ToList();
            if (fields.Count == 0)
            {
                continue;
            }

            var blocks = new List<ExportBlock>();
            var leftOut = false;
            foreach (var field in fields)
            {
                var definition = field.Definition;
                var value = record.ReadValues[definition.Key];
                if (!registry.TryGet(definition.Type, out var type))
                {
                    blocks.AddRange(ExportValues.Row(definition.Label, ExportValues.Text(value?.ToJsonString(), TextStyle.Mono)));
                }
                else if (SensitiveFields.Holds(type, definition) && !options.IncludeSensitive)
                {
                    leftOut = true;
                }
                else if (fields.Count == 1 && type is RichTextFieldType)
                {
                    // A section that is just its text reads as prose, without a label (as on the record page).
                    blocks.AddRange(RichTextBlocks.Convert(JsonValueText(value), context));
                }
                else
                {
                    blocks.AddRange(type.Export(value, definition, context));
                }
            }

            var shown = blocks.Count == 0
                ? null
                : new ExportSection(ExportAnchors.ForSection(section.Section.Key), section.Section.Title, ExportValues.Merge(blocks))
                {
                    RecordOnly = section.Source == FieldSource.Record,
                    EndNote = EndNote(fields, record),
                };
            yield return (shown, leftOut);
        }
    }

    /// <summary>"5 servers" beside a section that is its servers; "Metadata only" beside one of certificates and secrets.</summary>
    private string? EndNote(List<EffectiveField> fields, RecordDetails record)
    {
        if (fields.Count == 1 && registry.TryGet(fields[0].Definition.Type, out var type) && type is ListFieldType list && list.ItemTypeOf(fields[0].Definition) is ServerFieldType
            && record.ReadValues[fields[0].Definition.Key] is JsonArray servers)
        {
            return ExportText.Count(servers.Count, "server", "servers");
        }

        return fields.All(f => registry.TryGet(f.Definition.Type, out var t) && SensitiveFields.Holds(t, f.Definition)) ? "Metadata only" : null;
    }

    private List<KeyValueRow> Pinned(RecordDetails record, ExportContext context, ExportOptions options) =>
        record.Layout.AllFields
            .Where(f => f.Definition.Pinned && HasValue(f.Definition, record.ReadValues[f.Definition.Key]))
            .Where(f => registry.TryGet(f.Definition.Type, out var type) && !(SensitiveFields.Holds(type, f.Definition) && !options.IncludeSensitive))
            .SelectMany(f => registry.Get(f.Definition.Type).Export(record.ReadValues[f.Definition.Key], f.Definition, context))
            .OfType<KeyValueBlock>()
            .SelectMany(b => b.Rows)
            .ToList();

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;

    private static string? JsonValueText(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var text) ? text : null;

    /// <summary>A system's components as its page lists them: each top-level component, then its own components.</summary>
    private static IEnumerable<ComponentNode> InTreeOrder(IReadOnlyList<ComponentNode> nodes) =>
        nodes.SelectMany(n => new[] { n }.Concat(InTreeOrder(n.Children)));

    private static string? TypeLabel(List<LookupValueEntity> lookups, string? code) =>
        code is null ? null : lookups.FirstOrDefault(l => l.Category == LookupCategories.SystemType && string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))?.Label ?? code;

    /// <summary>What the links table says about each other record: "System · Vended · class C", "Database on SQLCLUS01".</summary>
    private async Task<Dictionary<Guid, string>> OthersAsync(IReadOnlyList<RecordLinkView> views, CancellationToken cancellationToken)
    {
        var ids = views.Select(v => v.OtherRecordId).Distinct().ToList();
        var types = await db.Records.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => new { r.Id, r.TypeCode }).ToDictionaryAsync(r => r.Id, r => r.TypeCode, cancellationToken);
        var templateIds = views.Select(v => v.OtherRecordTemplateId).Distinct().ToList();
        var templates = await db.Templates.AsNoTracking().Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        return views
            .DistinctBy(v => v.OtherRecordId)
            .ToDictionary(
                v => v.OtherRecordId,
                v => v.OtherRecordKind == RecordKind.System
                    ? string.Join(" · ", new[] { "System", v.OtherRecordIsArchived ? "archived" : types.GetValueOrDefault(v.OtherRecordId), v.OtherRecordIsArchived || v.OtherRecordClassCode is null ? null : $"class {v.OtherRecordClassCode}" }.OfType<string>())
                    : $"{templates.GetValueOrDefault(v.OtherRecordTemplateId) ?? "Component"} on {v.OtherRecordSystemName}{(v.OtherRecordIsArchived ? " · archived" : string.Empty)}");
    }

    private static TableBlock? LinksTable(IEnumerable<RecordLinkView> views, Dictionary<Guid, string> others)
    {
        var rows = views
            .Select(v => (ExportRow)new ExportDataRow(
            [
                [new TextRun(v.Label)],
                [new TextRun(v.OtherRecordName, TextStyle.Bold), LineBreak.Instance, new TextRun(others.GetValueOrDefault(v.OtherRecordId) ?? string.Empty, TextStyle.Muted)],
                ExportValues.Text(v.Note),
            ]))
            .ToList();
        return rows.Count == 0 ? null : new TableBlock([new ExportColumn("Link", ColumnWidth.Link), new ExportColumn("Record"), new ExportColumn("Note")], rows);
    }

    /// <summary>
    /// Every exported record's attachments, newest first, the record's own first. When attachments are included, the
    /// content an export carries is read: for HTML, Word and PDF the images the format shows in place
    /// (<see cref="ExportImages.ShowsInPlace"/>), each up to <see cref="ExportImages.MaxImageBytes"/>; for the Markdown
    /// zip every file. Either way, at most
    /// <see cref="ExportImages.MaxExportBytes"/> in all; past a cap a file is marked <see cref="ExportAttachment.OverCap"/>.
    /// </summary>
    private async Task<List<ExportAttachment>> AttachmentsAsync(List<RecordDetails> exported, ExportOptions options, CancellationToken cancellationToken)
    {
        var result = new List<ExportAttachment>();
        var budget = ExportImages.MaxExportBytes;
        foreach (var record in exported)
        {
            foreach (var file in (await attachments.ListAsync(record.Id, cancellationToken)).Value ?? [])
            {
                var attachment = new ExportAttachment(file.Id, file.FileName, file.ContentType, file.SizeBytes, file.Sha256, file.UploadedAt, file.UploadedBy) { RecordId = record.Id };
                var wanted = options.IncludeAttachments && (options.Format == ExportFormat.Markdown || ExportImages.ShowsInPlace(options.Format, attachment.ContentType));
                if (wanted && ((options.Format != ExportFormat.Markdown && file.SizeBytes > ExportImages.MaxImageBytes) || file.SizeBytes > budget))
                {
                    attachment = attachment with { OverCap = true };
                }
                else if (wanted && await ReadAsync(file.Id, file.SizeBytes, cancellationToken) is { } content)
                {
                    attachment = attachment with { Content = content };
                    budget -= content.Length;
                }

                result.Add(attachment);
            }
        }

        return result;
    }

    /// <summary>A file's bytes, or null when its file is missing (the service logs it) or not the size its row says.</summary>
    private async Task<byte[]?> ReadAsync(Guid id, long size, CancellationToken cancellationToken)
    {
        var opened = await attachments.OpenAsync(id, cancellationToken);
        if (!opened.IsOk)
        {
            return null;
        }

        await using var stream = opened.Value.Content;
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        try
        {
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (copy.Length + read > size)
                {
                    logger.LogWarning("The file of attachment {AttachmentId} is larger than its recorded size; it was left out of an export.", id);
                    return null;
                }

                copy.Write(buffer, 0, read);
            }
        }
        catch (IOException ex)
        {
            // Deleted while it was read: the export goes on without it.
            logger.LogWarning(ex, "The file of attachment {AttachmentId} could not be read; it was left out of an export.", id);
            return null;
        }

        if (copy.Length != size)
        {
            logger.LogWarning("The file of attachment {AttachmentId} is smaller than its recorded size; it was left out of an export.", id);
            return null;
        }

        return copy.ToArray();
    }

    /// <summary>The Attachments section: images the file carries in place, then the rest by name.</summary>
    private static List<ExportBlock> AttachmentBlocks(List<ExportAttachment> files)
    {
        var blocks = new List<ExportBlock>();
        var images = files.Where(f => f.IsImage && f.Content is not null).ToList();
        blocks.AddRange(images.Select(f => new ImageBlock(f, f.FileName) { Captioned = true }));
        var rest = files.Except(images).ToList();
        if (rest.Count > 0)
        {
            blocks.Add(new FileListBlock(rest));
        }

        return blocks;
    }

    /// <summary>"1 image in this file · 3 files in VITALS", or for the Markdown zip "4 files in attachments/".</summary>
    private static string FilesNote(List<ExportAttachment> files, ExportOptions options)
    {
        var carried = files.Count(f => f.Content is not null);
        var notCarried = files.Count - carried;
        var parts = new List<string>();
        if (carried > 0)
        {
            parts.Add(options.Format == ExportFormat.Markdown
                ? $"{ExportText.Count(carried, "file", "files")} in attachments/"
                : $"{ExportText.Count(carried, "image", "images")} in this file");
        }

        if (notCarried > 0)
        {
            parts.Add($"{ExportText.Count(notCarried, "file", "files")} in VITALS");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The names of the records that link fields in these records point at.</summary>
    private async Task<Dictionary<Guid, string>> RecordNamesAsync(List<RecordDetails> exported, CancellationToken cancellationToken)
    {
        var ids = exported.SelectMany(r => r.Layout.AllFields
                .Where(f => registry.TryGet(f.Definition.Type, out var type) && (type is RecordLinkFieldType || (type is ListFieldType list && list.ItemTypeOf(f.Definition) is RecordLinkFieldType)))
                .SelectMany(f => r.ReadValues[f.Definition.Key] switch
                {
                    JsonObject link => [link],
                    JsonArray items => items.OfType<JsonObject>(),
                    _ => [],
                }))
            .Select(link => Guid.TryParse(link["recordId"] is JsonValue v && v.TryGetValue<string>(out var text) ? text : null, out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        return ids.Count == 0
            ? []
            : await db.Records.AsNoTracking().Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
    }

    /// <summary>The record as stored, for JSON; without sensitive fields, secrets and certificates are taken out of its values.</summary>
    private ExportedRecord Stored(RecordDetails record, ExportOptions options)
    {
        var values = (JsonObject)record.ReadValues.DeepClone();
        if (!options.IncludeSensitive)
        {
            foreach (var field in record.Layout.AllFields.Where(f => registry.TryGet(f.Definition.Type, out var type) && SensitiveFields.Holds(type, f.Definition)))
            {
                values.Remove(field.Definition.Key);
            }
        }

        return new ExportedRecord
        {
            Id = record.Id,
            Kind = record.Kind == RecordKind.System ? "system" : "component",
            SystemId = record.SystemId,
            ParentComponentId = record.ParentComponentId,
            SortOrder = record.SortOrder,
            Name = record.Name,
            ShortDescription = record.ShortDescription,
            Aliases = record.Aliases,
            TypeCode = record.TypeCode,
            ClassCode = record.ClassCode,
            OwnerName = record.OwnerName,
            OwnerEmail = record.OwnerEmail,
            TemplateId = record.TemplateId,
            TemplateName = record.TemplateName,
            TemplateVersion = record.TemplateVersion,
            Values = values,
            ExtraSections = record.Document.ExtraSections,
            ExtraFields = record.Document.ExtraFields,
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            CreatedAt = record.CreatedAt,
            CreatedBy = record.CreatedBy,
            UpdatedAt = record.UpdatedAt,
            UpdatedBy = record.UpdatedBy,
        };
    }
}
