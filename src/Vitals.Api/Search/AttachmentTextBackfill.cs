using Vitals.Data.Search;

namespace Vitals.Api.Search;

/// <summary>
/// Runs the one-off pass over attachments uploaded before search existed (sub-project 4 spec 4a), once, in the
/// background after startup (<see cref="AttachmentTextPass"/>). Once every attachment has its text it finds nothing to
/// do. A pass that fails is logged and runs again at the next start.
/// </summary>
public sealed class AttachmentTextBackfill(IServiceScopeFactory scopes, ILogger<AttachmentTextBackfill> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<AttachmentTextPass>().RunAsync(stoppingToken) is > 0 and var read)
            {
                logger.LogInformation("Read the text of {Count} attachments uploaded before search, for search.", read);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping: the rest is read at the next start.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The text of attachments uploaded before search could not be read; it is tried again at the next start.");
        }
    }
}
