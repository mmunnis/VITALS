using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>The JSON definition stored in TemplateVersions.Definition.</summary>
public sealed record TemplateDefinition
{
    public IReadOnlyList<SectionDefinition> Sections { get; init; } = [];

    public IReadOnlyList<FieldDefinition> Fields { get; init; } = [];
}
