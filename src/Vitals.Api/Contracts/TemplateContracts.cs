using System.Text.Json.Nodes;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Records;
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
    IReadOnlyList<SectionDefinitionResponse> Sections,
    IReadOnlyList<FieldDefinitionResponse> Fields)
{
    public static TemplateResponse From(TemplateDetails t) =>
        new(
            t.Id,
            t.Name,
            t.AppliesTo,
            t.Description,
            t.CurrentVersion,
            t.IsArchived,
            t.UpdatedAt,
            t.UpdatedBy,
            t.Definition.Sections.Select(SectionDefinitionResponse.From).ToList(),
            t.Definition.Fields.Select(FieldDefinitionResponse.From).ToList());
}

/// <summary>
/// A section as the server sends it: every member is always present. (A request may leave <c>order</c> out, which is why
/// the request side is <see cref="SectionDefinition"/> itself.)
/// </summary>
public sealed record SectionDefinitionResponse(string Key, string Title, int Order)
{
    public static SectionDefinitionResponse From(SectionDefinition s) => new(s.Key, s.Title, s.Order);
}

/// <summary>
/// A field as the server sends it: <c>required</c>, <c>order</c> and <c>pinned</c> are always present. (A request may
/// leave them out, which is why the request side is <see cref="FieldDefinition"/> itself.)
/// </summary>
public sealed record FieldDefinitionResponse(
    string Key,
    string Section,
    string Label,
    string Type,
    JsonObject? Settings,
    string? Help,
    bool Required,
    int Order,
    bool Pinned)
{
    public static FieldDefinitionResponse From(FieldDefinition f) =>
        new(f.Key, f.Section, f.Label, f.Type, f.Settings, f.Help, f.Required, f.Order, f.Pinned);
}

/// <summary>One immutable version of a template's definition.</summary>
public sealed record TemplateVersionResponse(
    Guid TemplateId,
    int Version,
    IReadOnlyList<SectionDefinitionResponse> Sections,
    IReadOnlyList<FieldDefinitionResponse> Fields,
    DateTime CreatedAt,
    string CreatedBy)
{
    public static TemplateVersionResponse From(TemplateVersionDetails v) =>
        new(
            v.TemplateId,
            v.Version,
            v.Definition.Sections.Select(SectionDefinitionResponse.From).ToList(),
            v.Definition.Fields.Select(FieldDefinitionResponse.From).ToList(),
            v.CreatedAt,
            v.CreatedBy);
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

/// <summary>How many active records use one version of a template.</summary>
public sealed record VersionCountResponse(int Version, int Records);

/// <summary>
/// A template in the Templates register: its current version (0 for a new template not yet published) with who published
/// it and when (<c>publishedBy</c> is <c>System</c> for the templates VITALS installs), whether it is archived (by whom,
/// when), how many active records use each version, newest first, and its draft if it has one.
/// </summary>
public sealed record TemplateRegisterItemResponse(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    DateTime? PublishedAt,
    string? PublishedBy,
    bool IsArchived,
    DateTime? ArchivedAt,
    string? ArchivedBy,
    IReadOnlyList<VersionCountResponse> Records,
    TemplateDraftSummaryResponse? Draft)
{
    public static TemplateRegisterItemResponse From(TemplateRegisterItem t) =>
        new(
            t.Id,
            t.Name,
            t.AppliesTo,
            t.Description,
            t.CurrentVersion,
            t.PublishedAt,
            t.PublishedBy,
            t.IsArchived,
            t.ArchivedAt,
            t.ArchivedBy,
            t.Records.Select(r => new VersionCountResponse(r.Version, r.Records)).ToList(),
            t.Draft is { } d ? new TemplateDraftSummaryResponse(d.BaseVersion, d.CreatedAt, d.CreatedBy, d.UpdatedAt, d.UpdatedBy) : null);
}

/// <summary>A template's draft as the register mentions it: the version it starts from (0 for a new template), who started it and who saved it last.</summary>
public sealed record TemplateDraftSummaryResponse(int BaseVersion, DateTime CreatedAt, string CreatedBy, DateTime UpdatedAt, string UpdatedBy);

/// <summary>The Templates register: systems' templates first, then components', each by name; and how many are active and archived.</summary>
public sealed record TemplateRegisterResponse(IReadOnlyList<TemplateRegisterItemResponse> Items, int Active, int Archived)
{
    public static TemplateRegisterResponse From(TemplateRegister r) => new(r.Items.Select(TemplateRegisterItemResponse.From).ToList(), r.Active, r.Archived);
}

/// <summary>The system a component is part of.</summary>
public sealed record OwningSystemResponse(Guid Id, string Name, string? ClassCode);

/// <summary>A record made with a template: a system (with its class and owner) or a component (with the system it is part of).</summary>
public sealed record TemplateRecordResponse(
    Guid Id,
    RecordKind Kind,
    string Name,
    string? ClassCode,
    string? OwnerName,
    OwningSystemResponse? System,
    int TemplateVersion,
    DateTime UpdatedAt,
    string UpdatedBy)
{
    public static TemplateRecordResponse From(TemplateRecordItem r) =>
        new(r.Id, r.Kind, r.Name, r.ClassCode, r.OwnerName, r.System is { } s ? new OwningSystemResponse(s.Id, s.Name, s.ClassCode) : null, r.TemplateVersion, r.UpdatedAt, r.UpdatedBy);
}

/// <summary>
/// A page of the active records made with a template, oldest version first, then by name. <c>allRecords</c> counts every
/// active record that uses it and <c>onOlderVersions</c> those on a version before <c>currentVersion</c>; <c>total</c>
/// counts the ones the filter keeps.
/// </summary>
public sealed record TemplateRecordsResponse(
    IReadOnlyList<TemplateRecordResponse> Items,
    int Total,
    int Page,
    int PageSize,
    int AllRecords,
    int OnOlderVersions,
    int CurrentVersion)
{
    public static TemplateRecordsResponse From(TemplateRecordsPage p) =>
        new(p.Items.Select(TemplateRecordResponse.From).ToList(), p.Total, p.Page, p.PageSize, p.AllRecords, p.OnOlderVersions, p.CurrentVersion);
}

/// <summary>A template's name and description. They aren't versioned: the change takes effect at once.</summary>
public sealed record ChangeTemplateDetailsRequest
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public TemplateDetailsChange ToChange() => new(Name, Description);
}
