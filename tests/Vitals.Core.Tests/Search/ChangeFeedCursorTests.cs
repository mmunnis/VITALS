using Vitals.Core.Search;

namespace Vitals.Core.Tests.Search;

/// <summary>A server's place in the change feed, safe against numbers that commit out of order or never (sub-project 4 spec 4).</summary>
public class ChangeFeedCursorTests
{
    private static readonly DateTime Now = new(2026, 10, 7, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Numbers_seen_in_order_move_the_cursor_on()
    {
        var cursor = new ChangeFeedCursor(0);

        cursor.Saw([1, 2, 3], Now);

        Assert.Equal((3L, 0), (cursor.Last, cursor.Gaps.Count));
    }

    [Fact]
    public void A_number_skipped_is_a_gap_until_it_turns_up()
    {
        var cursor = new ChangeFeedCursor(0);

        cursor.Saw([1, 4, 7], Now);
        Assert.Equal([new FeedGap(2, 3, Now), new FeedGap(5, 6, Now)], cursor.Gaps);
        Assert.Equal(7, cursor.Last);

        cursor.Saw([2, 6], Now.AddSeconds(1));
        Assert.Equal([new FeedGap(3, 3, Now), new FeedGap(5, 5, Now)], cursor.Gaps);

        cursor.Saw([3, 5, 8], Now.AddSeconds(2));
        Assert.Empty(cursor.Gaps);
        Assert.Equal(8, cursor.Last);
    }

    [Fact]
    public void A_gap_open_longer_than_any_transaction_is_given_up()
    {
        var cursor = new ChangeFeedCursor(0);
        cursor.Saw([2], Now);
        cursor.Saw([5], Now.AddMinutes(5));

        Assert.Equal(1, cursor.Expire(Now + ChangeFeedCursor.GapWindow + TimeSpan.FromSeconds(1)));

        Assert.Equal([new FeedGap(3, 4, Now.AddMinutes(5))], cursor.Gaps);
    }

    [Fact]
    public void Past_so_many_gaps_the_closest_are_joined_and_none_is_given_up()
    {
        var cursor = new ChangeFeedCursor(0);
        var seen = Enumerable.Range(1, ChangeFeedCursor.MaxGaps + 5).Select(i => (long)i * 2).ToList();

        cursor.Saw(seen, Now);

        Assert.Equal(ChangeFeedCursor.MaxGaps, cursor.Gaps.Count);
        Assert.All(Enumerable.Range(0, seen.Count).Select(i => (long)i * 2 + 1), missing => Assert.Contains(cursor.Gaps, g => g.From <= missing && missing <= g.To));
        Assert.Equal(new FeedGap(1, 11, Now), cursor.Gaps[0]);
    }

    [Fact]
    public void Joined_gaps_are_waited_for_as_long_as_the_younger()
    {
        var cursor = new ChangeFeedCursor(0);

        // 199 gaps, three apart (two numbers seen between each), then one more, then one closer than any: 201.
        cursor.Saw(Enumerable.Range(1, ChangeFeedCursor.MaxGaps - 1).SelectMany(i => new[] { i * 10L, i * 10L + 1 }), Now);
        cursor.Saw([1993], Now);
        cursor.Saw([1995], Now.AddMinutes(5));

        Assert.Equal(ChangeFeedCursor.MaxGaps, cursor.Gaps.Count);
        Assert.Equal(new FeedGap(1992, 1994, Now.AddMinutes(5)), cursor.Gaps[^1]);
    }

    [Fact]
    public void A_cursor_read_back_keeps_only_gaps_below_its_last_number()
    {
        var cursor = new ChangeFeedCursor(10, [new FeedGap(8, 8, Now), new FeedGap(12, 13, Now), new FeedGap(3, 4, Now)]);

        Assert.Equal([new FeedGap(3, 4, Now), new FeedGap(8, 8, Now)], cursor.Gaps);
    }
}
