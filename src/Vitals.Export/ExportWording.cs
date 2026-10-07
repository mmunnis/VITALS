using Vitals.Core.Export;

namespace Vitals.Export;

/// <summary>The sentences every format says the same way: the notices, the title block's small print and the export record.</summary>
internal static class ExportWording
{
    public const string SensitiveTitle = "Contains sensitive fields: secrets and certificates (metadata only)";

    public const string LeftOutTitle = "Certificates and secrets were left out of this export.";

    public static string SensitiveText(ExportTheme? theme) =>
        "Their names, where they’re used, vault locations, owners and expiry dates are included. Secret values never leave VITALS: "
        + "each secret says “Value stored in VITALS” or “No value stored”. "
        + (string.IsNullOrWhiteSpace(theme?.OrganizationName) ? "Keep this file where only the people who need it can read it." : $"Keep this file inside {theme.OrganizationName.Trim()}.");

    public static string LeftOutText(ExportDocument document) => $"Their details are in VITALS, on {document.Title.Name}’s page.";

    /// <summary>"A copy of Harbor HR as it was when it was exported…"</summary>
    public static string CopyNote(ExportDocument document) =>
        $"A copy of {document.Title.Name} as it was when it was exported. The record in VITALS is the one to trust; it may have changed since.";

    /// <summary>What the person chose to include, each with whether it is in: the plate's lamps and the export record.</summary>
    public static IReadOnlyList<(string Text, bool On)> InThisFile(ExportDocument document)
    {
        var options = document.Facts.Options;
        var parts = new List<(string, bool)>();
        if (document.Title.IsSystem)
        {
            parts.Add(("Components", options.IncludeComponents));
        }

        parts.Add(("Knowledge entries", options.IncludeKnowledge));
        parts.Add(("Attachments", options.IncludeAttachments));
        parts.Add((options.IncludeSensitive ? "Sensitive fields (metadata only)" : "Sensitive fields left out", options.IncludeSensitive));
        return parts;
    }

    /// <summary>"Components, knowledge entries, attachments. Sensitive fields left out."</summary>
    public static string Included(ExportDocument document)
    {
        var parts = InThisFile(document);
        var included = parts.Where(p => p.On).Select(p => p.Text).ToList();
        var text = included.Count == 0 ? "The record only" : string.Join(", ", included.Select((p, i) => i == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
        return document.Facts.Options.IncludeSensitive ? text : $"{text}. Sensitive fields left out.";
    }

    /// <summary>"90-day review" under the class letter.</summary>
    public static string ReviewCycle(ExportTitle title) => title.ReviewCycleDays is { } days ? $"{days}-day review" : "Review cycle";

    /// <summary>"by Dana Whitfield, 41 days before this export", or that it hasn't been reviewed.</summary>
    public static string LastReviewed(ExportTitle title, DateOnly day) =>
        title.LastReviewedAt is { } at
            ? $"by {title.LastReviewedBy ?? "someone"}, {ExportText.Days(Math.Max(0, day.DayNumber - DateOnly.FromDateTime(at).DayNumber))} before this export"
            : "Not reviewed yet";

    /// <summary>"Class A: every 90 days".</summary>
    public static string NextReviewNote(ExportTitle title) =>
        title.ClassCode is { } code && title.ReviewCycleDays is { } days ? $"Class {code}: every {ExportText.Days(days)}" : string.Empty;

    /// <summary>"System record · Exported Oct 3, 2026".</summary>
    public static string RunningHead(ExportDocument document) => $"{document.Title.KindText} · Exported {ExportText.Day(document.Facts.ExportedAt)}";

    /// <summary>The printed header's notice when sensitive fields are included (every page of a PDF).</summary>
    public const string SensitiveHeader = "Contains sensitive fields (metadata only)";

    /// <summary>"Harbor HR · System record": the printed header from page 2.</summary>
    public static string PageHeader(ExportDocument document) => $"{document.Title.Name} · {document.Title.KindText}";

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee  ·  Riverton County IT · Internal use": the printed footer.</summary>
    public static string PageFooter(ExportDocument document, ExportTheme theme) =>
        ExportedBy(document) + (string.IsNullOrWhiteSpace(theme.FooterLine) ? string.Empty : $"  ·  {theme.FooterLine.Trim()}");

    /// <summary>The export record's format: "PDF, Letter pages", "Word document".</summary>
    public static string PrintedFormat(ExportFormat format, ExportTheme theme) =>
        format == ExportFormat.Pdf ? $"PDF, {(theme.Paper == PaperSize.A4 ? "A4" : "Letter")} pages" : "Word document";

    /// <summary>"Exported Oct 3, 2026 by Marcus Lee".</summary>
    public static string ExportedBy(ExportDocument document) => $"Exported {ExportText.Day(document.Facts.ExportedAt)} by {document.Facts.ExportedBy}";

    /// <summary>"Sep 30, 2026 by Marcus Lee".</summary>
    public static string LastChanged(ExportDocument document) => $"{ExportText.Day(document.Facts.RecordUpdatedAt)} by {document.Facts.RecordUpdatedBy}";

    /// <summary>A file's facts: "PDF · 1.2 MB · Added Sep 30, 2026 by Marcus Lee".</summary>
    public static string FileFacts(ExportAttachment file) =>
        $"{ExportImages.Describe(file.FileName, file.ContentType)} · {ExportText.Size(file.SizeBytes)} · Added {ExportText.Day(file.UploadedAt)} by {file.UploadedBy}";

    /// <summary>Where a file is when this export doesn't carry it.</summary>
    public static string NotCarried(ExportAttachment file) => file.OverCap ? "Too large for this file; in VITALS" : "In VITALS, not in this file";

    /// <summary>"Sep 12, 2026 · Marcus Lee".</summary>
    public static string EntryDate(KnowledgeEntryBlock entry) => $"{ExportText.Day(entry.CreatedAt)} · {entry.CreatedBy}";
}
