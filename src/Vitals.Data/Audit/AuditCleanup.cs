using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Data.Audit;

/// <summary>What a clean-up removed: how many sign-in events, saved before when, with the period it kept.</summary>
public sealed record AuditCleanupResult(int Removed, DateTime Before, int Days);

/// <summary>
/// The daily clean-up of sign-in activity (the audit history spec, 3.4): once a day, after <see cref="RunAt"/> in the
/// server's time zone, one server removes the sign-in events (sign-ins, sign-outs, wrong passwords, lockouts and refused
/// sign-ins) older than "Keep sign-in activity for", and writes one event saying how many it removed and the cut-off,
/// when it removed any. Changes are never removed. One server runs it: it holds a lease (a counter holding when the
/// lease ends, taken by a conditional update, as moving attachments does), and the day it last ran is kept, so the
/// others find it done.
/// </summary>
public sealed class AuditCleanup(VitalsDbContext db, TimeProvider clock, ILogger<AuditCleanup> logger)
{
    /// <summary>The counter holding when the current lease ends (in ticks; 0 when nobody holds it).</summary>
    public const string LeaseCounter = "Audit:CleanupLease";

    /// <summary>The counter holding the last day the clean-up ran (its day number in the server's time zone).</summary>
    public const string DayCounter = "Audit:CleanupDay";

    /// <summary>Who the clean-up's event is by: VITALS, on its own.</summary>
    public const string Actor = "System";

    /// <summary>When it runs each day, in the server's time zone.</summary>
    public static readonly TimeOnly RunAt = new(2, 0);

    public static readonly TimeSpan LeaseLength = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Runs today's clean-up when it is due and this server takes the lease: what it removed, or null when there was
    /// nothing to run here (not yet 02:00, already done today, or another server holds the lease).
    /// </summary>
    public async Task<AuditCleanupResult?> RunDueAsync(string server, CancellationToken cancellationToken = default)
    {
        var local = clock.GetLocalNow();
        if (TimeOnly.FromDateTime(local.DateTime) < RunAt)
        {
            return null;
        }

        long today = DateOnly.FromDateTime(local.DateTime).DayNumber;
        if (await DayAsync(cancellationToken) >= today || await TakeLeaseAsync(cancellationToken) is not { } lease)
        {
            return null;
        }

        try
        {
            // Again under the lease: another server may have finished today's meanwhile.
            if (await DayAsync(cancellationToken) >= today)
            {
                return null;
            }

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var result = await RemoveAsync(server, cancellationToken);
            if (await db.Counters.Where(c => c.Name == DayCounter).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, today), cancellationToken) == 0)
            {
                db.Counters.Add(new CounterEntity { Name = DayCounter, Value = today });
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        finally
        {
            await ReleaseLeaseAsync(lease);
        }
    }

    /// <summary>
    /// Removes the sign-in events older than the period Settings keeps them for, and when it removed any, writes the event
    /// that says so.
    /// </summary>
    public async Task<AuditCleanupResult> RemoveAsync(string server, CancellationToken cancellationToken = default)
    {
        var days = await SettingsService.SignInRetentionDaysAsync(db, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var before = now.AddDays(-days);
        var removed = await db.AuditEvents.Where(AuditActions.IsSignInActivity).Where(e => e.At < before).ExecuteDeleteAsync(cancellationToken);
        if (removed > 0)
        {
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = now,
                UserId = null,
                UserName = Actor,
                EntityType = AuditEntityTypes.AuditLog,
                EntityId = "sign-in-activity",
                Action = AuditAction.Prune,
                Changes = new JsonObject { ["removed"] = removed, ["before"] = before, ["days"] = days, ["server"] = server }.ToJsonString(VitalsJson.Options),
            });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("The audit log's clean-up removed {Removed} sign-in events from before {Before:u}.", removed, before);
        }

        return new AuditCleanupResult(removed, before, days);
    }

    private async Task<long> DayAsync(CancellationToken cancellationToken) =>
        await db.Counters.AsNoTracking().Where(c => c.Name == DayCounter).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken) ?? 0;

    private async Task<long?> TakeLeaseAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcTicks;
        var held = await db.Counters.AsNoTracking().Where(c => c.Name == LeaseCounter).Select(c => (long?)c.Value).SingleOrDefaultAsync(cancellationToken);
        if (held > now)
        {
            return null;
        }

        var lease = NewLease();
        if (held is null)
        {
            db.Counters.Add(new CounterEntity { Name = LeaseCounter, Value = lease });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another server took it first.
                db.ChangeTracker.Clear();
                return null;
            }

            db.ChangeTracker.Clear();
            return lease;
        }

        return await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == held).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, lease), cancellationToken) == 0
            ? null
            : lease;
    }

    /// <summary>Lets another server take the lease at once (when it is still this one's).</summary>
    private async Task ReleaseLeaseAsync(long lease)
    {
        try
        {
            await db.Counters.Where(c => c.Name == LeaseCounter && c.Value == lease).ExecuteUpdateAsync(s => s.SetProperty(c => c.Value, 0L), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The lease on the audit log's clean-up could not be given back; another server takes over when it runs out.");
        }
    }

    /// <summary>When a lease taken now ends, in ticks, with a random part below a millisecond so two servers never hold the same value.</summary>
    private long NewLease()
    {
        var until = (clock.GetUtcNow() + LeaseLength).UtcTicks;
        return until - (until % TimeSpan.TicksPerMillisecond) + Random.Shared.NextInt64(1, TimeSpan.TicksPerMillisecond);
    }
}
