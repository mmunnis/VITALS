using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    private const string BusyMessage = "Someone else is saving this system or its components right now. Try again.";

    /// <summary>
    /// Archives a system with its components, or a component with its sub-components (spec 4.1, <c>DELETE</c>).
    /// Every record archived here gets a new stamp, so an open edit of any of them fails, and they all get one new
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is how <see cref="RestoreAsync"/> knows they were archived
    /// together. Records archived earlier keep their own batch. Projection rows are kept; readers leave archived records
    /// out. Archiving an archived record changes nothing. A collision with an editor's save is retried once. Each record's
    /// change is audited as Archive.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> ArchiveAsync(Guid id, RecordKind? kind = null, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var record = await FindAsync(id, kind, tracked: true, cancellationToken);
            if (record is null)
            {
                return OperationResult<RecordDetails>.NotFound(MissingMessage(kind));
            }

            if (record.IsArchived)
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }

            var batch = Guid.CreateVersion7();
            var now = clock.GetUtcNow().UtcDateTime;
            var by = UserStamp.Name(user);
            foreach (var target in (await DescendantsAsync(record, cancellationToken)).Append(record).Where(r => !r.IsArchived))
            {
                target.IsArchived = true;
                target.ArchiveBatchId = batch;
                Touch(target, now, by);
                db.Audit.Label(target, AuditAction.Archive);
            }

            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }
        }

        return OperationResult<RecordDetails>.Conflict(BusyMessage);
    }

    /// <summary>
    /// Restores an archived record and the components archived together with it (same
    /// <see cref="RecordEntity.ArchiveBatchId"/>, which is then cleared); components archived on their own before stay
    /// archived. The name rule is checked again (Conflict, nothing restored). A component comes back only under an
    /// active system and parent. Restoring an active record changes nothing. Each record's change is audited as Restore.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var record = await FindAsync(id, null, tracked: true, cancellationToken);
            if (record is null)
            {
                return OperationResult<RecordDetails>.NotFound(MissingMessage(null));
            }

            if (!record.IsArchived)
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }

            var component = record as ComponentRecord;
            if (component is not null && await ArchivedAncestorAsync(component, cancellationToken) is { } blocked)
            {
                return OperationResult<RecordDetails>.Conflict(blocked);
            }

            if (await NameTakenAsync(record, record.Name, component?.ParentComponentId, cancellationToken) is { } taken)
            {
                return OperationResult<RecordDetails>.Conflict(NameTakenMessage(record, taken));
            }

            // Nothing can be added under an archived record, so the components archived with it cannot clash by name.
            var batch = record.ArchiveBatchId;
            var together = batch is null
                ? []
                : (await DescendantsAsync(record, cancellationToken)).Where(r => r.IsArchived && r.ArchiveBatchId == batch);
            var now = clock.GetUtcNow().UtcDateTime;
            var by = UserStamp.Name(user);
            foreach (var target in together.Append(record))
            {
                target.IsArchived = false;
                target.ArchiveBatchId = null;
                Touch(target, now, by);
                db.Audit.Label(target, AuditAction.Restore);
            }

            if (await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
            }
        }

        return OperationResult<RecordDetails>.Conflict(BusyMessage);
    }

    /// <summary>A system's components, or a component's sub-components (tracked).</summary>
    private async Task<List<RecordEntity>> DescendantsAsync(RecordEntity record, CancellationToken cancellationToken)
    {
        var components = db.Records.OfType<ComponentRecord>();
        var below = record is SystemRecord
            ? components.Where(c => c.SystemId == record.Id)
            : components.Where(c => c.ParentComponentId == record.Id);
        return [.. await below.ToListAsync(cancellationToken)];
    }

    private async Task<string?> ArchivedAncestorAsync(ComponentRecord component, CancellationToken cancellationToken)
    {
        if (await db.Records.AnyAsync(r => r.Id == component.SystemId && r.IsArchived, cancellationToken))
        {
            return "This component's system is archived. Restore the system first.";
        }

        if (component.ParentComponentId is { } parentId && await db.Records.AnyAsync(r => r.Id == parentId && r.IsArchived, cancellationToken))
        {
            return "This component's parent is archived. Restore the parent first.";
        }

        return null;
    }

    /// <summary>Archive and restore change editor-owned state, so they regenerate the stamp (spec 4.1).</summary>
    private static void Touch(RecordEntity record, DateTime now, string by)
    {
        record.UpdatedAt = now;
        record.UpdatedBy = by;
        record.ConcurrencyStamp = Guid.NewGuid();
    }
}
