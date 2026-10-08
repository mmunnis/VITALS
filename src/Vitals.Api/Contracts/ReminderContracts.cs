using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Email;

namespace Vitals.Api.Contracts;

/// <param name="PasswordSet">Whether the relay has a password: the password itself is never returned.</param>
public sealed record ReminderSmtpResponse(string? Host, int Port, SmtpSecurity Security, string? UserName, bool PasswordSet);

/// <summary>A day's run of the reminder job.</summary>
/// <param name="Day">The UTC day of the run's scheduled time.</param>
/// <param name="Server">The server that ran it.</param>
/// <param name="Digests">Digests it recorded; <paramref name="Delivered"/> and <paramref name="Failed"/> count those it tried, its own and earlier ones (<paramref name="Retried"/>).</param>
/// <param name="Problem">Why the run or its sending stopped, in plain words.</param>
public sealed record ReminderRunResponse(DateOnly Day, DateTime StartedAt, DateTime? FinishedAt, string Server, ReminderRunState State, int Digests, int Delivered, int Failed, int Retried, string? Problem)
{
    public static ReminderRunResponse From(ReminderRunSummary run) => new(run.Day, run.StartedAt, run.FinishedAt, run.Server, run.State, run.Digests, run.Delivered, run.Failed, run.Retried, run.Problem);
}

/// <param name="NextRunAt">When the next run goes (now, when today's is due); null while reminders are off.</param>
/// <param name="Waiting">Digests waiting to be tried again; <paramref name="FirstWaiting"/> is the oldest one's address.</param>
public sealed record ReminderStatusResponse(ReminderRunResponse? LastRun, DateTimeOffset? NextRunAt, int Waiting, string? FirstWaiting, int FirstWaitingAttempts, int DigestsLast30Days, int PeopleLast30Days, int AcknowledgedLast30Days)
{
    public static ReminderStatusResponse From(ReminderStatus status) =>
        new(status.LastRun is { } run ? ReminderRunResponse.From(run) : null, status.NextRunAt, status.Waiting, status.FirstWaiting, status.FirstWaitingAttempts, status.Digests30, status.People30, status.Acknowledged30);
}

/// <summary>The Reminders settings (sub-project 5 spec 3 "5b") with their version, and how reminders stand.</summary>
/// <param name="RunAt">The daily run time, HH:mm, in the server's time zone (<paramref name="TimeZone"/>).</param>
/// <param name="Windows">Days before a date a reminder goes, longest first; one also goes on the day itself.</param>
/// <param name="Configured">The settings the server's configuration sets (Reminders:*): read-only here. Names as the request's: enabled, smtp.host, smtp.port, smtp.security, smtp.userName, smtp.password, senderName, senderAddress, publicBaseUrl, runAt, windows, overdueRepeatDays.</param>
/// <param name="ConfigurationProblems">Configured values that break the rules and were ignored.</param>
/// <param name="YourEmail">The signed-in Administrator's address, where a test email goes; null when the account has none.</param>
public sealed record ReminderSettingsResponse(
    bool Enabled,
    ReminderSmtpResponse Smtp,
    string SenderName,
    string? SenderAddress,
    string? PublicBaseUrl,
    string RunAt,
    string TimeZone,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays,
    IReadOnlyList<string> Configured,
    IReadOnlyList<string> ConfigurationProblems,
    string? YourEmail,
    ReminderStatusResponse Status,
    long Version)
{
    public static ReminderSettingsResponse From(ReminderSettingsSnapshot snapshot, ReminderStatus status, string timeZone, string? yourEmail)
    {
        var v = snapshot.Values;
        return new(
            v.Enabled,
            new ReminderSmtpResponse(v.SmtpHost, v.SmtpPort, v.SmtpSecurity, v.SmtpUserName, snapshot.PasswordSet),
            v.SenderName,
            v.SenderAddress,
            v.PublicBaseUrl,
            v.RunAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            timeZone,
            v.Windows,
            v.OverdueRepeatDays,
            snapshot.Configured,
            snapshot.ConfigurationProblems,
            yourEmail,
            ReminderStatusResponse.From(status),
            snapshot.Version);
    }
}

/// <summary>The relay. Errors are keyed smtp.host, smtp.port, smtp.security, smtp.userName and smtp.password.</summary>
public sealed record ReminderSmtpRequest
{
    public string? Host { get; init; }

    public required int Port { get; init; }

    public required SmtpSecurity Security { get; init; }

    /// <summary>Optional; signing in needs STARTTLS or TLS.</summary>
    public string? UserName { get; init; }

    /// <summary>Null keeps the saved password; empty removes it; anything else replaces it. A changed relay needs it again.</summary>
    public string? Password { get; init; }
}

/// <summary>
/// The whole Reminders settings page: what PUT settings/reminders saves (with <see cref="ExpectedVersion"/>, the version
/// read), and what POST settings/reminders/test tries (saved or not). Settings the configuration sets are ignored.
/// </summary>
public sealed record ReminderSettingsRequest
{
    public required bool Enabled { get; init; }

    public required ReminderSmtpRequest Smtp { get; init; }

    public string? SenderName { get; init; }

    public string? SenderAddress { get; init; }

    /// <summary>The address people use to reach VITALS: every link in an email starts with it. http or https, nothing after the path.</summary>
    public string? PublicBaseUrl { get; init; }

    /// <summary>HH:mm, in the server's time zone.</summary>
    public string? RunAt { get; init; }

    /// <summary>Days before a date, longest first, each from 1 to 365.</summary>
    public IReadOnlyList<int>? Windows { get; init; }

    /// <summary>1 to 90.</summary>
    public required int OverdueRepeatDays { get; init; }

    /// <summary>Required to save; a test leaves it out.</summary>
    public long? ExpectedVersion { get; init; }

    public ReminderSettingsInput ToInput() =>
        new(Enabled, Smtp.Host, Smtp.Port, Smtp.Security, Smtp.UserName, Smtp.Password, SenderName, SenderAddress, PublicBaseUrl, RunAt, Windows, OverdueRepeatDays);
}

/// <param name="Title">What happened ("Couldn’t reach smtp-relay.example.org on port 587").</param>
/// <param name="Advice">What to check.</param>
/// <param name="Technical">What the relay or the network said.</param>
public sealed record TestEmailProblem(EmailProblemKind Kind, string Title, string Advice, string Technical);

/// <summary>How a test email went: delivered to <see cref="To"/> (the relay accepted it), or the problem in plain words.</summary>
public sealed record TestEmailResponse(bool Delivered, string To, TestEmailProblem? Problem);

/// <summary>
/// A reminder email as a run would send it: its subject, HTML part and plain-text part. <see cref="IsExample"/>: nothing
/// would go to the Administrator now, so it is a made-up example.
/// </summary>
public sealed record ReminderPreviewResponse(string Subject, string Html, string Text, bool IsExample)
{
    public static ReminderPreviewResponse From(ReminderPreview preview) => new(preview.Email.Subject, preview.Email.Html, preview.Email.Text, preview.IsExample);
}

/// <summary>Who acknowledged a reminder, when, what they wrote, and the day it is quiet until (null: until it closes).</summary>
public sealed record ReminderAcknowledgementResponse(string By, DateTime At, string Note, DateOnly? QuietUntil)
{
    public static ReminderAcknowledgementResponse? From(ReminderAcknowledgement? acknowledgement) =>
        acknowledgement is null ? null : new(acknowledgement.By, acknowledgement.At, acknowledgement.Note, acknowledgement.QuietUntil);
}

/// <summary>A dashboard row's open reminder: its id, and the acknowledgement that quiets it (null while it is open).</summary>
public sealed record DashboardReminder(Guid Id, ReminderAcknowledgementResponse? Acknowledgement)
{
    public static DashboardReminder? From(ReminderMark? mark) => mark is null ? null : new(mark.Id, ReminderAcknowledgementResponse.From(mark.Acknowledgement));
}

/// <summary>A reminder's next one: the window (a date's, in days; 0 is the day itself) and the day it goes.</summary>
public sealed record NextReminderResponse(int? Window, DateOnly On);

/// <param name="State">delivered, failed (tried again at the next run), gaveUp, unconfirmed (a server stopped while sending; not sent again), withdrawn, pending or sending.</param>
/// <param name="Problem">The last failure, kept after a later try delivered it.</param>
public sealed record ReminderDeliveryResponse(string Email, string? Name, ReminderDeliveryState State, int Attempts, DateTime? LastTriedAt, DateTime? DeliveredAt, string? Problem);

/// <param name="Window">A reminder's or an acknowledgement's window (days; 0 is the day itself).</param>
/// <param name="Ordinal">Which of the item's reminders it was (1 for the first).</param>
/// <param name="QuietUntil">An acknowledgement's quiet day; null: until it closes.</param>
public sealed record ReminderEventResponse(DateTime At, ReminderEventKind Kind, int? Window, int? Ordinal, IReadOnlyList<ReminderDeliveryResponse> Deliveries, string? By, string? Note, DateOnly? QuietUntil);

/// <param name="By">The person whose change closed it; null when the daily run did.</param>
public sealed record ReminderClosureResponse(ReminderClosedReason Reason, DateTime At, string? By, DateOnly? ChangedTo);

/// <summary>A reminder on a record: a date (certificate, secret or watched date) or an overdue review.</summary>
/// <param name="Id">Null for one no reminder was about yet: acknowledging it opens it.</param>
/// <param name="Days">Days until the date (negative once passed); for a review, days overdue.</param>
/// <param name="Window">The window a date is in now (days; 0 is the day itself and after).</param>
/// <param name="Next">When the next reminder goes; null once its last has gone, or it closed.</param>
public sealed record ReminderResponse(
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
    NextReminderResponse? Next,
    ReminderClosureResponse? Closed,
    IReadOnlyList<ReminderEventResponse> Events)
{
    public static ReminderResponse From(ReminderView view) => new(
        view.Id,
        view.Subject,
        view.FieldKey,
        view.ItemId,
        view.Kind,
        view.Name,
        view.DueOn,
        view.Days,
        view.State,
        view.Window,
        view.Next is { } next ? new NextReminderResponse(next.Window, next.On) : null,
        view.Closed is { } closed ? new ReminderClosureResponse(closed.Reason, closed.At, closed.By, closed.ChangedTo) : null,
        [.. view.Events.Select(e => new ReminderEventResponse(
            e.At,
            e.Kind,
            e.Window,
            e.Ordinal,
            [.. (e.Deliveries ?? []).Select(d => new ReminderDeliveryResponse(d.Email, d.Name, d.State, d.Attempts, d.LastTriedAt, d.DeliveredAt, d.Problem))],
            e.By,
            e.Note,
            e.QuietUntil))]);
}

public sealed record ReminderPersonResponse(string? Name, string? Email, RecordContactRole Role);

/// <param name="Open">How many of the component's reminders are open.</param>
public sealed record ComponentRemindersResponse(Guid Id, string Name, int Open);

/// <summary>A record's reminders (sub-project 5 spec 3 "5b").</summary>
/// <param name="RunAt">HH:mm, in the server's time zone (<paramref name="TimeZone"/>).</param>
/// <param name="Today">The UTC day days are counted from.</param>
/// <param name="Recipients">Its owner and internal support contacts with an address (a component's system's too).</param>
/// <param name="NeverEmailed">Its external contacts: they never get reminders.</param>
/// <param name="Items">Open and acknowledged reminders, soonest first, then closed ones, most recent first.</param>
/// <param name="Components">A system's components, each with its open reminders: components keep their own.</param>
public sealed record RecordRemindersResponse(
    bool Enabled,
    string RunAt,
    string TimeZone,
    IReadOnlyList<int> Windows,
    int OverdueRepeatDays,
    DateOnly Today,
    IReadOnlyList<ReminderPersonResponse> Recipients,
    IReadOnlyList<ReminderPersonResponse> NeverEmailed,
    IReadOnlyList<ReminderResponse> Items,
    IReadOnlyList<ComponentRemindersResponse> Components)
{
    public static RecordRemindersResponse From(RecordReminders r) => new(
        r.Enabled,
        r.RunAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
        r.TimeZone,
        r.Windows,
        r.OverdueRepeatDays,
        r.Today,
        [.. r.Recipients.Select(p => new ReminderPersonResponse(p.Name, p.Email, p.Role))],
        [.. r.NeverEmailed.Select(p => new ReminderPersonResponse(p.Name, p.Email, p.Role))],
        [.. r.Items.Select(ReminderResponse.From)],
        [.. r.Components.Select(c => new ComponentRemindersResponse(c.Id, c.Name, c.Open))]);
}

/// <summary>
/// Acknowledges a reminder: the record, and the reminder's subject as GET records/{id}/reminders or GET dashboard gives
/// it (a date's fieldKey, itemId and dueOn; a review's dueOn), with a note saying what was done.
/// </summary>
public sealed record AcknowledgeReminderRequest
{
    public required Guid RecordId { get; init; }

    public required ReminderSubject Subject { get; init; }

    public string? FieldKey { get; init; }

    public Guid? ItemId { get; init; }

    public required DateOnly DueOn { get; init; }

    /// <summary>Required, at most 500 characters.</summary>
    public string? Note { get; init; }

    public AcknowledgeInput ToInput() => new(RecordId, Subject, FieldKey, ItemId, DueOn, Note);
}

/// <param name="Window">A digest's window for this item (days; 0 is the day itself).</param>
/// <param name="Ordinal">Which of the item's reminders it was.</param>
public sealed record ReminderLogItemResponse(Guid ReminderId, Guid RecordId, RecordKind RecordKind, string RecordName, Guid SystemId, string SystemName, ReminderSubject Subject, WatchKind? Kind, string Name, DateOnly DueOn, int? Window, int? Ordinal);

/// <summary>A line of the Reminders log: a digest to one person, an acknowledgement, or a reminder that closed.</summary>
/// <param name="WillRetry">A digest not delivered yet that the next run tries again.</param>
public sealed record ReminderLogEntryResponse(
    DateTime At,
    ReminderLogKind Kind,
    IReadOnlyList<ReminderLogItemResponse> Items,
    string? Email,
    string? Name,
    ReminderDeliveryState? DeliveryState,
    int Attempts,
    string? Problem,
    bool WillRetry,
    string? By,
    string? Note,
    DateOnly? QuietUntil,
    ReminderClosedReason? Reason,
    DateOnly? ChangedTo)
{
    public static ReminderLogEntryResponse From(ReminderLogEntry e) => new(
        e.At,
        e.Kind,
        [.. e.Items.Select(i => new ReminderLogItemResponse(i.ReminderId, i.RecordId, i.RecordKind, i.RecordName, i.SystemId, i.SystemName, i.Subject, i.Kind, i.Name, i.DueOn, i.Window, i.Ordinal))],
        e.Email,
        e.Name,
        e.DeliveryState,
        e.Attempts,
        e.Problem,
        e.WillRetry,
        e.By,
        e.Note,
        e.QuietUntil,
        e.Reason,
        e.ChangedTo);
}

/// <summary>A page of the Reminders log, newest first, and the runs of the days it covers.</summary>
public sealed record ReminderLogResponse(IReadOnlyList<ReminderLogEntryResponse> Entries, int Total, int Page, int PageSize, IReadOnlyList<ReminderRunResponse> Runs)
{
    public static ReminderLogResponse From(ReminderLogPage page) =>
        new([.. page.Entries.Select(ReminderLogEntryResponse.From)], page.Total, page.Page, page.PageSize, [.. page.Runs.Select(ReminderRunResponse.From)]);
}
