using Microsoft.EntityFrameworkCore;
using Vitals.Core.Search;
using Vitals.Data.Entities;
using Vitals.Data.Search;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>Reading the change feed, its gaps, trimming a week's rows, and the shared rebuild generation (sub-project 4 spec 4 and 6).</summary>
public sealed class SearchFeedTests : RecordTestBase
{
    private SearchFeed Feed(VitalsDbContext db) => new(db, Clock);

    private async Task<List<long>> AddChangesAsync(params int[] daysAgo)
    {
        await using var db = Database.CreateContext();
        var rows = daysAgo.Select(days => new SearchChangeEntity
        {
            EntityKind = SearchEntityKind.Record,
            EntityId = Guid.NewGuid(),
            RecordId = Guid.NewGuid(),
            Change = SearchChangeKind.Updated,
            At = TestData.Now.AddDays(-days),
        }).ToList();
        db.SearchChanges.AddRange(rows);
        await db.SaveChangesAsync();
        return [.. rows.Select(r => r.Sequence)];
    }

    [Fact]
    public async Task Rows_are_read_in_order_after_a_sequence_and_from_gaps()
    {
        var sequences = await AddChangesAsync(0, 0, 0, 0, 0, 0);
        await using var db = Database.CreateContext();

        Assert.Equal(sequences[2..5], (await Feed(db).AfterAsync(sequences[1], 3)).Select(c => c.Sequence));
        Assert.Equal(sequences[5], await Feed(db).LastSequenceAsync());
        Assert.Equal(
            [sequences[1], sequences[3], sequences[4]],
            (await Feed(db).InAsync([new FeedGap(sequences[1], sequences[1], TestData.Now), new FeedGap(sequences[3], sequences[4], TestData.Now)])).Select(c => c.Sequence));
        Assert.Empty(await Feed(db).InAsync([]));
    }

    [Fact]
    public async Task Numbers_missing_near_the_end_are_gaps_to_wait_for()
    {
        var sequences = await AddChangesAsync(0, 0, 0, 0, 0);
        await using var db = Database.CreateContext();
        await db.SearchChanges.Where(c => c.Sequence == sequences[1] || c.Sequence == sequences[2]).ExecuteDeleteAsync();

        Assert.Equal([new FeedGap(sequences[1], sequences[2], TestData.Now)], await Feed(db).RecentGapsAsync(sequences[4]));
        Assert.Equal(
            [new FeedGap(sequences[1], sequences[2], TestData.Now), new FeedGap(sequences[4] + 1, sequences[4] + 2, TestData.Now)],
            await Feed(db).RecentGapsAsync(sequences[4] + 2));
    }

    [Fact]
    public async Task Rows_older_than_a_week_are_trimmed_and_how_far_is_recorded()
    {
        var sequences = await AddChangesAsync(9, 8, 1, 0);
        await using var db = Database.CreateContext();
        Assert.Equal(0, await Feed(db).TrimmedThroughAsync());

        Assert.Equal(2, await Feed(db).TrimAsync());

        Assert.Equal(sequences[2..], await db.SearchChanges.OrderBy(c => c.Sequence).Select(c => c.Sequence).ToListAsync());
        Assert.Equal(sequences[1], await Feed(db).TrimmedThroughAsync());
        Assert.Equal(0, await Feed(db).TrimAsync());
        Assert.Equal(sequences[1], await Feed(db).TrimmedThroughAsync());
        Assert.Equal(sequences[3], await Feed(db).HighestAsync());
    }

    [Fact]
    public async Task A_feed_trimmed_empty_still_knows_the_highest_number_it_gave()
    {
        var sequences = await AddChangesAsync(9, 8);
        await using var db = Database.CreateContext();

        await Feed(db).TrimAsync();

        Assert.Equal((0L, sequences[1]), (await Feed(db).LastSequenceAsync(), await Feed(db).HighestAsync()));
    }

    [Fact]
    public async Task Many_rows_are_trimmed_a_batch_at_a_time()
    {
        var sequences = await AddChangesAsync([.. Enumerable.Repeat(8, SearchFeed.TrimBatch * 2 + 500), 0]);
        await using var db = Database.CreateContext();

        Assert.Equal(SearchFeed.TrimBatch * 2 + 500, await Feed(db).TrimAsync());

        Assert.Equal([sequences[^1]], await db.SearchChanges.Select(c => c.Sequence).ToListAsync());
    }

    [Fact]
    public async Task The_rebuild_generation_starts_at_zero_and_each_raise_is_audited()
    {
        await using (var db = Context())
        {
            Assert.Equal(0, await Feed(db).GenerationAsync());
            Assert.Equal(1, await Feed(db).RaiseGenerationAsync());
            Assert.Equal(2, await Feed(db).RaiseGenerationAsync());
            Assert.Equal(2, await Feed(db).GenerationAsync());
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityId == SearchFeed.GenerationKey).OrderBy(e => e.At).ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Update], events.Select(e => e.Action));
    }
}
