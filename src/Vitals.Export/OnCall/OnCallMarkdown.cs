using System.Globalization;
using Vitals.Core.Export;
using Vitals.Export.Markdown;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as Markdown (sub-project 3 spec 3c): the same page as every other format, in the same order and
/// with the same headings, for a wiki or a runbook repository. Every piece of text is escaped (<see cref="MarkdownText"/>);
/// links are http, https or mailto only.
/// </summary>
internal static class OnCallMarkdown
{
    public static string Text(OnCallPage page, ExportTheme theme)
    {
        var summary = page.Summary;
        var today = summary.Facts.Day;
        var parts = new List<string>
        {
            $"# {MarkdownText.Escape(summary.Name)}",
            $"**On call · {MarkdownText.Escape(summary.KindText)}**{(summary.ClassCode is { } cls ? $" · Class {MarkdownText.Escape(cls)}" : string.Empty)}",
        };
        var about = string.Concat(OnCallText.About(summary).Select(p => p.Strong ? $"**{MarkdownText.Escape(p.Text)}**" : MarkdownText.Escape(p.Text)));
        if (about.Length > 0)
        {
            parts.Add(about);
        }

        parts.Add($"*{MarkdownText.Escape($"{theme.OrganizationText} · {OnCallText.Strip(summary)}")}*");

        if (summary.Connect is { } connect)
        {
            parts.Add("## Connect to");
            parts.Add(MarkdownText.Code(connect.Host) + "  \n" + MarkdownText.Escape(connect.Note));
        }

        if (summary.ProductionUrl is { } url)
        {
            parts.Add("## Production URL");
            parts.Add(Link(url.Href, url.Text));
        }

        if (page.Needs is { } needs)
        {
            parts.Add($"## {MarkdownText.Escape(summary.NeedsTitle ?? "Systems that need it")}");
            parts.Add(needs.Count == 0
                ? MarkdownText.Escape(summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet.", lineStart: true)
                : string.Join("\n", needs.Select(n => $"- **{MarkdownText.Escape(n.Name)}** · Class {MarkdownText.Escape(n.ClassCode ?? "not set")}{(n.Via is { } via ? $" · {MarkdownText.Escape(via)}" : string.Empty)}")) + More(page.MoreNeeds));
        }

        parts.Add($"## {OnCallText.WatchTitle}");
        parts.Add(page.Watch.Count == 0
            ? string.Join("  \n", OnCallText.Quiet(summary).Select(text => MarkdownText.Escape(text, lineStart: true)))
            : string.Join("\n", page.Watch.Select(w => $"- **{w.KindText} {MarkdownText.Escape(w.DaysText(today))}** {MarkdownText.Code(w.Name)} · {MarkdownText.Escape(OnCallText.When(w))}")) + More(page.MoreWatch));

        parts.Add("## Who to call");
        parts.Add(summary.ContactsFrom is { } from ? $"*In this order · from {MarkdownText.Escape(from)}*" : "*In this order*");
        parts.Add(page.Contacts.Count == 0
            ? "No support contacts recorded yet."
            : string.Join("\n", page.Contacts.Select((c, i) =>
                $"{(i + 1).ToString(CultureInfo.InvariantCulture)}. **{MarkdownText.Escape(c.Name)}**"
                + (c.Role is { } role ? $" · {MarkdownText.Escape(role)}" : string.Empty)
                + $" · {(c.IsInternal ? "Internal" : "External")}"
                + (c.Phone is { } phone ? $" · {MarkdownText.Code(phone)}" : string.Empty)
                + (c.Reach is { } reach ? $" · {MarkdownText.Inlines([reach])}" : string.Empty))) + More(page.MoreContacts));

        if (page.Servers is not null || page.ServerCount > 0)
        {
            parts.Add($"## {MarkdownText.Escape(summary.ServersTitle)}");
            parts.Add(page.Servers is { Rows.Count: > 0 } servers
                ? MarkdownRenderer.Writer.Table(servers) + (page.MoreServers > 0 ? $"\n\n{MarkdownText.Escape(OnCallPage.More(page.MoreServers))}" : string.Empty)
                : $"{ExportText.Count(page.ServerCount, "server", "servers")} in VITALS");
        }

        if (page.Problems.Count > 0)
        {
            parts.Add("## Top problems");
            parts.Add($"*{char.ToUpperInvariant(OnCallText.ProblemsNote[0])}{OnCallText.ProblemsNote[1..]}*");
            parts.Add(string.Join("\n", page.Problems.Select(p =>
                $"- **{MarkdownText.Escape($"{p.Number} {p.Title}")}** · {MarkdownText.Escape($"{p.RecordName} · {ExportText.Day(p.CreatedAt)}")}  \n  Fix: {MarkdownText.Inlines(p.Fix)}")) + More(page.MoreProblems));
        }

        parts.Add("---");
        parts.Add(MarkdownText.Escape($"{OnCallText.FooterLeft(summary, theme).Replace("  ·  ", " · ", StringComparison.Ordinal)} · {OnCallText.FooterRight}.", lineStart: true));
        return string.Join("\n\n", parts) + "\n";
    }

    /// <summary>"and 3 more in VITALS" on its own line after a list that was cut, or nothing.</summary>
    private static string More(int count) => count > 0 ? $"\n\n{MarkdownText.Escape(OnCallPage.More(count))}" : string.Empty;

    private static string Link(string href, string text) =>
        ExportValues.SafeHref(href) is { } safe ? $"[{MarkdownText.Escape(text)}]({MarkdownText.Target(safe)})" : MarkdownText.Escape(text);
}
