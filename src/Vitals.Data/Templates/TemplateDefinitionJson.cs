using System.Text.Json;
using Vitals.Core;
using Vitals.Core.Templates;

namespace Vitals.Data.Templates;

/// <summary>Reads and writes TemplateVersions.Definition with the shared <see cref="VitalsJson.Options"/>.</summary>
internal static class TemplateDefinitionJson
{
    public static string Serialize(TemplateDefinition definition) => JsonSerializer.Serialize(definition, VitalsJson.Options);

    public static TemplateDefinition Deserialize(string json) =>
        JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options) ?? new TemplateDefinition();
}
