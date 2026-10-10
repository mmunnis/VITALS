using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Http;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Users;

namespace Vitals.Api.Auth;

/// <summary>Why a Microsoft sign-in was refused (the SSO spec, 3.1). Nothing is created, and each is logged and audited.</summary>
public enum MicrosoftRefusal
{
    /// <summary>No active-or-not account has the email Microsoft gave, or more than one has.</summary>
    NoAccount,

    /// <summary>The account it names is deactivated.</summary>
    Deactivated,

    /// <summary>The account with its email is linked to another Microsoft identity.</summary>
    LinkedElsewhere,

    /// <summary>Allowed groups are set, and it is in none of them.</summary>
    NotInGroup,

    /// <summary>Allowed groups are set, and Entra sent the overage indicator instead of its groups.</summary>
    TooManyGroups,

    /// <summary>The token is from another tenant.</summary>
    OtherTenant,
}

/// <summary>How a Microsoft sign-in ended: signed in (<see cref="User"/>), or refused (<see cref="Refusal"/>, and the email Microsoft gave).</summary>
public sealed record MicrosoftOutcome(VitalsUser? User, MicrosoftRefusal? Refusal, string? Email)
{
    public static MicrosoftOutcome Refused(MicrosoftRefusal refusal, string? email) => new(null, refusal, email);
}

/// <summary>
/// The end of a Microsoft sign-in (the SSO spec, 3.1), once the handler has validated the token: the account is found by
/// its link (the Entra object ID with its tenant), or the first time by its email (the <c>email</c> claim, else
/// <c>preferred_username</c> or <c>upn</c>, ignoring case) and then linked; allowed groups narrow who gets in; anything
/// else is refused, with nothing created. Signing in is the usual VITALS session: the same cookie, the account's own
/// roles. Linking, signing in and refusing are all said to the sign-in page by where the browser goes next.
/// </summary>
public sealed class MicrosoftSignIn(
    VitalsDbContext db,
    UserManager<VitalsUser> users,
    SignInManager<VitalsUser> signIn,
    IDataProtectionProvider protection,
    SignInLog log,
    TimeProvider time,
    ILogger<MicrosoftSignIn> logger)
{
    /// <summary>The short-lived cookie that carries the Microsoft account a refusal named to the sign-in page.</summary>
    public const string AccountCookie = "VITALS.Microsoft";

    /// <summary>Who a refusal that named no account is audited as: nobody signed in.</summary>
    public const string RefusalActor = "Microsoft sign-in";

    private const string Purpose = "Vitals.MicrosoftSignIn.Account";

    /// <summary>How long the sign-in page can show the account a refusal named.</summary>
    private static readonly TimeSpan AccountCookieLength = TimeSpan.FromMinutes(10);

    /// <summary>The words the sign-in page reads in its <c>microsoft</c> query parameter.</summary>
    public static string Word(MicrosoftRefusal refusal) => refusal switch
    {
        MicrosoftRefusal.NoAccount => "no-account",
        MicrosoftRefusal.Deactivated => "deactivated",
        MicrosoftRefusal.LinkedElsewhere => "elsewhere",
        MicrosoftRefusal.NotInGroup => "no-group",
        MicrosoftRefusal.TooManyGroups => "overage",
        _ => "tenant",
    };

    /// <summary>Matches, links and signs in, or refuses (audited and logged).</summary>
    public async Task<MicrosoftOutcome> CompleteAsync(ClaimsPrincipal principal, SignInState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(state);
        var values = state.Settings.Values;
        var tenantId = principal.FindFirstValue("tid")?.Trim().ToLowerInvariant();
        var objectId = principal.FindFirstValue("oid")?.Trim().ToLowerInvariant();
        var email = new[] { "email", "preferred_username", "upn" }.Select(principal.FindFirstValue).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
        if (tenantId is null || !string.Equals(tenantId, values.TenantId, StringComparison.OrdinalIgnoreCase))
        {
            return await RefuseAsync(MicrosoftRefusal.OtherTenant, null, null, null, null, cancellationToken);
        }

        if (string.IsNullOrEmpty(objectId))
        {
            return await RefuseAsync(MicrosoftRefusal.NoAccount, null, email, null, null, cancellationToken);
        }

        var key = MicrosoftLogins.Key(tenantId, objectId);
        var linked = await LinkedAccountAsync(key, cancellationToken);
        var byEmail = linked is null ? await AccountsWithEmailAsync(email, cancellationToken) : [];
        var named = linked ?? (byEmail.Count == 1 ? byEmail[0] : null);

        if (values.AllowedGroups.Count > 0)
        {
            if (Overage(principal))
            {
                return await RefuseAsync(MicrosoftRefusal.TooManyGroups, named, email, objectId, null, cancellationToken);
            }

            var groups = principal.FindAll("groups").Select(c => c.Value.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!values.AllowedGroups.Any(g => groups.Contains(g.Id)))
            {
                return await RefuseAsync(MicrosoftRefusal.NotInGroup, named, email, objectId, null, cancellationToken);
            }
        }

        if (linked is not null)
        {
            return linked.IsActive
                ? await SignInAsync(linked, email, cancellationToken)
                : await RefuseAsync(MicrosoftRefusal.Deactivated, linked, email, objectId, null, cancellationToken);
        }

        if (byEmail.Count != 1)
        {
            if (byEmail.Count > 1)
            {
                logger.LogWarning("A Microsoft sign-in as {Email} matched {Count} accounts by email, so none was linked. Give each account its own address.", email, byEmail.Count);
            }

            return await RefuseAsync(MicrosoftRefusal.NoAccount, null, email, objectId, null, cancellationToken);
        }

        var user = byEmail[0];
        if (!user.IsActive)
        {
            return await RefuseAsync(MicrosoftRefusal.Deactivated, user, email, objectId, null, cancellationToken);
        }

        var other = await db.UserLogins.AsNoTracking()
            .Where(l => l.UserId == user.Id && l.LoginProvider == MicrosoftLogins.Provider)
            .Select(l => l.ProviderKey)
            .FirstOrDefaultAsync(cancellationToken);
        if (other is not null)
        {
            return await RefuseAsync(MicrosoftRefusal.LinkedElsewhere, user, email, objectId, MicrosoftLogins.ObjectIdOf(other), cancellationToken);
        }

        db.UserLogins.Add(new IdentityUserLogin<Guid> { LoginProvider = MicrosoftLogins.Provider, ProviderKey = key, ProviderDisplayName = email, UserId = user.Id });
        Audit(user.Id.ToString(), AuditEntityTypes.User, AuditAction.Link, user.Id, user.DisplayName, new JsonObject { ["email"] = email, ["objectId"] = objectId, ["tenantId"] = tenantId });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The same Microsoft identity was linked a moment ago (two sign-ins at once): its account stands. Any other
            // database error is rethrown.
            if (await LinkedAccountAsync(key, cancellationToken, clear: true) is not { } raced)
            {
                throw;
            }

            return raced.IsActive ? await SignInAsync(raced, email, cancellationToken) : await RefuseAsync(MicrosoftRefusal.Deactivated, raced, email, objectId, null, cancellationToken);
        }

        logger.LogInformation("{User}’s account was linked to the Microsoft account {Email} at its first Microsoft sign-in.", user.UserName, email);
        return await SignInAsync(user, email, cancellationToken);
    }

    /// <summary>Puts the Microsoft account a refusal named where the sign-in page can show it, for a few minutes.</summary>
    public void RememberAccount(HttpResponse response, string email, bool secure)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Append(AccountCookie, protection.CreateProtector(Purpose).Protect(email), new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = AccountCookieLength,
            IsEssential = true,
        });
    }

    /// <summary>The Microsoft account the last refusal named, when this browser has one (any server can read it).</summary>
    public string? RememberedAccount(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Cookies[AccountCookie] is not { Length: > 0 } value)
        {
            return null;
        }

        try
        {
            return protection.CreateProtector(Purpose).Unprotect(value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>A refusal the handler found itself: a token from another tenant.</summary>
    public Task OtherTenantAsync(CancellationToken cancellationToken) => RefuseAsync(MicrosoftRefusal.OtherTenant, null, null, null, null, cancellationToken);

    private async Task<MicrosoftOutcome> SignInAsync(VitalsUser user, string? email, CancellationToken cancellationToken)
    {
        await signIn.SignInAsync(user, isPersistent: false, authenticationMethod: EntraSignIn.Scheme);

        // Written straight to the row, as a password sign-in does: no new concurrency stamp; the sign-in log says it.
        var now = time.GetUtcNow().UtcDateTime;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(
            setters => setters.SetProperty(u => u.LastSignInAt, now).SetProperty(u => u.LastSignInWith, SignInMethod.Microsoft).SetProperty(u => u.LastMicrosoftSignInAt, now),
            cancellationToken);
        await log.SignedInAsync(user, SignInLog.Microsoft, new JsonObject { ["email"] = email });
        return new MicrosoftOutcome(user, null, null);
    }

    private async Task<MicrosoftOutcome> RefuseAsync(MicrosoftRefusal refusal, VitalsUser? named, string? email, string? objectId, string? linkedObjectId, CancellationToken cancellationToken)
    {
        var changes = new JsonObject { ["reason"] = JsonValue.Create(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(refusal.ToString())) };
        if (refusal != MicrosoftRefusal.OtherTenant)
        {
            changes["email"] = email;
            changes["objectId"] = objectId;
        }

        if (linkedObjectId is not null)
        {
            changes["linkedObjectId"] = linkedObjectId;
        }

        // Since sub-project 7 a refusal that named an account is that account's, with the browser's address (choice 6).
        db.ChangeTracker.Clear();
        await log.RefusedAsync(named, SignInLog.Microsoft, changes, RefusalActor, objectId ?? "-");
        logger.LogWarning("A Microsoft sign-in{Who} was refused: {Reason}.", refusal == MicrosoftRefusal.OtherTenant ? string.Empty : $" as {email ?? "an account without an email"}", refusal);
        return MicrosoftOutcome.Refused(refusal, refusal == MicrosoftRefusal.OtherTenant ? null : email);
    }

    private void Audit(string entityId, string entityType, AuditAction action, Guid? userId, string userName, JsonObject changes) =>
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = time.GetUtcNow().UtcDateTime,
            UserId = userId,
            UserName = Shortened(userName, ColumnLengths.UserName),
            EntityType = entityType,
            EntityId = Shortened(entityId, ColumnLengths.AuditEntityId),
            Action = action,
            Changes = changes.ToJsonString(),
        });

    private static string Shortened(string value, int length) => value.Length <= length ? value : value[..length];

    private async Task<VitalsUser?> LinkedAccountAsync(string key, CancellationToken cancellationToken, bool clear = false)
    {
        if (clear)
        {
            db.ChangeTracker.Clear();
        }

        var id = await db.UserLogins.AsNoTracking()
            .Where(l => l.LoginProvider == MicrosoftLogins.Provider && l.ProviderKey == key)
            .Select(l => (Guid?)l.UserId)
            .FirstOrDefaultAsync(cancellationToken);
        return id is null ? null : await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
    }

    /// <summary>The accounts with this email, compared as Identity normalizes it (ignoring case).</summary>
    private async Task<IReadOnlyList<VitalsUser>> AccountsWithEmailAsync(string? email, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return [];
        }

        var normalized = users.NormalizeEmail(email);
        return await db.Users.AsNoTracking().Where(u => u.NormalizedEmail == normalized).OrderBy(u => u.Id).Take(2).ToListAsync(cancellationToken);
    }

    /// <summary>Entra's overage indicator: the groups weren't sent because there are too many (_claim_names names them, or hasgroups says so).</summary>
    private static bool Overage(ClaimsPrincipal principal) =>
        principal.FindFirstValue("hasgroups") is { } has && bool.TryParse(has, out var yes) && yes
        || principal.FindAll("_claim_names").Any(c => c.Value.Contains("\"groups\"", StringComparison.Ordinal));
}
