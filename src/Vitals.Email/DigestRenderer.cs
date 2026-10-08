using System.Globalization;
using System.Text;

namespace Vitals.Email;

/// <summary>
/// Writes the reminder digest (sub-project 5 spec 3 "5b"; the approved sample <c>docs/design-samples/sub-project-5/
/// reminder-email.html</c>) and the test email. The HTML part is Direction A in tables and inline styles (mail apps ignore
/// style sheets and custom properties): Direction A's light tokens are written once below, under the names they come
/// from. The text part has the same words, wrapped at 72 characters, links never broken. Everything a record holds is
/// made one line and escaped; nothing secret is ever in a digest (names, dates and links only), and the links carry no
/// sign-in token.
/// </summary>
public static class DigestRenderer
{
    private const string Bg = "#E6E9EC";          // --c-bg
    private const string Panel = "#F7F8F9";       // --c-panel
    private const string Raised = "#FFFFFF";      // --c-raised
    private const string Ink = "#111B27";         // --c-ink, --c-block
    private const string Steel = "#5A6675";       // --c-steel
    private const string Hair = "#C9CFD6";        // --c-hairline
    private const string Edge = "#3B4756";        // --c-plate-edge
    private const string Amber = "#F2A900";
    private const string AmberLine = "#B88000";
    private const string OnAmber = "#111B27";
    private const string Red = "#C62D1F";
    private const string OnRed = "#FFFFFF";
    private const string Link = "#1D4E89";
    private const string OnLink = "#FFFFFF";
    private const string LabelFont = "'Barlow Condensed','Arial Narrow',Arial,sans-serif";
    private const string BodyFont = "'Public Sans','Segoe UI',Arial,Helvetica,sans-serif";
    private const string MonoFont = "'Martian Mono',Consolas,'Courier New',monospace";

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>The digest's subject, HTML part and text part.</summary>
    public static RenderedEmail Render(Digest digest)
    {
        ArgumentNullException.ThrowIfNull(digest);
        var items = digest.Systems.SelectMany(s => s.Items).ToList();
        var subject = Subject(digest, items.Count);
        return new RenderedEmail(subject, Text(digest, items.Count), Html(digest, subject, items));
    }

    /// <summary>
    /// The test email "Send a test email" sends: who sent it, and that the relay accepted it.
    /// </summary>
    public static RenderedEmail RenderTest(DateOnly day, string sentBy, string relayHost, int relayPort, string? organization, string publicBaseUrl)
    {
        const string subject = "VITALS test email";
        var first = $"This is a test email from VITALS, sent by {OneLine(sentBy)} from the Reminder settings page.";
        var second = $"{OneLine(relayHost)} accepted it on port {relayPort.ToString(Culture)}, so reminder emails can go out from this server.";
        var lines = new List<string> { $"VITALS test email · {Long(day)}", string.Empty };
        lines.AddRange(Wrap(first));
        lines.Add(string.Empty);
        lines.AddRange(Wrap(second));
        lines.AddRange([string.Empty, "--", Signature(organization, publicBaseUrl)]);
        var p = $"font-family:{BodyFont};font-size:15px;line-height:23px;color:{Ink};margin:0;";
        var body =
            Row(Td("padding:10px 20px 18px;", $"<p style=\"{p}\">{Esc(first)}</p><p style=\"{p}padding-top:6px;\">{Esc(second)}</p>", "colspan=\"2\""))
            + Footer($"<p style=\"margin:0;\">{FooterLine(organization, publicBaseUrl)}</p>");
        return new RenderedEmail(subject, string.Join('\n', lines), Page(subject, null, "Test email", day, organization, body));
    }

    private static string Subject(Digest digest, int count)
    {
        // Each name at most 60 characters, so the subject stays short whatever the systems are called.
        var names = digest.Systems.Select(s => OneLine(s.Name)).Select(n => n.Length <= 60 ? n : n[..59].TrimEnd() + "…").ToList();
        var where = names.Count switch
        {
            1 => names[0],
            2 => $"{names[0]} and {names[1]}",
            3 => $"{names[0]}, {names[1]} and {names[2]}",
            _ => $"{names[0]}, {names[1]} and {names.Count - 2} other systems",
        };
        return $"VITALS: {Things(count)} {(count == 1 ? "needs" : "need")} attention on {where}";
    }

    private static string Things(int count) => count == 1 ? "1 thing" : $"{count.ToString(Culture)} things";

    private static string Intro(int count) =>
        $"{Things(count)} in VITALS {(count == 1 ? "needs" : "need")} attention today. {(count == 1 ? "It links to its record." : "Each one links to its record.")} Acknowledge says what was done and quiets it until its next reminder.";

    private static string Why(Digest digest)
    {
        var owner = digest.OwnerOf.Count > 0 ? $"the owner of {List(digest.OwnerOf)}" : null;
        var contact = digest.ContactOn.Count > 0 ? $"an internal support contact on {List(digest.ContactOn)}" : null;
        var who = owner is not null && contact is not null ? $"{owner} and {contact}" : owner ?? contact ?? "on the reminders list of these records";
        return $"you’re {who}. VITALS emails only system owners and internal support contacts. External and vendor contacts never receive these reminders.";
    }

    private const string StopThem = "To stop them, ask the system’s owner to change its contacts. The links open VITALS; you’ll sign in first if you aren’t already.";

    private static string List(IReadOnlyList<string> names)
    {
        var clean = names.Select(OneLine).ToList();
        return clean.Count == 1 ? clean[0] : $"{string.Join(", ", clean.Take(clean.Count - 1))} and {clean[^1]}";
    }

    private static string Greeting(Digest digest) => string.IsNullOrWhiteSpace(digest.FirstName) ? "Hello," : $"Hello {OneLine(digest.FirstName)},";

    /// <summary>"Thursday, October 1, 2026".</summary>
    private static string Long(DateOnly day) => day.ToString("dddd, MMMM d, yyyy", Culture);

    /// <summary>"March 5, 2026".</summary>
    private static string Full(DateOnly day) => day.ToString("MMMM d, yyyy", Culture);

    /// <summary>"June 3" in the run's year, "June 3, 2025" otherwise.</summary>
    private static string Short(DateOnly day, DateOnly today) => day.Year == today.Year ? day.ToString("MMMM d", Culture) : Full(day);

    private static string Days(int days) => days == 1 ? "1 day" : $"{days.ToString(Culture)} days";

    private static string Url(Digest digest, DigestItem item) =>
        $"{digest.PublicBaseUrl.TrimEnd('/')}/{(item.IsComponent ? "components" : "systems")}/{item.RecordId.ToString("D", Culture)}";

    private static string AckUrl(Digest digest, DigestItem item) => $"{Url(digest, item)}?acknowledge={item.ReminderId.ToString("D", Culture)}";

    /// <summary>What an item says: its kind, where it is, its name, the big number and its label, its two sentences, and its colour.</summary>
    private sealed record ItemWords(string Kind, string? Where, string Name, bool Mono, string Big, string BigLabel, string TextCount, string Line, string More, string Severity, string Preheader);

    private static ItemWords Words(Digest digest, DigestItem item)
    {
        var record = OneLine(item.RecordName);
        if (item.Review is { } review)
        {
            var reviewed = review.LastReviewedOn is { } last
                ? $"Last reviewed {Full(last)}{(string.IsNullOrWhiteSpace(review.LastReviewedBy) ? string.Empty : $", by {OneLine(review.LastReviewedBy)}")}."
                : $"Added {Full(review.AddedOn)} and not reviewed since.";
            var who = item.IsComponent ? "Components" : "Systems";
            var cycle = review.ByClass && review.ClassCode is { } code
                ? $"{(item.IsComponent ? $"Components of class {OneLine(code)} systems" : $"Class {OneLine(code)} systems")} are reviewed every {review.CycleDays.ToString(Culture)} days"
                : $"{who} are reviewed every {review.CycleDays.ToString(Culture)} days unless their class says otherwise";
            return new ItemWords(
                "Review overdue",
                null,
                $"{record} needs its review",
                false,
                review.DaysOverdue.ToString(Culture),
                "days overdue",
                $"{Days(review.DaysOverdue)} overdue",
                $"{reviewed} {cycle}, so it was due {Short(review.DueOn, digest.Day)}.",
                $"This repeats every {Days(review.RepeatDays)} until someone marks {record} as reviewed.",
                "crit",
                $"{record}’s review is {Days(review.DaysOverdue)} overdue");
        }

        var expiry = item.Expiry ?? throw new ArgumentException("A digest item is an expiry or a review.", nameof(item));
        var name = OneLine(expiry.Name);
        var kind = expiry.Kind switch
        {
            DigestExpiryKind.Certificate => "Certificate",
            DigestExpiryKind.Secret => "Secret",
            _ => "Watched date",
        };
        var days = expiry.DaysLeft;
        var (big, label, count, line, preheader) = days switch
        {
            > 0 => (days.ToString(Culture), days == 1 ? "day left" : "days left", $"{Days(days)} left", $"Expires {Long(expiry.ExpiresOn)}.", $"{name} expires in {Days(days)}"),
            0 => ("Today", "expires", "Expires today", $"Expires today, {Long(expiry.ExpiresOn)}.", $"{name} expires today"),
            _ => ($"{(-days).ToString(Culture)}d", "expired", $"Expired {Days(-days)} ago", $"Expired {Long(expiry.ExpiresOn)}.", $"{name} expired {Days(-days)} ago"),
        };
        var more = days switch
        {
            < 0 => "This is its last reminder. Changing its expiry date in VITALS closes it.",
            _ when expiry.Window == 0 => "This is its last reminder. Changing its expiry date in VITALS closes it.",
            _ => $"This is its {expiry.Window.ToString(Culture)}-day reminder."
                + (expiry.NextWindow, expiry.NextOn) switch
                {
                    (0, { } on) => $" The next is on the day it expires, {Short(on, digest.Day)}.",
                    ({ } next, { } on) => $" The next is at {Days(next)}, on {Short(on, digest.Day)}.",
                    _ => string.Empty,
                },
        };
        var severity = days <= 7 ? "crit" : days <= 30 ? "warn" : "upcoming";
        return new ItemWords(kind, item.IsComponent ? record : null, name, expiry.Kind != DigestExpiryKind.Date, big, label, count, line, more, severity, preheader);
    }

    private static string Text(Digest digest, int count)
    {
        var lines = new List<string> { $"VITALS reminders · {Long(digest.Day)}", string.Empty, Greeting(digest), string.Empty };
        lines.AddRange(Wrap(Intro(count)));
        lines.Add(string.Empty);
        foreach (var system in digest.Systems)
        {
            var head = OneLine(system.Name).ToUpper(Culture) + (system.ClassCode is { Length: > 0 } code ? $" (class {OneLine(code)})" : string.Empty);
            lines.Add(head);
            lines.Add(new string('=', head.Length));
            lines.Add(string.Empty);
            foreach (var item in system.Items)
            {
                var words = Words(digest, item);
                lines.Add($"* {words.Kind}: {words.Name}{(words.Where is null ? string.Empty : $" ({words.Where})")}");
                lines.Add($"  {words.TextCount}");
                lines.AddRange(Wrap(words.Line, "  "));
                lines.AddRange(Wrap(words.More, "  "));
                lines.Add($"  Acknowledge: {AckUrl(digest, item)}");
                lines.Add($"  Open record: {Url(digest, item)}");
                lines.Add(string.Empty);
            }
        }

        lines.Add("--");
        lines.AddRange(Wrap($"Why you got this: {Why(digest)}"));
        lines.Add(string.Empty);
        lines.AddRange(Wrap(StopThem));
        lines.Add(string.Empty);
        lines.Add(Signature(digest.Organization, digest.PublicBaseUrl));
        return string.Join('\n', lines);
    }

    private static string Signature(string? organization, string publicBaseUrl) =>
        string.IsNullOrWhiteSpace(organization) ? $"VITALS · {publicBaseUrl}" : $"VITALS · {OneLine(organization)} · {publicBaseUrl}";

    /// <summary>Words wrapped at 72 characters (less the indent), as the sample's text part has them; a link is never broken.</summary>
    private static List<string> Wrap(string text, string indent = "")
    {
        var output = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && (line + " " + word).Length > 72 - indent.Length)
            {
                output.Add(indent + line);
                line = word;
            }
            else
            {
                line = line.Length > 0 ? line + " " + word : word;
            }
        }

        if (line.Length > 0)
        {
            output.Add(indent + line);
        }

        return output;
    }

    private static string Html(Digest digest, string subject, IReadOnlyList<DigestItem> items)
    {
        var p = $"font-family:{BodyFont};font-size:15px;line-height:23px;color:{Ink};margin:0;";
        var preheader = string.Join(" · ", items.Take(3).Select(i => Words(digest, i).Preheader));
        var body =
            Row(Td("padding:10px 20px 18px;", $"<p style=\"{p}\">{Esc(Greeting(digest))}</p><p style=\"{p}padding-top:6px;\">{Esc(Intro(items.Count))}</p>", "colspan=\"2\""))
            + string.Concat(digest.Systems.Select(s => Group(digest, s)))
            + Footer(
                $"<p style=\"margin:0 0 8px;\"><strong style=\"color:{Ink};\">Why you got this:</strong> {Esc(Why(digest))}</p>"
                + $"<p style=\"margin:0 0 8px;\">{Esc(StopThem)}</p>"
                + $"<p style=\"margin:0;\">{FooterLine(digest.Organization, digest.PublicBaseUrl)}</p>");
        return Page(subject, preheader, "Reminders", digest.Day, digest.Organization, body);
    }

    /// <summary>The page around a message's body: the strip, the masthead, then the body's rows.</summary>
    private static string Page(string subject, string? preheader, string strip, DateOnly day, string? organization, string body) =>
        "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><meta name=\"color-scheme\" content=\"light only\">"
        + $"<title>{Esc(subject)}</title></head>"
        + $"<body style=\"margin:0;padding:0;background:{Bg};\">"
        + (preheader is null ? string.Empty : $"<div style=\"display:none;max-height:0;overflow:hidden;\">{Esc(preheader)}</div>")
        + $"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" bgcolor=\"{Bg}\" style=\"background:{Bg};\"><tr><td align=\"center\" style=\"padding:24px 12px;\">"
        + $"<table role=\"presentation\" width=\"600\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" bgcolor=\"{Raised}\" style=\"width:100%;max-width:600px;background:{Raised};border:2px solid {Edge};border-radius:3px;border-collapse:separate;\">"
        + Row(Td(
            $"padding:5px 20px;background:{Panel};border-bottom:1px solid {Hair};font-family:{LabelFont};font-size:11px;line-height:16px;font-weight:600;letter-spacing:1.5px;text-transform:uppercase;color:{Steel};border-radius:3px 3px 0 0;",
            $"VITALS · {strip}<span style=\"float:right;\">{Esc(Long(day))}</span>",
            $"colspan=\"2\" bgcolor=\"{Panel}\""))
        + Row(Td(
            "padding:18px 20px 6px;",
            "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\"><tr>"
            + Td($"width:34px;height:34px;border:2px solid {Ink};border-radius:2px;text-align:center;font-family:{LabelFont};font-size:22px;line-height:34px;font-weight:700;color:{Ink};", "V", "width=\"38\" height=\"38\" align=\"center\"")
            + Td(
                "padding-left:12px;",
                $"<div style=\"font-family:{LabelFont};font-size:13px;line-height:15px;font-weight:700;letter-spacing:2px;color:{Ink};\">VITALS</div>"
                + (string.IsNullOrWhiteSpace(organization) ? string.Empty : $"<div style=\"font-family:{BodyFont};font-size:12px;line-height:16px;color:{Steel};\">{Esc(OneLine(organization))}</div>"))
            + "</tr></table>",
            "colspan=\"2\""))
        + body
        + "</table></td></tr></table></body></html>";

    private static string Footer(string inner) =>
        Row(Td(
            $"padding:16px 20px 18px;border-top:2px solid {Edge};background:{Panel};font-family:{BodyFont};font-size:12px;line-height:18px;color:{Steel};border-radius:0 0 3px 3px;",
            inner,
            $"colspan=\"2\" bgcolor=\"{Panel}\""));

    /// <summary>"VITALS · Riverton County IT · vitals.riverton.example", the address a link.</summary>
    private static string FooterLine(string? organization, string publicBaseUrl)
    {
        var shown = publicBaseUrl.Contains("://", StringComparison.Ordinal) ? publicBaseUrl[(publicBaseUrl.IndexOf("://", StringComparison.Ordinal) + 3)..] : publicBaseUrl;
        var link = $"<a href=\"{Esc(publicBaseUrl)}\" style=\"color:{Link};\">{Esc(shown)}</a>";
        return string.IsNullOrWhiteSpace(organization) ? $"VITALS · {link}" : $"VITALS · {Esc(OneLine(organization))} · {link}";
    }

    private static string Group(Digest digest, DigestSystem system)
    {
        var badge = system.ClassCode is { Length: > 0 } code
            ? Td("padding:10px 0 10px 20px;width:26px;", $"<div style=\"width:26px;height:26px;line-height:26px;text-align:center;background:{Ink};color:{Raised};border-radius:2px;font-family:{LabelFont};font-size:17px;font-weight:700;\">{Esc(OneLine(code))}</div>", "width=\"46\"")
            : string.Empty;
        var name = Td(
            $"padding:10px 12px{(badge.Length == 0 ? " 10px 20px" : string.Empty)};font-family:{LabelFont};font-size:18px;line-height:22px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{Ink};",
            Esc(OneLine(system.Name)));
        var count = Td(
            $"padding:10px 20px 10px 0;text-align:right;font-family:{BodyFont};font-size:13px;color:{Steel};white-space:nowrap;",
            system.Items.Count + (system.Items.Count == 1 ? " item" : " items"),
            "align=\"right\"");
        var head = Row(Td(
            $"padding:0;border-top:2px solid {Edge};border-bottom:1px solid {Hair};background:{Panel};",
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\"><tr>" + badge + name + count + "</tr></table>",
            $"colspan=\"2\" bgcolor=\"{Panel}\""));
        return head + string.Concat(system.Items.Select(i => Item(digest, i)));
    }

    private static string Item(Digest digest, DigestItem item)
    {
        var words = Words(digest, item);
        var (bg, fg, border) = words.Severity switch
        {
            "crit" => (Red, OnRed, Red),
            "warn" => (Amber, OnAmber, AmberLine),
            _ => (Raised, Ink, Steel),
        };
        var plate = "<table role=\"presentation\" width=\"92\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"border-collapse:separate;\">"
            + Row(Td(
                $"background:{bg};border:1px solid {border};border-radius:2px;padding:6px 8px 7px;",
                $"<div style=\"font-family:{LabelFont};font-size:11px;line-height:13px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{fg};\">{Esc(words.BigLabel)}</div>"
                + $"<div style=\"font-family:{LabelFont};font-size:28px;line-height:30px;font-weight:700;color:{fg};\">{Esc(words.Big)}</div>",
                $"bgcolor=\"{bg}\""))
            + "</table>";
        var main =
            $"<div style=\"font-family:{LabelFont};font-size:12px;line-height:16px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:{Steel};\">{Esc(words.Kind)}{(words.Where is null ? string.Empty : " · " + Esc(words.Where))}</div>"
            + $"<div style=\"font-family:{(words.Mono ? MonoFont : BodyFont)};font-size:{(words.Mono ? "15px" : "16px")};line-height:22px;font-weight:{(words.Mono ? "500" : "700")};color:{Ink};padding:2px 0 6px;word-break:break-word;\">{Esc(words.Name)}</div>"
            + $"<div style=\"font-family:{BodyFont};font-size:14px;line-height:21px;color:{Ink};\">{Esc(words.Line)}</div>"
            + $"<div style=\"font-family:{BodyFont};font-size:13px;line-height:19px;color:{Steel};padding:2px 0 12px;\">{Esc(words.More)}</div>"
            + Button("Acknowledge", AckUrl(digest, item), primary: true)
            + Button("Open record", Url(digest, item), primary: false);
        return Row(
            Td("padding:16px 0 8px 20px;vertical-align:top;width:92px;", plate, "width=\"112\" valign=\"top\"")
            + Td("padding:14px 20px 8px 16px;vertical-align:top;", main, "valign=\"top\""));
    }

    private static string Button(string label, string href, bool primary) =>
        "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"display:inline-table;margin:0 8px 8px 0;\">"
        + Row(Td(
            $"border-radius:2px;background:{(primary ? Link : Raised)};border:1px solid {(primary ? Link : Steel)};",
            $"<a href=\"{Esc(href)}\" style=\"display:inline-block;padding:9px 14px;font-family:{BodyFont};font-size:14px;font-weight:600;line-height:16px;color:{(primary ? OnLink : Ink)};text-decoration:none;\">{Esc(label)}</a>",
            $"bgcolor=\"{(primary ? Link : Raised)}\""))
        + "</table>";

    private static string Row(string cells) => $"<tr>{cells}</tr>";

    private static string Td(string style, string inner, string? attributes = null) =>
        $"<td{(attributes is null ? string.Empty : " " + attributes)} style=\"{style}\">{inner}</td>";

    /// <summary>Text for HTML, as the sample escapes it: &amp;, &lt;, &gt;, " and '.</summary>
    private static string Esc(string? text)
    {
        var output = new StringBuilder();
        foreach (var c in text ?? string.Empty)
        {
            output.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                '\'' => "&#39;",
                _ => c.ToString(),
            });
        }

        return output.ToString();
    }

    /// <summary>Text from a record made one line: control characters (line breaks among them) become spaces, and runs of spaces one.</summary>
    private static string OneLine(string? text) => MailKitEmailSender.OneLine(text);
}
