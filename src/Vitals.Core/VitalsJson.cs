using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitals.Core;

/// <summary>
/// JSON options shared by every stored VITALS document (camelCase, nulls omitted, enums as camelCase strings).
/// The API writes its JSON with the same enum rule (<see cref="CreateEnumConverter"/>).
/// </summary>
public static class VitalsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { CreateEnumConverter() },
    };

    /// <summary>Enums as camelCase strings ("certificate", "externalId"). Numbers are rejected on read.</summary>
    public static JsonStringEnumConverter CreateEnumConverter() => new(JsonNamingPolicy.CamelCase, allowIntegerValues: false);
}
