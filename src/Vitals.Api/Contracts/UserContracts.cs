using Vitals.Api.Auth;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Settings;

namespace Vitals.Api.Contracts;

/// <summary>Something done to an account: when (UTC), and who did it (no id when VITALS did it itself, at installation).</summary>
public sealed record UserChange(DateTime At, Guid? ById, string ByName);

/// <summary>
/// One page of the accounts register, filtered, with <see cref="Counts"/> over every account whatever the filters (the
/// register's strip and its role filter), and how people sign in now (<see cref="SignInMode"/>).
/// </summary>
public sealed record UserListResponse(IReadOnlyList<UserSummary> Items, int Total, int Page, int PageSize, UserCounts Counts, AuthMode SignInMode);

/// <summary>
/// How many accounts there are in all: active and deactivated, locked out, without an email, by their highest role, and
/// the active ones linked to Microsoft.
/// </summary>
public sealed record UserCounts(int Accounts, int Active, int Deactivated, int LockedOut, int WithoutEmail, int Readers, int Editors, int Administrators, int Linked);

/// <summary>An account's link to Microsoft: the email Microsoft gave when it was linked, the Entra object ID, and when (from the audit log).</summary>
public sealed record UserMicrosoftLink(string? Email, string ObjectId, DateTime? LinkedAt);

/// <summary>What happened to an account's Microsoft link: linked at a first Microsoft sign-in, unlinked by an Administrator, or a Microsoft sign-in that named it was refused.</summary>
public enum MicrosoftLinkEventKind
{
    Linked,
    Unlinked,
    Refused,
}

/// <summary>
/// One entry of an account's link history, from the audit log: when, what, who (the person, for a link; the
/// Administrator, for an unlinking; nobody, for a refusal), the Microsoft account it was about, and why a refusal was.
/// </summary>
/// <param name="LinkedObjectId">For a refusal because the account is linked to another Microsoft identity: that identity's object ID.</param>
public sealed record MicrosoftLinkEventResponse(DateTime At, MicrosoftLinkEventKind Kind, Guid? ById, string ByName, string? Email, string? ObjectId, MicrosoftRefusal? Reason, string? LinkedObjectId);

/// <summary>An account's Microsoft sign-in: the mode now, the tenant's name, its last Microsoft sign-in, and its link history (newest first, at most 20).</summary>
public sealed record UserMicrosoftDetail(AuthMode Mode, string? TenantName, DateTime? LastSignInAt, IReadOnlyList<MicrosoftLinkEventResponse> History);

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

/// <summary>An account's page: the account, its password's last change, the active records with its email (at most 50), and its Microsoft sign-in.</summary>
public sealed record UserDetail(UserSummary User, UserPasswordResponse Password, IReadOnlyList<UserRecordResponse> Records, UserMicrosoftDetail Microsoft);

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
/// (Reader, Editor, Administrator; any of them); status (<c>active</c>, <c>deactivated</c> or <c>lockedOut</c>);
/// <c>with</c> or <c>without</c> an email address; and <c>linked</c> or <c>notLinked</c> to Microsoft.
/// </summary>
public sealed record UserQuery(int Page, int PageSize, string? Q, IReadOnlyList<string>? Role, string? Status, string? Email, string? Microsoft = null);

/// <summary>The record a change was about. A component carries its system's id and name; an archived record says so.</summary>
public sealed record UserActivityRecordResponse(Guid Id, RecordKind Kind, string Name, Guid SystemId, string SystemName, bool IsArchived);

/// <summary>
/// One change an account made, newest first (the events one save wrote are one change). <see cref="EntityType"/> is the
/// audit log's (an account's roles count as <c>User</c>, a template's versions as <c>Template</c>).
/// </summary>
/// <param name="Record">The system or component it was about, when it was about one.</param>
/// <param name="Subject">What it was about, in words: a knowledge entry ("KB-0047 Payroll export fails"), a file's name, a link ("Harbor HR depends on Riverton ERP"), a secret's name, an account's or a template's name, a setting ("Organization name"), a lookup list ("System classes").</param>
/// <param name="SubjectKey">What the screens link with: a knowledge entry's id, an account's user name, a setting's key, a lookup category, a template's id.</param>
/// <param name="Detail">More about it: the sections a record's change touched ("Identity and Environments"), an export's format, a review's note, a new account's role, a setting's new value.</param>
public sealed record UserActivityResponse(DateTime At, AuditAction Action, string EntityType, UserActivityRecordResponse? Record, string? Subject, string? SubjectKey, string? Detail);

/// <summary>A record that gives the suggested address for the account's name, as its owner or an internal support contact.</summary>
public sealed record SuggestedEmailRecordResponse(Guid Id, RecordKind Kind, string Name, string SystemName, RecordContactRole Role);

/// <summary>The address the account's active records give for its name, and those records (at most 50); nothing when there is none, another account has it, or the account has an address.</summary>
public sealed record SuggestedEmailResponse(string? Email, IReadOnlyList<SuggestedEmailRecordResponse> Records);
