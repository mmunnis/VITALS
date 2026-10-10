using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Settings;
using Vitals.Data.Users;

namespace Vitals.Api.Users;

/// <summary>
/// Administrators manage local accounts (spec 5, Users; the admin screens spec, 3.2). Users are never deleted, only
/// deactivated. VITALS always keeps at least one active Administrator, and an Administrator can't deactivate their own
/// account or remove their own Administrator role. No two accounts share an email address, whatever its capitals. A new
/// account or a reset without a password gets one VITALS makes (<see cref="PasswordGenerator"/>), returned once. Each
/// change runs in one transaction, and changes run one at a time. The audit interceptor records every change to an
/// account and its roles, never a password or its hash.
/// </summary>
public sealed class UserAdministration(
    UserManager<VitalsUser> users,
    SignInManager<VitalsUser> signIn,
    VitalsDbContext db,
    TimeProvider time,
    ICurrentUser currentUser,
    SignInSettingsService signInSettings)
{
    public const int MaxPageSize = 200;
    public const int MaxUserNameLength = 256;
    public const int MaxFilterLength = 100;

    /// <summary>The most records an account's page lists with its email.</summary>
    public const int MaxRecords = 50;

    /// <summary>Identity's own column length for an email address.</summary>
    public const int MaxEmailLength = 256;
    public const string LastAdministratorMessage = "VITALS needs at least one active administrator. Make another user an administrator first.";
    public const string OwnAccountMessage = "You can’t deactivate your own account. Another Administrator can.";
    public const string OwnRoleMessage = "You can’t remove your own Administrator role. Another Administrator can.";
    public const string OwnResetMessage = "To change your own password, use Change your password in the account menu: it asks for your current one.";
    public const string NotFoundMessage = "This user does not exist.";
    public const string ChangedMessage = "Someone else changed this user. Reload and try again.";
    public const string WrongCurrentPasswordMessage = "That isn’t your current password.";
    public const string SamePasswordMessage = "Choose a password different from your current one.";
    public const string LockedOutMessage = "Too many wrong passwords. Try again in 15 minutes, or ask an Administrator to reset your password.";

    /// <summary>The most entries an account's link history shows.</summary>
    public const int MaxLinkHistory = 20;

    /// <summary>
    /// The accounts register: every account by display name, filtered by <see cref="UserQuery"/>'s text (in the name, the
    /// user name or the email, ignoring case), highest roles, status and whether there is an email, a page at a time,
    /// with counts over every account.
    /// </summary>
    public async Task<OperationResult<UserListResponse>> ListAsync(UserQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        var text = query.Q?.Trim() ?? string.Empty;
        if (text.Length > MaxFilterLength)
        {
            errors.Add(new FieldError("q", $"Use at most {MaxFilterLength} characters."));
        }

        var wanted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in query.Role ?? [])
        {
            if (Roles.Canonical(role) is { } canonical)
            {
                wanted.Add(canonical);
            }
            else
            {
                errors.Add(new FieldError("role", "Use Reader, Editor or Administrator."));
                break;
            }
        }

        if (query.Status is not (null or "" or "active" or "deactivated" or "lockedOut"))
        {
            errors.Add(new FieldError("status", "Use active, deactivated or lockedOut."));
        }

        if (query.Email is not (null or "" or "with" or "without"))
        {
            errors.Add(new FieldError("email", "Use with or without."));
        }

        if (query.Microsoft is not (null or "" or "linked" or "notLinked"))
        {
            errors.Add(new FieldError("microsoft", "Use linked or notLinked."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<UserListResponse>.Invalid(errors);
        }

        // A few dozen accounts: read them all and filter and sort in memory, so text compares the same way on every database.
        var now = time.GetUtcNow();
        var all = await db.Users.AsNoTracking().ToListAsync(cancellationToken);
        var roles = await RolesByUserAsync(cancellationToken);
        var linked = (await db.UserLogins.AsNoTracking().Where(l => l.LoginProvider == MicrosoftLogins.Provider).Select(l => l.UserId).ToListAsync(cancellationToken)).ToHashSet();
        string? Highest(VitalsUser u) => Roles.Ordered(roles.GetValueOrDefault(u.Id, [])).LastOrDefault();
        bool LockedOut(VitalsUser u) => u.LockoutEnd is { } end && end > now;
        var counts = new UserCounts(
            all.Count,
            all.Count(u => u.IsActive),
            all.Count(u => !u.IsActive),
            all.Count(LockedOut),
            all.Count(u => string.IsNullOrEmpty(u.Email)),
            all.Count(u => Highest(u) == Roles.Reader),
            all.Count(u => Highest(u) == Roles.Editor),
            all.Count(u => Highest(u) == Roles.Administrator),
            all.Count(u => u.IsActive && linked.Contains(u.Id)));
        var matching = all
            .Where(u => text.Length == 0
                || u.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase)
                || u.UserName!.Contains(text, StringComparison.OrdinalIgnoreCase)
                || (u.Email?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false))
            .Where(u => wanted.Count == 0 || (Highest(u) is { } highest && wanted.Contains(highest)))
            .Where(u => query.Status switch
            {
                "active" => u.IsActive,
                "deactivated" => !u.IsActive,
                "lockedOut" => LockedOut(u),
                _ => true,
            })
            .Where(u => query.Email switch
            {
                "with" => !string.IsNullOrEmpty(u.Email),
                "without" => string.IsNullOrEmpty(u.Email),
                _ => true,
            })
            .Where(u => query.Microsoft switch
            {
                "linked" => linked.Contains(u.Id),
                "notLinked" => !linked.Contains(u.Id),
                _ => true,
            })
            .OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(u => u.UserName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var shown = matching
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .ToList();
        var facts = await FactsAsync(shown.Select(u => u.Id).ToList(), cancellationToken);
        var items = shown.Select(u => Summary(u, roles.GetValueOrDefault(u.Id, []), facts.GetValueOrDefault(u.Id))).ToList();
        var mode = (await signInSettings.GetAsync(cancellationToken)).Values.Mode;
        return OperationResult<UserListResponse>.Ok(new UserListResponse(items, matching.Count, query.Page, query.PageSize, counts, mode));
    }

    public async Task<OperationResult<UserSummary>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null
            ? OperationResult<UserSummary>.NotFound(NotFoundMessage)
            : OperationResult<UserSummary>.Ok(await SummaryAsync(user, await users.GetRolesAsync(user), cancellationToken));
    }

    /// <summary>
    /// An account's page, by its user name (ignoring case): the account, how its password last changed, and the active
    /// records whose owner or internal support contact has its email address, as "Only mine" matches them.
    /// </summary>
    public async Task<OperationResult<UserDetail>> GetDetailAsync(string userName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userName) || await users.FindByNameAsync(userName.Trim()) is not { } user)
        {
            return OperationResult<UserDetail>.NotFound(NotFoundMessage);
        }

        var facts = (await FactsAsync([user.Id], cancellationToken)).GetValueOrDefault(user.Id) ?? new Facts();
        var summary = Summary(user, await users.GetRolesAsync(user), facts);
        var password = facts.Password ?? new UserPasswordResponse(PasswordEvent.Created, facts.Created?.At, facts.Created?.ById, facts.Created?.ByName);
        var settings = (await signInSettings.GetAsync(cancellationToken)).Values;
        var microsoft = new UserMicrosoftDetail(settings.Mode, settings.TenantName, user.LastMicrosoftSignInAt, await LinkHistoryAsync(user.Id, cancellationToken));
        return OperationResult<UserDetail>.Ok(new UserDetail(summary, password, await RecordsWithEmailAsync(user.Email, cancellationToken), microsoft));
    }

    /// <summary>
    /// Unlinks an account from its Microsoft identity (the SSO spec, 3.3): the account links again at its next Microsoft
    /// sign-in, matched by email. Its sessions go on (choice 6: deactivating ends them; unlinking doesn't). Audited as
    /// Unlink, with the Microsoft account it was linked to.
    /// </summary>
    public async Task<OperationResult<UserSummary>> UnlinkMicrosoftAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken) is not { } user)
        {
            return OperationResult<UserSummary>.NotFound(NotFoundMessage);
        }

        var logins = await db.UserLogins.Where(l => l.UserId == id && l.LoginProvider == MicrosoftLogins.Provider).ToListAsync(cancellationToken);
        if (logins.Count == 0)
        {
            return OperationResult<UserSummary>.Conflict($"{user.DisplayName}’s account isn’t linked to Microsoft.");
        }

        // Straight from the table: Identity's RemoveLoginAsync would give the account a new security stamp, which ends its sessions.
        db.UserLogins.RemoveRange(logins);
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = time.GetUtcNow().UtcDateTime,
            UserId = currentUser.UserId,
            UserName = currentUser.DisplayName,
            EntityType = AuditEntityTypes.User,
            EntityId = id.ToString(),
            Action = AuditAction.Unlink,
            Changes = new JsonObject { ["email"] = logins[0].ProviderDisplayName, ["objectId"] = MicrosoftLogins.ObjectIdOf(logins[0].ProviderKey) }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<UserSummary>.Ok(await SummaryAsync(user, await users.GetRolesAsync(user), cancellationToken));
    }

    /// <summary>The account's linking, unlinking and refused Microsoft sign-ins that named it (not its password sign-ins), newest first, from the audit log.</summary>
    private async Task<IReadOnlyList<MicrosoftLinkEventResponse>> LinkHistoryAsync(Guid id, CancellationToken cancellationToken)
    {
        var key = id.ToString();
        var events = await db.AuditEvents.AsNoTracking()
            .Where(e => e.EntityType == AuditEntityTypes.User && e.EntityId == key
                && (e.Action == AuditAction.Link || e.Action == AuditAction.Unlink || e.Action == AuditAction.SignInRefused)
                && !e.Changes.Contains("\"with\":\"password\""))
            .OrderByDescending(e => e.At)
            .ThenByDescending(e => e.Id)
            .Take(MaxLinkHistory)
            .ToListAsync(cancellationToken);
        return events.Select(e =>
            {
                var changes = JsonNode.Parse(e.Changes) as JsonObject ?? [];
                string? Read(string name) => changes[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
                var kind = e.Action switch
                {
                    AuditAction.Link => MicrosoftLinkEventKind.Linked,
                    AuditAction.Unlink => MicrosoftLinkEventKind.Unlinked,
                    _ => MicrosoftLinkEventKind.Refused,
                };
                MicrosoftRefusal? reason = Enum.TryParse<MicrosoftRefusal>(Read("reason"), ignoreCase: true, out var parsed) ? parsed : null;
                // A refusal is recorded as the account it named (sub-project 7), but nobody refused it: Microsoft sign-in did.
                return kind == MicrosoftLinkEventKind.Refused
                    ? new MicrosoftLinkEventResponse(e.At, kind, null, MicrosoftSignIn.RefusalActor, Read("email"), Read("objectId"), reason, Read("linkedObjectId"))
                    : new MicrosoftLinkEventResponse(e.At, kind, e.UserId, e.UserName, Read("email"), Read("objectId"), null, Read("linkedObjectId"));
            })
            .ToList();
    }

    /// <summary>Creates an account. Without a password in the request, VITALS makes one: the result's second part, shown once.</summary>
    public async Task<OperationResult<(UserSummary User, string? Password)>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var userName = request.UserName?.Trim() ?? string.Empty;
        var errors = new List<FieldError>();
        if (userName.Length == 0)
        {
            errors.Add(new FieldError("userName", "Enter a user name."));
        }
        else if (userName.Length > MaxUserNameLength)
        {
            errors.Add(new FieldError("userName", $"Use at most {MaxUserNameLength} characters."));
        }

        var displayName = CheckDisplayName(request.DisplayName, errors);
        var email = CheckEmail(request.Email, errors);
        var roles = CheckRoles(request.Roles, errors);
        var user = new VitalsUser(userName) { DisplayName = displayName, Email = email, IsActive = request.IsActive };
        var made = string.IsNullOrEmpty(request.Password) ? PasswordGenerator.Generate() : null;
        var password = made ?? request.Password!;
        if (made is null)
        {
            errors.AddRange(await PasswordErrorsAsync(user, password, "password"));
        }

        if (errors.Count > 0)
        {
            return OperationResult<(UserSummary, string?)>.Invalid(errors);
        }

        if (await users.FindByNameAsync(userName) is not null)
        {
            return OperationResult<(UserSummary, string?)>.Conflict($"A user named {userName} already exists.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await OneAtATimeAsync(cancellationToken);
        if (await EmailTakenAsync(email, null, cancellationToken) is { } taken)
        {
            return OperationResult<(UserSummary, string?)>.Invalid("email", taken);
        }

        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, password);
        }
        catch (DbUpdateException)
        {
            // Someone created the same name since the check above, and the unique index refused this one. Any other
            // database error is rethrown, never disguised as a conflict.
            db.ChangeTracker.Clear();
            if (await users.FindByNameAsync(userName) is not null)
            {
                return OperationResult<(UserSummary, string?)>.Conflict($"A user named {userName} already exists.");
            }

            throw;
        }

        if (!created.Succeeded)
        {
            return Failure<(UserSummary, string?)>(created, "password", userName);
        }

        var added = await users.AddToRolesAsync(user, roles);
        if (!added.Succeeded)
        {
            return Failure<(UserSummary, string?)>(added, "roles", userName);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<(UserSummary, string?)>.Ok((await SummaryAsync(user, roles, cancellationToken), made));
    }

    public async Task<OperationResult<UserSummary>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new List<FieldError>();
        var displayName = CheckDisplayName(request.DisplayName, errors);
        var email = CheckEmail(request.Email, errors);
        var roles = CheckRoles(request.Roles, errors);
        if (errors.Count > 0)
        {
            return OperationResult<UserSummary>.Invalid(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await OneAtATimeAsync(cancellationToken);
        if (await users.FindByIdAsync(id.ToString()) is not { } user)
        {
            return OperationResult<UserSummary>.NotFound(NotFoundMessage);
        }

        var current = Roles.Ordered(await users.GetRolesAsync(user));
        if (user.Id == currentUser.UserId && user.IsActive && !request.IsActive)
        {
            return OperationResult<UserSummary>.Conflict(OwnAccountMessage);
        }

        if (user.Id == currentUser.UserId && current.Contains(Roles.Administrator) && !roles.Contains(Roles.Administrator))
        {
            return OperationResult<UserSummary>.Conflict(OwnRoleMessage);
        }

        var staysAdministrator = request.IsActive && roles.Contains(Roles.Administrator);
        if (user.IsActive && current.Contains(Roles.Administrator) && !staysAdministrator && !await AnotherActiveAdministratorAsync(user.Id))
        {
            return OperationResult<UserSummary>.Conflict(LastAdministratorMessage);
        }

        // An address the account already had is kept even if another account has it too (from before addresses were unique).
        if (!string.Equals(user.NormalizedEmail, email is null ? null : users.NormalizeEmail(email), StringComparison.Ordinal)
            && await EmailTakenAsync(email, user.Id, cancellationToken) is { } taken)
        {
            return OperationResult<UserSummary>.Invalid("email", taken);
        }

        var deactivated = user.IsActive && !request.IsActive;
        user.DisplayName = displayName;
        user.Email = email;
        user.IsActive = request.IsActive;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return Failure<UserSummary>(updated, "displayName", user.UserName!);
        }

        var removed = current.Except(roles).ToList();
        var added = roles.Except(current).ToList();
        if (removed.Count > 0 && await users.RemoveFromRolesAsync(user, removed) is { Succeeded: false } removeFailed)
        {
            return Failure<UserSummary>(removeFailed, "roles", user.UserName!);
        }

        if (added.Count > 0 && await users.AddToRolesAsync(user, added) is { Succeeded: false } addFailed)
        {
            return Failure<UserSummary>(addFailed, "roles", user.UserName!);
        }

        // A new security stamp ends the user's open sessions on their next request.
        if (deactivated)
        {
            await users.UpdateSecurityStampAsync(user);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<UserSummary>.Ok(await SummaryAsync(user, roles, cancellationToken));
    }

    /// <summary>
    /// Sets a new password, ends the user's sessions and clears any lockout. An administrator can take over an account
    /// this way, so every reset is audited as PasswordReset (without the password or its hash). Without
    /// <paramref name="newPassword"/>, VITALS makes one and returns it, once; with one, the result is null.
    /// </summary>
    public async Task<OperationResult<PasswordResetResponse>> ResetPasswordAsync(Guid id, string? newPassword, CancellationToken cancellationToken = default)
    {
        var made = string.IsNullOrEmpty(newPassword) ? PasswordGenerator.Generate() : null;
        var password = made ?? newPassword!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await users.FindByIdAsync(id.ToString()) is not { } user)
        {
            return OperationResult<PasswordResetResponse>.NotFound(NotFoundMessage);
        }

        // A reset of your own account would end your own session without asking for your password: Change your password does it properly.
        if (user.Id == currentUser.UserId)
        {
            return OperationResult<PasswordResetResponse>.Conflict(OwnResetMessage);
        }

        var errors = await PasswordErrorsAsync(user, password, "newPassword");
        if (errors.Count > 0)
        {
            return OperationResult<PasswordResetResponse>.Invalid(errors);
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        db.Audit.Label(user, AuditAction.PasswordReset);
        var reset = await users.ResetPasswordAsync(user, token, password);
        if (!reset.Succeeded)
        {
            return Failure<PasswordResetResponse>(reset, "newPassword", user.UserName!);
        }

        if (await users.SetLockoutEndDateAsync(user, null) is { Succeeded: false } unlocked)
        {
            return Failure<PasswordResetResponse>(unlocked, "newPassword", user.UserName!);
        }

        if (await users.ResetAccessFailedCountAsync(user) is { Succeeded: false } counted)
        {
            return Failure<PasswordResetResponse>(counted, "newPassword", user.UserName!);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<PasswordResetResponse>.Ok(new PasswordResetResponse(made));
    }

    /// <summary>
    /// The signed-in person changes their own password, giving the current one first. A wrong current password counts
    /// towards the sign-in lockout, so a session left open can't be used to guess it. Identity gives the account a new
    /// security stamp, which ends every other session; the endpoint signs this one in again. Audited as a change to the
    /// account, by its owner, with the password redacted.
    /// </summary>
    public async Task<OperationResult<Guid>> ChangeOwnPasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new List<FieldError>();
        if (string.IsNullOrEmpty(request.CurrentPassword))
        {
            errors.Add(new FieldError("currentPassword", "Enter your current password."));
        }

        if (string.IsNullOrEmpty(request.NewPassword))
        {
            errors.Add(new FieldError("newPassword", "Enter a new password."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<Guid>.Invalid(errors);
        }

        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
        {
            return OperationResult<Guid>.NotFound(NotFoundMessage);
        }

        var check = await signIn.CheckPasswordSignInAsync(user, request.CurrentPassword, lockoutOnFailure: true);
        if (check.IsLockedOut)
        {
            return OperationResult<Guid>.Invalid("currentPassword", LockedOutMessage);
        }

        if (!check.Succeeded)
        {
            return OperationResult<Guid>.Invalid("currentPassword", WrongCurrentPasswordMessage);
        }

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            return OperationResult<Guid>.Invalid("newPassword", SamePasswordMessage);
        }

        errors.AddRange(await PasswordErrorsAsync(user, request.NewPassword, "newPassword"));
        if (errors.Count > 0)
        {
            return OperationResult<Guid>.Invalid(errors);
        }

        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        return changed.Succeeded ? OperationResult<Guid>.Ok(user.Id) : Failure<Guid>(changed, "newPassword", user.UserName!);
    }

    /// <summary>The active Administrators by name: who to ask when something needs one.</summary>
    public async Task<IReadOnlyList<AdministratorResponse>> AdministratorsAsync(CancellationToken cancellationToken = default)
    {
        var administrator = users.NormalizeName(Roles.Administrator);
        var found = await (
                from user in db.Users.AsNoTracking()
                join userRole in db.UserRoles on user.Id equals userRole.UserId
                join role in db.Roles on userRole.RoleId equals role.Id
                where role.NormalizedName == administrator && user.IsActive
                select new { user.Id, user.DisplayName, user.Email })
            .ToListAsync(cancellationToken);
        return found
            .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(a => new AdministratorResponse(a.Id, a.DisplayName, a.Email))
            .ToList();
    }

    /// <summary>
    /// Changes to accounts run one at a time: each first writes the Administrator role row, so a second change waits for
    /// this transaction to finish. Two administrators demoting each other at the same moment then cannot both pass the
    /// last-administrator check, and two accounts can't take the same email address at once. Nothing else writes that
    /// row, and its stamp only guards edits to the role itself.
    /// </summary>
    private async Task OneAtATimeAsync(CancellationToken cancellationToken)
    {
        var administrator = users.NormalizeName(Roles.Administrator);
        await db.Roles
            .Where(r => r.NormalizedName == administrator)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.ConcurrencyStamp, Guid.NewGuid().ToString()), cancellationToken);
    }

    /// <summary>Why <paramref name="email"/> can't be used: another account has it, whatever its capitals. Null when it is free.</summary>
    private async Task<string?> EmailTakenAsync(string? email, Guid? except, CancellationToken cancellationToken)
    {
        if (email is null)
        {
            return null;
        }

        var normalized = users.NormalizeEmail(email);
        var other = await db.Users.AsNoTracking()
            .Where(u => u.NormalizedEmail == normalized && u.Id != except)
            .OrderBy(u => u.Id)
            .Select(u => new { u.DisplayName, u.Email })
            .FirstOrDefaultAsync(cancellationToken);
        return other is null ? null : $"{other.DisplayName}’s account already uses {other.Email}. Capitals don’t count: each account needs its own address.";
    }

    private static string CheckDisplayName(string? value, List<FieldError> errors)
    {
        var displayName = value?.Trim() ?? string.Empty;
        if (displayName.Length == 0)
        {
            errors.Add(new FieldError("displayName", "Enter a display name."));
        }
        else if (displayName.Length > ColumnLengths.UserName)
        {
            errors.Add(new FieldError("displayName", $"Use at most {ColumnLengths.UserName} characters."));
        }

        return displayName;
    }

    /// <summary>
    /// The account's email address, trimmed, or null when it is empty. Set directly rather than with Identity's
    /// <c>SetEmailAsync</c>, which would also change the security stamp and so sign the user out everywhere.
    /// </summary>
    private static string? CheckEmail(string? value, List<FieldError> errors)
    {
        var email = value?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            return null;
        }

        if (email.Length > MaxEmailLength)
        {
            errors.Add(new FieldError("email", $"Use at most {MaxEmailLength} characters."));
        }
        else if (!Validators.IsEmail(email))
        {
            errors.Add(new FieldError("email", "Enter a valid email address."));
        }

        return email;
    }

    private static IReadOnlyList<string> CheckRoles(IReadOnlyList<string?>? values, List<FieldError> errors)
    {
        if (values is null || values.Count == 0)
        {
            errors.Add(new FieldError("roles", "Choose at least one role."));
            return [];
        }

        for (var i = 0; i < values.Count; i++)
        {
            if (Roles.Canonical(values[i]) is null)
            {
                errors.Add(new FieldError($"roles[{i}]", $"'{Shortened(values[i])}' is not a role. Choose Reader, Editor or Administrator."));
            }
        }

        return Roles.Ordered(values);
    }

    /// <summary>A value echoed in a message is cut to 50 characters, so a huge request cannot make a huge response.</summary>
    private static string Shortened(string? value)
    {
        const int limit = 50;
        if (value is null || value.Length <= limit)
        {
            return value ?? string.Empty;
        }

        // Never cut between the two halves of a surrogate pair.
        var length = char.IsHighSurrogate(value[limit - 1]) ? limit - 1 : limit;
        return value[..length] + "…";
    }

    private async Task<List<FieldError>> PasswordErrorsAsync(VitalsUser user, string password, string path)
    {
        var errors = new List<FieldError>();
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, password);
            errors.AddRange(result.Errors.Select(e => new FieldError(path, e.Description)));
        }

        return errors;
    }

    private async Task<bool> AnotherActiveAdministratorAsync(Guid userId) =>
        (await users.GetUsersInRoleAsync(Roles.Administrator)).Any(u => u.IsActive && u.Id != userId);

    private async Task<Dictionary<Guid, List<string>>> RolesByUserAsync(CancellationToken cancellationToken)
    {
        var pairs = await (
                from userRole in db.UserRoles
                join role in db.Roles on userRole.RoleId equals role.Id
                select new { userRole.UserId, role.Name })
            .ToListAsync(cancellationToken);
        return pairs.GroupBy(p => p.UserId).ToDictionary(g => g.Key, g => g.Select(p => p.Name!).ToList());
    }

    private async Task<UserSummary> SummaryAsync(VitalsUser user, IEnumerable<string> roles, CancellationToken cancellationToken) =>
        Summary(user, roles, (await FactsAsync([user.Id], cancellationToken)).GetValueOrDefault(user.Id));

    private UserSummary Summary(VitalsUser user, IEnumerable<string> roles, Facts? facts) => new(
        user.Id,
        user.UserName!,
        user.DisplayName,
        user.Email,
        Roles.Ordered(roles),
        user.IsActive,
        user.LockoutEnd is { } end && end > time.GetUtcNow() ? end.UtcDateTime : null,
        user.LastSignInAt,
        facts?.Created,
        user.IsActive ? null : facts?.Deactivated,
        facts?.Link,
        user.LastSignInWith,
        facts?.Link is null ? facts?.Unlinked : null);

    /// <summary>
    /// What the audit log says about these accounts: when each was created and by whom, its last deactivation, and its
    /// password's last change (a reset by an Administrator, or a change by its owner; a change at sign-in, when Identity
    /// re-hashes a password, is no one's and isn't counted), when it was linked to Microsoft or last unlinked; and its
    /// Microsoft link. Two queries for the page.
    /// </summary>
    private async Task<Dictionary<Guid, Facts>> FactsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var keys = ids.Select(id => id.ToString()).ToList();
        var events = await db.AuditEvents
            .AsNoTracking()
            .Where(e => e.EntityType == AuditEntityTypes.User && keys.Contains(e.EntityId)
                && (e.Action == AuditAction.Create || e.Action == AuditAction.PasswordReset || e.Action == AuditAction.Link || e.Action == AuditAction.Unlink
                    || (e.Action == AuditAction.Update && (e.Changes.Contains("\"isActive\"") || e.Changes.Contains("\"password\"")))))
            .Select(e => new { e.EntityId, e.At, e.UserId, e.UserName, e.Action, e.Changes })
            .ToListAsync(cancellationToken);
        var facts = new Dictionary<Guid, Facts>();
        foreach (var e in events.OrderBy(e => e.At))
        {
            var id = Guid.Parse(e.EntityId);
            var fact = facts.TryGetValue(id, out var found) ? found : facts[id] = new Facts();
            var change = new UserChange(e.At, e.UserId, e.UserName);
            if (e.Action == AuditAction.Create)
            {
                fact.Created = change;
                continue;
            }

            if (e.Action is AuditAction.Link or AuditAction.Unlink)
            {
                fact.LinkedAt = e.Action == AuditAction.Link ? e.At : null;
                fact.Unlinked = e.Action == AuditAction.Unlink ? change : fact.Unlinked;
                continue;
            }

            if (e.Action == AuditAction.PasswordReset)
            {
                fact.Password = new UserPasswordResponse(PasswordEvent.Reset, e.At, e.UserId, e.UserName);
                continue;
            }

            var changes = JsonNode.Parse(e.Changes) as JsonObject;
            if (changes?["isActive"]?["new"] is JsonValue active && active.TryGetValue<bool>(out var isActive) && !isActive)
            {
                fact.Deactivated = change;
            }

            if (changes?.ContainsKey("password") == true && e.UserId == id)
            {
                fact.Password = new UserPasswordResponse(PasswordEvent.Changed, e.At, e.UserId, e.UserName);
            }
        }

        var links = await db.UserLogins.AsNoTracking()
            .Where(l => l.LoginProvider == MicrosoftLogins.Provider && ids.Contains(l.UserId))
            .Select(l => new { l.UserId, l.ProviderKey, l.ProviderDisplayName })
            .ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            var fact = facts.TryGetValue(link.UserId, out var found) ? found : facts[link.UserId] = new Facts();
            fact.Link = new UserMicrosoftLink(link.ProviderDisplayName, MicrosoftLogins.ObjectIdOf(link.ProviderKey), fact.LinkedAt);
        }

        return facts;
    }

    /// <summary>The active records whose owner or internal support contact has <paramref name="email"/>, ignoring case: what "Only mine" matches.</summary>
    private async Task<IReadOnlyList<UserRecordResponse>> RecordsWithEmailAsync(string? email, CancellationToken cancellationToken)
    {
        var address = email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(address))
        {
            return [];
        }

        var rows = await (
                from contact in db.RecordContacts.AsNoTracking()
                join record in db.Records on contact.RecordId equals record.Id
                join system in db.Records on contact.SystemId equals system.Id
                where contact.Email == address && contact.Role != RecordContactRole.External && !record.IsArchived
                select new { record.Id, IsSystem = record.Id == system.Id, record.Name, SystemId = system.Id, SystemName = system.Name, contact.Role })
            .ToListAsync(cancellationToken);
        return rows
            .GroupBy(r => r.Id)
            .Select(g => new UserRecordResponse(
                g.Key,
                g.First().IsSystem ? RecordKind.System : RecordKind.Component,
                g.First().Name,
                g.First().SystemId,
                g.First().SystemName,
                g.Select(r => r.Role).Distinct().Order().ToList()))
            .OrderBy(r => r.SystemName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Kind)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxRecords)
            .ToList();
    }

    /// <summary>What the audit log says about one account (see <see cref="FactsAsync"/>).</summary>
    private sealed class Facts
    {
        public UserChange? Created { get; set; }

        public UserChange? Deactivated { get; set; }

        public UserPasswordResponse? Password { get; set; }

        /// <summary>When the account was last linked to Microsoft (null after an unlinking).</summary>
        public DateTime? LinkedAt { get; set; }

        public UserChange? Unlinked { get; set; }

        public UserMicrosoftLink? Link { get; set; }
    }

    /// <summary>Identity's own refusals: a duplicate name or a concurrent change is a conflict; anything else is invalid at <paramref name="path"/>.</summary>
    private static OperationResult<T> Failure<T>(IdentityResult result, string path, string userName)
        where T : notnull
    {
        var codes = result.Errors.Select(e => e.Code).ToList();
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return OperationResult<T>.Conflict($"A user named {userName} already exists.");
        }

        if (codes.Contains(nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            return OperationResult<T>.Conflict(ChangedMessage);
        }

        return OperationResult<T>.Invalid(result.Errors
            .Select(e => new FieldError(e.Code.Contains("UserName", StringComparison.Ordinal) ? "userName" : path, e.Description))
            .ToList());
    }
}
