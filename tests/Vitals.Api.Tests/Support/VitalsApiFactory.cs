using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests.Support;

/// <summary>
/// The API in the Testing environment: its own in-memory SQLite database, an admin account seeded with
/// <see cref="AdminPassword"/>, an in-memory secret key (never user-secrets), attachments in a temporary folder that is
/// deleted with the factory (and bulk exports in another, and each host's search index in one of its own), and a rate
/// limit high enough never to get in a test's way. Neither reference data nor
/// sample data is seeded, even when a test switches to the Development environment, so tests never depend on their
/// content: they add what they need (<see cref="ReferenceData"/>), and seeding tests turn them on
/// (<c>Seed:ReferenceData</c>, <c>Seed:SampleData</c>). No hosting startup assembly runs, so SpaProxy never starts the
/// Angular dev server from a test.
/// </summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Test-Admin-Pass1";
    public const string UserPassword = "Test-User-Pass1";
    public const string SecretKeyId = "test";

    /// <summary>A fixed 32-byte key, so every test host can read what another one stored in a shared file database.</summary>
    public static readonly string SecretKey = Convert.ToBase64String(Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray());

    /// <summary>Where this factory's hosts keep attachments (startup creates it, and checks that it can be written).</summary>
    public string AttachmentsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-attachments-{Guid.CreateVersion7():N}");

    /// <summary>Where this factory's hosts keep bulk exports' files (deleted with the factory).</summary>
    public string BulkExportsPath { get; } = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");

    /// <summary>
    /// The search index folders of this factory's hosts: one each, as each server has its own (a host made with
    /// <c>With</c> gets another). Deleted with the factory.
    /// </summary>
    public List<string> IndexPaths { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:AttachmentsPath", AttachmentsPath);
        builder.UseSetting("Storage:BulkExportsPath", BulkExportsPath);
        var indexPath = Path.Combine(Path.GetTempPath(), $"vitals-test-search-{Guid.CreateVersion7():N}");
        lock (IndexPaths)
        {
            IndexPaths.Add(indexPath);
        }

        builder.UseSetting("Search:IndexPath", indexPath);
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:ReferenceData", "false");
        builder.UseSetting("Seed:SampleData", "false");

        // The launch profiles turn on SpaProxy, and spa.proxy.json is copied next to the tests: never let a test host start the Angular dev server.
        builder.UseSetting(WebHostDefaults.PreventHostingStartupKey, "true");
        builder.UseSetting("Api:Limits:UnsafeRequestsPerWindow", "100000");
        builder.UseSetting("Api:Limits:SearchRequestsPerWindow", "100000");
        builder.UseSetting("Secrets:ActiveKeyId", SecretKeyId);
        builder.UseSetting($"Secrets:Keys:{SecretKeyId}", SecretKey);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(AttachmentsPath))
        {
            Directory.Delete(AttachmentsPath, recursive: true);
        }

        if (disposing && Directory.Exists(BulkExportsPath))
        {
            Directory.Delete(BulkExportsPath, recursive: true);
        }

        foreach (var indexPath in disposing ? IndexPaths : [])
        {
            if (Directory.Exists(indexPath))
            {
                Directory.Delete(indexPath, recursive: true);
            }
        }
    }
}

public static class FactoryExtensions
{
    /// <summary>A copy of the factory with extra settings (and a database of its own).</summary>
    public static WebApplicationFactory<Program> With(this WebApplicationFactory<Program> factory, params (string Key, string? Value)[] settings) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    /// <summary>Creates a user straight through Identity, so tests about other endpoints do not depend on the users endpoints.</summary>
    public static async Task<VitalsUser> CreateUserAsync(this WebApplicationFactory<Program> factory, string userName, params string[] roles)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        var user = new VitalsUser(userName) { DisplayName = $"{userName} (test)" };
        var created = await users.CreateAsync(user, VitalsApiFactory.UserPassword);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(e => e.Description)));
        if (roles.Length > 0)
        {
            Assert.True((await users.AddToRolesAsync(user, roles)).Succeeded);
        }

        return user;
    }

    /// <summary>A unique user name, so tests that share a factory never collide.</summary>
    public static string NewUserName(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..20];
}
