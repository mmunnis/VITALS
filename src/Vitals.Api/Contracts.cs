using System.Text.Json.Nodes;

namespace Vitals.Api.Contracts;

public sealed record HealthResponse(string Status);

/// <param name="SettingsSchema">JSON Schema of the type's per-field settings (spec 4.4), for the template editor.</param>
public sealed record FieldTypeSummary(string Key, string DisplayName, string Description, bool IsSensitive, bool IsScalar, JsonNode SettingsSchema);
