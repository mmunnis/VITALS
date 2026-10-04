using Microsoft.EntityFrameworkCore;
using Vitals.Data.Knowledge;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Knowledge;

/// <summary>
/// Races against the numbering transaction. These use a file database so that every context has its own connection:
/// a rival then really competes for the counter row instead of joining the open transaction.
/// </summary>
public sealed class KnowledgeEntryNumberingRaceTests() : RecordTestBase(TestDatabase.OnFile())
{
    private static KnowledgeEntryInput Entry(string title) => new() { Title = title, Solution = "<p>Fixed.</p>" };

    private KnowledgeEntryService Service(VitalsDbContext db) => new(db, Registry, Clock, User);

    [Fact]
    public async Task Parallel_creates_take_distinct_consecutive_numbers()
    {
        var system = await CreateSystemAsync();

        // Microsoft.Data.Sqlite completes its async methods synchronously, so without Task.Run each create would finish
        // before the next one starts and nothing would compete.
        const int Creates = 16;
        var numbers = await Task.WhenAll(Enumerable.Range(1, Creates).Select(i => Task.Run(async () =>
        {
            await using var db = Database.CreateContext();
            var result = await Service(db).CreateAsync(system.Id, Entry($"Entry {i}"));
            Assert.True(result.IsOk, Describe(result));
            return result.Value!.Number;
        })));

        Assert.Equal(Enumerable.Range(1, Creates).Select(n => (long)n), numbers.Order());
    }

    [Fact]
    public async Task A_counter_row_a_rival_creates_at_the_same_moment_is_used()
    {
        var system = await CreateSystemAsync();
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            Assert.Equal(1, (await Service(other).CreateAsync(system.Id, Entry("Rival entry"))).Value!.Number);
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Service(db).CreateAsync(system.Id, Entry("My entry"));

            Assert.Equal(2, result.Value!.Number);
        }

        await using var read = Database.CreateContext();
        Assert.Equal(2, await read.Counters.Where(c => c.Name == KnowledgeEntryService.CounterName).Select(c => c.Value).SingleAsync());
    }
}
