using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration.UserSecrets;
using Vitals.Data.Secrets;

namespace Vitals.Api.Hosting;

/// <summary>
/// The secret key at startup (spec 3 and 4.7), before migrations:
/// <list type="bullet">
/// <item>Development with no secret key settings at all: a new key is written to this project's user-secrets and used
/// at once, and the log says so (never the key itself).</item>
/// <item>Everywhere else, including Testing: the keys must be configured. A missing or malformed key stops startup
/// with a message that names the setting to fix.</item>
/// </list>
/// After migrations, stored values whose key is not configured are reported as a warning: they cannot be revealed
/// until their key is configured again.
/// </summary>
public static class SecretKeySetup
{
    /// <summary>Set while tests run (by the test projects): <see cref="Resolve"/> then refuses to use the developer's user-secrets file.</summary>
    public const string TestRunVariable = "VITALS_TEST_RUN";

    public const string TestRunMessage = "Tests must pass an explicit user-secrets file.";

    /// <summary>The id of a new development key: dev-yyyyMMdd.</summary>
    public static string DevelopmentKeyId(TimeProvider clock) => $"dev-{clock.GetUtcNow():yyyyMMdd}";

    /// <summary>True only in Development, and only when no secret key setting is present.</summary>
    public static bool ShouldCreateDevelopmentKey(IHostEnvironment environment, IConfiguration configuration) =>
        environment.IsDevelopment() && !SecretKeyRing.IsConfigured(configuration);

    /// <summary>
    /// Creates the development key when <see cref="ShouldCreateDevelopmentKey"/> says so, then reads and checks the keys.
    /// A problem is logged as Critical and stops startup. <paramref name="userSecretsFile"/> is for tests; the app uses
    /// <see cref="UserSecretsFile"/>.
    /// </summary>
    public static SecretKeyRing Resolve(WebApplication app, ILogger logger, string? userSecretsFile = null)
    {
        var file = userSecretsFile;
        try
        {
            if (ShouldCreateDevelopmentKey(app.Environment, app.Configuration))
            {
                if (file is null && Environment.GetEnvironmentVariable(TestRunVariable) is { Length: > 0 })
                {
                    // A test run must never create a key in (or read) the developer's own user-secrets store.
                    throw new InvalidOperationException(TestRunMessage);
                }

                file ??= UserSecretsFile();
                var (settings, created) = EnsureDevelopmentKey(file, app.Services.GetRequiredService<TimeProvider>());
                ((IConfigurationBuilder)app.Configuration).AddInMemoryCollection(settings);
                logger.LogInformation(
                    created
                        ? "Created the development secret key '{KeyId}' in user-secrets ({File}). Secret values stored in this development database can only be read with it."
                        : "Using the development secret key '{KeyId}' that another VITALS process created in user-secrets ({File}).",
                    settings[SecretKeyRing.ActiveKeyIdKey],
                    file);
            }

            return app.Services.GetRequiredService<SecretKeyRing>();
        }
        catch (InvalidOperationException ex)
        {
            logger.LogCritical(ex, "The secret key is not configured correctly, so VITALS cannot start. {Problem}", ex.Message);
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogCritical(
                ex,
                "The development secret key could not be created in the user-secrets file {File}, so VITALS cannot start. {Problem} Fix the file's access, or configure Secrets:ActiveKeyId and Secrets:Keys instead.",
                file,
                ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Makes sure the user-secrets file at <paramref name="file"/> holds a development key, and returns the key settings
    /// it holds. A new key, made the active one, is written only when the file has none; a second VITALS process starting
    /// at the same moment waits for the first and takes its key. The file keeps whatever else it holds and is replaced in
    /// one step. On Linux and macOS it is readable by its owner only from the moment it exists, and the file's own folder, when
    /// this creates it, is the owner's only (0700). Missing parent folders above it get the default mode.
    /// </summary>
    public static (Dictionary<string, string?> Settings, bool Created) EnsureDevelopmentKey(string file, TimeProvider clock)
    {
        var folder = Path.GetDirectoryName(file)!;
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        using var gate = Lock(file + ".lock");
        var secrets = Read(file);
        if (Configured(secrets) is { } existing)
        {
            return (existing, false);
        }

        var keyId = DevelopmentKeyId(clock);
        var settings = new Dictionary<string, string?>
        {
            [SecretKeyRing.ActiveKeyIdKey] = keyId,
            [$"{SecretKeyRing.KeysSection}:{keyId}"] = SecretKeyRing.NewKey(),
        };
        foreach (var (key, value) in settings)
        {
            secrets[key] = value;
        }

        var written = Path.Combine(folder, $"secrets.{Guid.NewGuid():N}.tmp");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        try
        {
            using (var stream = new FileStream(written, options))
            {
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(secrets, new JsonSerializerOptions { WriteIndented = true }));
                stream.Flush(flushToDisk: true);
            }

            File.Move(written, file, overwrite: true);
        }
        finally
        {
            File.Delete(written);
        }

        return (settings, true);
    }

    /// <summary>This project's user-secrets file (from its UserSecretsId), where <c>dotnet user-secrets</c> keeps its settings.</summary>
    public static string UserSecretsFile()
    {
        var id = typeof(SecretKeySetup).Assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId
            ?? throw new InvalidOperationException("Vitals.Api has no UserSecretsId, so no development secret key can be created. Configure Secrets:ActiveKeyId and Secrets:Keys instead.");
        return PathHelper.GetSecretsPathFromSecretsId(id);
    }

    private static JsonObject Read(string file)
    {
        try
        {
            return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject ?? throw new JsonException("Not a JSON object.") : [];
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"The user-secrets file {file} could not be read, so no development secret key was created. Fix or delete it.", ex);
        }
    }

    /// <summary>The active key id and its key, when the file already holds both (flat keys, as <c>dotnet user-secrets</c> writes them).</summary>
    private static Dictionary<string, string?>? Configured(JsonObject secrets)
    {
        var keyId = secrets[SecretKeyRing.ActiveKeyIdKey]?.GetValue<string>();
        var keyName = $"{SecretKeyRing.KeysSection}:{keyId}";
        return string.IsNullOrWhiteSpace(keyId) || string.IsNullOrWhiteSpace(secrets[keyName]?.GetValue<string>())
            ? null
            : new Dictionary<string, string?> { [SecretKeyRing.ActiveKeyIdKey] = keyId, [keyName] = secrets[keyName]!.GetValue<string>() };
    }

    /// <summary>An exclusive lock on <paramref name="path"/>, waiting up to 10 seconds for another process to let go.</summary>
    private static FileStream Lock(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (IOException) when (attempt < 100)
            {
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>The warning for stored values whose keys are not configured: <paramref name="counts"/> is how many values each key id has.</summary>
    public static string UnreadableValuesWarning(IReadOnlyDictionary<string, int> counts)
    {
        var values = counts.Values.Sum();
        var oneValue = values == 1;
        var oneKey = counts.Count == 1;
        return $"{values} stored secret {(oneValue ? "value was" : "values were")} encrypted with {(oneKey ? "a key that is" : "keys that are")} not configured "
            + $"({string.Join(", ", counts.Keys.Order(StringComparer.Ordinal))}). "
            + $"{(oneValue ? "It cannot" : "They cannot")} be revealed until {(oneKey ? "that key is" : "those keys are")} configured again under {SecretKeyRing.KeysSection}.";
    }

    /// <summary>Warns about stored values that were encrypted with a key that is no longer configured.</summary>
    public static async Task WarnAboutUnreadableValuesAsync(IServiceProvider services, ILogger logger)
    {
        var unreadable = await services.GetRequiredService<SecretValueService>().UnreadableKeysAsync();
        if (unreadable.Count > 0)
        {
            logger.LogWarning("{Problem}", UnreadableValuesWarning(unreadable));
        }
    }
}
