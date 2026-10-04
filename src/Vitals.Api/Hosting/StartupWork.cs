using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Data;

namespace Vitals.Api.Hosting;

public static class StartupWork
{
    public const string LoggerName = "Vitals.Api.Startup";

    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the secret key (created in Development when there is
    /// none), the attachments folder (created and checked), the database (kept alive when in memory, its folder created
    /// when it is a SQLite file), migrations, the roles, the admin account, then a warning about stored secret values
    /// whose key is gone. Reference and sample data (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        WarnWhenNotServedOverHttps(app, logger);
        SecretKeySetup.Resolve(app, logger);
        StorageSetup.CheckAttachmentsFolder(app.Services, logger);

        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);

        // Hashes the stand-in password for sign-ins with unknown names now, not during the first such sign-in.
        _ = app.Services.GetRequiredService<DummyPasswordCheck>();

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        try
        {
            await services.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "The database could not be migrated, so VITALS cannot start. Fix the database or its connection string and start again.");
            throw;
        }

        await IdentitySeeding.EnsureRolesAsync(services);
        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
        await SecretKeySetup.WarnAboutUnreadableValuesAsync(services, logger);
    }

    /// <summary>
    /// Outside Development the sign-in and antiforgery cookies are HTTPS-only. Once the server is listening, warns when
    /// none of its addresses is HTTPS (and it is not IIS in-process, where IIS holds the certificate).
    /// </summary>
    private static void WarnWhenNotServedOverHttps(WebApplication app, ILogger logger)
    {
        if (app.Environment.IsDevelopment())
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
                    + "run it in-process in IIS, or put it behind a proxy that terminates TLS (forwarded headers are not supported yet, so that does not work for now).");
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
