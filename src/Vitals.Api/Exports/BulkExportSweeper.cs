namespace Vitals.Api.Exports;

/// <summary>
/// The clean-up job of bulk exports (sub-project 3 spec 3c): every ten minutes it removes the files whose day has
/// passed, and bulk export files nobody knows any more (<see cref="BulkExports.Sweep"/>). A file is also removed the
/// moment anyone asks after it once its day has passed (<see cref="BulkExports.Get"/>), so its expiry is exact; the
/// sweep covers the files nobody asks after.
/// </summary>
public sealed class BulkExportSweeper(BulkExports jobs, TimeProvider clock, ILogger<BulkExportSweeper> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (jobs.Sweep() is > 0 and var removed)
            {
                logger.LogInformation("Removed {Count} bulk export files.", removed);
            }
        }
    }
}
