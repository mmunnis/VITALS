using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitals.Core;

/// <summary>JSON options shared by every stored VITALS document (camelCase, nulls omitted).</summary>
public static class VitalsJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
