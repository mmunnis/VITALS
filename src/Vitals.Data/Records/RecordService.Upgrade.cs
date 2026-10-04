using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary>
/// The record on its new template version, and the errors of values it carried over that fail the new version's
/// stricter settings. The record is saved all the same; the editor fixes the values in the next save (spec 11).
/// </summary>
public sealed record UpgradeOutcome(RecordDetails Record, IReadOnlyList<FieldError> Errors);

public sealed partial class RecordService
{
    private const string ValuesPathPrefix = "values.";

    /// <summary>
    /// <c>POST records/{id}/upgrade-template</c>: moves the record to its template's newest version when an editor
    /// accepts it (spec 4.3). The stamp must be the one the editor read. <see cref="TemplateUpgrader"/> keeps every
    /// value (removed fields become record-only fields), the document is processed against the new version, and the
    /// projections are rebuilt. A record already on the newest version is left as it is. The template may have been
    /// archived since: a record that follows it may still move to its newest version (only new records are refused).
    /// Errors in values are returned with the saved record; an error anywhere else in the document (a broken
    /// record-only section or field) makes the result Invalid and nothing is saved. The change is audited as UpgradeTemplate.
    /// </summary>
    public async Task<OperationResult<UpgradeOutcome>> UpgradeTemplateAsync(Guid id, Guid concurrencyStamp, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(id, null, tracked: true, cancellationToken);
        if (record is null)
        {
            return OperationResult<UpgradeOutcome>.NotFound(MissingMessage(null));
        }

        if (record.ConcurrencyStamp != concurrencyStamp)
        {
            return OperationResult<UpgradeOutcome>.Conflict(StaleMessage, record.ConcurrencyStamp);
        }

        if (record.IsArchived)
        {
            return OperationResult<UpgradeOutcome>.Conflict(ArchivedMessage);
        }

        var template = await db.Templates.AsNoTracking().SingleAsync(t => t.Id == record.TemplateId, cancellationToken);
        if (record.TemplateVersion == template.CurrentVersion)
        {
            return OperationResult<UpgradeOutcome>.Ok(new UpgradeOutcome(await DetailsAsync(id, cancellationToken), []));
        }

        var from = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var to = await DefinitionAsync(record.TemplateId, template.CurrentVersion, cancellationToken);
        var upgraded = TemplateUpgrader.Upgrade(RecordDocument.FromJson(record.Document), from, to);

        // The upgraded document is also the "previous" one: values this build cannot understand are carried forward
        // from it, including any the upgrader moved to a renamed record-only field.
        var (processed, context) = await ProcessAsync(record, isNew: false, upgraded.Document, to, upgraded.Document, cancellationToken);

        // Value errors are reported and saved (the editor fixes them later). An error anywhere else means the stored
        // document's structure (its record-only sections and fields) is broken, and must never be written back.
        var structural = processed.Errors.Where(e => !e.Path.StartsWith(ValuesPathPrefix, StringComparison.Ordinal)).ToList();
        if (structural.Count > 0)
        {
            return OperationResult<UpgradeOutcome>.Invalid(structural);
        }

        // Stored secret values follow their secrets to the fields the upgrade renamed (spec 4.3), before the document is
        // stored, so the values of renamed secrets are not taken for values whose secrets disappeared.
        await RekeySecretsAsync(record.Id, upgraded.RenamedKeys, cancellationToken);
        record.TemplateVersion = template.CurrentVersion;
        await StoreDocumentAsync(record, processed.Document, to, context, cancellationToken);
        record.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        record.UpdatedBy = UserStamp.Name(user);
        record.ConcurrencyStamp = Guid.NewGuid();
        db.Audit.Label(record, AuditAction.UpgradeTemplate);
        if (await SaveEditAsync(id, concurrencyStamp, cancellationToken) is { } current)
        {
            return OperationResult<UpgradeOutcome>.Conflict(StaleMessage, current);
        }

        return OperationResult<UpgradeOutcome>.Ok(new UpgradeOutcome(await DetailsAsync(id, cancellationToken), processed.Errors));
    }

    /// <summary>Moves the stored values of renamed fields to their new keys, in the same SaveChanges as the record.</summary>
    private async Task RekeySecretsAsync(Guid recordId, IReadOnlyDictionary<string, string> renamedKeys, CancellationToken cancellationToken)
    {
        if (renamedKeys.Count == 0)
        {
            return;
        }

        foreach (var value in await db.SecretValues.Where(s => s.RecordId == recordId).ToListAsync(cancellationToken))
        {
            if (renamedKeys.TryGetValue(value.FieldKey, out var newKey))
            {
                value.FieldKey = newKey;
                db.Audit.Label(value, AuditAction.UpgradeTemplate);
            }
        }
    }
}
