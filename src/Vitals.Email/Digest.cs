namespace Vitals.Email;

/// <summary>
/// One person's reminders from one run (sub-project 5 spec 3 "5b"): the run's day, their first name when it is known,
/// the organization (the export theme's), the address every link starts with, the items grouped by system, and why they
/// got it: the records they own (<see cref="OwnerOf"/>) and those they are an internal support contact on
/// (<see cref="ContactOn"/>).
/// </summary>
public sealed record Digest(
    DateOnly Day,
    string? FirstName,
    string? Organization,
    string PublicBaseUrl,
    IReadOnlyList<DigestSystem> Systems,
    IReadOnlyList<string> OwnerOf,
    IReadOnlyList<string> ContactOn);

/// <summary>A system and its items (its components' among them), with its class when it has one.</summary>
public sealed record DigestSystem(string Name, string? ClassCode, IReadOnlyList<DigestItem> Items);

/// <summary>
/// One reminder: which reminder it is (the Acknowledge link names it), the record it is on (a system or a component),
/// and either the date that is coming (<see cref="Expiry"/>) or the review that is overdue (<see cref="Review"/>).
/// </summary>
public sealed record DigestItem(Guid ReminderId, Guid RecordId, string RecordName, bool IsComponent, DigestExpiry? Expiry = null, DigestReview? Review = null);

public enum DigestExpiryKind
{
    Certificate,
    Secret,
    Date,
}

/// <summary>
/// A certificate, a secret or a watched date: its name, when it expires and in how many days (negative when it has),
/// the window this reminder is for (days before the date; 0 is the day itself), and the next window and its day, when
/// there is one.
/// </summary>
public sealed record DigestExpiry(DigestExpiryKind Kind, string Name, DateOnly ExpiresOn, int DaysLeft, int Window, int? NextWindow, DateOnly? NextOn);

/// <summary>
/// An overdue review: when it was due and how many days ago, the last review (day and who) or, never reviewed, the day
/// the record was added, the class, the cycle and whether the class set it (<see cref="ByClass"/>; otherwise the
/// default cycle did), and how often it is reminded again.
/// </summary>
public sealed record DigestReview(DateOnly DueOn, int DaysOverdue, DateOnly? LastReviewedOn, string? LastReviewedBy, DateOnly AddedOn, string? ClassCode, int CycleDays, bool ByClass, int RepeatDays);

/// <summary>A message's subject and its two parts.</summary>
public sealed record RenderedEmail(string Subject, string Text, string Html);
