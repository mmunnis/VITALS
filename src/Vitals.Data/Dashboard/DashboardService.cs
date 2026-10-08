using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;

namespace Vitals.Data.Dashboard;

/// <summary>
/// The dashboard's four panels (sub-project 5 spec 3 "5a"), each paged on its own, for everyone who can read. Archived
/// records are left out of every panel. Days are counted from today's UTC date, as review dates are.
/// <list type="bullet">
/// <item><b>Expiring soon:</b> <c>ExpiryWatches</c> that expire within 90 days or have expired, soonest first, read and
/// paged in the database.</item>
/// <item><b>Needs review:</b> records past their review date (<c>NextReviewDue</c> before today), most overdue first,
/// then, with a threshold, records not reviewed (or, never reviewed, added) that many days ago or more, oldest first.</item>
/// <item><b>Incomplete:</b> records with required fields left empty (<c>MissingFields</c>), systems without an owner
/// email, and systems with no knowledge entries on themselves or their active components, most gaps first.</item>
/// <item><b>Recently updated by you:</b> the records the signed-in person changed (the audit log; exports, reveals and
/// acknowledgements aren't changes), the latest first, each with what that change was.</item>
/// </list>
/// An expiring row and an overdue review carry their open reminder, and the acknowledgement that quiets it (sub-project 5b).
/// <b>Only mine</b> narrows the first three to records whose owner or internal support contact has the account's email
/// (ignoring case, through <c>RecordContacts</c>); a component counts its system's people too. An account without an
/// email gets everything, and the result says so.
/// </summary>
public sealed class DashboardService(VitalsDbContext db, ReviewScheduleService reviewSchedule, TimeProvider clock, ICurrentUser user)
{
    public const int ExpiringWithinDays = 90;
    public const int CriticalWithinDays = 7;
    public const int WarningWithinDays = 30;

    public async Task<OperationResult<DashboardResult>> GetAsync(DashboardQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        CheckPage("expiring", query.Expiring, errors);
        CheckPage("review", query.Review, errors);
        CheckPage("incomplete", query.Incomplete, errors);
        CheckPage("recent", query.Recent, errors);
        if (query.ReviewThresholdDays is < 0 or > DashboardQuery.MaxReviewThresholdDays)
        {
            errors.Add(new FieldError("reviewThresholdDays", $"Use a number of days from 0 (off) to {DashboardQuery.MaxReviewThresholdDays:N0}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<DashboardResult>.Invalid(errors);
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var email = await EmailAsync(cancellationToken);
        var mine = query.Mine && email is not null ? await MineAsync(email, cancellationToken) : null;
        var records = new RecordCache(db);

        return OperationResult<DashboardResult>.Ok(new DashboardResult(
            today,
            mine is not null,
            email,
            await SystemsAsync(mine, cancellationToken),
            await ExpiringAsync(today, mine, query.Expiring, records, cancellationToken),
            await ReviewAsync(today, query.ReviewThresholdDays ?? 0, mine, query.Review, records, cancellationToken),
            await IncompleteAsync(mine, query.Incomplete, records, cancellationToken),
            await RecentAsync(query.Recent, records, cancellationToken)));
    }

    /// <summary>How soon a date that is <paramref name="daysLeft"/> days away is (negative: past).</summary>
    public static ExpirySeverity SeverityOf(int daysLeft) => daysLeft switch
    {
        <= CriticalWithinDays => ExpirySeverity.Critical,
        <= WarningWithinDays => ExpirySeverity.Warning,
        _ => ExpirySeverity.Upcoming,
    };

    private static void CheckPage(string panel, DashboardPage page, List<FieldError> errors)
    {
        if (page.Page < 1)
        {
            errors.Add(new FieldError($"{panel}Page", "Use a page number of 1 or more."));
        }

        if (page.PageSize is < 1 or > DashboardQuery.MaxPageSize)
        {
            errors.Add(new FieldError($"{panel}PageSize", $"Use a page size from 1 to {DashboardQuery.MaxPageSize}."));
        }
    }

    private static int Skip(DashboardPage page) => (int)Math.Min((long)(page.Page - 1) * page.PageSize, int.MaxValue);

    /// <summary>The signed-in account's email, trimmed and in lower case, or null.</summary>
    private async Task<string?> EmailAsync(CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
        {
            return null;
        }

        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
    }

    /// <summary>The active records whose owner or internal support contact has <paramref name="email"/>, and their systems.</summary>
    private async Task<Mine> MineAsync(string email, CancellationToken cancellationToken)
    {
        var rows = await (
                from c in db.RecordContacts.AsNoTracking()
                join r in db.Records on c.RecordId equals r.Id
                where !r.IsArchived && c.Email == email && c.Role != RecordContactRole.External
                select new { c.RecordId, c.SystemId })
            .Distinct()
            .ToListAsync(cancellationToken);
        return new Mine([.. rows.Select(r => r.RecordId).Distinct()], [.. rows.Select(r => r.SystemId).Distinct()]);
    }

    /// <summary>The active systems in view: with Only mine, those the person owns or supports, or one of whose components.</summary>
    private async Task<int> SystemsAsync(Mine? mine, CancellationToken cancellationToken)
    {
        var systems = db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => !s.IsArchived);
        if (mine is not null)
        {
            var ids = mine.SystemIds;
            systems = systems.Where(s => ids.Contains(s.Id));
        }

        return await systems.CountAsync(cancellationToken);
    }

    private async Task<DashboardPanel<ExpiringRow>> ExpiringAsync(DateOnly today, Mine? mine, DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        var horizon = today.AddDays(ExpiringWithinDays);
        var watches =
            from w in db.ExpiryWatches.AsNoTracking()
            join r in db.Records on w.RecordId equals r.Id
            where !r.IsArchived && w.ExpiresOn <= horizon
            select w;
        if (mine is not null)
        {
            var ids = mine.RecordIds;
            watches = watches.Where(w => ids.Contains(w.RecordId) || ids.Contains(w.SystemId));
        }

        var total = await watches.CountAsync(cancellationToken);
        var rows = await watches
            .OrderBy(w => w.ExpiresOn)
            .ThenBy(w => w.Name)
            .ThenBy(w => w.Id)
            .Skip(Skip(page))
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);
        await records.LoadAsync(rows.Select(w => w.RecordId), cancellationToken);
        var contacts = await InternalContactsAsync(rows.SelectMany(w => new[] { w.RecordId, w.SystemId }), cancellationToken);
        var reminders = await ReminderService.MarksAsync(db, rows.Select(w => w.RecordId), today, cancellationToken);

        var items = rows.Select(w =>
        {
            var daysLeft = w.ExpiresOn.DayNumber - today.DayNumber;
            var (owner, contact) = People(records.Get(w.RecordId), records.Get(w.SystemId), contacts);
            var reminder = reminders.GetValueOrDefault(ReminderItemEntity.KeyOf(ReminderSubject.Expiry, w.RecordId, w.FieldKey, w.ItemId, w.ExpiresOn));
            return new ExpiringRow(records.Describe(w.RecordId), w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn, daysLeft, SeverityOf(daysLeft), owner, contact, reminder);
        });
        return new DashboardPanel<ExpiringRow>([.. items], total, page.Page, page.PageSize);
    }

    private async Task<DashboardPanel<ReviewRow>> ReviewAsync(DateOnly today, int threshold, Mine? mine, DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        var active = db.Records.AsNoTracking().Where(r => !r.IsArchived);
        if (mine is not null)
        {
            var ids = mine.RecordIds;
            active = active.Where(r => ids.Contains(r.Id) || (r is ComponentRecord && ids.Contains(((ComponentRecord)r).SystemId)));
        }

        // Not reviewed in `threshold` days or more: the day it counts from is on or before today - threshold.
        var candidates = threshold > 0
            ? active.Where(r => r.NextReviewDue < today || (r.LastReviewedAt ?? r.CreatedAt) < today.AddDays(1 - threshold).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
            : active.Where(r => r.NextReviewDue < today);
        var rows = await candidates
            .Select(r => new
            {
                r.Id,
                SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                r.Name,
                r.NextReviewDue,
                r.LastReviewedAt,
                r.CreatedAt,
            })
            .ToListAsync(cancellationToken);
        var ordered = rows
            .OrderBy(r => r.NextReviewDue < today ? 0 : 1)
            .ThenBy(r => r.NextReviewDue < today ? r.NextReviewDue.DayNumber : 0)
            .ThenBy(r => DateOnly.FromDateTime(r.LastReviewedAt ?? r.CreatedAt))
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id)
            .ToList();
        var shown = ordered.Skip(Skip(page)).Take(page.PageSize).ToList();
        await records.LoadAsync(shown.Select(r => r.Id), cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var reminders = await ReminderService.MarksAsync(db, shown.Where(r => r.NextReviewDue < today).Select(r => r.Id), today, cancellationToken);

        var items = shown.Select(r =>
        {
            var record = records.Describe(r.Id);
            var from = DateOnly.FromDateTime(r.LastReviewedAt ?? r.CreatedAt);
            var overdue = r.NextReviewDue < today;
            return new ReviewRow(
                record,
                People(records.Get(r.Id), records.Get(r.SystemId), null).Owner,
                r.LastReviewedAt,
                from,
                today.DayNumber - from.DayNumber,
                cycles.ForClass(record.ClassCode) ?? cycles.DefaultCycleDays,
                r.NextReviewDue,
                overdue ? today.DayNumber - r.NextReviewDue.DayNumber : null,
                overdue ? null : r.NextReviewDue.DayNumber - today.DayNumber,
                overdue ? reminders.GetValueOrDefault(ReminderItemEntity.KeyOf(ReminderSubject.Review, r.Id, null, null, r.NextReviewDue)) : null);
        });
        return new DashboardPanel<ReviewRow>([.. items], ordered.Count, page.Page, page.PageSize);
    }

    private async Task<DashboardPanel<IncompleteRow>> IncompleteAsync(Mine? mine, DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        var active = await db.Records
            .AsNoTracking()
            .Where(r => !r.IsArchived)
            .Select(r => new
            {
                r.Id,
                IsSystem = r is SystemRecord,
                SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                r.Name,
                r.OwnerEmail,
            })
            .ToListAsync(cancellationToken);
        var missing = await (
                from m in db.MissingFields.AsNoTracking()
                join r in db.Records on m.RecordId equals r.Id
                where !r.IsArchived
                group m by m.RecordId into g
                select new { RecordId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(m => m.RecordId, m => m.Count, cancellationToken);
        var withEntries = (await (
                from k in db.KnowledgeEntries.AsNoTracking()
                join r in db.Records on k.RecordId equals r.Id
                where !r.IsArchived
                select r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

        var ordered = active
            .Where(r => mine is null || mine.Includes(r.Id, r.SystemId))
            .Select(r => new
            {
                r.Id,
                r.Name,
                Required = missing.GetValueOrDefault(r.Id),
                OwnerEmail = r.IsSystem && string.IsNullOrWhiteSpace(r.OwnerEmail),
                Knowledge = r.IsSystem && !withEntries.Contains(r.Id),
            })
            .Select(r => new { r.Id, r.Name, r.Required, r.OwnerEmail, r.Knowledge, Gaps = r.Required + (r.OwnerEmail ? 1 : 0) + (r.Knowledge ? 1 : 0) })
            .Where(r => r.Gaps > 0)
            .OrderByDescending(r => r.Gaps)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id)
            .ToList();
        var shown = ordered.Skip(Skip(page)).Take(page.PageSize).ToList();
        var shownIds = shown.Select(r => r.Id).ToList();
        await records.LoadAsync(shownIds, cancellationToken);
        var fields = (await db.MissingFields
                .AsNoTracking()
                .Where(m => shownIds.Contains(m.RecordId))
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.RecordId);

        var items = shown.Select(r => new IncompleteRow(
            records.Describe(r.Id),
            [
                .. fields[r.Id].OrderBy(m => m.Position).Select(m => new Gap(GapKind.Required, m.FieldKey, m.Label)),
                .. r.OwnerEmail ? [new Gap(GapKind.OwnerEmail)] : Array.Empty<Gap>(),
                .. r.Knowledge ? [new Gap(GapKind.Knowledge)] : Array.Empty<Gap>(),
            ]));
        return new DashboardPanel<IncompleteRow>([.. items], ordered.Count, page.Page, page.PageSize);
    }

    private async Task<DashboardPanel<RecentRow>> RecentAsync(DashboardPage page, RecordCache records, CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
        {
            return new DashboardPanel<RecentRow>([], 0, page.Page, page.PageSize);
        }

        var latest =
            from e in db.AuditEvents.AsNoTracking()
            where e.UserId == userId && e.RecordId != null && e.Action != AuditAction.Export && e.Action != AuditAction.Reveal
                && e.EntityType != Audit.AuditEntityTypes.ReminderAcknowledgement
            group e by e.RecordId into g
            select new { RecordId = g.Key, At = g.Max(e => e.At) };
        var changed =
            from l in latest
            join r in db.Records on l.RecordId equals (Guid?)r.Id
            where !r.IsArchived
            select new { RecordId = r.Id, l.At };
        var total = await changed.CountAsync(cancellationToken);
        var shown = await changed
            .OrderByDescending(c => c.At)
            .ThenBy(c => c.RecordId)
            .Skip(Skip(page))
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);
        if (shown.Count == 0)
        {
            return new DashboardPanel<RecentRow>([], total, page.Page, page.PageSize);
        }

        var ids = shown.Select(c => (Guid?)c.RecordId).ToList();
        var oldest = shown.Min(c => c.At);
        var events = (await db.AuditEvents
                .AsNoTracking()
                .Where(e => e.UserId == userId && ids.Contains(e.RecordId) && e.At >= oldest)
                .ToListAsync(cancellationToken))
            .ToLookup(e => (e.RecordId!.Value, e.At));
        await records.LoadAsync(shown.Select(c => c.RecordId), cancellationToken);
        var layouts = await LayoutsAsync(shown.Select(c => c.RecordId), cancellationToken);
        var entryIds = events.SelectMany(g => g).Where(e => e.EntityType == Audit.AuditEntityTypes.KnowledgeEntry && Guid.TryParse(e.EntityId, out _)).Select(e => Guid.Parse(e.EntityId)).ToList();
        var numbers = await db.KnowledgeEntries.AsNoTracking().Where(k => entryIds.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => k.Number, cancellationToken);

        var items = shown.Select(c => new RecentRow(
            records.Describe(c.RecordId),
            c.At,
            DashboardChanges.Describe([.. events[(c.RecordId, c.At)]], layouts.GetValueOrDefault(c.RecordId), numbers)));
        return new DashboardPanel<RecentRow>([.. items], total, page.Page, page.PageSize);
    }

    /// <summary>Each record's layout, so a change to its fields can be told by their sections' titles; none for a record that can't be read.</summary>
    private async Task<Dictionary<Guid, EffectiveLayout>> LayoutsAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        var documents = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.TemplateId, r.TemplateVersion, r.Document })
            .ToListAsync(cancellationToken);
        var definitions = new Dictionary<(Guid, int), string?>();
        foreach (var (templateId, version) in documents.Select(d => (d.TemplateId, d.TemplateVersion)).Distinct())
        {
            definitions[(templateId, version)] = await db.TemplateVersions
                .AsNoTracking()
                .Where(v => v.TemplateId == templateId && v.Version == version)
                .Select(v => v.Definition)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var layouts = new Dictionary<Guid, EffectiveLayout>();
        foreach (var d in documents)
        {
            try
            {
                if (definitions[(d.TemplateId, d.TemplateVersion)] is { } definition)
                {
                    layouts[d.Id] = EffectiveLayout.Build(TemplateDefinitionJson.Deserialize(definition), RecordDocument.FromJson(d.Document));
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Said without its sections' titles.
            }
        }

        return layouts;
    }

    /// <summary>The internal support contacts of these records, in each list's order.</summary>
    private async Task<ILookup<Guid, RecordContactEntity>> InternalContactsAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        return (await db.RecordContacts
                .AsNoTracking()
                .Where(c => ids.Contains(c.RecordId) && c.Role == RecordContactRole.Internal)
                .ToListAsync(cancellationToken))
            .OrderBy(c => c.Position)
            .ToLookup(c => c.RecordId);
    }

    /// <summary>
    /// Who to contact about a record: its owner (name, or email when it has no name) and its first internal support
    /// contact who isn't the owner. A component without its own takes its system's.
    /// </summary>
    private static (string? Owner, string? Contact) People(RecordCache.Row record, RecordCache.Row system, ILookup<Guid, RecordContactEntity>? contacts)
    {
        var owner = OwnerOf(record) is { } own ? (own, record) : OwnerOf(system) is { } inherited ? (inherited, system) : (null, record);
        if (contacts is null)
        {
            return (owner.Item1, null);
        }

        var list = contacts[record.Id].Any() ? contacts[record.Id] : contacts[system.Id];
        var contact = list.FirstOrDefault(c => !IsOwner(c, owner.Item2));
        return (owner.Item1, contact?.Name ?? contact?.Email);
    }

    private static string? OwnerOf(RecordCache.Row record) =>
        !string.IsNullOrWhiteSpace(record.OwnerName) ? record.OwnerName.Trim() : !string.IsNullOrWhiteSpace(record.OwnerEmail) ? record.OwnerEmail.Trim() : null;

    private static bool IsOwner(RecordContactEntity contact, RecordCache.Row owner) =>
        (contact.Email is not null && string.Equals(contact.Email, owner.OwnerEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
        || (contact.Name is not null && string.Equals(contact.Name, owner.OwnerName?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The records the person owns or supports (<see cref="RecordIds"/>) and those records' systems (<see cref="SystemIds"/>).
    /// A record is theirs when it is one of them, or a component of one.
    /// </summary>
    private sealed class Mine(List<Guid> recordIds, List<Guid> systemIds)
    {
        private readonly HashSet<Guid> _records = [.. recordIds];

        public List<Guid> RecordIds { get; } = recordIds;

        public List<Guid> SystemIds { get; } = systemIds;

        public bool Includes(Guid recordId, Guid systemId) => _records.Contains(recordId) || _records.Contains(systemId);
    }

    /// <summary>The records the rows of one dashboard name, with their systems, read once.</summary>
    private sealed class RecordCache(VitalsDbContext db)
    {
        private readonly Dictionary<Guid, Row> _rows = [];

        public async Task LoadAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
        {
            await ReadAsync(recordIds, cancellationToken);
            await ReadAsync(_rows.Values.Select(r => r.SystemId), cancellationToken);
        }

        public Row Get(Guid id) => _rows[id];

        public DashboardRecord Describe(Guid id)
        {
            var row = _rows[id];
            var system = _rows[row.SystemId];
            return new DashboardRecord(row.Id, row.IsSystem ? RecordKind.System : RecordKind.Component, row.Name, system.Id, system.Name, system.ClassCode);
        }

        private async Task ReadAsync(IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
        {
            var wanted = recordIds.Where(id => !_rows.ContainsKey(id)).Distinct().ToList();
            if (wanted.Count == 0)
            {
                return;
            }

            var rows = await db.Records
                .AsNoTracking()
                .Where(r => wanted.Contains(r.Id))
                .Select(r => new Row(
                    r.Id,
                    r is SystemRecord,
                    r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                    r.Name,
                    r is SystemRecord ? ((SystemRecord)r).ClassCode : null,
                    r.OwnerName,
                    r.OwnerEmail))
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                _rows[row.Id] = row;
            }
        }

        public sealed record Row(Guid Id, bool IsSystem, Guid SystemId, string Name, string? ClassCode, string? OwnerName, string? OwnerEmail);
    }
}
