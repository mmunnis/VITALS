using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class HostDatabaseTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void The_testing_environment_uses_a_named_in_memory_database_kept_alive_by_the_host()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", db.Database.ProviderName);
        var connection = new SqliteConnectionStringBuilder(db.Database.GetConnectionString());
        Assert.Equal(SqliteOpenMode.Memory, connection.Mode);
        Assert.Equal(SqliteCacheMode.Shared, connection.Cache);
        Assert.StartsWith("vitals-test-", connection.DataSource, StringComparison.Ordinal);
        Assert.True(factory.Services.GetRequiredService<SqliteKeepAlive>().IsHolding);
    }

    [Fact]
    public async Task Migrations_are_applied_at_startup()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public void Each_host_gets_a_database_of_its_own()
    {
        using var first = factory.Services.CreateScope();
        using var second = factory.With().Services.CreateScope();

        Assert.NotEqual(
            first.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.GetConnectionString(),
            second.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.GetConnectionString());
    }

    [Fact]
    public async Task A_sqlite_file_database_gets_its_folder_and_tables_at_startup()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var path = Path.Combine(folder, "data", "vitals.db");
        try
        {
            await using (var host = factory.With(("ConnectionStrings:Vitals", $"Data Source={path};Pooling=False")))
            {
                using var scope = host.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
                Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
            }

            Assert.True(File.Exists(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Relative_sqlite_paths_are_resolved_against_the_content_root()
    {
        var root = Path.GetTempPath();

        var resolved = DatabaseSetup.ResolveSqliteFilePath("Data Source=App_Data/vitals.dev.db", root);

        Assert.Equal(Path.GetFullPath(Path.Combine(root, "App_Data", "vitals.dev.db")), new SqliteConnectionStringBuilder(resolved).DataSource);
    }

    [Theory]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=vitals-test-1;Mode=Memory;Cache=Shared")]
    [InlineData("Data Source=/srv/vitals/vitals.db")]
    public void In_memory_and_absolute_paths_are_left_alone(string connectionString)
    {
        Assert.Null(DatabaseSetup.ResolveSqliteFilePath(connectionString, Path.GetTempPath()));
    }
}
