using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;

namespace Vitals.Api.Reminders;

/// <summary>
/// The daily reminder run (sub-project 5 spec 3 "5b"), as a hosted service on every server: at start and then every
/// minute it asks whether today's run is due (<see cref="ReminderSchedule"/>: reminders on, today's run time passed in
/// this server's time zone, and no run for the day yet). The first server to claim the day's run in the database runs it
/// (<see cref="ReminderRunner.ClaimAsync"/>), renewing its lease every minute while it runs; the others find it claimed,
/// and take it over only when its lease runs out (its server stopped). A failure is logged and the next minute asks
/// again; a run never repeats a day.
/// </summary>
public sealed class ReminderJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ReminderJob> logger) : BackgroundService
{
    public static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(1);

    /// <summary>How often a running run's lease is renewed, well inside <see cref="ReminderRunner.LeaseLength"/>.</summary>
    public static readonly TimeSpan RenewEvery = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _running = new(1, 1);

    /// <summary>The name this server claims runs under, as the logs and the run show it.</summary>
    public string Owner { get; } = $"{Environment.MachineName}/{Environment.ProcessId}/{Guid.NewGuid():N}";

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
                logger.LogError(ex, "Whether today's reminder run is due could not be checked; the next minute tries again.");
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

    /// <summary>Runs today's reminder run when it is due and this server claims it. Its result, or null when there was nothing to run here.</summary>
    public async Task<ReminderRunResult?> RunDueAsync(CancellationToken cancellationToken = default)
    {
        await _running.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var settings = (await scope.ServiceProvider.GetRequiredService<ReminderSettingsService>().GetAsync(cancellationToken)).Values;
            if (!settings.Enabled || ReminderSchedule.Passed(clock.GetUtcNow(), clock.LocalTimeZone, settings.RunAt) is not { } scheduled)
            {
                return null;
            }

            var runner = scope.ServiceProvider.GetRequiredService<ReminderRunner>();
            if (await runner.ClaimAsync(ReminderSchedule.DayOf(scheduled), Owner, Environment.MachineName, cancellationToken) is not { } run)
            {
                return null;
            }

            logger.LogInformation("This server is running the reminders for {Day}.", run.Day);
            using var done = new CancellationTokenSource();
            var renewing = RenewAsync(run, done.Token);
            try
            {
                return await runner.RunAsync(run, cancellationToken);
            }
            finally
            {
                await done.CancelAsync();
                await renewing;
            }
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>Renews the run's lease every <see cref="RenewEvery"/> from a context of its own until the run is done.</summary>
    private async Task RenewAsync(ReminderRunEntity run, CancellationToken done)
    {
        while (!done.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RenewEvery, clock, done);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await ReminderRunner.RenewLeaseAsync(scope.ServiceProvider.GetRequiredService<VitalsDbContext>(), run, clock.GetUtcNow().UtcDateTime + ReminderRunner.LeaseLength, done);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The database is busy for a moment: the lease lasts longer than one renewal.
                logger.LogWarning(ex, "The lease on the reminder run for {Day} could not be renewed; trying again.", run.Day);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
