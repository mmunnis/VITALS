using Microsoft.EntityFrameworkCore;

namespace Vitals.Data;

/// <summary>
/// Saves for writes the server makes on its own behalf (reviews, review-date recomputes, cascaded archives). Records
/// keep <c>ConcurrencyStamp</c> in every UPDATE's WHERE clause, so such a write collides with an editor's save made
/// since it loaded the rows. The caller then reloads and tries once more (<see cref="Attempts"/>), instead of failing
/// the user's action.
/// </summary>
internal static class ServerWrites
{
    public const int Attempts = 2;

    /// <summary>
    /// Saves. On a concurrency failure, clears the tracker and returns false so the caller can reload and retry.
    /// Every other database error is a real error and is rethrown.
    /// </summary>
    public static async Task<bool> TrySaveAsync(VitalsDbContext db, CancellationToken cancellationToken)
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
    }
}
