using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>Fails the first save it sees with a <see cref="DbUpdateException"/>, as a database error would, and lets the rest through.</summary>
internal sealed class FailFirstSave : SaveChangesInterceptor
{
    private bool _failed;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (_failed)
        {
            return ValueTask.FromResult(result);
        }

        _failed = true;
        throw new DbUpdateException("A deadlock, this once.");
    }
}
