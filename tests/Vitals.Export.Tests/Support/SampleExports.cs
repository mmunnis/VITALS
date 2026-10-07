using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Export;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Attachments;
using Vitals.Data.Export;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Search.Extraction;

namespace Vitals.Export.Tests.Support;

/// <summary>
/// The sample data (Harbor HR, SQLCLUS01 and the rest), seeded once for a test class on the brief's day, October 3,
/// 2026 at 14:32 UTC, so every sample date is the one the approved samples show. Exports are built by the real
/// <see cref="ExportBuilder"/> as Marcus Lee, over a migrated in-memory SQLite database and a temporary attachments folder.
/// </summary>
public sealed class SampleExports : IAsyncLifetime
{
    public static readonly DateTimeOffset Now = new(2026, 10, 3, 14, 32, 0, TimeSpan.Zero);

    private readonly SqliteConnection _keepAlive;
    private readonly ServiceProvider _provider;

    public SampleExports()
    {
        var connectionString = $"Data Source=vitals-export-{Guid.CreateVersion7():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Vitals"] = connectionString,
                [SecretKeyRing.ActiveKeyIdKey] = "test",
                [$"{SecretKeyRing.KeysSection}:test"] = SecretKeyRing.NewKey(),
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        services.AddSingleton<ICurrentUser>(new ExportingUser());
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public string AttachmentsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-export-test-{Guid.CreateVersion7():N}");

    public async Task InitializeAsync()
    {
        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>().SeedAsync();
        Assert.True(await scope.ServiceProvider.GetRequiredService<SampleDataSeeder>().SeedAsync());
    }

    public Task DisposeAsync()
    {
        _provider.Dispose();
        SqliteConnection.ClearPool(_keepAlive);
        _keepAlive.Dispose();
        if (Directory.Exists(AttachmentsPath))
        {
            Directory.Delete(AttachmentsPath, recursive: true);
        }

        return Task.CompletedTask;
    }

    /// <summary>The on-call summary of the named record in this format, as the API builds it.</summary>
    public async Task<OnCallSummary> BuildOnCallAsync(string recordName, ExportFormat format)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        var id = await db.Records.Where(r => r.Name == recordName).Select(r => r.Id).SingleAsync();
        var built = await scope.ServiceProvider.GetRequiredService<OnCallBuilder>().BuildAsync(id, format);
        Assert.True(built.IsOk, built.Message);
        return built.Value!;
    }

    /// <summary>The export of the named record with these options, as the API builds it.</summary>
    public async Task<ExportBundle> BuildAsync(string recordName, ExportOptions options)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        var id = await db.Records.Where(r => r.Name == recordName).Select(r => r.Id).SingleAsync();
        var built = await scope.ServiceProvider.GetRequiredService<ExportBuilder>().BuildAsync(id, options);
        Assert.True(built.IsOk, built.Message);
        return built.Value!;
    }

    private sealed class ExportingUser : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.Parse("01900000-0000-7000-8000-00000000ee01");

        public string DisplayName => "Marcus Lee";
    }
}
