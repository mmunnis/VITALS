using Vitals.Data.Audit;

namespace Vitals.Api.Audit;

/// <summary>
/// The audit log's daily clean-up (the audit history spec, 3.4), as a hosted service on every server: at start and then
/// every <see cref="PollEvery"/> it asks whether today's clean-up is due (<see cref="AuditCleanup.RunDueAsync"/>: after
/// 02:00 in this server's time zone, not yet run today); the server that takes the lease runs it, the others find it done.
/// A failure is logged and the next poll tries again.
/// </summary>
public sealed class AuditCleanupJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AuditCleanupJob> logger) : BackgroundService
{
    public static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The audit log's clean-up of old sign-in activity failed; it tries again in {Minutes} minutes.", PollEvery.TotalMinutes);
            }

            try
            {
                await Task.Delay(PollEvery, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Runs today's clean-up when it is due and this server takes it: what it removed, or null.</summary>
    public async Task<AuditCleanupResult?> RunDueAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AuditCleanup>().RunDueAsync(Environment.MachineName, cancellationToken);
    }
}
