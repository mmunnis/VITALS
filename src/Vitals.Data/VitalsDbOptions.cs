using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Vitals.Data;

public enum DatabaseProvider
{
    Sqlite,
    SqlServer,
}

/// <summary>Provider selection, shared by the app (<see cref="ServiceCollectionExtensions.AddVitalsData"/>) and the design-time factories.</summary>
public static class VitalsDbOptions
{
    public const string ProviderKey = "Database:Provider";
    public const string ConnectionStringName = "Vitals";
    public const string SqliteMigrationsAssembly = "Vitals.Data.Sqlite";
    public const string SqlServerMigrationsAssembly = "Vitals.Data.SqlServer";

    /// <summary>Reads Database:Provider (Sqlite when missing; names ignore case).</summary>
    public static DatabaseProvider ReadProvider(IConfiguration configuration)
    {
        var value = configuration[ProviderKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return DatabaseProvider.Sqlite;
        }

        // Only the names count: Enum.TryParse would also accept numbers ("1", "+1") and comma lists ("Sqlite, SqlServer").
        var name = Enum.GetNames<DatabaseProvider>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new InvalidOperationException($"{ProviderKey} must be Sqlite or SqlServer, not '{value}'.")
            : Enum.Parse<DatabaseProvider>(name);
    }

    /// <summary>Reads ConnectionStrings:Vitals.</summary>
    public static string ReadConnectionString(IConfiguration configuration)
    {
        var value = configuration.GetConnectionString(ConnectionStringName);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"The connection string 'ConnectionStrings:{ConnectionStringName}' is not set.")
            : value;
    }

    /// <summary>Selects the provider and its migrations assembly. Never opens a connection.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, DatabaseProvider provider, string connectionString) =>
        provider switch
        {
            DatabaseProvider.Sqlite => builder.UseSqlite(connectionString, o => o.MigrationsAssembly(SqliteMigrationsAssembly)),
            DatabaseProvider.SqlServer => builder.UseSqlServer(connectionString, o => o.MigrationsAssembly(SqlServerMigrationsAssembly)),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown database provider."),
        };
}
