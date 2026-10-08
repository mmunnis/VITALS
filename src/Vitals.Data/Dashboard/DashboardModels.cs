using Vitals.Core.Fields;
using Vitals.Data.Records;
using Vitals.Data.Reminders;

namespace Vitals.Data.Dashboard;

/// <summary>One panel's page: which page (from 1) and how many rows a page has.</summary>
public sealed record DashboardPage(int Page = 1, int PageSize = DashboardQuery.DefaultPageSize);

/// <summary>
/// What the dashboard asks for (sub-project 5 spec 3 "5a"): whether to narrow every panel but "Recently updated" to the
/// signed-in person's records, the review threshold (records not reviewed in this many days or more also need review;
/// null or 0 is off), and each panel's page.
/// </summary>
public sealed record DashboardQuery
{
    public const int DefaultPageSize = 5;

    public const int MaxPageSize = 100;

    /// <summary>The longest review threshold, ten years.</summary>
    public const int MaxReviewThresholdDays = 3650;

    public bool Mine { get; init; }

    public int? ReviewThresholdDays { get; init; }

    public DashboardPage Expiring { get; init; } = new();

    public DashboardPage Review { get; init; } = new();

    public DashboardPage Incomplete { get; init; } = new();

    public DashboardPage Recent { get; init; } = new();
}

/// <summary>A panel's rows on the page asked for, and how many rows it has in all.</summary>
public sealed record DashboardPanel<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>
/// The record a row is about: a system (its own <see cref="SystemId"/>) or a component (its system's name and class
/// with it, since a component takes its system's class).
/// </summary>
public sealed record DashboardRecord(Guid Id, RecordKind Kind, string Name, Guid SystemId, string SystemName, string? ClassCode);

/// <summary>How soon a watched date comes: within 7 days or past (critical), within 30 (warning), within 90 (upcoming).</summary>
public enum ExpirySeverity
{
    Critical,
    Warning,
    Upcoming,
}

/// <summary>
/// A certificate, secret or watched date that expires within 90 days or has expired, with who to contact: the
/// record's owner and its first internal support contact other than the owner (a component without its own takes
/// its system's). <see cref="Reminder"/> is its open reminder (sub-project 5b), when it has one.
/// </summary>
public sealed record ExpiringRow(
    DashboardRecord Record,
    string FieldKey,
    Guid? ItemId,
    WatchKind Kind,
    string Name,
    DateOnly ExpiresOn,
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact,
    ReminderMark? Reminder = null);

/// <summary>
/// A record past its review date, or not reviewed within the threshold. <see cref="CountedFrom"/> is its last review's
/// day, or the day it was added if it was never reviewed; <see cref="AgeDays"/> counts from it. <see cref="CycleDays"/>
/// is its class's cycle (a component's system's), or the default. <see cref="OverdueDays"/> is set when it is past its
/// review date, <see cref="DueInDays"/> otherwise (0: due today). <see cref="Reminder"/> is an overdue review's open
/// reminder (sub-project 5b), when it has one.
/// </summary>
public sealed record ReviewRow(
    DashboardRecord Record,
    string? Owner,
    DateTime? LastReviewedAt,
    DateOnly CountedFrom,
    int AgeDays,
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays,
    ReminderMark? Reminder = null);

/// <summary>What a record is missing.</summary>
public enum GapKind
{
    /// <summary>A required field left empty (<see cref="Gap.FieldKey"/> and <see cref="Gap.Label"/> say which).</summary>
    Required,

    /// <summary>A system without an owner email, so no one is its owner for reminders.</summary>
    OwnerEmail,

    /// <summary>A system with no knowledge entries, on itself or on any of its active components.</summary>
    Knowledge,
}

public sealed record Gap(GapKind Kind, string? FieldKey = null, string? Label = null);

/// <summary>A record with something missing, and every gap: required fields in layout order, then the owner, then knowledge.</summary>
public sealed record IncompleteRow(DashboardRecord Record, IReadOnlyList<Gap> Gaps);

/// <summary>A record the signed-in person changed, when they last did, and what that change was ("Changed Environments").</summary>
public sealed record RecentRow(DashboardRecord Record, DateTime At, string Change);

/// <summary>
/// The dashboard (sub-project 5 spec 3 "5a"). <see cref="Today"/> is the UTC day every count of days is from.
/// <see cref="Email"/> is the signed-in account's email address, lower case, or null when it has none (Only mine can't
/// be used then); <see cref="Mine"/> says whether the panels were narrowed to it. <see cref="Systems"/> counts the active
/// systems in view (with Mine, those the person owns or is an internal contact of).
/// </summary>
public sealed record DashboardResult(
    DateOnly Today,
    bool Mine,
    string? Email,
    int Systems,
    DashboardPanel<ExpiringRow> Expiring,
    DashboardPanel<ReviewRow> Review,
    DashboardPanel<IncompleteRow> Incomplete,
    DashboardPanel<RecentRow> Recent);
