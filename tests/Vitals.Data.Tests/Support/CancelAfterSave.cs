using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>Cancels the caller's token once a save has committed, to simulate a request that is cancelled just after its change was stored.</summary>
internal sealed class CancelAfterSave(CancellationTokenSource source) : SaveChangesInterceptor
{
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        source.Cancel();
        return ValueTask.FromResult(result);
    }
}
