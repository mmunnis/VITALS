using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Vitals.Data.Tests.Migrations;

public class MigrationTests
{
    private static readonly string[] Tables =
    [
        "AppSettings", "AttachmentChunks", "AttachmentText", "Attachments", "AuditEvents", "BulkExportChunks", "BulkExportJobs", "Counters",
        "DataProtectionKeys", "ExpiryWatches", "FieldIndex", "KnowledgeEntries", "LookupValues", "MissingFields", "RecordContacts", "RecordLinks", "Records", "Reviews",
        "ReminderAcknowledgements", "ReminderDeliveries", "ReminderDeliveryItems", "ReminderItems", "ReminderRuns",
        "SearchChanges", "TemplateDrafts", "TemplateVersions", "Templates",
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens",
        "AspNetUsers", "SecretValues", "UserPreferences",
    ];

    [Fact]
    public async Task Sqlite_migrations_create_every_table()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = SqliteContext(connection);

        await db.Database.MigrateAsync();

        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        var tables = await db.Database
            .SqlQueryRaw<string>("""SELECT "name" AS "Value" FROM "sqlite_master" WHERE "type" = 'table' AND "name" NOT LIKE 'sqlite%' AND "name" NOT LIKE '__EF%' ORDER BY "name" """)
            .ToListAsync();
        Assert.Equal(Tables.Order(StringComparer.Ordinal), tables);
    }

    [Fact]
    public async Task Sqlite_model_matches_its_migrations()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await using var db = SqliteContext(connection);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders", "LastSignIn", "TemplateDrafts", "MicrosoftSignIn", "AuditHistory"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void SqlServer_model_matches_its_migrations_without_connecting()
    {
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        Assert.Equal(["Initial", "ArchiveBatch", "Identity", "SecretsAndAudit", "Search", "MultiServer", "Dashboard", "Reminders", "LastSignIn", "TemplateDrafts", "MicrosoftSignIn", "AuditHistory"], db.Database.GetMigrations().Select(m => m[(m.IndexOf('_', StringComparison.Ordinal) + 1)..]));
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(guard.Attempted);
    }

    [Fact]
    public void SqlServer_keys_have_explicit_lengths_and_fit_the_index_size_limits()
    {
        var guard = new NoConnectionInterceptor();
        using var db = SqlServerContext(guard);

        var script = db.Database.GenerateCreateScript();
        var tables = db.GetService<IDesignTimeModel>().Model.GetRelationalModel().Tables.ToList();
        var primaryKeys = tables.Select(t => t.PrimaryKey!).ToList();
        var otherKeys = tables
            .SelectMany(t => t.Indexes.Select(i => (Name: i.Name, Columns: i.Columns))
                .Concat(t.UniqueConstraints.Where(u => !u.GetIsPrimaryKey()).Select(u => (Name: u.Name, Columns: u.Columns))))
            .ToList();
        var keyedStrings = primaryKeys.SelectMany(k => k.Columns)
            .Concat(otherKeys.SelectMany(k => k.Columns))
            .Where(c => c.PropertyMappings.First().Property.ClrType == typeof(string))
            .Distinct();

        Assert.Contains("CREATE TABLE [Records]", script);

        // SQL Server would silently give a keyed string without a length nvarchar(450); every one is sized on purpose.
        Assert.Empty(keyedStrings.Where(c => c.PropertyMappings.First().Property.GetMaxLength() is null).Select(c => $"{c.Table.Name}.{c.Name}"));

        // Clustered primary keys are limited to 900 bytes, other index keys to 1,700.
        Assert.Empty(primaryKeys.Where(k => k.Columns.Sum(KeyBytes) > 900).Select(k => k.Name));
        Assert.Empty(otherKeys.Where(k => k.Columns.Sum(KeyBytes) > 1700).Select(k => k.Name));
        Assert.Equal(1064, otherKeys.Single(k => k.Name == "IX_FieldIndex_TermKind_Value").Columns.Sum(KeyBytes));
        Assert.False(guard.Attempted);
    }

    private static int KeyBytes(IColumn column) => column.StoreType switch
    {
        "uniqueidentifier" => 16,
        "int" => 4,
        "bigint" => 8,
        "bit" => 1,
        "date" => 3,
        "datetime2" => 8,
        var type when type.StartsWith("nvarchar(", StringComparison.Ordinal) && !type.Contains("max", StringComparison.Ordinal) =>
            2 * int.Parse(type["nvarchar(".Length..^1], System.Globalization.CultureInfo.InvariantCulture),
        var type => throw new InvalidOperationException($"Add the key size of {type} for {column.Table.Name}.{column.Name}."),
    };

    private static VitalsDbContext SqlServerContext(NoConnectionInterceptor guard)
    {
        var options = new DbContextOptionsBuilder<VitalsDbContext>();
        VitalsDbOptions.Configure(options, DatabaseProvider.SqlServer, "Server=vitals-sql.invalid;Database=Vitals;Integrated Security=true;Connect Timeout=1");
        options.AddInterceptors(guard);
        return new VitalsDbContext(options.Options);
    }

    private static VitalsDbContext SqliteContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<VitalsDbContext>()
            .UseSqlite(connection, o => o.MigrationsAssembly(VitalsDbOptions.SqliteMigrationsAssembly))
            .Options);

    /// <summary>Fails the test if anything tries to open a connection.</summary>
    private sealed class NoConnectionInterceptor : DbConnectionInterceptor
    {
        public bool Attempted { get; private set; }

        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            Attempted = true;
            throw new InvalidOperationException("This check must not connect to SQL Server.");
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Attempted = true;
            throw new InvalidOperationException("This check must not connect to SQL Server.");
        }
    }
}
