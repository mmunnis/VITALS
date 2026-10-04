using System.Globalization;
using System.Text.RegularExpressions;

namespace Vitals.Core.Fields;

/// <summary>Field, section and column keys appear in URLs and error paths, so they are deliberately plain.</summary>
public static partial class KeyRules
{
    public const int MaxLength = 64;

    private const int MaxSuffixLength = 55;

    public const string InvalidMessage = "Use 1–64 letters and digits, starting with a lower-case letter.";

    [GeneratedRegex(@"^[a-z][A-Za-z0-9]{0,63}\z")]
    private static partial Regex KeyPattern();

    public static bool IsValid(string? key) => key is not null && KeyPattern().IsMatch(key);

    /// <summary>Returns baseKey + suffix (then suffix2, suffix3…), trimming baseKey so the result fits.</summary>
    public static string MakeUnique(string baseKey, string suffix, IReadOnlySet<string> taken)
    {
        if (!IsValid(baseKey))
        {
            throw new ArgumentException("The base key is not a valid key.", nameof(baseKey));
        }

        if (string.IsNullOrEmpty(suffix) || suffix.Length > MaxSuffixLength || !suffix.All(char.IsAsciiLetterOrDigit))
        {
            throw new ArgumentException($"The suffix must be 1–{MaxSuffixLength} ASCII letters or digits.", nameof(suffix));
        }

        for (var n = 1; ; n++)
        {
            var tail = n == 1 ? suffix : suffix + n.ToString(CultureInfo.InvariantCulture);
            var stem = baseKey.Length + tail.Length > MaxLength ? baseKey[..(MaxLength - tail.Length)] : baseKey;
            var candidate = stem + tail;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
