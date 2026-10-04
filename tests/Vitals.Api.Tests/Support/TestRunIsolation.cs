using System.Runtime.CompilerServices;

namespace Vitals.Api.Tests.Support;

/// <summary>
/// Keeps the test run away from the developer's own user-secrets store. The Development host reads the Vitals.Api
/// user-secrets file, and <c>PathHelper</c> looks for it under <c>APPDATA</c> before <c>HOME</c> on every OS, so a
/// per-run temp folder in <c>APPDATA</c> makes every read (and any write) land there. On Linux and macOS <c>HOME</c>
/// points there too, which keeps the data-protection keys that started hosts write out of the developer's profile. <c>VITALS_TEST_RUN</c> also turns
/// on the guard in <see cref="Vitals.Api.Hosting.SecretKeySetup"/>, which refuses to fall back to the real file.
/// </summary>
internal static class TestRunIsolation
{
    public static string AppData { get; private set; } = string.Empty;

#pragma warning disable CA2255 // A test assembly has to set this up before any host is built.
    [ModuleInitializer]
    internal static void Isolate()
    {
        AppData = Path.Combine(Path.GetTempPath(), $"vitals-api-tests-{Guid.CreateVersion7():N}");
        Environment.SetEnvironmentVariable("APPDATA", AppData);
        if (!OperatingSystem.IsWindows())
        {
            // Hosts that start also write their data-protection keys to the profile (~/.aspnet); keep those here too.
            Environment.SetEnvironmentVariable("HOME", AppData);
        }

        Environment.SetEnvironmentVariable("VITALS_TEST_RUN", "1");
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                Directory.Delete(AppData, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Best effort: a temp folder left behind is harmless.
            }
        };
    }
#pragma warning restore CA2255
}
