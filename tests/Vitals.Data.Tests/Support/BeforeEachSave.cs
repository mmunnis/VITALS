using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>Runs an action just before every save of the context it is attached to, to simulate a rival that keeps winning.</summary>
internal sealed class BeforeEachSave(Func<Task> action) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await action();
        return result;
    }
}
