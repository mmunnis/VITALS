namespace Vitals.Api.Exports;

/// <summary>
/// The clean-up of bulk exports (sub-project 3 spec 3c; the multi-server spec, 3.3), on every server, every ten
/// minutes: in the database, files whose day has passed are removed and the chunks and jobs nothing needs are deleted
/// (<see cref="BulkExportQueue.SweepAsync"/>, safe when two servers sweep together); in this server's folder, bulk
/// export files a day old that the job running here doesn't own (<see cref="BulkExportFiles.Sweep"/>).
/// </summary>
public sealed class BulkExportSweeper(IServiceScopeFactory scopes, BulkExportFiles files, BulkExportWorker worker, TimeProvider clock, ILogger<BulkExportSweeper> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var (expired, chunks) = await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().SweepAsync(stoppingToken);
                var local = files.Sweep(worker.Current);
                if (expired + chunks + local > 0)
                {
                    logger.LogInformation("Removed {Expired} bulk export files a day old, {Chunks} stored chunks nothing needs and {Local} files left in this server's folder.", expired, chunks, local);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The bulk exports could not be swept; the next sweep tries again.");
            }
        }
    }
}
