using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class StartupLoggingTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private WebApplicationFactory<Program> Hosted(string environment, LogCollector logs, params (string Key, string? Value)[] settings) => factory
        .With(settings)
        .WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
        });

    [Fact]
    public void A_database_that_cannot_be_migrated_is_logged_as_critical_before_startup_fails()
    {
        var logs = new LogCollector();
        var file = Path.Combine(Path.GetTempPath(), $"vitals-corrupt-{Guid.NewGuid():N}.db");
        File.WriteAllText(file, new string('x', 500));
        try
        {
            var broken = Hosted("Testing", logs, ("ConnectionStrings:Vitals", $"Data Source={file}"));

            Assert.ThrowsAny<Exception>(() => broken.CreateClient());

            var entry = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical);
            Assert.Equal(StartupWork.LoggerName, entry.Category);
            Assert.Contains("migrat", entry.Message, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(entry.Exception);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }

    [Fact]
    public void Outside_development_a_server_without_https_logs_a_warning()
    {
        var logs = new LogCollector();

        _ = Hosted("Production", logs, ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString())).Services;

        var warning = Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Category == StartupWork.LoggerName && e.Message.Contains("HTTPS", StringComparison.Ordinal));
        Assert.Contains("sign-in", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Outside_development_keys_kept_unencrypted_log_a_warning_and_a_certificate_setting_none()
    {
        var plain = new LogCollector();
        var encrypted = new LogCollector();
        var pfx = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}.pfx");
        using (var rsa = System.Security.Cryptography.RSA.Create(2048))
        {
            var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=VITALS test", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            File.WriteAllBytes(pfx, certificate.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx, "pfx-Pass-1"));
        }

        try
        {
            _ = Hosted("Production", plain, ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString())).Services;
            _ = Hosted("Production", encrypted, ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString()), ("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "pfx-Pass-1")).Services;
        }
        finally
        {
            File.Delete(pfx);
        }

        var warning = Assert.Single(plain.Entries, e => e.Level == LogLevel.Warning && e.Category == StartupWork.LoggerName && e.Message.Contains("unencrypted", StringComparison.Ordinal));
        Assert.Contains("DataProtection:CertificateThumbprint", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(encrypted.Entries, e => e.Message.Contains("unencrypted", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("https://localhost:7180", "KestrelServer", true)]
    [InlineData("http://localhost:5180;HTTPS://example.test", "KestrelServer", true)]
    [InlineData("http://localhost:5180", "KestrelServer", false)]
    [InlineData("", "KestrelServer", false)]
    [InlineData("http://localhost:5180", "IISHttpServer", true)]
    public void Https_is_either_an_https_address_or_iis_in_process(string addresses, string server, bool expected)
    {
        var list = addresses.Split(';', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(expected, StartupWork.HasHttps(list, server));
    }

    [Fact]
    public void Development_does_not_warn_about_https()
    {
        var logs = new LogCollector();

        _ = Hosted("Development", logs, ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString())).Services;

        Assert.DoesNotContain(logs.Entries, e => e.Category == StartupWork.LoggerName && e.Level >= LogLevel.Warning);
    }
}
