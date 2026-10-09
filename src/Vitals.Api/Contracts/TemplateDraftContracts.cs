using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Templates;

namespace Vitals.Api.Contracts;

/// <summary>Something that keeps a draft from being published, at a path of its definition (<c>fields[2].settings.min</c>).</summary>
public sealed record DraftProblemResponse(string Path, string Message);

/// <summary>A definition: sections and fields.</summary>
public sealed record TemplateDefinitionResponse(IReadOnlyList<SectionDefinitionResponse> Sections, IReadOnlyList<FieldDefinitionResponse> Fields)
{
    public static TemplateDefinitionResponse From(TemplateDefinition d) =>
        new(d.Sections.Select(SectionDefinitionResponse.From).ToList(), d.Fields.Select(FieldDefinitionResponse.From).ToList());
}

/// <summary>
/// A template's draft: the whole definition as last saved, the version it starts from (0 for a new template), its stamp
/// (send it back with the next save), who started and last saved it, and the problems that keep it from being published
/// (a draft saves with them).
/// </summary>
public sealed record TemplateDraftResponse(
    int BaseVersion,
    Guid ConcurrencyStamp,
    IReadOnlyList<SectionDefinitionResponse> Sections,
    IReadOnlyList<FieldDefinitionResponse> Fields,
    IReadOnlyList<DraftProblemResponse> Problems,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy)
{
    public static TemplateDraftResponse From(TemplateDraft d) =>
        new(
            d.BaseVersion,
            d.ConcurrencyStamp,
            d.Definition.Sections.Select(SectionDefinitionResponse.From).ToList(),
            d.Definition.Fields.Select(FieldDefinitionResponse.From).ToList(),
            d.Problems.Select(p => new DraftProblemResponse(p.Path, p.Message)).ToList(),
            d.CreatedAt,
            d.CreatedBy,
            d.UpdatedAt,
            d.UpdatedBy);
}

/// <summary>A field a published version has: its key, type and a list's item type are fixed from version <c>since</c>.</summary>
public sealed record PublishedFieldResponse(string Key, string Type, string? ItemType, int Since);

/// <summary>
/// What the template editor reads: the template as the register shows it, its draft (null when it has none), the version
/// the draft starts from (the current one when there is no draft, 0 when nothing is published) and that version's
/// definition with the core fields filled in (null for 0), and the fields a published version fixed.
/// </summary>
public sealed record TemplateEditorResponse(
    TemplateRegisterItemResponse Template,
    TemplateDraftResponse? Draft,
    int BaseVersion,
    TemplateDefinitionResponse? Base,
    IReadOnlyList<PublishedFieldResponse> PublishedFields)
{
    public static TemplateEditorResponse From(TemplateEditorState s) =>
        new(
            TemplateRegisterItemResponse.From(s.Template),
            s.Draft is { } draft ? TemplateDraftResponse.From(draft) : null,
            s.BaseVersion,
            s.Base is { } b ? TemplateDefinitionResponse.From(b) : null,
            s.PublishedFields.Select(f => new PublishedFieldResponse(f.Key, f.Type, f.ItemType, f.Since)).ToList());
}

/// <summary>
/// A draft's whole definition, saved as it is, problems and all. <c>concurrencyStamp</c> is the stamp of the draft the
/// editor read, or null to start a draft when the template has none; <c>baseVersion</c> then says which version the
/// editor read (the draft starts from it, so a version published since is brought in before publishing). If someone else
/// saved the draft since (or started one, or published or discarded it), the save is a 409 and nothing is written; a 409
/// for someone else's save carries <c>currentConcurrencyStamp</c>.
/// </summary>
public sealed record SaveTemplateDraftRequest
{
    public Guid? ConcurrencyStamp { get; init; }

    /// <summary>The version the draft starts from: needed when <c>concurrencyStamp</c> is null, and ignored otherwise.</summary>
    public int? BaseVersion { get; init; }

    public required IReadOnlyList<SectionDefinition> Sections { get; init; }

    public required IReadOnlyList<FieldDefinition> Fields { get; init; }

    /// <summary>
    /// A first save says which version it starts from; and a key repeated in a field's settings is refused rather than
    /// stored with both copies.
    /// </summary>
    public IReadOnlyList<FieldError> Problems()
    {
        var problems = Http.RequestJson.RepeatedKeysInSettings(Fields, "fields").ToList();
        if (ConcurrencyStamp is null && BaseVersion is null)
        {
            problems.Insert(0, new FieldError("baseVersion", "Say which version the draft starts from (baseVersion)."));
        }

        return problems;
    }

    public TemplateDefinition ToDefinition() => new() { Sections = Sections, Fields = Fields };
}

/// <summary>A new template, which starts as a draft holding the core fields and a Certificates and secrets section.</summary>
public sealed record NewTemplateDraftRequest
{
    public required string Name { get; init; }

    /// <summary><c>system</c> or <c>component</c>. It can't change later.</summary>
    public required TemplateAppliesTo AppliesTo { get; init; }

    public string? Description { get; init; }

    public NewDraftTemplate ToNew() => new(Name, AppliesTo, Description);
}

/// <summary>
/// Publishing a draft: the stamp of the draft that was reviewed. Someone else's save since is a 409 carrying
/// <c>currentConcurrencyStamp</c>; a version published since the draft started is a 409 carrying <c>currentVersion</c>.
/// </summary>
public sealed record PublishTemplateDraftRequest
{
    public required Guid ConcurrencyStamp { get; init; }
}

/// <summary>
/// Bringing the version published since the draft was started into the draft: the draft's stamp, and the version that
/// was reviewed (a 409 carrying <c>currentVersion</c> when a newer one was published since).
/// </summary>
public sealed record BringInVersionRequest
{
    public required Guid ConcurrencyStamp { get; init; }

    public required int Version { get; init; }
}

/// <summary>A record a change reaches: a system, or a component with the system it is part of.</summary>
public sealed record ReviewRecordResponse(Guid Id, RecordKind Kind, string Name, string? SystemName)
{
    public static ReviewRecordResponse From(ReviewRecord r) => new(r.Id, r.Kind, r.Name, r.SystemName);
}

/// <summary>A record with a field of its own under an added field's key: it takes it over, keeping <c>value</c>, when <c>sameShape</c>.</summary>
public sealed record OwnFieldImpactResponse(ReviewRecordResponse Record, bool SameShape, JsonNode? Value);

/// <summary>A record whose value breaks a field's new rules: it is kept, and its edit page asks for it to be fixed.</summary>
public sealed record ValueProblemResponse(ReviewRecordResponse Record, string Message);

/// <summary>
/// What publishing does to the records for one field: those with a value under a removed field's key (they keep it as a
/// field of their own), those with a field of their own under an added field's key, and values that break the field's new
/// rules. Each list names at most 50 records; the counts are of all of them.
/// </summary>
public sealed record FieldImpactResponse(
    string Key,
    IReadOnlyList<ReviewRecordResponse> WithValue,
    int WithValueCount,
    IReadOnlyList<OwnFieldImpactResponse> OwnFields,
    int OwnFieldCount,
    IReadOnlyList<ValueProblemResponse> Problems,
    int ProblemCount)
{
    public static FieldImpactResponse From(FieldImpact f) =>
        new(
            f.Key,
            f.WithValue.Select(ReviewRecordResponse.From).ToList(),
            f.WithValueCount,
            f.OwnFields.Select(o => new OwnFieldImpactResponse(ReviewRecordResponse.From(o.Record), o.SameShape, o.Value)).ToList(),
            f.OwnFieldCount,
            f.Problems.Select(p => new ValueProblemResponse(ReviewRecordResponse.From(p.Record), p.Message)).ToList(),
            f.ProblemCount);
}

/// <summary>
/// A change the newer version made, and what bringing it in does: <c>theirParts</c> are the parts they changed
/// (<c>label</c>, <c>help</c>, <c>settings.min</c>), <c>kept</c> those the draft changed too and keeps; <c>keptAll</c> says
/// the draft keeps the whole field or section as it is (it changed what they removed, or removed what they changed).
/// </summary>
public sealed record MergeNoteResponse(string Key, bool IsSection, MergeChange Change, IReadOnlyList<string> TheirParts, IReadOnlyList<string> Kept, bool KeptAll);

/// <summary>The version someone published since the draft was started, with its definition and what bringing it in does.</summary>
public sealed record NewerVersionResponse(int Version, DateTime PublishedAt, string PublishedBy, TemplateDefinitionResponse Definition, IReadOnlyList<MergeNoteResponse> Notes);

/// <summary>
/// The publish review: the template, the version the draft starts from (<c>fromVersion</c>, 0 for a new template, with its
/// definition, <c>base</c>) and the one it publishes as, the draft's definition, stamp and problems, what each change does to the
/// records (only fields with something to say), and the version published since the draft started, if any. Definitions
/// have the core fields filled in.
/// </summary>
public sealed record TemplateReviewResponse(
    TemplateRegisterItemResponse Template,
    int FromVersion,
    int ToVersion,
    TemplateDefinitionResponse? Base,
    TemplateDefinitionResponse Draft,
    Guid ConcurrencyStamp,
    IReadOnlyList<DraftProblemResponse> Problems,
    IReadOnlyList<FieldImpactResponse> Fields,
    NewerVersionResponse? Newer)
{
    public static TemplateReviewResponse From(TemplateReview r) =>
        new(
            TemplateRegisterItemResponse.From(r.Template),
            r.FromVersion,
            r.ToVersion,
            r.Base is { } b ? TemplateDefinitionResponse.From(b) : null,
            TemplateDefinitionResponse.From(r.Draft),
            r.ConcurrencyStamp,
            r.Problems.Select(p => new DraftProblemResponse(p.Path, p.Message)).ToList(),
            r.Fields.Select(FieldImpactResponse.From).ToList(),
            r.Newer is { } n
                ? new NewerVersionResponse(
                    n.Version,
                    n.PublishedAt,
                    n.PublishedBy,
                    TemplateDefinitionResponse.From(n.Definition),
                    n.Notes.Select(x => new MergeNoteResponse(x.Key, x.IsSection, x.Change, x.TheirParts, x.Kept, x.KeptAll)).ToList())
                : null);
}
