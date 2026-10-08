using Microsoft.EntityFrameworkCore;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Dashboard;

/// <summary>
/// The projections the dashboard reads (sub-project 5 spec 3 "5a"): a record's owner and support contacts
/// (<c>RecordContacts</c>) and its required fields left empty (<c>MissingFields</c>). Replaced through the change tracker,
/// so they are written in the same SaveChanges as the record that changed them.
/// </summary>
public static class DashboardRows
{
    public static async Task ReplaceAsync(VitalsDbContext db, RecordEntity record, Guid systemId, RecordProjection projection, CancellationToken cancellationToken)
    {
        db.RecordContacts.RemoveRange(await db.RecordContacts.Where(c => c.RecordId == record.Id).ToListAsync(cancellationToken));
        db.MissingFields.RemoveRange(await db.MissingFields.Where(m => m.RecordId == record.Id).ToListAsync(cancellationToken));
        db.RecordContacts.AddRange(RecordContactEntity.For(record, systemId, projection.SupportContacts));
        db.MissingFields.AddRange(projection.MissingRequired.Select((field, i) => MissingFieldEntity.Create(record.Id, systemId, field, i)));
    }
}
