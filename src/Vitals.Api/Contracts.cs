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

/// <param name="Roles">Every role the user has, including the ones their highest role implies (an Administrator is also an Editor and a Reader), lowest first.</param>
public sealed record MeResponse(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles);

/// <param name="Roles">The roles assigned to the user, lowest first.</param>
/// <param name="LockedOutUntil">Set while too many failed sign-ins keep the user out (UTC).</param>
public sealed record UserSummary(Guid Id, string UserName, string DisplayName, IReadOnlyList<string> Roles, bool IsActive, DateTime? LockedOutUntil);

public sealed record CreateUserRequest
{
    public required string UserName { get; init; }

    public required string DisplayName { get; init; }

    public required string Password { get; init; }

    /// <summary>At least one of Reader, Editor and Administrator.</summary>
    public required IReadOnlyList<string> Roles { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed record UpdateUserRequest
{
    public required string DisplayName { get; init; }

    public required IReadOnlyList<string> Roles { get; init; }

    public required bool IsActive { get; init; }
}

public sealed record ResetPasswordRequest
{
    public required string NewPassword { get; init; }
}
