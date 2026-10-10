using Microsoft.EntityFrameworkCore;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Audit;

/// <summary>
/// Audit events grouped by save, newest first, a page at a time (sub-project 7). One SaveChanges writes its events at one
/// moment by one person, so a save is the events with the same time and the same author. Identity saves an account and
/// then its roles: a save of roles only, by the same person within a few seconds of the account's save, joins it. A page
/// ends between saves, never inside one, and a moment two saves share stays on one page; the next page starts before the
/// oldest event shown.
/// </summary>
public static class AuditSaves
{
    public const int DefaultTake = 15;

    public const int MaxTake = 100;

    /// <summary>How long after an account's save its roles' save still joins it.</summary>
    public static readonly TimeSpan RolesJoinWithin = TimeSpan.FromSeconds(10);

    /// <summary>A page of saves, each its events (the account's or the record's own first), and where the next page starts.</summary>
    public static async Task<(List<List<AuditEventEntity>> Saves, DateTime? Next)> PageAsync(IQueryable<AuditEventEntity> events, DateTime? before, int take, CancellationToken cancellationToken)
    {
        var scoped = before is { } start ? events.Where(e => e.At < start) : events;
        var keys = await scoped
            .GroupBy(e => new { e.At, e.UserId, e.UserName })
            .Select(g => g.Key)
            .OrderByDescending(k => k.At)
            .Take(take + 1)
            .ToListAsync(cancellationToken);
        if (keys.Count == 0)
        {
            return ([], null);
        }

        // Two saves at the same moment (two people) stay on the same page.
        if (keys.Count > take && keys[take].At == keys[take - 1].At)
        {
            var edge = keys[take - 1].At;
            var shared = await scoped.Where(e => e.At == edge).GroupBy(e => new { e.At, e.UserId, e.UserName }).Select(g => g.Key).ToListAsync(cancellationToken);
            keys = [.. keys.Where(k => k.At > edge), .. shared];
        }

        var oldest = keys.Min(k => k.At);
        var newest = keys.Max(k => k.At);
        var wanted = keys.Select(k => (k.At, k.UserId, k.UserName)).ToHashSet();
        var loaded = (await scoped.Where(e => e.At >= oldest && e.At <= newest).AsNoTracking().ToListAsync(cancellationToken))
            .Where(e => wanted.Contains((e.At, e.UserId, e.UserName)))
            .GroupBy(e => (e.At, e.UserId, e.UserName))
            .OrderByDescending(g => g.Key.At)
            .ThenBy(g => g.Key.UserName, StringComparer.Ordinal)
            .Select(g => g.OrderBy(Primary).ThenBy(e => e.Id).ToList())
            .ToList();

        var saves = new List<List<AuditEventEntity>>();
        foreach (var save in loaded)
        {
            if (saves.Count > 0 && JoinsRoles(saves[^1], save))
            {
                saves[^1] = [.. save, .. saves[^1]];
                continue;
            }

            saves.Add(save);
        }

        // Cut after `take` saves, keeping a shared moment whole.
        var kept = saves.Count;
        if (saves.Count > take)
        {
            kept = take;
            while (kept < saves.Count && saves[kept].Min(e => e.At) == saves[kept - 1].Min(e => e.At))
            {
                kept++;
            }
        }

        var page = saves.Take(kept).ToList();
        var last = page.Min(s => s.Min(e => e.At));
        var more = kept < saves.Count || await scoped.AnyAsync(e => e.At < last, cancellationToken);
        return (page, more ? last : null);
    }

    /// <summary>How many saves match: distinct moments and authors.</summary>
    public static Task<int> CountAsync(IQueryable<AuditEventEntity> events, CancellationToken cancellationToken) =>
        events.Select(e => new { e.At, e.UserId, e.UserName }).Distinct().CountAsync(cancellationToken);

    /// <summary>A save of an account's roles only, just after a save of the same account by the same person.</summary>
    private static bool JoinsRoles(List<AuditEventEntity> roles, List<AuditEventEntity> account) =>
        roles.All(e => e.EntityType == AuditEntityTypes.UserRole)
        && account.FirstOrDefault(e => e.EntityType == AuditEntityTypes.User) is { } user
        && roles[0].UserId == user.UserId && roles[0].UserName == user.UserName
        && roles.All(e => e.EntityId.StartsWith($"{user.EntityId}/", StringComparison.Ordinal))
        && roles[0].At - user.At < RolesJoinWithin;

    /// <summary>The event that speaks for a save comes first: the record's, the account's, the template's.</summary>
    private static int Primary(AuditEventEntity e) => e.EntityType switch
    {
        AuditEntityTypes.System or AuditEntityTypes.Component or AuditEntityTypes.User or AuditEntityTypes.Template => 0,
        _ => 1,
    };
}
