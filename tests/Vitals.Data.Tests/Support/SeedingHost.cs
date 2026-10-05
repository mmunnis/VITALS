using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Data.Attachments;
using Vitals.Data.Secrets;

namespace Vitals.Data.Tests.Support;

/// <summary>
/// The domain services as the API registers them (<see cref="ServiceCollectionExtensions.AddVitalsData"/>), over a
/// migrated in-memory SQLite database of their own, with a fixed clock, a secret key and a temporary attachments folder.
/// The acting user is <see cref="SystemUser"/>, as at startup. Seeding tests resolve the seeders from it.
/// </summary>
internal sealed class SeedingHost : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly ServiceProvider _provider;

    public SeedingHost(DateTimeOffset? now = null)
    {
        var connectionString = $"Data Source=vitals-seed-{Guid.CreateVersion7():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();
        Clock = new FakeTimeProvider(now ?? new DateTimeOffset(TestData.Now));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Vitals"] = connectionString,
                [SecretKeyRing.ActiveKeyIdKey] = "test",
                [$"{SecretKeyRing.KeysSection}:test"] = SecretKeyRing.NewKey(),
            })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(Clock);
        services.Configure<StorageOptions>(options => options.AttachmentsPath = AttachmentsPath);
        services.AddVitalsData(configuration);
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.Migrate();
    }

    public FakeTimeProvider Clock { get; }

    public string AttachmentsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public DateOnly Today => DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime);

    /// <summary>Runs <paramref name="work"/> with a service of a new scope, as one request or one startup step would.</summary>
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> work)
        where TService : notnull
    {
        await using var scope = _provider.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>A context of its own, for reading what the services stored.</summary>
    public async Task<TResult> ReadAsync<TResult>(Func<VitalsDbContext, Task<TResult>> read)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    public void Dispose()
    {
        _provider.Dispose();
        SqliteConnection.ClearPool(_keepAlive);
        _keepAlive.Dispose();
        if (Directory.Exists(AttachmentsPath))
        {
            Directory.Delete(AttachmentsPath, recursive: true);
        }
    }
}
