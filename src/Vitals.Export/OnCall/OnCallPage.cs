using Vitals.Core.Export;
using Vitals.Export.Pdf;

namespace Vitals.Export.OnCall;

/// <summary>
/// What one printed page of an on-call summary holds (sub-project 3 spec 7a: "always fits one printed page, and says
/// 'and N more in VITALS' when something is cut"). Every text is clipped to a length a page can hold, then the lists are
/// capped: up to five contacts, eight servers, three problems with their fixes, four watched dates and five systems that
/// need a database. When the PDF of that is longer than a page, the caps come down a step at a time
/// (<see cref="Levels"/>) until it fits. Every format renders the same page, so they all say the same "and N more".
/// </summary>
internal sealed record OnCallPage
{
    /// <summary>
    /// The caps of each step, from the sample's page (five contacts, eight servers, three problems) down; the last two
    /// also clip every text to half its length. A record that holds the most of everything, every text at its longest,
    /// fits a step before the last on either paper in either font, so the last step is room to spare.
    /// </summary>
    internal static readonly OnCallLevel[] Levels =
    [
        new(Contacts: 5, Servers: 8, Problems: 3, Watch: 4, Needs: 5, Fix: 320),
        new(Contacts: 5, Servers: 6, Problems: 3, Watch: 4, Needs: 4, Fix: 240),
        new(Contacts: 4, Servers: 4, Problems: 3, Watch: 3, Needs: 3, Fix: 160),
        new(Contacts: 4, Servers: 2, Problems: 2, Watch: 3, Needs: 3, Fix: 120),
        new(Contacts: 3, Servers: 0, Problems: 2, Watch: 2, Needs: 2, Fix: 100),
        new(Contacts: 3, Servers: 0, Problems: 1, Watch: 2, Needs: 2, Fix: 80),
        new(Contacts: 2, Servers: 0, Problems: 1, Watch: 1, Needs: 1, Fix: 60),
        new(Contacts: 2, Servers: 0, Problems: 1, Watch: 1, Needs: 1, Fix: 40, Short: true),
        new(Contacts: 1, Servers: 0, Problems: 1, Watch: 1, Needs: 1, Fix: 20, Short: true),
    ];

    public required OnCallSummary Summary { get; init; }

    /// <summary>Which step of <see cref="Levels"/> the page is at.</summary>
    public int Step { get; init; }

    public required IReadOnlyList<OnCallContact> Contacts { get; init; }

    public int MoreContacts { get; init; }

    /// <summary>The servers' table with its rows capped (an environment's row only with a server under it), or null.</summary>
    public TableBlock? Servers { get; init; }

    public int ServerCount { get; init; }

    public int MoreServers { get; init; }

    public required IReadOnlyList<OnCallProblem> Problems { get; init; }

    public int MoreProblems { get; init; }

    public required IReadOnlyList<OnCallWatch> Watch { get; init; }

    public int MoreWatch { get; init; }

    public IReadOnlyList<OnCallSystem>? Needs { get; init; }

    public int MoreNeeds { get; init; }

    /// <summary>"and 3 more in VITALS".</summary>
    public static string More(int count) => $"and {count} more in VITALS";

    /// <summary>The page for this theme's paper and fonts: the first step whose PDF is one page (or the last step).</summary>
    public static OnCallPage Fit(OnCallSummary summary, ExportTheme theme)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(theme);
        var clipped = Clip(summary);
        OnCallPage page = null!;
        for (var step = 0; step < Levels.Length; step++)
        {
            page = At(clipped, Levels[step]) with { Step = step };
            if (OnCallPdf.PageCount(page, theme) == 1)
            {
                break;
            }
        }

        return page;
    }

    /// <summary>The page with one step's caps.</summary>
    internal static OnCallPage At(OnCallSummary summary, OnCallLevel level)
    {
        if (level.Short)
        {
            summary = Clip(summary, 0.5);
        }

        var (servers, count, shown) = Capped(summary.Servers, level.Servers);
        var problems = summary.Problems.Take(level.Problems).Select(p => p with { Fix = ClipInlines(p.Fix, level.Fix) }).ToList();
        return new OnCallPage
        {
            Summary = summary,
            Contacts = summary.Contacts.Take(level.Contacts).ToList(),
            MoreContacts = Math.Max(0, summary.Contacts.Count - level.Contacts),
            Servers = servers,
            ServerCount = count,
            MoreServers = count - shown,
            Problems = problems,
            MoreProblems = summary.Problems.Count - problems.Count,
            Watch = summary.Watch.Take(level.Watch).ToList(),
            MoreWatch = Math.Max(0, summary.Watch.Count - level.Watch),
            Needs = summary.Needs?.Take(level.Needs).ToList(),
            MoreNeeds = Math.Max(0, (summary.Needs?.Count ?? 0) - level.Needs),
        };
    }

    /// <summary>
    /// Every text of the summary at a length the page can hold (a name of 64 characters, a fix of 320, …), or at
    /// <paramref name="scale"/> of it (never under 12 characters; a phone number is never cut shorter).
    /// </summary>
    internal static OnCallSummary Clip(OnCallSummary s, double scale = 1)
    {
        string C(string text, int length) => Printed.Clip(text, Math.Max(12, (int)(length * scale)));
        string? N(string? text, int length) => text is null ? null : C(text, length);
        OnCallWatch W(OnCallWatch watch) => watch with { Name = C(watch.Name, 40), RecordName = N(watch.RecordName, 40) };
        ExportRow R(ExportRow row) => row switch
        {
            ExportDataRow data => new ExportDataRow([.. data.Cells.Select(cell => ClipInlines(cell, 60))]),
            ExportGroupRow group => group with { Label = C(group.Label, 40) },
            _ => row,
        };

        return s with
        {
            Name = C(s.Name, 64),
            ShortDescription = N(s.ShortDescription, 160),
            TypeLabel = N(s.TypeLabel, 40),
            OwnerName = N(s.OwnerName, 60),
            OwnerFrom = N(s.OwnerFrom, 60),
            SystemName = N(s.SystemName, 60),
            ProductionUrl = s.ProductionUrl is { } url ? url with { Text = C(url.Text, 100) } : null,
            Connect = s.Connect is { } connect ? new OnCallConnect(C(connect.Host, 80), C(connect.Note, 200)) : null,
            Needs = s.Needs?.Select(n => new OnCallSystem(C(n.Name, 40), n.ClassCode is null ? null : Printed.Clip(n.ClassCode, 2), N(n.Via, 60))).ToList(),
            Watch = [.. s.Watch.Select(W)],
            Next = s.Next is { } next ? W(next) : null,
            Contacts = [.. s.Contacts.Select(c => new OnCallContact(
                C(c.Name, 50),
                N(c.Role, 60),
                c.Phone is null ? null : Printed.Clip(c.Phone, 24),
                c.Reach switch
                {
                    LinkRun link => link with { Text = C(link.Text, 60) },
                    TextRun text => text with { Text = C(text.Text, 60) },
                    var other => other,
                },
                c.IsInternal))],
            ContactsFrom = N(s.ContactsFrom, 60),
            Servers = s.Servers is { } table ? table with { Rows = [.. table.Rows.Select(R)] } : null,
            Problems = [.. s.Problems.Select(p => p with { Title = C(p.Title, 110), RecordName = C(p.RecordName, 60) })],
        };
    }

    /// <summary>Inlines up to <paramref name="length"/> characters of text, the last run ending "…" when cut.</summary>
    internal static IReadOnlyList<ExportInline> ClipInlines(IReadOnlyList<ExportInline> inlines, int length)
    {
        var kept = new List<ExportInline>();
        var left = length;
        foreach (var inline in inlines)
        {
            var text = inline switch
            {
                TextRun run => run.Text,
                LinkRun link => link.Text,
                LineBreak => " ",
                _ => string.Empty,
            };
            if (text.Length <= left)
            {
                kept.Add(inline);
                left -= text.Length;
                continue;
            }

            var cut = Printed.Clip(text, Math.Max(1, left));
            kept.Add(inline switch
            {
                TextRun run => run with { Text = cut },
                LinkRun link => link with { Text = cut },
                _ => new TextRun("…"),
            });
            break;
        }

        return kept;
    }

    /// <summary>The table with its first <paramref name="cap"/> servers, how many it has, and how many are shown.</summary>
    private static (TableBlock? Table, int Count, int Shown) Capped(TableBlock? table, int cap)
    {
        if (table is null)
        {
            return (null, 0, 0);
        }

        var count = table.Rows.Count(r => r is ExportDataRow);
        var rows = new List<ExportRow>();
        ExportGroupRow? group = null;
        var shown = 0;
        foreach (var row in table.Rows)
        {
            if (row is ExportGroupRow heading)
            {
                group = heading;
            }
            else if (shown < cap)
            {
                if (group is not null)
                {
                    rows.Add(group);
                    group = null;
                }

                rows.Add(row);
                shown++;
            }
        }

        return (table with { Rows = rows }, count, shown);
    }
}

/// <summary>
/// One step's caps: how many contacts, servers, problems, watched dates and needing systems, a fix's length, and
/// whether every text is clipped to half its length.
/// </summary>
internal sealed record OnCallLevel(int Contacts, int Servers, int Problems, int Watch, int Needs, int Fix, bool Short = false);
