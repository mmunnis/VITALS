using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Data;
using Vitals.Data.Dashboard;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;

namespace Vitals.Api.Hosting;

public static class StartupWork
{
    public const string LoggerName = "Vitals.Api.Startup";

    /// <summary>Reference data is seeded unless this is false (the API tests turn it off and add their own).</summary>
    public const string ReferenceDataKey = "Seed:ReferenceData";

    /// <summary>
    /// Outside Development, <c>Seed:SampleData</c> alone is not enough: this must be true too, because the sample data
    /// stores a known secret value.
    /// </summary>
    public const string SampleDataOutsideDevelopmentKey = "Seed:SampleDataOutsideDevelopment";

    /// <summary>
    /// The startup order of spec 3: the secret key (created in Development when there is none), the bulk exports folder
    /// and the search index folder (created and checked), the database (kept alive when in memory, its folder created when it is a SQLite file),
    /// migrations, the roles, the reference data, the admin account, the sample data (Seed:SampleData, which stores a
    /// secret value, so the key comes first), all under the startup lock (<see cref="IStartupLock"/>: one server at a
    /// time on SQL Server), then a warning about stored secret values whose key is gone.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        WarnWhenNotServedOverHttps(app, logger);
        DataProtectionSetup.WarnWhenKeysAreUnencrypted(app.Environment, app.Configuration, logger);
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckBulkExportsFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);
        SearchSetup.CheckIndexFolder(app.Services, app.Environment.ContentRootPath, app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);

        // Hashes the stand-in password for sign-ins with unknown names now, not during the first such sign-in.
        _ = app.Services.GetRequiredService<DummyPasswordCheck>();

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;

        // One server at a time (the multi-server spec, 3.5); the seeders also cope with another doing the same work.
        IAsyncDisposable held;
        try
        {
            held = await app.Services.GetRequiredService<IStartupLock>().AcquireAsync();
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "{Problem} VITALS cannot start.", ex is InvalidOperationException ? ex.Message : "The startup lock could not be taken.");
            throw;
        }

        await using (held)
        {
            await RunUnderLockAsync(app, services, logger);
        }

        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
        app.Services.GetRequiredService<ServerReadiness>().StartupDone();
    }

    /// <summary>
    /// The work only one server may do at a time: migrations, the dashboard's rows for records saved before them, the
    /// roles, reference data, the admin account and sample data.
    /// </summary>
    private static async Task RunUnderLockAsync(WebApplication app, IServiceProvider services, ILogger logger)
    {
        try
        {
            await services.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "The database could not be migrated, so VITALS cannot start. Fix the database or its connection string and start again.");
            throw;
        }

        await FillDashboardRowsAsync(services, logger);
        await MovePublicAddressAsync(services, logger);
        await IdentitySeeding.EnsureRolesAsync(services);
        if (app.Configuration.GetValue(ReferenceDataKey, true))
        {
            await SeedAsync(logger, "reference data", () => services.GetRequiredService<ReferenceDataSeeder>().SeedAsync());
        }

        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
        if (app.Configuration.GetValue<bool>(SampleDataSeeder.EnabledKey))
        {
            var development = app.Environment.IsDevelopment();
            if (!development && !app.Configuration.GetValue<bool>(SampleDataOutsideDevelopmentKey))
            {
                logger.LogWarning(
                    "{Setting} is on outside Development, so the sample data was not added. It stores a known secret value; to add it anyway, set {Switch} to true as well.",
                    SampleDataSeeder.EnabledKey,
                    SampleDataOutsideDevelopmentKey);
            }
            else
            {
                if (!development)
                {
                    logger.LogWarning(
                        "{Setting} is on outside Development ({Switch}). An empty database gets the sample systems, with a known secret value; turn it off on any server with real data.",
                        SampleDataSeeder.EnabledKey,
                        SampleDataOutsideDevelopmentKey);
                }

                await SeedAsync(
                    logger,
                    "sample data",
                    () => services.GetRequiredService<SampleDataSeeder>().SeedAsync(),
                    development ? " To start again, stop the API and delete the development database under App_Data, or set Seed:SampleData=false." : "");
            }
        }
    }

    /// <summary>
    /// The dashboard's contacts and missing fields for records saved before sub-project 5 (once a database). A failure
    /// doesn't stop startup: saves write their own rows, and the pass is tried again at the next start.
    /// </summary>
    private static async Task FillDashboardRowsAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            await services.GetRequiredService<DashboardRowsPass>().RunAsync();
        }
        catch (Exception ex)
        {
            services.GetRequiredService<VitalsDbContext>().ChangeTracker.Clear();
            logger.LogError(ex, "The dashboard's contacts and missing fields could not be filled in for records saved before them. They are tried again at the next start; until then Only mine and Incomplete may leave those records out.");
        }
    }

    /// <summary>
    /// The public address saved with the reminder settings moves to Settings (the admin screens spec, 3.4), once. A
    /// failure doesn't stop startup: it is tried again at the next start, and reminders wait for the address meanwhile.
    /// </summary>
    private static async Task MovePublicAddressAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            if (await SettingsService.MovePublicAddressAsync(services.GetRequiredService<VitalsDbContext>(), logger))
            {
                logger.LogInformation("The public address moved from the reminder settings to Settings.");
            }
        }
        catch (Exception ex)
        {
            services.GetRequiredService<VitalsDbContext>().ChangeTracker.Clear();
            logger.LogError(ex, "The public address could not be moved from the reminder settings to Settings. It is tried again at the next start; until then reminders have no address for their links.");
        }
    }

    /// <summary>A seeding step that fails stops startup, logged as Critical: the app must not run on half its reference data.</summary>
    private static async Task SeedAsync<T>(ILogger logger, string what, Func<Task<T>> seed, string wayOut = "")
    {
        try
        {
            await seed();
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "The {What} could not be seeded, so VITALS cannot start.{WayOut}", what, wayOut);
            throw;
        }
    }

    /// <summary>
    /// Outside Development the sign-in and antiforgery cookies are HTTPS-only. Once the server is listening, warns when
    /// none of its addresses is HTTPS (and it is not IIS in-process, where IIS holds the certificate, nor behind a listed
    /// proxy, which says when it was reached over HTTPS).
    /// </summary>
    private static void WarnWhenNotServedOverHttps(WebApplication app, ILogger logger)
    {
        if (app.Environment.IsDevelopment() || ProxySetup.IsConfigured(app.Configuration))
        {
            return;
        }

        app.Lifetime.ApplicationStarted.Register(() =>
        {
            var server = app.Services.GetRequiredService<IServer>();
            var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
            if (!HasHttps(addresses, server.GetType().Name))
            {
                logger.LogWarning(
                    "VITALS is not listening on an HTTPS address. Outside Development, sign-in and every change need HTTPS: serve it directly over HTTPS, "
                    + "run it in-process in IIS, or put it behind a proxy that terminates TLS and list that proxy in Proxy:KnownProxies or Proxy:KnownNetworks.");
            }
        });
    }

    /// <summary>True when an address is HTTPS, or the server is IIS in-process, which serves whatever bindings IIS has.</summary>
    public static bool HasHttps(IEnumerable<string> addresses, string serverTypeName) =>
        serverTypeName == "IISHttpServer" || addresses.Any(a => a.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    private static void CreateDatabaseFolder(IConfiguration configuration)
    {
        if (VitalsDbOptions.ReadProvider(configuration) != DatabaseProvider.Sqlite)
        {
            return;
        }

        var builder = new SqliteConnectionStringBuilder(VitalsDbOptions.ReadConnectionString(configuration));
        if (!DatabaseSetup.IsInMemory(builder) && Path.GetDirectoryName(builder.DataSource) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }
    }
}
