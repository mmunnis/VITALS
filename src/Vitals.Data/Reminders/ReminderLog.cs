using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Reminders;

/// <summary>What the log is narrowed to: digests delivered or not, acknowledgements, or reminders that closed.</summary>
public enum ReminderLogState
{
    Delivered,
    NotDelivered,
    Acknowledged,
    Closed,
}

/// <summary>A line of the log: a digest to one person, an acknowledgement, or a reminder that closed.</summary>
public enum ReminderLogKind
{
    Digest,
    Acknowledged,
    Closed,
}

/// <summary>
/// The Reminders log's filters (sub-project 5 spec 3 "5b"): text in a record's (or its system's) name, text in a
/// recipient's address or a person's name, the state, how many days back (7, 30, 90 or 365), and the page.
/// </summary>
public sealed record ReminderLogQuery(string? Record = null, string? Person = null, ReminderLogState? State = null, int Days = 7, int Page = 1, int PageSize = 25)
{
    public static IReadOnlyList<int> DayChoices { get; } = [7, 30, 90, 365];

    public const int MaxPageSize = 100;
}

/// <summary>A reminder in a log line: its record and system, what it is about, and (a digest's) which window or which reminder it was.</summary>
public sealed record ReminderLogItem(Guid ReminderId, Guid RecordId, RecordKind RecordKind, string RecordName, Guid SystemId, string SystemName, ReminderSubject Subject, WatchKind? Kind, string Name, DateOnly DueOn, int? Window, int? Ordinal);

/// <summary>
/// A line of the log, newest first: a digest (to whom, how it went, its tries, the problem, and the run it is tried again
/// at when it will be), an acknowledgement (who, the note, quiet until when) or a closing (who, why, the new date).
/// </summary>
public sealed record ReminderLogEntry(
    DateTime At,
    ReminderLogKind Kind,
    IReadOnlyList<ReminderLogItem> Items,
    Guid? RunId = null,
    string? Email = null,
    string? Name = null,
    ReminderDeliveryState? DeliveryState = null,
    int Attempts = 0,
    string? Problem = null,
    bool WillRetry = false,
    string? By = null,
    string? Note = null,
    DateOnly? QuietUntil = null,
    ReminderClosedReason? Reason = null,
    DateOnly? ChangedTo = null);

/// <summary>A day's run, as the log's day headings and the settings page show it.</summary>
public sealed record ReminderRunSummary(Guid Id, DateOnly Day, DateTime StartedAt, DateTime? FinishedAt, string Server, ReminderRunState State, int Digests, int Delivered, int Failed, int Retried, string? Problem);

/// <summary>A page of the log, and the runs of the days it covers.</summary>
public sealed record ReminderLogPage(IReadOnlyList<ReminderLogEntry> Entries, int Total, int Page, int PageSize, IReadOnlyList<ReminderRunSummary> Runs);

/// <summary>
/// How reminders stand, for the settings page: the last run, when the next goes (null while they are off), the digests
/// waiting to be tried again (and the first of them), and the last 30 days' digests, people and acknowledgements.
/// </summary>
public sealed record ReminderStatus(ReminderRunSummary? LastRun, DateTimeOffset? NextRunAt, int Waiting, string? FirstWaiting, int FirstWaitingAttempts, int Digests30, int People30, int Acknowledged30);

/// <summary>The Reminders log and the reminders' status (sub-project 5 spec 3 "5b"), for Administrators.</summary>
public sealed class ReminderLog(VitalsDbContext db, ReminderSettingsService settings, TimeProvider clock)
{
    public async Task<OperationResult<ReminderLogPage>> GetAsync(ReminderLogQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (!ReminderLogQuery.DayChoices.Contains(query.Days))
        {
            errors.Add(new FieldError("days", "Choose 7, 30, 90 or 365 days."));
        }

        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > ReminderLogQuery.MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {ReminderLogQuery.MaxPageSize}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<ReminderLogPage>.Invalid(errors);
        }

        var since = clock.GetUtcNow().UtcDateTime.AddDays(-query.Days);
        var entries = new List<ReminderLogEntry>();
        if (query.State is null or ReminderLogState.Delivered or ReminderLogState.NotDelivered)
        {
            var deliveries = await db.ReminderDeliveries.AsNoTracking()
                .Where(d => d.CreatedAt >= since)
                .Select(d => new { d.Id, d.RunId, d.CreatedAt, d.Email, d.Name, d.State, d.Attempts, d.Problem })
                .ToListAsync(cancellationToken);
            var ids = deliveries.Select(d => d.Id).ToList();
            var links = await db.ReminderDeliveryItems.AsNoTracking().Where(i => ids.Contains(i.DeliveryId)).Select(i => new ItemLink(i.DeliveryId, i.ReminderId, i.Window, i.Ordinal)).ToListAsync(cancellationToken);
            var items = await ItemsAsync(links, cancellationToken);
            entries.AddRange(deliveries.Select(d => new ReminderLogEntry(
                d.CreatedAt,
                ReminderLogKind.Digest,
                items[d.Id].ToList(),
                d.RunId,
                d.Email,
                d.Name,
                d.State,
                d.Attempts,
                d.Problem,
                d.State is ReminderDeliveryState.Failed or ReminderDeliveryState.Pending)));
        }

        if (query.State is null or ReminderLogState.Acknowledged)
        {
            var acknowledgements = await db.ReminderAcknowledgements.AsNoTracking().Where(a => a.At >= since).ToListAsync(cancellationToken);
            var items = await ItemsAsync([.. acknowledgements.Select(a => new ItemLink(a.Id, a.ReminderId, a.Window, null))], cancellationToken);
            entries.AddRange(acknowledgements.Select(a => new ReminderLogEntry(a.At, ReminderLogKind.Acknowledged, items[a.Id].ToList(), By: a.UserName, Note: a.Note, QuietUntil: a.QuietUntil)));
        }

        if (query.State is null or ReminderLogState.Closed)
        {
            var closed = await db.ReminderItems.AsNoTracking().Where(i => i.OpenKey == null && i.ClosedAt >= since).ToListAsync(cancellationToken);
            var items = await ItemsAsync([.. closed.Select(i => new ItemLink(i.Id, i.Id, null, null))], cancellationToken);
            entries.AddRange(closed.Select(i => new ReminderLogEntry(i.ClosedAt!.Value, ReminderLogKind.Closed, items[i.Id].ToList(), By: i.ClosedBy, Reason: i.ClosedReason, ChangedTo: i.ChangedTo)));
        }

        var filtered = entries
            .Where(e => query.State switch
            {
                ReminderLogState.Delivered => e.DeliveryState == ReminderDeliveryState.Delivered,
                ReminderLogState.NotDelivered => e.Kind == ReminderLogKind.Digest && e.DeliveryState != ReminderDeliveryState.Delivered && (e.DeliveryState != ReminderDeliveryState.Pending || e.Problem is not null),
                _ => true,
            })
            .Where(e => string.IsNullOrWhiteSpace(query.Record) || e.Items.Any(i => Has(i.RecordName, query.Record) || Has(i.SystemName, query.Record) || Has(i.Name, query.Record)))
            .Where(e => string.IsNullOrWhiteSpace(query.Person) || Has(e.Email, query.Person) || Has(e.Name, query.Person) || Has(e.By, query.Person))
            .OrderByDescending(e => e.At)
            .ThenBy(e => e.Email, StringComparer.Ordinal)
            .ToList();
        var page = filtered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        var sinceDay = DateOnly.FromDateTime(since).AddDays(-1);
        var runs = await db.ReminderRuns.AsNoTracking().Where(r => r.Day >= sinceDay).OrderByDescending(r => r.Day).ToListAsync(cancellationToken);
        return OperationResult<ReminderLogPage>.Ok(new ReminderLogPage(page, filtered.Count, query.Page, query.PageSize, [.. runs.Select(Summary)]));
    }

    /// <summary>How reminders stand now.</summary>
    public async Task<ReminderStatus> StatusAsync(CancellationToken cancellationToken = default)
    {
        var values = (await settings.GetAsync(cancellationToken)).Values;
        var now = clock.GetUtcNow();
        var last = await db.ReminderRuns.AsNoTracking().OrderByDescending(r => r.Day).FirstOrDefaultAsync(cancellationToken);
        DateTimeOffset? next = null;
        if (values.Enabled)
        {
            var passed = ReminderSchedule.Passed(now, clock.LocalTimeZone, values.RunAt);
            next = passed is { } today && last?.Day != ReminderSchedule.DayOf(today) ? now : ReminderSchedule.Next(now, clock.LocalTimeZone, values.RunAt);
        }

        var waiting = await db.ReminderDeliveries.AsNoTracking()
            .Where(d => d.State == ReminderDeliveryState.Failed || (d.State == ReminderDeliveryState.Pending && d.Problem != null))
            .OrderBy(d => d.CreatedAt)
            .Select(d => new { d.Email, d.Attempts })
            .ToListAsync(cancellationToken);
        var since = now.UtcDateTime.AddDays(-30);
        var digests = await db.ReminderDeliveries.AsNoTracking().Where(d => d.CreatedAt >= since).Select(d => d.Email).ToListAsync(cancellationToken);
        var acknowledged = await db.ReminderAcknowledgements.CountAsync(a => a.At >= since, cancellationToken);
        return new ReminderStatus(
            last is null ? null : Summary(last),
            next,
            waiting.Count,
            waiting.FirstOrDefault()?.Email,
            waiting.FirstOrDefault()?.Attempts ?? 0,
            digests.Count,
            digests.Distinct(StringComparer.Ordinal).Count(),
            acknowledged);
    }

    private static ReminderRunSummary Summary(ReminderRunEntity r) => new(r.Id, r.Day, r.StartedAt, r.FinishedAt, r.Server, r.State, r.Digests, r.Delivered, r.Failed, r.Retried, r.Problem);

    private static bool Has(string? text, string query) => text?.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Each line's reminders, with their records' and systems' names.</summary>
    private async Task<ILookup<Guid, ReminderLogItem>> ItemsAsync(IReadOnlyList<ItemLink> list, CancellationToken cancellationToken)
    {
        var reminderIds = list.Select(l => l.ReminderId).Distinct().ToList();
        var reminders = await db.ReminderItems.AsNoTracking().Where(i => reminderIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, cancellationToken);
        var recordIds = reminders.Values.SelectMany(i => new[] { i.RecordId, i.SystemId }).Distinct().ToList();
        var records = await db.Records.AsNoTracking()
            .Where(r => recordIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Name, IsSystem = r is SystemRecord })
            .ToDictionaryAsync(r => r.Id, cancellationToken);
        return list
            .Where(l => reminders.ContainsKey(l.ReminderId))
            .Select(l =>
            {
                var item = reminders[l.ReminderId];
                var record = records[item.RecordId];
                return (l.Line, Item: new ReminderLogItem(item.Id, item.RecordId, record.IsSystem ? RecordKind.System : RecordKind.Component, record.Name, item.SystemId, records[item.SystemId].Name, item.Subject, item.Kind, item.Name, item.DueOn, l.Window, l.Ordinal));
            })
            .OrderBy(x => x.Item.SystemName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Item.RecordKind)
            .ThenBy(x => x.Item.RecordName, StringComparer.OrdinalIgnoreCase)
            .ToLookup(x => x.Line, x => x.Item);
    }

    private sealed record ItemLink(Guid Line, Guid ReminderId, int? Window, int? Ordinal);
}
