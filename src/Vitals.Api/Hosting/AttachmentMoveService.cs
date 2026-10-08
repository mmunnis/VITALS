using Vitals.Data.Attachments;

namespace Vitals.Api.Hosting;

/// <summary>
/// Runs the one-off move of the attachment files kept on disk before into the database (<see cref="AttachmentMove"/>),
/// in the background after startup. While another server holds the move's lease, or this server doesn't have the folder
/// the files were kept in, it checks again every minute, so it takes over if that server stops; a run that fails is
/// logged and tried again a minute later. Once the move has finished, on any server, it does nothing more.
/// </summary>
public sealed class AttachmentMoveService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AttachmentMoveService> logger) : BackgroundService
{
    public static readonly TimeSpan RetryEvery = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var told = AttachmentMoveOutcome.AlreadyDone;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<AttachmentMove>().RunAsync(stoppingToken);
                if (result.Outcome is AttachmentMoveOutcome.AlreadyDone or AttachmentMoveOutcome.Finished)
                {
                    return;
                }

                if (told != result.Outcome)
                {
                    told = result.Outcome;
                    if (result.Outcome == AttachmentMoveOutcome.NotHere)
                    {
                        logger.LogWarning(
                            "{Count} attachment files aren't in the database yet, and the folder they were kept in ({Setting}) isn't on this server or is empty: the server that has it moves them. Until then they show as unavailable on this one. This server checks again every minute.",
                            result.Unavailable,
                            "Storage:AttachmentsPath");
                    }
                    else
                    {
                        logger.LogInformation("Another server is moving attachments into the database; this one checks again every minute.");
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Attachments could not be moved into the database; trying again in a minute. Until they are, they are read from the folder they were kept in.");
            }

            try
            {
                await Task.Delay(RetryEvery, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
