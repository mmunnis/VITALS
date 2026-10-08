using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The startup lock (the multi-server spec, 3.5): on SQL Server an application lock of VITALS' own, taken with a
/// timeout, so two servers never migrate or seed at once; on SQLite nothing to wait for. SQL Server isn't available
/// where VITALS is built, so its lock is checked by the command it sends and by how it reads the answer.
/// </summary>
public class StartupLockTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void On_sql_server_the_lock_is_an_exclusive_session_lock_of_its_own_waited_for_up_to_the_timeout()
    {
        var (text, parameters, commandTimeout) = SqlServerStartupLock.AcquireCommand(TimeSpan.FromSeconds(300));

        Assert.Equal(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = @resource, @LockMode = N'Exclusive', @LockOwner = N'Session', @LockTimeout = @timeoutMs;
            SELECT @result;
            """,
            text);
        Assert.Equal(["@resource=VITALS:Startup", "@timeoutMs=300000"], parameters.Select(p => $"{p.ParameterName}={p.Value}"));
        Assert.Equal(330, commandTimeout);
        Assert.Equal("EXEC sp_releaseapplock @Resource = @resource, @LockOwner = N'Session';", SqlServerStartupLock.ReleaseSql);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, null)]
    [InlineData(-1, "Another VITALS server kept the startup lock (VITALS:Startup) for more than 300 seconds, so this one didn't run migrations alongside it. Start it again once the other has started, or raise Startup:LockTimeoutSeconds.")]
    [InlineData(-2, "Waiting for the startup lock (VITALS:Startup) was cancelled.")]
    [InlineData(-3, "Waiting for the startup lock (VITALS:Startup) was chosen as a deadlock victim.")]
    [InlineData(-999, "SQL Server could not give the startup lock (VITALS:Startup): sp_getapplock returned -999.")]
    public void Only_a_lock_sql_server_gave_lets_startup_go_on(int result, string? refusal)
    {
        var error = Record.Exception(() => SqlServerStartupLock.Check(result, TimeSpan.FromSeconds(300)));

        Assert.Equal(refusal, error?.Message);
    }

    [Fact]
    public void Sql_server_gets_its_lock_and_sqlite_none_and_the_timeout_is_checked()
    {
        static IStartupLock LockFor(string provider, string? timeout = null)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.Configuration["Database:Provider"] = provider;
            builder.Configuration["ConnectionStrings:Vitals"] = provider == "SqlServer" ? "Server=db.riverton.example;Database=Vitals;Integrated Security=true" : "Data Source=vitals.db";
            builder.Configuration[DatabaseSetup.LockTimeoutKey] = timeout;
            builder.AddVitalsDatabase();
            return builder.Services.BuildServiceProvider().GetRequiredService<IStartupLock>();
        }

        Assert.IsType<SqlServerStartupLock>(LockFor("SqlServer"));
        Assert.IsType<NoStartupLock>(LockFor("Sqlite"));
        Assert.Equal("Startup:LockTimeoutSeconds must be from 1 to 3600, not 0.", Assert.Throws<InvalidOperationException>(() => LockFor("SqlServer", "0")).Message);
    }

    [Fact]
    public async Task On_sqlite_the_lock_is_nothing_to_wait_for()
    {
        var startupLock = factory.Services.GetRequiredService<IStartupLock>();

        var both = await Task.WhenAll(startupLock.AcquireAsync(), startupLock.AcquireAsync()).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsType<NoStartupLock>(startupLock);
        foreach (var held in both)
        {
            await held.DisposeAsync();
        }
    }

    [Fact]
    public void A_lock_that_cannot_be_taken_stops_startup_saying_why()
    {
        var logs = new LogCollector();
        var host = factory.With().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddSingleton<IStartupLock>(new RefusedLock()));
        });

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal(RefusedLock.Message, error.Message);
        var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
        Assert.Equal((StartupWork.LoggerName, $"{RefusedLock.Message} VITALS cannot start."), (critical.Category, critical.Message));
    }

    [Fact]
    public async Task Migrations_and_seeding_run_while_the_lock_is_held()
    {
        var recording = new RecordingLock();
        await using var host = factory.With().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IStartupLock>(provider => recording.For(provider))));

        _ = host.Services;

        Assert.Equal((0, true), (recording.MigrationsWhenTaken, recording.AdminWhenGivenBack));
    }

    /// <summary>Notes what was done when the lock was taken and when it was given back.</summary>
    private sealed class RecordingLock
    {
        public int MigrationsWhenTaken { get; private set; } = -1;

        public bool AdminWhenGivenBack { get; private set; }

        public IStartupLock For(IServiceProvider provider) => new Lock(this, provider);

        private sealed class Lock(RecordingLock recording, IServiceProvider provider) : IStartupLock
        {
            public async Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default)
            {
                await using var scope = provider.CreateAsyncScope();
                recording.MigrationsWhenTaken = (await scope.ServiceProvider.GetRequiredService<Vitals.Data.VitalsDbContext>().Database.GetAppliedMigrationsAsync(cancellationToken)).Count();
                return new Held(recording, provider);
            }
        }

        private sealed class Held(RecordingLock recording, IServiceProvider provider) : IAsyncDisposable
        {
            public async ValueTask DisposeAsync()
            {
                await using var scope = provider.CreateAsyncScope();
                var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Vitals.Data.Entities.VitalsUser>>();
                recording.AdminWhenGivenBack = await users.FindByNameAsync("admin") is not null;
            }
        }
    }

    private sealed class RefusedLock : IStartupLock
    {
        public const string Message = "Another VITALS server kept the startup lock (VITALS:Startup) for more than 300 seconds.";

        public Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default) => throw new InvalidOperationException(Message);
    }
}
