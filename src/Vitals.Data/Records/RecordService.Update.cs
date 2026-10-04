using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

public sealed partial class RecordService
{
    internal const string StaleMessage = "Someone else changed this record. Reload it and make your changes again.";

    private const string ArchivedMessage = "This record is archived. Restore it before changing it.";

    /// <summary>
    /// The whole-record save (PUT). <see cref="RecordInput.ConcurrencyStamp"/> must be the stamp the editor read: a
    /// stale stamp, or a rival save that lands first, is a Conflict carrying the current stamp, and nothing is written.
    /// The save regenerates the stamp. A component stays where it is unless <see cref="RecordInput.Placement"/> is
    /// given. When a system's class changes, its components' review dates are recomputed right after the save; that
    /// recompute logs what it could not update and never fails the save.
    /// </summary>
    public async Task<OperationResult<RecordDetails>> UpdateAsync(
        Guid id,
        RecordInput input,
        RecordKind? kind = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var record = await FindAsync(id, kind, tracked: true, cancellationToken);
        if (record is null)
        {
            return OperationResult<RecordDetails>.NotFound(MissingMessage(kind));
        }

        if (record.ConcurrencyStamp != input.ConcurrencyStamp)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, record.ConcurrencyStamp);
        }

        if (record.IsArchived)
        {
            return OperationResult<RecordDetails>.Conflict(ArchivedMessage);
        }

        if (input.Document is null)
        {
            // An update replaces the whole record; a missing document would silently empty every value.
            return OperationResult<RecordDetails>.Invalid("document", "Send the record's document.");
        }

        var classBefore = (record as SystemRecord)?.ClassCode;
        if (await ApplyAsync(record, input, isNew: false, cancellationToken) is { } refused)
        {
            return refused;
        }

        record.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        record.UpdatedBy = UserStamp.Name(user);
        record.ConcurrencyStamp = Guid.NewGuid();
        if (await SaveEditAsync(id, input.ConcurrencyStamp, cancellationToken) is { } current)
        {
            return OperationResult<RecordDetails>.Conflict(StaleMessage, current);
        }

        if (record is SystemRecord system && !string.Equals(classBefore, system.ClassCode, StringComparison.Ordinal))
        {
            // Components take their cycle from the system's class. Each is a server-owned write, so no stamp changes.
            // The save is committed. Forget what this context tracks: the recompute must read fresh rows (a review may
            // have landed since the record was loaded), and DetailsAsync reads again anyway.
            db.ChangeTracker.Clear();
            await reviewSchedule.RecomputeSystemAsync(system.Id, CancellationToken.None);
        }

        return OperationResult<RecordDetails>.Ok(await DetailsAsync(id, cancellationToken));
    }

    /// <summary>
    /// Saves an editor-owned change (the stamp is in the UPDATE's WHERE clause). Returns null when saved, or the
    /// record's current stamp when a rival's save won; the context is then cleared. The same rule as
    /// <see cref="Versions.SaveAsync"/>: any other database error is a conflict only if the stamp has moved, and is
    /// otherwise rethrown.
    /// </summary>
    private async Task<Guid?> SaveEditAsync(Guid id, Guid expectedStamp, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return await CurrentStampAsync(id, cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var current = await CurrentStampAsync(id, cancellationToken);
            if (current != expectedStamp)
            {
                return current;
            }

            throw;
        }
    }

    private Task<Guid> CurrentStampAsync(Guid id, CancellationToken cancellationToken) =>
        db.Records.AsNoTracking().Where(r => r.Id == id).Select(r => r.ConcurrencyStamp).SingleAsync(cancellationToken);
}
