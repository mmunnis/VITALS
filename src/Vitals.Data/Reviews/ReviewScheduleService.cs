using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Reviews;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Data.Reviews;

/// <summary>
/// The review cycles in force: each system class's cycle (inactive classes included, since records may still hold
/// them) and the default cycle from the settings. Load once per run, never once per record.
/// </summary>
public sealed class ReviewCycles
{
    private readonly Dictionary<string, int> _classCycleDays;
    private readonly int _defaultCycleDays;

    /// <summary>
    /// Copies <paramref name="classCycleDays"/>, so class codes ignore case whatever dictionary the caller built. Hand-edited
    /// codes that differ only by case must not make every save throw: the first one wins.
    /// </summary>
    public ReviewCycles(IReadOnlyDictionary<string, int> classCycleDays, int defaultCycleDays)
    {
        ArgumentNullException.ThrowIfNull(classCycleDays);
        _classCycleDays = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, days) in classCycleDays)
        {
            _classCycleDays.TryAdd(code, days);
        }

        _defaultCycleDays = defaultCycleDays;
    }

    public int DefaultCycleDays => _defaultCycleDays;

    /// <summary>The class's own cycle, or null when the class is unknown or has none. Codes ignore case.</summary>
    public int? ForClass(string? classCode) =>
        classCode is not null && _classCycleDays.TryGetValue(classCode, out var days) ? days : null;

    /// <summary>
    /// Spec 4.6: (last review, or creation) + the class's cycle, or the default when the class has none.
    /// A component passes its system's class.
    /// </summary>
    public DateOnly NextReviewDue(RecordEntity record, string? systemClassCode) =>
        ReviewSchedule.NextReviewDue(record.LastReviewedAt, record.CreatedAt, ForClass(systemClassCode), _defaultCycleDays);
}

/// <summary>
/// How a recompute went. <see cref="Updated"/> counts the records whose date changed. <see cref="FailedSystemIds"/>
/// lists the systems (each with its components) whose dates could not be saved; each of those records gets its date
/// on its next save or review.
/// <para>
/// <see cref="Aborted"/> is true when the run could not even start, and then <see cref="Updated"/> is 0:
/// </para>
/// <list type="bullet">
/// <item>the review cycles could not be read: <see cref="FailedSystemIds"/> holds every system the run was meant to
/// recompute (the one system for a class change, all of them for a cycle change);</item>
/// <item>the list of systems could not be read (a full recompute): <see cref="FailedSystemIds"/> is empty, because
/// the systems are not known. Treat this as "everything failed".</item>
/// </list>
/// When <see cref="Aborted"/> is false, <see cref="FailedSystemIds"/> holds only the systems that could not be saved.
/// </summary>
public sealed record RecomputeResult(int Updated, IReadOnlyList<Guid> FailedSystemIds, bool Aborted = false)
{
    public int Failed => FailedSystemIds.Count;

    public bool IsComplete => !Aborted && FailedSystemIds.Count == 0;
}

/// <summary>
/// Recomputes <c>NextReviewDue</c> (spec 4.6). <c>NextReviewDue</c> is server-owned: these writes never change a
/// record's <c>ConcurrencyStamp</c>, so they never make an open edit fail. Each system is saved together with its
/// components in its own SaveChanges, retried once after a collision with an editor's save, so one busy system never
/// holds back the others. Records are loaded and saved as entities (no ExecuteUpdate), so the Phase 4 audit
/// interceptor sees every change. The recompute runs after a save that has already committed, so it never throws:
/// systems it cannot save are logged (with their ids) and reported in the result. Only the caller's own cancellation is
/// rethrown, which is why callers that have already committed pass <see cref="CancellationToken.None"/>.
/// </summary>
public sealed class ReviewScheduleService(VitalsDbContext db, ILogger<ReviewScheduleService> logger)
{
    public async Task<ReviewCycles> LoadCyclesAsync(CancellationToken cancellationToken = default)
    {
        var classes = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemClass && l.ReviewCycleDays != null)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .Select(l => new { l.Code, l.ReviewCycleDays })
            .ToListAsync(cancellationToken);
        var days = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in classes)
        {
            days.TryAdd(c.Code, c.ReviewCycleDays!.Value);
        }

        var settings = await SettingsService.ReadValuesAsync(db, cancellationToken);
        return new ReviewCycles(days, settings.DefaultReviewCycleDays);
    }

    /// <summary>The class that sets a record's review cycle: its own for a system, its system's for a component.</summary>
    public async Task<string?> SystemClassAsync(RecordEntity record, CancellationToken cancellationToken = default) => record switch
    {
        SystemRecord system => system.ClassCode,
        ComponentRecord component => await db.Records
            .OfType<SystemRecord>()
            .Where(s => s.Id == component.SystemId)
            .Select(s => s.ClassCode)
            .SingleAsync(cancellationToken),
        _ => null,
    };

    /// <summary>
    /// Recomputes a system and all its components (archived ones too, so restoring them needs no recompute).
    /// Called when the system's class changes.
    /// </summary>
    public Task<RecomputeResult> RecomputeSystemAsync(Guid systemId, CancellationToken cancellationToken = default) =>
        RecomputeAsync([systemId], "the system's class changed", cancellationToken);

    /// <summary>
    /// Recomputes every record, one system at a time. Called when a class's review cycle or the default cycle changes;
    /// <paramref name="reason"/> names that change in the log.
    /// </summary>
    public async Task<RecomputeResult> RecomputeAllAsync(string reason, CancellationToken cancellationToken = default)
    {
        List<Guid> systemIds;
        try
        {
            systemIds = await db.Records.OfType<SystemRecord>().AsNoTracking().Select(s => s.Id).ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (IsNotCallerCancellation(ex, cancellationToken))
        {
            logger.LogError(ex, "Review dates were not recomputed after {Reason}: the systems could not be read.", reason);
            return new RecomputeResult(0, [], Aborted: true);
        }

        return await RecomputeAsync(systemIds, reason, cancellationToken);
    }

    private async Task<RecomputeResult> RecomputeAsync(IReadOnlyList<Guid> systemIds, string reason, CancellationToken cancellationToken)
    {
        ReviewCycles cycles;
        try
        {
            cycles = await LoadCyclesAsync(cancellationToken);
        }
        catch (Exception ex) when (IsNotCallerCancellation(ex, cancellationToken))
        {
            logger.LogError(ex, "Review dates were not recomputed after {Reason}: the review cycles could not be read.", reason);
            return new RecomputeResult(0, systemIds, Aborted: true);
        }

        var updated = 0;
        var failed = new List<Guid>();
        foreach (var systemId in systemIds)
        {
            try
            {
                if (await RecomputeOneSystemAsync(systemId, cycles, cancellationToken) is { } changed)
                {
                    updated += changed;
                }
                else
                {
                    failed.Add(systemId);
                }
            }
            catch (Exception ex) when (IsNotCallerCancellation(ex, cancellationToken))
            {
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Review dates of system {SystemId} were not recomputed after {Reason}.", systemId, reason);
                failed.Add(systemId);
            }
        }

        if (failed.Count > 0)
        {
            logger.LogWarning(
                "Review dates of {Count} system(s) were not recomputed after {Reason}; each record gets its date on its next save or review. Systems: {SystemIds}",
                failed.Count,
                reason,
                string.Join(", ", failed));
        }

        logger.LogInformation("Recomputed {Updated} review dates after {Reason}.", updated, reason);
        return new RecomputeResult(updated, failed);
    }

    /// <summary>
    /// True for every exception the recompute reports instead of throwing. Only the caller's own cancellation is
    /// rethrown: a cancellation the caller did not ask for (a database timeout, say) is a failure like any other.
    /// </summary>
    private static bool IsNotCallerCancellation(Exception ex, CancellationToken cancellationToken) =>
        ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested;

    /// <summary>
    /// One system and its components, in one SaveChanges, retried once. Returns the number of records changed, or
    /// null when editors' saves won twice.
    /// </summary>
    private async Task<int?> RecomputeOneSystemAsync(Guid systemId, ReviewCycles cycles, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= ServerWrites.Attempts; attempt++)
        {
            var system = await db.Records.OfType<SystemRecord>().SingleOrDefaultAsync(s => s.Id == systemId, cancellationToken);
            if (system is null)
            {
                return 0;
            }

            var components = await db.Records.OfType<ComponentRecord>().Where(c => c.SystemId == systemId).ToListAsync(cancellationToken);
            var changed = 0;
            foreach (var record in components.Prepend<RecordEntity>(system))
            {
                var due = cycles.NextReviewDue(record, system.ClassCode);
                if (record.NextReviewDue != due)
                {
                    record.NextReviewDue = due;
                    changed++;
                }
            }

            if (changed == 0 || await ServerWrites.TrySaveAsync(db, cancellationToken))
            {
                // A full recompute must not keep every record tracked. Detach just this batch: the context is shared
                // with the caller, so the tracker is not cleared.
                db.Entry(system).State = EntityState.Detached;
                foreach (var component in components)
                {
                    db.Entry(component).State = EntityState.Detached;
                }

                return changed;
            }
        }

        return null;
    }
}
