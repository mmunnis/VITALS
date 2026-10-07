using System.Globalization;
using System.Text;
using Vitals.Core.Export;
using Vitals.Export.Html;
using static Vitals.Export.Html.HtmlRenderer;

namespace Vitals.Export.OnCall;

/// <summary>
/// The on-call summary as one stand-alone HTML file (sub-project 3 spec 3c), in the look of the approved sample
/// <c>docs/design-samples/sub-project-3/on-call-summary.html</c>: the same stylesheet, fonts and policy as an HTML export
/// (no script, nothing from outside the file), drawn at a page's height on screen and printed as one page with the
/// export date and "Check VITALS for anything newer" in its margins. Every piece of text is HTML-encoded; links are http,
/// https or mailto only.
/// </summary>
internal static class OnCallHtml
{
    public static string Html(OnCallPage page, ExportTheme theme) => new Writer(page, theme).Write();

    private sealed class Writer(OnCallPage page, ExportTheme theme)
    {
        private readonly StringBuilder _out = new();

        private OnCallSummary Summary => page.Summary;

        public string Write()
        {
            var facts = Summary.Facts;
            _out.Append("<!doctype html>\n")
                .Append($"<html lang=\"en\" class=\"doc\" data-paper=\"{(theme.Paper == PaperSize.A4 ? "a4" : "letter")}\">\n")
                .Append("<head>\n<meta charset=\"utf-8\">\n")
                .Append($"<meta http-equiv=\"Content-Security-Policy\" content=\"{ContentSecurityPolicy}\">\n")
                .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
                .Append("<meta name=\"referrer\" content=\"no-referrer\">\n")
                .Append($"<meta name=\"author\" content=\"{E(facts.ExportedBy)}\">\n")
                .Append("<meta name=\"generator\" content=\"VITALS\">\n")
                .Append($"<title>{E(Summary.Name)} · On-call summary · {E(theme.OrganizationText)}</title>\n")
                .Append("<style>\n").Append(HtmlStyles.OnCall(OnCallText.FooterLeft(Summary, theme), theme)).Append("</style>\n</head>\n<body>\n")
                .Append(Symbols)
                .Append("<main class=\"d-desk\">\n<article class=\"d-sheet d-oc\" aria-labelledby=\"oc-title\">\n");
            Header();
            Boxes();
            WhoToCall();
            Servers();
            Problems();
            var foot = string.IsNullOrWhiteSpace(theme.FooterLine) ? theme.OrganizationText : theme.FooterLine.Trim();
            _out.Append($"<footer class=\"d-foot\"><span>{E(foot)}</span><span>{E($"Exported {ExportText.Day(facts.ExportedAt)} by {facts.ExportedBy} · check VITALS for anything newer")}</span></footer>\n")
                .Append("</article>\n</main>\n</body>\n</html>\n");
            return _out.ToString();
        }

        private const string Symbols =
            "<svg width=\"0\" height=\"0\" style=\"position:absolute\" aria-hidden=\"true\" focusable=\"false\">\n"
            + "  <symbol id=\"d-globe\" viewBox=\"0 0 24 24\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18\"/></symbol>\n"
            + "  <symbol id=\"d-db\" viewBox=\"0 0 24 24\"><ellipse cx=\"12\" cy=\"5.5\" rx=\"7\" ry=\"2.5\"/><path d=\"M5 5.5v13c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5v-13\"/><path d=\"M5 12c0 1.4 3.1 2.5 7 2.5s7-1.1 7-2.5\"/></symbol>\n"
            + "  <symbol id=\"d-clock\" viewBox=\"0 0 24 24\"><circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v5l3 2\"/></symbol>\n"
            + "</svg>\n";

        private static string Icon(string name) => $"<svg class=\"d-ico\" aria-hidden=\"true\"><use href=\"#{name}\"/></svg>";

        private void Header()
        {
            var logo = theme.SafeLogo is { } image ? $"<img src=\"{DataUri(image.ContentType, image.Content)}\" alt=\"\">" : string.Empty;
            var about = string.Concat(OnCallText.About(Summary).Select(part => part.Strong ? $"<b>{E(part.Text)}</b>" : E(part.Text)));
            var cls = Summary.ClassCode;
            _out.Append($"<section class=\"d-ochead\" aria-label=\"{E(Summary.Name)}\">\n")
                .Append($"<header class=\"d-plate__strip d-ochead__strip\"><span class=\"d-org\">{logo}<span class=\"d-org__name\">{E(theme.OrganizationText)}</span></span><span>{E(OnCallText.Strip(Summary))}</span></header>\n")
                .Append($"<div class=\"d-ochead__k\"><b>On call</b><span>{E(Summary.KindText)}</span></div>\n")
                .Append($"<div class=\"d-ochead__t\"><h1 id=\"oc-title\">{E(Summary.Name)}</h1>{(about.Length > 0 ? $"<p>{about}</p>" : string.Empty)}</div>\n")
                .Append($"<div class=\"d-ochead__cls\" role=\"img\" aria-label=\"{E(cls is null ? "Class not set" : $"Class {cls}")}\"><b>{E(cls ?? "–")}</b><span>Class</span></div>\n")
                .Append("</section>\n");
        }

        /// <summary>The row of boxes: where to connect or the production URL, the systems that need it, what expires.</summary>
        private void Boxes()
        {
            var boxes = new List<string>();
            if (Summary.Connect is { } connect)
            {
                var url = Summary.ProductionUrl is { } also ? $"<h2 class=\"d-label\">{Icon("d-globe")}Production URL</h2><p class=\"d-url\">{Link(also.Href, also.Text)}</p>" : string.Empty;
                boxes.Add(Box("oc-connect", "d-db", "Connect to", $"<p class=\"d-url\">{E(connect.Host)}</p><p class=\"d-help\">{E(connect.Note)}</p>{url}"));
            }
            else if (Summary.ProductionUrl is { } url)
            {
                boxes.Add(Box("oc-url", "d-globe", "Production URL", $"<p class=\"d-url\">{Link(url.Href, url.Text)}</p>"));
            }

            if (page.Needs is { } needs)
            {
                var body = needs.Count == 0
                    ? $"<p class=\"d-help\">{E(Summary.IsSystem ? "No system links to its databases yet." : "No system links to it yet.")}</p>"
                    : "<ul class=\"d-needs\">"
                        + string.Concat(needs.Select(n => $"<li><span class=\"d-cls\" aria-label=\"{E(n.ClassCode is null ? "Class not set" : $"Class {n.ClassCode}")}\">{E(n.ClassCode ?? "–")}</span><b>{E(n.Name)}</b>{(n.Via is { } via ? $"<small>{E(via)}</small>" : string.Empty)}</li>"))
                        + "</ul>";
                boxes.Add(Box("oc-needs", null, Summary.NeedsTitle ?? "Systems that need it", body + More(page.MoreNeeds)));
            }

            var today = Summary.Facts.Day;
            var watch = page.Watch.Count == 0
                ? string.Concat(OnCallText.Quiet(Summary).Select((text, i) => i == 0 ? $"<p>{E(text)}</p>" : $"<p class=\"d-help\">{E(text)}</p>"))
                : "<ul class=\"d-watch\">"
                    + string.Concat(page.Watch.Select(w => $"<li><span class=\"d-tag {(w.IsCritical(today) ? "d-tag--crit" : "d-tag--warn")}\"><span>{E(w.KindText)}</span><span>{E(w.DaysText(today))}</span></span><span><span class=\"d-mono\">{E(w.Name)}</span> <small>{E(OnCallText.When(w))}</small></span></li>"))
                    + "</ul>";
            boxes.Add(Box("oc-watch", "d-clock", OnCallText.WatchTitle, watch + More(page.MoreWatch)));

            var kind = boxes.Count == 3 ? "d-ocrow d-ocrow--3" : boxes.Count == 2 ? "d-ocrow d-ocrow--wide" : "d-ocrow";
            _out.Append($"<div class=\"{kind}\">\n").Append(string.Concat(boxes)).Append("</div>\n");
        }

        private static string Box(string id, string? icon, string title, string body) =>
            $"<section class=\"d-box\" aria-labelledby=\"{id}\"><h2 class=\"d-label\" id=\"{id}\">{(icon is null ? string.Empty : Icon(icon))}{E(title)}</h2>{body}</section>\n";

        private void WhoToCall()
        {
            var from = Summary.ContactsFrom is { } system ? $"<span class=\"d-muted\"> · from {E(system)}</span>" : string.Empty;
            _out.Append("<section class=\"d-call\" aria-labelledby=\"oc-call\">\n")
                .Append($"<div class=\"d-call__strip\"><h2 id=\"oc-call\">Who to call{from}</h2><span>In this order</span></div>\n<ol>");
            for (var i = 0; i < page.Contacts.Count; i++)
            {
                var c = page.Contacts[i];
                var role = (c.Role is { } r ? $"{E(r)} · " : string.Empty) + (c.IsInternal ? "Internal" : "<em>External</em>");
                var reach = c.Reach is { } inline ? $"<span>{HtmlRenderer.Writer.Inlines([inline])}</span>" : string.Empty;
                _out.Append($"<li><span class=\"d-call__n\" aria-hidden=\"true\">{(i + 1).ToString(CultureInfo.InvariantCulture)}</span>")
                    .Append($"<span class=\"d-call__who\"><b>{E(c.Name)}</b><span>{role}</span></span>")
                    .Append($"<span class=\"d-call__tel\">{(c.Phone is { } phone ? $"<b>{E(phone)}</b>" : string.Empty)}{reach}</span></li>");
            }

            _out.Append("</ol>\n");
            if (page.Contacts.Count == 0)
            {
                _out.Append("<p class=\"d-xrec__note\">No support contacts recorded yet.</p>\n");
            }
            else if (page.MoreContacts > 0)
            {
                _out.Append($"<p class=\"d-xrec__note\">{E(OnCallPage.More(page.MoreContacts))}</p>\n");
            }

            _out.Append("</section>\n");
        }

        private void Servers()
        {
            if (page.Servers is null && page.ServerCount == 0)
            {
                return;
            }

            _out.Append("<section class=\"d-sec\" aria-labelledby=\"oc-servers\">\n")
                .Append($"<h2 class=\"d-label\" id=\"oc-servers\">{E(Summary.ServersTitle)}</h2>\n");
            if (page.Servers is { Rows.Count: > 0 } servers)
            {
                _out.Append(HtmlRenderer.Writer.Table(servers)).Append(More(page.MoreServers));
            }
            else
            {
                _out.Append($"<p class=\"d-muted\">{E(ExportText.Count(page.ServerCount, "server", "servers"))} in VITALS</p>\n");
            }

            _out.Append("</section>\n");
        }

        private void Problems()
        {
            if (page.Problems.Count == 0)
            {
                return;
            }

            _out.Append("<section class=\"d-sec\" aria-labelledby=\"oc-top\">\n")
                .Append($"<h2 class=\"d-label\" id=\"oc-top\">Top problems <span class=\"d-muted\">· {E(OnCallText.ProblemsNote)}</span></h2>\n<ol class=\"d-top\">");
            foreach (var p in page.Problems)
            {
                var digits = p.Number.StartsWith("KB-", StringComparison.Ordinal) ? p.Number[3..] : p.Number;
                _out.Append($"<li><span class=\"d-kbtag\" aria-hidden=\"true\"><span>KB</span><span>{E(digits)}</span></span>")
                    .Append($"<div><b><span class=\"d-sr\">{E(p.Number)} </span>{E(p.Title)}</b><small>{E($"{p.RecordName} · {ExportText.Day(p.CreatedAt)}")}</small></div>")
                    .Append($"<p><span>Fix</span>{HtmlRenderer.Writer.Inlines(p.Fix)}</p></li>");
            }

            _out.Append("</ol>\n").Append(More(page.MoreProblems)).Append("</section>\n");
        }

        /// <summary>"and 3 more in VITALS" under a list that was cut, or nothing.</summary>
        private static string More(int count) => count > 0 ? $"<p class=\"d-help d-muted\">{E(OnCallPage.More(count))}</p>\n" : string.Empty;

        /// <summary>A link when the address is http, https or mailto; else its text.</summary>
        private static string Link(string href, string text) =>
            ExportValues.SafeHref(href) is { } safe ? $"<a href=\"{E(safe)}\" rel=\"noreferrer\">{E(text)}</a>" : E(text);
    }
}
