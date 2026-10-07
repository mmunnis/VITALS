using System.Runtime.CompilerServices;

namespace Vitals.Export.Tests.Support;

/// <summary>
/// Golden files (sub-project 3 spec 6): an export of the sample data compared with the file kept in
/// <c>tests/Vitals.Export.Tests/Golden/</c>. When a change to an export is meant, regenerate them and review the diff:
/// <c>VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden</c>.
/// </summary>
internal static class Golden
{
    public const string UpdateVariable = "VITALS_UPDATE_GOLDEN";

    public static void Matches(string fileName, string actual)
    {
        var path = Path.Combine(Path.GetDirectoryName(Here())!, "..", "Golden", fileName);
        var text = actual.ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllText(path, text);
            return;
        }

        Assert.True(File.Exists(path), $"{fileName} is missing. Run the golden tests with {UpdateVariable}=1 to write it, then review it.");
        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        if (expected != text)
        {
            var at = Enumerable.Range(0, Math.Min(expected.Length, text.Length)).FirstOrDefault(i => expected[i] != text[i], Math.Min(expected.Length, text.Length));
            var line = expected[..Math.Min(at, expected.Length)].Count(c => c == '\n') + 1;
            Assert.Fail($"{fileName} differs from the export at line {line}:\n  golden: {Excerpt(expected, at)}\n  export: {Excerpt(text, at)}\nIf the change is meant, run the golden tests with {UpdateVariable}=1 and review the diff.");
        }
    }

    /// <summary>This file's path in the source tree, so the golden files are found and written there.</summary>
    private static string Here([CallerFilePath] string path = "") => path;

    private static string Excerpt(string text, int at) => text.Substring(Math.Max(0, at - 40), Math.Min(120, text.Length - Math.Max(0, at - 40))).ReplaceLineEndings("⏎");
}
