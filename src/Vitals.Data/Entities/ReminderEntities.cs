using Vitals.Core.Fields;

namespace Vitals.Data.Entities;

/// <summary>What a reminder is about: a date that is coming (a certificate, a secret or a watched date) or an overdue review.</summary>
public enum ReminderSubject
{
    Expiry,
    Review,
}

/// <summary>
/// Why a reminder closed: its date changed (renewed), its date went from the record (removed), the record was marked
/// reviewed, its review date moved for another reason (a class or cycle change), or the record was archived.
/// </summary>
public enum ReminderClosedReason
{
    Renewed,
    Removed,
    Reviewed,
    Rescheduled,
    Archived,
}

/// <summary>
/// One thing reminders are about (sub-project 5 spec 3 "5b"), from the first time it is due, or acknowledged, until it
/// closes: a watched date of a record (its field key, item id and date, as <c>ExpiryWatches</c> has them; that table is
/// rebuilt on every save, so its ids can't be kept) or a record's overdue review (its due date). A changed date is a
/// new item. While it is open, <see cref="OpenKey"/> names it and is unique, so two servers (or the job and someone
/// acknowledging) never open the same item twice; closing clears it.
/// <list type="bullet">
/// <item><see cref="SentWindow"/>: for a date, the smallest window (days before it; 0 is the day itself, and after) a
/// reminder was recorded at; <see cref="AcknowledgedWindow"/> the window it was last acknowledged at. The next reminder
/// goes at a smaller window than both.</item>
/// <item><see cref="SentCount"/> and <see cref="LastSentOn"/>: how many reminders were recorded, and the last one's day;
/// for a review the next goes a repeat later, and not before <see cref="QuietUntil"/> (an acknowledgement).</item>
/// </list>
/// </summary>
public sealed class ReminderItemEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public ReminderSubject Subject { get; set; }

    /// <summary>A date's field key (the column's, in a table); null for a review.</summary>
    public string? FieldKey { get; set; }

    /// <summary>A date's list item or table row; null for a date field of its own and for a review.</summary>
    public Guid? ItemId { get; set; }

    /// <summary>A date's kind; null for a review.</summary>
    public WatchKind? Kind { get; set; }

    /// <summary>The certificate's subject, the secret's name or the date field's label; the record's name for a review.</summary>
    public required string Name { get; set; }

    /// <summary>The date it expires on, or the review's due date.</summary>
    public DateOnly DueOn { get; set; }

    /// <summary>Set while the item is open (see the class summary); null once it is closed.</summary>
    public string? OpenKey { get; set; }

    public DateTime OpenedAt { get; set; }

    public int? SentWindow { get; set; }

    public int SentCount { get; set; }

    public DateOnly? LastSentOn { get; set; }

    public int? AcknowledgedWindow { get; set; }

    public DateOnly? QuietUntil { get; set; }

    public DateTime? ClosedAt { get; set; }

    public string? ClosedBy { get; set; }

    public ReminderClosedReason? ClosedReason { get; set; }

    /// <summary>For a renewed date, what its date changed to.</summary>
    public DateOnly? ChangedTo { get; set; }

    /// <summary>The key of an open item: what it is about, on which record, and its date.</summary>
    public static string KeyOf(ReminderSubject subject, Guid recordId, string? fieldKey, Guid? itemId, DateOnly dueOn) =>
        $"{subject}:{recordId:N}:{fieldKey}:{itemId:N}:{dueOn:yyyy-MM-dd}";
}

/// <summary>
/// Someone said what was done about a reminder (sub-project 5 spec 3 "5b"): who, when, their note, the window it was
/// at (a date's) and the day it stays quiet until (null when no reminder is left to come). Audited, and kept with the
/// record's reminders.
/// </summary>
public sealed class ReminderAcknowledgementEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid ReminderId { get; set; }

    public Guid RecordId { get; set; }

    public DateTime At { get; set; }

    public Guid? UserId { get; set; }

    public required string UserName { get; set; }

    public required string Note { get; set; }

    public int? Window { get; set; }

    public DateOnly? QuietUntil { get; set; }

    /// <summary>True while this acknowledgement still quiets its reminder on <paramref name="today"/>: its quiet day is still to come, or it has none.</summary>
    public bool Quiets(DateOnly today) => QuietUntil is not { } until || until > today;
}

/// <summary>
/// Where a digest is: recorded and waiting to go, going now, delivered, refused (tried again at the next runs), given up
/// after the last try, left unconfirmed because the server sending it stopped before the relay answered (it isn't sent
/// again, so nobody gets it twice), or withdrawn because everything in it closed before it could be tried again.
/// </summary>
public enum ReminderDeliveryState
{
    Pending,
    Sending,
    Delivered,
    Failed,
    GaveUp,
    Unconfirmed,
    Withdrawn,
}

/// <summary>
/// One digest to one person (sub-project 5 spec 3 "5b"): recorded with its message before anything is sent, so a run
/// that stops part way never sends it twice, and a retry sends the same message.
/// </summary>
public sealed class ReminderDeliveryEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RunId { get; set; }

    /// <summary>Lower case.</summary>
    public required string Email { get; set; }

    public string? Name { get; set; }

    public ReminderDeliveryState State { get; set; }

    public int Attempts { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastTriedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    /// <summary>The last failure, in one line of plain words (never a password).</summary>
    public string? Problem { get; set; }

    public required string Subject { get; set; }

    public required string TextBody { get; set; }

    public required string HtmlBody { get; set; }
}

/// <summary>A reminder in a digest: which item, the window it was for (a date's), and which of its reminders this was.</summary>
public sealed class ReminderDeliveryItemEntity
{
    public Guid DeliveryId { get; set; }

    public Guid ReminderId { get; set; }

    public int? Window { get; set; }

    public int Ordinal { get; set; }
}

public enum ReminderRunState
{
    Running,
    Finished,
    Failed,
}

/// <summary>
/// A day's run of the reminder job (sub-project 5 spec 3 "5b"; the multi-server spec, 3.3): one a day, whichever server
/// takes it (<see cref="Day"/> is unique), held by a lease (<see cref="Owner"/> until <see cref="LeaseUntil"/>) that the
/// server renews; a server takes over a run whose lease ran out. It says what the run did.
/// </summary>
public sealed class ReminderRunEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The UTC day of the run's scheduled time (the daily time, in the server's own time zone): servers agree on it
    /// whatever their time zones.
    /// </summary>
    public DateOnly Day { get; set; }

    public ReminderRunState State { get; set; }

    public required string Owner { get; set; }

    /// <summary>The server's name, as the log shows it.</summary>
    public required string Server { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime LeaseUntil { get; set; }

    public DateTime? FinishedAt { get; set; }

    public int Takeovers { get; set; }

    public int Digests { get; set; }

    public int Delivered { get; set; }

    public int Failed { get; set; }

    public int Retried { get; set; }

    /// <summary>Why the run, or its sending, stopped, in plain words.</summary>
    public string? Problem { get; set; }
}
