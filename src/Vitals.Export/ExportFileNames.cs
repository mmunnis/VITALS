using System.Globalization;
using System.Text;

namespace Vitals.Export;

/// <summary>
/// The name an export is downloaded under (sub-project 3 spec 5): the record's name with only letters and digits kept
/// (accents dropped, anything else a hyphen), then the export's date and the extension, as in
/// <c>Harbor-HR-2026-10-06.html</c>. The name is at most 80 characters before the date; a name with nothing left is
/// "export".
/// </summary>
public static class ExportFileNames
{
    public const int MaxStemLength = 80;

    public static string For(string recordName, DateOnly day, string extension) =>
        $"{Stem(recordName)}-{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.{extension}";

    public static string Stem(string? name)
    {
        var builder = new StringBuilder();
        foreach (var c in (name ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var stem = builder.ToString().Trim('-');
        if (stem.Length > MaxStemLength)
        {
            stem = stem[..MaxStemLength].TrimEnd('-');
        }

        return stem.Length == 0 ? "export" : stem;
    }
}
