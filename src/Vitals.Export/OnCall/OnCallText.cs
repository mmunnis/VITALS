using System.Globalization;
using Vitals.Core.Export;

namespace Vitals.Export.OnCall;

/// <summary>What every format of the on-call summary says the same way (the approved sample's words).</summary>
internal static class OnCallText
{
    public const string WatchTitle = "Expired or expiring within 30 days";

    public const string ProblemsNote = "the three newest knowledge entries";

    public const string FooterRight = "Check VITALS for anything newer";

    /// <summary>"On-call summary · Oct 3, 2026 at 14:32 UTC": the header's strip.</summary>
    public static string Strip(OnCallSummary summary) => $"On-call summary · {ExportText.Moment(summary.Facts.ExportedAt)}";

    /// <summary>
    /// The line under the name, as runs that are emphasised or not: "Part of Harbor HR. Cloud HR and payroll … · Vended ·
    /// owner Dana Whitfield (from Harbor HR) · Archived".
    /// </summary>
    public static IReadOnlyList<(string Text, bool Strong)> About(OnCallSummary summary)
    {
        var parts = new List<(string, bool)>();
        if (!summary.IsSystem && summary.SystemName is { } system)
        {
            parts.Add(("Part of ", false));
            parts.Add((system, true));
            parts.Add((". ", false));
        }

        var first = true;
        void Separate()
        {
            if (!first)
            {
                parts.Add((" · ", false));
            }

            first = false;
        }

        if (!string.IsNullOrWhiteSpace(summary.ShortDescription))
        {
            Separate();
            parts.Add((summary.ShortDescription.Trim(), false));
        }

        if (summary.TypeLabel is { } type)
        {
            Separate();
            parts.Add((type, true));
        }

        if (summary.OwnerName is { } owner)
        {
            Separate();
            parts.Add(("owner ", false));
            parts.Add((owner, true));
            if (summary.OwnerFrom is { } from)
            {
                parts.Add(($" (from {from})", false));
            }
        }

        if (summary.IsArchived)
        {
            Separate();
            parts.Add(("Archived", true));
        }

        return parts;
    }

    /// <summary>"Oct 15 · Payroll export feed": when a watched date falls, and the component it is on.</summary>
    public static string When(OnCallWatch item) =>
        item.ExpiresOn.ToString("MMM d", CultureInfo.InvariantCulture) + (item.RecordName is { } on ? $" · {on}" : string.Empty);

    /// <summary>What the watch box says when nothing is due: "Nothing.", and the next date; or why an archived record has none.</summary>
    public static IReadOnlyList<string> Quiet(OnCallSummary summary) =>
        summary.IsArchived
            ? ["Archived records are left out of expiry reminders."]
            : summary.Next is { } next
                ? ["Nothing.", $"Next: the {next.Name} {(next.Kind == CardKind.Certificate ? "certificate" : "secret")}, {ExportText.Day(next.ExpiresOn)}."]
                : ["Nothing."];

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee  ·  Riverton County IT · Internal use": the printed page's foot.</summary>
    public static string FooterLeft(OnCallSummary summary, ExportTheme theme) =>
        $"Exported {ExportText.Day(summary.Facts.ExportedAt)} by {summary.Facts.ExportedBy}" + (string.IsNullOrWhiteSpace(theme.FooterLine) ? string.Empty : $"  ·  {theme.FooterLine.Trim()}");

    /// <summary>The file's name: "Harbor-HR-on-call-2026-10-03.pdf" (the record's name as an export's, then "on-call").</summary>
    public static string FileName(OnCallSummary summary, string extension) =>
        $"{ExportFileNames.Stem(summary.Name)}-on-call-{summary.Facts.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.{extension}";
}
