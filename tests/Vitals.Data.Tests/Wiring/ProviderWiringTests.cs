using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;

namespace Vitals.Data.Tests.Wiring;

public class ProviderWiringTests
{
    private static ServiceProvider Build(
        Dictionary<string, string?> settings,
        Action<IServiceCollection>? before = null,
        Action<IServiceCollection>? after = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        before?.Invoke(services);
        services.AddVitalsData(configuration);
        after?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private static string? MigrationsAssemblyOf(DbContext db) =>
        RelationalOptionsExtension.Extract(db.GetService<IDbContextOptions>()).MigrationsAssembly;

    [Fact]
    public void Sqlite_is_the_default_provider()
    {
        using var provider = Build(new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" });
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", db.Database.ProviderName);
        Assert.Equal("Vitals.Data.Sqlite", MigrationsAssemblyOf(db));
    }

    [Fact]
    public void SqlServer_is_chosen_by_configuration_without_connecting()
    {
        using var provider = Build(new()
        {
            ["Database:Provider"] = "SqlServer",
            ["ConnectionStrings:Vitals"] = "Server=vitals-sql.invalid;Database=Vitals;Integrated Security=true;TrustServerCertificate=true",
        });
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", db.Database.ProviderName);
        Assert.Equal("Vitals.Data.SqlServer", MigrationsAssemblyOf(db));
    }

    [Fact]
    public void Provider_names_ignore_case()
    {
        using var provider = Build(new() { ["Database:Provider"] = "sqlite", ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" });
        using var scope = provider.CreateScope();

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.ProviderName);
    }

    [Fact]
    public void An_unknown_provider_fails_with_a_clear_message()
    {
        using var provider = Build(new() { ["Database:Provider"] = "Oracle", ["ConnectionStrings:Vitals"] = "x" });
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
        Assert.Equal("Database:Provider must be Sqlite or SqlServer, not 'Oracle'.", error.Message);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData(" 1 ")]
    [InlineData("+1")]
    [InlineData("Sqlite, SqlServer")]
    public void Values_that_are_not_a_provider_name_are_rejected(string value)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Database:Provider"] = value }).Build();

        var error = Assert.Throws<InvalidOperationException>(() => VitalsDbOptions.ReadProvider(configuration));
        Assert.Equal($"Database:Provider must be Sqlite or SqlServer, not '{value}'.", error.Message);
    }

    [Fact]
    public void A_missing_connection_string_fails_with_a_clear_message()
    {
        using var provider = Build([]);
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
        Assert.Equal("The connection string 'ConnectionStrings:Vitals' is not set.", error.Message);
    }

    [Fact]
    public void Core_services_time_and_the_system_user_are_registered()
    {
        using var provider = Build(new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" });

        Assert.Same(provider.GetRequiredService<FieldTypeRegistry>(), provider.GetRequiredService<FieldTypeRegistry>());
        Assert.NotNull(provider.GetRequiredService<TemplateDefinitionValidator>());
        Assert.NotNull(provider.GetRequiredService<DocumentProcessor>());
        Assert.NotNull(provider.GetRequiredService<RecordProjector>());
        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
        Assert.Same(SystemUser.Instance, provider.GetRequiredService<ICurrentUser>());
    }

    [Fact]
    public void Registrations_made_before_AddVitalsData_win()
    {
        var registry = FieldTypeRegistry.CreateDefault();
        var user = new FixedUser();
        using var provider = Build(
            new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" },
            services => services.AddSingleton(registry).AddSingleton<ICurrentUser>(user));

        Assert.Same(registry, provider.GetRequiredService<FieldTypeRegistry>());
        Assert.Same(user, provider.GetRequiredService<ICurrentUser>());
    }

    [Fact]
    public void A_later_AddDbContext_replaces_the_connection_and_keeps_the_migrations_assembly()
    {
        // EF Core 10 applies every AddDbContext configuration in registration order, so the last one wins.
        using var connection = new SqliteConnection("DataSource=:memory:");
        using var provider = Build(
            new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" },
            after: services => services.AddDbContext<VitalsDbContext>(o => o.UseSqlite(connection)));
        using var scope = provider.CreateScope();
        var options = RelationalOptionsExtension.Extract(scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>());

        Assert.Same(connection, options.Connection);
        Assert.Equal("Vitals.Data.Sqlite", options.MigrationsAssembly);
    }

    [Fact]
    public void An_earlier_AddDbContext_is_overridden_by_AddVitalsData()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        using var provider = Build(
            new() { ["ConnectionStrings:Vitals"] = "Data Source=vitals.db" },
            before: services => services.AddDbContext<VitalsDbContext>(o => o.UseSqlite(connection)));
        using var scope = provider.CreateScope();
        var options = RelationalOptionsExtension.Extract(scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>());

        Assert.Null(options.Connection);
        Assert.Equal("Data Source=vitals.db", options.ConnectionString);
    }

    [Fact]
    public void Design_time_factories_never_need_the_api()
    {
        using var sqlite = new Vitals.Data.Sqlite.DesignTimeDbContextFactory().CreateDbContext([]);
        using var sqlServer = new Vitals.Data.SqlServer.DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", sqlite.Database.ProviderName);
        Assert.Equal("Vitals.Data.Sqlite", MigrationsAssemblyOf(sqlite));
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", sqlServer.Database.ProviderName);
        Assert.Equal("Vitals.Data.SqlServer", MigrationsAssemblyOf(sqlServer));
    }

    private sealed class FixedUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.CreateVersion7();

        public string DisplayName => "Michael Munnis";
    }
}
