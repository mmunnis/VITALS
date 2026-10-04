using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary>
/// The components a record's page shows, and whose knowledge entries and watched dates it rolls up: a system's
/// components (both levels) or a component's sub-components. For an active record, the active ones; for an archived
/// record, the ones archived together with it (same <see cref="RecordEntity.ArchiveBatchId"/>).
/// </summary>
internal static class ComponentsBelow
{
    public static IQueryable<ComponentRecord> Of(VitalsDbContext db, RecordEntity record) =>
        Of(db, record.Id, record is SystemRecord, record.IsArchived, record.ArchiveBatchId);

    public static IQueryable<ComponentRecord> Of(VitalsDbContext db, Guid recordId, bool isSystem, bool isArchived, Guid? archiveBatchId)
    {
        var components = db.Records.OfType<ComponentRecord>();
        var below = isSystem ? components.Where(c => c.SystemId == recordId) : components.Where(c => c.ParentComponentId == recordId);
        return isArchived
            ? below.Where(c => c.IsArchived && c.ArchiveBatchId != null && c.ArchiveBatchId == archiveBatchId)
            : below.Where(c => !c.IsArchived);
    }
}
