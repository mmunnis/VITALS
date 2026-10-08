using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Core.Search;
using Vitals.Data.Search;
using Vitals.Search.Index;

namespace Vitals.Api.Search;

/// <summary>
/// This server's indexer (sub-project 4 spec 4, "Applying changes"). It opens the index (an index that can't be read
/// is remade empty), then every <see cref="SearchOptions.PollSeconds"/>:
/// <list type="bullet">
/// <item>rebuilds the index from the database when it has no finished build, was built by another version of VITALS,
/// is older than the shared rebuild generation (<c>POST search/rebuild</c>), is further behind than the change feed
/// has been trimmed, or is ahead of the database (pointed at another one); while it rebuilds, searches answer from
/// what it has so far and say so;</item>
/// <item>otherwise applies the change feed's new rows, and the rows that have turned up in its gaps: each system
/// they touch is indexed again, whole, from the database as it is now, then the index is committed with the cursor
/// it reached;</item>
/// <item>and once an hour trims the feed's rows older than a week and merges away replaced documents (so they stop
/// counting in ranking).</item>
/// </list>
/// A poll that fails, or an index that can't be opened (another process holds it for a moment), is logged and tried
/// again, waiting longer each time (up to a minute); saves never wait on it.
/// </summary>
public sealed class SearchIndexer(
    SearchIndex index,
    IServiceScopeFactory scopes,
    IOptions<SearchOptions> options,
    ServerReadiness readiness,
    TimeProvider clock,
    ILogger<SearchIndexer> logger) : BackgroundService
{
    public static readonly TimeSpan TrimEvery = TimeSpan.FromHours(1);

    private static readonly TimeSpan MaxBackOff = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _running = new(1, 1);
    private ChangeFeedCursor? _cursor;
    private int _openFailures;
    private DateTime _nextTrim = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = TimeSpan.FromSeconds(options.Value.PollSeconds);
            try
            {
                if (await RunOnceAsync(stoppingToken))
                {
                    failures = 0;
                }
                else
                {
                    // The index couldn't be opened (another process holds it, as for a moment while IIS recycles):
                    // try again, waiting longer each time.
                    failures++;
                    wait = TimeSpan.FromSeconds(Math.Min(MaxBackOff.TotalSeconds, Math.Pow(2, failures)));
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                failures++;
                wait = TimeSpan.FromSeconds(Math.Min(MaxBackOff.TotalSeconds, Math.Pow(2, failures)));
                logger.LogError(ex, "The search index could not be brought up to date; trying again in {Seconds} seconds. Saves go on meanwhile.", wait.TotalSeconds);
            }

            try
            {
                await Task.Delay(wait, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// One poll: the index opened the first time, a rebuild when one is needed, otherwise the feed's new rows (all of
    /// them, a batch at a time), then, once an hour, trimming the feed and merging away replaced documents. Polls never
    /// overlap. False when the index can't be opened (it is tried again on the next poll; searches meanwhile say it is
    /// being rebuilt). The rebuilding flag is cleared only by a poll that opened the index or rebuilt it.
    /// </summary>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await _running.WaitAsync(cancellationToken);
        try
        {
            var settled = false;
            if (!index.IsOpen)
            {
                if (!OpenIndex())
                {
                    return false;
                }

                settled = true;
            }

            await using var scope = scopes.CreateAsyncScope();
            var feed = scope.ServiceProvider.GetRequiredService<SearchFeed>();
            var source = scope.ServiceProvider.GetRequiredService<SearchDocumentSource>();
            var generation = await feed.GenerationAsync(cancellationToken);
            if (await RebuildReasonAsync(feed, generation, cancellationToken) is { } reason)
            {
                await RebuildAsync(feed, source, generation, reason, cancellationToken);
                settled = true;
            }

            while (await CatchUpAsync(feed, source, cancellationToken) is var step and not CatchUp.Done)
            {
                if (step == CatchUp.Behind)
                {
                    await RebuildAsync(feed, source, generation, "it is further behind than the change feed keeps", cancellationToken);
                    settled = true;
                }
            }

            if (settled)
            {
                index.Rebuilding = false;
            }

            // Built or brought up to date once: this server can take people (GET health/ready).
            readiness.SearchReady();

            var now = clock.GetUtcNow().UtcDateTime;
            if (now >= _nextTrim)
            {
                _nextTrim = now + TrimEvery;
                if (await feed.TrimAsync(cancellationToken) is > 0 and var trimmed)
                {
                    logger.LogInformation("Trimmed {Count} search changes older than a week.", trimmed);
                }

                index.MergeDeletes();
            }

            return true;
        }
        finally
        {
            _running.Release();
        }
    }

    /// <summary>Makes the next poll trim the feed, whenever it last did (for tests).</summary>
    internal void TrimNext() => _nextTrim = DateTime.MinValue;

    private bool OpenIndex()
    {
        IndexOpening opening;
        try
        {
            opening = index.Open();
        }
        catch (Exception ex)
        {
            index.Rebuilding = true;
            logger.Log(_openFailures++ == 0 ? LogLevel.Critical : LogLevel.Warning, ex, "The search index at {IndexPath} could not be opened or made, so search is not available; trying again. Check that VITALS can write there.", options.Value.IndexPath);
            return false;
        }

        switch (opening)
        {
            case IndexOpening.Locked:
                index.Rebuilding = true;
                logger.Log(
                    _openFailures++ == 0 ? LogLevel.Critical : LogLevel.Warning,
                    "The search index at {IndexPath} is in use by another process, so search is not available; trying again. Each VITALS server needs an index folder of its own on its own disk ({Setting}).",
                    options.Value.IndexPath,
                    $"{SearchOptions.Section}:IndexPath");
                return false;
            case IndexOpening.Reset:
                logger.LogWarning("The search index at {IndexPath} could not be read, so it was deleted and is being rebuilt.", options.Value.IndexPath);
                break;
        }

        _cursor = null;
        _openFailures = 0;
        return true;
    }

    private async Task<string?> RebuildReasonAsync(SearchFeed feed, long generation, CancellationToken cancellationToken)
    {
        if (index.State is not { } state)
        {
            return "it has no finished build";
        }

        if (state.Format != ISearchIndex.FormatVersion)
        {
            return "it was built by another version of VITALS";
        }

        if (state.Generation < generation)
        {
            return "a rebuild was asked for";
        }

        if (state.LastSequence < await feed.TrimmedThroughAsync(cancellationToken))
        {
            return "it is further behind than the change feed keeps";
        }

        if (state.LastSequence > await feed.HighestAsync(cancellationToken))
        {
            return "it is ahead of the database (it was built from another one)";
        }

        return null;
    }

    /// <summary>
    /// Empties the index and fills it again from the database, a few systems at a time, showing each batch to searches
    /// as it goes, then commits it with the cursor read before it started (so every change made meanwhile is applied
    /// after). Until that commit the index has no finished build, so a server stopped halfway rebuilds again.
    /// </summary>
    private async Task RebuildAsync(SearchFeed feed, SearchDocumentSource source, long generation, string reason, CancellationToken cancellationToken)
    {
        index.Rebuilding = true;
        logger.LogInformation("Rebuilding the search index because {Reason}.", reason);
        var last = await feed.HighestAsync(cancellationToken);
        var gaps = await feed.RecentGapsAsync(last, cancellationToken);
        index.Clear();
        index.Commit(null);
        var systems = await source.SystemIdsAsync(cancellationToken);
        foreach (var batch in systems.Chunk(options.Value.RebuildBatchSize))
        {
            index.Replace(batch, await source.ForSystemsAsync(batch, cancellationToken));
            index.Refresh();
        }

        _cursor = new ChangeFeedCursor(last, gaps);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, generation, last, gaps));
        logger.LogInformation("Rebuilt the search index: {Systems} systems, {Documents} documents.", systems.Count, index.Count);
    }

    private enum CatchUp
    {
        /// <summary>Nothing more to apply for now.</summary>
        Done,

        /// <summary>A full batch was applied: there may be more.</summary>
        More,

        /// <summary>Rows not applied yet were trimmed meanwhile (by another server): the index must be rebuilt.</summary>
        Behind,
    }

    /// <summary>
    /// Applies one batch of the feed. How far the feed was trimmed is checked once the rows are read, so a trim by another
    /// server in between can't make rows go missing unnoticed.
    /// </summary>
    private async Task<CatchUp> CatchUpAsync(SearchFeed feed, SearchDocumentSource source, CancellationToken cancellationToken)
    {
        var state = index.State!;
        var cursor = _cursor ??= new ChangeFeedCursor(state.LastSequence, state.Gaps);
        var now = clock.GetUtcNow().UtcDateTime;
        var late = await feed.InAsync(cursor.Gaps, cancellationToken);
        var next = await feed.AfterAsync(cursor.Last, options.Value.BatchSize, cancellationToken);
        if (cursor.Last < await feed.TrimmedThroughAsync(cancellationToken))
        {
            return CatchUp.Behind;
        }

        var expired = cursor.Expire(now);
        if (late.Count == 0 && next.Count == 0)
        {
            if (expired > 0)
            {
                index.Commit(state with { Gaps = cursor.Gaps });
            }

            return CatchUp.Done;
        }

        var rows = late.Concat(next).ToList();
        var systems = await source.SystemsOfAsync([.. rows.Select(r => r.RecordId).Distinct()], cancellationToken);
        foreach (var batch in systems.Chunk(options.Value.RebuildBatchSize))
        {
            index.Replace(batch, await source.ForSystemsAsync(batch, cancellationToken));
        }

        cursor.Saw(rows.Select(r => r.Sequence), now);
        index.Commit(state with { LastSequence = cursor.Last, Gaps = cursor.Gaps });
        return next.Count == options.Value.BatchSize ? CatchUp.More : CatchUp.Done;
    }

    public override void Dispose()
    {
        _running.Dispose();
        base.Dispose();
    }
}
