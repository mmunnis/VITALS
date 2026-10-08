using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Reminders;

/// <summary>A watched date of an active record, as the planner sees it (from <c>ExpiryWatches</c>).</summary>
public sealed record PlannedWatch(Guid RecordId, Guid SystemId, string FieldKey, Guid? ItemId, WatchKind Kind, string Name, DateOnly ExpiresOn);

/// <summary>An active record: its system (itself for a system), its name and its review due date.</summary>
public sealed record PlannedRecord(Guid RecordId, Guid SystemId, string Name, DateOnly NextReviewDue);

/// <summary>An open reminder item and what has gone for it so far.</summary>
public sealed record PlannedItem(
    Guid Id,
    ReminderSubject Subject,
    Guid RecordId,
    string? FieldKey,
    Guid? ItemId,
    DateOnly DueOn,
    int? SentWindow = null,
    int SentCount = 0,
    DateOnly? LastSentOn = null,
    int? AcknowledgedWindow = null,
    DateOnly? QuietUntil = null);

/// <summary>A record's owner or support contact (<c>RecordContacts</c>).</summary>
public sealed record PlannedContact(Guid RecordId, RecordContactRole Role, string? Name, string? Email);

/// <summary>The windows (days before a date, longest first) and how often an overdue review is reminded again.</summary>
public sealed record ReminderRules(IReadOnlyList<int> Windows, int OverdueRepeatDays);

/// <summary>A reminder item to open: a date that has reached its first window, or a review that has gone overdue.</summary>
public sealed record OpenedItem(Guid Id, ReminderSubject Subject, Guid RecordId, Guid SystemId, string? FieldKey, Guid? ItemId, WatchKind? Kind, string Name, DateOnly DueOn);

/// <summary>An open item that closes, why, and (renewed) what its date changed to.</summary>
public sealed record ClosedItem(Guid Id, ReminderClosedReason Reason, DateOnly? ChangedTo = null);

/// <summary>An overdue review whose due date moved but is still past: the item keeps its reminders and takes the new date.</summary>
public sealed record MovedItem(Guid Id, DateOnly DueOn);

/// <summary>Someone a reminder goes to: their address (lower case), name, and whether they are the owner of the record they were found on.</summary>
public sealed record Recipient(string Email, string? Name, RecordContactRole Role, Guid FoundOn);

/// <summary>A reminder that goes today: the item, the window it is for (a date's), which of its reminders it is, and to whom.</summary>
public sealed record DueReminder(Guid ItemId, int? Window, int Ordinal, IReadOnlyList<Recipient> Recipients);

/// <summary>What a run does with the items: which open, which close, which move to a new due date, and which reminders go.</summary>
public sealed record ReminderPlan(IReadOnlyList<OpenedItem> Opened, IReadOnlyList<ClosedItem> Closed, IReadOnlyList<MovedItem> Moved, IReadOnlyList<DueReminder> Due);

/// <summary>When an item's next reminder goes: the window (a date's) and the day; null when none is left to come.</summary>
public sealed record NextReminder(int? Window, DateOnly On);

/// <summary>
/// The reminder planner (sub-project 5 spec 3 "5b"): pure, so every rule is tested without a database or a clock.
/// <list type="bullet">
/// <item><b>Dates:</b> the windows (90, 30 and 7 days unless set otherwise) and the day itself: a date has crossed a
/// window when it is that many days away or fewer, and the day itself once it is today or past. A date is due at the
/// smallest window it has crossed, unless a reminder already went, or someone acknowledged it, at that window or a
/// smaller one: so a date first seen 20 days ahead gets one reminder (30 days), not two, and an acknowledgement quiets it
/// until the next window.</item>
/// <item><b>Reviews:</b> a record whose review date has passed is due at once, then every repeat (7 days unless set
/// otherwise) until it is reviewed; an acknowledgement quiets it for a repeat from the day it was made.</item>
/// <item><b>Items:</b> an item opens the first time its date reaches a window, or its review goes overdue. It closes when
/// its record is archived, its date changes (renewed) or goes (removed), or its review date moves to today or later
/// (rescheduled; a review closes its items itself, as reviewed). A review date that moves but is still past keeps its
/// item, its reminders so far and any quiet days.</item>
/// <item><b>Recipients:</b> the record's owner and its internal support contacts with an address, and for a component its
/// system's too: only those two roles, so never an external contact. Addresses are checked and taken once, ignoring case, the owner first. An item
/// with nobody to send to stays due, so the first person added gets it.</item>
/// </list>
/// </summary>
public static class ReminderPlanner
{
    /// <summary>The windows, longest first, then the day itself (0).</summary>
    public static IReadOnlyList<int> Ladder(IReadOnlyList<int> windows) => [.. windows.Where(w => w > 0).Distinct().OrderDescending(), 0];

    /// <summary>The smallest window a date <paramref name="daysLeft"/> days away has crossed (0 on the day and after), or null before the first.</summary>
    public static int? WindowOf(int daysLeft, IReadOnlyList<int> windows) =>
        Ladder(windows).Where(w => daysLeft <= w).Select(w => (int?)w).LastOrDefault();

    /// <summary>The window after <paramref name="window"/>, or null after the day itself.</summary>
    public static int? NextWindow(int window, IReadOnlyList<int> windows) =>
        Ladder(windows).Where(w => w < window).Select(w => (int?)w).FirstOrDefault();

    /// <summary>The window a date is due at today, or null when it isn't due.</summary>
    public static int? ExpiryDue(int daysLeft, int? sentWindow, int? acknowledgedWindow, IReadOnlyList<int> windows)
    {
        if (WindowOf(daysLeft, windows) is not { } window)
        {
            return null;
        }

        var handled = Handled(sentWindow, acknowledgedWindow);
        return handled is null || window < handled ? window : null;
    }

    /// <summary>Whether an overdue review is due today.</summary>
    public static bool ReviewDue(DateOnly today, DateOnly dueOn, int sentCount, DateOnly? lastSentOn, DateOnly? quietUntil, int repeatDays) =>
        today > dueOn
        && (quietUntil is not { } quiet || today >= quiet)
        && (sentCount == 0 || lastSentOn is not { } last || today >= last.AddDays(repeatDays));

    /// <summary>When a date's next reminder goes (today when it is due), or null when its last has gone.</summary>
    public static NextReminder? ExpiryNext(DateOnly today, DateOnly expiresOn, int? sentWindow, int? acknowledgedWindow, IReadOnlyList<int> windows)
    {
        var daysLeft = expiresOn.DayNumber - today.DayNumber;
        if (ExpiryDue(daysLeft, sentWindow, acknowledgedWindow, windows) is { } due)
        {
            return new NextReminder(due, today);
        }

        var below = Handled(sentWindow, acknowledgedWindow) ?? int.MaxValue;
        if (WindowOf(daysLeft, windows) is { } current)
        {
            below = Math.Min(below, current);
        }

        return Ladder(windows).Where(w => w < below).Select(w => new NextReminder(w, expiresOn.AddDays(-w))).FirstOrDefault();
    }

    /// <summary>When a review's next reminder goes (today when it is due, the day after its due date before then).</summary>
    public static NextReminder ReviewNext(DateOnly today, DateOnly dueOn, int sentCount, DateOnly? lastSentOn, DateOnly? quietUntil, int repeatDays)
    {
        if (ReviewDue(today, dueOn, sentCount, lastSentOn, quietUntil, repeatDays))
        {
            return new NextReminder(null, today);
        }

        var next = dueOn.AddDays(1);
        if (sentCount > 0 && lastSentOn is { } last && last.AddDays(repeatDays) > next)
        {
            next = last.AddDays(repeatDays);
        }

        if (quietUntil is { } quiet && quiet > next)
        {
            next = quiet;
        }

        return new NextReminder(null, next < today ? today : next);
    }

    /// <summary>The smallest window a reminder went at or someone acknowledged at.</summary>
    public static int? Handled(int? sentWindow, int? acknowledgedWindow) =>
        (sentWindow, acknowledgedWindow) switch
        {
            ({ } sent, { } acknowledged) => Math.Min(sent, acknowledged),
            ({ } sent, null) => sent,
            (null, { } acknowledged) => acknowledged,
            _ => null,
        };

    /// <summary>The run's plan for <paramref name="today"/> (a UTC day, as the dashboard's), from the active records, their dates and contacts, and the open items.</summary>
    public static ReminderPlan Plan(
        DateOnly today,
        ReminderRules rules,
        IReadOnlyList<PlannedRecord> records,
        IReadOnlyList<PlannedWatch> watches,
        IReadOnlyList<PlannedContact> contacts,
        IReadOnlyList<PlannedItem> openItems,
        Func<Guid>? newId = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        newId ??= Guid.CreateVersion7;
        var active = records.ToDictionary(r => r.RecordId);
        var opened = new List<OpenedItem>();
        var closed = new List<ClosedItem>();
        var moved = new List<MovedItem>();
        var keep = new List<PlannedItem>();

        // Dates: an open item stays while its date is still there; another date in its place is a renewal.
        var byThing = watches.ToLookup(w => (w.RecordId, w.FieldKey, w.ItemId));
        var matched = new HashSet<PlannedWatch>();
        foreach (var item in openItems.Where(i => i.Subject == ReminderSubject.Expiry))
        {
            if (!active.ContainsKey(item.RecordId))
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Archived));
                continue;
            }

            var dates = byThing[(item.RecordId, item.FieldKey ?? string.Empty, item.ItemId)].ToList();
            if (dates.FirstOrDefault(w => w.ExpiresOn == item.DueOn && !matched.Contains(w)) is { } same)
            {
                matched.Add(same);
                keep.Add(item);
            }
            else if (dates.Count > 0)
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Renewed, dates.Min(w => w.ExpiresOn)));
            }
            else
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Removed));
            }
        }

        foreach (var watch in watches.Where(w => !matched.Contains(w) && active.ContainsKey(w.RecordId)))
        {
            if (WindowOf(watch.ExpiresOn.DayNumber - today.DayNumber, rules.Windows) is null)
            {
                continue;
            }

            var item = new OpenedItem(newId(), ReminderSubject.Expiry, watch.RecordId, watch.SystemId, watch.FieldKey, watch.ItemId, watch.Kind, watch.Name, watch.ExpiresOn);
            opened.Add(item);
            keep.Add(new PlannedItem(item.Id, item.Subject, item.RecordId, item.FieldKey, item.ItemId, item.DueOn));
        }

        // Reviews: an open item stays while its record is overdue on the same due date.
        var openReviews = new HashSet<(Guid, DateOnly)>();
        foreach (var item in openItems.Where(i => i.Subject == ReminderSubject.Review))
        {
            if (!active.TryGetValue(item.RecordId, out var record))
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Archived));
            }
            else if (record.NextReviewDue != item.DueOn && record.NextReviewDue < today && !openReviews.Contains((item.RecordId, record.NextReviewDue)))
            {
                moved.Add(new MovedItem(item.Id, record.NextReviewDue));
                openReviews.Add((item.RecordId, record.NextReviewDue));
                keep.Add(item with { DueOn = record.NextReviewDue });
            }
            else if (record.NextReviewDue != item.DueOn)
            {
                closed.Add(new ClosedItem(item.Id, ReminderClosedReason.Rescheduled));
            }
            else
            {
                openReviews.Add((item.RecordId, item.DueOn));
                keep.Add(item);
            }
        }

        foreach (var record in records.Where(r => r.NextReviewDue < today && !openReviews.Contains((r.RecordId, r.NextReviewDue))))
        {
            var item = new OpenedItem(newId(), ReminderSubject.Review, record.RecordId, record.SystemId, null, null, null, record.Name, record.NextReviewDue);
            opened.Add(item);
            keep.Add(new PlannedItem(item.Id, item.Subject, item.RecordId, null, null, item.DueOn));
        }

        // What goes today, to whom.
        var people = contacts.ToLookup(c => c.RecordId);
        var due = new List<DueReminder>();
        foreach (var item in keep)
        {
            int? window;
            if (item.Subject == ReminderSubject.Expiry)
            {
                window = ExpiryDue(item.DueOn.DayNumber - today.DayNumber, item.SentWindow, item.AcknowledgedWindow, rules.Windows);
                if (window is null)
                {
                    continue;
                }
            }
            else if (ReviewDue(today, item.DueOn, item.SentCount, item.LastSentOn, item.QuietUntil, rules.OverdueRepeatDays))
            {
                window = null;
            }
            else
            {
                continue;
            }

            var record = active[item.RecordId];
            var recipients = Recipients(people, record);
            if (recipients.Count > 0)
            {
                due.Add(new DueReminder(item.Id, window, item.SentCount + 1, recipients));
            }
        }

        return new ReminderPlan(opened, closed, moved, due);
    }

    /// <summary>
    /// Who a record's reminders go to: its owner and internal support contacts with an address, then (a component) its
    /// system's; never an external contact; each address once, ignoring case.
    /// </summary>
    public static IReadOnlyList<Recipient> Recipients(ILookup<Guid, PlannedContact> contacts, PlannedRecord record)
    {
        var recipients = new List<Recipient>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var places = record.SystemId == record.RecordId ? [record.RecordId] : new[] { record.RecordId, record.SystemId };
        foreach (var place in places)
        {
            foreach (var contact in contacts[place].OrderBy(c => c.Role == RecordContactRole.Owner ? 0 : 1))
            {
                if (contact.Role is not (RecordContactRole.Owner or RecordContactRole.Internal) || contact.Email?.Trim().ToLowerInvariant() is not { Length: > 0 } email
                    || email.Length > ColumnLengths.Email || !Validators.IsEmail(email) || !seen.Add(email))
                {
                    continue;
                }

                recipients.Add(new Recipient(email, string.IsNullOrWhiteSpace(contact.Name) ? null : contact.Name.Trim(), contact.Role, place));
            }
        }

        return recipients;
    }
}
