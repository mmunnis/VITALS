using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    /// <summary>The record read model. Pass <paramref name="kind"/> to treat a record of the other kind as not found.</summary>
    public async Task<OperationResult<RecordDetails>> GetAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(id, kind, tracked: false, cancellationToken);
        return record is null
            ? OperationResult<RecordDetails>.NotFound(MissingMessage(kind))
            : OperationResult<RecordDetails>.Ok(await DetailsAsync(record, cancellationToken));
    }

    private async Task<RecordEntity?> FindAsync(Guid id, RecordKind? kind, bool tracked, CancellationToken cancellationToken)
    {
        var query = tracked ? db.Records : db.Records.AsNoTracking();
        var record = await query.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        return record is not null && (kind is null || KindOf(record) == kind) ? record : null;
    }

    private static string MissingMessage(RecordKind? kind) => kind switch
    {
        RecordKind.System => SystemMissingMessage,
        RecordKind.Component => "This component does not exist.",
        _ => "This system or component does not exist.",
    };

    private async Task<RecordDetails> DetailsAsync(Guid id, CancellationToken cancellationToken) =>
        await DetailsAsync(await db.Records.AsNoTracking().SingleAsync(r => r.Id == id, cancellationToken), cancellationToken);

    private async Task<RecordDetails> DetailsAsync(RecordEntity record, CancellationToken cancellationToken)
    {
        var template = await db.Templates
            .AsNoTracking()
            .Where(t => t.Id == record.TemplateId)
            .Select(t => new { t.Name, t.CurrentVersion })
            .SingleAsync(cancellationToken);
        var definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var document = RecordDocument.FromJson(record.Document);
        var layout = EffectiveLayout.Build(definition, document);
        var component = record as ComponentRecord;
        var systemName = component is null
            ? null
            : await db.Records.AsNoTracking().Where(r => r.Id == component.SystemId).Select(r => r.Name).SingleAsync(cancellationToken);

        var below = await ComponentRowsAsync(ComponentsBelow.Of(db, record), includeArchived: true, cancellationToken);
        var belowIds = below.Select(c => c.Id).ToList();
        var names = below.ToDictionary(c => c.Id, c => c.Name);
        names[record.Id] = record.Name;
        var ids = names.Keys.ToList();
        var watches = await db.ExpiryWatches.AsNoTracking().Where(w => ids.Contains(w.RecordId)).ToListAsync(cancellationToken);
        var stored = await db.SecretValues
            .AsNoTracking()
            .Where(s => s.RecordId == record.Id)
            .Select(s => new { s.FieldKey, s.ItemId })
            .ToListAsync(cancellationToken);
        var ownEntries = await db.KnowledgeEntries.CountAsync(k => k.RecordId == record.Id, cancellationToken);
        var componentEntries = belowIds.Count == 0 ? 0 : await db.KnowledgeEntries.CountAsync(k => belowIds.Contains(k.RecordId), cancellationToken);

        return new RecordDetails
        {
            Id = record.Id,
            Kind = KindOf(record),
            SystemId = component?.SystemId,
            SystemName = systemName,
            ParentComponentId = component?.ParentComponentId,
            SortOrder = component?.SortOrder ?? 0,
            Name = record.Name,
            ShortDescription = record.ShortDescription,
            Aliases = record.Aliases,
            TypeCode = record.TypeCode,
            ClassCode = (record as SystemRecord)?.ClassCode,
            OwnerName = record.OwnerName,
            OwnerEmail = record.OwnerEmail,
            TemplateId = record.TemplateId,
            TemplateName = template.Name,
            TemplateVersion = record.TemplateVersion,
            TemplateCurrentVersion = template.CurrentVersion,
            Document = document,
            ReadValues = SecretSlots.WithStoredState(document.Values, layout, registry, stored.Select(s => new SecretSlot(s.FieldKey, s.ItemId)).ToHashSet()),
            Layout = layout,
            MissingRequired = MissingRequired(layout, document),
            LastReviewedAt = record.LastReviewedAt,
            LastReviewedBy = record.LastReviewedBy,
            NextReviewDue = record.NextReviewDue,
            IsArchived = record.IsArchived,
            CreatedAt = record.CreatedAt,
            CreatedBy = record.CreatedBy,
            UpdatedAt = record.UpdatedAt,
            UpdatedBy = record.UpdatedBy,
            ConcurrencyStamp = record.ConcurrencyStamp,
            Components = Tree(below, component?.Id),
            KnowledgeEntryCount = ownEntries,
            KnowledgeEntryCountWithComponents = ownEntries + componentEntries,
            Expiring = watches
                .Select(w => new ExpiringItem(w.RecordId, names[w.RecordId], w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn))
                .OrderBy(e => e.ExpiresOn)
                .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.RecordName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
    }

    /// <summary>The same completeness rule DocumentProcessor applies on save, for the stored document.</summary>
    private List<string> MissingRequired(EffectiveLayout layout, RecordDocument document) =>
        layout.AllFields
            .Where(f => f.Definition.Required && !HasValue(f.Definition, document.Values[f.Definition.Key]))
            .Select(f => f.Definition.Key)
            .ToList();

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;
}
