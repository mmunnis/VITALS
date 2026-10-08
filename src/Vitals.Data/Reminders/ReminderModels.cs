using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Reminders;

/// <summary>Where a reminder stands: open (its next reminder will go), acknowledged (quiet until its next one, or for good), or closed.</summary>
public enum ReminderState
{
    Open,
    Acknowledged,
    Closed,
}

/// <summary>What happened to a reminder: one went (to whom, and how each delivery went), someone acknowledged it, or it closed.</summary>
public enum ReminderEventKind
{
    Sent,
    Acknowledged,
    Closed,
}

/// <summary>One person's copy of a reminder: where it went, how it went (a later try keeps the earlier one's problem), and when.</summary>
public sealed record ReminderDelivery(string Email, string? Name, ReminderDeliveryState State, int Attempts, DateTime? LastTriedAt, DateTime? DeliveredAt, string? Problem);

/// <summary>
/// One line of a reminder's history: a reminder that went (<see cref="Window"/> and <see cref="Ordinal"/>, and its
/// <see cref="Deliveries"/>), an acknowledgement (<see cref="By"/>, <see cref="Note"/>, <see cref="QuietUntil"/>; null
/// there means for good), or its closing (<see cref="By"/> when a person's change closed it).
/// </summary>
public sealed record ReminderEvent(
    DateTime At,
    ReminderEventKind Kind,
    int? Window = null,
    int? Ordinal = null,
    IReadOnlyList<ReminderDelivery>? Deliveries = null,
    string? By = null,
    string? Note = null,
    DateOnly? QuietUntil = null);

/// <summary>How a reminder closed: why, when, by whom (null: the daily run saw it), and a renewed date's new date.</summary>
public sealed record ReminderClosure(ReminderClosedReason Reason, DateTime At, string? By, DateOnly? ChangedTo);

/// <summary>
/// A reminder as a record shows it (sub-project 5 spec 3 "5b"): what it is about, its date and how far off (days left,
/// negative once passed; for a review, days overdue), where it stands, the window it is in (a date's), when its next
/// reminder goes (null once its last has gone, or it closed), how it closed, and its history. <see cref="Id"/> is null
/// for a date or an overdue review that no reminder has been about yet: acknowledging it opens one.
/// </summary>
public sealed record ReminderView(
    Guid? Id,
    ReminderSubject Subject,
    string? FieldKey,
    Guid? ItemId,
    WatchKind? Kind,
    string Name,
    DateOnly DueOn,
    int Days,
    ReminderState State,
    int? Window,
    NextReminder? Next,
    ReminderClosure? Closed,
    IReadOnlyList<ReminderEvent> Events);

/// <summary>Someone a record's reminders go to (its owner or an internal support contact with an address), or an external contact they never go to.</summary>
public sealed record ReminderPerson(string? Name, string? Email, RecordContactRole Role);

/// <summary>A component of a system, and how many of its reminders are open: components keep their own.</summary>
public sealed record ComponentReminders(Guid Id, string Name, int Open);

/// <summary>
/// A record's reminders (sub-project 5 spec 3 "5b"): whether they are on, when they go (the run time in the server's time
/// zone), the windows and the overdue repeat, today (UTC), who they go to and who never gets them, the reminders (those
/// coming and open first, then the closed ones, most recent first), and a system's components.
/// </summary>
public sealed record RecordReminders(
    bool Enabled,
    TimeOnly RunAt,
    string TimeZone,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays,
    DateOnly Today,
    IReadOnlyList<ReminderPerson> Recipients,
    IReadOnlyList<ReminderPerson> NeverEmailed,
    IReadOnlyList<ReminderView> Items,
    IReadOnlyList<ComponentReminders> Components);

/// <summary>What the dashboard shows of a row's reminder: its id, and the acknowledgement that quiets it (null while it is open).</summary>
public sealed record ReminderMark(Guid Id, ReminderAcknowledgement? Acknowledgement);

/// <summary>Who acknowledged a reminder, when, what they wrote, and the day it is quiet until (null: for good, until it closes).</summary>
public sealed record ReminderAcknowledgement(string By, DateTime At, string Note, DateOnly? QuietUntil);

/// <summary>
/// What an Editor acknowledges: the record, and the reminder's subject as the dashboard or the record page has it (a
/// date's field key, item id and date; a review's due date), with the note saying what was done.
/// </summary>
public sealed record AcknowledgeInput(Guid RecordId, ReminderSubject Subject, string? FieldKey, Guid? ItemId, DateOnly DueOn, string? Note);
