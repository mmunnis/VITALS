using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Data;

namespace Vitals.Api.Hosting;

public static class StartupWork
{
    /// <summary>
    /// The startup order of spec 3, as far as this phase goes: the database (kept alive when in memory, its folder
    /// created when it is a SQLite file), migrations, the roles, then the admin account. The secret key (Phase 4) and
    /// reference and sample data (Phase 5) join here later.
    /// </summary>
    public static async Task InitializeVitalsAsync(this WebApplication app)
    {
        app.Services.GetRequiredService<SqliteKeepAlive>().Open();
        CreateDatabaseFolder(app.Configuration);

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
        await IdentitySeeding.EnsureRolesAsync(services);
        await IdentitySeeding.SeedAdminAsync(services, app.Configuration);
    }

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
