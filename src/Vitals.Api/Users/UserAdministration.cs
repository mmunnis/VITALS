using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Users;

/// <summary>
/// Administrators manage local accounts (spec 5, Users). Users are never deleted, only deactivated, and VITALS always
/// keeps at least one active Administrator. Each change runs in one transaction, and updates run one at a time. The
/// audit interceptor records every change to an account and its roles, never a password or its hash.
/// </summary>
public sealed class UserAdministration(UserManager<VitalsUser> users, VitalsDbContext db, TimeProvider time)
{
    public const int MaxPageSize = 200;
    public const int MaxUserNameLength = 256;

    /// <summary>Identity's own column length for an email address.</summary>
    public const int MaxEmailLength = 256;
    public const string LastAdministratorMessage = "VITALS needs at least one active administrator. Make another user an administrator first.";
    public const string NotFoundMessage = "This user does not exist.";
    public const string ChangedMessage = "Someone else changed this user. Reload and try again.";

    public async Task<OperationResult<PagedResult<UserSummary>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var errors = new List<FieldError>();
        if (page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<UserSummary>>.Invalid(errors);
        }

        // A few dozen accounts: read them all and sort in memory, so text compares the same way on every database.
        var all = await db.Users.AsNoTracking().ToListAsync(cancellationToken);
        var roles = await RolesByUserAsync(cancellationToken);
        var ordered = all
            .OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(u => u.UserName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var items = ordered
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .Select(u => Summary(u, roles.GetValueOrDefault(u.Id, [])))
            .ToList();
        return OperationResult<PagedResult<UserSummary>>.Ok(new PagedResult<UserSummary>(items, ordered.Count, page, pageSize));
    }

    public async Task<OperationResult<UserSummary>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null
            ? OperationResult<UserSummary>.NotFound(NotFoundMessage)
            : OperationResult<UserSummary>.Ok(Summary(user, await users.GetRolesAsync(user)));
    }

    public async Task<OperationResult<UserSummary>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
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
        if (string.IsNullOrEmpty(request.Password))
        {
            errors.Add(new FieldError("password", "Enter a password."));
        }
        else
        {
            errors.AddRange(await PasswordErrorsAsync(user, request.Password, "password"));
        }

        if (errors.Count > 0)
        {
            return OperationResult<UserSummary>.Invalid(errors);
        }

        if (await users.FindByNameAsync(userName) is not null)
        {
            return OperationResult<UserSummary>.Conflict($"A user named {userName} already exists.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException)
        {
            // Someone created the same name since the check above, and the unique index refused this one. Any other
            // database error is rethrown, never disguised as a conflict.
            db.ChangeTracker.Clear();
            if (await users.FindByNameAsync(userName) is not null)
            {
                return OperationResult<UserSummary>.Conflict($"A user named {userName} already exists.");
            }

            throw;
        }

        if (!created.Succeeded)
        {
            return Failure<UserSummary>(created, "password", userName);
        }

        var added = await users.AddToRolesAsync(user, roles);
        if (!added.Succeeded)
        {
            return Failure<UserSummary>(added, "roles", userName);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<UserSummary>.Ok(Summary(user, roles));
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

        // Updates run one at a time: each first writes the Administrator role row, so a second update waits for this
        // transaction to finish. Two administrators demoting each other at the same moment then cannot both pass the
        // check below. Nothing else writes that row, and its stamp only guards edits to the role itself.
        var administrator = users.NormalizeName(Roles.Administrator);
        await db.Roles
            .Where(r => r.NormalizedName == administrator)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.ConcurrencyStamp, Guid.NewGuid().ToString()), cancellationToken);

        if (await users.FindByIdAsync(id.ToString()) is not { } user)
        {
            return OperationResult<UserSummary>.NotFound(NotFoundMessage);
        }

        var current = Roles.Ordered(await users.GetRolesAsync(user));
        var staysAdministrator = request.IsActive && roles.Contains(Roles.Administrator);
        if (user.IsActive && current.Contains(Roles.Administrator) && !staysAdministrator && !await AnotherActiveAdministratorAsync(user.Id))
        {
            return OperationResult<UserSummary>.Conflict(LastAdministratorMessage);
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
        return OperationResult<UserSummary>.Ok(Summary(user, roles));
    }

    /// <summary>
    /// Sets a new password, ends the user's sessions and clears any lockout. An administrator can take over an account
    /// this way, so every reset is audited as PasswordReset (without the password or its hash).
    /// </summary>
    public async Task<OperationResult<Guid>> ResetPasswordAsync(Guid id, string? newPassword, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(newPassword))
        {
            return OperationResult<Guid>.Invalid("newPassword", "Enter a password.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await users.FindByIdAsync(id.ToString()) is not { } user)
        {
            return OperationResult<Guid>.NotFound(NotFoundMessage);
        }

        var errors = await PasswordErrorsAsync(user, newPassword, "newPassword");
        if (errors.Count > 0)
        {
            return OperationResult<Guid>.Invalid(errors);
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        db.Audit.Label(user, AuditAction.PasswordReset);
        var reset = await users.ResetPasswordAsync(user, token, newPassword);
        if (!reset.Succeeded)
        {
            return Failure<Guid>(reset, "newPassword", user.UserName!);
        }

        if (await users.SetLockoutEndDateAsync(user, null) is { Succeeded: false } unlocked)
        {
            return Failure<Guid>(unlocked, "newPassword", user.UserName!);
        }

        if (await users.ResetAccessFailedCountAsync(user) is { Succeeded: false } counted)
        {
            return Failure<Guid>(counted, "newPassword", user.UserName!);
        }

        await transaction.CommitAsync(cancellationToken);
        return OperationResult<Guid>.Ok(user.Id);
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

    private UserSummary Summary(VitalsUser user, IEnumerable<string> roles) => new(
        user.Id,
        user.UserName!,
        user.DisplayName,
        user.Email,
        Roles.Ordered(roles),
        user.IsActive,
        user.LockoutEnd is { } end && end > time.GetUtcNow() ? end.UtcDateTime : null,
        user.LastSignInAt);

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
