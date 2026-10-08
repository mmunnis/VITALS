using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Records;
using Vitals.Data.Dashboard;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>The one-off pass that fills the dashboard's rows for records saved before they existed (sub-project 5 spec 3 "5a").</summary>
public sealed class DashboardRowsPassTests : RecordTestBase
{
    [Fact]
    public async Task Records_saved_before_the_rows_existed_get_them_once()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"supportContacts":[{"name":"HRIS Team","email":"HRIS@riverton.example","isInternal":true}]}""") with { OwnerEmail = "dana@riverton.example" });
        var feed = await CreateComponentAsync(system.Id, ComponentInput() with { OwnerEmail = "nadia@riverton.example" });
        var before = await RowsAsync();
        await ForgetRowsAsync();

        var first = await RunAsync();
        var second = await RunAsync();

        Assert.Equal((2, 0), (first, second));
        Assert.Equal(before, await RowsAsync());
        Assert.Equal(
            ["dana@riverton.example", "hris@riverton.example", "nadia@riverton.example"],
            before.Contacts.Select(c => c.Email).Order(StringComparer.Ordinal));
        Assert.Equal([(system.Id, "vendorName")], before.Missing);
        Assert.Contains(before.Contacts, c => c == (feed.Id, system.Id, "nadia@riverton.example"));
    }

    [Fact]
    public async Task A_pass_that_stopped_part_way_runs_again_without_doubling_a_row()
    {
        var system = await CreateSystemAsync(SystemInput() with { OwnerEmail = "dana@riverton.example" });
        var before = await RowsAsync();

        // Rows written, but the counter never was.
        Assert.Equal(1, await RunAsync());
        await using (var db = Database.CreateContext())
        {
            await db.Counters.Where(c => c.Name == DashboardRowsPass.CounterName).ExecuteDeleteAsync();
        }

        Assert.Equal(1, await RunAsync());
        Assert.Equal(before, await RowsAsync());
        Assert.Equal([(system.Id, system.Id, "dana@riverton.example")], before.Contacts);
    }

    [Fact]
    public async Task A_record_that_cant_be_read_is_left_without_rows_and_never_stops_the_rest()
    {
        var harbor = await CreateSystemAsync(SystemInput() with { OwnerEmail = "dana@riverton.example" });
        var broken = await CreateSystemAsync(SystemInput("Riverton ERP") with { OwnerEmail = "erp@riverton.example" });
        await ForgetRowsAsync();
        await using (var db = Database.CreateContext())
        {
            await db.Records.Where(r => r.Id == broken.Id).ExecuteUpdateAsync(set => set.SetProperty(r => r.Document, "not json"));
        }

        Assert.Equal(1, await RunAsync());
        Assert.Equal([(harbor.Id, harbor.Id, "dana@riverton.example")], (await RowsAsync()).Contacts);
        Assert.Equal(0, await RunAsync());
    }

    [Fact]
    public async Task A_save_that_lands_while_a_system_is_filled_in_wins()
    {
        var harbor = await CreateSystemAsync(SystemInput() with { OwnerEmail = "dana@riverton.example" });
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Context();
            var result = await Records(other).UpdateAsync(harbor.Id, Edit(harbor) with { OwnerEmail = "priya@riverton.example" });
            Assert.True(result.IsOk, Describe(result));
        });

        await using (var db = Context(rival))
        {
            Assert.Equal(1, await new DashboardRowsPass(db, new RecordProjector(Registry), NullLogger<DashboardRowsPass>.Instance).RunAsync());
        }

        Assert.Equal([(harbor.Id, harbor.Id, "priya@riverton.example")], (await RowsAsync()).Contacts);
    }

    private async Task<int> RunAsync()
    {
        await using var db = Context();
        return await new DashboardRowsPass(db, new RecordProjector(Registry), NullLogger<DashboardRowsPass>.Instance).RunAsync();
    }

    private async Task ForgetRowsAsync()
    {
        await using var db = Database.CreateContext();
        await db.RecordContacts.ExecuteDeleteAsync();
        await db.MissingFields.ExecuteDeleteAsync();
    }

    private async Task<Rows> RowsAsync()
    {
        await using var db = Database.CreateContext();
        var contacts = await db.RecordContacts.AsNoTracking().OrderBy(c => c.RecordId).ThenBy(c => c.Position).Select(c => new { c.RecordId, c.SystemId, c.Email }).ToListAsync();
        var missing = await db.MissingFields.AsNoTracking().OrderBy(m => m.RecordId).ThenBy(m => m.Position).Select(m => new { m.RecordId, m.FieldKey }).ToListAsync();
        return new Rows([.. contacts.Select(c => (c.RecordId, c.SystemId, c.Email))], [.. missing.Select(m => (m.RecordId, m.FieldKey))]);
    }

    private sealed record Rows(List<(Guid RecordId, Guid SystemId, string? Email)> Contacts, List<(Guid RecordId, string FieldKey)> Missing)
    {
        public bool Equals(Rows? other) => other is not null && Contacts.SequenceEqual(other.Contacts) && Missing.SequenceEqual(other.Missing);

        public override int GetHashCode() => Contacts.Count;
    }
}
