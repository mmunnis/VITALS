using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

/// <summary>
/// The data-protection keys every server shares, in the database (the multi-server spec, 3.1): one server reads what
/// another protected, and a certificate encrypts them at rest.
/// </summary>
public sealed class DataProtectionTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private const string Purpose = "Vitals.Api.Tests.DataProtection";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private (string, string?) Database => ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False");

    private WebApplicationFactory<Program> Server(params (string Key, string? Value)[] settings) =>
        factory.With([Database, (DataProtectionSetup.DatabaseKeysInTestsKey, "true"), .. settings]);

    private static IDataProtector Protector(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    private static async Task<List<string>> KeysAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().DataProtectionKeys.Select(k => k.Xml!).ToListAsync();
    }

    /// <summary>A self-signed certificate with its private key, in a PFX file with a password.</summary>
    private string CertificateFile(string password)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=VITALS data protection test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "keys.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, password));
        return path;
    }

    [Fact]
    public async Task What_one_server_protects_another_reads_and_the_keys_are_in_the_database()
    {
        await using var first = Server();
        await using var second = Server();

        var protectedOnFirst = Protector(first).Protect("signed in on the first server");

        Assert.Equal("signed in on the first server", Protector(second).Unprotect(protectedOnFirst));
        Assert.NotEmpty(await KeysAsync(first));
        Assert.All(await KeysAsync(first), xml => Assert.Contains("<value>", xml, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_certificate_encrypts_the_keys_at_rest_and_every_server_with_it_reads_them()
    {
        var pfx = CertificateFile("pfx-Pass-1");
        await using var first = Server(("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "pfx-Pass-1"));
        await using var second = Server(("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "pfx-Pass-1"));

        var protectedOnFirst = Protector(first).Protect("signed in on the first server");

        Assert.Equal("signed in on the first server", Protector(second).Unprotect(protectedOnFirst));
        Assert.All(await KeysAsync(first), xml =>
        {
            Assert.Contains("EncryptedXmlDecryptor", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("<value>", xml, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("missing", "DataProtection:CertificatePath is {missing}, but there is no such file.")]
    [InlineData("both", "Set DataProtection:CertificateThumbprint or DataProtection:CertificatePath, not both.")]
    [InlineData("thumbprint", "DataProtection:CertificateThumbprint is 00112233445566778899AABBCCDDEEFF00112233, but no certificate with that thumbprint and its private key is in the CurrentUser or LocalMachine personal (My) store that VITALS' account can read.")]
    [InlineData("password", "DataProtection:CertificatePath is {pfx}, but it can't be read as a PFX (PKCS #12) file with DataProtection:CertificatePassword.")]
    public void A_certificate_setting_that_names_no_usable_certificate_stops_startup_saying_why(string problem, string message)
    {
        var pfx = CertificateFile("pfx-Pass-1");
        var missing = Path.Combine(_folder, "nothing.pfx");
        (string, string?)[] settings = problem switch
        {
            "missing" => [("DataProtection:CertificatePath", missing)],
            "both" => [("DataProtection:CertificatePath", pfx), ("DataProtection:CertificateThumbprint", "00112233445566778899AABBCCDDEEFF00112233")],
            "thumbprint" => [("DataProtection:CertificateThumbprint", "00 11 22 33 44 55 66 77 88 99 aa bb cc dd ee ff 00 11 22 33")],
            _ => [("DataProtection:CertificatePath", pfx), ("DataProtection:CertificatePassword", "wrong")],
        };

        var error = Assert.Throws<InvalidOperationException>(() => Server(settings).CreateClient());

        Assert.Equal(message.Replace("{missing}", missing, StringComparison.Ordinal).Replace("{pfx}", pfx, StringComparison.Ordinal), error.Message);
    }
}
