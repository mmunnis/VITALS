using Microsoft.EntityFrameworkCore;

namespace Vitals.Data.Tests.Support;

public sealed class TestDatabaseTests
{
    [Fact]
    public void In_memory_contexts_share_one_connection()
    {
        using var database = new TestDatabase();
        using var first = database.CreateContext();
        using var second = database.CreateContext();

        Assert.Same(first.Database.GetDbConnection(), second.Database.GetDbConnection());
    }

    [Fact]
    public async Task File_contexts_each_open_their_own_connection_to_the_same_data()
    {
        using var database = TestDatabase.OnFile();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();

        first.Counters.Add(new() { Name = "Probe", Value = 7 });
        await first.SaveChangesAsync();

        Assert.NotSame(first.Database.GetDbConnection(), second.Database.GetDbConnection());
        Assert.Equal(7, (await second.Counters.SingleAsync(c => c.Name == "Probe")).Value);
    }

    [Fact]
    public void A_file_database_is_deleted_when_disposed()
    {
        string path;
        using (var database = TestDatabase.OnFile())
        {
            using var db = database.CreateContext();
            path = db.Database.GetDbConnection().DataSource;
            Assert.True(File.Exists(path));
        }

        Assert.False(File.Exists(path));
    }
}
