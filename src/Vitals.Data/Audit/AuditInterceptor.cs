using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Audit;

/// <summary>
/// Writes an <see cref="Entities.AuditEventEntity"/> for every audited change, in the same SaveChanges (one
/// transaction) as the change itself (spec 4.8). <see cref="ServiceCollectionExtensions.AddVitalsData"/> adds it to
/// every <see cref="VitalsDbContext"/> the app creates. Domain actions label their changes with
/// <see cref="AuditLabels.Label"/>; the events of a reveal are added by the secret service itself.
/// </summary>
public sealed class AuditInterceptor(ICurrentUser user, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Saved(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Capture(Microsoft.EntityFrameworkCore.DbContext? context)
    {
        if (context is VitalsDbContext db)
        {
            AuditCapture.Capture(db, user, clock.GetUtcNow().UtcDateTime);
        }
    }

    private static void Saved(Microsoft.EntityFrameworkCore.DbContext? context)
    {
        if (context is VitalsDbContext db)
        {
            db.Audit.Clear();
        }
    }
}
