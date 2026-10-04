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
