using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Email;

namespace Vitals.Data.Reminders;

/// <summary>What a run did: its state, the digests it recorded, delivered and failed, the earlier ones it tried again, and why it stopped.</summary>
public sealed record ReminderRunResult(ReminderRunState State, int Digests, int Delivered, int Failed, int Retried, string? Problem);

/// <summary>A reminder email as a run would render it, and whether it is a made-up example (nothing would go to the person).</summary>
public sealed record ReminderPreview(RenderedEmail Email, bool IsExample);

/// <summary>
/// A day's reminder run (sub-project 5 spec 3 "5b"), on whichever server claims it (<see cref="ClaimAsync"/>: the day's
/// row in <c>ReminderRuns</c> is unique, and a run whose lease ran out is taken over). <see cref="RunAsync"/>:
/// <list type="number">
/// <item>recomputes every review date (the design log's backstop);</item>
/// <item>plans (<see cref="ReminderPlanner"/>) from the active records, their dates, contacts and open items, then records
/// everything in one transaction that first renews the lease: the items it opens and closes, each due reminder's window
/// as sent, and one digest a person (<c>ReminderDeliveries</c>, Pending, with its message) before anything is sent, so a
/// run that stops part way never sends a digest twice;</item>
/// <item>sends: a digest is marked Sending before it goes and Delivered or Failed after; Failed ones (and Pending ones a
/// relay problem held back) are tried again at the next runs, up to <see cref="MaxAttempts"/> tries, as the message they
/// were (unless everything in them has closed or been acknowledged since: withdrawn), and a person's digest that hasn't
/// gone when a new one is recorded for them goes into the new one; a digest left Sending by a server that stopped is
/// Unconfirmed and never sent again;</item>
/// <item>removes digests and runs older than <see cref="KeptFor"/>; acknowledgements and items stay with their records.</item>
/// </list>
/// Days for windows and reviews are UTC days, as the dashboard's; a digest is dated with the server's local day. The run's
/// own day (<see cref="ReminderRunEntity.Day"/>) is the UTC day of its scheduled time, which the job works out.
/// </summary>
public sealed class ReminderRunner(
    VitalsDbContext db,
    ReminderSettingsService settings,
    ReviewScheduleService reviewSchedule,
    ExportThemeService theme,
    IEmailSender sender,
    TimeProvider clock,
    ILogger<ReminderRunner> logger)
{
    /// <summary>How long a run's lease lasts unless it is renewed (every phase and every digest renews it).</summary>
    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(5);

    /// <summary>Digests and runs are kept this long (the log's "Kept for a year").</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(365);

    /// <summary>A digest is tried at most this many times, at one run each.</summary>
    public const int MaxAttempts = 3;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Today in the server's time zone: the day a digest is dated.</summary>
    private DateOnly LocalToday => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), clock.LocalTimeZone).DateTime);

    /// <summary>
    /// Claims <paramref name="day"/>'s run for <paramref name="owner"/>: a new run, or one whose lease ran out (taken
    /// over). Null when the day's run is held by another server or already done.
    /// </summary>
    public async Task<ReminderRunEntity?> ClaimAsync(DateOnly day, string owner, string server, CancellationToken cancellationToken = default)
    {
        var now = Now;
        var existing = await db.ReminderRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Day == day, cancellationToken);
        if (existing is null)
        {
            var run = new ReminderRunEntity { Day = day, State = ReminderRunState.Running, Owner = owner, Server = server, StartedAt = now, LeaseUntil = now + LeaseLength };
            db.ReminderRuns.Add(run);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                db.Entry(run).State = EntityState.Detached;
                return run;
            }
            catch (DbUpdateException)
            {
                // Another server claimed the day first.
                db.ChangeTracker.Clear();
                return null;
            }
        }

        if (existing.State != ReminderRunState.Running || existing.LeaseUntil > now)
        {
            return null;
        }

        var taken = await db.ReminderRuns
            .Where(r => r.Id == existing.Id && r.Owner == existing.Owner && r.State == ReminderRunState.Running && r.LeaseUntil <= now)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.Owner, owner).SetProperty(r => r.Server, server).SetProperty(r => r.LeaseUntil, now + LeaseLength).SetProperty(r => r.Takeovers, r => r.Takeovers + 1),
                cancellationToken);
        if (taken == 0)
        {
            return null;
        }

        logger.LogWarning("The reminder run for {Day} was taken over from {Server}, whose lease ran out.", day, existing.Server);
        return await db.ReminderRuns.AsNoTracking().SingleAsync(r => r.Id == existing.Id, cancellationToken);
    }

    /// <summary>Runs a claimed run to its end. Never throws but for the caller's cancellation: a failure is the run's state and problem, and is logged.</summary>
    public async Task<ReminderRunResult> RunAsync(ReminderRunEntity run, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        var counts = new Counts();
        try
        {
            if (!await RenewAsync(run, cancellationToken))
            {
                return Lost(run, counts);
            }

            await reviewSchedule.RecomputeAllAsync("the daily reminder run", cancellationToken);
            db.ChangeTracker.Clear();

            if (!await RecordAsync(run, counts, cancellationToken))
            {
                return Lost(run, counts);
            }

            var problem = await SendAsync(run, counts, cancellationToken);
            if (problem is LostLease)
            {
                return Lost(run, counts);
            }

            await TidyAsync(cancellationToken);
            return await FinishAsync(run, ReminderRunState.Finished, counts, problem, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            logger.LogError(ex, "The reminder run for {Day} failed.", run.Day);
            return await FinishAsync(run, ReminderRunState.Failed, counts, "The run stopped on an error; the server’s log has the details. Nothing recorded is lost, and digests not yet sent go at the next run.", CancellationToken.None);
        }
    }

    /// <summary>Plans and records the run, retrying once when someone opened an item meanwhile. False when the lease was lost.</summary>
    private async Task<bool> RecordAsync(ReminderRunEntity run, Counts counts, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await RecordOnceAsync(run, counts, cancellationToken);
            }
            catch (DbUpdateException) when (attempt == 1)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>
    /// What a run plans from and what it plans: the settings in force, the active records, the open items (tracked for a
    /// run, which changes them; not for a preview), and the plan.
    /// </summary>
    private async Task<Planned> PlanAsync(DateOnly today, bool tracked, CancellationToken cancellationToken)
    {
        var values = (await settings.GetAsync(cancellationToken)).Values;
        var rules = new ReminderRules(values.Windows, values.OverdueRepeatDays);
        var records = await db.Records.AsNoTracking()
            .Where(r => !r.IsArchived)
            .Select(r => new RecordFacts(
                r.Id,
                r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id,
                r is ComponentRecord,
                r.Name,
                r.NextReviewDue,
                r.LastReviewedAt,
                r.LastReviewedBy,
                r.CreatedAt,
                r is SystemRecord ? ((SystemRecord)r).ClassCode : null))
            .ToListAsync(cancellationToken);
        var active = records.Select(r => r.Id).ToHashSet();
        var watches = (await db.ExpiryWatches.AsNoTracking().ToListAsync(cancellationToken))
            .Where(w => active.Contains(w.RecordId))
            .Select(w => new PlannedWatch(w.RecordId, w.SystemId, w.FieldKey, w.ItemId, w.Kind, w.Name, w.ExpiresOn))
            .ToList();
        var contacts = (await db.RecordContacts.AsNoTracking().OrderBy(c => c.RecordId).ThenBy(c => c.Position).ToListAsync(cancellationToken))
            .Where(c => active.Contains(c.RecordId))
            .Select(c => new PlannedContact(c.RecordId, c.Role, c.Name, c.Email))
            .ToList();
        var openItems = db.ReminderItems.Where(i => i.OpenKey != null);
        var open = await (tracked ? openItems : openItems.AsNoTracking()).ToListAsync(cancellationToken);
        var plan = ReminderPlanner.Plan(
            today,
            rules,
            [.. records.Select(r => new PlannedRecord(r.Id, r.SystemId, r.Name, r.NextReviewDue))],
            watches,
            contacts,
            [.. open.Select(i => new PlannedItem(i.Id, i.Subject, i.RecordId, i.FieldKey, i.ItemId, i.DueOn, i.SentWindow, i.SentCount, i.LastSentOn, i.AcknowledgedWindow, i.QuietUntil))]);
        return new Planned(values, rules, records, open, plan);
    }

    private async Task<bool> RecordOnceAsync(ReminderRunEntity run, Counts counts, CancellationToken cancellationToken)
    {
        counts.Digests = 0;
        var now = Now;
        var today = DateOnly.FromDateTime(now);
        var (values, rules, records, open, plan) = await PlanAsync(today, tracked: true, cancellationToken);

        var items = open.ToDictionary(i => i.Id);
        foreach (var closed in plan.Closed)
        {
            var item = items[closed.Id];
            (item.OpenKey, item.ClosedAt, item.ClosedReason, item.ChangedTo) = (null, now, closed.Reason, closed.ChangedTo);
        }

        // A moved review takes its new key only while it is still open: a review recorded meanwhile has closed it.
        var moves = new List<(Guid Id, string OldKey, string NewKey)>();
        foreach (var moved in plan.Moved)
        {
            var item = items[moved.Id];
            moves.Add((item.Id, item.OpenKey!, ReminderItemEntity.KeyOf(item.Subject, item.RecordId, item.FieldKey, item.ItemId, moved.DueOn)));
            item.DueOn = moved.DueOn;
        }

        foreach (var opened in plan.Opened)
        {
            var item = NewItem(opened, now);
            db.ReminderItems.Add(item);
            items[item.Id] = item;
        }

        foreach (var due in plan.Due)
        {
            var item = items[due.ItemId];
            item.SentWindow = due.Window is { } window ? Math.Min(window, item.SentWindow ?? int.MaxValue) : item.SentWindow;
            item.SentCount++;
            item.LastSentOn = today;
        }

        var byId = records.ToDictionary(r => r.Id);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var organization = (await theme.GetAsync(cancellationToken)).Theme.OrganizationName;
        var baseUrl = values.PublicBaseUrl ?? string.Empty;
        var people = plan.Due.SelectMany(d => d.Recipients.Select(r => (Due: d, Recipient: r))).GroupBy(x => x.Recipient.Email, StringComparer.Ordinal).ToList();

        // A person's earlier digest that hasn't gone yet (the relay was away, or refused it) goes into today's: its
        // reminders still open and not quieted join today's, and it is withdrawn, so nobody gets a pile of old digests.
        var held = await HeldAsync([.. people.Select(p => p.Key)], plan, today, cancellationToken);
        var heldIds = held.Ids;
        foreach (var person in people)
        {
            var dues = held.Join(person);
            var digest = Digest(LocalToday, today, person.Select(x => x.Recipient.Name).FirstOrDefault(n => n is not null), organization, baseUrl, values.OverdueRepeatDays, rules, cycles, dues, person.Select(x => x.Recipient).ToList(), items, byId);
            var message = DigestRenderer.Render(digest);
            var delivery = new ReminderDeliveryEntity
            {
                RunId = run.Id,
                Email = person.Key,
                Name = person.Select(x => x.Recipient.Name).FirstOrDefault(n => n is not null) is { } name ? Text.Truncate(name, ColumnLengths.Name) : null,
                State = ReminderDeliveryState.Pending,
                CreatedAt = now,
                Subject = Text.Truncate(message.Subject, ColumnLengths.ShortDescription),
                TextBody = message.Text,
                HtmlBody = message.Html,
            };
            db.ReminderDeliveries.Add(delivery);
            db.ReminderDeliveryItems.AddRange(dues.Select(d => new ReminderDeliveryItemEntity { DeliveryId = delivery.Id, ReminderId = d.ItemId, Window = d.Window, Ordinal = d.Ordinal }));
            counts.Digests++;
        }

        // The lease is renewed in the same transaction: a server that took the run over meanwhile makes this record nothing.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var until = Now + LeaseLength;
        var digests = counts.Digests;
        if (await db.ReminderRuns
            .Where(r => r.Id == run.Id && r.Owner == run.Owner && r.State == ReminderRunState.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LeaseUntil, until).SetProperty(r => r.Digests, r => r.Digests + digests), cancellationToken) != 1)
        {
            db.ChangeTracker.Clear();
            counts.Digests = 0;
            return false;
        }

        foreach (var (id, oldKey, newKey) in moves)
        {
            await db.ReminderItems.Where(i => i.Id == id && i.OpenKey == oldKey).ExecuteUpdateAsync(s => s.SetProperty(i => i.OpenKey, newKey), cancellationToken);
        }

        if (heldIds.Count > 0)
        {
            await db.ReminderDeliveries
                .Where(d => heldIds.Contains(d.Id) && (d.State == ReminderDeliveryState.Pending || d.State == ReminderDeliveryState.Failed))
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Withdrawn).SetProperty(d => d.Problem, MergedMessage), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        logger.LogInformation(
            "The reminder run for {Day} opened {Opened} items, closed {Closed} and recorded {Digests} digests for {Reminders} reminders.",
            run.Day,
            plan.Opened.Count,
            plan.Closed.Count,
            counts.Digests,
            plan.Due.Count);
        return true;
    }

    /// <summary>
    /// The digest a run now would send to <paramref name="email"/>, as it would render it (Reminder settings' "See what a
    /// reminder email looks like"), from the data as it stands; or, when nothing would go to that address (or there is no
    /// address), an example made up in the settings in force (<see cref="ReminderPreview.IsExample"/>). Its links start
    /// with the public address, or <see cref="PreviewBaseUrl"/> until one is set. Changes nothing, sends nothing and
    /// connects to no relay; whether reminders are on doesn't matter. Review dates are taken as saved (a run first
    /// recomputes them). An item a run would open has no id yet, so its Acknowledge link names one made up for the preview.
    /// </summary>
    public async Task<ReminderPreview> PreviewAsync(string? email, string? name, CancellationToken cancellationToken = default)
    {
        var now = Now;
        var today = DateOnly.FromDateTime(now);
        var (values, rules, records, open, plan) = await PlanAsync(today, tracked: false, cancellationToken);
        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        var organization = (await theme.GetAsync(cancellationToken)).Theme.OrganizationName;
        var baseUrl = values.PublicBaseUrl ?? PreviewBaseUrl;
        var address = email?.Trim().ToLowerInvariant();
        var person = plan.Due
            .SelectMany(d => d.Recipients.Where(r => r.Email == address).Select(r => (Due: d, Recipient: r)))
            .GroupBy(x => x.Recipient.Email, StringComparer.Ordinal)
            .SingleOrDefault();
        if (person is null)
        {
            return new ReminderPreview(DigestRenderer.Render(Example(LocalToday, today, GreetingName(name), organization, baseUrl, rules, cycles)), IsExample: true);
        }

        var items = open.ToDictionary(i => i.Id);
        foreach (var moved in plan.Moved)
        {
            items[moved.Id].DueOn = moved.DueOn;
        }

        foreach (var opened in plan.Opened)
        {
            items[opened.Id] = NewItem(opened, now);
        }

        var held = await HeldAsync([person.Key], plan, today, cancellationToken);
        var digest = Digest(LocalToday, today, person.Select(x => x.Recipient.Name).FirstOrDefault(n => n is not null), organization, baseUrl, values.OverdueRepeatDays, rules, cycles, held.Join(person), person.Select(x => x.Recipient).ToList(), items, records.ToDictionary(r => r.Id));
        return new ReminderPreview(DigestRenderer.Render(digest), IsExample: false);
    }

    /// <summary>
    /// The preview's example: an internal support contact on Harbor HR and Permit Portal (the approved sample's), with a
    /// certificate at the smallest window, a component's secret at the largest and an overdue review, in the windows,
    /// repeat and review cycle in force.
    /// </summary>
    private static Digest Example(DateOnly day, DateOnly today, string? firstName, string? organization, string baseUrl, ReminderRules rules, ReviewCycles cycles)
    {
        var ladder = rules.Windows.Where(w => w > 0).OrderDescending().ToList();
        var (soon, far) = (ladder[^1], ladder[0]);
        DigestExpiry Expiry(DigestExpiryKind kind, string name, int window)
        {
            var next = ReminderPlanner.NextWindow(window, rules.Windows);
            return new DigestExpiry(kind, name, today.AddDays(window), window, window, next, next is { } n ? today.AddDays(window - n) : null);
        }

        static Guid Id(int n) => new($"00000000-0000-4000-8000-{n:D12}");
        var cycle = cycles.DefaultCycleDays;
        var due = today.AddDays(-9);
        return new Digest(
            day,
            firstName,
            organization,
            baseUrl,
            [
                new DigestSystem("Harbor HR", null, [
                    new DigestItem(Id(1), Id(11), "Harbor HR", false, Expiry: Expiry(DigestExpiryKind.Certificate, "harbor.riverton.example (TLS)", soon)),
                    new DigestItem(Id(2), Id(12), "Payroll export feed", true, Expiry: Expiry(DigestExpiryKind.Secret, "svc_harbor_sftp", far)),
                ]),
                new DigestSystem("Permit Portal", null, [
                    new DigestItem(Id(3), Id(13), "Permit Portal", false, Review: new DigestReview(due, 9, due.AddDays(-cycle), "Jordan Castillo", due.AddDays(-cycle - 30), null, cycle, false, rules.OverdueRepeatDays)),
                ]),
            ],
            [],
            ["Harbor HR", "Permit Portal"]);
    }

    /// <summary>Where a preview's links start until the public address is set (reminders can't be turned on without it).</summary>
    public const string PreviewBaseUrl = "https://vitals.example.org";

    private static ReminderItemEntity NewItem(OpenedItem opened, DateTime now) => new()
    {
        Id = opened.Id,
        RecordId = opened.RecordId,
        SystemId = opened.SystemId,
        Subject = opened.Subject,
        FieldKey = opened.FieldKey,
        ItemId = opened.ItemId,
        Kind = opened.Kind,
        Name = Text.Truncate(opened.Name, ColumnLengths.ExpiryWatchName),
        DueOn = opened.DueOn,
        OpenKey = ReminderItemEntity.KeyOf(opened.Subject, opened.RecordId, opened.FieldKey, opened.ItemId, opened.DueOn),
        OpenedAt = now,
    };

    /// <summary>These addresses' digests that haven't gone yet (Pending or Failed), and which of their reminders are still live.</summary>
    private async Task<HeldDigests> HeldAsync(IReadOnlyList<string> emails, ReminderPlan plan, DateOnly today, CancellationToken cancellationToken)
    {
        var held = (await db.ReminderDeliveries.AsNoTracking()
            .Where(d => (d.State == ReminderDeliveryState.Pending || d.State == ReminderDeliveryState.Failed) && emails.Contains(d.Email))
            .Select(d => new { d.Id, d.Email })
            .ToListAsync(cancellationToken))
            .Select(d => (d.Id, d.Email))
            .ToList();
        var ids = held.Select(d => d.Id).ToList();
        var items = (await db.ReminderDeliveryItems.AsNoTracking().Where(i => ids.Contains(i.DeliveryId)).ToListAsync(cancellationToken)).ToLookup(i => i.DeliveryId);
        var live = await LiveAsync(items.SelectMany(g => g).Select(i => i.ReminderId), today, cancellationToken);
        return new HeldDigests(ids, held, items, live, plan.Closed.Select(c => c.Id).ToHashSet());
    }

    /// <summary>A person's earlier digests that haven't gone yet, and which of their reminders are still live and open after the plan.</summary>
    private sealed record HeldDigests(List<Guid> Ids, List<(Guid Id, string Email)> Deliveries, ILookup<Guid, ReminderDeliveryItemEntity> Items, HashSet<Guid> Live, HashSet<Guid> ClosedNow)
    {
        /// <summary>The person's reminders due today, with those of their held digests still live and not already among them.</summary>
        public List<DueReminder> Join(IGrouping<string, (DueReminder Due, Recipient Recipient)> person)
        {
            var dues = person.Select(x => x.Due).ToList();
            foreach (var earlier in Deliveries.Where(d => d.Email == person.Key).SelectMany(d => Items[d.Id]))
            {
                if (Live.Contains(earlier.ReminderId) && !ClosedNow.Contains(earlier.ReminderId) && dues.All(d => d.ItemId != earlier.ReminderId))
                {
                    dues.Add(new DueReminder(earlier.ReminderId, earlier.Window, earlier.Ordinal, [person.First().Recipient]));
                }
            }

            return dues;
        }
    }

    private sealed record Planned(ReminderSettingsValues Values, ReminderRules Rules, List<RecordFacts> Records, List<ReminderItemEntity> Open, ReminderPlan Plan);

    /// <summary>The digest one person gets: their items by system (each system's own first, then its components), and why.</summary>
    private static Digest Digest(
        DateOnly day,
        DateOnly today,
        string? name,
        string? organization,
        string baseUrl,
        int repeatDays,
        ReminderRules rules,
        ReviewCycles cycles,
        IReadOnlyList<DueReminder> dues,
        IReadOnlyList<Recipient> roles,
        IReadOnlyDictionary<Guid, ReminderItemEntity> items,
        IReadOnlyDictionary<Guid, RecordFacts> records)
    {
        var systems = dues
            .Select(d => (Due: d, Item: items[d.ItemId], Record: records[items[d.ItemId].RecordId]))
            .GroupBy(x => records.ContainsKey(x.Record.SystemId) ? x.Record.SystemId : x.Record.Id)
            .Select(g => (System: records[g.Key], Items: g.OrderBy(x => x.Record.IsComponent).ThenBy(x => x.Record.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Item.DueOn).ToList()))
            .OrderBy(g => g.System.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new DigestSystem(g.System.Name, g.System.ClassCode, [.. g.Items.Select(x => Item(today, x.Due, x.Item, x.Record, g.System, repeatDays, rules, cycles))]))
            .ToList();
        string Where(Guid id) => records[id].Name;
        return new Digest(
            day,
            GreetingName(name),
            organization,
            baseUrl,
            systems,
            [.. roles.Where(r => r.Role == RecordContactRole.Owner).Select(r => Where(r.FoundOn)).Distinct()],
            [.. roles.Where(r => r.Role == RecordContactRole.Internal).Select(r => Where(r.FoundOn)).Distinct()]);
    }

    private static DigestItem Item(DateOnly today, DueReminder due, ReminderItemEntity item, RecordFacts record, RecordFacts system, int repeatDays, ReminderRules rules, ReviewCycles cycles)
    {
        if (item.Subject == ReminderSubject.Review)
        {
            var own = cycles.ForClass(system.ClassCode);
            return new DigestItem(item.Id, record.Id, record.Name, record.IsComponent, Review: new DigestReview(
                item.DueOn,
                today.DayNumber - item.DueOn.DayNumber,
                record.LastReviewedAt is { } last ? DateOnly.FromDateTime(last) : null,
                record.LastReviewedBy,
                DateOnly.FromDateTime(record.CreatedAt),
                system.ClassCode,
                own ?? cycles.DefaultCycleDays,
                own is not null,
                repeatDays));
        }

        var window = due.Window ?? 0;
        var next = ReminderPlanner.NextWindow(window, rules.Windows);
        var daysLeft = item.DueOn.DayNumber - today.DayNumber;
        var kind = item.Kind switch
        {
            WatchKind.Certificate => DigestExpiryKind.Certificate,
            WatchKind.Secret => DigestExpiryKind.Secret,
            _ => DigestExpiryKind.Date,
        };
        return new DigestItem(item.Id, record.Id, record.Name, record.IsComponent, Expiry: new DigestExpiry(
            kind,
            item.Name,
            item.DueOn,
            daysLeft,
            window,
            daysLeft > 0 ? next : null,
            daysLeft > 0 && next is { } n ? item.DueOn.AddDays(-n) : null));
    }

    /// <summary>"Marcus" for "Marcus Lee"; a team or desk keeps its whole name ("HRIS Team").</summary>
    internal static string? GreetingName(string? name)
    {
        var words = name?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        if (words.Length == 0)
        {
            return null;
        }

        string[] groups = ["team", "desk", "group", "support", "admins", "operations", "ops", "office", "services", "center", "centre"];
        return words.Length == 1 || groups.Contains(words[^1], StringComparer.OrdinalIgnoreCase) ? string.Join(' ', words) : words[0];
    }

    /// <summary>
    /// Sends the digests waiting: this run's, those a relay problem held back, and those that failed before (up to
    /// <see cref="MaxAttempts"/> tries). Returns why sending stopped, or null.
    /// </summary>
    private async Task<string?> SendAsync(ReminderRunEntity run, Counts counts, CancellationToken cancellationToken)
    {
        // Only the run's holder sends, so a digest still Sending was being sent by a server that stopped: it may have
        // gone, and is never sent again.
        var unconfirmed = await db.ReminderDeliveries.Where(d => d.State == ReminderDeliveryState.Sending)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Unconfirmed).SetProperty(d => d.Problem, "The server sending it stopped before the relay answered, so it may have arrived. It isn’t sent again."), cancellationToken);
        if (unconfirmed > 0)
        {
            logger.LogWarning("{Count} reminder digests were left unconfirmed by a server that stopped while sending them; they aren't sent again.", unconfirmed);
        }

        var waiting = await db.ReminderDeliveries.AsNoTracking()
            .Where(d => d.State == ReminderDeliveryState.Pending || (d.State == ReminderDeliveryState.Failed && d.Attempts < MaxAttempts))
            .OrderBy(d => d.CreatedAt)
            .ThenBy(d => d.Email)
            .Select(d => new { d.Id, d.RunId, d.State, d.Attempts, d.Email, d.Name, d.Subject, d.TextBody, d.HtmlBody })
            .ToListAsync(cancellationToken);
        if (waiting.Count == 0)
        {
            return null;
        }

        var sending = await settings.SendingAsync(cancellationToken: cancellationToken);
        if (!sending.IsOk)
        {
            return $"Nothing was sent: {string.Join(" ", sending.Errors.Select(e => $"{e.Path}: {e.Message}"))}";
        }

        IEmailConnection connection;
        try
        {
            connection = await sender.ConnectAsync(sending.Value.Relay, cancellationToken);
        }
        catch (EmailException ex)
        {
            // Not a try at anyone's address: every digest waits for the next run, saying why.
            var line = Text.Truncate(ex.Problem.Line, ColumnLengths.Description);
            var ids = waiting.Select(d => d.Id).ToList();
            await db.ReminderDeliveries.Where(d => ids.Contains(d.Id)).ExecuteUpdateAsync(s => s.SetProperty(d => d.Problem, line), CancellationToken.None);
            counts.Failed += waiting.Count;
            logger.LogWarning("The reminder run for {Day} couldn't send {Count} digests: {Problem}", run.Day, waiting.Count, ex.Problem.Line);
            return ex.Problem.Line;
        }

        await using (connection)
        {
            foreach (var (delivery, index) in waiting.Select((d, i) => (d, i)))
            {
                if (!await RenewAsync(run, cancellationToken))
                {
                    return LostLease;
                }

                // An earlier run's digest whose items have all closed (renewed, reviewed) or been acknowledged since isn't sent late.
                if (delivery.RunId != run.Id
                    && (await LiveAsync(await db.ReminderDeliveryItems.Where(i => i.DeliveryId == delivery.Id).Select(i => i.ReminderId).ToListAsync(cancellationToken), DateOnly.FromDateTime(Now), cancellationToken)).Count == 0)
                {
                    await db.ReminderDeliveries.Where(d => d.Id == delivery.Id && d.State == delivery.State)
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Withdrawn).SetProperty(d => d.Problem, WithdrawnMessage), cancellationToken);
                    continue;
                }

                var claimed = await db.ReminderDeliveries
                    .Where(d => d.Id == delivery.Id && d.State == delivery.State && d.Attempts == delivery.Attempts)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, ReminderDeliveryState.Sending).SetProperty(d => d.Attempts, d => d.Attempts + 1).SetProperty(d => d.LastTriedAt, Now), cancellationToken);
                if (claimed == 0)
                {
                    continue;
                }

                if (delivery.RunId != run.Id)
                {
                    counts.Retried++;
                }

                try
                {
                    await connection.SendAsync(new EmailMessage(sending.Value.Sender, new EmailAddress(delivery.Email, delivery.Name), delivery.Subject, delivery.TextBody, delivery.HtmlBody), cancellationToken);
                    await MarkAsync(delivery.Id, ReminderDeliveryState.Delivered, null);
                    counts.Delivered++;
                }
                catch (EmailException ex)
                {
                    var attempts = delivery.Attempts + 1;
                    await MarkAsync(delivery.Id, attempts >= MaxAttempts ? ReminderDeliveryState.GaveUp : ReminderDeliveryState.Failed, ex.Problem.Line);
                    counts.Failed++;
                    logger.LogWarning("A reminder digest to {Email} was not delivered (try {Attempt} of {Max}): {Problem}", delivery.Email, attempts, MaxAttempts, ex.Problem.Line);
                    if (ex.Problem.EndsConnection)
                    {
                        // The connection dropped: the rest wait for the next run, untried.
                        counts.Failed += waiting.Count - index - 1;
                        return ex.Problem.Line;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Writes the relay's answer; once the relay has answered, the answer is written even when VITALS is stopping. A
    /// digest delivered on a later try keeps the earlier try's problem, so its history can say both.
    /// </summary>
    private async Task MarkAsync(Guid id, ReminderDeliveryState state, string? problem)
    {
        var now = Now;
        if (problem is null)
        {
            await db.ReminderDeliveries.Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.State, state).SetProperty(d => d.DeliveredAt, now), CancellationToken.None);
            return;
        }

        var line = Text.Truncate(problem, ColumnLengths.Description);
        await db.ReminderDeliveries.Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.State, state).SetProperty(d => d.Problem, line), CancellationToken.None);
    }

    /// <summary>Removes digests and runs older than <see cref="KeptFor"/>.</summary>
    private async Task TidyAsync(CancellationToken cancellationToken)
    {
        var before = Now - KeptFor;
        var old = db.ReminderDeliveries.Where(d => d.CreatedAt < before).Select(d => d.Id);
        await db.ReminderDeliveryItems.Where(i => old.Contains(i.DeliveryId)).ExecuteDeleteAsync(cancellationToken);
        await db.ReminderDeliveries.Where(d => d.CreatedAt < before).ExecuteDeleteAsync(cancellationToken);
        var cutoff = DateOnly.FromDateTime(before);
        await db.ReminderRuns.Where(r => r.Day < cutoff && !db.ReminderDeliveries.Any(d => d.RunId == r.Id)).ExecuteDeleteAsync(cancellationToken);
    }

    private Task<bool> RenewAsync(ReminderRunEntity run, CancellationToken cancellationToken) => RenewLeaseAsync(db, run, Now + LeaseLength, cancellationToken);

    /// <summary>
    /// Extends a run's lease to <paramref name="until"/> while <paramref name="run"/>'s owner still holds it: the job calls it
    /// every minute from a context of its own while the run goes on, so a long run (the review recompute, hundreds of
    /// digests) keeps its lease. False when another server took the run over.
    /// </summary>
    public static async Task<bool> RenewLeaseAsync(VitalsDbContext db, ReminderRunEntity run, DateTime until, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(run);
        return await db.ReminderRuns
            .Where(r => r.Id == run.Id && r.Owner == run.Owner && r.State == ReminderRunState.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LeaseUntil, until), cancellationToken) == 1;
    }

    /// <summary>The reminders among these that are open and not quieted by an acknowledgement.</summary>
    private async Task<HashSet<Guid>> LiveAsync(IEnumerable<Guid> reminderIds, DateOnly today, CancellationToken cancellationToken)
    {
        var ids = reminderIds.Distinct().ToList();
        var open = await db.ReminderItems.AsNoTracking().Where(i => ids.Contains(i.Id) && i.OpenKey != null).Select(i => i.Id).ToListAsync(cancellationToken);
        var quiet = (await db.ReminderAcknowledgements.AsNoTracking().Where(a => open.Contains(a.ReminderId)).ToListAsync(cancellationToken))
            .GroupBy(a => a.ReminderId)
            .Where(g => g.OrderByDescending(a => a.At).First().Quiets(today))
            .Select(g => g.Key)
            .ToHashSet();
        return [.. open.Where(id => !quiet.Contains(id))];
    }

    private const string MergedMessage = "Not sent on its own: its reminders still open went in the person’s next digest.";

    private const string WithdrawnMessage = "Not sent again: everything in it closed or was acknowledged before it could be tried again.";

    private async Task<ReminderRunResult> FinishAsync(ReminderRunEntity run, ReminderRunState state, Counts counts, string? problem, CancellationToken cancellationToken)
    {
        var line = problem is null ? null : Text.Truncate(problem, ColumnLengths.Description);
        await db.ReminderRuns
            .Where(r => r.Id == run.Id && r.Owner == run.Owner)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.State, state)
                    .SetProperty(r => r.FinishedAt, Now)
                    .SetProperty(r => r.Delivered, r => r.Delivered + counts.Delivered)
                    .SetProperty(r => r.Failed, r => r.Failed + counts.Failed)
                    .SetProperty(r => r.Retried, r => r.Retried + counts.Retried)
                    .SetProperty(r => r.Problem, line),
                cancellationToken);
        logger.LogInformation(
            "The reminder run for {Day} {State}: {Digests} digests recorded, {Delivered} delivered, {Failed} not delivered, {Retried} tried again. {Problem}",
            run.Day,
            state == ReminderRunState.Finished ? "finished" : "failed",
            counts.Digests,
            counts.Delivered,
            counts.Failed,
            counts.Retried,
            line ?? string.Empty);
        return new ReminderRunResult(state, counts.Digests, counts.Delivered, counts.Failed, counts.Retried, line);
    }

    private ReminderRunResult Lost(ReminderRunEntity run, Counts counts)
    {
        logger.LogWarning("The reminder run for {Day} was taken over by another server; this server stopped it.", run.Day);
        return new ReminderRunResult(ReminderRunState.Running, counts.Digests, counts.Delivered, counts.Failed, counts.Retried, LostLease);
    }

    private const string LostLease = "Another server took the run over.";

    private sealed class Counts
    {
        public int Digests { get; set; }

        public int Delivered { get; set; }

        public int Failed { get; set; }

        public int Retried { get; set; }
    }

    private sealed record RecordFacts(
        Guid Id,
        Guid SystemId,
        bool IsComponent,
        string Name,
        DateOnly NextReviewDue,
        DateTime? LastReviewedAt,
        string? LastReviewedBy,
        DateTime CreatedAt,
        string? ClassCode);
}
