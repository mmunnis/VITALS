using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Templates;

/// <summary>A record a change reaches, as the publish review names it.</summary>
public sealed record ReviewRecord(Guid Id, RecordKind Kind, string Name, string? SystemName);

/// <summary>A record that has a field of its own with an added field's key: it takes it over (same shape, with its value) or keeps it apart.</summary>
public sealed record OwnFieldImpact(ReviewRecord Record, bool SameShape, JsonNode? Value);

/// <summary>A record whose value breaks the draft's rules for a field: it is kept, and its edit page asks for it to be fixed.</summary>
public sealed record ValueProblem(ReviewRecord Record, string Message);

/// <summary>
/// What publishing a field's change does to the records (the admin screens spec 4.4): for a removed field, the records with
/// a value, which keep it as a field of their own; for an added field, the records that already have a field of their own
/// with its key; for an added or changed field, the values that break its new rules. Each list holds at most
/// <see cref="TemplateReviewService.MaxRecordsNamed"/> records; the counts are of all of them.
/// </summary>
public sealed record FieldImpact(
    string Key,
    IReadOnlyList<ReviewRecord> WithValue,
    int WithValueCount,
    IReadOnlyList<OwnFieldImpact> OwnFields,
    int OwnFieldCount,
    IReadOnlyList<ValueProblem> Problems,
    int ProblemCount);

/// <summary>The version someone published since the draft was started, and what bringing it into the draft would do.</summary>
public sealed record NewerVersion(int Version, DateTime PublishedAt, string PublishedBy, TemplateDefinition Definition, IReadOnlyList<MergeNote> Notes);

/// <summary>
/// The publish review of a template's draft (<c>GET templates/{id}/draft/review</c>): the version it starts from and the
/// one it publishes as, both definitions with the core fields filled in, the draft's stamp and problems, the active records
/// by version, what each change does to them, and the version published meanwhile, if any.
/// </summary>
public sealed record TemplateReview(
    TemplateRegisterItem Template,
    int FromVersion,
    int ToVersion,
    TemplateDefinition? Base,
    TemplateDefinition Draft,
    Guid ConcurrencyStamp,
    IReadOnlyList<FieldError> Problems,
    IReadOnlyList<FieldImpact> Fields,
    NewerVersion? Newer);

/// <summary>
/// Reviews a draft before it is published (the admin screens spec 4.4, "review first"): what it changes compared with the
/// version it started from, field by field, and what that does to the records that use the template. Values are checked
/// against the draft's settings only (a link's record or a server's environment is checked when the record is saved).
/// </summary>
public sealed class TemplateReviewService(VitalsDbContext db, FieldTypeRegistry registry, TemplateService templates)
{
    /// <summary>The most records a change names; its counts are of all of them.</summary>
    public const int MaxRecordsNamed = 50;

    public async Task<OperationResult<TemplateReview>> ReviewAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var state = await templates.GetDraftAsync(templateId, cancellationToken);
        if (!state.IsOk)
        {
            return OperationResult<TemplateReview>.NotFound(state.Message!);
        }

        if (state.Value.Draft is not { } draft)
        {
            return OperationResult<TemplateReview>.NotFound("This template has no draft.");
        }

        var item = state.Value.Template;
        var from = state.Value.Base;
        var mine = CoreFields.WithCore(draft.Definition);
        var fields = await ImpactsAsync(templateId, from, mine, cancellationToken);

        NewerVersion? newer = null;
        if (item.CurrentVersion != draft.BaseVersion)
        {
            var current = await db.TemplateVersions.AsNoTracking().SingleAsync(v => v.TemplateId == templateId && v.Version == item.CurrentVersion, cancellationToken);
            var theirs = TemplateDefinitionJson.Deserialize(current.Definition);
            var merge = TemplateMerge.Merge(from ?? new TemplateDefinition(), theirs, draft.Definition);
            newer = new NewerVersion(current.Version, current.CreatedAt, current.CreatedBy, CoreFields.WithCore(theirs), merge.Notes);
        }

        return OperationResult<TemplateReview>.Ok(new TemplateReview(
            item,
            draft.BaseVersion,
            draft.BaseVersion + 1,
            from,
            mine,
            draft.ConcurrencyStamp,
            draft.Problems,
            fields,
            newer));
    }

    private async Task<List<FieldImpact>> ImpactsAsync(Guid templateId, TemplateDefinition? from, TemplateDefinition mine, CancellationToken cancellationToken)
    {
        var before = (from?.Fields ?? []).Where(f => f?.Key is not null).GroupBy(f => f.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var after = mine.Fields.Where(f => f?.Key is not null).GroupBy(f => f.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var removed = before.Values.Where(f => !after.ContainsKey(f.Key)).ToList();
        var added = after.Values.Where(f => !before.ContainsKey(f.Key)).ToList();
        var changed = after.Values.Where(f => before.TryGetValue(f.Key, out var old) && (old.Type != f.Type || !JsonNode.DeepEquals(old.Settings, f.Settings))).ToList();
        if (removed.Count + added.Count + changed.Count == 0)
        {
            return [];
        }

        var records = await db.Records
            .AsNoTracking()
            .Where(r => r.TemplateId == templateId && !r.IsArchived)
            .Select(r => new { r.Id, IsSystem = r is SystemRecord, r.Name, SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : (Guid?)null, r.Document })
            .ToListAsync(cancellationToken);
        var systemIds = records.Select(r => r.SystemId).OfType<Guid>().Distinct().ToList();
        var systemNames = await db.Records.AsNoTracking().Where(r => systemIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);

        var impacts = new Dictionary<string, (List<ReviewRecord> WithValue, List<OwnFieldImpact> Own, List<ValueProblem> Problems)>(StringComparer.Ordinal);
        (List<ReviewRecord> WithValue, List<OwnFieldImpact> Own, List<ValueProblem> Problems) Impact(string key) =>
            impacts.TryGetValue(key, out var found) ? found : impacts[key] = ([], [], []);

        foreach (var row in records.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
        {
            var record = new ReviewRecord(row.Id, row.IsSystem ? RecordKind.System : RecordKind.Component, row.Name, row.SystemId is { } s ? systemNames.GetValueOrDefault(s) : null);
            var document = RecordDocument.FromJson(row.Document);
            foreach (var field in removed)
            {
                if (HasValue(document.Values[field.Key], field))
                {
                    Impact(field.Key).WithValue.Add(record);
                }
            }

            foreach (var field in added)
            {
                if (document.ExtraFields.FirstOrDefault(f => f?.Key == field.Key) is { } own)
                {
                    var sameShape = FieldShape.SameShape(own, field);
                    Impact(field.Key).Own.Add(new OwnFieldImpact(record, sameShape, document.Values[field.Key]?.DeepClone()));
                    if (sameShape && ProblemOf(document.Values[field.Key], field) is { } problem)
                    {
                        Impact(field.Key).Problems.Add(new ValueProblem(record, problem));
                    }
                }
            }

            foreach (var field in changed)
            {
                if (ProblemOf(document.Values[field.Key], field) is { } problem)
                {
                    Impact(field.Key).Problems.Add(new ValueProblem(record, problem));
                }
            }
        }

        return impacts
            .Select(i => new FieldImpact(
                i.Key,
                i.Value.WithValue.Take(MaxRecordsNamed).ToList(),
                i.Value.WithValue.Count,
                i.Value.Own.Take(MaxRecordsNamed).ToList(),
                i.Value.Own.Count,
                i.Value.Problems.Take(MaxRecordsNamed).ToList(),
                i.Value.Problems.Count))
            .OrderBy(i => mine.Fields.Select(f => f?.Key).ToList().IndexOf(i.Key) is var at and >= 0 ? at : int.MaxValue)
            .ThenBy(i => i.Key, StringComparer.Ordinal)
            .ToList();
    }

    private bool HasValue(JsonNode? value, FieldDefinition field) =>
        registry.TryGet(field.Type, out var type) ? type.HasValue(type.Normalize(value, field), field) : value is not null;

    /// <summary>The first thing a value breaks under the field's definition, or null.</summary>
    private string? ProblemOf(JsonNode? value, FieldDefinition field)
    {
        if (value is null || !registry.TryGet(field.Type, out var type) || !type.Understands(field))
        {
            return null;
        }

        return type.Validate(type.Normalize(value, field), field, FieldPath.ForValue(field.Key), Permissive.Instance).FirstOrDefault()?.Message;
    }

    /// <summary>Everything outside the value is taken to be there: the review checks values against settings only.</summary>
    private sealed class Permissive : IFieldValidationContext
    {
        public static Permissive Instance { get; } = new();

        public bool IsKnownEnvironment(string code) => true;

        public bool IsRecordAttachment(Guid attachmentId) => true;

        public bool RecordExists(Guid recordId) => true;

        public bool IsKnownLinkType(string code) => true;
    }
}
