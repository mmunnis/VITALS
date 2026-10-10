using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// Version numbers for data that administrators replace as a whole (a lookup category, the settings, the export
/// theme), kept in the Counters table. A save names the version it read; if the stored version has moved on the save is
/// refused (Conflict) instead of silently overwriting the other administrator's change. A missing row means version 0.
/// </summary>
internal static class Versions
{
    public const string Settings = "Settings";

    public const string ExportTheme = "ExportTheme";

    public const string Reminders = "Reminders";

    public const string SignIn = "SignIn";

    public static string Lookup(string category) => $"Lookup:{category}";

    public static async Task<long> ReadAsync(VitalsDbContext db, string name, CancellationToken cancellationToken) =>
        await db.Counters.AsNoTracking().Where(c => c.Name == name).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken) ?? 0;

    /// <summary>
    /// Loads the counter and checks it against <paramref name="expected"/>. Returns null (stale) when the version moved
    /// on; otherwise the tracked row to <see cref="Bump"/>, or a new row for version 0.
    /// </summary>
    public static async Task<CounterEntity?> CheckAsync(VitalsDbContext db, string name, long expected, CancellationToken cancellationToken)
    {
        var row = await db.Counters.SingleOrDefaultAsync(c => c.Name == name, cancellationToken);
        if ((row?.Value ?? 0) != expected)
        {
            return null;
        }

        return row ?? new CounterEntity { Name = name, Value = 0 };
    }

    /// <summary>Adds one to the version in the same SaveChanges as the data, so the counter takes part in conflict detection.</summary>
    public static void Bump(VitalsDbContext db, CounterEntity counter)
    {
        counter.Value++;
        if (db.Entry(counter).State == EntityState.Detached)
        {
            db.Counters.Add(counter);
        }
    }

    /// <summary>
    /// Saves, telling a rival's change apart from a real database error. This is the pattern for every service that
    /// uses <see cref="Versions"/>:
    /// <list type="bullet">
    /// <item>DbUpdateConcurrencyException (the version row or a row we changed was changed or deleted since it was read):
    /// clear the tracker, report a conflict.</item>
    /// <item>Any other DbUpdateException (for example both sides inserting the first version row): clear the tracker and
    /// read the version again. If it is no longer <paramref name="expected"/> a rival saved, so report a conflict;
    /// otherwise this is a real error and is rethrown, never disguised as a conflict.</item>
    /// </list>
    /// </summary>
    /// <returns>True when saved; false when a rival change won (the context was cleared).</returns>
    public static async Task<bool> SaveAsync(VitalsDbContext db, string name, long expected, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await ReadAsync(db, name, cancellationToken) != expected)
            {
                return false;
            }

            throw;
        }
    }
}
