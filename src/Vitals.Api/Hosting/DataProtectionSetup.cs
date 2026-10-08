using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Vitals.Data;

namespace Vitals.Api.Hosting;

/// <summary>
/// DataProtection: the settings for the keys that protect sign-in cookies and antiforgery tokens (the multi-server
/// spec, 3.1). Either a certificate in the server's store (<see cref="CertificateThumbprint"/>) or a PFX file
/// (<see cref="CertificatePath"/> and <see cref="CertificatePassword"/>) encrypts the keys at rest; without one they are
/// kept as plain XML in the database.
/// </summary>
public sealed class DataProtectionSettings
{
    public const string Section = "DataProtection";

    public string? CertificateThumbprint { get; set; }

    public string? CertificatePath { get; set; }

    public string? CertificatePassword { get; set; }
}

/// <summary>
/// The data-protection keys every server shares (the multi-server spec, 3.1): kept in the database
/// (<c>DataProtectionKeys</c>, through ASP.NET Core's EF Core key store) under one application name, VITALS, so a
/// cookie or antiforgery token one server made is read by every other; encrypted at rest with a certificate when one is
/// configured. The API's tests keep in-memory keys, unless a test sets <see cref="DatabaseKeysInTestsKey"/>. Keys kept
/// in files before aren't imported: the application name was each server's install folder, so nothing they protected
/// (sign-in cookies, antiforgery tokens) could be read under the shared name anyway; people sign in again once.
/// </summary>
public static class DataProtectionSetup
{
    public const string ApplicationName = "VITALS";

    /// <summary>The Testing environment keeps in-memory keys unless this is true (tests of several servers sharing keys).</summary>
    public const string DatabaseKeysInTestsKey = "Testing:DatabaseKeys";

    /// <summary>Whether this host keeps its keys in the database (always, but for tests that don't ask for it).</summary>
    public static bool UsesDatabase(IHostEnvironment environment, IConfiguration configuration) =>
        !environment.IsEnvironment(DatabaseSetup.TestingEnvironment) || configuration.GetValue<bool>(DatabaseKeysInTestsKey);

    /// <summary>
    /// Registers the key store. A certificate setting that names no usable certificate stops startup here, with the
    /// reason, rather than at the first sign-in.
    /// </summary>
    public static WebApplicationBuilder AddVitalsDataProtection(this WebApplicationBuilder builder)
    {
        if (BuildTimeDocument.IsGenerating || !UsesDatabase(builder.Environment, builder.Configuration))
        {
            // Tests never write keys anywhere, and the build's run that writes the OpenAPI document has no database.
            builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            return builder;
        }

        var settings = builder.Configuration.GetSection(DataProtectionSettings.Section).Get<DataProtectionSettings>() ?? new DataProtectionSettings();
        var protection = builder.Services.AddDataProtection().SetApplicationName(ApplicationName).PersistKeysToDbContext<VitalsDbContext>();
        if (Certificate(settings) is { } certificate)
        {
            protection.ProtectKeysWithCertificate(certificate);
        }

        return builder;
    }

    /// <summary>
    /// Outside Development (and the tests), warns at every start when the keys are kept unencrypted: anyone who can read
    /// the database or a backup of it could then make a sign-in cookie.
    /// </summary>
    public static void WarnWhenKeysAreUnencrypted(IHostEnvironment environment, IConfiguration configuration, ILogger logger)
    {
        var settings = configuration.GetSection(DataProtectionSettings.Section).Get<DataProtectionSettings>();
        if (!environment.IsDevelopment() && !environment.IsEnvironment(DatabaseSetup.TestingEnvironment)
            && string.IsNullOrWhiteSpace(settings?.CertificateThumbprint) && string.IsNullOrWhiteSpace(settings?.CertificatePath))
        {
            logger.LogWarning(
                "The keys that protect sign-in cookies are kept unencrypted in the database: anyone who can read the database or a backup of it could sign in as anyone. Set {Thumbprint} (or {Path} and {Password}) to encrypt them with a certificate.",
                $"{DataProtectionSettings.Section}:CertificateThumbprint",
                $"{DataProtectionSettings.Section}:CertificatePath",
                $"{DataProtectionSettings.Section}:CertificatePassword");
        }
    }

    /// <summary>The certificate that encrypts the keys, or null when none is configured.</summary>
    internal static X509Certificate2? Certificate(DataProtectionSettings settings)
    {
        var thumbprint = settings.CertificateThumbprint?.Replace(" ", string.Empty, StringComparison.Ordinal).Trim().ToUpperInvariant();
        var path = settings.CertificatePath?.Trim();
        if (!string.IsNullOrEmpty(thumbprint) && !string.IsNullOrEmpty(path))
        {
            throw new InvalidOperationException($"Set {DataProtectionSettings.Section}:CertificateThumbprint or {DataProtectionSettings.Section}:CertificatePath, not both.");
        }

        if (!string.IsNullOrEmpty(thumbprint))
        {
            foreach (var location in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                using var store = new X509Store(StoreName.My, location);
                try
                {
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                }
                catch (CryptographicException)
                {
                    continue;
                }

                if (store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false).FirstOrDefault(c => c.HasPrivateKey) is { } found)
                {
                    return found;
                }
            }

            throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificateThumbprint is {thumbprint}, but no certificate with that thumbprint and its private key is in the CurrentUser or LocalMachine personal (My) store that VITALS' account can read.");
        }

        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificatePath is {path}, but there is no such file.");
        }

        X509Certificate2 certificate;
        try
        {
            // Never written to the account's key store where the platform allows (macOS doesn't).
            certificate = X509CertificateLoader.LoadPkcs12FromFile(path, settings.CertificatePassword, OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificatePath is {path}, but it can't be read as a PFX (PKCS #12) file with {DataProtectionSettings.Section}:CertificatePassword.", ex);
        }

        return certificate.HasPrivateKey
            ? certificate
            : throw new InvalidOperationException($"{DataProtectionSettings.Section}:CertificatePath is {path}, but the certificate in it has no private key.");
    }
}
