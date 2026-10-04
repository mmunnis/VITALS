using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Templates;

namespace Vitals.Api.Contracts;

/// <summary>A template in the templates list.</summary>
public sealed record TemplateSummaryResponse(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy)
{
    public static TemplateSummaryResponse From(TemplateSummary t) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy);
}

/// <summary>
/// A template with the definition of its current version: its sections and fields (spec 4.2). The core sections and
/// fields every template has are not listed unless the definition overrides them.
/// </summary>
public sealed record TemplateResponse(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy,
    IReadOnlyList<SectionDefinition> Sections,
    IReadOnlyList<FieldDefinition> Fields)
{
    public static TemplateResponse From(TemplateDetails t) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy, t.Definition.Sections, t.Definition.Fields);
}

/// <summary>One immutable version of a template's definition.</summary>
public sealed record TemplateVersionResponse(
    Guid TemplateId,
    int Version,
    IReadOnlyList<SectionDefinition> Sections,
    IReadOnlyList<FieldDefinition> Fields,
    DateTime CreatedAt,
    string CreatedBy)
{
    public static TemplateVersionResponse From(TemplateVersionDetails v) =>
        new(v.TemplateId, v.Version, v.Definition.Sections, v.Definition.Fields, v.CreatedAt, v.CreatedBy);
}

/// <summary>
/// A new template and its version 1. Definition errors are keyed by these property names (<c>sections[0].key</c>,
/// <c>fields[2].type</c>).
/// </summary>
public sealed record CreateTemplateRequest
{
    public required string Name { get; init; }

    /// <summary><c>system</c> or <c>component</c>.</summary>
    public required TemplateAppliesTo AppliesTo { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<SectionDefinition>? Sections { get; init; }

    public IReadOnlyList<FieldDefinition>? Fields { get; init; }

    /// <summary>A key repeated in a field's settings, which the service would otherwise store with both copies.</summary>
    public IReadOnlyList<FieldError> Problems() => RequestJson.RepeatedKeysInSettings(Fields, "fields").ToList();

    public NewTemplate ToNewTemplate() =>
        new(Name, AppliesTo, Description, new TemplateDefinition { Sections = Sections ?? [], Fields = Fields ?? [] });
}

/// <summary>
/// A template's next version: the whole definition, and the version it was edited from. If someone else saved a version
/// since, the save is a 409 carrying <c>currentVersion</c> and nothing is written.
/// </summary>
public sealed record UpdateTemplateRequest
{
    public required int ExpectedVersion { get; init; }

    public required IReadOnlyList<SectionDefinition> Sections { get; init; }

    public required IReadOnlyList<FieldDefinition> Fields { get; init; }

    /// <summary>
    /// A save replaces the whole definition, so a part sent as null is refused rather than read as empty; and a key
    /// repeated in a field's settings is refused rather than stored with both copies.
    /// </summary>
    public IReadOnlyList<FieldError> Problems()
    {
        var errors = new List<FieldError>();
        if (Sections is null)
        {
            errors.Add(new FieldError("sections", "Send the template's sections ([] when there are none)."));
        }

        if (Fields is null)
        {
            errors.Add(new FieldError("fields", "Send the template's fields ([] when there are none)."));
        }

        errors.AddRange(RequestJson.RepeatedKeysInSettings(Fields, "fields"));
        return errors;
    }

    public TemplateDefinition ToDefinition() => new() { Sections = Sections, Fields = Fields };
}
