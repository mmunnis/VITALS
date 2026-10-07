using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Search;
using Vitals.Data.Entities;

namespace Vitals.Data.Search;

/// <summary>
/// Reading and keeping the change feed (sub-project 4 spec 4): the rows after a sequence, the rows in a cursor's gaps,
/// trimming rows older than a week, and the shared rebuild generation (<c>Search:RebuildGeneration</c> in AppSettings,
/// raised by <c>POST search/rebuild</c>, audited as a setting change). Trimming first records how far the feed has
/// been trimmed (the <c>Search:TrimmedThrough</c> counter, which only ever rises), so a server whose index is further
/// behind than that rebuilds rather than missing what was trimmed.
/// </summary>
public sealed class SearchFeed(VitalsDbContext db, TimeProvider clock)
{
    public const string GenerationKey = "Search:RebuildGeneration";
    public const string TrimmedThroughName = "Search:TrimmedThrough";

    /// <summary>How long rows are kept (spec 4: "rows older than a week are trimmed").</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    /// <summary>How many of the newest numbers are checked for gaps when a server starts from the feed's end (after a rebuild).</summary>
    public const int RecentWindow = 1000;

    /// <summary>How many rows a trim deletes at a time.</summary>
    public const int TrimBatch = 1000;

    public async Task<long> LastSequenceAsync(CancellationToken cancellationToken = default) =>
        await db.SearchChanges.MaxAsync(c => (long?)c.Sequence, cancellationToken) ?? 0;

    /// <summary>
    /// The highest sequence the feed has given out: its newest row's, or how far it has been trimmed when that is higher
    /// (a week without changes trims every row, and the numbers go on from there).
    /// </summary>
    public async Task<long> HighestAsync(CancellationToken cancellationToken = default) =>
        Math.Max(await LastSequenceAsync(cancellationToken), await TrimmedThroughAsync(cancellationToken));

    /// <summary>At most <paramref name="take"/> rows after <paramref name="sequence"/>, in order.</summary>
    public async Task<IReadOnlyList<SearchChangeEntity>> AfterAsync(long sequence, int take, CancellationToken cancellationToken = default) =>
        await db.SearchChanges.AsNoTracking().Where(c => c.Sequence > sequence).OrderBy(c => c.Sequence).Take(take).ToListAsync(cancellationToken);

    /// <summary>The rows that have turned up in <paramref name="gaps"/> (read as one range from the first gap to the last, then picked out).</summary>
    public async Task<IReadOnlyList<SearchChangeEntity>> InAsync(IReadOnlyList<FeedGap> gaps, CancellationToken cancellationToken = default)
    {
        if (gaps.Count == 0)
        {
            return [];
        }

        var from = gaps.Min(g => g.From);
        var to = gaps.Max(g => g.To);
        var rows = await db.SearchChanges
            .AsNoTracking()
            .Where(c => c.Sequence >= from && c.Sequence <= to)
            .OrderBy(c => c.Sequence)
            .ToListAsync(cancellationToken);
        return [.. rows.Where(r => gaps.Any(g => g.From <= r.Sequence && r.Sequence <= g.To))];
    }

    /// <summary>
    /// The numbers missing among the newest <see cref="RecentWindow"/> up to <paramref name="last"/>, as gaps seen now:
    /// a transaction that took its number before <paramref name="last"/> may not have committed yet.
    /// </summary>
    public async Task<IReadOnlyList<FeedGap>> RecentGapsAsync(long last, CancellationToken cancellationToken = default)
    {
        var from = Math.Max(1, last - RecentWindow + 1);
        var seen = await db.SearchChanges
            .Where(c => c.Sequence >= from && c.Sequence <= last)
            .OrderBy(c => c.Sequence)
            .Select(c => c.Sequence)
            .ToListAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var gaps = new List<FeedGap>();
        var expected = from;
        foreach (var sequence in seen.Append(last + 1))
        {
            if (sequence > expected)
            {
                gaps.Add(new FeedGap(expected, sequence - 1, now));
            }

            expected = sequence + 1;
        }

        return gaps;
    }

    /// <summary>The shared rebuild generation: 0 until a rebuild is first asked for.</summary>
    public async Task<long> GenerationAsync(CancellationToken cancellationToken = default)
    {
        var value = await db.AppSettings.AsNoTracking().Where(s => s.Key == GenerationKey).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var generation) ? generation : 0;
    }

    /// <summary>Raises the rebuild generation by one, so every server rebuilds its index. Returns the new generation.</summary>
    public async Task<long> RaiseGenerationAsync(CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            var setting = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == GenerationKey, cancellationToken);
            var next = (long.TryParse(setting?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var current) ? current : 0) + 1;
            var value = next.ToString(CultureInfo.InvariantCulture);
            if (setting is null)
            {
                db.AppSettings.Add(new AppSettingEntity { Key = GenerationKey, Value = value });
            }
            else
            {
                setting.Value = value;
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return next;
            }
            catch (DbUpdateException) when (attempt < ServerWrites.Attempts)
            {
                // Two first requests both added the setting: read the winner's and raise it again.
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>The highest sequence trimmed so far: a server whose index has applied less must rebuild.</summary>
    public async Task<long> TrimmedThroughAsync(CancellationToken cancellationToken = default) =>
        await db.Counters.AsNoTracking().Where(c => c.Name == TrimmedThroughName).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken) ?? 0;

    /// <summary>Deletes the rows older than <see cref="Retention"/>, having first recorded how far that trims. Returns how many it deleted.</summary>
    public async Task<int> TrimAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = clock.GetUtcNow().UtcDateTime - Retention;
        if (await db.SearchChanges.Where(c => c.At < cutoff).MaxAsync(c => (long?)c.Sequence, cancellationToken) is not { } through)
        {
            return 0;
        }

        if (!await db.Counters.AnyAsync(c => c.Name == TrimmedThroughName, cancellationToken))
        {
            var counter = new CounterEntity { Name = TrimmedThroughName, Value = 0 };
            db.Counters.Add(counter);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another server made it first.
            }

            db.ChangeTracker.Clear();
        }

        await db.Counters
            .Where(c => c.Name == TrimmedThroughName && c.Value < through)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, through), cancellationToken);

        // A batch at a time, so a large delete never holds the table (every save writes to it) for long.
        var deleted = 0;
        while (true)
        {
            var upTo = await db.SearchChanges
                .Where(c => c.Sequence <= through)
                .OrderBy(c => c.Sequence)
                .Skip(TrimBatch - 1)
                .Select(c => (long?)c.Sequence)
                .FirstOrDefaultAsync(cancellationToken) ?? through;
            deleted += await db.SearchChanges.Where(c => c.Sequence <= upTo).ExecuteDeleteAsync(cancellationToken);
            if (upTo >= through)
            {
                return deleted;
            }
        }
    }
}
