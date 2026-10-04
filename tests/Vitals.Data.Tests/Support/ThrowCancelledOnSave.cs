using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>Fails every save with an <see cref="OperationCanceledException"/> that the caller did not ask for, like a database timeout.</summary>
internal sealed class ThrowCancelledOnSave : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default) =>
        throw new OperationCanceledException("The command timed out.");
}
