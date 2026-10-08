using Vitals.Core.Fields;
using Vitals.Data.Dashboard;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>
/// The dashboard (sub-project 5 spec 3 "5a"): four panels, each a page of its rows with how many there are in all.
/// <see cref="Today"/> is the UTC day every count of days is from. <see cref="Email"/> is the signed-in account's email
/// address (lower case), or null when the account has none, so Only mine can't be used; <see cref="Mine"/> says whether
/// the panels were narrowed to it. <see cref="Systems"/> counts the active systems in view.
/// </summary>
public sealed record DashboardResponse(
    DateOnly Today,
    bool Mine,
    string? Email,
    int Systems,
    DashboardExpiringPanel Expiring,
    DashboardReviewPanel Review,
    DashboardIncompletePanel Incomplete,
    DashboardRecentPanel Recent)
{
    public static DashboardResponse From(DashboardResult result) => new(
        result.Today,
        result.Mine,
        result.Email,
        result.Systems,
        new([.. result.Expiring.Items.Select(DashboardExpiringItem.From)], result.Expiring.Total, result.Expiring.Page, result.Expiring.PageSize),
        new([.. result.Review.Items.Select(DashboardReviewItem.From)], result.Review.Total, result.Review.Page, result.Review.PageSize),
        new([.. result.Incomplete.Items.Select(DashboardIncompleteItem.From)], result.Incomplete.Total, result.Incomplete.Page, result.Incomplete.PageSize),
        new([.. result.Recent.Items.Select(DashboardRecentItem.From)], result.Recent.Total, result.Recent.Page, result.Recent.PageSize));
}

/// <summary>Certificates, secrets and watched dates that expire within 90 days or have expired, soonest first.</summary>
public sealed record DashboardExpiringPanel(IReadOnlyList<DashboardExpiringItem> Items, int Total, int Page, int PageSize);

/// <summary>Records past their review date (most overdue first), then any not reviewed within the threshold (oldest first).</summary>
public sealed record DashboardReviewPanel(IReadOnlyList<DashboardReviewItem> Items, int Total, int Page, int PageSize);

/// <summary>Records with something missing, most gaps first.</summary>
public sealed record DashboardIncompletePanel(IReadOnlyList<DashboardIncompleteItem> Items, int Total, int Page, int PageSize);

/// <summary>The records the signed-in person changed, latest first.</summary>
public sealed record DashboardRecentPanel(IReadOnlyList<DashboardRecentItem> Items, int Total, int Page, int PageSize);

/// <summary>The record a row is about. A component carries its system's id, name and class; a system carries its own.</summary>
public sealed record DashboardRecordSummary(Guid Id, RecordKind Kind, string Name, Guid SystemId, string SystemName, string? ClassCode)
{
    public static DashboardRecordSummary From(DashboardRecord record) =>
        new(record.Id, record.Kind, record.Name, record.SystemId, record.SystemName, record.ClassCode);
}

/// <param name="ItemId">The certificate's or secret's id (or a table row's), for a list item.</param>
/// <param name="Name">A certificate's subject, a secret's name, or a watched date's label.</param>
/// <param name="DaysLeft">Days from today to the date; negative once it has passed.</param>
/// <param name="Severity">Critical within 7 days or past, warning within 30, upcoming within 90.</param>
/// <param name="Owner">The record's owner (a component without one: its system's), by name or else email.</param>
/// <param name="Contact">The first internal support contact who isn't the owner (a component without any: its system's).</param>
/// <param name="Reminder">Its open reminder, when it has one, and the acknowledgement that quiets it.</param>
public sealed record DashboardExpiringItem(
    DashboardRecordSummary Record,
    string FieldKey,
    Guid? ItemId,
    WatchKind Kind,
    string Name,
    DateOnly ExpiresOn,
    int DaysLeft,
    ExpirySeverity Severity,
    string? Owner,
    string? Contact,
    DashboardReminder? Reminder)
{
    public static DashboardExpiringItem From(ExpiringRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.FieldKey, row.ItemId, row.Kind, row.Name, row.ExpiresOn, row.DaysLeft, row.Severity, row.Owner, row.Contact, DashboardReminder.From(row.Reminder));
}

/// <param name="CountedFrom">The day the age counts from: the last review's, or the day the record was added.</param>
/// <param name="AgeDays">Days since <paramref name="CountedFrom"/>.</param>
/// <param name="CycleDays">The record's review cycle: its class's (a component's system's), or the default.</param>
/// <param name="OverdueDays">Days past <paramref name="NextReviewDue"/>, when it has passed.</param>
/// <param name="DueInDays">Days until <paramref name="NextReviewDue"/> (0: today), when it hasn't passed.</param>
/// <param name="Reminder">An overdue review's open reminder, when it has one, and the acknowledgement that quiets it.</param>
public sealed record DashboardReviewItem(
    DashboardRecordSummary Record,
    string? Owner,
    DateTime? LastReviewedAt,
    DateOnly CountedFrom,
    int AgeDays,
    int CycleDays,
    DateOnly NextReviewDue,
    int? OverdueDays,
    int? DueInDays,
    DashboardReminder? Reminder)
{
    public static DashboardReviewItem From(ReviewRow row) =>
        new(DashboardRecordSummary.From(row.Record), row.Owner, row.LastReviewedAt, row.CountedFrom, row.AgeDays, row.CycleDays, row.NextReviewDue, row.OverdueDays, row.DueInDays, DashboardReminder.From(row.Reminder));
}

/// <param name="Gaps">Required fields left empty (in the record's order), then a system's missing owner email, then its missing knowledge entries.</param>
public sealed record DashboardIncompleteItem(DashboardRecordSummary Record, IReadOnlyList<DashboardGap> Gaps)
{
    public static DashboardIncompleteItem From(IncompleteRow row) =>
        new(DashboardRecordSummary.From(row.Record), [.. row.Gaps.Select(g => new DashboardGap(g.Kind, g.FieldKey, g.Label))]);
}

/// <param name="Kind">required: a required field left empty; ownerEmail: a system without an owner email; knowledge: a system with no knowledge entries.</param>
/// <param name="FieldKey">The required field's key.</param>
/// <param name="Label">The required field's label.</param>
public sealed record DashboardGap(GapKind Kind, string? FieldKey, string? Label);

/// <param name="At">When the person last changed the record (UTC).</param>
/// <param name="Change">What that change was: "Created", "Changed Identity and Environments", "Added KB-0031".</param>
public sealed record DashboardRecentItem(DashboardRecordSummary Record, DateTime At, string Change)
{
    public static DashboardRecentItem From(RecentRow row) => new(DashboardRecordSummary.From(row.Record), row.At, row.Change);
}
