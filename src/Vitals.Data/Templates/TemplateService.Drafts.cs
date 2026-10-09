using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;

namespace Vitals.Data.Templates;

/// <summary>A template's draft as the editor reads it, with the problems that keep it from being published.</summary>
public sealed record TemplateDraft(
    int BaseVersion,
    Guid ConcurrencyStamp,
    TemplateDefinition Definition,
    IReadOnlyList<FieldError> Problems,
    DateTime CreatedAt,
    string CreatedBy,
    DateTime UpdatedAt,
    string UpdatedBy);

/// <summary>
/// A field some published version has (the core fields included), with its shape: its key, type and a list's item type
/// are fixed from the first version that had it (the admin screens spec 4.3).
/// </summary>
public sealed record PublishedField(string Key, string Type, string? ItemType, int Since);

/// <summary>
/// What the template editor reads (<c>GET templates/{id}/draft</c>): the template as the register shows it, its draft
/// (null when it has none), the version the draft starts from (the current one when there is no draft; 0 when nothing is
/// published) with that version's definition, core fields filled in, and every field a published version fixed.
/// </summary>
public sealed record TemplateEditorState(
    TemplateRegisterItem Template,
    TemplateDraft? Draft,
    int BaseVersion,
    TemplateDefinition? Base,
    IReadOnlyList<PublishedField> PublishedFields);

/// <summary>A new template, which starts as a draft (the admin screens spec 4.6).</summary>
public sealed record NewDraftTemplate(string Name, TemplateAppliesTo AppliesTo, string? Description);

public sealed partial class TemplateService
{
    /// <summary>The most sections a draft may hold.</summary>
    public const int MaxDraftSections = 100;

    /// <summary>The most fields a draft may hold.</summary>
    public const int MaxDraftFields = 500;

    private const string NoDraftMessage = "This template has no draft.";

    /// <summary>
    /// What a new template starts with (the admin screens spec 4.1): the core sections and fields every template has, and a
    /// Certificates and secrets section with a list of each.
    /// </summary>
    public static TemplateDefinition BlankDefinition() => CoreFields.WithCore(new TemplateDefinition
    {
        Sections = [.. CoreFields.CreateSections(), new SectionDefinition { Key = "certificatesAndSecrets", Title = "Certificates and secrets", Order = 40 }],
        Fields =
        [
            .. CoreFields.CreateFields(),
            new FieldDefinition { Key = "certificates", Section = "certificatesAndSecrets", Label = "Certificates", Type = "list", Settings = new JsonObject { ["itemType"] = "certificate" }, Order = 10 },
            new FieldDefinition { Key = "secrets", Section = "certificatesAndSecrets", Label = "Secrets", Type = "list", Settings = new JsonObject { ["itemType"] = "secret" }, Order = 20 },
        ],
    });

    /// <summary>The editor's state for a template: its draft if it has one, and what the draft starts from.</summary>
    public async Task<OperationResult<TemplateEditorState>> GetDraftAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var state = await EditorStateAsync(templateId, cancellationToken);
        return state is null ? OperationResult<TemplateEditorState>.NotFound(MissingMessage) : OperationResult<TemplateEditorState>.Ok(state);
    }

    /// <summary>
    /// Creates a template that starts as a draft (Administrators, the admin screens spec 4.6): version 0, nothing published,
    /// so nobody can choose it until its first version is. The draft holds <see cref="BlankDefinition"/>. Its name is unique
    /// among active templates, like any template's.
    /// </summary>
    public async Task<OperationResult<TemplateEditorState>> CreateDraftTemplateAsync(NewDraftTemplate input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var name = input.Name?.Trim() ?? string.Empty;
        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        var errors = new List<FieldError>();
        if (name.Length == 0)
        {
            errors.Add(new FieldError("name", "Enter a name."));
        }
        else if (name.Length > ColumnLengths.Name)
        {
            errors.Add(new FieldError("name", $"Use at most {ColumnLengths.Name} characters."));
        }

        if (!Enum.IsDefined(input.AppliesTo))
        {
            errors.Add(new FieldError("appliesTo", "Choose System or Component."));
        }

        if (description?.Length > ColumnLengths.Description)
        {
            errors.Add(new FieldError("description", $"Use at most {ColumnLengths.Description} characters."));
        }

        if (errors.Count == 0 && await FindActiveNameAsync(name, cancellationToken) is { } taken)
        {
            errors.Add(new FieldError("name", NameTakenMessage(taken)));
        }

        if (errors.Count > 0)
        {
            return OperationResult<TemplateEditorState>.Invalid(errors);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var template = new TemplateEntity
        {
            Name = name,
            AppliesTo = input.AppliesTo,
            Description = description,
            CurrentVersion = 0,
            CreatedAt = now,
            CreatedBy = by,
            UpdatedAt = now,
            UpdatedBy = by,
        };
        db.Templates.Add(template);
        db.TemplateDrafts.Add(new TemplateDraftEntity
        {
            TemplateId = template.Id,
            BaseVersion = 0,
            Definition = TemplateDefinitionJson.Serialize(BlankDefinition()),
            CreatedAt = now,
            CreatedBy = by,
            UpdatedAt = now,
            UpdatedBy = by,
        });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<TemplateEditorState>.Ok((await EditorStateAsync(template.Id, cancellationToken))!);
    }

    /// <summary>
    /// Saves a template's draft as it is, problems and all (the admin screens spec 4.4 and 4.6: only publishing is refused).
    /// <paramref name="concurrencyStamp"/> is the stamp of the draft the editor read, or null to start a draft when the
    /// template has none; <paramref name="baseVersion"/> is then the version the editor read (the current one when not
    /// given), so a version published since is brought in before the draft can be published. Someone else's save in
    /// between, a draft started meanwhile, or one published or discarded meanwhile is a Conflict, and nothing is written.
    /// An archived template can't be changed. Missing entries are refused; a missing key, label, type, section or title
    /// is kept as an empty one, a problem to fix.
    /// </summary>
    public async Task<OperationResult<TemplateEditorState>> SaveDraftAsync(
        Guid templateId,
        Guid? concurrencyStamp,
        TemplateDefinition definition,
        int? baseVersion = null,
        CancellationToken cancellationToken = default)
    {
        if (DraftShapeErrors(definition) is { Count: > 0 } shape)
        {
            return OperationResult<TemplateEditorState>.Invalid(shape);
        }

        definition = WithoutMissingText(definition);

        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateEditorState>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            return OperationResult<TemplateEditorState>.Conflict(ArchivedMessage);
        }

        var draft = await db.TemplateDrafts.SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
        if (draft is null && concurrencyStamp is not null)
        {
            return OperationResult<TemplateEditorState>.Conflict(GoneMessage);
        }

        if (draft is not null && draft.ConcurrencyStamp != concurrencyStamp)
        {
            return OperationResult<TemplateEditorState>.Conflict(ChangedMessage(draft.UpdatedBy), draft.ConcurrencyStamp);
        }

        var startsFrom = baseVersion ?? template.CurrentVersion;
        if (draft is null && (template.CurrentVersion == 0 ? startsFrom != 0 : startsFrom < 1 || startsFrom > template.CurrentVersion))
        {
            return OperationResult<TemplateEditorState>.Invalid(
                "baseVersion",
                template.CurrentVersion switch
                {
                    0 => "Start the draft from version 0: nothing is published yet.",
                    1 => "Start the draft from a version this template has: 1.",
                    var current => $"Start the draft from a version this template has: 1 to {current}.",
                });
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var json = TemplateDefinitionJson.Serialize(definition);
        if (draft is null)
        {
            db.TemplateDrafts.Add(new TemplateDraftEntity
            {
                TemplateId = templateId,
                BaseVersion = startsFrom,
                Definition = json,
                CreatedAt = now,
                CreatedBy = by,
                UpdatedAt = now,
                UpdatedBy = by,
            });
        }
        else
        {
            draft.Definition = json;
            draft.UpdatedAt = now;
            draft.UpdatedBy = by;
            draft.ConcurrencyStamp = Guid.NewGuid();
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Someone else saved the draft (its stamp is a concurrency token), started one (the key is the template's id)
            // or ended it at the same moment: theirs stays, and this save says so. Any other failure stands.
            db.ChangeTracker.Clear();
            var rival = await db.TemplateDrafts.AsNoTracking().SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
            if (rival?.ConcurrencyStamp == concurrencyStamp)
            {
                throw;
            }

            return rival is null
                ? OperationResult<TemplateEditorState>.Conflict(GoneMessage)
                : OperationResult<TemplateEditorState>.Conflict(ChangedMessage(rival.UpdatedBy), rival.ConcurrencyStamp);
        }

        return OperationResult<TemplateEditorState>.Ok((await EditorStateAsync(templateId, cancellationToken))!);
    }

    /// <summary>
    /// Discards a template's draft (audited, with the definition it held). The stamp must be the one the editor read, so
    /// nobody discards changes they haven't seen. A template that was never published goes with its draft.
    /// </summary>
    public async Task<OperationResult<TemplateSummary>> DiscardDraftAsync(Guid templateId, Guid concurrencyStamp, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateSummary>.NotFound(MissingMessage);
        }

        var draft = await db.TemplateDrafts.SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
        if (draft is null)
        {
            return OperationResult<TemplateSummary>.NotFound(NoDraftMessage);
        }

        if (draft.ConcurrencyStamp != concurrencyStamp)
        {
            return OperationResult<TemplateSummary>.Conflict(ChangedMessage(draft.UpdatedBy), draft.ConcurrencyStamp);
        }

        db.TemplateDrafts.Remove(draft);
        if (template.CurrentVersion == 0)
        {
            db.Templates.Remove(template);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            var current = await db.TemplateDrafts.AsNoTracking().SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
            return current is null
                ? OperationResult<TemplateSummary>.NotFound(NoDraftMessage)
                : OperationResult<TemplateSummary>.Conflict(ChangedMessage(current.UpdatedBy), current.ConcurrencyStamp);
        }

        return OperationResult<TemplateSummary>.Ok(ToSummary(template));
    }

    private const string GoneMessage = "This draft was published or discarded meanwhile. Reload the template to see it as it is now.";


    private static string ChangedMessage(string by) =>
        $"{by} changed this draft since you read it, so your change wasn't saved. Reload the draft to see theirs, then make yours again.";

    /// <summary>
    /// A draft saves with problems, but not without its parts, with missing entries, or with more of them than an editor
    /// can show.
    /// </summary>
    private static List<FieldError> DraftShapeErrors(TemplateDefinition? definition)
    {
        var errors = new List<FieldError>();
        if (definition is null)
        {
            errors.Add(new FieldError("definition", "Add a template definition."));
            return errors;
        }

        if (definition.Sections is null)
        {
            errors.Add(new FieldError("sections", "Send the draft's sections ([] when there are none)."));
        }
        else if (definition.Sections.Count > MaxDraftSections)
        {
            errors.Add(new FieldError("sections", $"A template can have at most {MaxDraftSections} sections."));
        }

        if (definition.Fields is null)
        {
            errors.Add(new FieldError("fields", "Send the draft's fields ([] when there are none)."));
        }
        else if (definition.Fields.Count > MaxDraftFields)
        {
            errors.Add(new FieldError("fields", $"A template can have at most {MaxDraftFields} fields."));
        }

        for (var i = 0; i < (definition.Sections?.Count ?? 0); i++)
        {
            if (definition.Sections![i] is null)
            {
                errors.Add(new FieldError(FieldPath.Root("sections").Index(i), "Expected a section."));
            }
        }

        for (var i = 0; i < (definition.Fields?.Count ?? 0); i++)
        {
            if (definition.Fields![i] is null)
            {
                errors.Add(new FieldError(FieldPath.Root("fields").Index(i), "Expected a field."));
            }
        }

        return errors;
    }

    /// <summary>A missing key, label, type, section or title becomes empty: a problem the editor shows, never a broken draft.</summary>
    private static TemplateDefinition WithoutMissingText(TemplateDefinition definition) => new()
    {
        Sections = definition.Sections.Select(s => s with { Key = s.Key ?? string.Empty, Title = s.Title ?? string.Empty }).ToList(),
        Fields = definition.Fields.Select(f => f with { Key = f.Key ?? string.Empty, Section = f.Section ?? string.Empty, Label = f.Label ?? string.Empty, Type = f.Type ?? string.Empty }).ToList(),
    };

    /// <summary>
    /// What keeps a definition from being published: the template validator's errors against every published version
    /// (a key never changes type), and link types a "Link to a system" field allows that the Link types list doesn't have.
    /// </summary>
    private async Task<IReadOnlyList<FieldError>> ProblemsAsync(TemplateDefinition definition, IReadOnlyList<TemplateDefinition> published, CancellationToken cancellationToken)
    {
        var problems = validator.Validate(definition, published).ToList();
        var linkTypes = (await db.LookupValues
                .AsNoTracking()
                .Where(v => v.Category == LookupCategories.LinkType)
                .Select(v => v.Code)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fields = definition.Fields ?? [];
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var (settings, path) = field?.Type switch
            {
                "recordLink" => (field.Settings, FieldPath.Root("fields").Index(i).Property("settings")),
                "list" when Text(field.Settings?["itemType"]) == "recordLink" =>
                    (field.Settings?["itemSettings"] as JsonObject, FieldPath.Root("fields").Index(i).Property("settings").Property("itemSettings")),
                _ => (null, default),
            };
            if (settings?["linkTypes"] is not JsonArray allowed)
            {
                continue;
            }

            for (var j = 0; j < allowed.Count; j++)
            {
                if (Text(allowed[j]) is { Length: > 0 } code && !linkTypes.Contains(code))
                {
                    var error = new FieldError(path.Property("linkTypes").Index(j), $"{code} isn't on the Link types list. Untick it, or add it to the list first.");
                    if (!problems.Any(p => p.Path == error.Path))
                    {
                        problems.Add(error);
                    }
                }
            }
        }

        return problems;
    }

    /// <summary>A JSON string's text, or null for anything else.</summary>
    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Every published version's definition, oldest first.</summary>
    private async Task<List<(int Version, TemplateDefinition Definition)>> PublishedAsync(Guid templateId, CancellationToken cancellationToken) =>
        (await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId)
            .Select(v => new { v.Version, v.Definition })
            .ToListAsync(cancellationToken))
        .OrderBy(v => v.Version)
        .Select(v => (v.Version, TemplateDefinitionJson.Deserialize(v.Definition)))
        .ToList();

    private async Task<TemplateEditorState?> EditorStateAsync(Guid templateId, CancellationToken cancellationToken)
    {
        if ((await RegisterItemsAsync(templateId, cancellationToken)).SingleOrDefault() is not { } item)
        {
            return null;
        }

        var published = await PublishedAsync(templateId, cancellationToken);
        var row = await db.TemplateDrafts.AsNoTracking().SingleOrDefaultAsync(d => d.TemplateId == templateId, cancellationToken);
        TemplateDraft? draft = null;
        if (row is not null)
        {
            var definition = TemplateDefinitionJson.Deserialize(row.Definition);
            draft = new TemplateDraft(
                row.BaseVersion,
                row.ConcurrencyStamp,
                definition,
                await ProblemsAsync(definition, published.Select(p => p.Definition).ToList(), cancellationToken),
                row.CreatedAt,
                row.CreatedBy,
                row.UpdatedAt,
                row.UpdatedBy);
        }

        var baseVersion = draft?.BaseVersion ?? item.CurrentVersion;
        var baseDefinition = published.Where(p => p.Version == baseVersion).Select(p => CoreFields.WithCore(p.Definition)).FirstOrDefault();
        var fixedFields = new Dictionary<string, PublishedField>(StringComparer.Ordinal);
        foreach (var (version, definition) in published)
        {
            foreach (var field in CoreFields.WithCore(definition).Fields.Where(f => f?.Key is not null))
            {
                var itemType = field.Type == "list" ? Text(field.Settings?["itemType"]) : null;
                fixedFields[field.Key] = new PublishedField(field.Key, field.Type, itemType, fixedFields.TryGetValue(field.Key, out var earlier) ? earlier.Since : version);
            }
        }

        return new TemplateEditorState(item, draft, baseVersion, baseDefinition, fixedFields.Values.OrderBy(f => f.Key, StringComparer.Ordinal).ToList());
    }
}
