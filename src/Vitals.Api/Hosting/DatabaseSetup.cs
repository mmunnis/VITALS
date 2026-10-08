using Microsoft.Data.Sqlite;
using Vitals.Data;

namespace Vitals.Api.Hosting;

public static class DatabaseSetup
{
    public const string TestingEnvironment = "Testing";

    /// <summary>How long a server waits for another to finish its startup work (SQL Server only): 300 seconds unless set.</summary>
    public const string LockTimeoutKey = "Startup:LockTimeoutSeconds";

    private static readonly string ConnectionStringKey = $"ConnectionStrings:{VitalsDbOptions.ConnectionStringName}";

    /// <summary>
    /// Registers the VITALS database (Database:Provider, ConnectionStrings:Vitals) and the domain services. Register the
    /// signed-in <see cref="ICurrentUser"/> before calling this, so the services write the user's name, not "System".
    /// <list type="bullet">
    /// <item>Testing, with no connection string set: a fresh named in-memory SQLite database for this host.</item>
    /// <item>A relative SQLite file path is resolved against the content root (the API project folder under dotnet run).</item>
    /// <item>A named in-memory SQLite database is kept alive by <see cref="SqliteKeepAlive"/> for the host's lifetime.</item>
    /// </list>
    /// </summary>
    public static WebApplicationBuilder AddVitalsDatabase(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        if (builder.Environment.IsEnvironment(TestingEnvironment)
            && string.IsNullOrWhiteSpace(configuration.GetConnectionString(VitalsDbOptions.ConnectionStringName)))
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [VitalsDbOptions.ProviderKey] = nameof(DatabaseProvider.Sqlite),
                [ConnectionStringKey] = InMemoryConnectionString(),
            });
        }

        if (VitalsDbOptions.ReadProvider(configuration) == DatabaseProvider.Sqlite
            && configuration.GetConnectionString(VitalsDbOptions.ConnectionStringName) is { Length: > 0 } connectionString
            && ResolveSqliteFilePath(connectionString, builder.Environment.ContentRootPath) is { } resolved)
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { [ConnectionStringKey] = resolved });
        }

        builder.Services.AddVitalsData(configuration);
        builder.Services.AddSingleton<SqliteKeepAlive>();
        builder.Services.AddSingleton<IStartupLock>(_ => VitalsDbOptions.ReadProvider(configuration) == DatabaseProvider.SqlServer
            ? new SqlServerStartupLock(VitalsDbOptions.ReadConnectionString(configuration), LockTimeout(configuration))
            : new NoStartupLock());
        return builder;
    }

    /// <summary>Startup:LockTimeoutSeconds, from 1 to 3,600 (300 unless set).</summary>
    public static TimeSpan LockTimeout(IConfiguration configuration)
    {
        var seconds = configuration.GetValue(LockTimeoutKey, 300);
        return seconds is >= 1 and <= 3600
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidOperationException($"{LockTimeoutKey} must be from 1 to 3600, not {seconds}.");
    }

    /// <summary>A named in-memory SQLite database shared by every connection that uses the same name (Cache=Shared).</summary>
    public static string InMemoryConnectionString() => $"Data Source=vitals-test-{Guid.CreateVersion7():N};Mode=Memory;Cache=Shared";

    /// <summary>True for a named in-memory SQLite database, which disappears when its last connection closes.</summary>
    public static bool IsInMemory(SqliteConnectionStringBuilder builder) =>
        builder.Mode == SqliteOpenMode.Memory || builder.DataSource == ":memory:";

    /// <summary>The SQLite connection string with its file path made absolute, or null when there is nothing to resolve.</summary>
    public static string? ResolveSqliteFilePath(string connectionString, string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (IsInMemory(builder) || string.IsNullOrEmpty(builder.DataSource) || Path.IsPathRooted(builder.DataSource))
        {
            return null;
        }

        builder.DataSource = Path.GetFullPath(Path.Combine(contentRoot, builder.DataSource));
        return builder.ToString();
    }
}

/// <summary>
/// Holds one connection open to a named in-memory SQLite database, so the database lives as long as the host. Every
/// DbContext still opens its own connection, so concurrent requests never share one (a single connection is not
/// thread-safe). Does nothing for file databases and SQL Server.
/// </summary>
public sealed class SqliteKeepAlive(IConfiguration configuration) : IDisposable
{
    private SqliteConnection? _connection;

    public bool IsHolding => _connection is not null;

    /// <summary>Opens the connection when the database is a named in-memory SQLite database. Safe to call twice.</summary>
    public void Open()
    {
        if (_connection is not null || VitalsDbOptions.ReadProvider(configuration) != DatabaseProvider.Sqlite)
        {
            return;
        }

        var connectionString = VitalsDbOptions.ReadConnectionString(configuration);
        if (!DatabaseSetup.IsInMemory(new SqliteConnectionStringBuilder(connectionString)))
        {
            return;
        }

        var connection = new SqliteConnection(connectionString);
        connection.Open();
        _connection = connection;
    }

    public void Dispose()
    {
        if (_connection is null)
        {
            return;
        }

        // Pooled connections would otherwise keep the database (and its memory) alive after the host has gone.
        SqliteConnection.ClearPool(_connection);
        _connection.Dispose();
        _connection = null;
    }
}
