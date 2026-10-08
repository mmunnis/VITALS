using System.Globalization;
using Microsoft.Data.SqlClient;

namespace Vitals.Api.Hosting;

/// <summary>
/// Startup work that must not run on two servers at once (the multi-server spec, 3.5): migrations, the roles, the
/// reference data, the admin account and the sample data run while this is held. A server that can't take it within
/// the timeout stops, saying why.
/// </summary>
public interface IStartupLock
{
    /// <summary>Waits for the lock; disposing the result gives it back.</summary>
    Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default);
}

/// <summary>SQLite: a database file can't be shared between servers, so there is only ever one, and nothing to wait for.</summary>
public sealed class NoStartupLock : IStartupLock
{
    public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default) => Task.FromResult<IAsyncDisposable>(Nothing.Instance);

    private sealed class Nothing : IAsyncDisposable
    {
        public static readonly Nothing Instance = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>
/// SQL Server: an application lock (<c>sp_getapplock</c>, exclusive, owned by the session) on a connection of its own,
/// unpooled so the session really ends with it. A second server waits up to the timeout, then finds the work done.
/// The resource is VITALS' own, not the one EF Core's migrations lock.
/// </summary>
public sealed class SqlServerStartupLock(string connectionString, TimeSpan timeout) : IStartupLock
{
    public const string Resource = "VITALS:Startup";

    /// <summary>Takes the lock and returns sp_getapplock's result: 0 or 1 when it is held, below 0 when it isn't.</summary>
    public const string AcquireSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = @resource, @LockMode = N'Exclusive', @LockOwner = N'Session', @LockTimeout = @timeoutMs;
        SELECT @result;
        """;

    public const string ReleaseSql = "EXEC sp_releaseapplock @Resource = @resource, @LockOwner = N'Session';";

    /// <summary>The command that takes the lock: its text, its parameters, and how long it may run (the wait, and some).</summary>
    public static (string Text, IReadOnlyList<SqlParameter> Parameters, int CommandTimeoutSeconds) AcquireCommand(TimeSpan timeout) =>
        (AcquireSql,
        [
            new SqlParameter("@resource", System.Data.SqlDbType.NVarChar, 255) { Value = Resource },
            new SqlParameter("@timeoutMs", System.Data.SqlDbType.Int) { Value = (int)timeout.TotalMilliseconds },
        ],
        (int)timeout.TotalSeconds + 30);

    /// <summary>Throws, saying why, unless sp_getapplock's result means the lock is held.</summary>
    public static void Check(int result, TimeSpan timeout)
    {
        if (result >= 0)
        {
            return;
        }

        var seconds = timeout.TotalSeconds.ToString("N0", CultureInfo.InvariantCulture);
        throw new InvalidOperationException(result switch
        {
            -1 => $"Another VITALS server kept the startup lock ({Resource}) for more than {seconds} seconds, so this one didn't run migrations alongside it. Start it again once the other has started, or raise Startup:LockTimeoutSeconds.",
            -2 => $"Waiting for the startup lock ({Resource}) was cancelled.",
            -3 => $"Waiting for the startup lock ({Resource}) was chosen as a deadlock victim.",
            _ => $"SQL Server could not give the startup lock ({Resource}): sp_getapplock returned {result.ToString(CultureInfo.InvariantCulture)}.",
        });
    }

    public async Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            var (text, parameters, commandTimeout) = AcquireCommand(timeout);
            await using var command = connection.CreateCommand();
            command.CommandText = text;
            command.CommandTimeout = commandTimeout;
            command.Parameters.AddRange([.. parameters]);
            Check(Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture), timeout);
            return new Held(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class Held(SqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = ReleaseSql;
                command.Parameters.Add(new SqlParameter("@resource", System.Data.SqlDbType.NVarChar, 255) { Value = Resource });
                await command.ExecuteNonQueryAsync();
            }
            catch (SqlException)
            {
                // Closing the session below gives the lock back too; an error here must not hide the startup's own.
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
