namespace Vitals.Api.Contracts;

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
