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

    [Fact]
    public void A_file_that_cannot_be_migrated_is_deleted_before_the_error_is_rethrown()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db");
        File.WriteAllText(path, "this is not a database, and it is long enough that SQLite looks at it ".PadRight(4096, '.'));

        Assert.ThrowsAny<Exception>(() => TestDatabase.OnFile(path));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void One_file_that_cannot_be_deleted_does_not_stop_the_others_or_throw()
    {
        var database = TestDatabase.OnFile();
        string path;
        using (var db = database.CreateContext())
        {
            path = db.Database.GetDbConnection().DataSource;
        }

        // File.Delete refuses a directory, so this stands in for a file that is locked.
        Directory.CreateDirectory(path + "-journal");
        File.WriteAllText(path + "-wal", "leftover");
        try
        {
            Assert.Null(Record.Exception(database.Dispose));

            Assert.False(File.Exists(path));
            Assert.False(File.Exists(path + "-wal"));
        }
        finally
        {
            Directory.Delete(path + "-journal");
        }
    }
}
