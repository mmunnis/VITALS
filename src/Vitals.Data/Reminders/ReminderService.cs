using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Reminders;

/// <summary>
/// Acknowledging reminders and reading a record's (sub-project 5 spec 3 "5b").
/// <list type="bullet">
/// <item><b>Acknowledging</b> (<see cref="AcknowledgeAsync"/>): an Editor says what was done; the reminder is quiet until
/// its next window (a date's; none after the day itself) or for a repeat (a review), and the note is kept with who and
/// when, and audited. A date or review no reminder was about yet gets its reminder then.</item>
/// <item><b>Closing:</b> a save that changes or removes a date closes its reminder (<see cref="CloseForSaveAsync"/>), and
/// marking a record reviewed closes its review's (<see cref="CloseForReviewAsync"/>), both in the change's own save, by
/// the person who made it; the daily run closes the rest (archived records, review dates that moved).</item>
/// <item><b>Reading</b> (<see cref="ForRecordAsync"/>): a record's reminders with their history, who they go to, and a
/// system's components.</item>
/// </list>
/// An open reminder is acknowledged while its latest acknowledgement's quiet day is still to come (or it has none: quiet
/// until it closes).
/// </summary>
public sealed class ReminderService(VitalsDbContext db, ReminderSettingsService settings, TimeProvider clock, ICurrentUser user)
{
    public const int MaxNoteLength = 500;

    public const string NoteMissingMessage = "Say what was done, or what happens next.";

    private const string RecordMissingMessage = "This system or component does not exist.";

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    /// <summary>Acknowledges a reminder with a note, opening it first when no reminder was about it yet.</summary>
    public async Task<OperationResult<ReminderView>> AcknowledgeAsync(AcknowledgeInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var note = input.Note?.Trim();
        if (string.IsNullOrEmpty(note))
        {
            return OperationResult<ReminderView>.Invalid("note", NoteMissingMessage);
        }

        if (note.Length > MaxNoteLength || note.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
        {
            return OperationResult<ReminderView>.Invalid("note", $"Use at most {MaxNoteLength} characters of plain text.");
        }

        var record = await db.Records.AsNoTracking()
            .Where(r => r.Id == input.RecordId)
            .Select(r => new { r.Id, r.IsArchived, r.Name, r.NextReviewDue, SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id })
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<ReminderView>.NotFound(RecordMissingMessage);
        }

        if (record.IsArchived)
        {
            return OperationResult<ReminderView>.Conflict("This record is archived, so it has no reminders. Restore it first.");
        }

        var values = (await settings.GetAsync(cancellationToken)).Values;
        var today = Today;
        var key = ReminderItemEntity.KeyOf(input.Subject, record.Id, input.Subject == ReminderSubject.Expiry ? input.FieldKey : null, input.Subject == ReminderSubject.Expiry ? input.ItemId : null, input.DueOn);
        for (var attempt = 1; ; attempt++)
        {
            var item = await db.ReminderItems.SingleOrDefaultAsync(i => i.OpenKey == key, cancellationToken);
            if (item is null)
            {
                if (await NewItemAsync(input, record.SystemId, record.Name, record.NextReviewDue, values.Windows, today, cancellationToken) is not { } created)
                {
                    return OperationResult<ReminderView>.Conflict(input.Subject == ReminderSubject.Expiry
                        ? "There is no reminder for this date: it has changed, or is further off than the first reminder window."
                        : "This review isn’t overdue any more, so there is nothing to acknowledge.");
                }

                item = created;
                db.ReminderItems.Add(item);
            }

            int? window = null;
            DateOnly? quietUntil;
            if (item.Subject == ReminderSubject.Expiry)
            {
                window = ReminderPlanner.WindowOf(item.DueOn.DayNumber - today.DayNumber, values.Windows) ?? 0;
                item.AcknowledgedWindow = Math.Min(window.Value, item.AcknowledgedWindow ?? int.MaxValue);
                quietUntil = ReminderPlanner.ExpiryNext(today, item.DueOn, item.SentWindow, item.AcknowledgedWindow, values.Windows)?.On;
            }
            else
            {
                quietUntil = today.AddDays(values.OverdueRepeatDays);
                item.QuietUntil = quietUntil;
            }

            db.ReminderAcknowledgements.Add(new ReminderAcknowledgementEntity
            {
                ReminderId = item.Id,
                RecordId = item.RecordId,
                At = clock.GetUtcNow().UtcDateTime,
                UserId = user.UserId,
                UserName = UserStamp.Name(user),
                Note = note,
                Window = window,
                QuietUntil = quietUntil,
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException) when (attempt == 1)
            {
                // The daily run opened the same reminder meanwhile: acknowledge that one.
                db.ChangeTracker.Clear();
                continue;
            }

            db.ChangeTracker.Clear();
            var view = (await ForRecordAsync(record.Id, cancellationToken)).Value!.Items.Single(i => i.Id == item.Id);
            return OperationResult<ReminderView>.Ok(view);
        }
    }

    /// <summary>A new reminder for a date the record has now (at or past its first window), or for its overdue review; null when there is none.</summary>
    private async Task<ReminderItemEntity?> NewItemAsync(AcknowledgeInput input, Guid systemId, string recordName, DateOnly nextReviewDue, IReadOnlyList<int> windows, DateOnly today, CancellationToken cancellationToken)
    {
        if (input.Subject == ReminderSubject.Review)
        {
            return nextReviewDue == input.DueOn && nextReviewDue < today
                ? NewItem(input.RecordId, systemId, ReminderSubject.Review, null, null, null, recordName, input.DueOn)
                : null;
        }

        var watch = await db.ExpiryWatches.AsNoTracking()
            .Where(w => w.RecordId == input.RecordId && w.FieldKey == input.FieldKey && w.ItemId == input.ItemId && w.ExpiresOn == input.DueOn)
            .FirstOrDefaultAsync(cancellationToken);
        return watch is not null && ReminderPlanner.WindowOf(watch.ExpiresOn.DayNumber - today.DayNumber, windows) is not null
            ? NewItem(input.RecordId, systemId, ReminderSubject.Expiry, watch.FieldKey, watch.ItemId, watch.Kind, watch.Name, watch.ExpiresOn)
            : null;
    }

    private ReminderItemEntity NewItem(Guid recordId, Guid systemId, ReminderSubject subject, string? fieldKey, Guid? itemId, WatchKind? kind, string name, DateOnly dueOn) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        Subject = subject,
        FieldKey = fieldKey,
        ItemId = itemId,
        Kind = kind,
        Name = Text.Truncate(name, ColumnLengths.ExpiryWatchName),
        DueOn = dueOn,
        OpenKey = ReminderItemEntity.KeyOf(subject, recordId, fieldKey, itemId, dueOn),
        OpenedAt = clock.GetUtcNow().UtcDateTime,
    };

    /// <summary>
    /// Closes the open reminders of a record's dates that a save changed (renewed, with the new date) or removed. Called
    /// from the save, so the closing is written with it.
    /// </summary>
    public static async Task CloseForSaveAsync(VitalsDbContext db, Guid recordId, IReadOnlyList<WatchedDate> dates, string by, DateTime at, CancellationToken cancellationToken)
    {
        var open = await db.ReminderItems.Where(i => i.RecordId == recordId && i.Subject == ReminderSubject.Expiry && i.OpenKey != null).ToListAsync(cancellationToken);
        foreach (var item in open)
        {
            var same = dates.Where(d => d.FieldKey == item.FieldKey && d.ValueId == item.ItemId).ToList();
            if (same.Any(d => d.ExpiresOn == item.DueOn))
            {
                continue;
            }

            (item.OpenKey, item.ClosedAt, item.ClosedBy) = (null, at, by);
            (item.ClosedReason, item.ChangedTo) = same.Count > 0 ? (ReminderClosedReason.Renewed, same.Min(d => d.ExpiresOn)) : (ReminderClosedReason.Removed, (DateOnly?)null);
        }
    }

    /// <summary>Closes a record's open review reminder as reviewed. Called from the review, so the closing is written with it.</summary>
    public static async Task CloseForReviewAsync(VitalsDbContext db, Guid recordId, string by, DateTime at, CancellationToken cancellationToken)
    {
        foreach (var item in await db.ReminderItems.Where(i => i.RecordId == recordId && i.Subject == ReminderSubject.Review && i.OpenKey != null).ToListAsync(cancellationToken))
        {
            (item.OpenKey, item.ClosedAt, item.ClosedBy, item.ClosedReason) = (null, at, by, ReminderClosedReason.Reviewed);
        }
    }

    /// <summary>The open reminders of these records, by their open key, with what the dashboard shows of them.</summary>
    public static async Task<Dictionary<string, ReminderMark>> MarksAsync(VitalsDbContext db, IEnumerable<Guid> recordIds, DateOnly today, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        var items = await db.ReminderItems.AsNoTracking().Where(i => ids.Contains(i.RecordId) && i.OpenKey != null).ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();
        var latest = (await db.ReminderAcknowledgements.AsNoTracking().Where(a => itemIds.Contains(a.ReminderId)).ToListAsync(cancellationToken))
            .GroupBy(a => a.ReminderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.At).First());
        return items.ToDictionary(
            i => i.OpenKey!,
            i => new ReminderMark(i.Id, latest.TryGetValue(i.Id, out var a) && a.Quiets(today) ? new ReminderAcknowledgement(a.UserName, a.At, a.Note, a.QuietUntil) : null));
    }

    /// <summary>A record's reminders, with their history and who they go to.</summary>
    public async Task<OperationResult<RecordReminders>> ForRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        var record = await db.Records.AsNoTracking()
            .Where(r => r.Id == recordId)
            .Select(r => new { r.Id, r.IsArchived, r.Name, r.NextReviewDue, SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id })
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<RecordReminders>.NotFound(RecordMissingMessage);
        }

        var values = (await settings.GetAsync(cancellationToken)).Values;
        var today = Today;
        var places = record.SystemId == record.Id ? [record.Id] : new[] { record.Id, record.SystemId };
        var contacts = (await db.RecordContacts.AsNoTracking().Where(c => places.Contains(c.RecordId)).ToListAsync(cancellationToken))
            .OrderBy(c => c.RecordId == record.Id ? 0 : 1)
            .ThenBy(c => c.Position)
            .ToList();
        var recipients = ReminderPlanner.Recipients(
            contacts.Select(c => new PlannedContact(c.RecordId, c.Role, c.Name, c.Email)).ToLookup(c => c.RecordId),
            new PlannedRecord(record.Id, record.SystemId, record.Name, record.NextReviewDue));
        var never = contacts.Where(c => c.Role == RecordContactRole.External).Select(c => new ReminderPerson(c.Name, c.Email, c.Role)).DistinctBy(p => (p.Name, p.Email)).ToList();

        var items = await db.ReminderItems.AsNoTracking().Where(i => i.RecordId == recordId).ToListAsync(cancellationToken);
        var itemIds = items.Select(i => i.Id).ToList();
        var acknowledgements = (await db.ReminderAcknowledgements.AsNoTracking().Where(a => itemIds.Contains(a.ReminderId)).ToListAsync(cancellationToken)).ToLookup(a => a.ReminderId);
        var sent = (await (
                from di in db.ReminderDeliveryItems.AsNoTracking()
                join d in db.ReminderDeliveries.AsNoTracking() on di.DeliveryId equals d.Id
                where itemIds.Contains(di.ReminderId)
                select new { di.ReminderId, di.Window, di.Ordinal, d.RunId, d.CreatedAt, d.Email, d.Name, d.State, d.Attempts, d.LastTriedAt, d.DeliveredAt, d.Problem })
            .ToListAsync(cancellationToken))
            .ToLookup(s => s.ReminderId);

        var views = new List<ReminderView>();
        foreach (var item in items)
        {
            var events = new List<ReminderEvent>();
            events.AddRange(sent[item.Id]
                .GroupBy(s => s.RunId)
                .Select(g => new ReminderEvent(
                    g.Min(s => s.CreatedAt),
                    ReminderEventKind.Sent,
                    g.First().Window,
                    g.First().Ordinal,
                    [.. g.OrderBy(s => s.Email, StringComparer.Ordinal).Select(s => new ReminderDelivery(s.Email, s.Name, s.State, s.Attempts, s.LastTriedAt, s.DeliveredAt, s.Problem))])));
            events.AddRange(acknowledgements[item.Id].Select(a => new ReminderEvent(a.At, ReminderEventKind.Acknowledged, a.Window, By: a.UserName, Note: a.Note, QuietUntil: a.QuietUntil)));
            ReminderClosure? closure = null;
            if (item.OpenKey is null && item.ClosedAt is { } closedAt)
            {
                closure = new ReminderClosure(item.ClosedReason ?? ReminderClosedReason.Removed, closedAt, item.ClosedBy, item.ChangedTo);
                events.Add(new ReminderEvent(closedAt, ReminderEventKind.Closed, By: item.ClosedBy));
            }

            var latest = acknowledgements[item.Id].OrderByDescending(a => a.At).FirstOrDefault();
            var state = closure is not null ? ReminderState.Closed : latest is not null && latest.Quiets(today) ? ReminderState.Acknowledged : ReminderState.Open;
            views.Add(View(item.Id, item.Subject, item.FieldKey, item.ItemId, item.Kind, item.Name, item.DueOn, state, item.SentWindow, item.SentCount, item.LastSentOn, item.AcknowledgedWindow, item.QuietUntil, closure, [.. events.OrderBy(e => e.At)], values, today));
        }

        // Dates and an overdue review that no reminder was about yet, so they can be acknowledged too.
        if (!record.IsArchived)
        {
            var open = items.Where(i => i.OpenKey is not null).Select(i => i.OpenKey!).ToHashSet(StringComparer.Ordinal);
            var watches = await db.ExpiryWatches.AsNoTracking().Where(w => w.RecordId == recordId).ToListAsync(cancellationToken);
            foreach (var watch in watches.Where(w => ReminderPlanner.WindowOf(w.ExpiresOn.DayNumber - today.DayNumber, values.Windows) is not null))
            {
                if (open.Add(ReminderItemEntity.KeyOf(ReminderSubject.Expiry, recordId, watch.FieldKey, watch.ItemId, watch.ExpiresOn)))
                {
                    views.Add(View(null, ReminderSubject.Expiry, watch.FieldKey, watch.ItemId, watch.Kind, watch.Name, watch.ExpiresOn, ReminderState.Open, null, 0, null, null, null, null, [], values, today));
                }
            }

            if (record.NextReviewDue < today && open.Add(ReminderItemEntity.KeyOf(ReminderSubject.Review, recordId, null, null, record.NextReviewDue)))
            {
                views.Add(View(null, ReminderSubject.Review, null, null, null, record.Name, record.NextReviewDue, ReminderState.Open, null, 0, null, null, null, null, [], values, today));
            }
        }

        var components = record.SystemId == record.Id
            ? await db.Records.OfType<ComponentRecord>().AsNoTracking()
                .Where(c => c.SystemId == record.Id && !c.IsArchived)
                .OrderBy(c => c.Name)
                .Select(c => new ComponentReminders(c.Id, c.Name, db.ReminderItems.Count(i => i.RecordId == c.Id && i.OpenKey != null)))
                .ToListAsync(cancellationToken)
            : [];

        return OperationResult<RecordReminders>.Ok(new RecordReminders(
            values.Enabled,
            values.RunAt,
            clock.LocalTimeZone.StandardName,
            values.Windows,
            values.OverdueRepeatDays,
            today,
            [.. recipients.Select(r => new ReminderPerson(r.Name, r.Email, r.Role))],
            never,
            [.. views.OrderBy(v => v.State == ReminderState.Closed ? 1 : 0).ThenBy(v => v.State == ReminderState.Closed ? -(v.Closed!.At.Ticks) : v.DueOn.DayNumber).ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)],
            components));
    }

    private static ReminderView View(
        Guid? id,
        ReminderSubject subject,
        string? fieldKey,
        Guid? itemId,
        WatchKind? kind,
        string name,
        DateOnly dueOn,
        ReminderState state,
        int? sentWindow,
        int sentCount,
        DateOnly? lastSentOn,
        int? acknowledgedWindow,
        DateOnly? quietUntil,
        ReminderClosure? closure,
        IReadOnlyList<ReminderEvent> events,
        ReminderSettingsValues values,
        DateOnly today)
    {
        var days = subject == ReminderSubject.Expiry ? dueOn.DayNumber - today.DayNumber : today.DayNumber - dueOn.DayNumber;
        var window = subject == ReminderSubject.Expiry ? ReminderPlanner.WindowOf(days, values.Windows) : null;
        var next = closure is not null ? null
            : subject == ReminderSubject.Expiry ? ReminderPlanner.ExpiryNext(today, dueOn, sentWindow, acknowledgedWindow, values.Windows)
            : ReminderPlanner.ReviewNext(today, dueOn, sentCount, lastSentOn, quietUntil, values.OverdueRepeatDays);
        return new ReminderView(id, subject, fieldKey, itemId, kind, name, dueOn, days, state, window, next, closure, events);
    }
}
