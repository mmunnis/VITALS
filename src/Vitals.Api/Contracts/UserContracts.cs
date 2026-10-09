using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>Something done to an account: when (UTC), and who did it (no id when VITALS did it itself, at installation).</summary>
public sealed record UserChange(DateTime At, Guid? ById, string ByName);

/// <summary>
/// One page of the accounts register, filtered, with <see cref="Counts"/> over every account whatever the filters (the
/// register's strip and its role filter).
/// </summary>
public sealed record UserListResponse(IReadOnlyList<UserSummary> Items, int Total, int Page, int PageSize, UserCounts Counts);

/// <summary>How many accounts there are in all: active and deactivated, locked out, without an email, and by their highest role.</summary>
public sealed record UserCounts(int Accounts, int Active, int Deactivated, int LockedOut, int WithoutEmail, int Readers, int Editors, int Administrators);

/// <summary>How the account's password came to be: set when it was created, reset by an Administrator, or changed by its owner.</summary>
public enum PasswordEvent
{
    Created,
    Reset,
    Changed,
}

/// <summary>The account's password's last change: what it was, when and by whom (null when the audit log doesn't say).</summary>
public sealed record UserPasswordResponse(PasswordEvent Event, DateTime? At, Guid? ById, string? ByName);

/// <summary>
/// A record whose owner or internal support contact has the account's email address: what "Only mine" matches. A
/// component carries its system's id and name.
/// </summary>
public sealed record UserRecordResponse(Guid Id, RecordKind Kind, string Name, Guid SystemId, string SystemName, IReadOnlyList<RecordContactRole> Roles);

/// <summary>An account's page: the account, its password's last change, and the active records with its email (at most 50).</summary>
public sealed record UserDetail(UserSummary User, UserPasswordResponse Password, IReadOnlyList<UserRecordResponse> Records);

/// <summary>
/// A new account (<see cref="UserSummary"/>'s members), with the password VITALS made for it. <see cref="Password"/> is
/// null when the request gave one. It is sent once, never stored as it is, and never readable again.
/// </summary>
public sealed record CreatedUserResponse(
    Guid Id,
    string UserName,
    string DisplayName,
    string? Email,
    IReadOnlyList<string> Roles,
    bool IsActive,
    DateTime? LockedOutUntil,
    DateTime? LastSignInAt,
    string? Password)
{
    public static CreatedUserResponse From(UserSummary user, string? password) =>
        new(user.Id, user.UserName, user.DisplayName, user.Email, user.Roles, user.IsActive, user.LockedOutUntil, user.LastSignInAt, password);
}

/// <param name="Password">The password VITALS made, or null when the request gave one. Sent once, never readable again.</param>
public sealed record PasswordResetResponse(string? Password);

/// <summary>The signed-in person's own password change (the account menu's "Change your password").</summary>
public sealed record ChangePasswordRequest
{
    public required string CurrentPassword { get; init; }

    public required string NewPassword { get; init; }
}

/// <summary>An active Administrator: who to ask when something needs an Administrator.</summary>
public sealed record AdministratorResponse(Guid Id, string DisplayName, string? Email);

/// <summary>
/// The accounts register's filters: text in the name, user name or email (at most 100 characters); highest roles
/// (Reader, Editor, Administrator; any of them); status (<c>active</c>, <c>deactivated</c> or <c>lockedOut</c>); and
/// <c>with</c> or <c>without</c> an email address.
/// </summary>
public sealed record UserQuery(int Page, int PageSize, string? Q, IReadOnlyList<string>? Role, string? Status, string? Email);
