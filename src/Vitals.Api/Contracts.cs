using System.Text.Json.Nodes;

namespace Vitals.Api.Contracts;

public sealed record HealthResponse(string Status);

/// <param name="SettingsSchema">JSON Schema of the type's per-field settings (spec 4.4), for the template editor.</param>
public sealed record FieldTypeSummary(string Key, string DisplayName, string Description, bool IsSensitive, bool IsScalar, JsonNode SettingsSchema);

public sealed record LoginRequest
{
    public required string UserName { get; init; }

    public required string Password { get; init; }
}

/// <param name="Email">The account's email address, or null: "Only mine" and the test email use it.</param>
/// <param name="Roles">Every role the user has, including the ones their highest role implies (an Administrator is also an Editor and a Reader), lowest first.</param>
public sealed record MeResponse(Guid Id, string UserName, string DisplayName, string? Email, IReadOnlyList<string> Roles);

/// <param name="Email">The account's email address, or null: the dashboard's "Only mine" matches it against owners and internal contacts.</param>
/// <param name="Roles">The roles assigned to the user, lowest first.</param>
/// <param name="LockedOutUntil">Set while too many failed sign-ins keep the user out (UTC).</param>
/// <param name="LastSignInAt">When the user last signed in (UTC), or null if they never have.</param>
/// <param name="Created">When the account was created and by whom (by no one when VITALS made it at installation), from the audit log; null if it isn't there.</param>
/// <param name="Deactivated">For a deactivated account, when and by whom, from the audit log; null otherwise.</param>
/// <param name="Microsoft">The account's link to Microsoft, or null when it has none.</param>
/// <param name="LastSignInWith">How the user last signed in (password or microsoft), or null when VITALS doesn't know.</param>
/// <param name="Unlinked">For an account without a link, its last unlinking, when and by whom; null otherwise.</param>
public sealed record UserSummary(
    Guid Id,
    string UserName,
    string DisplayName,
    string? Email,
    IReadOnlyList<string> Roles,
    bool IsActive,
    DateTime? LockedOutUntil,
    DateTime? LastSignInAt,
    UserChange? Created,
    UserChange? Deactivated,
    UserMicrosoftLink? Microsoft,
    Vitals.Data.Entities.SignInMethod? LastSignInWith,
    UserChange? Unlinked);

public sealed record CreateUserRequest
{
    public required string UserName { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>Optional. The dashboard's "Only mine" matches it against owners and internal contacts, ignoring case. No other account may use it.</summary>
    public string? Email { get; init; }

    /// <summary>Optional: without one, VITALS makes a password and the response carries it, once.</summary>
    public string? Password { get; init; }

    /// <summary>At least one of Reader, Editor and Administrator.</summary>
    public required IReadOnlyList<string> Roles { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed record UpdateUserRequest
{
    public required string DisplayName { get; init; }

    /// <summary>The account's email address; null or empty clears it.</summary>
    public required string? Email { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    public required bool IsActive { get; init; }
}

public sealed record ResetPasswordRequest
{
    /// <summary>Optional: without one, VITALS makes a password and the response carries it, once.</summary>
    public string? NewPassword { get; init; }
}
