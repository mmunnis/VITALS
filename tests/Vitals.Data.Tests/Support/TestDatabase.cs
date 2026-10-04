using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// An in-memory SQLite database built by the real migrations. It lives as long as this object (the connection stays open).
/// Migrate fails when the model has changes the SQLite migrations do not cover, so every database test also guards them.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestDatabase()
    {
        _connection.Open();
        using var db = CreateContext();
        db.Database.Migrate();
    }

    /// <summary>A new context on the shared connection. Use one context per unit of work, as the app does.</summary>
    public VitalsDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<VitalsDbContext>()
            .UseSqlite(_connection, o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly))
            .AddInterceptors(interceptors)
            .Options);

    public void Dispose() => _connection.Dispose();
}
