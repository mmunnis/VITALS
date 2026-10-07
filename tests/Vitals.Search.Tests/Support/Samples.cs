namespace Vitals.Search.Tests.Support;

/// <summary>The small real files under Samples/, one of each type the extractors read (copied beside the tests).</summary>
internal static class Samples
{
    public static byte[] Read(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", name));
}
