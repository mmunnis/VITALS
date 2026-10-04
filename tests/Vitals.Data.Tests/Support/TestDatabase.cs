using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// A SQLite database built by the real migrations, for one test. Migrate fails when the model has changes the SQLite
/// migrations do not cover, so every database test also guards them.
/// <list type="bullet">
/// <item><c>new TestDatabase()</c>: in memory, with one connection kept open for this object's lifetime and shared by
/// every context. Fast, and right for almost every test.</item>
/// <item><see cref="OnFile"/>: a temporary file. Every context opens its own connection, as the app's contexts do.
/// Use it for races that involve a transaction a service opens: on the shared in-memory connection, a rival save made
/// while that transaction is open would join it instead of competing with it.</item>
/// </list>
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection? _connection;
    private readonly string? _path;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Migrate();
    }

    private TestDatabase(string path)
    {
        _path = path;
        Migrate();
    }

    /// <summary>
    /// A temporary file database, deleted on Dispose. Pooling is off so no connection outlives its context. Rivals only
    /// compete if they run on separate threads (<c>Task.Run</c>): the SQLite provider's async methods complete
    /// synchronously, so tasks started on one thread run one after another.
    /// </summary>
    public static TestDatabase OnFile() => new(Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db"));

    /// <summary>A new context. Use one context per unit of work, as the app does.</summary>
    public VitalsDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var builder = new DbContextOptionsBuilder<VitalsDbContext>();
        if (_connection is not null)
        {
            builder.UseSqlite(_connection, o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly));
        }
        else
        {
            builder.UseSqlite($"Data Source={_path};Pooling=False", o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly));
        }

        return new(builder.AddInterceptors(interceptors).Options);
    }

    public void Dispose()
    {
        _connection?.Dispose();
        if (_path is not null)
        {
            foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
            {
                File.Delete(_path + suffix);
            }
        }
    }

    private void Migrate()
    {
        using var db = CreateContext();
        db.Database.Migrate();
    }
}
