using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Core.Fields;
using Vitals.Data.Records;
using Vitals.Data.Secrets;

namespace Vitals.Api.Tests;

public class SecretKeyStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>The factory's test key switched off: a blank key and no active key id.</summary>
    private static readonly (string, string?)[] NoKey = [("Secrets:ActiveKeyId", ""), ($"Secrets:Keys:{VitalsApiFactory.SecretKeyId}", "")];

    private WebApplicationFactory<Program> Hosted(string environment, LogCollector logs, params (string Key, string? Value)[] settings) => factory
        .With(settings)
        .WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
        });

    [Theory]
    [InlineData("Production")]
    [InlineData("Testing")]
    public void Outside_development_a_missing_key_stops_startup_with_a_clear_message(string environment)
    {
        var logs = new LogCollector();

        var error = Assert.Throws<InvalidOperationException>(() => Hosted(environment, logs, NoKey).CreateClient());

        Assert.Equal(SecretKeyRing.NotConfiguredMessage, error.Message);
        var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
        Assert.Equal(StartupWork.LoggerName, critical.Category);
        Assert.Contains("Secrets:ActiveKeyId", critical.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_malformed_key_stops_startup_without_echoing_it()
    {
        var logs = new LogCollector();

        var error = Assert.Throws<InvalidOperationException>(() =>
            Hosted("Production", logs, ($"Secrets:Keys:{VitalsApiFactory.SecretKeyId}", "dG9vLXNob3J0")).CreateClient());

        Assert.Equal("Secrets:Keys:test must be a base64-encoded 32-byte (256-bit) key.", error.Message);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains("dG9vLXNob3J0", StringComparison.Ordinal));
    }

    [Fact]
    public void The_configured_key_is_used_and_nothing_is_written_to_user_secrets()
    {
        var logs = new LogCollector();

        var ring = Hosted("Development", logs).Services.GetRequiredService<SecretKeyRing>();

        Assert.Equal(VitalsApiFactory.SecretKeyId, ring.ActiveKeyId);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains("user-secrets", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_development_without_any_key_setting_creates_a_key()
    {
        static IConfiguration Settings(params (string, string?)[] values) =>
            new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Item1, v.Item2))).Build();

        Assert.True(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment(Environments.Development), Settings()));
        Assert.False(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment(Environments.Production), Settings()));
        Assert.False(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment("Testing"), Settings()));
        Assert.False(SecretKeySetup.ShouldCreateDevelopmentKey(new TestEnvironment(Environments.Development), Settings(("Secrets:ActiveKeyId", "k1"))));
    }

    [Fact]
    public void The_development_key_is_written_into_the_user_secrets_file_beside_what_it_holds()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "usersecrets", "secrets.json");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, """{ "ConnectionStrings:Vitals": "Data Source=mine.db" }""");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 4, 9, 0, 0, TimeSpan.Zero));

            var (written, created) = SecretKeySetup.EnsureDevelopmentKey(file, clock);

            Assert.True(created);
            var stored = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            Assert.Equal("Data Source=mine.db", stored["ConnectionStrings:Vitals"]!.GetValue<string>());
            Assert.Equal("dev-20261004", stored["Secrets:ActiveKeyId"]!.GetValue<string>());
            Assert.Equal(written["Secrets:Keys:dev-20261004"], stored["Secrets:Keys:dev-20261004"]!.GetValue<string>());
            Assert.Equal("dev-20261004", SecretKeyRing.FromConfiguration(new ConfigurationBuilder().AddJsonFile(file).Build()).ActiveKeyId);
            Assert.Equal(["secrets.json"], Directory.GetFiles(Path.GetDirectoryName(file)!).Select(Path.GetFileName));
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_key_already_in_the_file_is_used_and_not_replaced()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "secrets.json");
        try
        {
            var (first, _) = SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System);

            var (second, created) = SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System);

            Assert.False(created);
            Assert.Equal(first, second);
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void An_unreadable_user_secrets_file_is_reported_and_left_alone()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "secrets.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, "{ not json");

            var error = Assert.Throws<InvalidOperationException>(() => SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System));

            Assert.StartsWith($"The user-secrets file {file} could not be read", error.Message, StringComparison.Ordinal);
            Assert.Equal("{ not json", File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_user_secrets_file_with_comments_and_trailing_commas_is_accepted()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "secrets.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, """
                {
                  // my own connection string
                  "ConnectionStrings:Vitals": "Data Source=mine.db",
                }
                """);

            var (settings, created) = SecretKeySetup.EnsureDevelopmentKey(file, TimeProvider.System);

            Assert.True(created);
            var stored = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            Assert.Equal("Data Source=mine.db", stored["ConnectionStrings:Vitals"]!.GetValue<string>());
            Assert.Equal(settings[SecretKeyRing.ActiveKeyIdKey], stored[SecretKeyRing.ActiveKeyIdKey]!.GetValue<string>());
            Assert.Equal(["secrets.json"], Directory.GetFiles(folder).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_file_system_problem_creating_the_development_key_is_logged_naming_the_file_and_stops_startup()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        try
        {
            Directory.CreateDirectory(folder);
            var notAFolder = Path.Combine(folder, "blocker");
            File.WriteAllText(notAFolder, "a file where a folder should be");
            var file = Path.Combine(notAFolder, "secrets.json");
            var logs = new LogCollector();

            Assert.ThrowsAny<IOException>(() => SecretKeySetup.Resolve(DevelopmentApp(), logs.CreateLogger("test"), file));

            var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
            Assert.Contains(file, critical.Message, StringComparison.Ordinal);
            Assert.Contains("cannot start", critical.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_user_secrets_folder_that_cannot_be_written_is_logged_naming_the_file_and_stops_startup()
    {
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            return;
        }

        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var file = Path.Combine(folder, "secrets.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            var logs = new LogCollector();

            Assert.Throws<UnauthorizedAccessException>(() => SecretKeySetup.Resolve(DevelopmentApp(), logs.CreateLogger("test"), file));

            var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
            Assert.Contains(file, critical.Message, StringComparison.Ordinal);
            Assert.Contains("cannot start", critical.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A Development host with no secret key settings, never started.</summary>
    private static WebApplication DevelopmentApp()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Services.AddSingleton(TimeProvider.System);
        return builder.Build();
    }

    [Theory]
    [InlineData(1, 1, "1 stored secret value was encrypted with a key that is not configured (a). It cannot be revealed until that key is configured again under Secrets:Keys.")]
    [InlineData(3, 1, "3 stored secret values were encrypted with a key that is not configured (a). They cannot be revealed until that key is configured again under Secrets:Keys.")]
    [InlineData(2, 2, "2 stored secret values were encrypted with keys that are not configured (a, b). They cannot be revealed until those keys are configured again under Secrets:Keys.")]
    public void The_unreadable_values_warning_reads_correctly_in_singular_and_plural(int values, int keys, string expected)
    {
        var counts = keys == 1
            ? new Dictionary<string, int> { ["a"] = values }
            : new Dictionary<string, int> { ["a"] = 1, ["b"] = values - 1 };

        Assert.Equal(expected, SecretKeySetup.UnreadableValuesWarning(counts));
    }

    [Fact]
    public void During_the_test_run_the_user_secrets_file_is_under_the_temp_folder_not_the_developers_store()
    {
        Assert.Equal("1", Environment.GetEnvironmentVariable("VITALS_TEST_RUN"));
        Assert.StartsWith(Path.GetTempPath(), SecretKeySetup.UserSecretsFile(), StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_without_a_user_secrets_file_is_refused_during_the_test_run()
    {
        var logs = new LogCollector();

        var error = Assert.Throws<InvalidOperationException>(() => SecretKeySetup.Resolve(DevelopmentApp(), logs.CreateLogger("test")));

        Assert.Equal("Tests must pass an explicit user-secrets file.", error.Message);
    }

    [Fact]
    public void The_api_keeps_its_development_key_in_its_own_user_secrets()
    {
        var file = SecretKeySetup.UserSecretsFile();

        Assert.Equal("secrets.json", Path.GetFileName(file));
        Assert.Equal("d2930d78-3c30-4f3e-8d5e-ff201e34f9f6", Path.GetFileName(Path.GetDirectoryName(file)));
    }

    [Fact]
    public async Task Values_whose_key_is_no_longer_configured_are_reported_at_startup()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.db");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={path};Pooling=False");
        try
        {
            await using (var before = factory.With(database))
            {
                await StoreAValueAsync(before);
            }

            var logs = new LogCollector();
            await using var after = factory.With(database, ("Secrets:ActiveKeyId", "next"), ("Secrets:Keys:next", SecretKeyRing.NewKey()), ($"Secrets:Keys:{VitalsApiFactory.SecretKeyId}", ""))
                .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
            _ = after.Services;

            var warning = Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("stored secret value", StringComparison.Ordinal));
            Assert.Equal(StartupWork.LoggerName, warning.Category);
            Assert.Equal(
                "1 stored secret value was encrypted with a key that is not configured (test). It cannot be revealed until that key is configured again under Secrets:Keys.",
                warning.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task StoreAValueAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        using var scope = host.Services.CreateScope();
        var valueId = Guid.CreateVersion7();
        var created = await scope.ServiceProvider.GetRequiredService<RecordService>().CreateSystemAsync(new RecordInput
        {
            Name = "Harbor HR",
            TypeCode = "Vended",
            ClassCode = "A",
            TemplateId = templates.System,
            Document = new()
            {
                Values = JsonNode.Parse($$$"""{"apiKey":{"id":"{{{valueId}}}","name":"Northwind API key"}}""")!.AsObject(),
                ExtraFields = [new FieldDefinition { Key = "apiKey", Section = "vendor", Label = "API key", Type = "secret" }],
            },
        });
        Assert.True(created.IsOk);
        Assert.True((await scope.ServiceProvider.GetRequiredService<SecretValueService>().SetAsync(created.Value.Id, "apiKey", valueId, "nw-live-0042")).IsOk);
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Vitals.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
