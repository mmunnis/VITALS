namespace Vitals.Core.Export;

/// <summary>
/// The on-call summary of a system or component (sub-project 3 spec 3c): one printed page for the binder or the wall,
/// built by <c>OnCallBuilder</c> from the stored record with the on-call panel's rules (sub-project 2 spec 3): who to call,
/// the production URL and the servers, the three newest knowledge entries with their fixes, the certificates and secrets
/// that have expired or expire within 30 days, and for a database server or a database where to connect and the systems
/// that need it. It holds everything those rules find; the renderers cap the lists so the page always fits, and say how
/// many more are in VITALS. A secret's value is never here: only the names and dates the watch list shows.
/// </summary>
public sealed record OnCallSummary
{
    public required Guid RecordId { get; init; }

    public required string Name { get; init; }

    /// <summary>"System", "Database server", "Component" or "Database": under "On call" in the header.</summary>
    public required string KindText { get; init; }

    public required bool IsSystem { get; init; }

    /// <summary>A component's system.</summary>
    public string? SystemName { get; init; }

    public string? ShortDescription { get; init; }

    public string? TypeLabel { get; init; }

    /// <summary>The record's owner, or for a component without one its system's (<see cref="OwnerFrom"/>).</summary>
    public string? OwnerName { get; init; }

    /// <summary>The system whose owner <see cref="OwnerName"/> is, when the component has none of its own.</summary>
    public string? OwnerFrom { get; init; }

    /// <summary>The system's class (a component's system's).</summary>
    public string? ClassCode { get; init; }

    public bool IsArchived { get; init; }

    /// <summary>When, by whom and in which format the summary was made.</summary>
    public required ExportFacts Facts { get; init; }

    /// <summary>The first Production server with a web address (http or https).</summary>
    public OnCallLink? ProductionUrl { get; init; }

    /// <summary>A database server's generic host name, or a database's server's, with a word on it.</summary>
    public OnCallConnect? Connect { get; init; }

    /// <summary>"Systems that need it" (a database server) or "Required by" (a database); null on other records.</summary>
    public string? NeedsTitle { get; init; }

    /// <summary>The systems that need the server's databases or the database, by name; null on other records.</summary>
    public IReadOnlyList<OnCallSystem>? Needs { get; init; }

    /// <summary>Certificates and secrets that have expired or expire within 30 days, soonest first (none on an archived record).</summary>
    public IReadOnlyList<OnCallWatch> Watch { get; init; } = [];

    /// <summary>When nothing is due within 30 days (and the record isn't archived): the next certificate or secret to expire.</summary>
    public OnCallWatch? Next { get; init; }

    /// <summary>Who to call, in order: the support contacts.</summary>
    public IReadOnlyList<OnCallContact> Contacts { get; init; } = [];

    /// <summary>The system whose contacts these are, when a component has none of its own.</summary>
    public string? ContactsFrom { get; init; }

    /// <summary>The record's servers as the export's table (a row per environment heading its servers), or null.</summary>
    public TableBlock? Servers { get; init; }

    /// <summary>"Environments", or "Servers" on a database server's page (its nodes).</summary>
    public string ServersTitle { get; init; } = "Environments";

    /// <summary>The newest knowledge entries, the record's components' included, newest first.</summary>
    public IReadOnlyList<OnCallProblem> Problems { get; init; } = [];

    /// <summary>How many of the newest entries the summary lists.</summary>
    public const int ProblemCount = 3;

    /// <summary>A certificate or secret is watched when it has expired or expires within this many days.</summary>
    public const int WatchDays = 30;
}

/// <summary>A web address: <see cref="Href"/> is http or https, <see cref="Text"/> is the address as it was typed.</summary>
public sealed record OnCallLink(string Href, string Text);

/// <summary>Where to connect: a host name, and what to know about it ("Generic host name. Instance MSSQLSERVER on port 1433.").</summary>
public sealed record OnCallConnect(string Host, string Note);

/// <summary>A system that needs the database server or database: its class, and how ("through the Payroll database").</summary>
public sealed record OnCallSystem(string Name, string? ClassCode, string? Via);

/// <summary>A watched certificate or secret: its name, when it expires, and the component it is on (null for the record itself).</summary>
public sealed record OnCallWatch(CardKind Kind, string Name, DateOnly ExpiresOn, string? RecordName)
{
    /// <summary>"Cert" or "Secret", as the on-call panel's tags say.</summary>
    public string KindText => Kind == CardKind.Certificate ? "Cert" : "Secret";

    /// <summary>"12 d", or "expired" once the date has passed.</summary>
    public string DaysText(DateOnly today)
    {
        var days = ExpiresOn.DayNumber - today.DayNumber;
        return days < 0 ? "expired" : $"{days} d";
    }

    /// <summary>Up to 7 days, or past: critical (red); up to 30 days: a warning (amber).</summary>
    public bool IsCritical(DateOnly today) => ExpiresOn.DayNumber - today.DayNumber <= 7;
}

/// <summary>A support contact: name, role, phone, the email (mailto) or directory link, and whether they work for the organization.</summary>
public sealed record OnCallContact(string Name, string? Role, string? Phone, ExportInline? Reach, bool IsInternal);

/// <summary>A knowledge entry: its number, title, the record it is filed on, its date, and its solution as one run of text.</summary>
public sealed record OnCallProblem(string Number, string Title, string RecordName, DateTime CreatedAt, IReadOnlyList<ExportInline> Fix);
