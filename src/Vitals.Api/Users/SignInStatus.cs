using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Users;

namespace Vitals.Api.Users;

/// <summary>
/// How sign-in stands, for the Sign-in page's status plate and the Administration overview (the SSO spec, 3.5 choice 5):
/// the active accounts and their Microsoft links, the last Microsoft sign-in, the refusals of the last 7 days from the
/// audit log, and the last break-glass sign-in.
/// </summary>
public sealed class SignInStatus(VitalsDbContext db, TimeProvider clock)
{
    public async Task<SignInStatusResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        var accounts = await db.Users.AsNoTracking().Where(u => u.IsActive).Select(u => new { u.Id, u.UserName, u.DisplayName, u.Email }).ToListAsync(cancellationToken);
        var linked = (await db.UserLogins.AsNoTracking().Where(l => l.LoginProvider == MicrosoftLogins.Provider).Select(l => l.UserId).ToListAsync(cancellationToken)).ToHashSet();
        var roles = (await (
                from userRole in db.UserRoles.AsNoTracking()
                join role in db.Roles on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken))
            .GroupBy(r => r.UserId)
            .ToDictionary(g => g.Key, g => Roles.Ordered(g.Select(r => r.Name)).LastOrDefault());
        var last = await db.Users.AsNoTracking()
            .Where(u => u.LastMicrosoftSignInAt != null)
            .OrderByDescending(u => u.LastMicrosoftSignInAt)
            .Select(u => new SignInMomentResponse(u.LastMicrosoftSignInAt!.Value, u.Id, u.DisplayName))
            .FirstOrDefaultAsync(cancellationToken);
        var since = clock.GetUtcNow().UtcDateTime.AddDays(-7);
        var refused = await db.AuditEvents.AsNoTracking().Where(e => e.Action == AuditAction.SignInRefused && e.At >= since && !e.Changes.Contains("\"with\":\"password\"")).Select(e => e.Changes).ToListAsync(cancellationToken);
        var reasons = refused
            .Select(changes => (JsonNode.Parse(changes) as JsonObject)?["reason"]?.GetValue<string>())
            .Select(reason => Enum.TryParse<MicrosoftRefusal>(reason, ignoreCase: true, out var parsed) ? parsed : (MicrosoftRefusal?)null)
            .OfType<MicrosoftRefusal>()
            .GroupBy(r => r)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key)
            .Select(g => new SignInRefusalCountResponse(g.Key, g.Count()))
            .ToList();
        var password = await db.AuditEvents.AsNoTracking()
            .Where(e => e.Action == AuditAction.SignIn && e.Changes.Contains("\"mode\":\"sso\""))
            .OrderByDescending(e => e.At)
            .Select(e => new SignInMomentResponse(e.At, e.UserId, e.UserName))
            .FirstOrDefaultAsync(cancellationToken);
        return new SignInStatusResponse(
            accounts
                .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Select(a => new SignInAccountResponse(a.Id, a.UserName!, a.DisplayName, roles.GetValueOrDefault(a.Id), linked.Contains(a.Id), !string.IsNullOrEmpty(a.Email)))
                .ToList(),
            last,
            refused.Count,
            reasons,
            password);
    }
}
