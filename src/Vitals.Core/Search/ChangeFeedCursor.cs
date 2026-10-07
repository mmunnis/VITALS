namespace Vitals.Core.Search;

/// <summary>Sequence numbers <see cref="From"/> to <see cref="To"/> of the change feed, not seen yet, since <see cref="Since"/> (this server's clock).</summary>
public sealed record FeedGap(long From, long To, DateTime Since);

/// <summary>
/// Where a server is in the change feed (sub-project 4 spec 4, "gap-safe on both SQLite and SQL Server"). The database
/// gives each row its sequence number as the row is inserted, but transactions commit in their own order: a number
/// can be seen after a higher one, or never (a transaction rolled back, or SQL Server's identity skipping ahead). So
/// the cursor holds the highest number applied (<see cref="Last"/>) and the numbers below it not seen yet
/// (<see cref="Gaps"/>), which are read again on every poll until they turn up or have been open for
/// <see cref="GapWindow"/>, longer than any save's transaction lasts. Applying a row means indexing its system again
/// from the database as it is now, so rows applied late or twice do no harm; only a row never seen would.
/// </summary>
public sealed class ChangeFeedCursor
{
    /// <summary>How long a gap is waited for.</summary>
    public static readonly TimeSpan GapWindow = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The most gaps held; past it the two closest together are joined into one, waited for as long as the younger
    /// (numbers already applied between them are read again, which does no harm).
    /// </summary>
    public const int MaxGaps = 200;

    private readonly List<FeedGap> _gaps;

    public ChangeFeedCursor(long last, IEnumerable<FeedGap>? gaps = null)
    {
        Last = last;
        _gaps = [.. (gaps ?? []).Where(g => g.From <= g.To && g.To <= last).OrderBy(g => g.From)];
    }

    public long Last { get; private set; }

    public IReadOnlyList<FeedGap> Gaps => _gaps;

    /// <summary>Records rows read after <see cref="Last"/> (or out of a gap): numbers skipped become gaps seen <paramref name="now"/>.</summary>
    public void Saw(IEnumerable<long> sequences, DateTime now)
    {
        foreach (var sequence in sequences.Distinct().Order())
        {
            if (sequence <= Last)
            {
                Fill(sequence);
                continue;
            }

            if (sequence > Last + 1)
            {
                _gaps.Add(new FeedGap(Last + 1, sequence - 1, now));
            }

            Last = sequence;
        }

        while (_gaps.Count > MaxGaps)
        {
            var closest = Enumerable.Range(0, _gaps.Count - 1).MinBy(i => _gaps[i + 1].From - _gaps[i].To);
            var (first, second) = (_gaps[closest], _gaps[closest + 1]);
            _gaps[closest] = new FeedGap(first.From, second.To, first.Since > second.Since ? first.Since : second.Since);
            _gaps.RemoveAt(closest + 1);
        }
    }

    /// <summary>Gives up the gaps open longer than <see cref="GapWindow"/>. Returns how many.</summary>
    public int Expire(DateTime now) => _gaps.RemoveAll(g => now - g.Since > GapWindow);

    private void Fill(long sequence)
    {
        var index = _gaps.FindIndex(g => g.From <= sequence && sequence <= g.To);
        if (index < 0)
        {
            return;
        }

        var gap = _gaps[index];
        _gaps.RemoveAt(index);
        if (sequence < gap.To)
        {
            _gaps.Insert(index, gap with { From = sequence + 1 });
        }

        if (gap.From < sequence)
        {
            _gaps.Insert(index, gap with { To = sequence - 1 });
        }
    }
}
