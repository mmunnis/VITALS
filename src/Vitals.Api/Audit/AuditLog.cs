using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Settings;

namespace Vitals.Api.Audit;

/// <summary>
/// The Audit log (the audit history spec, 3.2): every audited event, grouped by save, newest first, filtered and a page
/// at a time, each save with what it was about by name and the fields it changed by their labels.
/// </summary>
public sealed class AuditLog(VitalsDbContext db, AuditNames names, TimeProvider clock)
{
    /// <summary>What keeping sign-in activity for <paramref name="days"/> (the saved period when null) would remove now.</summary>
    public async Task<OperationResult<AuditRetentionResponse>> RetentionAsync(int? days, CancellationToken cancellationToken = default)
    {
        if (days is < SettingsService.MinSignInRetentionDays or > SettingsService.MaxSignInRetentionDays)
        {
            return OperationResult<AuditRetentionResponse>.Invalid("days", "Use a whole number of days from 30 to 3,650.");
        }

        var kept = await SettingsService.SignInRetentionDaysAsync(db, cancellationToken);
        var asked = days ?? kept;
        var before = clock.GetUtcNow().UtcDateTime.AddDays(-asked);
        return OperationResult<AuditRetentionResponse>.Ok(new AuditRetentionResponse(
            asked,
            kept,
            before,
            await db.AuditEvents.AsNoTracking().Where(AuditActions.IsSignInActivity).CountAsync(e => e.At < before, cancellationToken),
            await db.AuditEvents.AsNoTracking().MinAsync(e => (DateTime?)e.At, cancellationToken),
            AuditCleanup.RunAt));
    }

    /// <summary>A page of the saves that match <paramref name="filter"/>, older than <paramref name="before"/> when it is set.</summary>
    public async Task<OperationResult<AuditSavesResponse>> SavesAsync(AuditLogFilter filter, DateTime? before, int take, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (take is < 1 or > AuditSaves.MaxTake)
        {
            return OperationResult<AuditSavesResponse>.Invalid("take", $"Use a number from 1 to {AuditSaves.MaxTake}.");
        }

        var events = await filter.ApplyAsync(db.AuditEvents.AsNoTracking(), db, cancellationToken);
        var (saves, next) = await AuditSaves.PageAsync(events, before, take, cancellationToken);
        var named = await names.ReadAsync([.. saves.SelectMany(s => s)], saves.Select(s => s[0].UserId), cancellationToken);
        return OperationResult<AuditSavesResponse>.Ok(new AuditSavesResponse(
            [.. saves.Select(s => new AuditSaveResponse(s[0].At, s[0].UserId, s[0].UserName, [.. s.Select(e => named.Event(e))]))],
            await AuditSaves.CountAsync(events, cancellationToken),
            await events.CountAsync(cancellationToken),
            await AuditSaves.CountAsync(db.AuditEvents.AsNoTracking(), cancellationToken),
            await db.AuditEvents.AsNoTracking().MinAsync(e => (DateTime?)e.At, cancellationToken),
            next,
            named.Records,
            named.Accounts));
    }
}
